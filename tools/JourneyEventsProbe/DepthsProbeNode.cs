using System.Reflection;
using System.Runtime.Loader;
using System.Text.Json;
using System.Text.RegularExpressions;
using Godot;
using Godot.Bridge;
using HarmonyLib;
using MegaCrit.Sts2.Core.Combat;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Context;
using MegaCrit.Sts2.Core.Entities.CardRewardAlternatives;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.Entities.Creatures;
using MegaCrit.Sts2.Core.Entities.Merchant;
using MegaCrit.Sts2.Core.Entities.Players;
using MegaCrit.Sts2.Core.Entities.Potions;
using MegaCrit.Sts2.Core.Entities.Relics;
using MegaCrit.Sts2.Core.Entities.RestSite;
using MegaCrit.Sts2.Core.Events;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.Hooks;
using MegaCrit.Sts2.Core.HoverTips;
using MegaCrit.Sts2.Core.Localization;
using MegaCrit.Sts2.Core.Map;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Models.Acts;
using MegaCrit.Sts2.Core.Models.CardPools;
using MegaCrit.Sts2.Core.Models.Cards;
using MegaCrit.Sts2.Core.Models.Characters;
using MegaCrit.Sts2.Core.Models.Enchantments;
using MegaCrit.Sts2.Core.Models.Encounters;
using MegaCrit.Sts2.Core.Models.PotionPools;
using MegaCrit.Sts2.Core.Models.Potions;
using MegaCrit.Sts2.Core.Models.Powers;
using MegaCrit.Sts2.Core.Models.RelicPools;
using MegaCrit.Sts2.Core.Models.Relics;
using MegaCrit.Sts2.Core.MonsterMoves.Intents;
using MegaCrit.Sts2.Core.Multiplayer;
using MegaCrit.Sts2.Core.Nodes.Cards;
using MegaCrit.Sts2.Core.Nodes.Combat;
using MegaCrit.Sts2.Core.Nodes.Events;
using MegaCrit.Sts2.Core.Nodes.HoverTips;
using MegaCrit.Sts2.Core.Nodes.Potions;
using MegaCrit.Sts2.Core.Nodes.Relics;
using MegaCrit.Sts2.Core.Nodes.RestSite;
using MegaCrit.Sts2.Core.Nodes.Screens.Map;
using MegaCrit.Sts2.Core.Random;
using MegaCrit.Sts2.Core.Rewards;
using MegaCrit.Sts2.Core.Rooms;
using MegaCrit.Sts2.Core.Runs;
using MegaCrit.Sts2.Core.Saves;
using MegaCrit.Sts2.Core.Saves.Runs;
using MegaCrit.Sts2.Core.TestSupport;
using MegaCrit.Sts2.Core.Unlocks;
using MegaCrit.Sts2.Core.ValueProps;
using MegaCrit.Sts2.Core.Localization.DynamicVars;
using MegaCrit.Sts2.Core.Runs.History;
using STS2_Things.Acts;
using STS2_Things.Afflictions;
using STS2_Things.Cards;
using STS2_Things.Config;
using STS2_Things.Enchantments;
using STS2_Things.Encounters;
using STS2_Things.Events;
using STS2_Things.Map.Journey;
using STS2_Things.Monsters;
using STS2_Things.Potions;
using STS2_Things.Powers;
using STS2_Things.Relics;
using STS2_Things.RestSite;
using STS2_Things.Visuals;

public partial class DepthsProbeNode : Node
{
    private static int _checks;
    private bool _hasVanillaPck;
    private static NMapScreen? _probeMapScreen;

    private static bool GetProbeMapScreenInstance(ref NMapScreen? __result)
    {
        __result = _probeMapScreen;
        return false;
    }

    private static void Assert(bool ok, string message)
    {
        if (!ok)
            throw new InvalidOperationException($"ASSERT FAILED: {message}");
        _checks++;
    }

    public override void _Ready()
    {
        AssemblyLoadContext.Default.Resolving += ResolveRuntimeDependency;
        EnsureRuntimeDependency("Sentry");
        EnsureRuntimeDependency("Sentry.Godot");
        _ = RunAll();
    }

    private async Task RunAll()
    {
        bool originalHoverBlock = NHoverTipSet.shouldBlockHoverTips;
        try
        {
            TestMode.TurnOnInternal();

            string? vanillaPck = System.Environment.GetEnvironmentVariable("THINGS_VANILLA_PCK");
            if (!string.IsNullOrWhiteSpace(vanillaPck) && File.Exists(vanillaPck))
            {
                Assert(ProjectSettings.LoadResourcePack(vanillaPck), "Load vanilla game PCK");
                _hasVanillaPck = true;
            }

            string? modPck = System.Environment.GetEnvironmentVariable("THINGS_PROBE_PCK");
            if (!string.IsNullOrWhiteSpace(modPck) && File.Exists(modPck))
                Assert(ProjectSettings.LoadResourcePack(modPck), "Load STS2_Things PCK");

            STS2_ThingsInit.Initialize();
            InitializeModelDb();
            ScriptManagerBridge.LookupScriptsInAssembly(typeof(ModelDb).Assembly);

            SaveManager.Instance.InitSettingsDataForTest();
            SaveManager.Instance.InitPrefsDataForTest();
            SaveManager.Instance.SettingsSave.Language = "zhs";
            LocManager.Initialize();
            NHoverTipSet.shouldBlockHoverTips = true;

            bool renderBatch2 = System.Environment.GetEnvironmentVariable("THINGS_JOURNEY_RENDER") == "1";
            bool renderBatch2Only = System.Environment.GetEnvironmentVariable("THINGS_JOURNEY_RENDER_ONLY") == "1";
            bool renderQuestSeries = System.Environment.GetEnvironmentVariable("THINGS_QUEST_SERIES_RENDER") == "1";
            bool renderQuestSeriesOnly = System.Environment.GetEnvironmentVariable("THINGS_QUEST_SERIES_ONLY") == "1";
            bool renderBindery = System.Environment.GetEnvironmentVariable("THINGS_BINDERY_RENDER") == "1";
            bool renderBinderyOnly = System.Environment.GetEnvironmentVariable("THINGS_BINDERY_RENDER_ONLY") == "1";
            bool renderBarSwitchbox = System.Environment.GetEnvironmentVariable("THINGS_BAR_SWITCHBOX_RENDER") == "1";
            bool renderBarSwitchboxOnly = System.Environment.GetEnvironmentVariable("THINGS_BAR_SWITCHBOX_RENDER_ONLY") == "1";
            bool renderVanillaBatch = System.Environment.GetEnvironmentVariable("THINGS_VANILLA_BATCH_RENDER") == "1";
            bool renderVanillaBatchOnly = System.Environment.GetEnvironmentVariable("THINGS_VANILLA_BATCH_RENDER_ONLY") == "1";
            bool renderNonTemplateBatch = System.Environment.GetEnvironmentVariable("THINGS_NON_TEMPLATE_BATCH_RENDER") == "1";
            bool renderNonTemplateBatchOnly = System.Environment.GetEnvironmentVariable("THINGS_NON_TEMPLATE_BATCH_RENDER_ONLY") == "1";
            bool renderUniqueBatch = System.Environment.GetEnvironmentVariable("THINGS_UNIQUE_BATCH_RENDER") == "1";
            bool renderUniqueBatchOnly = System.Environment.GetEnvironmentVariable("THINGS_UNIQUE_BATCH_RENDER_ONLY") == "1";
            bool renderOnly = renderBatch2Only || renderQuestSeriesOnly || renderBinderyOnly || renderBarSwitchboxOnly || renderVanillaBatchOnly || renderNonTemplateBatchOnly || renderUniqueBatchOnly;
            if (!renderOnly)
            {
                VerifyCatalogConfigAndResources();
                VerifyLocalizationInBothLanguages();
                await VerifyCrackedArmillaryAndRingAsync();
                await VerifyFadedMilestoneAsync();
                await VerifyHalfStarryNightAndWetPaintAsync();
                await VerifyCorridorLanternAndRelicsAsync();
                await VerifyDraftyWindowAndPermafrostAsync();
                await VerifyEclipsedSundialAndRelicsAsync();
                await VerifyMisfiledCatalogAsync();
                await VerifyAstrolabeForkAsync();
                await VerifyDawnDuskLineAndMarksAsync();
                await VerifyMoonphaseWellAndDialAsync();
                await VerifyTwinLecternsAndCardsAsync();
                await VerifySunDriedMoonlightAndSunscorchedAsync();
                await VerifyTwinAstrolabeEncounterAsync();
                await VerifyTrainEventRoutingAsync();
                await VerifyLuggageRackAsync();
                await VerifyAfterHoursGalleyAndRelicsAsync();
                await VerifyCoalTenderAsync();
                await VerifyOpenSeaWindowAsync();
                await VerifyUnclaimedFreightAndRelicsAsync();
                await VerifyBackwardClockAsync();
                await VerifyBountyPosterQuestAsync();
                await VerifyRegisteredMailQuestAsync();
                await VerifyStarBlankQuestAndRelicsAsync();
                await VerifyClockworkFinchQuestAndRelicsAsync();
                await VerifyStampBookQuestAndGildedPassAsync();
                await VerifyRotatingBinderyAndBoundFolioAsync();
                await VerifyStarlightBarCarAndCocktailsAsync();
                await VerifySeaSignalSwitchboxAndDerivativesAsync();
                await VerifyVanillaFlavorBatchAsync();
                await VerifyNonTemplateBatchAsync();
                await VerifyUniqueBatchAsync();
            }

            if (renderBatch2)
                await RenderBatch2EventsAndRelicsAsync();

            if (renderQuestSeries)
                await RenderQuestSeriesAsync();

            if (renderBindery)
                await RenderRotatingBinderyAsync();

            if (renderBarSwitchbox)
                await RenderBarAndSwitchboxAsync();

            if (renderVanillaBatch)
                await RenderVanillaFlavorBatchAsync();

            if (renderNonTemplateBatch)
                await RenderNonTemplateBatchAsync();

            if (renderUniqueBatch)
                await RenderUniqueBatchAsync();

            string? output = System.Environment.GetEnvironmentVariable("THINGS_PROBE_OUTPUT");
            if (!string.IsNullOrWhiteSpace(output))
            {
                Directory.CreateDirectory(output);
                File.WriteAllText(Path.Combine(output, "report.json"), JsonSerializer.Serialize(new
                {
                    assertions = _checks,
                    target =
#if STS2_V111_1
                        "v111.1",
#else
                        "v115.0",
#endif
                    vanillaPckLoaded = _hasVanillaPck,
                    events = new[]
                    {
                        "THINGS_CRACKED_ARMILLARY",
                        "THINGS_FADED_MILESTONE",
                        "THINGS_HALF_STARRY_NIGHT",
                        "THINGS_CORRIDOR_LANTERN",
                        "THINGS_DRAFTY_WINDOW",
                        "THINGS_ECLIPSED_SUNDIAL",
                        "THINGS_MISFILED_CATALOG",
                        "THINGS_ASTROLABE_FORK",
                        "THINGS_DAWN_DUSK_LINE",
                        "THINGS_MOONPHASE_WELL",
                        "THINGS_TWIN_LECTERNS",
                        "THINGS_SUN_DRIED_MOONLIGHT",
                        "THINGS_LUGGAGE_RACK",
                        "THINGS_AFTER_HOURS_GALLEY",
                        "THINGS_COAL_TENDER",
                        "THINGS_OPEN_SEA_WINDOW",
                        "THINGS_UNCLAIMED_FREIGHT",
                        "THINGS_BACKWARD_CLOCK",
                        "THINGS_BOUNTY_POSTER",
                        "THINGS_REGISTERED_MAIL",
                        "THINGS_STAR_BLANK",
                        "THINGS_CLOCKWORK_FINCH_EVENT",
                        "THINGS_STAMP_BOOK_EVENT",
                        "THINGS_ROTATING_BINDERY",
                        "THINGS_STARLIGHT_BAR_CAR",
                        "THINGS_SEA_SIGNAL_SWITCHBOX",
                    },
                }, new JsonSerializerOptions { WriteIndented = true }));
            }

            NHoverTipSet.shouldBlockHoverTips = originalHoverBlock;
            ClearRunState();
            GD.Print($"Journey 26 events probe: PASS ({_checks} assertions)");
            GetTree().Quit(0);
        }
        catch (Exception ex)
        {
            NHoverTipSet.shouldBlockHoverTips = originalHoverBlock;
            ClearRunState();
            GD.PushError(ex.ToString());
            GetTree().Quit(1);
        }
    }

    private static void ClearRunState()
    {
        typeof(RunManager).GetProperty("State", BindingFlags.NonPublic | BindingFlags.Instance)!
            .SetValue(RunManager.Instance, null);
    }

    private static RunState SetupTestRun(string seed, int playerCount = 1, bool withAct3Map = false)
    {
        ClearRunState();
        List<Player> players = [];
        CharacterModel[] roster = [ModelDb.Character<Ironclad>(), ModelDb.Character<Silent>()];
        for (int i = 0; i < playerCount; i++)
            players.Add(Player.CreateForNewRun(roster[i % roster.Length], UnlockState.all, (ulong)(i + 1)));

        List<ActModel> acts = ActModel.GetDefaultList().Select(a => a.ToMutable()).ToList();
        RunState run = ProbeRuntimeApi.CreateForNewRun(players, acts, [], GameMode.Standard, 0, seed);
        run.CurrentActIndex = 2; // Act 3 Glory
        RunManager.Instance.SetUpTest(run, new NetSingleplayerGameService(), shouldSave: false);
        LocalContext.NetId = run.Players[0].NetId;

        if (withAct3Map)
        {
            ActModel act3 = run.Act;
            act3.GenerateRooms(run.Rng.UpFront, UnlockState.all, isMultiplayer: playerCount > 1);
            run.Map = new StandardActMap(run.Rng.UpFront, act3, isMultiplayer: playerCount > 1, shouldReplaceTreasureWithElites: false);
        }

        return run;
    }

    private static (RunState Run, ThingsJourney Journey, ThingsJourneyActMap Map) SetupJourneyActRun(string seed, int playerCount = 1)
    {
        ClearRunState();
        List<Player> players = [];
        for (int i = 0; i < playerCount; i++)
            players.Add(Player.CreateForNewRun(ModelDb.Character<Ironclad>(), UnlockState.all, (ulong)(i + 1)));

        List<ActModel> acts =
        [
            ModelDb.Act<Overgrowth>().ToMutable(),
            ModelDb.Act<Hive>().ToMutable(),
            ModelDb.Act<ThingsJourney>().ToMutable(),
        ];
        RunState run = ProbeRuntimeApi.CreateForNewRun(players, acts, [], GameMode.Standard, 0, seed);
        run.CurrentActIndex = 2;
        RunManager.Instance.SetUpTest(run, new NetSingleplayerGameService(), shouldSave: false);
        LocalContext.NetId = players[0].NetId;

        var journey = (ThingsJourney)run.Act;
        journey.GenerateRooms(run.Rng.UpFront, UnlockState.all, isMultiplayer: playerCount > 1);
        ThingsJourneyActMap map = ThingsJourneyActMap.CreateFor(run, replaceTreasureWithElites: false);
        run.Map = map;
        return (run, journey, map);
    }

    private static TEvent BeginEventForPlayer<TEvent>(Player player, RunState run) where TEvent : EventModel
    {
        LocalContext.NetId = player.NetId;
        EventModel canonical = ModelDb.Event<TEvent>();
        run.AppendToMapPointHistory(MapPointType.Unknown, RoomType.Event, canonical.Id);
        RunManager.Instance.EventSynchronizer.BeginEvent(canonical, false);
        EventModel? local = RunManager.Instance.EventSynchronizer.GetEventForPlayer(player);
        Assert(local is TEvent, $"BeginEvent created mutable instance for {typeof(TEvent).Name}");
        return (TEvent)local!;
    }

    private static (CombatState Combat, CombatRoom Room, Player Player) StartSimpleCombat(RunState run)
    {
        Player p = run.Players[0];
        EncounterModel encounter = ModelDb.Encounter<SlimesWeak>().ToMutable();
        CombatRoom room = new(encounter, run);
        CombatState combat = room.CombatState;
        foreach (Player player in run.Players)
        {
            player.ResetCombatState();
            combat.AddPlayer(player);
            player.PopulateCombatState(run.Rng.Shuffle, combat);
        }
        encounter.GenerateMonstersWithSlots(run);
        foreach (var (monster, slot) in encounter.MonstersWithSlots)
        {
            Creature enemy = combat.CreateCreature(monster, CombatSide.Enemy, slot);
            combat.AddCreature(enemy);
            monster.SetUpForCombat();
        }
        combat.CurrentSide = CombatSide.Player;
        ActivateSyntheticCombat(combat);
        SetTurnNumber(combat, p, 1);
        return (combat, room, p);
    }

    private static void SetTurnNumber(CombatState combat, Player player, int turn)
    {
        AccessTools.Property(typeof(CombatState), "RoundNumber")?.SetValue(combat, turn);
        if (player.PlayerCombatState is { } pcs)
        {
            AccessTools.Field(typeof(PlayerCombatState), "_turnNumber")?.SetValue(pcs, turn);
            AccessTools.Property(typeof(PlayerCombatState), "TurnNumber")?.SetValue(pcs, turn);
        }
    }

    private static CardPlay MakePlay(CardModel card, Creature? target = null, int energyValue = 0) => new()
    {
        Card = card,
        Player = card.Owner,
        Target = target,
        ResultPile = PileType.Discard,
        Resources = new ResourceInfo { EnergySpent = energyValue, EnergyValue = energyValue, StarsSpent = 0, StarValue = 0 },
        IsAutoPlay = false,
        PlayIndex = 0,
        PlayCount = 1,
    };

    private void VerifyCatalogConfigAndResources()
    {
        Glory glory = ModelDb.Act<Glory>();
        ThingsJourney journey = ModelDb.Act<ThingsJourney>();
        Overgrowth overgrowth = ModelDb.Act<Overgrowth>();
        Underdocks underdocks = ModelDb.Act<Underdocks>();
        Hive hive = ModelDb.Act<Hive>();
        ThingsDepths depths = ModelDb.Act<ThingsDepths>();
        EventModel backwardClock = ModelDb.Event<ThingsBackwardClock>();
        EventModel registeredMail = ModelDb.Event<ThingsRegisteredMail>();
        EventModel bountyPoster = ModelDb.Event<ThingsBountyPoster>();
        EventModel starBlank = ModelDb.Event<ThingsStarBlank>();
        EventModel clockworkFinchEv = ModelDb.Event<ThingsClockworkFinchEvent>();
        EventModel stampBookEv = ModelDb.Event<ThingsStampBookEvent>();
        EventModel rotatingBindery = ModelDb.Event<ThingsRotatingBindery>();
        EventModel starlightBarCar = ModelDb.Event<ThingsStarlightBarCar>();
        EventModel seaSignalSwitchbox = ModelDb.Event<ThingsSeaSignalSwitchbox>();
        EventModel divingBell = ModelDb.Event<ThingsDivingBell>();
        EventModel oneItemCurio = ModelDb.Event<ThingsOneItemCurio>();
        EventModel sunkenPostbox = ModelDb.Event<ThingsSunkenPostbox>();
        EventModel weightlessScale = ModelDb.Event<ThingsWeightlessScale>();
        EventModel trainAuction = ModelDb.Event<ThingsTrainAuction>();
        EventModel corridorAuction = ModelDb.Event<ThingsCorridorAuction>();
        EventModel[] trainEvents10 =
        [
            ModelDb.Event<ThingsLuggageRack>(),
            ModelDb.Event<ThingsAfterHoursGalley>(),
            ModelDb.Event<ThingsCoalTender>(),
            ModelDb.Event<ThingsOpenSeaWindow>(),
            ModelDb.Event<ThingsUnclaimedFreight>(),
            registeredMail,
            starlightBarCar,
            seaSignalSwitchbox,
            sunkenPostbox,
            trainAuction,
        ];
        EventModel[] allActQuestEvents = [bountyPoster, starBlank, clockworkFinchEv];
        EventModel[] all14New = [backwardClock, .. trainEvents10, .. allActQuestEvents, oneItemCurio, stampBookEv, rotatingBindery, divingBell, weightlessScale, corridorAuction];

        HashSet<ModelId> catalogEventIds = ThingsSettingsCatalog.Events
            .Select(e => e.GetEvent().Id)
            .ToHashSet();
        foreach (EventModel ev in all14New)
            Assert(catalogEventIds.Contains(ev.Id), $"ThingsSettingsCatalog.Events includes {ev.Id.Entry}");

        Assert(glory.AllEvents.Contains(backwardClock), "Glory.AllEvents includes THINGS_BACKWARD_CLOCK");
        Assert(journey.AllEvents.Contains(backwardClock), "ThingsJourney.AllEvents includes THINGS_BACKWARD_CLOCK");
        Assert(ThingsJourney.AllTrainEvents.Count == 10,
            $"ThingsJourney.AllTrainEvents has 10 events (got {ThingsJourney.AllTrainEvents.Count})");
        foreach (EventModel tev in trainEvents10)
        {
            Assert(ThingsJourney.AllTrainEvents.Contains(tev), $"ThingsJourney.AllTrainEvents includes {tev.Id.Entry}");
            Assert(!journey.AllEvents.Contains(tev), $"ThingsJourney.AllEvents excludes train-only {tev.Id.Entry}");
            Assert(!glory.AllEvents.Contains(tev), $"Glory.AllEvents excludes train-only {tev.Id.Entry}");
        }
        Assert(underdocks.AllEvents.Contains(divingBell), "Underdocks.AllEvents includes THINGS_DIVING_BELL");
        Assert(!overgrowth.AllEvents.Contains(divingBell) && !journey.AllEvents.Contains(divingBell),
            "Non-Underdocks acts exclude THINGS_DIVING_BELL");
        Assert(underdocks.AllEvents.Contains(sunkenPostbox), "Underdocks.AllEvents includes THINGS_SUNKEN_POSTBOX");
        Assert(glory.AllEvents.Contains(weightlessScale) && journey.AllEvents.Contains(weightlessScale),
            "Glory and ThingsJourney include THINGS_WEIGHTLESS_SCALE");
        Assert(glory.AllEvents.Contains(oneItemCurio) && journey.AllEvents.Contains(oneItemCurio),
            "Glory and ThingsJourney include THINGS_ONE_ITEM_CURIO");
        Assert(!overgrowth.AllEvents.Contains(oneItemCurio) && !underdocks.AllEvents.Contains(oneItemCurio)
            && !hive.AllEvents.Contains(oneItemCurio) && !depths.AllEvents.Contains(oneItemCurio),
            "Act 1 and Act 2 acts exclude THINGS_ONE_ITEM_CURIO");
        Assert(journey.AllEvents.Contains(corridorAuction) && !glory.AllEvents.Contains(corridorAuction),
            "ThingsJourney Corridor includes THINGS_CORRIDOR_AUCTION exclusively");

        ActModel[] all6Acts = [overgrowth, underdocks, hive, depths, glory, journey];
        foreach (EventModel qev in allActQuestEvents)
        {
            foreach (ActModel act in all6Acts)
                Assert(act.AllEvents.Contains(qev), $"{act.Id.Entry}.AllEvents includes all-act quest {qev.Id.Entry}");
        }
        Assert(journey.AllEvents.Contains(stampBookEv), "ThingsJourney.AllEvents includes THINGS_STAMP_BOOK_EVENT");
        Assert(!glory.AllEvents.Contains(stampBookEv), "Glory.AllEvents excludes Journey-only THINGS_STAMP_BOOK_EVENT");
        Assert(!overgrowth.AllEvents.Contains(stampBookEv) && !underdocks.AllEvents.Contains(stampBookEv)
            && !hive.AllEvents.Contains(stampBookEv) && !depths.AllEvents.Contains(stampBookEv),
            "Non-Journey acts exclude THINGS_STAMP_BOOK_EVENT");
        Assert(journey.AllEvents.Contains(rotatingBindery), "ThingsJourney.AllEvents includes THINGS_ROTATING_BINDERY");
        Assert(!glory.AllEvents.Contains(rotatingBindery) && !overgrowth.AllEvents.Contains(rotatingBindery)
            && !underdocks.AllEvents.Contains(rotatingBindery) && !hive.AllEvents.Contains(rotatingBindery)
            && !depths.AllEvents.Contains(rotatingBindery),
            "Non-Journey acts exclude Journey-only THINGS_ROTATING_BINDERY");

        EventModel[] all12 =
        [
            ModelDb.Event<ThingsCrackedArmillary>(),
            ModelDb.Event<ThingsFadedMilestone>(),
            ModelDb.Event<ThingsHalfStarryNight>(),
            ModelDb.Event<ThingsCorridorLantern>(),
            ModelDb.Event<ThingsDraftyWindow>(),
            ModelDb.Event<ThingsEclipsedSundial>(),
            ModelDb.Event<ThingsMisfiledCatalog>(),
            ModelDb.Event<ThingsAstrolabeFork>(),
            ModelDb.Event<ThingsDawnDuskLine>(),
            ModelDb.Event<ThingsMoonphaseWell>(),
            ModelDb.Event<ThingsTwinLecterns>(),
            ModelDb.Event<ThingsSunDriedMoonlight>(),
        ];

        foreach (EventModel ev in all12)
            Assert(glory.AllEvents.Contains(ev), $"Glory.AllEvents includes {ev.Id.Entry}");

        try
        {
            ThingsModConfig.SetValues(new Dictionary<string, object?>
            {
                [ThingsModConfig.EventCrackedArmillaryEnabled] = false,
                [ThingsModConfig.EventFadedMilestoneEnabled] = false,
                [ThingsModConfig.EventHalfStarryNightEnabled] = false,
                [ThingsModConfig.EventCorridorLanternEnabled] = false,
                [ThingsModConfig.EventDraftyWindowEnabled] = false,
                [ThingsModConfig.EventEclipsedSundialEnabled] = false,
                [ThingsModConfig.EventMisfiledCatalogEnabled] = false,
                [ThingsModConfig.EventAstrolabeForkEnabled] = false,
                [ThingsModConfig.EventDawnDuskLineEnabled] = false,
                [ThingsModConfig.EventMoonphaseWellEnabled] = false,
                [ThingsModConfig.EventTwinLecternsEnabled] = false,
                [ThingsModConfig.EventSunDriedMoonlightEnabled] = false,
                [ThingsModConfig.EventBackwardClockEnabled] = false,
                [ThingsModConfig.EventRotatingBinderyEnabled] = false,
            });
            foreach (EventModel ev in all12)
                Assert(!glory.AllEvents.Contains(ev), $"Config disable excludes {ev.Id.Entry} from Glory");
            Assert(!glory.AllEvents.Contains(backwardClock), "Config disable excludes THINGS_BACKWARD_CLOCK from Glory");
            Assert(!journey.AllEvents.Contains(backwardClock), "Config disable excludes THINGS_BACKWARD_CLOCK from ThingsJourney");
            Assert(!journey.AllEvents.Contains(rotatingBindery), "Config disable excludes THINGS_ROTATING_BINDERY from ThingsJourney");
        }
        finally
        {
            ThingsModConfig.SetValues(ThingsModConfig.Entries.ToDictionary(e => e.Key, e => (object?)e.Default));
        }

        foreach (EventModel ev in all12)
            Assert(glory.AllEvents.Contains(ev), $"Config re-enable restores {ev.Id.Entry} in Glory");
        Assert(glory.AllEvents.Contains(backwardClock), "Config re-enable restores THINGS_BACKWARD_CLOCK in Glory");
        Assert(journey.AllEvents.Contains(backwardClock), "Config re-enable restores THINGS_BACKWARD_CLOCK in ThingsJourney");
        Assert(journey.AllEvents.Contains(rotatingBindery), "Config re-enable restores THINGS_ROTATING_BINDERY in ThingsJourney");

        foreach (string path in new[]
        {
            "res://images/events/things_cracked_armillary.png",
            "res://images/events/things_faded_milestone.png",
            "res://images/events/things_half_starry_night.png",
            "res://images/events/things_corridor_lantern.png",
            "res://images/events/things_drafty_window.png",
            "res://images/events/things_eclipsed_sundial.png",
            "res://images/events/things_misfiled_catalog.png",
            "res://images/events/things_astrolabe_fork.png",
            "res://images/events/things_dawn_dusk_line.png",
            "res://images/events/things_moonphase_well.png",
            "res://images/events/things_twin_lecterns.png",
            "res://images/events/things_sun_dried_moonlight.png",
            "res://images/events/things_luggage_rack.png",
            "res://images/events/things_after_hours_galley.png",
            "res://images/events/things_coal_tender.png",
            "res://images/events/things_open_sea_window.png",
            "res://images/events/things_unclaimed_freight.png",
            "res://images/events/things_unclaimed_freight_02.png",
            "res://images/events/things_backward_clock.png",
            "res://images/events/things_bounty_poster.png",
            "res://images/events/things_registered_mail.png",
            "res://images/events/things_star_blank.png",
            "res://images/events/things_clockwork_finch_event.png",
            "res://images/events/things_stamp_book_event.png",
            "res://images/events/things_rotating_bindery.png",
            "res://images/events/things_starlight_bar_car.png",
            "res://images/events/things_sea_signal_switchbox.png",
        })
        {
            Assert(ResourceLoader.Exists(path), $"Event portrait exists in PCK: {path}");
            Texture2D? tex = ResourceLoader.Load<Texture2D>(path);
            Assert(tex != null && tex.GetSize() == new Vector2I(3440, 1616), $"Loaded {path} at 3440x1616");
        }

        foreach (string slug in new[]
        {
            "things_eccentric_ring",
            "things_wet_oil_paint",
            "things_ember_lamp_oil",
            "things_everlit_wick",
            "things_eclipse_gnomon",
            "things_blur_sundial",
            "things_solar_mark",
            "things_lunar_mark",
            "things_full_moon_dial",
            "things_silver_cloche",
            "things_stuffed_stomach",
            "things_ballast_sleeper",
            "things_whistle_brass",
            "things_one_way_ticket",
            "things_star_blade",
            "things_star_aegis",
            "things_star_mirror",
            "things_clockwork_finch",
            "things_clockwork_finch_overclocked",
            "things_gilded_pass",
            "things_shop_stamp",
            "things_overrun_ticket",
            "things_star_rail_timetable",
        })
        {
            Texture2D? big = ResourceLoader.Load<Texture2D>($"res://images/relics/{slug}.png");
            Texture2D? packed = ResourceLoader.Load<Texture2D>($"res://images/relics/{slug}_packed.png");
            Assert(big != null && big.GetSize() == new Vector2I(256, 256), $"Loaded relic {slug}.png 256x256");
            Assert(packed != null && packed.GetSize() == new Vector2I(85, 85), $"Loaded relic {slug}_packed.png 85x85");
        }

        RelicPoolModel eventRelicPool = ModelDb.RelicPool<EventRelicPool>();
        RelicModel[] newEventRelics =
        [
            ModelDb.Relic<ThingsSilverCloche>(),
            ModelDb.Relic<ThingsStuffedStomach>(),
            ModelDb.Relic<ThingsBallastSleeper>(),
            ModelDb.Relic<ThingsWhistleBrass>(),
            ModelDb.Relic<ThingsOneWayTicket>(),
            ModelDb.Relic<ThingsStarBlade>(),
            ModelDb.Relic<ThingsStarAegis>(),
            ModelDb.Relic<ThingsStarMirror>(),
            ModelDb.Relic<ThingsClockworkFinch>(),
            ModelDb.Relic<ThingsClockworkFinchOverclocked>(),
            ModelDb.Relic<ThingsGildedPass>(),
            ModelDb.Relic<ThingsShopStamp>(),
            ModelDb.Relic<ThingsOverrunTicket>(),
            ModelDb.Relic<ThingsStarRailTimetable>(),
        ];
        System.Reflection.PropertyInfo? outlinePathProp = AccessTools.Property(typeof(RelicModel), "PackedIconOutlinePath");
        foreach (RelicModel relic in newEventRelics)
        {
            Assert(eventRelicPool.AllRelicIds.Contains(relic.Id) && eventRelicPool.AllRelics.Contains(relic),
                $"EventRelicPool contains {relic.Id.Entry}");
            Assert(ResourceLoader.Exists(relic.PackedIconPath),
                $"{relic.Id.Entry} PackedIconPath exists in PCK: {relic.PackedIconPath}");
            Assert(ResourceLoader.Exists(relic.IconPath),
                $"{relic.Id.Entry} IconPath exists in PCK: {relic.IconPath}");
            string? outlinePath = outlinePathProp?.GetValue(relic) as string;
            Assert(!string.IsNullOrWhiteSpace(outlinePath) && ResourceLoader.Exists(outlinePath),
                $"{relic.Id.Entry} PackedIconOutlinePath exists in PCK: {outlinePath}");
            Assert(relic.Icon != null && relic.Icon.GetSize() == new Vector2I(85, 85),
                $"{relic.Id.Entry} Icon loads at 85x85");
            Assert(relic.IconOutline != null && relic.IconOutline.GetSize() == new Vector2I(85, 85),
                $"{relic.Id.Entry} IconOutline loads at 85x85");
            Assert(relic.BigIcon != null && relic.BigIcon.GetSize() == new Vector2I(256, 256),
                $"{relic.Id.Entry} BigIcon loads at 256x256");
        }

        CardPoolModel questCardPool = ModelDb.CardPool<QuestCardPool>();
        CardModel[] newQuestCards =
        [
            ModelDb.Card<ThingsBountyNotice>(),
            ModelDb.Card<ThingsExpressMail>(),
            ModelDb.Card<ThingsStarBlankQuest>(),
            ModelDb.Card<ThingsBrokenFinchQuest>(),
            ModelDb.Card<ThingsStampBookQuest>(),
        ];
        foreach (CardModel questCard in newQuestCards)
        {
            Assert(questCardPool.AllCardIds.Contains(questCard.Id) && questCardPool.AllCards.Contains(questCard),
                $"QuestCardPool contains {questCard.Id.Entry}");
            Assert(questCard.Type == CardType.Quest && questCard.Rarity == CardRarity.Quest,
                $"{questCard.Id.Entry} has CardType.Quest and CardRarity.Quest");
            string portraitPath = questCard.PortraitPath;
            Assert(ResourceLoader.Exists(portraitPath), $"{questCard.Id.Entry} PortraitPath exists in PCK: {portraitPath}");
            Texture2D? qTex = ResourceLoader.Load<Texture2D>(portraitPath);
            Assert(qTex != null && qTex.GetSize() == new Vector2I(1000, 760),
                $"{questCard.Id.Entry} portrait loads at 1000x760 ({portraitPath})");
        }

        foreach (string restIconPath in new[]
        {
            "res://images/ui/rest_site/option_things_forge_star.png",
            "res://images/ui/rest_site/option_things_wind_finch.png",
            "res://images/ui/rest_site/option_things_overclock_finch.png",
            "res://images/ui/rest_site/option_things_stamp_book.png",
        })
        {
            Assert(ResourceLoader.Exists(restIconPath), $"RestSite option icon exists in PCK: {restIconPath}");
            Texture2D? restIcon = ResourceLoader.Load<Texture2D>(restIconPath);
            Assert(restIcon != null && restIcon.GetSize() == new Vector2I(256, 169),
                $"Loaded RestSite icon {restIconPath} at 256x169");
        }

        foreach (string enchSlug in new[] { "things_permafrost", "things_sunscorched" })
        {
            Texture2D? enchIcon = ResourceLoader.Load<Texture2D>($"res://images/enchantments/{enchSlug}.png");
            Assert(enchIcon != null && enchIcon.GetSize() == new Vector2I(64, 64), $"Loaded {enchSlug}.png 64x64");
        }

        foreach (string cardSlug in new[]
        {
            "things_daylight",
            "things_nightfall",
            "things_bound_folio_attack",
            "things_bound_folio_skill",
            "things_bound_folio_power",
        })
        {
            Texture2D? cardArt = ResourceLoader.Load<Texture2D>($"res://images/packed/card_portraits/event/{cardSlug}.png");
            Assert(cardArt != null && cardArt.GetSize() == new Vector2I(1000, 760), $"Loaded event card portrait {cardSlug}.png 1000x760");
        }

        CardPoolModel eventCardPool = ModelDb.CardPool<EventCardPool>();
        CardModel canonicalFolio = ModelDb.Card<ThingsBoundFolio>();
        Assert(eventCardPool.AllCardIds.Contains(canonicalFolio.Id) && eventCardPool.AllCards.Contains(canonicalFolio),
            "EventCardPool contains THINGS_BOUND_FOLIO");

        foreach (string powerSlug in new[]
        {
            "things_solar_mark_power",
            "things_astrolabe_sun_face_power",
            "things_astrolabe_moon_face_power",
            "things_margin_ward_power",
            "things_ink_volley_power",
            "things_living_errata_power",
        })
        {
            Texture2D? powerBig = ResourceLoader.Load<Texture2D>($"res://images/powers/{powerSlug}.png");
            Texture2D? powerPacked = ResourceLoader.Load<Texture2D>($"res://images/powers/{powerSlug}_packed.png");
            Texture2D? powerAtlas = ResourceLoader.Load<Texture2D>($"res://images/atlases/power_atlas.sprites/{powerSlug}.tres");
            Assert(powerBig != null && powerBig.GetSize() == new Vector2I(256, 256), $"Loaded {powerSlug}.png 256x256");
            Assert(powerPacked != null && powerPacked.GetSize() == new Vector2I(64, 64), $"Loaded {powerSlug}_packed.png 64x64");
            Assert(powerAtlas != null, $"Loaded {powerSlug}.tres");
        }

        foreach (PowerModel folioPower in new PowerModel[]
        {
            ModelDb.Power<ThingsMarginWardPower>(),
            ModelDb.Power<ThingsInkVolleyPower>(),
            ModelDb.Power<ThingsLivingErrataPower>(),
        })
        {
            Assert(folioPower.Icon != null, $"{folioPower.Id.Entry} Icon loaded non-null");
            Assert(folioPower.BigIcon != null && folioPower.BigIcon.GetSize() == new Vector2I(256, 256),
                $"{folioPower.Id.Entry} BigIcon loaded at 256x256");
        }

        PotionPoolModel eventPotionPool = ModelDb.PotionPool<EventPotionPool>();
        PotionPoolModel sharedPotionPool = ModelDb.PotionPool<SharedPotionPool>();
        PotionModel[] newEventPotions =
        [
            ModelDb.Potion<ThingsSignalSmokePotion>(),
            ModelDb.Potion<ThingsCocktailRumChili>(),
            ModelDb.Potion<ThingsCocktailRumIce>(),
            ModelDb.Potion<ThingsCocktailRumSugar>(),
            ModelDb.Potion<ThingsCocktailRumHoney>(),
            ModelDb.Potion<ThingsCocktailGinChili>(),
            ModelDb.Potion<ThingsCocktailGinIce>(),
            ModelDb.Potion<ThingsCocktailGinSugar>(),
            ModelDb.Potion<ThingsCocktailGinHoney>(),
            ModelDb.Potion<ThingsCocktailAbsintheChili>(),
            ModelDb.Potion<ThingsCocktailAbsintheIce>(),
            ModelDb.Potion<ThingsCocktailAbsintheSugar>(),
            ModelDb.Potion<ThingsCocktailAbsintheHoney>(),
        ];
        foreach (PotionModel potion in newEventPotions)
        {
            string slug = potion.Id.Entry.ToLowerInvariant();
            Assert(eventPotionPool.AllPotionIds.Contains(potion.Id) && eventPotionPool.AllPotions.Contains(potion),
                $"EventPotionPool contains {potion.Id.Entry}");
            Assert(!sharedPotionPool.AllPotionIds.Contains(potion.Id),
                $"SharedPotionPool excludes Event-only {potion.Id.Entry}");
            Assert(potion.Rarity == PotionRarity.Event && !potion.CanBeGeneratedInCombat,
                $"{potion.Id.Entry} is Event rarity and cannot be generated in combat");
            Assert(ResourceLoader.Exists($"res://images/potions/large/{slug}.png"),
                $"{potion.Id.Entry} large 256px exists in PCK");
            Assert(ResourceLoader.Exists($"res://images/potions/{slug}_packed.png"),
                $"{potion.Id.Entry} packed 80px exists in PCK");
            Assert(ResourceLoader.Exists($"res://images/atlases/potion_atlas.sprites/{slug}.tres"),
                $"{potion.Id.Entry} atlas .tres exists in PCK");
            Assert(ResourceLoader.Exists($"res://images/atlases/potion_outline_atlas.sprites/{slug}.tres"),
                $"{potion.Id.Entry} outline atlas .tres exists in PCK");
            Texture2D? largeTex = ResourceLoader.Load<Texture2D>($"res://images/potions/large/{slug}.png");
            Texture2D? packedTex = ResourceLoader.Load<Texture2D>($"res://images/potions/{slug}_packed.png");
            Assert(largeTex != null && largeTex.GetSize() == new Vector2I(256, 256),
                $"{potion.Id.Entry} large texture 256x256");
            Assert(packedTex != null && packedTex.GetSize() == new Vector2I(80, 80),
                $"{potion.Id.Entry} packed texture 80x80");
            Assert(potion.Image != null && potion.Outline != null && potion.LargeImage != null,
                $"{potion.Id.Entry} runtime Image/Outline/LargeImage all load non-null");
        }

        // Twin-Faced Astrolabe encounter, Spine creature visual, and dynamic corridor background assets
        EncounterModel astrolabeEnc = ModelDb.Encounter<ThingsTwinAstrolabeEncounter>();
        Assert(astrolabeEnc.RoomType == RoomType.Monster && !astrolabeEnc.IsWeak, "ThingsTwinAstrolabeEncounter is Act 3 Normal Monster");
        Assert(astrolabeEnc.AllPossibleMonsters.Any(m => m is ThingsTwinAstrolabe), "ThingsTwinAstrolabeEncounter contains ThingsTwinAstrolabe");

        const string astroBgPath = "res://scenes/backgrounds/things_twin_astrolabe_encounter/things_twin_astrolabe_encounter_background.tscn";
        Assert(ResourceLoader.Exists(astroBgPath), $"TwinAstrolabe background exists: {astroBgPath}");
        var astroBgScene = GD.Load<PackedScene>(astroBgPath);
        Assert(astroBgScene != null, "Loaded TwinAstrolabe background PackedScene");
        var astroBgNode = astroBgScene!.Instantiate();
        Assert(astroBgNode is NJourneyCorridorBackground, $"TwinAstrolabe background root is NJourneyCorridorBackground (got {astroBgNode?.GetType().Name})");
        astroBgNode!.Free();
        var astroBgAssets = new BackgroundAssets("things_twin_astrolabe_encounter", new Rng(1u));
        Assert(astroBgAssets.BackgroundScenePath == astroBgPath && astroBgAssets.BgLayers.Count > 0 && !string.IsNullOrWhiteSpace(astroBgAssets.FgLayer),
            $"BackgroundAssets('things_twin_astrolabe_encounter') resolved bg={astroBgAssets.BgLayers.Count}, fg={astroBgAssets.FgLayer}");

        string projectRoot = Path.GetFullPath(Path.Combine(ProjectSettings.GlobalizePath("res://"), "../.."));
        string spineExt = Path.Combine(projectRoot, "addons/spine/spine_godot_extension.gdextension");
        if (File.Exists(spineExt))
        {
            var extStatus = GDExtensionManager.LoadExtension(spineExt);
            Assert(extStatus is GDExtensionManager.LoadStatus.Ok or GDExtensionManager.LoadStatus.AlreadyLoaded, "Loaded Spine GDExtension");
            const string astroVisualsPath = "res://scenes/creature_visuals/twin_astrolabe.tscn";
            Assert(ResourceLoader.Exists(astroVisualsPath), $"TwinAstrolabe creature visuals exists: {astroVisualsPath}");
            var astroVisualsScene = GD.Load<PackedScene>(astroVisualsPath);
            Assert(astroVisualsScene != null, "Loaded twin_astrolabe.tscn");
            var astroVisualsNode = astroVisualsScene!.Instantiate();
            Assert(astroVisualsNode is NThingsSpineCreatureVisuals, $"twin_astrolabe.tscn root is NThingsSpineCreatureVisuals (got {astroVisualsNode?.GetType().Name})");
            astroVisualsNode!.Free();
        }
    }

    private static void AssertTextClean(string text, string label)
    {
        Assert(!string.IsNullOrWhiteSpace(text), $"Empty loc text: {label}");
        Assert(!Regex.IsMatch(text, @"\{[^{}]+\}"), $"Unresolved placeholder in {label}: {text}");
    }

    private void VerifyLocalizationInBothLanguages()
    {
        foreach (string lang in new[] { "zhs", "eng" })
        {
            SaveManager.Instance.SettingsSave.Language = lang;
            LocManager.Initialize();

            RelicModel[] relics =
            [
                ModelDb.Relic<ThingsEccentricRing>().ToMutable(),
                ModelDb.Relic<ThingsWetOilPaint>().ToMutable(),
                ModelDb.Relic<ThingsEmberLampOil>().ToMutable(),
                ModelDb.Relic<ThingsEverlitWick>().ToMutable(),
                ModelDb.Relic<ThingsEclipseGnomon>().ToMutable(),
                ModelDb.Relic<ThingsBlurSundial>().ToMutable(),
                ModelDb.Relic<ThingsSolarMark>().ToMutable(),
                ModelDb.Relic<ThingsLunarMark>().ToMutable(),
                ModelDb.Relic<ThingsFullMoonDial>().ToMutable(),
                ModelDb.Relic<ThingsSilverCloche>().ToMutable(),
                ModelDb.Relic<ThingsStuffedStomach>().ToMutable(),
                ModelDb.Relic<ThingsBallastSleeper>().ToMutable(),
                ModelDb.Relic<ThingsWhistleBrass>().ToMutable(),
                ModelDb.Relic<ThingsOneWayTicket>().ToMutable(),
                ModelDb.Relic<ThingsStarBlade>().ToMutable(),
                ModelDb.Relic<ThingsStarAegis>().ToMutable(),
                ModelDb.Relic<ThingsStarMirror>().ToMutable(),
                ModelDb.Relic<ThingsClockworkFinch>().ToMutable(),
                ModelDb.Relic<ThingsClockworkFinchOverclocked>().ToMutable(),
                ModelDb.Relic<ThingsGildedPass>().ToMutable(),
                ModelDb.Relic<ThingsShopStamp>().ToMutable(),
            ];
            foreach (RelicModel r in relics)
            {
                AssertTextClean(r.Title.GetFormattedText(), $"{r.Id.Entry} title ({lang})");
                AssertTextClean(r.DynamicDescription.GetFormattedText(), $"{r.Id.Entry} desc ({lang})");
                AssertTextClean(r.Flavor.GetFormattedText(), $"{r.Id.Entry} flavor ({lang})");
            }

            EnchantmentModel perm = ModelDb.Enchantment<ThingsPermafrost>().ToMutable();
            perm.Amount = ThingsPermafrost.DefaultThawPlays;
            perm.RecalculateValues();
            AssertTextClean(perm.Title.GetFormattedText(), $"ThingsPermafrost title ({lang})");
            AssertTextClean(perm.DynamicDescription.GetFormattedText(), $"ThingsPermafrost desc ({lang})");

            EnchantmentModel scorch = ModelDb.Enchantment<ThingsSunscorched>().ToMutable();
            scorch.Amount = ThingsSunscorched.DefaultTicks;
            scorch.RecalculateValues();
            AssertTextClean(scorch.Title.GetFormattedText(), $"ThingsSunscorched title ({lang})");
            AssertTextClean(scorch.DynamicDescription.GetFormattedText(), $"ThingsSunscorched desc ({lang})");

            RunState run = SetupTestRun($"j12-loc-{lang}", 1, withAct3Map: true);
            Player p = run.Players[0];
            // Add a tradable relic so ThingsMoonphaseWell's {TargetRelic} populates cleanly
            RelicModel? sampleTradable = ModelDb.AllRelics.FirstOrDefault(r => r.IsTradable && r.Rarity == RelicRarity.Rare);
            if (sampleTradable != null)
                p.AddRelicInternal(sampleTradable.ToMutable());

            CardModel daylight = run.CreateCard<ThingsDaylight>(p);
            CardModel nightfall = run.CreateCard<ThingsNightfall>(p);
            AssertTextClean(daylight.Title, $"ThingsDaylight title ({lang})");
            AssertTextClean(daylight.GetDescriptionForPile(PileType.Hand), $"ThingsDaylight desc ({lang})");
            AssertTextClean(nightfall.Title, $"ThingsNightfall title ({lang})");
            AssertTextClean(nightfall.GetDescriptionForPile(PileType.Hand), $"ThingsNightfall desc ({lang})");

            foreach (CardType folioType in new[] { CardType.Attack, CardType.Skill, CardType.Power })
            {
                ThingsBoundFolio blankFolio = run.CreateCard<ThingsBoundFolio>(p);
                blankFolio.BoundType = folioType;
                blankFolio.BoundStamp = ThingsBoundFolio.FolioStamp.None;
                AssertTextClean(blankFolio.Title, $"ThingsBoundFolio {folioType} base title ({lang})");
                AssertTextClean(blankFolio.GetDescriptionForPile(PileType.Deck), $"ThingsBoundFolio {folioType} base deck desc ({lang})");

                foreach (ThingsBoundFolio.FolioStamp stamp in ThingsBoundFolio.GetStampsForType(folioType))
                {
                    ThingsBoundFolio folio = run.CreateCard<ThingsBoundFolio>(p);
                    folio.BoundType = folioType;
                    folio.BoundStamp = stamp;
                    AssertTextClean(folio.Title, $"ThingsBoundFolio {folioType}/{stamp} title ({lang})");
                    AssertTextClean(folio.GetDescriptionForPile(PileType.Deck), $"ThingsBoundFolio {folioType}/{stamp} deck desc ({lang})");

                    ThingsBoundFolio upgraded = run.CreateCard<ThingsBoundFolio>(p);
                    upgraded.BoundType = folioType;
                    upgraded.BoundStamp = stamp;
                    CardCmd.Upgrade(upgraded);
                    AssertTextClean(upgraded.Title, $"ThingsBoundFolio+ {folioType}/{stamp} title ({lang})");
                    AssertTextClean(upgraded.GetDescriptionForPile(PileType.Deck), $"ThingsBoundFolio+ {folioType}/{stamp} deck desc ({lang})");
                }
            }

            // Twin-Faced Astrolabe monster, encounter, and both stance power localizations
            MonsterModel astroMonster = ModelDb.Monster<ThingsTwinAstrolabe>();
            AssertTextClean(astroMonster.Title.GetFormattedText(), $"ThingsTwinAstrolabe name ({lang})");
            foreach (string moveKey in new[] { "SOLAR_SEAR", "SUN_GLANCE", "LUNAR_VEIL", "MOON_GLANCE" })
                AssertTextClean(new LocString("monsters", $"THINGS_TWIN_ASTROLABE.moves.{moveKey}.title").GetFormattedText(), $"ThingsTwinAstrolabe move {moveKey} ({lang})");

            EncounterModel astroEncLoc = ModelDb.Encounter<ThingsTwinAstrolabeEncounter>();
            AssertTextClean(astroEncLoc.Title.GetFormattedText(), $"ThingsTwinAstrolabeEncounter title ({lang})");
            LocString astroLoss = new("encounters", "THINGS_TWIN_ASTROLABE_ENCOUNTER.loss");
            astroLoss.Add("character", p.Character.Title);
            astroLoss.Add("encounter", astroEncLoc.Title);
            AssertTextClean(astroLoss.GetFormattedText(), $"ThingsTwinAstrolabeEncounter loss ({lang})");

            foreach (PowerModel pwr in new PowerModel[] { ModelDb.Power<ThingsAstrolabeSunFacePower>(), ModelDb.Power<ThingsAstrolabeMoonFacePower>() })
            {
                AssertTextClean(pwr.Title.GetFormattedText(), $"{pwr.Id.Entry} title ({lang})");
                AssertTextClean(pwr.Description.GetFormattedText(), $"{pwr.Id.Entry} desc ({lang})");
                PowerModel mutPwr = pwr.ToMutable();
                LocString smartLoc = mutPwr.SmartDescription;
                mutPwr.DynamicVars.AddTo(smartLoc);
                smartLoc.Add("OwnerName", astroMonster.Title);
                AssertTextClean(smartLoc.GetFormattedText(), $"{pwr.Id.Entry} smartDesc ({lang})");
            }

            foreach (PowerModel pwr in new PowerModel[]
            {
                ModelDb.Power<ThingsMarginWardPower>(),
                ModelDb.Power<ThingsInkVolleyPower>(),
                ModelDb.Power<ThingsLivingErrataPower>(),
            })
            {
                AssertTextClean(pwr.Title.GetFormattedText(), $"{pwr.Id.Entry} title ({lang})");
                AssertTextClean(pwr.Description.GetFormattedText(), $"{pwr.Id.Entry} desc ({lang})");
                PowerModel mutPwr = pwr.ToMutable();
                LocString smartLoc = mutPwr.SmartDescription;
                mutPwr.DynamicVars.AddTo(smartLoc);
                smartLoc.Add("Amount", pwr is ThingsLivingErrataPower ? 1 : pwr is ThingsMarginWardPower ? 6 : 8);
                smartLoc.Add("OnPlayer", true);
                smartLoc.Add("IsMultiplayer", false);
                smartLoc.Add("PlayerCount", 1);
                smartLoc.Add("OwnerName", p.Character.Title);
                AssertTextClean(smartLoc.GetFormattedText(), $"{pwr.Id.Entry} smartDesc ({lang})");
            }
            LocString marginTrigLoc = new("powers", "THINGS_MARGIN_WARD_POWER.triggeredDescription");
            marginTrigLoc.Add("Amount", ThingsMarginWardPower.DefaultBlockAmount);
            marginTrigLoc.Add("OnPlayer", true);
            marginTrigLoc.Add("IsMultiplayer", false);
            marginTrigLoc.Add("PlayerCount", 1);
            marginTrigLoc.Add("OwnerName", p.Character.Title);
            AssertTextClean(marginTrigLoc.GetFormattedText(), $"THINGS_MARGIN_WARD_POWER triggeredDescription ({lang})");

            EventModel[] instances =
            [
                BeginEventForPlayer<ThingsCrackedArmillary>(p, run),
                BeginEventForPlayer<ThingsFadedMilestone>(p, run),
                BeginEventForPlayer<ThingsHalfStarryNight>(p, run),
                BeginEventForPlayer<ThingsCorridorLantern>(p, run),
                BeginEventForPlayer<ThingsDraftyWindow>(p, run),
                BeginEventForPlayer<ThingsEclipsedSundial>(p, run),
                BeginEventForPlayer<ThingsMisfiledCatalog>(p, run),
                BeginEventForPlayer<ThingsAstrolabeFork>(p, run),
                BeginEventForPlayer<ThingsDawnDuskLine>(p, run),
                BeginEventForPlayer<ThingsMoonphaseWell>(p, run),
                BeginEventForPlayer<ThingsTwinLecterns>(p, run),
                BeginEventForPlayer<ThingsSunDriedMoonlight>(p, run),
            ];
            foreach (EventModel ev in instances)
            {
                AssertTextClean(ev.Title.GetFormattedText(), $"{ev.Id.Entry} title ({lang})");
                AssertTextClean(ev.Description!.GetFormattedText(), $"{ev.Id.Entry} init ({lang})");
                foreach (EventOption opt in ev.CurrentOptions)
                {
                    ev.DynamicVars.AddTo(opt.Title);
                    ev.DynamicVars.AddTo(opt.Description);
                    AssertTextClean(opt.Title.GetFormattedText(), $"{ev.Id.Entry} opt title ({lang})");
                    AssertTextClean(opt.Description.GetFormattedText(), $"{ev.Id.Entry} opt desc ({lang})");
                }
            }

            // Verify all 6 new Journey events (initial pages, prompts, and follow-up pages) in both languages
            RunState newLocRun = SetupTestRun($"j18-loc-{lang}", 1, withAct3Map: true);
            Player np = newLocRun.Players[0];
            RelicModel sampleCommon = ModelDb.AllRelics
                .First(r => r.IsTradable && r.Rarity == RelicRarity.Common)
                .ToMutable();
            np.AddRelicInternal(sampleCommon);
            CardCmd.Upgrade(np.Deck.Cards[0]);
            np.Deck.AddInternal(newLocRun.CreateCard<PommelStrike>(np));
            np.AddPotionInternal(ModelDb.Potion<BlockPotion>().ToMutable());

            var lugEv = BeginEventForPlayer<ThingsLuggageRack>(np, newLocRun);
            var galleyEv = BeginEventForPlayer<ThingsAfterHoursGalley>(np, newLocRun);
            var coalEv = BeginEventForPlayer<ThingsCoalTender>(np, newLocRun);
            var windowEv = BeginEventForPlayer<ThingsOpenSeaWindow>(np, newLocRun);
            var freightEv = BeginEventForPlayer<ThingsUnclaimedFreight>(np, newLocRun);
            var clockEv = BeginEventForPlayer<ThingsBackwardClock>(np, newLocRun);

            EventModel[] newInstances = [lugEv, galleyEv, coalEv, windowEv, freightEv, clockEv];
            foreach (EventModel ev in newInstances)
            {
                AssertTextClean(ev.Title.GetFormattedText(), $"{ev.Id.Entry} title ({lang})");
                AssertTextClean(ev.Description!.GetFormattedText(), $"{ev.Id.Entry} init ({lang})");
                foreach (EventOption opt in ev.CurrentOptions)
                {
                    ev.DynamicVars.AddTo(opt.Title);
                    ev.DynamicVars.AddTo(opt.Description);
                    AssertTextClean(opt.Title.GetFormattedText(), $"{ev.Id.Entry} {opt.TextKey} title ({lang})");
                    AssertTextClean(opt.Description.GetFormattedText(), $"{ev.Id.Entry} {opt.TextKey} desc ({lang})");
                }
            }

            void AssertEventLoc(EventModel ev, string suffix, Action<LocString>? extra = null)
            {
                LocString loc = new("events", $"{ev.Id.Entry}.{suffix}");
                ev.DynamicVars.AddTo(loc);
                extra?.Invoke(loc);
                AssertTextClean(loc.GetFormattedText(), $"{ev.Id.Entry}.{suffix} ({lang})");
            }

            // Luggage Rack prompts & secondary pages
            AssertEventLoc(lugEv, "parcelPrompt");
            AssertEventLoc(lugEv, "downgradePrompt");
            AssertEventLoc(lugEv, "pages.INITIAL.options.SWAP_SUITCASE_LOCKED.title");
            AssertEventLoc(lugEv, "pages.INITIAL.options.SWAP_SUITCASE_LOCKED.description");
            AssertEventLoc(lugEv, "pages.INITIAL.options.OPEN_PARCEL_LOCKED.title");
            AssertEventLoc(lugEv, "pages.INITIAL.options.OPEN_PARCEL_LOCKED.description");
            AssertEventLoc(lugEv, "pages.INITIAL.options.LEAVE.title");
            AssertEventLoc(lugEv, "pages.INITIAL.options.LEAVE.description");
            AssertEventLoc(lugEv, "pages.SELECT_RELIC.description");
            AssertEventLoc(lugEv, "pages.SELECT_RELIC.options.PICK.title", l => l.Add("Relic", sampleCommon.Title.GetFormattedText()));
            AssertEventLoc(lugEv, "pages.SELECT_RELIC.options.PICK.description", l => l.Add("Relic", sampleCommon.Title.GetFormattedText()));
            AssertEventLoc(lugEv, "pages.SELECT_RELIC.options.MORE.title");
            AssertEventLoc(lugEv, "pages.SELECT_RELIC.options.MORE.description", l => { l.Add("Page", 1); l.Add("Pages", 2); });
            AssertEventLoc(lugEv, "pages.SELECT_RELIC.options.BACK.title");
            AssertEventLoc(lugEv, "pages.SELECT_RELIC.options.BACK.description");
            AssertEventLoc(lugEv, "pages.CHOOSE_OFFER.description");
            AssertEventLoc(lugEv, "pages.CHOOSE_OFFER.options.TAKE_SHOP.title");
            AssertEventLoc(lugEv, "pages.CHOOSE_OFFER.options.TAKE_SHOP.description", l => l.Add("SelectedRelic", sampleCommon.Title.GetFormattedText()));
            AssertEventLoc(lugEv, "pages.CHOOSE_OFFER.options.TAKE_RARE.title");
            AssertEventLoc(lugEv, "pages.CHOOSE_OFFER.options.TAKE_RARE.description", l => l.Add("SelectedRelic", sampleCommon.Title.GetFormattedText()));
            AssertEventLoc(lugEv, "pages.CHOOSE_OFFER.options.BACK.title");
            AssertEventLoc(lugEv, "pages.CHOOSE_OFFER.options.BACK.description");
            AssertEventLoc(lugEv, "pages.SWAP_SUITCASE.description");
            AssertEventLoc(lugEv, "pages.OPEN_PARCEL.description");
            AssertEventLoc(lugEv, "pages.ABORTED.description");

            // After-Hours Galley pages
            AssertEventLoc(galleyEv, "pages.INITIAL.options.PACK_CLOCHE_LOCKED.title");
            AssertEventLoc(galleyEv, "pages.INITIAL.options.PACK_CLOCHE_LOCKED.description");
            AssertEventLoc(galleyEv, "pages.PACK_CLOCHE.description");
            AssertEventLoc(galleyEv, "pages.STEAL_STEW.description");
            AssertEventLoc(galleyEv, "pages.ABORTED.description");

            // Coal Tender multi-stage pages & loss line
            AssertEventLoc(coalEv, "loss", l => { l.Add("character", np.Character.Title); l.Add("event", coalEv.Title); });
            AssertEventLoc(coalEv, "pages.INITIAL.options.SHOVEL_1_LOCKED.title");
            AssertEventLoc(coalEv, "pages.INITIAL.options.SHOVEL_1_LOCKED.description");
            AssertEventLoc(coalEv, "pages.STAGE_2.description");
            AssertEventLoc(coalEv, "pages.STAGE_2.options.SHOVEL_2.title");
            AssertEventLoc(coalEv, "pages.STAGE_2.options.SHOVEL_2.description");
            AssertEventLoc(coalEv, "pages.STAGE_2.options.SHOVEL_2_LOCKED.title");
            AssertEventLoc(coalEv, "pages.STAGE_2.options.SHOVEL_2_LOCKED.description");
            AssertEventLoc(coalEv, "pages.STAGE_2.options.STOP.title");
            AssertEventLoc(coalEv, "pages.STAGE_2.options.STOP.description");
            AssertEventLoc(coalEv, "pages.STAGE_3.description");
            AssertEventLoc(coalEv, "pages.STAGE_3.options.SHOVEL_3.title");
            AssertEventLoc(coalEv, "pages.STAGE_3.options.SHOVEL_3.description");
            AssertEventLoc(coalEv, "pages.STAGE_3.options.SHOVEL_3_LOCKED.title");
            AssertEventLoc(coalEv, "pages.STAGE_3.options.SHOVEL_3_LOCKED.description");
            AssertEventLoc(coalEv, "pages.STAGE_3.options.STOP.title");
            AssertEventLoc(coalEv, "pages.STAGE_3.options.STOP.description");
            AssertEventLoc(coalEv, "pages.SHOVEL_3.description");
            AssertEventLoc(coalEv, "pages.STOP.description");
            AssertEventLoc(coalEv, "pages.TAKE_CHARRED.description");
            AssertEventLoc(coalEv, "pages.BURNED.loss");
            AssertEventLoc(coalEv, "pages.ABORTED.description");

            // Open Sea Window prompt & pages
            AssertEventLoc(windowEv, "windPrompt");
            AssertEventLoc(windowEv, "pages.INITIAL.options.LET_WIND_TAKE_LOCKED.title");
            AssertEventLoc(windowEv, "pages.INITIAL.options.LET_WIND_TAKE_LOCKED.description");
            AssertEventLoc(windowEv, "pages.INITIAL.options.HOLD_CORNERS_LOCKED.title");
            AssertEventLoc(windowEv, "pages.INITIAL.options.HOLD_CORNERS_LOCKED.description");
            AssertEventLoc(windowEv, "pages.LET_WIND_TAKE.description");
            AssertEventLoc(windowEv, "pages.HOLD_CORNERS.description");
            AssertEventLoc(windowEv, "pages.ABORTED.description");

            // Unclaimed Freight Page 2 OPENED & finishes
            AssertEventLoc(freightEv, "pages.OPENED.description");
            AssertEventLoc(freightEv, "pages.OPENED.options.TAKE_RELIC.title");
            AssertEventLoc(freightEv, "pages.OPENED.options.TAKE_RELIC.description");
            AssertEventLoc(freightEv, "pages.OPENED.options.LEAVE_CURSED.title");
            AssertEventLoc(freightEv, "pages.OPENED.options.LEAVE_CURSED.description");
            AssertEventLoc(freightEv, "pages.TAKE_RELIC.description");
            AssertEventLoc(freightEv, "pages.LEAVE_CURSED.description");
            AssertEventLoc(freightEv, "pages.ABORTED.description");

            // New locked & fallback keys across updated Journey events
            AssertEventLoc(instances[1], "pages.INITIAL.options.TAKE_POTION.title");
            AssertEventLoc(instances[1], "pages.INITIAL.options.TAKE_POTION.description");
            AssertEventLoc(instances[1], "pages.TAKE_POTION.description");
            AssertEventLoc(instances[8], "pages.INITIAL.options.WALK_THRESHOLD_LOCKED.title");
            AssertEventLoc(instances[8], "pages.INITIAL.options.WALK_THRESHOLD_LOCKED.description");
            AssertEventLoc(instances[9], "pages.INITIAL.options.SCOOP_NEW_MOON_LOCKED.title");
            AssertEventLoc(instances[9], "pages.INITIAL.options.SCOOP_NEW_MOON_LOCKED.description");
            var scaleEv = BeginEventForPlayer<ThingsWeightlessScale>(np, newLocRun);
            AssertEventLoc(scaleEv, "pages.INITIAL.options.LIGHT_PAN_LOCKED.title");
            AssertEventLoc(scaleEv, "pages.INITIAL.options.LIGHT_PAN_LOCKED.description");

            // Backward Clock locked & finish pages
            AssertEventLoc(clockEv, "pages.INITIAL.options.REWIND_CLOCK_LOCKED.title");
            AssertEventLoc(clockEv, "pages.INITIAL.options.REWIND_CLOCK_LOCKED.description");
            AssertEventLoc(clockEv, "pages.INITIAL.options.WIND_FORWARD_LOCKED.title");
            AssertEventLoc(clockEv, "pages.INITIAL.options.WIND_FORWARD_LOCKED.description");
            AssertEventLoc(clockEv, "pages.REWIND_CLOCK.description");
            AssertEventLoc(clockEv, "pages.WIND_FORWARD.description");
            AssertEventLoc(clockEv, "pages.ABORTED.description");

            // Verify all 5 long-arc Quest cards in both languages
            CardModel[] questCardsLoc =
            [
                newLocRun.CreateCard<ThingsBountyNotice>(np),
                newLocRun.CreateCard<ThingsExpressMail>(np),
                newLocRun.CreateCard<ThingsStarBlankQuest>(np),
                newLocRun.CreateCard<ThingsBrokenFinchQuest>(np),
                newLocRun.CreateCard<ThingsStampBookQuest>(np),
            ];
            foreach (CardModel qc in questCardsLoc)
            {
                AssertTextClean(qc.Title, $"{qc.Id.Entry} title ({lang})");
                AssertTextClean(qc.GetDescriptionForPile(PileType.Deck), $"{qc.Id.Entry} deck desc ({lang})");
            }
            var stampCardProg = (ThingsStampBookQuest)questCardsLoc[^1];
            stampCardProg.HasRestStamp = true;
            AssertTextClean(stampCardProg.GetDescriptionForPile(PileType.Deck), $"ThingsStampBookQuest 1/2 desc ({lang})");

            // Verify all 4 custom RestSite options in both languages
            RestSiteOption[] questRestOpts =
            [
                new ThingsForgeStarBlankRestSiteOption(np),
                new ThingsWindFinchRestSiteOption(np),
                new ThingsOverclockFinchRestSiteOption(np),
                new ThingsStampBookRestSiteOption(np),
            ];
            foreach (RestSiteOption ro in questRestOpts)
            {
                AssertTextClean(ro.Title.GetFormattedText(), $"OPTION_{ro.OptionId}.name ({lang})");
                AssertTextClean(ro.Description.GetFormattedText(), $"OPTION_{ro.OptionId}.description ({lang})");
            }
            foreach (string optKey in new[] { "OPTION_THINGS_FORGE_STAR", "OPTION_THINGS_WIND_FINCH", "OPTION_THINGS_OVERCLOCK_FINCH", "OPTION_THINGS_STAMP_BOOK" })
            {
                AssertTextClean(new LocString("rest_site_ui", $"{optKey}.name").GetFormattedText(), $"rest_site_ui {optKey}.name ({lang})");
                AssertTextClean(new LocString("rest_site_ui", $"{optKey}.description").GetFormattedText(), $"rest_site_ui {optKey}.description ({lang})");
            }

            // Verify Clockwork Finch Stage 1 & Stage 2 dynamic descriptions and Stage-aware Overclock RestSite descriptions in both languages
            var finchLoc = (ThingsClockworkFinch)ModelDb.Relic<ThingsClockworkFinch>().ToMutable();
            string finchStage1Desc = finchLoc.DynamicDescription.GetFormattedText();
            AssertTextClean(finchStage1Desc, $"ThingsClockworkFinch stage1 desc ({lang})");
            Assert(finchStage1Desc.Contains(ThingsClockworkFinch.EndTurnDamage.ToString(), StringComparison.Ordinal),
                $"ThingsClockworkFinch stage1 desc contains {ThingsClockworkFinch.EndTurnDamage} ({lang}): {finchStage1Desc}");
            finchLoc.UpgradeStage = ThingsClockworkFinch.StageDefense;
            string finchStage2Desc = finchLoc.DynamicDescription.GetFormattedText();
            AssertTextClean(finchStage2Desc, $"ThingsClockworkFinch stage2 desc ({lang})");
            Assert(finchStage2Desc.Contains(ThingsClockworkFinch.EndTurnDamage.ToString(), StringComparison.Ordinal)
                && finchStage2Desc.Contains(ThingsClockworkFinch.EndTurnBlock.ToString(), StringComparison.Ordinal),
                $"ThingsClockworkFinch stage2 desc contains {ThingsClockworkFinch.EndTurnDamage} and {ThingsClockworkFinch.EndTurnBlock} ({lang}): {finchStage2Desc}");
            Assert(!string.Equals(finchStage1Desc, finchStage2Desc, StringComparison.Ordinal),
                $"ThingsClockworkFinch stage1 and stage2 descriptions differ ({lang})");

            var finchStage2OptLoc = new LocString("rest_site_ui", "OPTION_THINGS_OVERCLOCK_FINCH.descriptionStage2");
            finchStage2OptLoc.Add("Block", ThingsClockworkFinch.EndTurnBlock);
            AssertTextClean(finchStage2OptLoc.GetFormattedText(), $"rest_site_ui OPTION_THINGS_OVERCLOCK_FINCH.descriptionStage2 ({lang})");

            Player finchOptPlayer = Player.CreateForNewRun(ModelDb.Character<Ironclad>(), UnlockState.all, 99);
            var finchForOpt = (ThingsClockworkFinch)ModelDb.Relic<ThingsClockworkFinch>().ToMutable();
            finchOptPlayer.AddRelicInternal(finchForOpt, silent: true);
            var overclockOptLoc = new ThingsOverclockFinchRestSiteOption(finchOptPlayer);
            string overclockStage1To2Desc = overclockOptLoc.Description.GetFormattedText();
            AssertTextClean(overclockStage1To2Desc, $"OPTION_THINGS_OVERCLOCK_FINCH stage1->2 desc ({lang})");
            Assert(overclockStage1To2Desc.Contains(ThingsClockworkFinch.EndTurnBlock.ToString(), StringComparison.Ordinal),
                $"OPTION_THINGS_OVERCLOCK_FINCH stage1->2 desc contains Block={ThingsClockworkFinch.EndTurnBlock} ({lang}): {overclockStage1To2Desc}");
            finchForOpt.UpgradeStage = ThingsClockworkFinch.StageDefense;
            string overclockStage2To3Desc = overclockOptLoc.Description.GetFormattedText();
            AssertTextClean(overclockStage2To3Desc, $"OPTION_THINGS_OVERCLOCK_FINCH stage2->3 desc ({lang})");
            Assert(!string.Equals(overclockStage1To2Desc, overclockStage2To3Desc, StringComparison.Ordinal),
                $"OPTION_THINGS_OVERCLOCK_FINCH stage1->2 and stage2->3 descriptions differ ({lang})");

            // Verify all 5 long-arc Quest events (all initial options & outcome pages) in both languages
            var bountyEv = BeginEventForPlayer<ThingsBountyPoster>(np, newLocRun);
            var mailEv = BeginEventForPlayer<ThingsRegisteredMail>(np, newLocRun);
            var starEv = BeginEventForPlayer<ThingsStarBlank>(np, newLocRun);
            var finchEv = BeginEventForPlayer<ThingsClockworkFinchEvent>(np, newLocRun);
            var stampEv = BeginEventForPlayer<ThingsStampBookEvent>(np, newLocRun);
            foreach (EventModel qev in new EventModel[] { bountyEv, mailEv, starEv, finchEv, stampEv })
            {
                AssertTextClean(qev.Title.GetFormattedText(), $"{qev.Id.Entry} title ({lang})");
                AssertTextClean(qev.Description!.GetFormattedText(), $"{qev.Id.Entry} init ({lang})");
                foreach (EventOption opt in qev.CurrentOptions)
                {
                    qev.DynamicVars.AddTo(opt.Title);
                    qev.DynamicVars.AddTo(opt.Description);
                    AssertTextClean(opt.Title.GetFormattedText(), $"{qev.Id.Entry} {opt.TextKey} title ({lang})");
                    AssertTextClean(opt.Description.GetFormattedText(), $"{qev.Id.Entry} {opt.TextKey} desc ({lang})");
                }
            }

            // Verify Star Blank copy reflects random forging (随机 / random) rather than 3选1
            string starQuestDesc = questCardsLoc[2].GetDescriptionForPile(PileType.Deck);
            string forgeOptDesc = questRestOpts[0].Description.GetFormattedText();
            string starTakeOptDesc = starEv.CurrentOptions[0].Description.GetFormattedText();
            if (lang == "zhs")
            {
                Assert(starQuestDesc.Contains("随机", StringComparison.Ordinal)
                    && !starQuestDesc.Contains("3选1", StringComparison.Ordinal)
                    && !starQuestDesc.Contains("三选一", StringComparison.Ordinal),
                    $"ThingsStarBlankQuest zhs desc uses 随机 (not 3选1): {starQuestDesc}");
                Assert(forgeOptDesc.Contains("随机", StringComparison.Ordinal)
                    && !forgeOptDesc.Contains("3选1", StringComparison.Ordinal)
                    && !forgeOptDesc.Contains("三选一", StringComparison.Ordinal),
                    $"OPTION_THINGS_FORGE_STAR zhs desc uses 随机 (not 3选1): {forgeOptDesc}");
                Assert(starTakeOptDesc.Contains("随机", StringComparison.Ordinal)
                    && !starTakeOptDesc.Contains("3选1", StringComparison.Ordinal)
                    && !starTakeOptDesc.Contains("三选一", StringComparison.Ordinal),
                    $"ThingsStarBlank TAKE_BLANK zhs desc uses 随机 (not 3选1): {starTakeOptDesc}");
            }
            else
            {
                Assert(starQuestDesc.Contains("random", StringComparison.OrdinalIgnoreCase),
                    $"ThingsStarBlankQuest eng desc mentions random: {starQuestDesc}");
                Assert(forgeOptDesc.Contains("random", StringComparison.OrdinalIgnoreCase),
                    $"OPTION_THINGS_FORGE_STAR eng desc mentions random: {forgeOptDesc}");
                Assert(starTakeOptDesc.Contains("random", StringComparison.OrdinalIgnoreCase),
                    $"ThingsStarBlank TAKE_BLANK eng desc mentions random: {starTakeOptDesc}");
            }

            AssertEventLoc(bountyEv, "pages.TEAR_POSTER.description");
            AssertEventLoc(bountyEv, "pages.TAKE_DEPOSIT.description");
            AssertEventLoc(bountyEv, "pages.ABORTED.description");

            AssertEventLoc(mailEv, "pages.ACCEPT_DELIVERY.description");
            AssertEventLoc(mailEv, "pages.OPEN_MAIL.description");
            AssertEventLoc(mailEv, "pages.ABORTED.description");

            AssertEventLoc(starEv, "pages.INITIAL.options.SHATTER_SCRAP_LOCKED.title");
            AssertEventLoc(starEv, "pages.INITIAL.options.SHATTER_SCRAP_LOCKED.description");
            AssertEventLoc(starEv, "pages.TAKE_BLANK.description");
            AssertEventLoc(starEv, "pages.SHATTER_SCRAP.description");
            AssertEventLoc(starEv, "pages.ABORTED.description");

            AssertEventLoc(finchEv, "pages.TAKE_FINCH.description");
            AssertEventLoc(finchEv, "pages.STRIP_GEARS.description");
            AssertEventLoc(finchEv, "pages.ABORTED.description");

            AssertEventLoc(stampEv, "removePrompt");
            AssertEventLoc(stampEv, "pages.INITIAL.options.TEAR_PAGE_LOCKED.title");
            AssertEventLoc(stampEv, "pages.INITIAL.options.TEAR_PAGE_LOCKED.description");
            AssertEventLoc(stampEv, "pages.TAKE_BOOK.description");
            AssertEventLoc(stampEv, "pages.TEAR_PAGE.description");
            AssertEventLoc(stampEv, "pages.ABORTED.description");

            var binderyEv = BeginEventForPlayer<ThingsRotatingBindery>(np, newLocRun);
            AssertTextClean(binderyEv.Title.GetFormattedText(), $"ThingsRotatingBindery title ({lang})");
            AssertTextClean(binderyEv.Description!.GetFormattedText(), $"ThingsRotatingBindery init ({lang})");
            foreach (EventOption opt in binderyEv.CurrentOptions)
            {
                binderyEv.DynamicVars.AddTo(opt.Title);
                binderyEv.DynamicVars.AddTo(opt.Description);
                AssertTextClean(opt.Title.GetFormattedText(), $"ThingsRotatingBindery {opt.TextKey} title ({lang})");
                AssertTextClean(opt.Description.GetFormattedText(), $"ThingsRotatingBindery {opt.TextKey} desc ({lang})");
            }
            AssertEventLoc(binderyEv, "removePrompt");
            AssertEventLoc(binderyEv, "pages.INITIAL.options.GUILLOTINE_LOCKED.title");
            AssertEventLoc(binderyEv, "pages.INITIAL.options.GUILLOTINE_LOCKED.description");
            AssertEventLoc(binderyEv, "pages.CHOOSE_TYPE.description");
            foreach (string typeOpt in new[] { "ATTACK", "SKILL", "POWER" })
            {
                AssertEventLoc(binderyEv, $"pages.CHOOSE_TYPE.options.{typeOpt}.title");
                AssertEventLoc(binderyEv, $"pages.CHOOSE_TYPE.options.{typeOpt}.description");
            }
            AssertEventLoc(binderyEv, "pages.CHOOSE_STAMP.description");
            foreach (string stampOpt in new[]
            {
                "TWIN_PRESS", "BLOTTER", "BOOKMARK", "GILT_EDGE",
                "MARGIN_NOTES", "VELLUM_FOLD", "QUICK_INDEX", "BRASS_CLASP",
                "MARGIN_WARD", "INK_VOLLEY", "LIVING_ERRATA", "PLATING_SEAL",
            })
            {
                AssertEventLoc(binderyEv, $"pages.CHOOSE_STAMP.options.{stampOpt}.title");
                AssertEventLoc(binderyEv, $"pages.CHOOSE_STAMP.options.{stampOpt}.description");
            }
            AssertEventLoc(binderyEv, "pages.DONE.description");
            AssertEventLoc(binderyEv, "pages.GUILLOTINE_DONE.description");
            AssertEventLoc(binderyEv, "pages.GUILLOTINE_CURSE.description");
            AssertEventLoc(binderyEv, "pages.ABORTED.description");

            // Starlight Bar Car & 12 Cocktails
            var barEv = BeginEventForPlayer<ThingsStarlightBarCar>(np, newLocRun);
            AssertTextClean(barEv.Title.GetFormattedText(), $"ThingsStarlightBarCar title ({lang})");
            AssertTextClean(barEv.Description!.GetFormattedText(), $"ThingsStarlightBarCar init ({lang})");
            foreach (EventOption opt in barEv.CurrentOptions)
            {
                barEv.DynamicVars.AddTo(opt.Title);
                barEv.DynamicVars.AddTo(opt.Description);
                AssertTextClean(opt.Title.GetFormattedText(), $"ThingsStarlightBarCar {opt.TextKey} title ({lang})");
                AssertTextClean(opt.Description.GetFormattedText(), $"ThingsStarlightBarCar {opt.TextKey} desc ({lang})");
            }
            AssertEventLoc(barEv, "pages.INITIAL.options.MIX_COCKTAIL_LOCKED.title");
            AssertEventLoc(barEv, "pages.INITIAL.options.MIX_COCKTAIL_LOCKED.description");
            AssertEventLoc(barEv, "pages.CHOOSE_BASE.description");
            foreach (string baseOpt in new[] { "SUN_RUM", "TIDE_GIN", "ABYSS_ABSINTHE" })
            {
                AssertEventLoc(barEv, $"pages.CHOOSE_BASE.options.{baseOpt}.title");
                AssertEventLoc(barEv, $"pages.CHOOSE_BASE.options.{baseOpt}.description");
            }
            AssertEventLoc(barEv, "pages.CHOOSE_GARNISH.description");
            foreach (string garnishOpt in new[] { "MOLTEN_CHILI", "MIST_ICE", "STAR_SUGAR", "AMBER_HONEY" })
            {
                AssertEventLoc(barEv, $"pages.CHOOSE_GARNISH.options.{garnishOpt}.title");
                AssertEventLoc(barEv, $"pages.CHOOSE_GARNISH.options.{garnishOpt}.description");
            }
            AssertEventLoc(barEv, "pages.MIXED.description");
            AssertEventLoc(barEv, "pages.SOBER_SODA.description");
            AssertEventLoc(barEv, "pages.SOBER_SODA_HEAL.description");

            // Sea-Signal Switchbox, 2 Event Relics, & 13 Event Potions
            var switchEv = BeginEventForPlayer<ThingsSeaSignalSwitchbox>(np, newLocRun);
            AssertTextClean(switchEv.Title.GetFormattedText(), $"ThingsSeaSignalSwitchbox title ({lang})");
            AssertTextClean(switchEv.Description!.GetFormattedText(), $"ThingsSeaSignalSwitchbox init ({lang})");
            foreach (EventOption opt in switchEv.CurrentOptions)
            {
                switchEv.DynamicVars.AddTo(opt.Title);
                switchEv.DynamicVars.AddTo(opt.Description);
                AssertTextClean(opt.Title.GetFormattedText(), $"ThingsSeaSignalSwitchbox {opt.TextKey} title ({lang})");
                AssertTextClean(opt.Description.GetFormattedText(), $"ThingsSeaSignalSwitchbox {opt.TextKey} desc ({lang})");
            }
            foreach (string key in new[]
            {
                "pages.INITIAL.options.RED_LEVER.title",
                "pages.INITIAL.options.RED_LEVER.description",
                "pages.INITIAL.options.RED_LEVER_LOCKED.title",
                "pages.INITIAL.options.RED_LEVER_LOCKED.description",
                "pages.INITIAL.options.BLUE_LEVER.title",
                "pages.INITIAL.options.BLUE_LEVER.description",
                "pages.INITIAL.options.BLUE_LEVER_LOCKED.title",
                "pages.INITIAL.options.BLUE_LEVER_LOCKED.description",
                "pages.INITIAL.options.GOLD_LEVER.title",
                "pages.INITIAL.options.GOLD_LEVER.description",
                "pages.RED_DONE.description",
                "pages.BLUE_DONE.description",
                "pages.GOLD_DONE.description",
            })
            {
                AssertEventLoc(switchEv, key);
            }

            foreach (RelicModel newRel in new RelicModel[]
            {
                ModelDb.Relic<ThingsOverrunTicket>().ToMutable(),
                ModelDb.Relic<ThingsStarRailTimetable>().ToMutable(),
            })
            {
                AssertTextClean(newRel.Title.GetFormattedText(), $"{newRel.Id.Entry} title ({lang})");
                AssertTextClean(newRel.DynamicDescription.GetFormattedText(), $"{newRel.Id.Entry} desc ({lang})");
                AssertTextClean(newRel.Flavor.GetFormattedText(), $"{newRel.Id.Entry} flavor ({lang})");
            }

            foreach (PotionModel newPot in new PotionModel[]
            {
                ModelDb.Potion<ThingsSignalSmokePotion>(),
                ModelDb.Potion<ThingsCocktailRumChili>(),
                ModelDb.Potion<ThingsCocktailRumIce>(),
                ModelDb.Potion<ThingsCocktailRumSugar>(),
                ModelDb.Potion<ThingsCocktailRumHoney>(),
                ModelDb.Potion<ThingsCocktailGinChili>(),
                ModelDb.Potion<ThingsCocktailGinIce>(),
                ModelDb.Potion<ThingsCocktailGinSugar>(),
                ModelDb.Potion<ThingsCocktailGinHoney>(),
                ModelDb.Potion<ThingsCocktailAbsintheChili>(),
                ModelDb.Potion<ThingsCocktailAbsintheIce>(),
                ModelDb.Potion<ThingsCocktailAbsintheSugar>(),
                ModelDb.Potion<ThingsCocktailAbsintheHoney>(),
            })
            {
                AssertTextClean(newPot.Title.GetFormattedText(), $"{newPot.Id.Entry} title ({lang})");
                AssertTextClean(newPot.DynamicDescription.GetFormattedText(), $"{newPot.Id.Entry} desc ({lang})");
            }
        }

        SaveManager.Instance.SettingsSave.Language = "zhs";
        LocManager.Initialize();
    }

    private async Task VerifyCrackedArmillaryAndRingAsync()
    {
        // Option 1: Daylight heals 30% MaxHP and upgrades an Attack
        RunState run1 = SetupTestRun("arm-1");
        Player p1 = run1.Players[0];
        p1.Creature.SetCurrentHpInternal(20);
        int expectedHeal = ThingsCrackedArmillary.ComputeDaylightHeal(p1);
        var ev1 = BeginEventForPlayer<ThingsCrackedArmillary>(p1, run1);
        Assert(ev1.CurrentOptions.Count == 2
            && ev1.CurrentOptions[0].TextKey.EndsWith(".DAYLIGHT", StringComparison.Ordinal)
            && ev1.CurrentOptions[1].TextKey.EndsWith(".NIGHTFALL", StringComparison.Ordinal),
            "CrackedArmillary exposes 2 options (DAYLIGHT, NIGHTFALL)");
        await ev1.CurrentOptions[0].Chosen();
        Assert(ev1.IsFinished, "Armillary Daylight finishes");
        Assert(p1.Creature.CurrentHp == 20 + expectedHeal, $"Armillary Daylight healed exact {expectedHeal}");
        Assert(p1.Deck.Cards.Any(c => c.Type == CardType.Attack && c.IsUpgraded), "Armillary Daylight upgraded an Attack");

        // Option 2: Nightfall deals fixed 10 unblockable damage and grants ThingsEccentricRing (Turn 2 +1 Energy & +1 Draw)
        Assert(ThingsCrackedArmillary.NightfallDamage == 10,
            $"CrackedArmillary.NightfallDamage == 10 (got {ThingsCrackedArmillary.NightfallDamage})");
        RunState run2 = SetupTestRun("arm-2");
        Player p2 = run2.Players[0];
        int hpBefore2 = p2.Creature.CurrentHp;
        var ev2 = BeginEventForPlayer<ThingsCrackedArmillary>(p2, run2);
        await ev2.CurrentOptions[1].Chosen();
        Assert(ev2.IsFinished, "Armillary Nightfall finishes");
        Assert(p2.Creature.CurrentHp == hpBefore2 - ThingsCrackedArmillary.NightfallDamage,
            $"Armillary Nightfall dealt exact {ThingsCrackedArmillary.NightfallDamage} damage");
        Assert(p2.Relics.Any(r => r is ThingsEccentricRing), "Armillary Nightfall grants ThingsEccentricRing");
        var ring = p2.Relics.OfType<ThingsEccentricRing>().First();
        var (combat, _, cp) = StartSimpleCombat(run2);
        SetTurnNumber(combat, cp, 1);
        Assert(ring.ModifyHandDraw(cp, 5m) == 5m, "EccentricRing does not add draw on Turn 1");
        SetTurnNumber(combat, cp, 2);
        Assert(ring.ModifyHandDraw(cp, 5m) == 6m, "EccentricRing adds +1 draw on Turn 2");
        int energyBefore = cp.PlayerCombatState!.Energy;
        await ring.AfterSideTurnStart(CombatSide.Player, [cp.Creature], combat);
        Assert(cp.PlayerCombatState.Energy == energyBefore + 1, "EccentricRing adds +1 energy on Turn 2");
        DeactivateSyntheticCombat();

        // Option 2 lethal protection -> kills player and finishes via NIGHTFALL.loss without granting relic
        RunState run3 = SetupTestRun("arm-3-lethal");
        Player p3 = run3.Players[0];
        p3.Creature.SetCurrentHpInternal(5);
        var ev3 = BeginEventForPlayer<ThingsCrackedArmillary>(p3, run3);
        await ev3.CurrentOptions[1].Chosen();
        Assert(p3.Creature.IsDead && ev3.IsFinished && !p3.Relics.Any(r => r is ThingsEccentricRing),
            "Armillary lethal Nightfall kills player and finishes via NIGHTFALL.loss without granting EccentricRing");
        AssertTextClean(ev3.Description!.GetFormattedText(), "CrackedArmillary NIGHTFALL.loss text");
    }

    private async Task VerifyFadedMilestoneAsync()
    {
        // Bare starter deck (0 potions, 0 upgraded cards) -> both primaries locked and 3rd fallback TAKE_POTION appears
        RunState run1 = SetupTestRun("mile-1");
        Player p1 = run1.Players[0];
        var evLocked = BeginEventForPlayer<ThingsFadedMilestone>(p1, run1);
        Assert(evLocked.CurrentOptions.Count == 3
            && evLocked.CurrentOptions[0].IsLocked
            && evLocked.CurrentOptions[1].IsLocked
            && !evLocked.CurrentOptions[2].IsLocked
            && evLocked.CurrentOptions[2].TextKey.EndsWith(".TAKE_POTION", StringComparison.Ordinal),
            "FadedMilestone exposes conditional TAKE_POTION fallback only when both primary options are locked");

        // With >= 1 potion -> 2 options only (no fallback), REPACK discards old and refills all slots with >= 1 Rare
        await PotionCmd.TryToProcure(ModelDb.Potion<BlockPotion>().ToMutable(), p1);
        var ev1 = BeginEventForPlayer<ThingsFadedMilestone>(p1, run1);
        Assert(ev1.CurrentOptions.Count == 2 && !ev1.CurrentOptions[0].IsLocked,
            "FadedMilestone exposes 2 options (REPACK, CARVE_NAME) when holding >= 1 potion");
        await ev1.CurrentOptions[0].Chosen();
        Assert(ev1.IsFinished, "FadedMilestone Repack finishes");
        Assert(p1.Potions.Count() == p1.MaxPotionCount, $"Repack filled all {p1.MaxPotionCount} potion slots");
        Assert(p1.Potions.Any(pot => pot.Rarity == PotionRarity.Rare), "Repack guaranteed at least 1 Rare potion");

        // Option 2: With upgraded card -> 2 options only, Downgrade 1 upgraded card -> +140 Gold +15 HP
        RunState run2 = SetupTestRun("mile-2");
        Player p2 = run2.Players[0];
        p2.Creature.SetCurrentHpInternal(40);
        int goldBefore = p2.Gold;
        CardModel upg = p2.Deck.Cards[0];
        CardCmd.Upgrade(upg);
        var ev2 = BeginEventForPlayer<ThingsFadedMilestone>(p2, run2);
        Assert(ev2.CurrentOptions.Count == 2 && !ev2.CurrentOptions[1].IsLocked,
            "FadedMilestone exposes 2 options and unlocks CarveName with upgraded card");
        using (ProbeRuntimeApi.UseSelector(new ProbeCardSelector(0)))
            await ev2.CurrentOptions[1].Chosen();
        Assert(ev2.IsFinished && !upg.IsUpgraded, "CarveName downgraded chosen card");
        Assert(p2.Gold == goldBefore + ThingsFadedMilestone.CarveGold, "CarveName granted +140 Gold");
        Assert(p2.Creature.CurrentHp == 40 + ThingsFadedMilestone.CarveHeal, "CarveName healed +15 HP");

        // Conditional fallback Option 3 (TAKE_POTION): grants 1 random potion cleanly when both primaries locked
        RunState run3 = SetupTestRun("mile-3");
        Player p3 = run3.Players[0];
        var ev3 = BeginEventForPlayer<ThingsFadedMilestone>(p3, run3);
        Assert(ev3.CurrentOptions.Count == 3
            && ev3.CurrentOptions[2].TextKey.EndsWith(".TAKE_POTION", StringComparison.Ordinal),
            "FadedMilestone exposes TAKE_POTION when !canRepack && !hasUpgraded");
        await ev3.CurrentOptions[2].Chosen();
        Assert(ev3.IsFinished && p3.Potions.Count() == 1,
            "TakePotion fallback granted 1 random potion cleanly");
    }

    private async Task VerifyHalfStarryNightAndWetPaintAsync()
    {
        // Option 1: Remove 1 card, pick 1 of 3 Upgraded Uncommon/Rare, obtain ThingsWetOilPaint -> Turn 1 scribbles 2 Hand cards & washes off
        RunState run1 = SetupTestRun("star-1");
        Player p1 = run1.Players[0];
        int deckBefore = p1.Deck.Cards.Count;
        var ev1 = BeginEventForPlayer<ThingsHalfStarryNight>(p1, run1);
        Assert(ev1.CurrentOptions.Count == 2
            && ev1.CurrentOptions[0].TextKey.EndsWith(".OVERPAINT", StringComparison.Ordinal)
            && ev1.CurrentOptions[1].TextKey.EndsWith(".TAKE_CANVAS", StringComparison.Ordinal),
            "HalfStarryNight exposes 2 options (OVERPAINT, TAKE_CANVAS)");
        var sel = new ProbeCardSelector(0);
        using (ProbeRuntimeApi.UseSelector(sel))
            await ev1.CurrentOptions[0].Chosen();
        Assert(ev1.IsFinished && p1.Deck.Cards.Count == deckBefore, "Overpaint removed 1 and added 1 upgraded high-tier card");
        CardModel added = p1.Deck.Cards[^1];
        Assert(added.IsUpgraded && added.Rarity is CardRarity.Uncommon or CardRarity.Rare, "Overpaint card is Upgraded Uncommon/Rare");
        var paint = p1.Relics.OfType<ThingsWetOilPaint>().FirstOrDefault();
        Assert(paint != null && !paint.IsUsedUp && paint.RemainingCombats == 1, "Overpaint granted ThingsWetOilPaint");

        var (combatPaint, room, cp) = StartSimpleCombat(run1);
        SetTurnNumber(combatPaint, cp, 1);
        await CardPileCmd.Draw(new ThrowingPlayerChoiceContext(), 5, cp);
        await paint!.AfterPlayerTurnStartLate(new ThrowingPlayerChoiceContext(), cp);
        int scribbledCount = cp.PlayerCombatState!.Hand.Cards.Count(c => c.Affliction is ThingsScribbled);
        Assert(scribbledCount == 2, $"WetOilPaint scribbled 2 opening Hand cards (got {scribbledCount})");
        await paint.BeforeFlush(new ThrowingPlayerChoiceContext(), cp);
        Assert(cp.PlayerCombatState.Hand.Cards.All(c => c.Affliction is not ThingsScribbled), "WetOilPaint washes off scribbled cards on flush");
        await paint.AfterCombatEnd(room);
        Assert(paint.IsUsedUp && paint.RemainingCombats == 0, "WetOilPaint expires cleanly after 1 combat");
        DeactivateSyntheticCombat();

        // Option 2: Colorless 3-card reward
        RunState run2 = SetupTestRun("star-2");
        Player p2 = run2.Players[0];
        var ev2 = BeginEventForPlayer<ThingsHalfStarryNight>(p2, run2);
        var csel = new ProbeCardSelector(0);
        using (ProbeRuntimeApi.UseSelector(csel))
            await ev2.CurrentOptions[1].Chosen();
        Assert(ev2.IsFinished, "TakeCanvas finished cleanly");
    }

    private async Task VerifyCorridorLanternAndRelicsAsync()
    {
        // Option 1: Upgrade 2 cards + ThingsEmberLampOil -> Turn 1 sets 2 cards Aflame(3), no forced Retain,
        // persists per-card Amount across Discard/Draw without decrementing outside Hand, and exhausts on hitting 0
        RunState run1 = SetupTestRun("lant-1");
        Player p1 = run1.Players[0];
        var ev1 = BeginEventForPlayer<ThingsCorridorLantern>(p1, run1);
        Assert(ev1.CurrentOptions.Count == 2
            && ev1.CurrentOptions[0].TextKey.EndsWith(".TEMPER_CARDS", StringComparison.Ordinal)
            && ev1.CurrentOptions[1].TextKey.EndsWith(".BURN_OLD_PAGE", StringComparison.Ordinal),
            "CorridorLantern exposes 2 options (TEMPER_CARDS, BURN_OLD_PAGE) on normal deck");
        using (ProbeRuntimeApi.UseSelector(new ProbeMultiCardSelector(2)))
            await ev1.CurrentOptions[0].Chosen();
        Assert(ev1.IsFinished && p1.Deck.Cards.Count(c => c.IsUpgraded) == 2, "TemperCards upgraded 2 chosen cards");
        var oil = p1.Relics.OfType<ThingsEmberLampOil>().FirstOrDefault();
        Assert(oil != null && oil.RemainingCombats == 1, "TemperCards granted ThingsEmberLampOil");

        var (combat1, room1, cp1) = StartSimpleCombat(run1);
        SetTurnNumber(combat1, cp1, 1);
        await CardPileCmd.Draw(new ThrowingPlayerChoiceContext(), 5, cp1);
        await oil!.AfterPlayerTurnStartLate(new ThrowingPlayerChoiceContext(), cp1);
        CardModel[] aflameCards = cp1.PlayerCombatState!.Hand.Cards.Where(c => c.Affliction is ThingsAflame).ToArray();
        Assert(aflameCards.Length == 2, $"EmberLampOil ignited 2 Hand cards (got {aflameCards.Length})");
        Assert(aflameCards.All(c => c.Affliction is ThingsAflame { Amount: ThingsEmberLampOil.EmberTicks }),
            $"EmberLampOil Aflame cards start at Amount={ThingsEmberLampOil.EmberTicks}");
        Assert(oil.DisplayAmount == ThingsEmberLampOil.EmberTicks,
            $"EmberLampOil DisplayAmount starts at {ThingsEmberLampOil.EmberTicks} (got {oil.DisplayAmount})");
        await oil.BeforeFlush(new ThrowingPlayerChoiceContext(), cp1);
        Assert(aflameCards.All(c => !c.ShouldRetainThisTurn), "EmberLampOil does NOT force Retain on BeforeFlush");

        // 1st play ticks both Hand cards 3 -> 2; flush first card to Discard and confirm independent per-card countdown
        CardModel firstAflame = aflameCards[0];
        CardModel secondAflame = aflameCards[1];
        CardModel nonAflame = cp1.PlayerCombatState.Hand.Cards.First(c => c.Affliction is not ThingsAflame);
        await oil.AfterCardPlayed(new ThrowingPlayerChoiceContext(), MakePlay(nonAflame));
        Assert(firstAflame.Affliction is ThingsAflame { Amount: 2 } && secondAflame.Affliction is ThingsAflame { Amount: 2 },
            "1st play decrements both EmberLampOil Aflame cards 3 -> 2");
        Assert(oil.DisplayAmount == 2, $"EmberLampOil DisplayAmount updates to 2 (got {oil.DisplayAmount})");

        await CardPileCmd.Add(firstAflame, PileType.Discard);
        Assert(firstAflame.Affliction is ThingsAflame { Amount: 2 },
            "EmberLampOil Aflame card keeps Amount=2 in Discard");

        await oil.AfterCardPlayed(new ThrowingPlayerChoiceContext(), MakePlay(nonAflame));
        Assert(secondAflame.Affliction is ThingsAflame { Amount: 1 },
            "2nd play decrements in-Hand EmberLampOil card 2 -> 1");
        Assert(firstAflame.Affliction is ThingsAflame { Amount: 2 },
            "EmberLampOil Aflame card in Discard does NOT decrement on play");
        Assert(oil.DisplayAmount == 1, $"EmberLampOil DisplayAmount prefers min in Hand=1 (got {oil.DisplayAmount})");

        await oil.AfterCardPlayed(new ThrowingPlayerChoiceContext(), MakePlay(nonAflame));
        Assert(secondAflame.Pile?.Type == PileType.Exhaust && secondAflame.Affliction == null,
            "3rd play exhausts in-Hand EmberLampOil card cleanly");
        Assert(firstAflame.Affliction is ThingsAflame { Amount: 2 },
            "Discard EmberLampOil card stays Aflame(2) after Hand card exhausts");
        Assert(oil.DisplayAmount == 2, $"EmberLampOil DisplayAmount falls back to min in cycle=2 (got {oil.DisplayAmount})");

        await CardPileCmd.Add(firstAflame, PileType.Draw);
        Assert(firstAflame.Affliction is ThingsAflame { Amount: 2 },
            "EmberLampOil Aflame card keeps Amount=2 in Draw");
        await CardPileCmd.Add(firstAflame, PileType.Hand);
        Assert(firstAflame.Affliction is ThingsAflame { Amount: 2 },
            "EmberLampOil Aflame card keeps exact Amount=2 upon redraw to Hand");
        await oil.AfterCardPlayed(new ThrowingPlayerChoiceContext(), MakePlay(nonAflame));
        Assert(firstAflame.Affliction is ThingsAflame { Amount: 1 },
            "Redrawn EmberLampOil card resumes countdown 2 -> 1");
        await oil.AfterCardPlayed(new ThrowingPlayerChoiceContext(), MakePlay(nonAflame));
        Assert(firstAflame.Pile?.Type == PileType.Exhaust && firstAflame.Affliction == null,
            "Redrawn EmberLampOil card exhausts cleanly on final play");
        Assert(cp1.PlayerCombatState.ExhaustPile.Cards.Count >= 2, "EmberLampOil exhausted both Aflame cards");
        Assert(oil.DisplayAmount == oil.RemainingCombats,
            $"EmberLampOil DisplayAmount returns to RemainingCombats once all Aflame cards clear (got {oil.DisplayAmount})");
        await oil.AfterCombatEnd(room1);
        Assert(oil.IsUsedUp, "EmberLampOil expires after 1 combat");
        DeactivateSyntheticCombat();

        // Option 2: Remove 1 card + ThingsEverlitWick (2 combats: Turn 1 +12 Block +2 Draw)
        RunState run2 = SetupTestRun("lant-2");
        Player p2 = run2.Players[0];
        int deckBefore = p2.Deck.Cards.Count;
        var ev2 = BeginEventForPlayer<ThingsCorridorLantern>(p2, run2);
        Assert(ev2.CurrentOptions.Count == 2, "CorridorLantern has 2 options when removable cards exist");
        using (ProbeRuntimeApi.UseSelector(new ProbeCardSelector(0)))
            await ev2.CurrentOptions[1].Chosen();
        Assert(ev2.IsFinished && p2.Deck.Cards.Count == deckBefore - 1, "BurnOldPage removed 1 card");
        var wick = p2.Relics.OfType<ThingsEverlitWick>().FirstOrDefault();
        Assert(wick != null && wick.RemainingCombats == 2, "BurnOldPage granted ThingsEverlitWick (2 combats)");

        var (combat2, room2, cp2) = StartSimpleCombat(run2);
        SetTurnNumber(combat2, cp2, 1);
        Assert(wick!.ModifyHandDraw(cp2, 5m) == 7m, "EverlitWick adds +2 Draw on Turn 1");
        await wick.AfterSideTurnStart(CombatSide.Player, [cp2.Creature], combat2);
        Assert(cp2.Creature.Block == ThingsEverlitWick.BlockAmount, "EverlitWick grants +12 Block on Turn 1");
        await wick.AfterCombatEnd(room2);
        Assert(wick.RemainingCombats == 1 && !wick.IsUsedUp, "EverlitWick decrements to 1 combat left");
        DeactivateSyntheticCombat();

        // Partial-lock check (0 upgradable, still removable): WARM_HANDS must NOT appear
        RunState runPartial = SetupTestRun("lant-partial");
        Player pPartial = runPartial.Players[0];
        foreach (CardModel c in pPartial.Deck.Cards.Where(c => c.IsUpgradable))
            CardCmd.Upgrade(c);
        var evPartial = BeginEventForPlayer<ThingsCorridorLantern>(pPartial, runPartial);
        Assert(evPartial.CurrentOptions.Count == 2
            && evPartial.CurrentOptions[0].IsLocked
            && !evPartial.CurrentOptions[1].IsLocked,
            "CorridorLantern does NOT expose WarmHands when only TEMPER_CARDS is locked");

        // Option 3: Warm Hands ONLY appears when BOTH primary options are locked (0 upgradable & 0 removable)
        RunState run3 = SetupTestRun("lant-3");
        Player p3 = run3.Players[0];
        foreach (CardModel c in p3.Deck.Cards.Where(c => c.IsRemovable).ToArray())
            await CardPileCmd.RemoveFromDeck(c);
        p3.Creature.SetCurrentHpInternal(20);
        int expectedHeal = ThingsCorridorLantern.ComputeWarmHeal(p3);
        var ev3 = BeginEventForPlayer<ThingsCorridorLantern>(p3, run3);
        Assert(ev3.CurrentOptions.Count == 3
            && ev3.CurrentOptions[0].IsLocked
            && ev3.CurrentOptions[1].IsLocked
            && !ev3.CurrentOptions[2].IsLocked
            && ev3.CurrentOptions[2].TextKey.EndsWith(".WARM_HANDS", StringComparison.Ordinal),
            "CorridorLantern exposes WarmHands fallback only when both primary options are locked");
        await ev3.CurrentOptions[2].Chosen();
        Assert(ev3.IsFinished && p3.Creature.CurrentHp == 20 + expectedHeal, $"WarmHands healed {expectedHeal}");
    }

    private async Task VerifyDraftyWindowAndPermafrostAsync()
    {
        // Verify EXACTLY 2 options (no Leave option!) and fixed FrostDamage == 12
        Assert(ThingsDraftyWindow.FrostDamage == 12,
            $"ThingsDraftyWindow.FrostDamage == 12 (got {ThingsDraftyWindow.FrostDamage})");
        RunState run1 = SetupTestRun("win-1");
        Player p1 = run1.Players[0];
        CardModel strike = p1.Deck.Cards.First(c => c is StrikeIronclad);
        CardCmd.Upgrade(strike);
        int hpBefore = p1.Creature.CurrentHp;
        int deckBefore = p1.Deck.Cards.Count;
        var ev1 = BeginEventForPlayer<ThingsDraftyWindow>(p1, run1);
        Assert(ev1.CurrentOptions.Count == 2, $"DraftyWindow has EXACTLY 2 options (got {ev1.CurrentOptions.Count})");

        using (ProbeRuntimeApi.UseSelector(new ProbeCardSelector(targetPredicate: c => ReferenceEquals(c, strike))))
            await ev1.CurrentOptions[0].Chosen();
        Assert(ev1.IsFinished, "FrostRubbing finished");
        Assert(p1.Creature.CurrentHp == hpBefore - ThingsDraftyWindow.FrostDamage,
            $"FrostRubbing dealt fixed {ThingsDraftyWindow.FrostDamage} damage");
        CardModel duplicatedCopy = p1.Deck.Cards[^1];
        Assert(p1.Deck.Cards.Count == deckBefore + 1
            && duplicatedCopy.IsUpgraded
            && duplicatedCopy.Id == strike.Id
            && duplicatedCopy.Enchantment is ThingsPermafrost
            && strike.Enchantment == null,
            "FrostRubbing duplicated chosen card with Upgrade preserved and enchanted the copy with ThingsPermafrost");

        // Option 2: Permanently enchant 1 chosen card with ThingsPermafrost (永冻) + 120 Gold (no Uncommon Relic)
        Assert(ThingsDraftyWindow.FallbackGold == 120,
            $"ThingsDraftyWindow.FallbackGold == 120 (got {ThingsDraftyWindow.FallbackGold})");
        RunState run2 = SetupTestRun("win-2");
        Player p2 = run2.Players[0];
        int relicsBefore = p2.Relics.Count;
        int goldBefore2 = p2.Gold;
        CardModel target = p2.Deck.Cards.First(c => c is DefendIronclad);
        var ev2 = BeginEventForPlayer<ThingsDraftyWindow>(p2, run2);
        using (ProbeRuntimeApi.UseSelector(new ProbeCardSelector(targetPredicate: c => ReferenceEquals(c, target))))
            await ev2.CurrentOptions[1].Chosen();
        Assert(ev2.IsFinished, "SealInFrost finished");
        Assert(target.Enchantment is ThingsPermafrost, "Chosen deck card permanently enchanted with ThingsPermafrost");
        Assert(p2.Gold == goldBefore2 + ThingsDraftyWindow.FallbackGold && p2.Relics.Count == relicsBefore,
            $"SealInFrost granted +{ThingsDraftyWindow.FallbackGold} Gold with no Uncommon Relic");

        // Anti-lethal fallback: if all eligible cards are already Permafrost (SEAL_IN_FROST locked) and CurrentHp <= 12, expose 0-damage LEAVE
        RunState runWinLow = SetupTestRun("win-low-hp");
        Player pWinLow = runWinLow.Players[0];
        foreach (CardModel c in pWinLow.Deck.Cards.ToList())
        {
            if (ModelDb.Enchantment<ThingsPermafrost>().CanEnchant(c))
                CardCmd.Enchant<ThingsPermafrost>(c, ThingsPermafrost.DefaultThawPlays);
        }
        await CreatureCmd.SetCurrentHp(pWinLow.Creature, ThingsDraftyWindow.FrostDamage);
        var evWinLow = BeginEventForPlayer<ThingsDraftyWindow>(pWinLow, runWinLow);
        Assert(evWinLow.CurrentOptions.Count == 3
            && evWinLow.CurrentOptions[1].IsLocked
            && !evWinLow.CurrentOptions[2].IsLocked
            && evWinLow.CurrentOptions[2].TextKey.EndsWith(".LEAVE", StringComparison.Ordinal)
            && evWinLow.CurrentOptions[2].WillKillPlayer == null,
            "DraftyWindow exposes 0-damage LEAVE when SEAL_IN_FROST is locked and CurrentHp <= FrostDamage");
        await evWinLow.CurrentOptions[2].Chosen();
        Assert(evWinLow.IsFinished && !pWinLow.Creature.IsDead && pWinLow.Creature.CurrentHp == ThingsDraftyWindow.FrostDamage,
            "DraftyWindow safe LEAVE finishes with 0 HP loss");

        // Verify ThingsPermafrost survives native SerializableCard save/load
        SerializableCard saved = target.ToSerializable();
        Assert(saved.Enchantment != null && saved.Enchantment.Id == ModelDb.Enchantment<ThingsPermafrost>().Id,
            "ThingsPermafrost serializes natively into SerializableCard");

        // Verify ThingsPermafrost in REAL combat: draws frozen (2), no forced Retain, keeps Amount=1 across Discard/Draw
        // without decrementing outside Hand, resumes thawing on redraw, and re-freezes fresh (2) after shattering!
        var (_, _, cp) = StartSimpleCombat(run2);
        CardModel combatCard = cp.PlayerCombatState!.AllCards.First(c => c.Enchantment is ThingsPermafrost);
        var perm = (ThingsPermafrost)combatCard.Enchantment!;

        // Move card into Hand -> triggers AfterCardChangedPiles / AfterCardDrawn -> freezes at 2
        await CardPileCmd.Add(combatCard, PileType.Hand);
        await perm.AfterCardDrawn(new ThrowingPlayerChoiceContext(), combatCard, fromHandDraw: true);
        Assert(combatCard.Affliction is ThingsFrozen { Amount: 2 }, "Permafrost card freezes at Amount=2 upon entering Hand");
        Assert(!combatCard.Affliction!.ShouldPlay(combatCard, AutoPlayType.None), "Frozen Permafrost card cannot be played");

        await perm.BeforeFlush(new ThrowingPlayerChoiceContext(), cp);
        Assert(!combatCard.ShouldRetainThisTurn, "Frozen Permafrost card does NOT force Retain at turn end");

        // Play 1st other card -> Amount drops 2 -> 1
        CardModel otherCard = cp.PlayerCombatState.AllCards.First(c => !ReferenceEquals(c, combatCard));
        await perm.AfterCardPlayed(new ThrowingPlayerChoiceContext(), MakePlay(otherCard));
        Assert(combatCard.Affliction is ThingsFrozen { Amount: 1 }, "1st other card play decrements Permafrost Frozen 2 -> 1");
        Assert(!combatCard.Affliction!.ShouldPlay(combatCard, AutoPlayType.None), "Frozen card at Amount=1 is still unplayable");

        // Flush to Discard -> no decrement outside Hand -> cycle through Draw -> redraw keeps Amount=1 (does NOT reset to 2)
        await CardPileCmd.Add(combatCard, PileType.Discard);
        Assert(combatCard.Affliction is ThingsFrozen { Amount: 1 }, "Permafrost card keeps Amount=1 in Discard");
        await perm.AfterCardPlayed(new ThrowingPlayerChoiceContext(), MakePlay(otherCard));
        Assert(combatCard.Affliction is ThingsFrozen { Amount: 1 }, "Permafrost card does NOT decrement while in Discard");
        await CardPileCmd.Add(combatCard, PileType.Draw);
        Assert(combatCard.Affliction is ThingsFrozen { Amount: 1 }, "Permafrost card keeps Amount=1 in Draw");
        await CardPileCmd.Add(combatCard, PileType.Hand);
        await perm.AfterCardDrawn(new ThrowingPlayerChoiceContext(), combatCard, fromHandDraw: true);
        Assert(combatCard.Affliction is ThingsFrozen { Amount: 1 }, "Redrawn Permafrost card preserves exact Amount=1");

        // Play 2nd other card while back in Hand -> shatters cleanly!
        await perm.AfterCardPlayed(new ThrowingPlayerChoiceContext(), MakePlay(otherCard));
        Assert(combatCard.Affliction == null, "2nd other card play in Hand shatters Permafrost Frozen cleanly");

        // Discard and redraw after shattering -> re-freezes fresh at Amount=2!
        await CardPileCmd.Add(combatCard, PileType.Discard);
        await CardPileCmd.Add(combatCard, PileType.Hand);
        await perm.AfterCardDrawn(new ThrowingPlayerChoiceContext(), combatCard, fromHandDraw: true);
        Assert(combatCard.Affliction is ThingsFrozen { Amount: 2 }, "Permafrost card re-freezes at Amount=2 on subsequent draw after thawing");
        DeactivateSyntheticCombat();
    }

    private async Task VerifyEclipsedSundialAndRelicsAsync()
    {
        RunState run1 = SetupTestRun("sun-1", playerCount: 2, withAct3Map: true);
        ActModel gloryAct = run1.Act;
        var visitedCoords = (List<MapCoord>)AccessTools.Field(typeof(RunState), "_visitedMapCoords").GetValue(run1)!;
        MapPoint? beforeElite = run1.Map.GetAllMapPoints().FirstOrDefault(mp => mp.Children.Any(c => c.PointType == MapPointType.Elite));
        Assert(beforeElite != null, "Act 3 map has reachable upcoming Elite");

        // Pre-Boss row (no upcoming Elite) -> Option 1 is locked, Option 2 unlocked (2 options total when MaxHp > 12)
        visitedCoords.Clear();
        visitedCoords.Add(run1.Map.BossMapPoint.parents.First().coord);
        var evNoElite = BeginEventForPlayer<ThingsEclipsedSundial>(run1.Players[0], run1);
        Assert(evNoElite.IsShared, "ThingsEclipsedSundial is a shared event (IsShared == true)");
        Assert(evNoElite.CurrentOptions.Count == 2 && evNoElite.CurrentOptions[0].IsLocked && !evNoElite.CurrentOptions[1].IsLocked,
            "EclipsedSundial has 2 options and locks Option 1 when no Elite remains ahead, keeping Option 2 available");

        // Restore node before Elite -> Option 1 unlocks, grants ThingsEclipseGnomon & forces next Elite to Eclipse Devourer!
        visitedCoords.Clear();
        visitedCoords.Add(beforeElite!.coord);
        Assert(gloryAct.PullNextEncounter(RoomType.Elite) is not ThingsEclipseDevourerEncounter,
            "Before EclipsedSundial Option 1, next Elite is not Eclipse Devourer");

        var ev1 = BeginEventForPlayer<ThingsEclipsedSundial>(run1.Players[0], run1);
        Assert(ev1.CurrentOptions.Count == 2 && !ev1.CurrentOptions[0].IsLocked,
            "EclipsedSundial has 2 options and Option 1 unlocked when Elite is reachable");
        await ev1.CurrentOptions[0].Chosen();
        Assert(ev1.IsFinished && run1.Players[0].Relics.Any(r => r is ThingsEclipseGnomon),
            "EclipsedSundial Option 1 granted ThingsEclipseGnomon");
        Assert(gloryAct.PullNextEncounter(RoomType.Elite) is ThingsEclipseDevourerEncounter,
            "EclipsedSundial Option 1 forced next Elite to ThingsEclipseDevourerEncounter (衔日食影兽)!");

        // Verify RoomSet persistence across Save/Load
        var rooms = (RoomSet)AccessTools.Field(typeof(ActModel), "_rooms").GetValue(gloryAct)!;
        RoomSet reloaded = RoomSet.FromSave(rooms.ToSave());
        Assert(reloaded.NextEliteEncounter is ThingsEclipseDevourerEncounter,
            "Forced ThingsEclipseDevourerEncounter persists cleanly across RoomSet.ToSave()/FromSave()");

        // Verify ThingsEclipseGnomon grants +1 Energy on Turns 1 & 2, +0 on Turn 3
        var gnomon = run1.Players[0].Relics.OfType<ThingsEclipseGnomon>().First();
        var (combat1, _, cp1) = StartSimpleCombat(run1);
        SetTurnNumber(combat1, cp1, 1);
        int e1 = cp1.PlayerCombatState!.Energy;
        await gnomon.AfterSideTurnStart(CombatSide.Player, [cp1.Creature], combat1);
        Assert(cp1.PlayerCombatState.Energy == e1 + 1, "EclipseGnomon grants +1 Energy on Turn 1");
        SetTurnNumber(combat1, cp1, 2);
        await gnomon.AfterSideTurnStart(CombatSide.Player, [cp1.Creature], combat1);
        Assert(cp1.PlayerCombatState.Energy == e1 + 2, "EclipseGnomon grants +1 Energy on Turn 2");
        SetTurnNumber(combat1, cp1, 3);
        await gnomon.AfterSideTurnStart(CombatSide.Player, [cp1.Creature], combat1);
        Assert(cp1.PlayerCombatState.Energy == e1 + 2, "EclipseGnomon does NOT grant Energy on Turn 3");
        DeactivateSyntheticCombat();

        // Shared anti-lethal fallback: no upcoming Elite + any living peer at MaxHp <= 12 exposes shared 0-damage LEAVE
        RunState runLowMax = SetupTestRun("sun-no-elite-low-maxhp", 1, withAct3Map: true);
        var visitedLowMax = (List<MapCoord>)AccessTools.Field(typeof(RunState), "_visitedMapCoords").GetValue(runLowMax)!;
        visitedLowMax.Clear();
        visitedLowMax.Add(runLowMax.Map.BossMapPoint.parents.First().coord);
        await STS2_Things.Platform.Sts2VersionSeam.LoseMaxHp(new ThrowingPlayerChoiceContext(), runLowMax.Players[0].Creature, runLowMax.Players[0].Creature.MaxHp - ThingsEclipsedSundial.BlurMaxHpLoss);
        Assert(!ModelDb.Event<ThingsEclipsedSundial>().IsAllowed(runLowMax),
            "EclipsedSundial IsAllowed false when no Elite remains and no living player has MaxHp > BlurMaxHpLoss");
        var evNoEliteLow = BeginEventForPlayer<ThingsEclipsedSundial>(runLowMax.Players[0], runLowMax);
        Assert(evNoEliteLow.CurrentOptions.Count == 3
            && evNoEliteLow.CurrentOptions[0].IsLocked
            && !evNoEliteLow.CurrentOptions[2].IsLocked
            && evNoEliteLow.CurrentOptions[2].TextKey.EndsWith(".LEAVE", StringComparison.Ordinal)
            && evNoEliteLow.CurrentOptions[2].WillKillPlayer == null,
            "EclipsedSundial exposes shared 0-damage LEAVE when no Elite remains and a living peer has MaxHp <= BlurMaxHpLoss");
        await evNoEliteLow.CurrentOptions[2].Chosen();
        Assert(evNoEliteLow.IsFinished && !runLowMax.Players[0].Creature.IsDead,
            "EclipsedSundial shared LEAVE exits cleanly without killing low-MaxHp peer");

        // Option 2: Lose fixed 12 Max HP -> obtain ThingsBlurSundial (every 12 cards played -> +1 Blur)
        Assert(ThingsEclipsedSundial.BlurMaxHpLoss == 12,
            $"ThingsEclipsedSundial.BlurMaxHpLoss == 12 (got {ThingsEclipsedSundial.BlurMaxHpLoss})");
        RunState run2 = SetupTestRun("sun-2", 1, withAct3Map: true);
        Player p2 = run2.Players[0];
        int maxHpBefore = p2.Creature.MaxHp;
        var ev2 = BeginEventForPlayer<ThingsEclipsedSundial>(p2, run2);
        await ev2.CurrentOptions[1].Chosen();
        Assert(ev2.IsFinished, "EclipsedSundial Option 2 finished");
        Assert(p2.Creature.MaxHp == maxHpBefore - ThingsEclipsedSundial.BlurMaxHpLoss,
            $"Option 2 reduced Max HP by fixed {ThingsEclipsedSundial.BlurMaxHpLoss}");
        var dial = p2.Relics.OfType<ThingsBlurSundial>().FirstOrDefault();
        Assert(dial != null && dial.DisplayAmount == 0, "Option 2 granted ThingsBlurSundial at counter 0");

        var (_, _, cp2) = StartSimpleCombat(run2);
        CardModel playedCard = cp2.Deck.Cards[0];
        for (int i = 1; i <= 11; i++)
        {
            await dial!.AfterCardPlayed(new ThrowingPlayerChoiceContext(), MakePlay(playedCard));
            Assert(dial.DisplayAmount == i, $"BlurSundial counter = {i} after {i} plays");
            Assert(!cp2.Creature.HasPower<BlurPower>(), $"No Blur before 12th play (at {i})");
        }
        Assert(dial!.Status == RelicStatus.Active, "BlurSundial glows Active at 11/12");

        await dial.AfterCardPlayed(new ThrowingPlayerChoiceContext(), MakePlay(playedCard));
        Assert(dial.DisplayAmount == 0, "BlurSundial resets counter to 0 on 12th play");
        Assert(cp2.Creature.GetPowerAmount<BlurPower>() == 1, "BlurSundial grants 1 BlurPower (残影) on 12th card play!");

        // Verify counter persists via native SavedProperties
        await dial.AfterCardPlayed(new ThrowingPlayerChoiceContext(), MakePlay(playedCard));
        SerializableRelic savedDial = dial.ToSerializable();
        var restoredDial = (ThingsBlurSundial)RelicModel.FromSerializable(savedDial);
        Assert(restoredDial.CardsPlayed == 1, "BlurSundial counter persists through native Save/Load");
        DeactivateSyntheticCombat();
    }

    private async Task VerifyMisfiledCatalogAsync()
    {
        // Option 2: Sign Debt -> +160 Gold + Debt Curse (NO card upgrade)
        RunState run1 = SetupTestRun("cat-1");
        Player p1 = run1.Players[0];
        int goldBefore = p1.Gold;
        var ev1 = BeginEventForPlayer<ThingsMisfiledCatalog>(p1, run1);
        Assert(ev1.IsShared && ev1.CurrentOptions.Count == 2, "MisfiledCatalog is shared with 2 initial options");
        await ev1.CurrentOptions[1].Chosen();
        Assert(ev1.IsFinished, "SignDebt finished");
        Assert(p1.Gold == goldBefore + ThingsMisfiledCatalog.DebtGoldGain, "SignDebt granted +160 Gold");
        Assert(p1.Deck.Cards.All(c => !c.IsUpgraded), "SignDebt does NOT upgrade any card");
        Assert(p1.Deck.Cards.Any(c => c is Debt), "SignDebt added Debt curse to Deck");

        // Option 1 Resume flow: verify post-combat Resume page offers TEAR_OUT_PAGE (removes 1 card) and LEAVE_AFTER
        RunState run2 = SetupTestRun("cat-2");
        Player p2 = run2.Players[0];
        int deckBefore = p2.Deck.Cards.Count;
        var ev2 = BeginEventForPlayer<ThingsMisfiledCatalog>(p2, run2);
        CombatRoom fakeVictoryRoom = new(ModelDb.Encounter<ThingsGreedyTomeElite>().ToMutable(), run2);
        await ev2.Resume(fakeVictoryRoom);
        Assert(!ev2.IsFinished && ev2.CurrentOptions.Count == 2, "MisfiledCatalog Resume opens 2-option victory page");
        using (ProbeRuntimeApi.UseSelector(new ProbeCardSelector(0)))
            await ev2.CurrentOptions[0].Chosen();
        Assert(ev2.IsFinished && p2.Deck.Cards.Count == deckBefore - 1, "MisfiledCatalog post-combat Tear Out Page removed 1 card");

        // Option 1 Resume flow: verify VICTORY.options.LEAVE_AFTER finishes cleanly without removing a card
        RunState run3 = SetupTestRun("cat-3");
        Player p3 = run3.Players[0];
        int deckBefore3 = p3.Deck.Cards.Count;
        var ev3 = BeginEventForPlayer<ThingsMisfiledCatalog>(p3, run3);
        CombatRoom fakeVictoryRoom3 = new(ModelDb.Encounter<ThingsGreedyTomeElite>().ToMutable(), run3);
        await ev3.Resume(fakeVictoryRoom3);
        Assert(!ev3.IsFinished && ev3.CurrentOptions.Count == 2
               && ev3.CurrentOptions[1].TextKey.EndsWith(".LEAVE_AFTER", StringComparison.Ordinal),
            "MisfiledCatalog Resume exposes LEAVE_AFTER as 2nd victory option");
        await ev3.CurrentOptions[1].Chosen();
        Assert(ev3.IsFinished && p3.Deck.Cards.Count == deckBefore3,
            "MisfiledCatalog post-combat LEAVE_AFTER finishes cleanly without removing a card");
    }

    private async Task VerifyAstrolabeForkAsync()
    {
        // Option 1: Lantern Road -> 1 random Potion with NO 35% Heal (works in 2-player multiplayer AND 1-player)
        RunState run1 = SetupTestRun("fork-1", playerCount: 2);
        Player p1 = run1.Players[0];
        p1.Creature.SetCurrentHpInternal(20);
        var ev1 = BeginEventForPlayer<ThingsAstrolabeFork>(p1, run1);
        Assert(ev1.IsShared && ev1.CurrentOptions.Count == 3, "AstrolabeFork is shared with 3 options");
        await ev1.CurrentOptions[0].Chosen();
        Assert(ev1.IsFinished && p1.Creature.CurrentHp == 20 && p1.Potions.Any(),
            "AstrolabeFork LanternRoad granted Potion with NO heal");

        // Option 2: Workshop Passage -> fixed 20 HP damage + Uncommon Relic + Upgrade 1 card
        Assert(ThingsAstrolabeFork.WorkshopDamage == 20,
            $"ThingsAstrolabeFork.WorkshopDamage == 20 (got {ThingsAstrolabeFork.WorkshopDamage})");
        RunState run2 = SetupTestRun("fork-2", playerCount: 1);
        Player p2 = run2.Players[0];
        int hpBefore = p2.Creature.CurrentHp;
        int relBefore = p2.Relics.Count;
        var ev2 = BeginEventForPlayer<ThingsAstrolabeFork>(p2, run2);
        using (ProbeRuntimeApi.UseSelector(new ProbeCardSelector(0)))
            await ev2.CurrentOptions[1].Chosen();
        Assert(ev2.IsFinished && p2.Creature.CurrentHp == hpBefore - ThingsAstrolabeFork.WorkshopDamage,
            $"WorkshopPassage dealt fixed {ThingsAstrolabeFork.WorkshopDamage} HP");
        Assert(p2.Relics.Count == relBefore + 1 && p2.Deck.Cards.Any(c => c.IsUpgraded),
            "WorkshopPassage granted Uncommon Relic and upgraded 1 chosen card");

        // Option 3: Library Gallery -> 75 Gold with NO card removal
        RunState run3 = SetupTestRun("fork-3", playerCount: 2);
        Player p3 = run3.Players[1];
        int deckBefore = p3.Deck.Cards.Count;
        int goldBefore = p3.Gold;
        var ev3 = BeginEventForPlayer<ThingsAstrolabeFork>(p3, run3);
        await ev3.CurrentOptions[2].Chosen();
        Assert(ev3.IsFinished && p3.Deck.Cards.Count == deckBefore && p3.Gold == goldBefore + ThingsAstrolabeFork.LibraryGold,
            $"LibraryGallery granted {ThingsAstrolabeFork.LibraryGold} Gold with NO card removal");
    }

    private async Task VerifyDawnDuskLineAndMarksAsync()
    {
        // Option 1: Step into Sunlight -> lose fixed 12 Max HP, obtain ThingsSolarMark
        Assert(ThingsDawnDuskLine.ThresholdMaxHpLoss == 12,
            $"ThingsDawnDuskLine.ThresholdMaxHpLoss == 12 (got {ThingsDawnDuskLine.ThresholdMaxHpLoss})");
        RunState run1 = SetupTestRun("dawn-1");
        Player p1 = run1.Players[0];
        int maxHpBefore = p1.Creature.MaxHp;
        var ev1 = BeginEventForPlayer<ThingsDawnDuskLine>(p1, run1);
        Assert(ev1.CurrentOptions.Count == 3, "DawnDuskLine exposes 3 options");
        await ev1.CurrentOptions[0].Chosen();
        Assert(ev1.IsFinished && p1.Creature.MaxHp == maxHpBefore - ThingsDawnDuskLine.ThresholdMaxHpLoss,
            $"DawnDuskLine Option 1 reduced Max HP by fixed {ThingsDawnDuskLine.ThresholdMaxHpLoss}");
        var solar = p1.Relics.OfType<ThingsSolarMark>().FirstOrDefault();
        Assert(solar != null, "DawnDuskLine Option 1 granted ThingsSolarMark");

        // Verify ThingsSolarMark in combat: Odd Turn 1 -> +1 Draw, +3 Temp Strength, first 2 drawn Aflame (3rd NOT Aflame);
        // Even Turn 2 -> +0 Draw, no Strength, drawn cards NOT Aflame
        var (combat1, _, cp1) = StartSimpleCombat(run1);
        SetTurnNumber(combat1, cp1, 1);
        Assert(solar!.ModifyHandDraw(cp1, 5m) == 6m, "SolarMark grants +1 hand draw on odd Turn 1");
        await solar.BeforeHandDraw(cp1, new ThrowingPlayerChoiceContext(), combat1);
        await solar.AfterPlayerTurnStart(new ThrowingPlayerChoiceContext(), cp1);
        Assert(cp1.Creature.GetPowerAmount<StrengthPower>() == 3, "SolarMark grants +3 Strength on odd Turn 1");
        Assert(cp1.Creature.GetPowerAmount<ThingsSolarMarkPower>() == 3, "SolarMark tracks +3 temporary Strength via ThingsSolarMarkPower");

        List<CardModel> cards1 = cp1.PlayerCombatState!.AllCards.ToList();
        CardModel c1 = cards1[0];
        CardModel c2 = cards1[1];
        CardModel c3 = cards1[2];
        CardModel c4 = cards1[3];
        await CardPileCmd.Add(c1, PileType.Hand);
        await solar.AfterCardDrawn(new ThrowingPlayerChoiceContext(), c1, fromHandDraw: true);
        await CardPileCmd.Add(c2, PileType.Hand);
        await solar.AfterCardDrawn(new ThrowingPlayerChoiceContext(), c2, fromHandDraw: true);
        await CardPileCmd.Add(c3, PileType.Hand);
        await solar.AfterCardDrawn(new ThrowingPlayerChoiceContext(), c3, fromHandDraw: true);
        Assert(c1.Affliction is ThingsAflame { Amount: ThingsSolarMark.EmberTicks },
            $"SolarMark ignites 1st card drawn on odd turn at Amount={ThingsSolarMark.EmberTicks}");
        Assert(c2.Affliction is ThingsAflame { Amount: ThingsSolarMark.EmberTicks },
            $"SolarMark ignites 2nd card drawn on odd turn at Amount={ThingsSolarMark.EmberTicks}");
        Assert(c3.Affliction == null, "SolarMark does NOT ignite 3rd card drawn on odd turn");

        await solar.BeforeFlush(new ThrowingPlayerChoiceContext(), cp1);
        Assert(!c1.ShouldRetainThisTurn && !c2.ShouldRetainThisTurn, "SolarMark Aflame cards do NOT force Retain at turn end");

        // Playing c1 extinguishes c1 and ticks c2 (3 -> 2); cycling c2 through Discard/Draw keeps Amount=2 without decrementing!
        await solar.AfterCardPlayed(new ThrowingPlayerChoiceContext(), MakePlay(c1));
        Assert(c1.Affliction == null, "Playing a SolarMark Aflame card extinguishes it");
        Assert(c2.Affliction is ThingsAflame { Amount: 2 }, "c2 decrements 3 -> 2 after 1st play");

        await CardPileCmd.Add(c2, PileType.Discard);
        Assert(c2.Affliction is ThingsAflame { Amount: 2 }, "SolarMark Aflame card keeps Amount=2 in Discard");
        await solar.AfterCardPlayed(new ThrowingPlayerChoiceContext(), MakePlay(c3));
        Assert(c2.Affliction is ThingsAflame { Amount: 2 }, "SolarMark Aflame card does NOT decrement while in Discard");
        await CardPileCmd.Add(c2, PileType.Draw);
        Assert(c2.Affliction is ThingsAflame { Amount: 2 }, "SolarMark Aflame card keeps Amount=2 in Draw");
        await CardPileCmd.Add(c2, PileType.Hand);
        Assert(c2.Affliction is ThingsAflame { Amount: 2 }, "SolarMark Aflame card keeps exact Amount=2 on redraw to Hand");

        await solar.AfterCardPlayed(new ThrowingPlayerChoiceContext(), MakePlay(c3));
        Assert(c2.Affliction is ThingsAflame { Amount: 1 }, "c2 resumes countdown 2 -> 1 in Hand");
        await solar.AfterCardPlayed(new ThrowingPlayerChoiceContext(), MakePlay(c4));
        Assert(c2.Pile?.Type == PileType.Exhaust && c2.Affliction == null, "c2 Exhausts cleanly after 3rd in-Hand play");

        // End of Turn 1 removes temporary Strength cleanly
        await cp1.Creature.GetPower<ThingsSolarMarkPower>()!.AfterSideTurnEnd(
            new ThrowingPlayerChoiceContext(), CombatSide.Player, [cp1.Creature]);
        Assert(cp1.Creature.GetPowerAmount<StrengthPower>() == 0, "SolarMark temporary Strength wears off at end of odd turn");

        // Even Turn 2 -> no bonus draw, no Strength, no ignition
        SetTurnNumber(combat1, cp1, 2);
        Assert(solar.ModifyHandDraw(cp1, 5m) == 5m, "SolarMark grants +0 hand draw on even Turn 2");
        await solar.BeforeHandDraw(cp1, new ThrowingPlayerChoiceContext(), combat1);
        await solar.AfterPlayerTurnStart(new ThrowingPlayerChoiceContext(), cp1);
        Assert(cp1.Creature.GetPowerAmount<StrengthPower>() == 0, "SolarMark grants no Strength on even Turn 2");
        await CardPileCmd.Add(c4, PileType.Hand);
        await solar.AfterCardDrawn(new ThrowingPlayerChoiceContext(), c4, fromHandDraw: true);
        Assert(c4.Affliction == null, "SolarMark does NOT ignite cards drawn on even Turn 2");
        DeactivateSyntheticCombat();

        // Option 2: Retreat into Moonlight -> lose fixed 12 Max HP, obtain ThingsLunarMark
        RunState run2 = SetupTestRun("dawn-2");
        Player p2 = run2.Players[0];
        int maxHp2Before = p2.Creature.MaxHp;
        var ev2 = BeginEventForPlayer<ThingsDawnDuskLine>(p2, run2);
        await ev2.CurrentOptions[1].Chosen();
        Assert(ev2.IsFinished && p2.Creature.MaxHp == maxHp2Before - ThingsDawnDuskLine.ThresholdMaxHpLoss,
            $"DawnDuskLine Option 2 reduced Max HP by fixed {ThingsDawnDuskLine.ThresholdMaxHpLoss}");
        var lunar = p2.Relics.OfType<ThingsLunarMark>().FirstOrDefault();
        Assert(lunar != null, "DawnDuskLine Option 2 granted ThingsLunarMark");

        var (combat2, _, cp2) = StartSimpleCombat(run2);
        // Odd Turn 1 -> no Block/Energy, no Freeze
        SetTurnNumber(combat2, cp2, 1);
        int eBefore = cp2.PlayerCombatState!.Energy;
        await lunar!.BeforeHandDraw(cp2, new ThrowingPlayerChoiceContext(), combat2);
        await lunar.AfterPlayerTurnStart(new ThrowingPlayerChoiceContext(), cp2);
        Assert(cp2.Creature.Block == 0 && cp2.PlayerCombatState.Energy == eBefore,
            "LunarMark does NOT grant Block or Energy on odd Turn 1");
        List<CardModel> cards2 = cp2.PlayerCombatState.AllCards.ToList();
        CardModel m0 = cards2[0];
        await CardPileCmd.Add(m0, PileType.Hand);
        await lunar.AfterCardDrawn(new ThrowingPlayerChoiceContext(), m0, fromHandDraw: true);
        Assert(m0.Affliction == null, "LunarMark does NOT freeze cards drawn on odd Turn 1");

        // Even Turn 2 -> +10 Block, +1 Energy, first 2 drawn cards Frozen (Amount=2), 3rd NOT Frozen
        SetTurnNumber(combat2, cp2, 2);
        await lunar.BeforeHandDraw(cp2, new ThrowingPlayerChoiceContext(), combat2);
        await lunar.AfterPlayerTurnStart(new ThrowingPlayerChoiceContext(), cp2);
        Assert(cp2.Creature.Block == ThingsLunarMark.BlockGain, "LunarMark grants +10 Block on even Turn 2");
        Assert(cp2.PlayerCombatState.Energy == eBefore + ThingsLunarMark.EnergyGain, "LunarMark grants +1 Energy on even Turn 2");

        CardModel m1 = cards2[1];
        CardModel m2 = cards2[2];
        CardModel m3 = cards2[3];
        await CardPileCmd.Add(m1, PileType.Hand);
        await lunar.AfterCardDrawn(new ThrowingPlayerChoiceContext(), m1, fromHandDraw: true);
        await CardPileCmd.Add(m2, PileType.Hand);
        await lunar.AfterCardDrawn(new ThrowingPlayerChoiceContext(), m2, fromHandDraw: true);
        await CardPileCmd.Add(m3, PileType.Hand);
        await lunar.AfterCardDrawn(new ThrowingPlayerChoiceContext(), m3, fromHandDraw: true);
        Assert(m1.Affliction is ThingsFrozen { Amount: 2 }, "LunarMark freezes 1st card drawn on even turn at Amount=2");
        Assert(m2.Affliction is ThingsFrozen { Amount: 2 }, "LunarMark freezes 2nd card drawn on even turn at Amount=2");
        Assert(m3.Affliction == null, "LunarMark does NOT freeze 3rd card drawn on even turn");

        await lunar.BeforeFlush(new ThrowingPlayerChoiceContext(), cp2);
        Assert(!m1.ShouldRetainThisTurn && !m2.ShouldRetainThisTurn, "LunarMark Frozen cards do NOT force Retain at turn end");

        // 1st play ticks both 2 -> 1; flushing m1 to Discard keeps Amount=1 while m2 shatters in Hand
        await lunar.AfterCardPlayed(new ThrowingPlayerChoiceContext(), MakePlay(m3));
        Assert(m1.Affliction is ThingsFrozen { Amount: 1 } && m2.Affliction is ThingsFrozen { Amount: 1 },
            "1st other play decrements LunarMark Frozen 2 -> 1");
        await CardPileCmd.Add(m1, PileType.Discard);
        Assert(m1.Affliction is ThingsFrozen { Amount: 1 }, "LunarMark Frozen card keeps Amount=1 in Discard");
        await lunar.AfterCardPlayed(new ThrowingPlayerChoiceContext(), MakePlay(m3));
        Assert(m2.Affliction == null, "2nd other play shatters in-Hand LunarMark Frozen card cleanly");
        Assert(m1.Affliction is ThingsFrozen { Amount: 1 }, "LunarMark Frozen card in Discard does NOT decrement on play");
        await CardPileCmd.Add(m1, PileType.Draw);
        Assert(m1.Affliction is ThingsFrozen { Amount: 1 }, "LunarMark Frozen card keeps Amount=1 in Draw");
        await CardPileCmd.Add(m1, PileType.Hand);
        Assert(m1.Affliction is ThingsFrozen { Amount: 1 }, "LunarMark Frozen card keeps exact Amount=1 on redraw to Hand");
        await lunar.AfterCardPlayed(new ThrowingPlayerChoiceContext(), MakePlay(m3));
        Assert(m1.Affliction == null, "Redrawn LunarMark Frozen card shatters cleanly on next in-Hand play");
        DeactivateSyntheticCombat();

        // Option 3: Walk the Seam -> upgrades 1 random Attack + 1 random Skill at zero cost; locks when 0 upgradable (no heal fallback)
        RunState run3 = SetupTestRun("dawn-3");
        Player p3 = run3.Players[0];
        var ev3 = BeginEventForPlayer<ThingsDawnDuskLine>(p3, run3);
        await ev3.CurrentOptions[2].Chosen();
        Assert(ev3.IsFinished, "DawnDuskLine Option 3 finished");
        Assert(p3.Deck.Cards.Count(c => c.IsUpgraded && c.Type == CardType.Attack) == 1
            && p3.Deck.Cards.Count(c => c.IsUpgraded && c.Type == CardType.Skill) == 1,
            "DawnDuskLine Option 3 upgraded 1 Attack and 1 Skill");

        RunState run4 = SetupTestRun("dawn-4-lock");
        Player p4 = run4.Players[0];
        foreach (CardModel c in p4.Deck.Cards.Where(c => c.IsUpgradable))
            CardCmd.Upgrade(c);
        var ev4 = BeginEventForPlayer<ThingsDawnDuskLine>(p4, run4);
        Assert(ev4.CurrentOptions.Count == 3
            && ev4.CurrentOptions[2].IsLocked
            && ev4.CurrentOptions[2].TextKey.EndsWith(".WALK_THRESHOLD_LOCKED", StringComparison.Ordinal),
            "DawnDuskLine locks WALK_THRESHOLD with WALK_THRESHOLD_LOCKED when 0 upgradable cards remain");

        // Anti-lethal fallback: 0 upgradable cards + MaxHp <= 12 exposes 0-damage LEAVE
        RunState run5 = SetupTestRun("dawn-5-low-maxhp");
        Player p5 = run5.Players[0];
        foreach (CardModel c in p5.Deck.Cards.Where(c => c.IsUpgradable))
            CardCmd.Upgrade(c);
        await STS2_Things.Platform.Sts2VersionSeam.LoseMaxHp(new ThrowingPlayerChoiceContext(), p5.Creature, p5.Creature.MaxHp - ThingsDawnDuskLine.ThresholdMaxHpLoss);
        var ev5 = BeginEventForPlayer<ThingsDawnDuskLine>(p5, run5);
        Assert(ev5.CurrentOptions.Count == 4
            && ev5.CurrentOptions[2].IsLocked
            && !ev5.CurrentOptions[3].IsLocked
            && ev5.CurrentOptions[3].TextKey.EndsWith(".LEAVE", StringComparison.Ordinal)
            && ev5.CurrentOptions[3].WillKillPlayer == null,
            "DawnDuskLine exposes 0-damage LEAVE when 0 upgradable cards remain and MaxHp <= ThresholdMaxHpLoss");
        await ev5.CurrentOptions[3].Chosen();
        Assert(ev5.IsFinished && !p5.Creature.IsDead && p5.Creature.MaxHp == ThingsDawnDuskLine.ThresholdMaxHpLoss,
            "DawnDuskLine safe LEAVE exits cleanly without killing low-MaxHp player");
    }

    private async Task VerifyMoonphaseWellAndDialAsync()
    {
        RunState run1 = SetupTestRun("well-1");
        Player p1 = run1.Players[0];

        // Common + Uncommon tradable relics alone must leave AWAIT_FULL_MOON LOCKED (Rare-only!)
        RelicModel commonRelic = ModelDb.AllRelics.First(r => r.IsTradable && r.Rarity == RelicRarity.Common).ToMutable();
        RelicModel uncommonRelic = ModelDb.AllRelics.First(r => r.IsTradable && r.Rarity == RelicRarity.Uncommon).ToMutable();
        p1.AddRelicInternal(commonRelic);
        p1.AddRelicInternal(uncommonRelic);

        var evNoRare = BeginEventForPlayer<ThingsMoonphaseWell>(p1, run1);
        Assert(evNoRare.CurrentOptions.Count == 3
            && evNoRare.CurrentOptions[0].IsLocked
            && evNoRare.TargetRelic == null,
            "MoonphaseWell locks AWAIT_FULL_MOON when owning only Common/Uncommon tradable relics");

        // Adding tradable Rare relics unlocks AWAIT_FULL_MOON and restricts rerolls to Rare relics only
        RelicModel[] rareRelics = ModelDb.AllRelics
            .Where(r => r.IsTradable && r.Rarity == RelicRarity.Rare)
            .Take(3)
            .Select(r => r.ToMutable())
            .ToArray();
        Assert(rareRelics.Length == 3, "Found 3 distinct tradable Rare relics for MoonphaseWell test");
        foreach (RelicModel r in rareRelics)
            p1.AddRelicInternal(r);

        var ev1 = BeginEventForPlayer<ThingsMoonphaseWell>(p1, run1);
        Assert(ev1.CurrentOptions.Count == 3 && !ev1.CurrentOptions[0].IsLocked,
            "MoonphaseWell INITIAL has 3 options with Option 1 unlocked when owning Rare tradable relics");
        Assert(ev1.TargetRelic != null && ev1.TargetRelic.Rarity == RelicRarity.Rare && rareRelics.Contains(ev1.TargetRelic),
            $"MoonphaseWell initial target MUST be an owned Rare tradable relic (got {ev1.TargetRelic?.Id.Entry}, {ev1.TargetRelic?.Rarity})");
        Assert(ev1.CurrentRerollDamage == 5, "Initial reroll HP cost is 5");

        // Open OFFER_PAGE
        await ev1.CurrentOptions[0].Chosen();
        Assert(!ev1.IsFinished && ev1.CurrentOptions.Count == 3, "Option 1 opens OFFER_PAGE with 3 options (Confirm, Switch, Back)");
        Assert(!ev1.CurrentOptions[1].IsLocked, "Switch Relic option unlocked with multiple Rare tradable relics");

        // Reroll #1: -5 HP, switches to a different Rare tradable relic, next cost = 8
        int hpBeforeReroll1 = p1.Creature.CurrentHp;
        RelicModel before1 = ev1.TargetRelic!;
        await ev1.CurrentOptions[1].Chosen();
        Assert(!ev1.IsFinished, "Reroll #1 stays on OFFER_PAGE");
        Assert(p1.Creature.CurrentHp == hpBeforeReroll1 - 5, "Reroll #1 dealt exactly 5 HP");
        Assert(ev1.TargetRelic != null
            && ev1.TargetRelic.Rarity == RelicRarity.Rare
            && !ReferenceEquals(ev1.TargetRelic, before1),
            "Reroll #1 switched to a DIFFERENT owned Rare relic");
        Assert(ev1.CurrentRerollDamage == 8, "Reroll #1 escalated next reroll HP cost to 8 (+3)");

        // Back to INITIAL preserves current target relic and escalated cost (no free reset!)
        RelicModel preservedTarget = ev1.TargetRelic!;
        await ev1.CurrentOptions[2].Chosen();
        Assert(!ev1.IsFinished && ReferenceEquals(ev1.TargetRelic, preservedTarget) && ev1.CurrentRerollDamage == 8,
            "BACK to INITIAL preserves current target relic and escalated 8 HP reroll cost");

        // Re-enter OFFER_PAGE -> Reroll #2: -8 HP, next cost = 11
        await ev1.CurrentOptions[0].Chosen();
        int hpBeforeReroll2 = p1.Creature.CurrentHp;
        RelicModel before2 = ev1.TargetRelic!;
        await ev1.CurrentOptions[1].Chosen();
        Assert(p1.Creature.CurrentHp == hpBeforeReroll2 - 8, "Reroll #2 dealt exactly 8 HP");
        Assert(ev1.TargetRelic != null
            && ev1.TargetRelic.Rarity == RelicRarity.Rare
            && !ReferenceEquals(ev1.TargetRelic, before2),
            "Reroll #2 switched to a DIFFERENT owned Rare relic");
        Assert(ev1.CurrentRerollDamage == 11, "Reroll #2 escalated next reroll HP cost to 11 (+3)");

        // Confirm trade: removes current target Rare relic and grants ThingsFullMoonDial!
        RelicModel sacrificed = ev1.TargetRelic!;
        await ev1.CurrentOptions[0].Chosen();
        Assert(ev1.IsFinished, "Confirm trade finished MoonphaseWell");
        Assert(!p1.Relics.Contains(sacrificed) && p1.Relics.Contains(commonRelic) && p1.Relics.Contains(uncommonRelic),
            "Confirm trade removed the exact reflected Rare relic and left Common/Uncommon relics untouched");
        var dial = p1.Relics.OfType<ThingsFullMoonDial>().FirstOrDefault();
        Assert(dial != null, "Confirm trade granted ThingsFullMoonDial");

        // Test ThingsFullMoonDial in combat: Turn 1/2 no burst, Turn 3 & 6 -> +1 Energy, +2 Draw, +8 Block!
        var (combat, _, cp) = StartSimpleCombat(run1);
        SetTurnNumber(combat, cp, 1);
        int baseE = cp.PlayerCombatState!.Energy;
        Assert(dial!.ModifyHandDraw(cp, 5m) == 5m, "FullMoonDial +0 draw on Turn 1");
        await dial.AfterPlayerTurnStart(new ThrowingPlayerChoiceContext(), cp);
        Assert(cp.Creature.Block == 0 && cp.PlayerCombatState.Energy == baseE && dial.DisplayAmount == 1,
            "FullMoonDial counter=1, no burst on Turn 1");

        SetTurnNumber(combat, cp, 3);
        Assert(dial.ModifyHandDraw(cp, 5m) == 7m, "FullMoonDial +2 draw on Full Moon Turn 3");
        await dial.AfterPlayerTurnStart(new ThrowingPlayerChoiceContext(), cp);
        Assert(cp.Creature.Block == ThingsFullMoonDial.BlockGain, "FullMoonDial +8 Block on Turn 3");
        Assert(cp.PlayerCombatState.Energy == baseE + ThingsFullMoonDial.EnergyGain, "FullMoonDial +1 Energy on Turn 3");
        Assert(dial.DisplayAmount == 3 && dial.Status == RelicStatus.Active, "FullMoonDial counter=3 and Active on Turn 3");

        SetTurnNumber(combat, cp, 6);
        cp.Creature.LoseBlockInternal(cp.Creature.Block);
        int e6 = cp.PlayerCombatState.Energy;
        Assert(dial.ModifyHandDraw(cp, 5m) == 7m, "FullMoonDial +2 draw on Turn 6");
        await dial.AfterPlayerTurnStart(new ThrowingPlayerChoiceContext(), cp);
        Assert(cp.Creature.Block == ThingsFullMoonDial.BlockGain && cp.PlayerCombatState.Energy == e6 + 1,
            "FullMoonDial repeats full burst on Turn 6");
        DeactivateSyntheticCombat();

        // Option 2: Scoop New-Moon Water -> Remove 1 chosen card + heal 15% Max HP; locks when 0 removable
        RunState run2 = SetupTestRun("well-2");
        Player p2 = run2.Players[0];
        p2.Creature.SetCurrentHpInternal(20);
        int deck2Before = p2.Deck.Cards.Count;
        int expectedHeal = ThingsMoonphaseWell.ComputeNewMoonHeal(p2);
        var ev2 = BeginEventForPlayer<ThingsMoonphaseWell>(p2, run2);
        using (ProbeRuntimeApi.UseSelector(new ProbeCardSelector(0)))
            await ev2.CurrentOptions[1].Chosen();
        Assert(ev2.IsFinished && p2.Deck.Cards.Count == deck2Before - 1 && p2.Creature.CurrentHp == 20 + expectedHeal,
            $"ScoopNewMoon removed 1 card and healed {expectedHeal} HP (15% Max HP)");

        RunState run2Lock = SetupTestRun("well-2-lock");
        Player p2Lock = run2Lock.Players[0];
        foreach (CardModel c in p2Lock.Deck.Cards.Where(c => c.IsRemovable).ToArray())
            await CardPileCmd.RemoveFromDeck(c);
        var ev2Lock = BeginEventForPlayer<ThingsMoonphaseWell>(p2Lock, run2Lock);
        Assert(ev2Lock.CurrentOptions[1].IsLocked
            && ev2Lock.CurrentOptions[1].TextKey.EndsWith(".SCOOP_NEW_MOON_LOCKED", StringComparison.Ordinal),
            "ScoopNewMoon locks with SCOOP_NEW_MOON_LOCKED when 0 removable cards remain");

        // Option 3: Shatter Reflection -> Transform 1 chosen card of ANY rarity into a random Upgraded card
        RunState run3 = SetupTestRun("well-3");
        Player p3 = run3.Players[0];
        CardModel nonBasicCard = run3.CreateCard<PommelStrike>(p3);
        await CardPileCmd.Add(nonBasicCard, PileType.Deck);
        int deck3Before = p3.Deck.Cards.Count;
        HashSet<CardModel> beforeCards3 = p3.Deck.Cards.ToHashSet();
        var ev3 = BeginEventForPlayer<ThingsMoonphaseWell>(p3, run3);
        using (ProbeRuntimeApi.UseSelector(new ProbeCardSelector(targetPredicate: c => ReferenceEquals(c, nonBasicCard))))
            await ev3.CurrentOptions[2].Chosen();
        List<CardModel> added3 = p3.Deck.Cards.Where(c => !beforeCards3.Contains(c)).ToList();
        Assert(ev3.IsFinished
            && p3.Deck.Cards.Count == deck3Before
            && !p3.Deck.Cards.Contains(nonBasicCard)
            && added3.Count == 1
            && (added3[0].IsUpgraded || !added3[0].IsUpgradable),
            "ShatterReflection transformed 1 chosen non-Basic card into a random Upgraded card");
    }

    private async Task VerifyTwinLecternsAndCardsAsync()
    {
        // Option 1: Free Daylight+ (2 options total, no TAKE_BOTH)
        RunState run1 = SetupTestRun("twin-1");
        Player p1 = run1.Players[0];
        var ev1 = BeginEventForPlayer<ThingsTwinLecterns>(p1, run1);
        Assert(ev1.CurrentOptions.Count == 2
            && ev1.CurrentOptions[0].TextKey.EndsWith(".TAKE_DAYLIGHT", StringComparison.Ordinal)
            && ev1.CurrentOptions[1].TextKey.EndsWith(".TAKE_NIGHTFALL", StringComparison.Ordinal),
            "TwinLecterns exposes 2 options (TAKE_DAYLIGHT, TAKE_NIGHTFALL)");
        await ev1.CurrentOptions[0].Chosen();
        Assert(ev1.IsFinished && p1.Deck.Cards.Any(c => c is ThingsDaylight { IsUpgraded: true }),
            "TwinLecterns Option 1 granted free ThingsDaylight+");

        // Option 2: Free Nightfall+
        RunState run2 = SetupTestRun("twin-2");
        Player p2 = run2.Players[0];
        var ev2 = BeginEventForPlayer<ThingsTwinLecterns>(p2, run2);
        await ev2.CurrentOptions[1].Chosen();
        Assert(ev2.IsFinished && p2.Deck.Cards.Any(c => c is ThingsNightfall { IsUpgraded: true }),
            "TwinLecterns Option 2 granted free ThingsNightfall+");

        // Real combat test of Daylight+ & Nightfall+ alternating triggers (created directly on a fresh run)
        RunState run3 = SetupTestRun("twin-3");
        Player p3 = run3.Players[0];
        CardModel createdDaylight = run3.CreateCard<ThingsDaylight>(p3);
        CardCmd.Upgrade(createdDaylight);
        await CardPileCmd.Add(createdDaylight, PileType.Deck);
        CardModel createdNightfall = run3.CreateCard<ThingsNightfall>(p3);
        CardCmd.Upgrade(createdNightfall);
        await CardPileCmd.Add(createdNightfall, PileType.Deck);

        var (combat, _, cp) = StartSimpleCombat(run3);
        Creature enemy = combat.Enemies[0];
        enemy.SetMaxHpInternal(60);
        enemy.SetCurrentHpInternal(60);
        CombatManager.Instance.History.Clear();
        var daylight = cp.PlayerCombatState!.AllCards.OfType<ThingsDaylight>().First();
        var nightfall = cp.PlayerCombatState.AllCards.OfType<ThingsNightfall>().First();
        CardModel fillerSkill = cp.PlayerCombatState.AllCards.First(c => c.Type == CardType.Skill && !ReferenceEquals(c, nightfall));
        CardModel drawTarget1 = cp.PlayerCombatState.AllCards.First(c => !ReferenceEquals(c, daylight) && !ReferenceEquals(c, nightfall) && !ReferenceEquals(c, fillerSkill));
        CardModel drawTarget2 = cp.PlayerCombatState.AllCards.Last(c => !ReferenceEquals(c, daylight) && !ReferenceEquals(c, nightfall) && !ReferenceEquals(c, fillerSkill) && !ReferenceEquals(c, drawTarget1));
        await CardPileCmd.Add(drawTarget1, PileType.Draw);
        await CardPileCmd.Add(drawTarget2, PileType.Draw);

        // Before any card played: neither glows gold
        System.Reflection.MethodInfo glowProp = AccessTools.PropertyGetter(typeof(CardModel), "ShouldGlowGoldInternal")!;
        Assert(!(bool)glowProp.Invoke(daylight, null)!, "Daylight does NOT glow gold before any Skill is played");
        Assert(!(bool)glowProp.Invoke(nightfall, null)!, "Nightfall does NOT glow gold before any Attack is played");

        // Record a finished Skill play this turn -> Daylight glows gold, deals 16 dmg, grants +1 Energy & +1 Draw!
        CombatManager.Instance.History.CardPlayFinished(combat, MakePlay(fillerSkill));
        Assert((bool)glowProp.Invoke(daylight, null)!, "Daylight glows gold right after a Skill is played");
        Assert(!(bool)glowProp.Invoke(nightfall, null)!, "Nightfall does NOT glow gold after a Skill");

        int enemyHpBefore = enemy.CurrentHp;
        int energyBefore = cp.PlayerCombatState.Energy;
        int handBefore = cp.PlayerCombatState.Hand.Cards.Count;
        var dayPlay = MakePlay(daylight, enemy);
        await (Task)AccessTools.Method(typeof(CardModel), "OnPlay")!.Invoke(daylight, [new ThrowingPlayerChoiceContext(), dayPlay])!;
        Assert(enemy.CurrentHp == enemyHpBefore - 16, "Daylight+ dealt 16 damage");
        Assert(cp.PlayerCombatState.Energy == energyBefore + 1, "Daylight+ granted +1 Energy after a Skill");
        Assert(cp.PlayerCombatState.Hand.Cards.Count == handBefore + 1, "Daylight+ drew +1 card after a Skill");

        // Record Daylight finish (an Attack!) -> Nightfall glows gold, grants +14 Block, +1 Draw, +1 BlurPower!
        CombatManager.Instance.History.CardPlayFinished(combat, dayPlay);
        Assert((bool)glowProp.Invoke(nightfall, null)!, "Nightfall glows gold right after Daylight (Attack)");
        Assert(!(bool)glowProp.Invoke(daylight, null)!, "Daylight stops glowing gold after an Attack");

        int handBeforeNight = cp.PlayerCombatState.Hand.Cards.Count;
        var nightPlay = MakePlay(nightfall);
        await (Task)AccessTools.Method(typeof(CardModel), "OnPlay")!.Invoke(nightfall, [new ThrowingPlayerChoiceContext(), nightPlay])!;
        Assert(cp.Creature.Block == 14, "Nightfall+ granted 14 Block");
        Assert(cp.PlayerCombatState.Hand.Cards.Count == handBeforeNight + 1, "Nightfall+ drew +1 card after an Attack");
        Assert(cp.Creature.GetPowerAmount<BlurPower>() == 1, "Nightfall+ granted 1 BlurPower after an Attack");
        DeactivateSyntheticCombat();
    }

    private async Task VerifySunDriedMoonlightAndSunscorchedAsync()
    {
        // Option 1: Bake Over Sun-Embers -> permanently enchant cost>=1 card with ThingsSunscorched (-1 cost + Aflame(1) on draw)
        Assert(ThingsSunscorched.DefaultTicks == 1,
            $"ThingsSunscorched.DefaultTicks == 1 (got {ThingsSunscorched.DefaultTicks})");
        RunState run1 = SetupTestRun("dry-1");
        Player p1 = run1.Players[0];
        CardModel strike = p1.Deck.Cards.First(c => c is StrikeIronclad);
        int baseCost = strike.EnergyCost.GetWithModifiers(CostModifiers.None);
        Assert(baseCost >= 1, "Strike starts at cost >= 1");

        var ev1 = BeginEventForPlayer<ThingsSunDriedMoonlight>(p1, run1);
        Assert(ev1.CurrentOptions.Count == 2
            && ev1.CurrentOptions[0].TextKey.EndsWith(".SCORCH_CARD", StringComparison.Ordinal)
            && ev1.CurrentOptions[1].TextKey.EndsWith(".STEEP_MOONLIGHT", StringComparison.Ordinal),
            "SunDriedMoonlight exposes 2 options (SCORCH_CARD, STEEP_MOONLIGHT) when unlocked");
        using (ProbeRuntimeApi.UseSelector(new ProbeCardSelector(targetPredicate: c => ReferenceEquals(c, strike))))
            await ev1.CurrentOptions[0].Chosen();
        Assert(ev1.IsFinished && strike.Enchantment is ThingsSunscorched, "Option 1 enchanted chosen card with ThingsSunscorched");
        Assert(strike.EnergyCost.GetWithModifiers(CostModifiers.None) == baseCost - 1,
            "ThingsSunscorched permanently reduced card cost by 1");
        Assert(!ModelDb.Enchantment<ThingsSunscorched>().CanEnchant(strike),
            "Cost-0 / already-enchanted card cannot be re-enchanted with ThingsSunscorched");

        // Verify native Save/Load serialization
        SerializableCard saved = strike.ToSerializable();
        Assert(saved.Enchantment != null && saved.Enchantment.Id == ModelDb.Enchantment<ThingsSunscorched>().Id,
            "ThingsSunscorched serializes natively into SerializableCard");

        // Real combat test of ThingsSunscorched: draws Aflame(1), no forced Retain, extinguishes on self-play,
        // re-ignites fresh (1) after extinguishing, keeps Amount=1 across Discard/Draw without decrementing outside Hand,
        // and exhausts on the 1st other card play while in Hand!
        var (_, _, cp) = StartSimpleCombat(run1);
        CardModel scorched = cp.PlayerCombatState!.AllCards.First(c => c.Enchantment is ThingsSunscorched);
        var ench = (ThingsSunscorched)scorched.Enchantment!;
        CardModel other = cp.PlayerCombatState.AllCards.First(c => !ReferenceEquals(c, scorched));

        await CardPileCmd.Add(scorched, PileType.Hand);
        await ench.AfterCardDrawn(new ThrowingPlayerChoiceContext(), scorched, fromHandDraw: true);
        Assert(scorched.Affliction is ThingsAflame { Amount: 1 } && ench.TicksRemaining == 1,
            $"Sunscorched card becomes Aflame({ThingsSunscorched.DefaultTicks}) on draw");
        await ench.BeforeFlush(new ThrowingPlayerChoiceContext(), cp);
        Assert(!scorched.ShouldRetainThisTurn, "Sunscorched Aflame card does NOT force Retain at end of turn");

        // Self-play extinguishes cleanly
        await ench.AfterCardPlayed(new ThrowingPlayerChoiceContext(), MakePlay(scorched));
        Assert(scorched.Affliction == null && ench.TicksRemaining == 0, "Playing Sunscorched card extinguishes Aflame");

        // Redraw after extinguishing -> re-ignites fresh at Amount=1
        await CardPileCmd.Add(scorched, PileType.Discard);
        await CardPileCmd.Add(scorched, PileType.Hand);
        await ench.AfterCardDrawn(new ThrowingPlayerChoiceContext(), scorched, fromHandDraw: true);
        Assert(scorched.Affliction is ThingsAflame { Amount: 1 } && ench.TicksRemaining == 1,
            "Sunscorched card catches fire fresh at Amount=1 on redraw after extinguishing");

        // Cycle through Discard/Draw -> keeps Amount=1 without decrementing outside Hand
        await CardPileCmd.Add(scorched, PileType.Discard);
        Assert(scorched.Affliction is ThingsAflame { Amount: 1 }, "Sunscorched keeps Amount=1 in Discard");
        await ench.AfterCardPlayed(new ThrowingPlayerChoiceContext(), MakePlay(other));
        Assert(scorched.Affliction is ThingsAflame { Amount: 1 } && scorched.Pile?.Type == PileType.Discard,
            "Sunscorched does NOT decrement or exhaust while in Discard");
        await CardPileCmd.Add(scorched, PileType.Draw);
        Assert(scorched.Affliction is ThingsAflame { Amount: 1 }, "Sunscorched keeps Amount=1 in Draw");
        await CardPileCmd.Add(scorched, PileType.Hand);
        await ench.AfterCardDrawn(new ThrowingPlayerChoiceContext(), scorched, fromHandDraw: true);
        Assert(scorched.Affliction is ThingsAflame { Amount: 1 } && ench.TicksRemaining == 1,
            "Redrawn Sunscorched card preserves exact Amount=1");

        // 1st other card play while in Hand -> Exhausts cleanly!
        await ench.AfterCardPlayed(new ThrowingPlayerChoiceContext(), MakePlay(other));
        Assert(scorched.Pile?.Type == PileType.Exhaust && scorched.Affliction == null && ench.TicksRemaining == 0,
            "Sunscorched card Exhausts cleanly after 1st other in-Hand play");
        DeactivateSyntheticCombat();

        // Option 2: Hang in the Moonlight -> -60 Gold, enchant 1 card with vanilla Steady (Retain); locked if <60 Gold
        RunState run2 = SetupTestRun("dry-2");
        Player p2 = run2.Players[0];
        p2.Gold = 30;
        var evLowGold = BeginEventForPlayer<ThingsSunDriedMoonlight>(p2, run2);
        Assert(evLowGold.CurrentOptions.Count == 2 && evLowGold.CurrentOptions[1].IsLocked,
            "SteepMoonlight locks when Gold < 60 with 2 options total");

        p2.Gold = 100;
        CardModel defend = p2.Deck.Cards.First(c => c is DefendIronclad);
        var ev2 = BeginEventForPlayer<ThingsSunDriedMoonlight>(p2, run2);
        Assert(ev2.CurrentOptions.Count == 2 && !ev2.CurrentOptions[1].IsLocked, "SteepMoonlight unlocks when Gold >= 60");
        using (ProbeRuntimeApi.UseSelector(new ProbeCardSelector(targetPredicate: c => ReferenceEquals(c, defend))))
            await ev2.CurrentOptions[1].Chosen();
        Assert(ev2.IsFinished && p2.Gold == 40 && defend.Enchantment is Steady && defend.Keywords.Contains(CardKeyword.Retain),
            "SteepMoonlight deducted 60 Gold and enchanted card with Steady (Retain)");

        // Conditional LEAVE fallback ONLY appears when BOTH options are locked (no CUP_GLIMMER heal)
        RunState run3 = SetupTestRun("dry-3-leave");
        Player p3 = run3.Players[0];
        p3.Gold = 0;
        foreach (CardModel c in p3.Deck.Cards.Where(c => ModelDb.Enchantment<Steady>().CanEnchant(c)))
            CardCmd.Enchant<Steady>(c, 1m);
        Assert(p3.Deck.Cards.All(c => !ModelDb.Enchantment<ThingsSunscorched>().CanEnchant(c)),
            "All cards in deck are already enchanted and ineligible for Sunscorched");
        var ev3 = BeginEventForPlayer<ThingsSunDriedMoonlight>(p3, run3);
        Assert(ev3.CurrentOptions.Count == 3
            && ev3.CurrentOptions[0].IsLocked
            && ev3.CurrentOptions[1].IsLocked
            && !ev3.CurrentOptions[2].IsLocked
            && ev3.CurrentOptions[2].TextKey.EndsWith(".LEAVE", StringComparison.Ordinal),
            "SunDriedMoonlight exposes conditional LEAVE fallback when both options are locked");
        await ev3.CurrentOptions[2].Chosen();
        Assert(ev3.IsFinished, "SunDriedMoonlight conditional LEAVE finishes cleanly");
    }

    private static (CombatState Combat, CombatRoom Room, Player Player, Creature AstrolabeCreature, ThingsTwinAstrolabe Astrolabe)
        StartTwinAstrolabeCombat(RunState run)
    {
        EncounterModel encounter = ModelDb.Encounter<ThingsTwinAstrolabeEncounter>().ToMutable();
        CombatRoom room = new(encounter, run);
        CombatState combat = room.CombatState;
        foreach (Player player in run.Players)
        {
            player.ResetCombatState();
            combat.AddPlayer(player);
            player.PopulateCombatState(run.Rng.Shuffle, combat);
            player.Creature.SetMaxHpInternal(500);
            player.Creature.SetCurrentHpInternal(500);
        }
        encounter.GenerateMonstersWithSlots(run);
        Creature? astroCreature = null;
        ThingsTwinAstrolabe? astro = null;
        foreach (var (monster, slot) in encounter.MonstersWithSlots)
        {
            Creature enemy = combat.CreateCreature(monster, CombatSide.Enemy, slot);
            combat.AddCreature(enemy);
            monster.SetUpForCombat();
            if (monster is ThingsTwinAstrolabe ta)
            {
                astroCreature = enemy;
                astro = ta;
            }
        }
        Assert(astroCreature != null && astro != null, "TwinAstrolabe spawned from encounter");
        combat.CurrentSide = CombatSide.Player;
        ActivateSyntheticCombat(combat);
        SetTurnNumber(combat, run.Players[0], 1);
        return (combat, room, run.Players[0], astroCreature!, astro!);
    }

    private async Task VerifyTwinAstrolabeEncounterAsync()
    {
        // 1. 1P combat start: Sun-Lit Side, Daylight sky, 192 HP, threshold 28, SOLAR_SEAR_MOVE (23 dmg)
        RunState run = SetupTestRun("twin-astrolabe-1p");
        var (combat, _, p, enemy, astro) = StartTwinAstrolabeCombat(run);
        await astro.BeforeCombatStart();
        astro.RollMove([]);

        Assert(enemy.MaxHp == 192 && enemy.CurrentHp == 192, $"TwinAstrolabe starts at 192 HP (got {enemy.MaxHp})");
        Assert(!astro.IsMoonFace && !astro.HasForceFlippedThisTurn, "TwinAstrolabe starts on Sun-Lit Side unlocked");
        Assert(ThingsTotemSkyState.GetMood(combat) == JourneySkyMood.Daylight, "Corridor sky starts in Daylight");
        ThingsAstrolabeSunFacePower? sunPow = enemy.GetPower<ThingsAstrolabeSunFacePower>();
        Assert(sunPow != null && sunPow.Amount == ThingsTwinAstrolabe.BaseFlipThreshold && sunPow.DisplayAmount == 28,
            $"Sun-Lit Side power applied with DisplayAmount=28 (got {sunPow?.DisplayAmount})");
        Assert(astro.NextMove.Id == ThingsTwinAstrolabe.SolarSearMoveId, $"Initial move is SOLAR_SEAR_MOVE (got {astro.NextMove.Id})");
        Assert(astro.NextMove.Intents.OfType<SingleAttackIntent>().Any(), "Initial intent includes SingleAttackIntent");

        // Prepare 4 clean combat-registered cards in Hand
        foreach (CardModel c in p.PlayerCombatState!.Hand.Cards.ToArray())
            await CardPileCmd.Add(c, PileType.Discard);
        CardModel c1 = combat.CreateCard<StrikeIronclad>(p);
        CardModel c2 = combat.CreateCard<StrikeIronclad>(p);
        CardModel c3 = combat.CreateCard<DefendIronclad>(p);
        CardModel c4 = combat.CreateCard<DefendIronclad>(p);
        foreach (CardModel c in new[] { c1, c2, c3, c4 })
            await CardPileCmd.Add(c, PileType.Hand);

        // 2. Sun-Lit Side passive: 1st powered attack HP damage ignites 1 random Hand card; 2nd does NOT ignite a second!
        var ctx = new ThrowingPlayerChoiceContext();
        await CreatureCmd.Damage(ctx, enemy, 10m, ValueProp.Move, p.Creature);
        List<CardModel> aflameAfter1 = p.PlayerCombatState.Hand.Cards.Where(c => c.Affliction is ThingsAflame).ToList();
        Assert(aflameAfter1.Count == 1, $"1st attack ignited exactly 1 Hand card (got {aflameAfter1.Count})");
        Assert(sunPow!.DisplayAmount == 18, $"Sun-Lit counter decremented 28 -> 18 (got {sunPow.DisplayAmount})");

        await CreatureCmd.Damage(ctx, enemy, 10m, ValueProp.Move, p.Creature);
        List<CardModel> aflameAfter2 = p.PlayerCombatState.Hand.Cards.Where(c => c.Affliction is ThingsAflame).ToList();
        Assert(aflameAfter2.Count == 1, $"2nd attack in same turn did NOT ignite a 2nd card (got {aflameAfter2.Count})");
        Assert(sunPow.DisplayAmount == 8, $"Sun-Lit counter decremented 18 -> 8 (got {sunPow.DisplayAmount})");

        // Verify ignited card starts at Amount=3 and does NOT force Retain on BeforeFlush
        CardModel ignitedCard = aflameAfter1[0];
        Assert(ignitedCard.Affliction is ThingsAflame { Amount: ThingsAflame.DefaultEmberPlays },
            $"TwinAstrolabe ignited card starts at Amount={ThingsAflame.DefaultEmberPlays}");
        await astro.BeforeFlush(ctx, p);
        Assert(!ignitedCard.ShouldRetainThisTurn, "Ignited card does NOT force Retain on BeforeFlush");

        // 3. Forced Flip Sun -> Moon (>=28 total HP damage in 1 turn) interrupts intent & locks flips for rest of turn!
        await CreatureCmd.Damage(ctx, enemy, 10m, ValueProp.Move, p.Creature);
        Assert(astro.IsMoonFace && astro.HasForceFlippedThisTurn, "30 HP damage force-flipped Astrolabe to Moon-Lit Side");
        Assert(!enemy.HasPower<ThingsAstrolabeSunFacePower>(), "Sun-Lit Side power removed on flip");
        ThingsAstrolabeMoonFacePower? moonPow = enemy.GetPower<ThingsAstrolabeMoonFacePower>();
        Assert(moonPow != null && moonPow.IsFlipLockedThisTurn, "Moon-Lit Side power applied and locked for rest of turn");
        LocString lockedLoc = moonPow!.SmartDescription;
        moonPow.DynamicVars.AddTo(lockedLoc);
        lockedLoc.Add("OwnerName", enemy.Name);
        AssertTextClean(lockedLoc.GetFormattedText(), "Moon-Lit Side lockedDescription");
        Assert(ThingsTotemSkyState.GetMood(combat) == JourneySkyMood.StarryNight, "Sky flipped to StarryNight on Sun->Moon flip");
        Assert(astro.NextMove.Id == ThingsTwinAstrolabe.MoonGlanceMoveId,
            $"Heavy SOLAR_SEAR_MOVE interrupted into MOON_GLANCE_MOVE (got {astro.NextMove.Id})");
        Assert(!astro.NextMove.Intents.OfType<DebuffIntent>().Any(), "Interrupted MOON_GLANCE_MOVE has no DebuffIntent");

        // Dealing another 35 HP damage in the SAME turn must NOT trigger a second forced flip!
        await CreatureCmd.Damage(ctx, enemy, 35m, ValueProp.Move, p.Creature);
        Assert(astro.IsMoonFace && moonPow.DamageTakenThisTurn == 0,
            "Locked turn prevents 2nd forced flip and keeps counter cleanly at 0 damage taken");

        // 4. Ignited card countdown persists after Sun power removal & across Discard/Draw -> 3 in-Hand plays Exhaust it!
        CardModel otherCard = p.PlayerCombatState.Hand.Cards.First(c => !ReferenceEquals(c, ignitedCard));
        await astro.AfterCardPlayed(ctx, MakePlay(otherCard, enemy));
        Assert(ignitedCard.Affliction is ThingsAflame { Amount: 2 },
            "TwinAstrolabe Aflame card decrements 3 -> 2 after 1st other play even after mid-turn flip");
        await CardPileCmd.Add(ignitedCard, PileType.Discard);
        Assert(ignitedCard.Affliction is ThingsAflame { Amount: 2 },
            "TwinAstrolabe Aflame card keeps Amount=2 in Discard");
        await astro.AfterCardPlayed(ctx, MakePlay(otherCard, enemy));
        Assert(ignitedCard.Affliction is ThingsAflame { Amount: 2 },
            "TwinAstrolabe Aflame card does NOT decrement while in Discard");
        await CardPileCmd.Add(ignitedCard, PileType.Draw);
        Assert(ignitedCard.Affliction is ThingsAflame { Amount: 2 },
            "TwinAstrolabe Aflame card keeps Amount=2 in Draw");
        await CardPileCmd.Add(ignitedCard, PileType.Hand);
        Assert(ignitedCard.Affliction is ThingsAflame { Amount: 2 },
            "TwinAstrolabe Aflame card keeps exact Amount=2 upon redraw to Hand");
        await astro.AfterCardPlayed(ctx, MakePlay(otherCard, enemy));
        Assert(ignitedCard.Affliction is ThingsAflame { Amount: 1 },
            "Redrawn TwinAstrolabe Aflame card resumes countdown 2 -> 1");
        await astro.AfterCardPlayed(ctx, MakePlay(otherCard, enemy));
        Assert(ignitedCard.Pile?.Type == PileType.Exhaust && ignitedCard.Affliction == null,
            "Aflame card still Exhausted cleanly after 3 other in-Hand plays even after mid-turn flip!");

        // 5. Moon-Lit Side passive: playing Skill grants +3 Block; Attack grants 0 Block!
        int blkBefore = enemy.Block;
        await moonPow.AfterCardPlayed(ctx, MakePlay(c1, enemy)); // Strike (Attack)
        Assert(enemy.Block == blkBefore, $"Attack card grants 0 Block on Moon-Lit Side (got +{enemy.Block - blkBefore})");
        await moonPow.AfterCardPlayed(ctx, MakePlay(c3, null)); // Defend (Skill)
        Assert(enemy.Block == blkBefore + ThingsAstrolabeMoonFacePower.BaseSkillBlock,
            $"Skill card grants +{ThingsAstrolabeMoonFacePower.BaseSkillBlock} Block on Moon-Lit Side (got +{enemy.Block - blkBefore})");

        // 6. Execute interrupted MOON_GLANCE_MOVE -> deals 12 dmg + gains 9 Block, NO Weak, stays Moon, next move LUNAR_VEIL_MOVE
        enemy.LoseBlockInternal(enemy.Block);
        int pHpBeforeGlance = p.Creature.CurrentHp;
        await astro.PerformMove();
        Assert(pHpBeforeGlance - p.Creature.CurrentHp == astro.MoonGlanceDamage && astro.MoonGlanceDamage == 12,
            $"MoonGlanceMove dealt 12 dmg (got {pHpBeforeGlance - p.Creature.CurrentHp})");
        Assert(enemy.Block == astro.MoonGlanceBlock && astro.MoonGlanceBlock == 9,
            $"MoonGlanceMove gained 9 Block (got {enemy.Block})");
        Assert(!p.Creature.HasPower<WeakPower>(), "MoonGlanceMove does NOT apply Weak");
        Assert(astro.IsMoonFace, "MoonGlanceMove stays on Moon-Lit Side");
        astro.RollMove([]);
        Assert(astro.NextMove.Id == ThingsTwinAstrolabe.LunarVeilMoveId,
            $"Follow-up after MoonGlance is LUNAR_VEIL_MOVE (got {astro.NextMove.Id})");

        // 7. Next player turn unlocks forced flip -> 28 HP damage force-flips Moon -> Sun and interrupts LUNAR_VEIL_MOVE!
        enemy.LoseBlockInternal(enemy.Block);
        await astro.BeforeSideTurnStart(ctx, CombatSide.Player, [p.Creature], combat);
        await moonPow.BeforeSideTurnStart(ctx, CombatSide.Player, [p.Creature], combat);
        Assert(!astro.HasForceFlippedThisTurn && !moonPow.IsFlipLockedThisTurn, "New player turn unlocks forced flip");

        await CreatureCmd.Damage(ctx, enemy, 28m, ValueProp.Move, p.Creature);
        Assert(!astro.IsMoonFace && astro.HasForceFlippedThisTurn, "28 HP damage force-flipped Moon -> Sun");
        Assert(enemy.HasPower<ThingsAstrolabeSunFacePower>() && !enemy.HasPower<ThingsAstrolabeMoonFacePower>(),
            "Stance powers swapped back to Sun-Lit Side");
        Assert(ThingsTotemSkyState.GetMood(combat) == JourneySkyMood.Daylight, "Sky flipped back to Daylight");
        Assert(astro.NextMove.Id == ThingsTwinAstrolabe.SunGlanceMoveId,
            $"LUNAR_VEIL_MOVE interrupted into SUN_GLANCE_MOVE (got {astro.NextMove.Id})");

        // Execute SUN_GLANCE_MOVE -> deals 14 dmg, stays Sun, next move SOLAR_SEAR_MOVE
        int pHpBeforeSunGlance = p.Creature.CurrentHp;
        await astro.PerformMove();
        Assert(pHpBeforeSunGlance - p.Creature.CurrentHp == astro.SunGlanceDamage && astro.SunGlanceDamage == 14,
            $"SunGlanceMove dealt 14 dmg (got {pHpBeforeSunGlance - p.Creature.CurrentHp})");
        Assert(!astro.IsMoonFace, "SunGlanceMove stays on Sun-Lit Side");
        astro.RollMove([]);
        Assert(astro.NextMove.Id == ThingsTwinAstrolabe.SolarSearMoveId,
            $"Follow-up after SunGlance is SOLAR_SEAR_MOVE (got {astro.NextMove.Id})");

        // 8. Natural end-of-move rotations: SOLAR_SEAR_MOVE -> auto-flips to Moon; LUNAR_VEIL_MOVE -> Weak 2 + 17 Block + auto-flips to Sun!
        int pHpBeforeSear = p.Creature.CurrentHp;
        await astro.PerformMove();
        Assert(pHpBeforeSear - p.Creature.CurrentHp == astro.SolarSearDamage && astro.SolarSearDamage == 23,
            $"SolarSearMove dealt 23 dmg (got {pHpBeforeSear - p.Creature.CurrentHp})");
        Assert(astro.IsMoonFace && enemy.HasPower<ThingsAstrolabeMoonFacePower>() && ThingsTotemSkyState.GetMood(combat) == JourneySkyMood.StarryNight,
            "SolarSearMove naturally rotated to Moon-Lit Side & StarryNight");
        astro.RollMove([]);
        Assert(astro.NextMove.Id == ThingsTwinAstrolabe.LunarVeilMoveId, "Next move after SolarSear is LUNAR_VEIL_MOVE");

        enemy.LoseBlockInternal(enemy.Block);
        int pHpBeforeVeil = p.Creature.CurrentHp;
        await astro.PerformMove();
        Assert(pHpBeforeVeil - p.Creature.CurrentHp == astro.LunarVeilDamage && astro.LunarVeilDamage == 14,
            $"LunarVeilMove dealt 14 dmg (got {pHpBeforeVeil - p.Creature.CurrentHp})");
        Assert(enemy.Block == astro.LunarVeilBlock && astro.LunarVeilBlock == 17,
            $"LunarVeilMove gained 17 Block (got {enemy.Block})");
        Assert(p.Creature.GetPowerAmount<WeakPower>() == ThingsTwinAstrolabe.LunarVeilWeakAmount,
            $"LunarVeilMove applied 2 Weak (got {p.Creature.GetPowerAmount<WeakPower>()})");
        Assert(!astro.IsMoonFace && enemy.HasPower<ThingsAstrolabeSunFacePower>() && ThingsTotemSkyState.GetMood(combat) == JourneySkyMood.Daylight,
            "LunarVeilMove naturally rotated back to Sun-Lit Side & Daylight");
        DeactivateSyntheticCombat();

        // 9. 2P Multiplayer threshold scaling (uses native Act-3 multiplayer scaling curve -> > 2x base!)
        RunState run2p = SetupTestRun("twin-astrolabe-2p", playerCount: 2);
        var (_, _, _, enemy2p, astro2p) = StartTwinAstrolabeCombat(run2p);
        await astro2p.BeforeCombatStart();
        ThingsAstrolabeSunFacePower? sunPow2p = enemy2p.GetPower<ThingsAstrolabeSunFacePower>();
        Assert(sunPow2p != null && sunPow2p.Amount >= ThingsTwinAstrolabe.BaseFlipThreshold * 2,
            $"2P multiplayer scales Sun-Lit flip threshold natively (base=28, got {sunPow2p?.Amount})");
        DeactivateSyntheticCombat();
    }

    private Task VerifyTrainEventRoutingAsync()
    {
        Assert(ThingsJourney.AllTrainEvents.Count == 10,
            $"ThingsJourney.AllTrainEvents must have 10 events (got {ThingsJourney.AllTrainEvents.Count})");
        Assert(ThingsJourney.GetEnabledTrainEvents().Count == 10,
            $"All 10 train events enabled by default (got {ThingsJourney.GetEnabledTrainEvents().Count})");

        EventModel coalTender = ModelDb.Event<ThingsCoalTender>();
        EventModel openSeaWindow = ModelDb.Event<ThingsOpenSeaWindow>();
        EventModel starlightBarCar = ModelDb.Event<ThingsStarlightBarCar>();
        EventModel seaSignalSwitchbox = ModelDb.Event<ThingsSeaSignalSwitchbox>();
        try
        {
            ThingsModConfig.SetValue(ThingsModConfig.EventCoalTenderEnabled, false);
            IReadOnlyList<EventModel> afterDisable = ThingsJourney.GetEnabledTrainEvents();
            Assert(afterDisable.Count == 9 && !afterDisable.Contains(coalTender),
                "GetEnabledTrainEvents() honors EventCoalTenderEnabled = false");

            ThingsModConfig.SetValue(ThingsModConfig.EventOpenSeaWindowWeightPercent, 0);
            ThingsModConfig.SetValue(ThingsModConfig.EventStarlightBarCarEnabled, false);
            ThingsModConfig.SetValue(ThingsModConfig.EventSeaSignalSwitchboxWeightPercent, 0);
            IReadOnlyList<EventModel> afterZeroWeight = ThingsJourney.GetEnabledTrainEvents();
            Assert(afterZeroWeight.Count == 6
                && !afterZeroWeight.Contains(coalTender)
                && !afterZeroWeight.Contains(openSeaWindow)
                && !afterZeroWeight.Contains(starlightBarCar)
                && !afterZeroWeight.Contains(seaSignalSwitchbox),
                "GetEnabledTrainEvents() honors enable/weight=0 flags for CoalTender, OpenSeaWindow, StarlightBarCar, and SeaSignalSwitchbox");
        }
        finally
        {
            ThingsModConfig.SetValues(ThingsModConfig.Entries.ToDictionary(e => e.Key, e => (object?)e.Default));
        }

        Assert(ThingsJourney.GetEnabledTrainEvents().Count == 10,
            "Restoring defaults restores all 10 enabled train events");

        var (run, journey, map) = SetupJourneyActRun("train-ev-route");
        run.Players[0].Gold = 200; // Satisfy ThingsTrainAuction.IsAllowed(Gold >= 15)
        CardCmd.Upgrade(run.Players[0].Deck.Cards[0]); // Satisfy ThingsLuggageRack.IsAllowed(upgraded card or tradable Common/Uncommon relic)
        JourneyRailwayPlan plan = map.RailwayPlan;

        // Non-rail Corridor node -> MUST return false
        MapPoint corridorPt = map.GetAllMapPoints()
            .First(mp => mp.coord.row >= plan.StartRow && !plan.IsRailStation(mp.coord));
        run.AddVisitedMapCoord(corridorPt.coord);
        Assert(!JourneyEncounterRouter.TrySelectTrainEvent(journey, run, out EventModel? corridorEv) && corridorEv == null,
            $"TrySelectTrainEvent returns false on non-rail Corridor node {corridorPt.coord}");

        // Below Railway StartRow -> MUST return false
        MapPoint row1Pt = map.GetPointsInRow(1).First();
        run.AddVisitedMapCoord(row1Pt.coord);
        Assert(!JourneyEncounterRouter.TrySelectTrainEvent(journey, run, out EventModel? row1Ev) && row1Ev == null,
            $"TrySelectTrainEvent returns false below StartRow at {row1Pt.coord}");

        // Railway stations -> selects all 10 distinct train events without repeats, then exhausts
        List<MapCoord> railStations = plan.StationCoords
            .Where(c => c.row >= plan.StartRow)
            .Distinct()
            .ToList();
        Assert(railStations.Count >= 7, $"Journey railway has at least 7 stations (got {railStations.Count})");
        // Guarantee a downstream unvisited Shop exists at the last rail station so ThingsRegisteredMail.IsAllowed is true
        MapPoint downstreamShop = map.GetPoint(railStations[^1])!;
        downstreamShop.PointType = MapPointType.Shop;

        HashSet<ModelId> selectedIds = [];
        int usableStations = railStations.Count - 1;
        for (int i = 0; i < 10; i++)
        {
            MapCoord stationCoord = railStations[i % usableStations];
            run.AddVisitedMapCoord(stationCoord);
            bool ok = JourneyEncounterRouter.TrySelectTrainEvent(journey, run, out EventModel? trainEv);
            Assert(ok && trainEv != null, $"TrySelectTrainEvent selected train event #{i + 1} at rail station {stationCoord}");
            Assert(ThingsJourney.AllTrainEvents.Contains(trainEv!),
                $"Selected event {trainEv!.Id.Entry} belongs to ThingsJourney.AllTrainEvents");
            Assert(selectedIds.Add(trainEv.Id), $"Train event {trainEv.Id.Entry} not duplicated across stations");
            Assert(run.VisitedEventIds.Contains(trainEv.Id),
                $"TrySelectTrainEvent recorded {trainEv.Id.Entry} in VisitedEventIds");
            Assert(JourneyEncounterRouter.ShouldSkipCursorAdvance(journey, RoomType.Event),
                "TrySelectTrainEvent marks Corridor Event cursor skip");
        }
        Assert(selectedIds.Contains(ModelDb.Event<ThingsRegisteredMail>().Id)
            && selectedIds.Contains(starlightBarCar.Id)
            && selectedIds.Contains(seaSignalSwitchbox.Id)
            && selectedIds.Contains(ModelDb.Event<ThingsSunkenPostbox>().Id)
            && selectedIds.Contains(ModelDb.Event<ThingsTrainAuction>().Id),
            "All 10 train events selected including RegisteredMail, StarlightBarCar, SeaSignalSwitchbox, SunkenPostbox, and TrainAuction");

        // Once all 10 train events are visited, an 11th attempt falls back (returns false)
        run.AddVisitedMapCoord(railStations[0]);
        Assert(!JourneyEncounterRouter.TrySelectTrainEvent(journey, run, out EventModel? exhaustedEv) && exhaustedEv == null,
            "TrySelectTrainEvent returns false once all 10 train events have been visited");

        return Task.CompletedTask;
    }

    private async Task VerifyLuggageRackAsync()
    {
        // 0. IsAllowed gating: requires a tradable Common/Uncommon relic OR >= 1 upgraded card
        RunState runGate = SetupTestRun("lug-gate");
        Player pg = runGate.Players[0];
        Assert(!ModelDb.Event<ThingsLuggageRack>().IsAllowed(runGate),
            "LuggageRack.IsAllowed is false on bare starter deck (0 tradable Common/Uncommon relics, 0 upgraded cards)");
        pg.AddRelicInternal(ModelDb.AllRelics.First(r => r.IsTradable && r.Rarity == RelicRarity.Common).ToMutable());
        Assert(ModelDb.Event<ThingsLuggageRack>().IsAllowed(runGate),
            "LuggageRack.IsAllowed is true when owning a tradable Common/Uncommon relic");

        RunState runGateUpg = SetupTestRun("lug-gate-upg");
        CardCmd.Upgrade(runGateUpg.Players[0].Deck.Cards[0]);
        Assert(ModelDb.Event<ThingsLuggageRack>().IsAllowed(runGateUpg),
            "LuggageRack.IsAllowed is true when owning >= 1 upgraded card");

        // 1. SWAP_SUITCASE: locked with 0 Common/Uncommon tradable relics (both locked -> LEAVE fallback);
        //    unlocked with owned -> 2 options -> SELECT_RELIC -> CHOOSE_OFFER -> BACK -> confirm trade
        RunState run1 = SetupTestRun("lug-1");
        Player p1 = run1.Players[0];
        var evLocked = BeginEventForPlayer<ThingsLuggageRack>(p1, run1);
        Assert(evLocked.CurrentOptions.Count == 3
            && evLocked.CurrentOptions[0].IsLocked
            && evLocked.CurrentOptions[1].IsLocked
            && !evLocked.CurrentOptions[2].IsLocked
            && evLocked.CurrentOptions[2].TextKey.EndsWith(".LEAVE", StringComparison.Ordinal),
            "LuggageRack locks both SWAP_SUITCASE and OPEN_PARCEL on bare deck and shows conditional LEAVE fallback");

        RelicModel ownedCommon = ModelDb.AllRelics
            .First(r => r.IsTradable && r.Rarity == RelicRarity.Common)
            .ToMutable();
        RelicModel ownedUncommon = ModelDb.AllRelics
            .First(r => r.IsTradable && r.Rarity == RelicRarity.Uncommon)
            .ToMutable();
        p1.AddRelicInternal(ownedCommon);
        p1.AddRelicInternal(ownedUncommon);

        var ev1 = BeginEventForPlayer<ThingsLuggageRack>(p1, run1);
        Assert(ev1.CurrentOptions.Count == 2 && !ev1.CurrentOptions[0].IsLocked && ev1.CurrentOptions[1].IsLocked,
            "LuggageRack exposes 2 options (SWAP_SUITCASE unlocked, OPEN_PARCEL_LOCKED) when owning tradable Common/Uncommon relics");
        Assert(ev1.ShopOffer != null && ev1.ShopOffer.Rarity == RelicRarity.Shop,
            $"LuggageRack rolled a Shop offer (got {ev1.ShopOffer?.Id.Entry}, {ev1.ShopOffer?.Rarity})");
        Assert(ev1.RareOffer != null && ev1.RareOffer.Rarity is RelicRarity.Rare or RelicRarity.Uncommon,
            $"LuggageRack rolled a Rare/Uncommon offer (got {ev1.RareOffer?.Id.Entry}, {ev1.RareOffer?.Rarity})");

        // INITIAL -> SELECT_RELIC
        await ev1.CurrentOptions[0].Chosen();
        Assert(!ev1.IsFinished && ev1.CurrentOptions.Count == 3
            && ev1.CurrentOptions[0].TextKey.EndsWith(".PICK", StringComparison.Ordinal)
            && ev1.CurrentOptions[2].TextKey.EndsWith(".BACK", StringComparison.Ordinal),
            "SWAP_SUITCASE opens SELECT_RELIC with 2 PICK options and BACK");

        // SELECT_RELIC -> CHOOSE_OFFER (picking ownedCommon)
        await ev1.CurrentOptions[0].Chosen();
        Assert(!ev1.IsFinished && ReferenceEquals(ev1.SelectedOwnedRelic, ownedCommon)
            && ev1.CurrentOptions.Count == 3
            && ev1.CurrentOptions[0].TextKey.EndsWith(".TAKE_SHOP", StringComparison.Ordinal)
            && ev1.CurrentOptions[1].TextKey.EndsWith(".TAKE_RARE", StringComparison.Ordinal)
            && ev1.CurrentOptions[2].TextKey.EndsWith(".BACK", StringComparison.Ordinal),
            "Picking owned relic opens CHOOSE_OFFER with TAKE_SHOP, TAKE_RARE, and BACK");

        // CHOOSE_OFFER -> BACK -> SELECT_RELIC
        await ev1.CurrentOptions[2].Chosen();
        Assert(!ev1.IsFinished && ev1.CurrentOptions.Count == 3
            && ev1.CurrentOptions[0].TextKey.EndsWith(".PICK", StringComparison.Ordinal),
            "BACK from CHOOSE_OFFER returns cleanly to SELECT_RELIC");

        // SELECT_RELIC -> BACK -> INITIAL
        await ev1.CurrentOptions[2].Chosen();
        Assert(!ev1.IsFinished && ev1.CurrentOptions.Count == 2
            && ev1.CurrentOptions[0].TextKey.EndsWith(".SWAP_SUITCASE", StringComparison.Ordinal),
            "BACK from SELECT_RELIC returns cleanly to INITIAL");

        // Re-enter SELECT_RELIC -> pick ownedUncommon -> confirm TAKE_RARE
        await ev1.CurrentOptions[0].Chosen();
        await ev1.CurrentOptions[1].Chosen();
        Assert(ReferenceEquals(ev1.SelectedOwnedRelic, ownedUncommon), "Second selection targeted ownedUncommon");
        RelicModel expectedRareOffer = ev1.RareOffer!;
        using (ProbeRuntimeApi.UseSelector(new ProbeMultiCardSelector(3)))
            await ev1.CurrentOptions[1].Chosen();
        Assert(ev1.IsFinished, "Confirming TAKE_RARE finishes LuggageRack");
        Assert(!p1.Relics.Contains(ownedUncommon) && p1.Relics.Contains(ownedCommon),
            "SWAP_SUITCASE removed exact selected owned relic and kept unselected relic");
        Assert(p1.Relics.Any(r => r.Id == expectedRareOffer.Id),
            $"SWAP_SUITCASE obtained chosen Rare offer {expectedRareOffer.Id.Entry}");

        // Also confirm TAKE_SHOP trade cleanly on a fresh run
        RunState run1b = SetupTestRun("lug-1b");
        Player p1b = run1b.Players[0];
        RelicModel ownedShopTrade = ModelDb.AllRelics
            .First(r => r.IsTradable && r.Rarity == RelicRarity.Common)
            .ToMutable();
        p1b.AddRelicInternal(ownedShopTrade);
        var ev1b = BeginEventForPlayer<ThingsLuggageRack>(p1b, run1b);
        RelicModel expectedShopOffer = ev1b.ShopOffer!;
        await ev1b.CurrentOptions[0].Chosen();
        await ev1b.CurrentOptions[0].Chosen();
        using (ProbeRuntimeApi.UseSelector(new ProbeMultiCardSelector(3)))
            await ev1b.CurrentOptions[0].Chosen();
        Assert(ev1b.IsFinished && !p1b.Relics.Contains(ownedShopTrade) && p1b.Relics.Any(r => r.Id == expectedShopOffer.Id),
            $"SWAP_SUITCASE TAKE_SHOP traded owned relic for Shop offer {expectedShopOffer.Id.Entry}");

        // 2. OPEN_PARCEL: pick 1 of 3 cross-class Upgraded Uncommon/Rare cards, then choose 1 Upgraded card in Deck to Downgrade
        RunState run2 = SetupTestRun("lug-2");
        Player p2 = run2.Players[0];
        CardModel upgradedKeep = p2.Deck.Cards[0];
        CardModel upgradedVictim = p2.Deck.Cards[1];
        CardCmd.Upgrade(upgradedKeep);
        CardCmd.Upgrade(upgradedVictim);
        int deck2Before = p2.Deck.Cards.Count;
        int gold2Before = p2.Gold;
        var ev2 = BeginEventForPlayer<ThingsLuggageRack>(p2, run2);
        Assert(ev2.CurrentOptions.Count == 2
            && !ev2.CurrentOptions[1].IsLocked
            && ev2.CurrentOptions[1].TextKey.EndsWith(".OPEN_PARCEL", StringComparison.Ordinal),
            "OPEN_PARCEL unlocked with 2 options total when owning >= 1 upgraded card");

        // Cancel on step 1 (cross-class grid) preserves upgraded cards and stays on INITIAL
        using (ProbeRuntimeApi.UseSelector(new ProbeCardSelector(-1)))
            await ev2.CurrentOptions[1].Chosen();
        Assert(!ev2.IsFinished && upgradedKeep.IsUpgraded && upgradedVictim.IsUpgraded && p2.Deck.Cards.Count == deck2Before,
            "OPEN_PARCEL cancel on step 1 keeps upgraded cards intact and returns to INITIAL");

        // Cancel on step 2 (downgrade picker) preserves upgraded cards and stays on INITIAL
        var cancelStep2Sel = new ProbeSequenceCardSelector(
            offers => [offers[0]],
            _ => []);
        using (ProbeRuntimeApi.UseSelector(cancelStep2Sel))
            await ev2.CurrentOptions[1].Chosen();
        Assert(!ev2.IsFinished && upgradedKeep.IsUpgraded && upgradedVictim.IsUpgraded && p2.Deck.Cards.Count == deck2Before,
            "OPEN_PARCEL cancel on step 2 (downgrade) keeps upgraded cards intact and returns to INITIAL");

        // Confirm step 1 (cross-class offer 0) + step 2 (explicitly choose upgradedVictim to downgrade)
        var parcelSel = new ProbeSequenceCardSelector(
            offers => [offers[0]],
            deckOffers => deckOffers.Where(c => ReferenceEquals(c, upgradedVictim)).ToList());
        using (ProbeRuntimeApi.UseSelector(parcelSel))
            await ev2.CurrentOptions[1].Chosen();
        Assert(ev2.IsFinished, "OPEN_PARCEL finishes cleanly");
        Assert(upgradedKeep.IsUpgraded && !upgradedVictim.IsUpgraded,
            "OPEN_PARCEL downgraded exact player-chosen upgraded card and left other upgraded card untouched");
        Assert(p2.Gold == gold2Before, "OPEN_PARCEL spent 0 Gold");
        Assert(parcelSel.OfferedHistory.Count == 2,
            $"OPEN_PARCEL prompted 2 selections (cross-class + downgrade, got {parcelSel.OfferedHistory.Count})");
        IReadOnlyList<CardModel> crossClassOffers = parcelSel.OfferedHistory[0];
        Assert(crossClassOffers.Count == ThingsLuggageRack.CrossClassChoiceCount,
            $"OPEN_PARCEL offered {ThingsLuggageRack.CrossClassChoiceCount} cross-class cards (got {crossClassOffers.Count})");
        foreach (CardModel offerCard in crossClassOffers)
        {
            Assert(offerCard.Pool.Id != p2.Character.CardPool.Id,
                $"OPEN_PARCEL card {offerCard.Id.Entry} is cross-class");
            Assert(offerCard.Rarity is CardRarity.Uncommon or CardRarity.Rare,
                $"OPEN_PARCEL card {offerCard.Id.Entry} is Uncommon or Rare (got {offerCard.Rarity})");
            Assert(offerCard.IsUpgraded || !offerCard.IsUpgradable,
                $"OPEN_PARCEL card {offerCard.Id.Entry} is Upgraded");
        }
        Assert(parcelSel.OfferedHistory[1].Count == 2
            && parcelSel.OfferedHistory[1].Contains(upgradedKeep)
            && parcelSel.OfferedHistory[1].Contains(upgradedVictim),
            "OPEN_PARCEL downgrade picker offered strictly the 2 upgraded deck cards");
        Assert(p2.Deck.Cards.Count == deck2Before + 1 && ReferenceEquals(p2.Deck.Cards[^1], crossClassOffers[0]),
            "OPEN_PARCEL added chosen cross-class upgraded card to Deck");

        // 3. OPEN_PARCEL_LOCKED even with plenty of Gold when 0 upgraded cards exist (no OPEN_PARCEL_GOLD / CHECK_COAT)
        RunState run3 = SetupTestRun("lug-3");
        Player p3 = run3.Players[0];
        p3.Gold = 200;
        p3.AddRelicInternal(ModelDb.AllRelics.First(r => r.IsTradable && r.Rarity == RelicRarity.Common).ToMutable());
        var ev3Locked = BeginEventForPlayer<ThingsLuggageRack>(p3, run3);
        Assert(ev3Locked.CurrentOptions.Count == 2
            && !ev3Locked.CurrentOptions[0].IsLocked
            && ev3Locked.CurrentOptions[1].IsLocked
            && ev3Locked.CurrentOptions[1].TextKey.EndsWith(".OPEN_PARCEL_LOCKED", StringComparison.Ordinal),
            "OPEN_PARCEL stays locked as OPEN_PARCEL_LOCKED with 0 upgraded cards even at 200 Gold");
    }

    private async Task VerifyAfterHoursGalleyAndRelicsAsync()
    {
        // 1. PACK_CLOCHE: 2 options total (PACK_CLOCHE, STEAL_STEW); locked with 0 potions; discards randomly rolled {TargetPotion},
        //    obtains ThingsSilverCloche -> Turn 1 adds 0-cost universal dish
        RunState run1 = SetupTestRun("gal-1");
        Player p1 = run1.Players[0];
        var evLocked = BeginEventForPlayer<ThingsAfterHoursGalley>(p1, run1);
        Assert(evLocked.CurrentOptions.Count == 2
            && evLocked.CurrentOptions[0].IsLocked
            && !evLocked.CurrentOptions[1].IsLocked,
            "AfterHoursGalley exposes 2 options and locks PACK_CLOCHE with 0 potions");

        await PotionCmd.TryToProcure(ModelDb.Potion<BlockPotion>().ToMutable(), p1);
        await PotionCmd.TryToProcure(ModelDb.Potion<BlockPotion>().ToMutable(), p1);
        var ev1 = BeginEventForPlayer<ThingsAfterHoursGalley>(p1, run1);
        Assert(ev1.CurrentOptions.Count == 2 && !ev1.CurrentOptions[0].IsLocked && ev1.TargetPotion != null,
            "AfterHoursGalley exposes 2 options, unlocks PACK_CLOCHE, and rolls TargetPotion");
        PotionModel rolledPotion = ev1.TargetPotion!;
        int potCountBefore = p1.Potions.Count();
        await ev1.CurrentOptions[0].Chosen();
        Assert(ev1.IsFinished, "PACK_CLOCHE finishes cleanly");
        Assert(p1.Potions.Count() == potCountBefore - 1 && !p1.Potions.Contains(rolledPotion),
            "PACK_CLOCHE discarded exact rolled TargetPotion");
        var cloche = p1.Relics.OfType<ThingsSilverCloche>().FirstOrDefault();
        Assert(cloche != null, "PACK_CLOCHE obtained ThingsSilverCloche");

        var (combat1, room1, cp1) = StartSimpleCombat(run1);
        SetTurnNumber(combat1, cp1, 1);
        int handBefore = cp1.PlayerCombatState!.Hand.Cards.Count;
        await cloche!.AfterPlayerTurnStart(new ThrowingPlayerChoiceContext(), cp1);
        Assert(cp1.PlayerCombatState.Hand.Cards.Count == handBefore + 1,
            "ThingsSilverCloche added 1 dish card to Hand on Turn 1");
        CardModel dish = cp1.PlayerCombatState.Hand.Cards[^1];
        Type[] universalDishTypes =
        [
            typeof(ThingsSeaSaltBisque),
            typeof(ThingsExpressVintage),
            typeof(ThingsCaramelCustard),
            typeof(ThingsCoalFiredSkewer),
            typeof(ThingsEspressoShot),
            typeof(ThingsIcedCitrusFizz),
            typeof(ThingsCoastalOysters),
            typeof(ThingsFlambeCrepe),
        ];
        Assert(universalDishTypes.Contains(dish.GetType()),
            $"ThingsSilverCloche generated a universal Coastal-Express dish (got {dish.GetType().Name})");
        Assert(dish.EnergyCost.GetWithModifiers(CostModifiers.All) == 0,
            $"ThingsSilverCloche dish costs 0 Energy (got {dish.EnergyCost.GetWithModifiers(CostModifiers.All)})");
        // Verify triggers at most once per combat (no extra dish on repeated Turn 1 or Turn 2)
        await cloche.AfterPlayerTurnStart(new ThrowingPlayerChoiceContext(), cp1);
        SetTurnNumber(combat1, cp1, 2);
        await cloche.AfterPlayerTurnStart(new ThrowingPlayerChoiceContext(), cp1);
        Assert(cp1.PlayerCombatState.Hand.Cards.Count == handBefore + 1,
            "ThingsSilverCloche triggers only once on Turn 1 per combat");
        await cloche.AfterCombatEnd(room1);
        DeactivateSyntheticCombat();

        // 2. STEAL_STEW: +5 Max HP, heals 35% Max HP, obtains ThingsStuffedStomach -> Turn 1 -1 draw, +1 Weak, decrements to 0 at combat end
        RunState run2 = SetupTestRun("gal-2");
        Player p2 = run2.Players[0];
        int maxHpBefore = p2.Creature.MaxHp;
        const int startHp = 20;
        p2.Creature.SetCurrentHpInternal(startHp);
        int expectedMaxHp = maxHpBefore + ThingsAfterHoursGalley.StewMaxHp;
        int expectedStewHeal = Math.Max(1,
            (int)Math.Round(expectedMaxHp * (ThingsAfterHoursGalley.StewHealPercent / 100m), MidpointRounding.AwayFromZero));
        int expectedFinalHp = Math.Min(expectedMaxHp, startHp + ThingsAfterHoursGalley.StewMaxHp + expectedStewHeal);

        var ev2 = BeginEventForPlayer<ThingsAfterHoursGalley>(p2, run2);
        await ev2.CurrentOptions[1].Chosen();
        Assert(ev2.IsFinished, "STEAL_STEW finishes cleanly");
        Assert(p2.Creature.MaxHp == expectedMaxHp,
            $"STEAL_STEW increased Max HP by {ThingsAfterHoursGalley.StewMaxHp} ({maxHpBefore} -> {p2.Creature.MaxHp})");
        Assert(p2.Creature.CurrentHp == expectedFinalHp,
            $"STEAL_STEW healed +5 from MaxHP gain + 35% MaxHP ({expectedStewHeal}) to {expectedFinalHp} (got {p2.Creature.CurrentHp})");

        var stomach = p2.Relics.OfType<ThingsStuffedStomach>().FirstOrDefault();
        Assert(stomach != null && stomach.RemainingCombats == 1 && stomach.DisplayAmount == 1 && !stomach.IsUsedUp,
            "STEAL_STEW obtained ThingsStuffedStomach with counter 1");

        var (combat2, room2, cp2) = StartSimpleCombat(run2);
        SetTurnNumber(combat2, cp2, 1);
        Assert(stomach!.ModifyHandDraw(cp2, 5m) == 4m, "ThingsStuffedStomach reduces Turn 1 draw by 1 (5 -> 4)");
        Assert(stomach.ModifyHandDraw(cp2, 1m) == 1m, "ThingsStuffedStomach clamps Turn 1 draw at minimum 1");
        await stomach.AfterPlayerTurnStart(new ThrowingPlayerChoiceContext(), cp2);
        Assert(cp2.Creature.GetPowerAmount<WeakPower>() == ThingsStuffedStomach.WeakStacks,
            $"ThingsStuffedStomach applied {ThingsStuffedStomach.WeakStacks} Weak on Turn 1");
        Assert(stomach.AppliedThisCombat && stomach.Status == RelicStatus.Active,
            "ThingsStuffedStomach tracks active combat application");
        SetTurnNumber(combat2, cp2, 2);
        Assert(stomach.ModifyHandDraw(cp2, 5m) == 5m, "ThingsStuffedStomach does NOT penalize Turn 2 draw");
        await stomach.AfterCombatEnd(room2);
        Assert(stomach.RemainingCombats == 0 && stomach.DisplayAmount == 0 && stomach.IsUsedUp && stomach.Status == RelicStatus.Disabled,
            "ThingsStuffedStomach decrements counter to 0 and disables cleanly at combat end");
        SetTurnNumber(combat2, cp2, 1);
        Assert(stomach.ModifyHandDraw(cp2, 5m) == 5m, "Used-up ThingsStuffedStomach no longer reduces Turn 1 draw");
        DeactivateSyntheticCombat();
    }

    private async Task VerifyCoalTenderAsync()
    {
        // 1. Cancel on SHOVEL_1 (0 dmg, returns to INITIAL) + full 3-stage dig
        RunState run1 = SetupTestRun("coal-1");
        Player p1 = run1.Players[0];
        int hp0 = p1.Creature.CurrentHp;
        int gold0 = p1.Gold;
        int deck0 = p1.Deck.Cards.Count;
        int relics0 = p1.Relics.Count;
        int upg0 = p1.Deck.Cards.Count(c => c.IsUpgraded);

        var ev1 = BeginEventForPlayer<ThingsCoalTender>(p1, run1);
        Assert(ev1.CurrentOptions.Count == 2 && !ev1.CurrentOptions[0].IsLocked,
            "CoalTender INITIAL exposes SHOVEL_1 and TAKE_CHARRED");

        // Cancel on SHOVEL_1
        using (ProbeRuntimeApi.UseSelector(new ProbeCardSelector(-1)))
            await ev1.CurrentOptions[0].Chosen();
        Assert(!ev1.IsFinished && p1.Creature.CurrentHp == hp0 && p1.Gold == gold0 && p1.Deck.Cards.Count == deck0,
            "CoalTender SHOVEL_1 cancel deals 0 damage, removes 0 cards, grants 0 gold");
        Assert(ev1.CurrentOptions[0].TextKey.EndsWith(".SHOVEL_1", StringComparison.Ordinal),
            "CoalTender SHOVEL_1 cancel returns cleanly to INITIAL");

        // Stage 1: 6 dmg + remove 1 + 45G -> STAGE_2
        using (ProbeRuntimeApi.UseSelector(new ProbeCardSelector(0)))
            await ev1.CurrentOptions[0].Chosen();
        Assert(!ev1.IsFinished && ev1.CurrentOptions.Count == 2
            && ev1.CurrentOptions[0].TextKey.EndsWith(".SHOVEL_2", StringComparison.Ordinal)
            && ev1.CurrentOptions[1].TextKey.EndsWith(".STOP", StringComparison.Ordinal),
            "CoalTender Stage 1 advances to STAGE_2 (SHOVEL_2 / STOP)");
        Assert(p1.Creature.CurrentHp == hp0 - ThingsCoalTender.Damage1,
            $"CoalTender Stage 1 dealt {ThingsCoalTender.Damage1} damage");
        Assert(p1.Deck.Cards.Count == deck0 - 1, "CoalTender Stage 1 removed 1 card");
        Assert(p1.Gold == gold0 + ThingsCoalTender.Stage1Gold,
            $"CoalTender Stage 1 granted +{ThingsCoalTender.Stage1Gold} Gold");

        // Stage 2: 12 dmg + remove 1 + 2 random upgrades -> STAGE_3
        using (ProbeRuntimeApi.UseSelector(new ProbeCardSelector(0)))
            await ev1.CurrentOptions[0].Chosen();
        Assert(!ev1.IsFinished && ev1.CurrentOptions.Count == 2
            && ev1.CurrentOptions[0].TextKey.EndsWith(".SHOVEL_3", StringComparison.Ordinal)
            && ev1.CurrentOptions[1].TextKey.EndsWith(".STOP", StringComparison.Ordinal),
            "CoalTender Stage 2 advances to STAGE_3 (SHOVEL_3 / STOP)");
        Assert(p1.Creature.CurrentHp == hp0 - ThingsCoalTender.Damage1 - ThingsCoalTender.Damage2,
            $"CoalTender Stage 2 dealt {ThingsCoalTender.Damage2} additional damage");
        Assert(p1.Deck.Cards.Count == deck0 - 2, "CoalTender Stage 2 removed 1 more card");
        Assert(p1.Deck.Cards.Count(c => c.IsUpgraded) == upg0 + ThingsCoalTender.Stage2Upgrades,
            $"CoalTender Stage 2 randomly upgraded {ThingsCoalTender.Stage2Upgrades} cards");

        // Stage 3: 18 dmg + remove 1 + 1 Rare relic -> finishes
        HashSet<ModelId> relicsBeforeStage3 = p1.Relics.Select(r => r.Id).ToHashSet();
        using (ProbeRuntimeApi.UseSelector(new ProbeCardSelector(0)))
            await ev1.CurrentOptions[0].Chosen();
        Assert(ev1.IsFinished, "CoalTender Stage 3 finishes the event");
        Assert(p1.Creature.CurrentHp == hp0 - ThingsCoalTender.Damage1 - ThingsCoalTender.Damage2 - ThingsCoalTender.Damage3,
            "CoalTender Stage 3 dealt 18 additional damage (36 total)");
        Assert(p1.Deck.Cards.Count == deck0 - 3, "CoalTender Stage 3 removed 1 more card (3 total)");
        Assert(p1.Relics.Count == relics0 + 1, "CoalTender Stage 3 granted 1 relic");
        RelicModel stage3Relic = p1.Relics.First(r => !relicsBeforeStage3.Contains(r.Id));
        Assert(stage3Relic.Rarity == RelicRarity.Rare,
            $"CoalTender Stage 3 granted a Rare relic (got {stage3Relic.Id.Entry}, {stage3Relic.Rarity})");

        // 2. STOP after Stage 1
        RunState run2 = SetupTestRun("coal-2");
        Player p2 = run2.Players[0];
        int hp2 = p2.Creature.CurrentHp;
        int g2 = p2.Gold;
        int d2 = p2.Deck.Cards.Count;
        var ev2 = BeginEventForPlayer<ThingsCoalTender>(p2, run2);
        using (ProbeRuntimeApi.UseSelector(new ProbeCardSelector(0)))
            await ev2.CurrentOptions[0].Chosen();
        Assert(!ev2.IsFinished && ev2.CurrentOptions[1].TextKey.EndsWith(".STOP", StringComparison.Ordinal),
            "CoalTender STAGE_2 exposes STOP");
        await ev2.CurrentOptions[1].Chosen();
        Assert(ev2.IsFinished
            && p2.Creature.CurrentHp == hp2 - ThingsCoalTender.Damage1
            && p2.Gold == g2 + ThingsCoalTender.Stage1Gold
            && p2.Deck.Cards.Count == d2 - 1,
            "CoalTender STOP after Stage 1 retains Stage 1 rewards and finishes cleanly");

        // 3. BURNED.loss lethal protection: NO card removed and NO gold granted if killed by damage!
        RunState run3 = SetupTestRun("coal-3");
        Player p3 = run3.Players[0];
        p3.Creature.SetCurrentHpInternal(4); // less than Damage1 (6)
        int g3 = p3.Gold;
        int d3 = p3.Deck.Cards.Count;
        var ev3 = BeginEventForPlayer<ThingsCoalTender>(p3, run3);
        using (ProbeRuntimeApi.UseSelector(new ProbeCardSelector(0)))
            await ev3.CurrentOptions[0].Chosen();
        Assert(p3.Creature.IsDead && ev3.IsFinished,
            "CoalTender lethal SHOVEL_1 kills player and finishes via BURNED.loss");
        Assert(p3.Gold == g3 && p3.Deck.Cards.Count == d3,
            "CoalTender lethal protection grants 0 Gold and removes 0 cards on death");
        AssertTextClean(ev3.Description!.GetFormattedText(), "CoalTender BURNED.loss finish text");

        // 4. TAKE_CHARRED: 1 random Upgraded Colorless card
        RunState run4 = SetupTestRun("coal-4");
        Player p4 = run4.Players[0];
        int d4 = p4.Deck.Cards.Count;
        var ev4 = BeginEventForPlayer<ThingsCoalTender>(p4, run4);
        await ev4.CurrentOptions[1].Chosen();
        Assert(ev4.IsFinished && p4.Deck.Cards.Count == d4 + 1, "CoalTender TAKE_CHARRED added 1 card and finished");
        CardModel charred = p4.Deck.Cards[^1];
        Assert(charred.Pool.Id == ModelDb.CardPool<ColorlessCardPool>().Id,
            $"TAKE_CHARRED card belongs to ColorlessCardPool (got {charred.Pool.Id.Entry})");
        Assert(charred.IsUpgraded || !charred.IsUpgradable,
            $"TAKE_CHARRED card is Upgraded (got {charred.Id.Entry}, IsUpgraded={charred.IsUpgraded})");
    }

    private async Task VerifyOpenSeaWindowAsync()
    {
        // 1. LET_WIND_TAKE locked when deck contains ONLY Basic cards
        RunState run1 = SetupTestRun("sea-1");
        Player p1 = run1.Players[0];
        Assert(p1.Deck.Cards.All(c => c.Rarity == CardRarity.Basic),
            "Starter deck starts with only Basic cards");
        var evLocked = BeginEventForPlayer<ThingsOpenSeaWindow>(p1, run1);
        Assert(evLocked.CurrentOptions.Count == 2 && evLocked.CurrentOptions[0].IsLocked && !evLocked.CurrentOptions[1].IsLocked,
            "OpenSeaWindow locks LET_WIND_TAKE when only Basic cards exist and keeps HOLD_CORNERS unlocked");

        // 2. Add 4 non-Basic transformable cards -> only non-Basic selectable, max 2 transformed AND upgraded
        Assert(ThingsOpenSeaWindow.MaxTransformCards == 2,
            $"ThingsOpenSeaWindow.MaxTransformCards == 2 (got {ThingsOpenSeaWindow.MaxTransformCards})");
        CardModel nb1 = run1.CreateCard<PommelStrike>(p1);
        CardModel nb2 = run1.CreateCard<ShrugItOff>(p1);
        CardModel nb3 = run1.CreateCard<Anger>(p1);
        CardModel nb4 = run1.CreateCard<PommelStrike>(p1);
        foreach (CardModel c in new[] { nb1, nb2, nb3, nb4 })
            await CardPileCmd.Add(c, PileType.Deck);

        var ev1 = BeginEventForPlayer<ThingsOpenSeaWindow>(p1, run1);
        Assert(!ev1.CurrentOptions[0].IsLocked, "LET_WIND_TAKE unlocks when non-Basic transformable cards exist");

        // Cancel returns to INITIAL cleanly
        using (ProbeRuntimeApi.UseSelector(new ProbeCardSelector(-1)))
            await ev1.CurrentOptions[0].Chosen();
        Assert(!ev1.IsFinished && p1.Deck.Cards.Contains(nb1) && p1.Deck.Cards.Contains(nb4),
            "LET_WIND_TAKE cancel keeps deck unchanged and stays on INITIAL");

        int deckBefore = p1.Deck.Cards.Count;
        HashSet<CardModel> cardsBefore = p1.Deck.Cards.ToHashSet();
        var multiSel = new ProbeMultiCardSelector(4); // asks for 4, capped by maxSelect == 2
        using (ProbeRuntimeApi.UseSelector(multiSel))
            await ev1.CurrentOptions[0].Chosen();

        Assert(ev1.IsFinished, "LET_WIND_TAKE finishes cleanly");
        Assert(multiSel.LastOffered.Count == 4 && multiSel.LastOffered.All(c => c.Rarity != CardRarity.Basic && c.IsTransformable),
            "LET_WIND_TAKE strictly offers only non-Basic transformable cards");
        Assert(multiSel.LastMaxSelect == ThingsOpenSeaWindow.MaxTransformCards,
            $"LET_WIND_TAKE caps maxSelect at {ThingsOpenSeaWindow.MaxTransformCards} (got {multiSel.LastMaxSelect})");
        Assert(p1.Deck.Cards.Count == deckBefore, "LET_WIND_TAKE preserves deck size after transforming 2 cards");
        Assert(!p1.Deck.Cards.Contains(nb1) && !p1.Deck.Cards.Contains(nb2) && p1.Deck.Cards.Contains(nb3) && p1.Deck.Cards.Contains(nb4),
            "LET_WIND_TAKE transformed the 2 selected cards and left the 3rd and 4th untouched");
        List<CardModel> transformedCards = p1.Deck.Cards.Where(c => !cardsBefore.Contains(c)).ToList();
        Assert(transformedCards.Count == 2, $"LET_WIND_TAKE produced 2 transformed cards (got {transformedCards.Count})");
        Assert(transformedCards.All(c => c.IsUpgraded || !c.IsUpgradable) && transformedCards.Count(c => c.IsUpgraded) == 2,
            "LET_WIND_TAKE upgraded both transformed cards");

        // 3. HOLD_CORNERS: cancelable 1-card removal
        RunState run2 = SetupTestRun("sea-2");
        Player p2 = run2.Players[0];
        int deck2Before = p2.Deck.Cards.Count;
        var ev2 = BeginEventForPlayer<ThingsOpenSeaWindow>(p2, run2);
        using (ProbeRuntimeApi.UseSelector(new ProbeCardSelector(-1)))
            await ev2.CurrentOptions[1].Chosen();
        Assert(!ev2.IsFinished && p2.Deck.Cards.Count == deck2Before,
            "HOLD_CORNERS cancel returns to INITIAL with 0 cards removed");

        using (ProbeRuntimeApi.UseSelector(new ProbeCardSelector(0)))
            await ev2.CurrentOptions[1].Chosen();
        Assert(ev2.IsFinished && p2.Deck.Cards.Count == deck2Before - 1,
            "HOLD_CORNERS removed 1 chosen card and finished");
    }

    private async Task VerifyUnclaimedFreightAndRelicsAsync()
    {
        // 1. Page 1 PRY_SEAL -> Page 2 OPENED -> TAKE_RELIC (obtains offered contraband relic with NO Curse)
        RunState run1 = SetupTestRun("freight-1");
        Player p1 = run1.Players[0];
        int cursesBefore = p1.Deck.Cards.Count(c => c.Type == CardType.Curse);
        var ev1 = BeginEventForPlayer<ThingsUnclaimedFreight>(p1, run1);
        Assert(ev1.CurrentOptions.Count == 1
            && ev1.CurrentOptions[0].TextKey.EndsWith(".PRY_SEAL", StringComparison.Ordinal)
            && ev1.OfferedRelic != null,
            "UnclaimedFreight Page 1 exposes PRY_SEAL and pre-rolls a contraband relic");
        RelicModel offered = ev1.OfferedRelic!;
        Assert(offered is ThingsBallastSleeper or ThingsWhistleBrass or ThingsOneWayTicket,
            $"UnclaimedFreight offered a valid contraband relic (got {offered.Id.Entry})");

        await ev1.CurrentOptions[0].Chosen();
        Assert(!ev1.IsFinished && ev1.CurrentOptions.Count == 2
            && ev1.CurrentOptions[0].TextKey.EndsWith(".TAKE_RELIC", StringComparison.Ordinal)
            && ev1.CurrentOptions[1].TextKey.EndsWith(".LEAVE_CURSED", StringComparison.Ordinal),
            "PRY_SEAL transitions to Page 2 OPENED (TAKE_RELIC / LEAVE_CURSED)");

        await ev1.CurrentOptions[0].Chosen();
        Assert(ev1.IsFinished, "TAKE_RELIC finishes UnclaimedFreight");
        Assert(p1.Relics.Any(r => r.Id == offered.Id),
            $"TAKE_RELIC obtained offered contraband relic {offered.Id.Entry}");
        Assert(p1.Deck.Cards.Count(c => c.Type == CardType.Curse) == cursesBefore,
            "TAKE_RELIC added NO Curse to Deck");

        // 2. Page 1 PRY_SEAL -> Page 2 OPENED -> LEAVE_CURSED (0 Gold, 0 Relic, adds 1 random Curse)
        RunState run2 = SetupTestRun("freight-2");
        Player p2 = run2.Players[0];
        int g2 = p2.Gold;
        int curses2Before = p2.Deck.Cards.Count(c => c.Type == CardType.Curse);
        int r2 = p2.Relics.Count;
        var ev2 = BeginEventForPlayer<ThingsUnclaimedFreight>(p2, run2);
        await ev2.CurrentOptions[0].Chosen();
        Assert(!ev2.IsFinished && ev2.CurrentOptions.Count == 2, "UnclaimedFreight Page 2 ready for LEAVE_CURSED");
        await ev2.CurrentOptions[1].Chosen();
        Assert(ev2.IsFinished
            && p2.Gold == g2
            && p2.Relics.Count == r2
            && p2.Deck.Cards.Count(c => c.Type == CardType.Curse) == curses2Before + 1,
            "LEAVE_CURSED granted 0 Gold, 0 Relic, and added 1 random Curse to Deck");

        // 3. Runtime test: ThingsBallastSleeper (+250G on pickup, -1 Energy on Turn 1 of combat)
        RunState run3 = SetupTestRun("freight-ballast");
        Player p3 = run3.Players[0];
        int g3 = p3.Gold;
        await RelicCmd.Obtain<ThingsBallastSleeper>(p3);
        var ballast = p3.Relics.OfType<ThingsBallastSleeper>().FirstOrDefault();
        Assert(ballast != null, "Obtained ThingsBallastSleeper");
        Assert(p3.Gold == g3 + ThingsBallastSleeper.PickupGold,
            $"ThingsBallastSleeper granted +{ThingsBallastSleeper.PickupGold} Gold on pickup");

        var (combat3, _, cp3) = StartSimpleCombat(run3);
        SetTurnNumber(combat3, cp3, 1);
        await PlayerCmd.GainEnergy(3, cp3);
        int energyBeforeTurn1 = cp3.PlayerCombatState!.Energy;
        await ballast!.AfterSideTurnStart(CombatSide.Player, [cp3.Creature], combat3);
        Assert(cp3.PlayerCombatState.Energy == energyBeforeTurn1 - ThingsBallastSleeper.TurnOneEnergyLoss,
            $"ThingsBallastSleeper lost {ThingsBallastSleeper.TurnOneEnergyLoss} Energy on Turn 1");
        SetTurnNumber(combat3, cp3, 2);
        int energyBeforeTurn2 = cp3.PlayerCombatState.Energy;
        await ballast.AfterSideTurnStart(CombatSide.Player, [cp3.Creature], combat3);
        Assert(cp3.PlayerCombatState.Energy == energyBeforeTurn2,
            "ThingsBallastSleeper does NOT lose Energy on Turn 2");
        DeactivateSyntheticCombat();

        // 4. Runtime test: ThingsWhistleBrass (1 Vulnerable on Turn 1, +3 Block on 0-cost card play)
        RunState run4 = SetupTestRun("freight-whistle");
        Player p4 = run4.Players[0];
        await RelicCmd.Obtain<ThingsWhistleBrass>(p4);
        var whistle = p4.Relics.OfType<ThingsWhistleBrass>().FirstOrDefault();
        Assert(whistle != null, "Obtained ThingsWhistleBrass");

        var (combat4, _, cp4) = StartSimpleCombat(run4);
        SetTurnNumber(combat4, cp4, 1);
        await whistle!.AfterSideTurnStart(CombatSide.Player, [cp4.Creature], combat4);
        Assert(cp4.Creature.GetPowerAmount<VulnerablePower>() == ThingsWhistleBrass.StartVulnerableStacks,
            $"ThingsWhistleBrass applied {ThingsWhistleBrass.StartVulnerableStacks} Vulnerable on Turn 1");
        SetTurnNumber(combat4, cp4, 2);
        await whistle.AfterSideTurnStart(CombatSide.Player, [cp4.Creature], combat4);
        Assert(cp4.Creature.GetPowerAmount<VulnerablePower>() == ThingsWhistleBrass.StartVulnerableStacks,
            "ThingsWhistleBrass does NOT reapply Vulnerable on Turn 2");

        CardModel oneCostCard = combat4.CreateCard<StrikeIronclad>(cp4);
        CardModel zeroCostCard = combat4.CreateCard<Anger>(cp4);
        await whistle.AfterCardPlayed(new ThrowingPlayerChoiceContext(), MakePlay(oneCostCard, energyValue: 1));
        Assert(cp4.Creature.Block == 0, "ThingsWhistleBrass grants 0 Block for a 1-cost card play");
        await whistle.AfterCardPlayed(new ThrowingPlayerChoiceContext(), MakePlay(zeroCostCard, energyValue: 0));
        Assert(cp4.Creature.Block == ThingsWhistleBrass.ZeroCostBlock,
            $"ThingsWhistleBrass grants +{ThingsWhistleBrass.ZeroCostBlock} Block when playing a 0-cost card");
        DeactivateSyntheticCombat();

        // 5. Runtime test: ThingsOneWayTicket (duplicates 2 random non-Basic cards on pickup, disables Merchant card removal)
        RunState run5 = SetupTestRun("freight-ticket");
        Player p5 = run5.Players[0];
        Assert(Hook.ShouldAllowMerchantCardRemoval(run5, p5),
            "Merchant card removal is allowed before obtaining ThingsOneWayTicket");
        foreach (CardModel c in new CardModel[]
        {
            run5.CreateCard<PommelStrike>(p5),
            run5.CreateCard<ShrugItOff>(p5),
            run5.CreateCard<Anger>(p5),
        })
        {
            await CardPileCmd.Add(c, PileType.Deck);
        }

        int deck5Before = p5.Deck.Cards.Count;
        int nonBasic5Before = p5.Deck.Cards.Count(c => c.Rarity != CardRarity.Basic);
        int basic5Before = p5.Deck.Cards.Count(c => c.Rarity == CardRarity.Basic);
        await RelicCmd.Obtain<ThingsOneWayTicket>(p5);
        Assert(p5.Relics.Any(r => r is ThingsOneWayTicket), "Obtained ThingsOneWayTicket");
        Assert(p5.Deck.Cards.Count == deck5Before + ThingsOneWayTicket.DuplicateCount,
            $"ThingsOneWayTicket duplicated {ThingsOneWayTicket.DuplicateCount} cards on pickup");
        Assert(p5.Deck.Cards.Count(c => c.Rarity != CardRarity.Basic) == nonBasic5Before + ThingsOneWayTicket.DuplicateCount
            && p5.Deck.Cards.Count(c => c.Rarity == CardRarity.Basic) == basic5Before,
            "ThingsOneWayTicket duplicated 2 non-Basic cards without duplicating Basic cards");
        Assert(!Hook.ShouldAllowMerchantCardRemoval(run5, p5),
            "Hook.ShouldAllowMerchantCardRemoval returns false when owning ThingsOneWayTicket");
    }

    private async Task VerifyBackwardClockAsync()
    {
        // 1. Lock state with 0 upgraded cards -> REWIND_CLOCK locked, WIND_FORWARD unlocked -> upgrades 2 random cards
        RunState run1 = SetupTestRun("clock-1");
        Player p1 = run1.Players[0];
        Assert(p1.Deck.Cards.All(c => !c.IsUpgraded), "Starter deck starts with 0 upgraded cards");
        var ev1 = BeginEventForPlayer<ThingsBackwardClock>(p1, run1);
        Assert(ev1.CurrentOptions.Count == 2 && ev1.CurrentOptions[0].IsLocked && !ev1.CurrentOptions[1].IsLocked,
            "BackwardClock locks REWIND_CLOCK when 0 upgraded cards exist while keeping WIND_FORWARD unlocked");

        await ev1.CurrentOptions[1].Chosen();
        Assert(ev1.IsFinished, "WIND_FORWARD finishes cleanly");
        Assert(p1.Deck.Cards.Count(c => c.IsUpgraded) == ThingsBackwardClock.ForwardUpgradeCount,
            $"WIND_FORWARD randomly upgraded exactly {ThingsBackwardClock.ForwardUpgradeCount} cards (got {p1.Deck.Cards.Count(c => c.IsUpgraded)})");

        // 2. REWIND_CLOCK with N = 3 upgraded cards -> downgrades all 3, gains exact 40 * N Gold AND 4 * N Max HP
        RunState run2 = SetupTestRun("clock-2");
        Player p2 = run2.Players[0];
        const int upgradedCount = 3;
        foreach (CardModel c in p2.Deck.Cards.Take(upgradedCount))
            CardCmd.Upgrade(c);
        Assert(p2.Deck.Cards.Count(c => c.IsUpgraded) == upgradedCount, "Prepared exactly 3 upgraded cards");
        Assert(ThingsBackwardClock.GoldPerCard == 40 && ThingsBackwardClock.MaxHpPerCard == 4,
            "BackwardClock constants are 40 Gold and 4 Max HP per downgraded card");

        int goldBefore = p2.Gold;
        int maxHpBefore = p2.Creature.MaxHp;
        var ev2 = BeginEventForPlayer<ThingsBackwardClock>(p2, run2);
        Assert(!ev2.CurrentOptions[0].IsLocked && !ev2.CurrentOptions[1].IsLocked,
            "BackwardClock unlocks both options when deck has both upgraded and upgradable cards");

        await ev2.CurrentOptions[0].Chosen();
        Assert(ev2.IsFinished, "REWIND_CLOCK finishes cleanly");
        Assert(p2.Deck.Cards.All(c => !c.IsUpgraded), "REWIND_CLOCK downgraded ALL 3 upgraded cards");
        Assert(p2.Gold == goldBefore + upgradedCount * ThingsBackwardClock.GoldPerCard,
            $"REWIND_CLOCK gained exact {upgradedCount * ThingsBackwardClock.GoldPerCard} Gold (40/card)");
        Assert(p2.Creature.MaxHp == maxHpBefore + upgradedCount * ThingsBackwardClock.MaxHpPerCard,
            $"REWIND_CLOCK gained exact {upgradedCount * ThingsBackwardClock.MaxHpPerCard} Max HP (4/card, got +{p2.Creature.MaxHp - maxHpBefore})");

        // 3. Lock state with 0 upgradable cards -> REWIND_CLOCK unlocked, WIND_FORWARD locked
        RunState run3 = SetupTestRun("clock-3");
        Player p3 = run3.Players[0];
        foreach (CardModel c in p3.Deck.Cards.Where(c => c.IsUpgradable))
            CardCmd.Upgrade(c);
        Assert(p3.Deck.Cards.All(c => !c.IsUpgradable) && p3.Deck.Cards.Any(c => c.IsUpgraded),
            "All cards in deck are upgraded with 0 upgradable cards left");
        var ev3 = BeginEventForPlayer<ThingsBackwardClock>(p3, run3);
        Assert(!ev3.CurrentOptions[0].IsLocked && ev3.CurrentOptions[1].IsLocked,
            "BackwardClock locks WIND_FORWARD when 0 upgradable cards remain while keeping REWIND_CLOCK unlocked");
    }

    private async Task VerifyBountyPosterQuestAsync()
    {
        // 1. IsAllowed: true with forward Elite, false with no forward Elite, false when already owning ThingsBountyNotice
        RunState runAllow = SetupTestRun("bounty-allow", withAct3Map: true);
        Assert(ModelDb.Event<ThingsBountyPoster>().IsAllowed(runAllow),
            "ThingsBountyPoster.IsAllowed is true when map has forward Elite");
        MapPoint preBoss = runAllow.Map.GetAllMapPoints()
            .First(mp => mp.PointType != MapPointType.Boss && mp.Children.All(c => c.PointType == MapPointType.Boss));
        runAllow.AddVisitedMapCoord(preBoss.coord);
        Assert(!ModelDb.Event<ThingsBountyPoster>().IsAllowed(runAllow),
            "ThingsBountyPoster.IsAllowed is false when no forward Elite exists");

        // 2. Option 2 (TAKE_DEPOSIT) gains +45 Gold
        RunState runDep = SetupTestRun("bounty-deposit", withAct3Map: true);
        Player pDep = runDep.Players[0];
        int goldBeforeDep = pDep.Gold;
        var evDep = BeginEventForPlayer<ThingsBountyPoster>(pDep, runDep);
        Assert(evDep.CurrentOptions.Count == 2
            && evDep.CurrentOptions[0].TextKey.EndsWith(".TEAR_POSTER", StringComparison.Ordinal)
            && evDep.CurrentOptions[1].TextKey.EndsWith(".TAKE_DEPOSIT", StringComparison.Ordinal),
            "ThingsBountyPoster exposes TEAR_POSTER and TAKE_DEPOSIT");
        await evDep.CurrentOptions[1].Chosen();
        Assert(evDep.IsFinished && pDep.Gold == goldBeforeDep + ThingsBountyPoster.DepositGold,
            $"TAKE_DEPOSIT gained exact +{ThingsBountyPoster.DepositGold} Gold");

        // 3. Option 1 (TEAR_POSTER) adds ThingsBountyNotice & marks 1 reachable Elite
        RunState run1 = SetupTestRun("bounty-quest", withAct3Map: true);
        Player p1 = run1.Players[0];
        var ev1 = BeginEventForPlayer<ThingsBountyPoster>(p1, run1);
        await ev1.CurrentOptions[0].Chosen();
        Assert(ev1.IsFinished, "TEAR_POSTER finishes ThingsBountyPoster");
        ThingsBountyNotice? maybeNotice = p1.Deck.Cards.OfType<ThingsBountyNotice>().FirstOrDefault();
        Assert(maybeNotice != null && maybeNotice.HasMarkedCoord && maybeNotice.BountyActIndex == run1.CurrentActIndex,
            "TEAR_POSTER added ThingsBountyNotice to Deck with marked coord");
        ThingsBountyNotice notice = maybeNotice!;
        MapPoint markedElite = run1.Map.GetPoint(new MapCoord { col = notice.BountyCol, row = notice.BountyRow })!;
        Assert(markedElite.PointType == MapPointType.Elite && markedElite.Quests.Contains(notice),
            "Marked map point is an Elite containing ThingsBountyNotice in Quests");
        Assert(run1.Map.GetAllMapPoints().Count(mp => mp.Quests.Contains(notice)) == 1,
            "Exactly 1 map point carries ThingsBountyNotice quest badge");
        Assert(!ModelDb.Event<ThingsBountyPoster>().IsAllowed(run1),
            "ThingsBountyPoster.IsAllowed is false once player owns ThingsBountyNotice");

        // 4. Entering marked Elite combat: BeforeCombatStart empowers enemies (+20% MaxHp, +2 Strength)
        run1.AddVisitedMapCoord(markedElite.coord);
        var (combat1, room1, _) = StartSimpleCombat(run1);
        Dictionary<Creature, int> baseMaxHps = combat1.Enemies.ToDictionary(e => e, e => e.MaxHp);
        await Hook.BeforeCombatStart(run1, combat1);
        foreach (Creature enemy in combat1.Enemies)
        {
            int baseHp = baseMaxHps[enemy];
            int expectedBonus = Math.Max(1, (int)Math.Round(baseHp * (ThingsBountyNotice.EnrageMaxHpPercent / 100m)));
            Assert(enemy.MaxHp == baseHp + expectedBonus,
                $"BountyNotice increased enemy MaxHp by +20% ({baseHp} -> {enemy.MaxHp}, expected {baseHp + expectedBonus})");
            Assert(enemy.GetPowerAmount<StrengthPower>() == ThingsBountyNotice.EnrageStrength,
                $"BountyNotice applied +{ThingsBountyNotice.EnrageStrength} Strength to enraged Elite");
        }

        // Winning via AfterCombatVictory grants +150 Gold + 1 Rare Relic extra rewards, removes card, clears badge
        await Hook.AfterCombatVictory(run1, combat1, room1);
        Assert(room1.ExtraRewards.TryGetValue(p1, out List<Reward>? extraRewards) && extraRewards != null,
            "BountyNotice AfterCombatVictory added ExtraRewards for owner");
        List<Reward> extraList = extraRewards!;
        GoldReward? goldRew = extraList.OfType<GoldReward>().FirstOrDefault();
        RelicReward? relicRew = extraList.OfType<RelicReward>().FirstOrDefault();
        Assert(goldRew != null && goldRew.Amount == ThingsBountyNotice.BonusGold,
            $"BountyNotice granted +{ThingsBountyNotice.BonusGold} Gold reward (got {goldRew?.Amount})");
        Assert(relicRew != null && relicRew.Relic != null && relicRew.Relic.Rarity == RelicRarity.Rare,
            $"BountyNotice granted 1 Rare Relic reward (got {relicRew?.Relic?.Id.Entry}, {relicRew?.Relic?.Rarity})");
        Assert(notice.BountySettled, "BountyNotice marked BountySettled = true");
        Assert(!p1.Deck.Cards.Contains(notice), "BountyNotice removed from Deck on victory");
        Assert(!markedElite.Quests.Contains(notice), "Map quest badge cleared from marked Elite on victory");
        DeactivateSyntheticCombat();

        // 4b. Also verify Hook.ModifyRewards path (TryModifyRewardsLate) + idempotency with AfterCombatVictory
        RunState run1b = SetupTestRun("bounty-rewards-hook", withAct3Map: true);
        Player p1b = run1b.Players[0];
        var ev1b = BeginEventForPlayer<ThingsBountyPoster>(p1b, run1b);
        await ev1b.CurrentOptions[0].Chosen();
        ThingsBountyNotice notice1b = p1b.Deck.Cards.OfType<ThingsBountyNotice>().Single();
        MapPoint marked1b = run1b.Map.GetPoint(new MapCoord { col = notice1b.BountyCol, row = notice1b.BountyRow })!;
        run1b.AddVisitedMapCoord(marked1b.coord);
        var (combat1b, room1b, _) = StartSimpleCombat(run1b);
        List<Reward> hookRewards = [];
        Hook.ModifyRewards(run1b, p1b, hookRewards, room1b);
        Assert(hookRewards.OfType<GoldReward>().Any(g => g.Amount == ThingsBountyNotice.BonusGold),
            "Hook.ModifyRewards added +150 Gold reward via TryModifyRewardsLate");
        Assert(hookRewards.OfType<RelicReward>().Any(r => r.Relic != null && r.Relic.Rarity == RelicRarity.Rare),
            "Hook.ModifyRewards added 1 Rare Relic reward via TryModifyRewardsLate");
        await Hook.AfterCombatVictory(run1b, combat1b, room1b);
        Assert(!room1b.ExtraRewards.ContainsKey(p1b),
            "AfterCombatVictory does not double-grant rewards when TryModifyRewardsLate already settled bounty");
        Assert(!p1b.Deck.Cards.Contains(notice1b) && !marked1b.Quests.Contains(notice1b),
            "AfterCombatVictory still removes card and clears map badge after ModifyRewards");
        DeactivateSyntheticCombat();

        // 5. Next-Act carryover (ModifyGeneratedMapLate + AfterMapGenerated marks a fresh Elite on new Act map)
        RunState runCarry = SetupTestRun("bounty-carry", withAct3Map: false);
        Player pCarry = runCarry.Players[0];
        runCarry.CurrentActIndex = 0;
        runCarry.Act.GenerateRooms(runCarry.Rng.UpFront, UnlockState.all, isMultiplayer: false);
        runCarry.Map = new StandardActMap(runCarry.Rng.UpFront, runCarry.Act, isMultiplayer: false, shouldReplaceTreasureWithElites: false);
        var evCarry = BeginEventForPlayer<ThingsBountyPoster>(pCarry, runCarry);
        await evCarry.CurrentOptions[0].Chosen();
        ThingsBountyNotice noticeCarry = pCarry.Deck.Cards.OfType<ThingsBountyNotice>().Single();
        Assert(noticeCarry.BountyActIndex == 0 && noticeCarry.HasMarkedCoord,
            "BountyNotice marked Act 0 Elite initially");

        runCarry.CurrentActIndex = 1;
        runCarry.Act.GenerateRooms(runCarry.Rng.UpFront, UnlockState.all, isMultiplayer: false);
        ActMap act1Map = new StandardActMap(runCarry.Rng.UpFront, runCarry.Act, isMultiplayer: false, shouldReplaceTreasureWithElites: false);
        act1Map = Hook.ModifyGeneratedMapLate(runCarry, act1Map, 1);
        runCarry.Map = act1Map;
        await Hook.AfterMapGenerated(runCarry, act1Map, 1);
        Assert(noticeCarry.BountyActIndex == 1 && noticeCarry.HasMarkedCoord,
            "Next-Act carryover updated BountyActIndex to 1 with marked coord");
        MapPoint act1Marked = act1Map.GetPoint(new MapCoord { col = noticeCarry.BountyCol, row = noticeCarry.BountyRow })!;
        Assert(act1Marked.PointType == MapPointType.Elite && act1Marked.Quests.Contains(noticeCarry),
            "Next-Act carryover marked a fresh Elite on Act 1 map with quest badge");

        // 6. 2P multiplayer: click-order-independent shared elite mark, single empowerment, both players settle, shared carryover
        RunState runMpA = SetupTestRun("bounty-mp-shared", playerCount: 2, withAct3Map: true);
        var evMpA0 = BeginEventForPlayer<ThingsBountyPoster>(runMpA.Players[0], runMpA);
        var evMpA1 = BeginEventForPlayer<ThingsBountyPoster>(runMpA.Players[1], runMpA);
        await evMpA0.CurrentOptions[0].Chosen();
        await evMpA1.CurrentOptions[0].Chosen();
        ThingsBountyNotice nMpA0 = runMpA.Players[0].Deck.Cards.OfType<ThingsBountyNotice>().Single();
        ThingsBountyNotice nMpA1 = runMpA.Players[1].Deck.Cards.OfType<ThingsBountyNotice>().Single();
        Assert(nMpA0.HasMarkedCoord && nMpA1.HasMarkedCoord &&
               nMpA0.BountyActIndex == nMpA1.BountyActIndex &&
               nMpA0.BountyCol == nMpA1.BountyCol &&
               nMpA0.BountyRow == nMpA1.BountyRow,
            $"2P BountyNotice must mark identical Elite (P0=({nMpA0.BountyCol},{nMpA0.BountyRow}), P1=({nMpA1.BountyCol},{nMpA1.BountyRow}))");

        // Opposite click order (P1 before P0) must produce the exact same coord (checksum safety)
        RunState runMpB = SetupTestRun("bounty-mp-shared", playerCount: 2, withAct3Map: true);
        var evMpB0 = BeginEventForPlayer<ThingsBountyPoster>(runMpB.Players[0], runMpB);
        var evMpB1 = BeginEventForPlayer<ThingsBountyPoster>(runMpB.Players[1], runMpB);
        await evMpB1.CurrentOptions[0].Chosen();
        await evMpB0.CurrentOptions[0].Chosen();
        ThingsBountyNotice nMpB0 = runMpB.Players[0].Deck.Cards.OfType<ThingsBountyNotice>().Single();
        ThingsBountyNotice nMpB1 = runMpB.Players[1].Deck.Cards.OfType<ThingsBountyNotice>().Single();
        Assert(nMpB0.BountyCol == nMpA0.BountyCol && nMpB0.BountyRow == nMpA0.BountyRow &&
               nMpB1.BountyCol == nMpA0.BountyCol && nMpB1.BountyRow == nMpA0.BountyRow,
            "2P BountyNotice mark must be strictly click-order independent");

        // Exactly 1 map point carries the bounty quest badge (containing both cards)
        List<MapPoint> badgedElites = runMpA.Map.GetAllMapPoints()
            .Where(mp => mp.Quests.OfType<ThingsBountyNotice>().Any())
            .ToList();
        Assert(badgedElites.Count == 1 && badgedElites[0].Quests.Contains(nMpA0) && badgedElites[0].Quests.Contains(nMpA1),
            $"Expected 1 shared badged Elite containing both players' notices (got {badgedElites.Count})");

        // BeforeCombatStart empowers ONCE (+20% HP, +2 Str), NOT compounded across 2P
        MapPoint sharedElite = badgedElites[0];
        runMpA.AddVisitedMapCoord(sharedElite.coord);
        var (combatMp, roomMp, _) = StartSimpleCombat(runMpA);
        Creature enemyMp = combatMp.Enemies[0];
        int baseHpMp = enemyMp.MaxHp;
        int expectedBonusHpMp = Math.Max(1, (int)Math.Round(baseHpMp * (ThingsBountyNotice.EnrageMaxHpPercent / 100m)));
        await Hook.BeforeCombatStart(runMpA, combatMp);
        Assert(enemyMp.MaxHp == baseHpMp + expectedBonusHpMp,
            $"2P BountyNotice must empower MaxHp ONCE ({baseHpMp} + {expectedBonusHpMp}, got {enemyMp.MaxHp})");
        Assert(enemyMp.GetPowerAmount<StrengthPower>() == ThingsBountyNotice.EnrageStrength,
            $"2P BountyNotice must grant Strength ONCE ({ThingsBountyNotice.EnrageStrength}, got {enemyMp.GetPowerAmount<StrengthPower>()})");

        // AfterCombatVictory settles BOTH players
        await Hook.AfterCombatVictory(runMpA, combatMp, roomMp);
        foreach (Player mpPlayer in runMpA.Players)
        {
            Assert(roomMp.ExtraRewards.TryGetValue(mpPlayer, out var mpRewards) && mpRewards != null,
                $"2P BountyNotice missing ExtraRewards for player {mpPlayer.NetId}");
            Assert(mpRewards!.OfType<GoldReward>().Any(g => g.Amount == ThingsBountyNotice.BonusGold),
                $"2P BountyNotice missing +{ThingsBountyNotice.BonusGold} Gold for player {mpPlayer.NetId}");
            Assert(mpRewards!.OfType<RelicReward>().Any(r => r.Relic != null && r.Relic.Rarity == RelicRarity.Rare),
                $"2P BountyNotice missing Rare Relic for player {mpPlayer.NetId}");
            Assert(!mpPlayer.Deck.Cards.OfType<ThingsBountyNotice>().Any(),
                $"2P BountyNotice not removed from player {mpPlayer.NetId} deck");
        }
        Assert(!sharedElite.Quests.OfType<ThingsBountyNotice>().Any(),
            "Shared Elite quest badge cleared after both players settled");
        DeactivateSyntheticCombat();

        // Fallback empowerer when P0 hooks are deactivated (e.g. P0 dead on entry)
        runMpB.AddVisitedMapCoord(sharedElite.coord);
        var (combatMpDead, _, _) = StartSimpleCombat(runMpB);
        Creature enemyMpDead = combatMpDead.Enemies[0];
        int baseHpDead = enemyMpDead.MaxHp;
        runMpB.Players[0].DeactivateHooks();
        await Hook.BeforeCombatStart(runMpB, combatMpDead);
        Assert(enemyMpDead.GetPowerAmount<StrengthPower>() == ThingsBountyNotice.EnrageStrength &&
               enemyMpDead.MaxHp > baseHpDead,
            "P1 BountyNotice still empowers marked Elite when P0 hooks are inactive");
        runMpB.Players[0].ActivateHooks();
        DeactivateSyntheticCombat();

        // 2P next-Act carryover keeps identical coord for both players
        RunState runMpCarry = SetupTestRun("bounty-mp-carry", playerCount: 2, withAct3Map: false);
        runMpCarry.CurrentActIndex = 0;
        runMpCarry.Act.GenerateRooms(runMpCarry.Rng.UpFront, UnlockState.all, isMultiplayer: true);
        runMpCarry.Map = new StandardActMap(runMpCarry.Rng.UpFront, runMpCarry.Act, isMultiplayer: true, shouldReplaceTreasureWithElites: false);
        await BeginEventForPlayer<ThingsBountyPoster>(runMpCarry.Players[0], runMpCarry).CurrentOptions[0].Chosen();
        await BeginEventForPlayer<ThingsBountyPoster>(runMpCarry.Players[1], runMpCarry).CurrentOptions[0].Chosen();
        runMpCarry.CurrentActIndex = 1;
        runMpCarry.Act.GenerateRooms(runMpCarry.Rng.UpFront, UnlockState.all, isMultiplayer: true);
        ActMap mpAct1Map = new StandardActMap(runMpCarry.Rng.UpFront, runMpCarry.Act, isMultiplayer: true, shouldReplaceTreasureWithElites: false);
        mpAct1Map = Hook.ModifyGeneratedMapLate(runMpCarry, mpAct1Map, 1);
        runMpCarry.Map = mpAct1Map;
        await Hook.AfterMapGenerated(runMpCarry, mpAct1Map, 1);
        ThingsBountyNotice nc0 = runMpCarry.Players[0].Deck.Cards.OfType<ThingsBountyNotice>().Single();
        ThingsBountyNotice nc1 = runMpCarry.Players[1].Deck.Cards.OfType<ThingsBountyNotice>().Single();
        Assert(nc0.BountyActIndex == 1 && nc1.BountyActIndex == 1 &&
               nc0.BountyCol == nc1.BountyCol && nc0.BountyRow == nc1.BountyRow,
            $"2P next-Act carryover must keep identical Elite (P0=({nc0.BountyCol},{nc0.BountyRow}), P1=({nc1.BountyCol},{nc1.BountyRow}))");
    }

    private async Task VerifyRegisteredMailQuestAsync()
    {
        // 1. IsAllowed: true with forward Shop, false with no forward Shop
        var (runAllow, _, mapAllow) = SetupJourneyActRun("mail-allow");
        Assert(ModelDb.Event<ThingsRegisteredMail>().IsAllowed(runAllow),
            "ThingsRegisteredMail.IsAllowed is true when forward Shop exists");
        MapPoint preBoss = mapAllow.GetAllMapPoints()
            .First(mp => mp.PointType != MapPointType.Boss && mp.Children.All(c => c.PointType == MapPointType.Boss));
        runAllow.AddVisitedMapCoord(preBoss.coord);
        Assert(!ModelDb.Event<ThingsRegisteredMail>().IsAllowed(runAllow),
            "ThingsRegisteredMail.IsAllowed is false when no forward Shop exists");

        // 2. Option 2 (OPEN_MAIL) offers exact 2 FoulPotion rewards
        var (runOpen, _, _) = SetupJourneyActRun("mail-open");
        Player pOpen = runOpen.Players[0];
        var evOpen = BeginEventForPlayer<ThingsRegisteredMail>(pOpen, runOpen);
        Assert(evOpen.CurrentOptions.Count == 2
            && evOpen.CurrentOptions[0].TextKey.EndsWith(".ACCEPT_DELIVERY", StringComparison.Ordinal)
            && evOpen.CurrentOptions[1].TextKey.EndsWith(".OPEN_MAIL", StringComparison.Ordinal),
            "ThingsRegisteredMail exposes ACCEPT_DELIVERY and OPEN_MAIL");

        List<Reward> offeredMailRewards = [];
        RewardsSet.testSelector = async set =>
        {
            offeredMailRewards.Clear();
            offeredMailRewards.AddRange(set.Rewards);
            foreach (Reward r in set.Rewards)
                await RunManager.Instance.RewardsSetSynchronizer.SelectLocalReward(r);
        };
        try
        {
            await evOpen.CurrentOptions[1].Chosen();
        }
        finally
        {
            RewardsSet.testSelector = null;
        }
        Assert(evOpen.IsFinished, "OPEN_MAIL finishes cleanly");
        Assert(offeredMailRewards.Count == ThingsRegisteredMail.FoulPotionCount
            && offeredMailRewards.All(r => r is PotionReward pr && pr.Potion is FoulPotion),
            $"OPEN_MAIL offered exact {ThingsRegisteredMail.FoulPotionCount} FoulPotion rewards");
        Assert(pOpen.Potions.Count(pot => pot is FoulPotion) == ThingsRegisteredMail.FoulPotionCount,
            "Player procured both FoulPotions from OPEN_MAIL rewards");

        // 3. Option 1 (ACCEPT_DELIVERY) adds ThingsExpressMail & marks 1 reachable Shop
        var (run1, _, map1) = SetupJourneyActRun("mail-deliver");
        Player p1 = run1.Players[0];
        var ev1 = BeginEventForPlayer<ThingsRegisteredMail>(p1, run1);
        await ev1.CurrentOptions[0].Chosen();
        Assert(ev1.IsFinished, "ACCEPT_DELIVERY finishes cleanly");
        ThingsExpressMail? maybeMail = p1.Deck.Cards.OfType<ThingsExpressMail>().FirstOrDefault();
        Assert(maybeMail != null && maybeMail.HasMarkedCoord && maybeMail.MailActIndex == run1.CurrentActIndex
            && !maybeMail.DeliveredAtMarkedMerchant && !maybeMail.PostagePaid,
            "ACCEPT_DELIVERY added ThingsExpressMail with marked Shop coord");
        ThingsExpressMail mail = maybeMail!;
        MapPoint markedShop = map1.GetPoint(new MapCoord { col = mail.MailCol, row = mail.MailRow })!;
        Assert(markedShop.PointType == MapPointType.Shop && markedShop.Quests.Contains(mail),
            "Marked map point is a Shop carrying ThingsExpressMail quest badge");
        Assert(map1.GetAllMapPoints().Count(mp => mp.Quests.Contains(mail)) == 1,
            "Exactly 1 map point carries ThingsExpressMail quest badge");

        // 4. Entering marked MerchantRoom: 7折 (0.70m), +120G postage, badge cleared, idempotent on reload, removed at next room
        int goldBeforeDelivery = p1.Gold;
        run1.AddVisitedMapCoord(markedShop.coord);
        MerchantRoom shopRoom = new();
        run1.PushRoom(shopRoom);
        await Hook.BeforeRoomEntered(run1, shopRoom);
        Assert(mail.DeliveredAtMarkedMerchant, "BeforeRoomEntered at marked Shop flagged DeliveredAtMarkedMerchant");
        await Hook.AfterRoomEntered(run1, shopRoom);
        Assert(mail.PostagePaid, "AfterRoomEntered set PostagePaid = true");
        Assert(p1.Gold == goldBeforeDelivery + ThingsExpressMail.PostageGold,
            $"ExpressMail paid +{ThingsExpressMail.PostageGold} Gold postage on delivery");
        Assert(!markedShop.Quests.Contains(mail), "Map quest badge cleared from marked Shop upon delivery");
        Assert(p1.Deck.Cards.Contains(mail), "ExpressMail stays in Deck during the marked Shop visit for 70% pricing");

        MerchantRelicEntry testEntry = new(ModelDb.Relic<Lantern>().ToMutable(), p1);
        decimal discounted = Hook.ModifyMerchantPrice(run1, p1, testEntry, 200m);
        Assert(discounted == 200m * ThingsExpressMail.PriceMultiplier && discounted == 140m,
            $"ModifyMerchantPrice applies 0.70m discount (200 -> {discounted})");

        // Idempotency check on save/reload re-entry at same marked Shop
        await Hook.BeforeRoomEntered(run1, shopRoom);
        await Hook.AfterRoomEntered(run1, shopRoom);
        Assert(p1.Gold == goldBeforeDelivery + ThingsExpressMail.PostageGold && mail.PostagePaid,
            "Reloading inside marked Shop does not pay postage a second time");
        Assert(p1.Deck.Cards.Contains(mail), "ExpressMail remains active while still inside the marked Shop");

        // Entering a subsequent non-marked room removes ThingsExpressMail from Deck
        MapPoint nextRoomPt = map1.GetAllMapPoints().First(mp => mp.coord != markedShop.coord);
        run1.AddVisitedMapCoord(nextRoomPt.coord);
        await Hook.BeforeRoomEntered(run1, new RestSiteRoom());
        Assert(!p1.Deck.Cards.Contains(mail),
            "Entering a subsequent non-marked room removes ThingsExpressMail from Deck");

        // 2P multiplayer: click-order-independent shared Shop mark
        var (runMailMpA, _, _) = SetupJourneyActRun("mail-mp-shared", playerCount: 2);
        await BeginEventForPlayer<ThingsRegisteredMail>(runMailMpA.Players[0], runMailMpA).CurrentOptions[0].Chosen();
        await BeginEventForPlayer<ThingsRegisteredMail>(runMailMpA.Players[1], runMailMpA).CurrentOptions[0].Chosen();
        ThingsExpressMail mA0 = runMailMpA.Players[0].Deck.Cards.OfType<ThingsExpressMail>().Single();
        ThingsExpressMail mA1 = runMailMpA.Players[1].Deck.Cards.OfType<ThingsExpressMail>().Single();
        Assert(mA0.HasMarkedCoord && mA1.HasMarkedCoord && mA0.MailCol == mA1.MailCol && mA0.MailRow == mA1.MailRow,
            $"2P ExpressMail must mark identical Shop (P0=({mA0.MailCol},{mA0.MailRow}), P1=({mA1.MailCol},{mA1.MailRow}))");

        var (runMailMpB, _, _) = SetupJourneyActRun("mail-mp-shared", playerCount: 2);
        await BeginEventForPlayer<ThingsRegisteredMail>(runMailMpB.Players[1], runMailMpB).CurrentOptions[0].Chosen();
        await BeginEventForPlayer<ThingsRegisteredMail>(runMailMpB.Players[0], runMailMpB).CurrentOptions[0].Chosen();
        ThingsExpressMail mB0 = runMailMpB.Players[0].Deck.Cards.OfType<ThingsExpressMail>().Single();
        Assert(mB0.MailCol == mA0.MailCol && mB0.MailRow == mA0.MailRow,
            "2P ExpressMail mark must be click-order independent");
    }

    private async Task VerifyStarBlankQuestAndRelicsAsync()
    {
        // 1. Option 2 (SHATTER_SCRAP) randomly upgrades up to 2 cards of any type
        RunState run1 = SetupTestRun("star-scrap", withAct3Map: true);
        Player p1 = run1.Players[0];
        var ev1 = BeginEventForPlayer<ThingsStarBlank>(p1, run1);
        Assert(ev1.CurrentOptions.Count == 2
            && ev1.CurrentOptions[0].TextKey.EndsWith(".TAKE_BLANK", StringComparison.Ordinal)
            && ev1.CurrentOptions[1].TextKey.EndsWith(".SHATTER_SCRAP", StringComparison.Ordinal),
            "ThingsStarBlank exposes TAKE_BLANK and SHATTER_SCRAP");
        await ev1.CurrentOptions[1].Chosen();
        Assert(ev1.IsFinished, "SHATTER_SCRAP finishes cleanly");
        Assert(p1.Deck.Cards.Count(c => c.IsUpgraded) == 2,
            "SHATTER_SCRAP randomly upgraded exactly 2 cards of any type");

        // 2. When all cards upgraded, Option 2 locks as SHATTER_SCRAP_LOCKED (no SHATTER_SCRAP_GOLD)
        RunState run2 = SetupTestRun("star-scrap-locked", withAct3Map: true);
        Player p2 = run2.Players[0];
        foreach (CardModel c in p2.Deck.Cards.Where(c => c.IsUpgradable))
            CardCmd.Upgrade(c);
        var ev2 = BeginEventForPlayer<ThingsStarBlank>(p2, run2);
        Assert(ev2.CurrentOptions.Count == 2
            && !ev2.CurrentOptions[0].IsLocked
            && ev2.CurrentOptions[1].IsLocked
            && ev2.CurrentOptions[1].TextKey.EndsWith(".SHATTER_SCRAP_LOCKED", StringComparison.Ordinal),
            "ThingsStarBlank locks Option 2 as SHATTER_SCRAP_LOCKED when 0 upgradable cards remain");

        // 3. Option 1 (TAKE_BLANK) adds ThingsStarBlankQuest & random ThingsForgeStarBlankRestSiteOption at RestSite
        static bool IsStarRelic(RelicModel r) => r is ThingsStarBlade or ThingsStarAegis or ThingsStarMirror;

        RunState run3 = SetupTestRun("star-take", withAct3Map: true);
        Player p3 = run3.Players[0];
        var ev3 = BeginEventForPlayer<ThingsStarBlank>(p3, run3);
        await ev3.CurrentOptions[0].Chosen();
        Assert(ev3.IsFinished && p3.Deck.Cards.OfType<ThingsStarBlankQuest>().Count() == 1,
            "TAKE_BLANK added ThingsStarBlankQuest to Deck");
        List<RestSiteOption> starRestOpts = RestSiteOption.Generate(p3);
        ThingsForgeStarBlankRestSiteOption? forgeOpt = starRestOpts.OfType<ThingsForgeStarBlankRestSiteOption>().SingleOrDefault();
        Assert(forgeOpt != null,
            "RestSiteOption.Generate includes ThingsForgeStarBlankRestSiteOption when owning ThingsStarBlankQuest");

        // 3a. Direct OnSelect consumes quest and grants exactly 1 of the 3 Star relics; repeat call without quest returns false
        int relicsBeforeForge = p3.Relics.Count;
        bool forged = await forgeOpt!.OnSelect();
        Assert(forged, "ThingsForgeStarBlankRestSiteOption.OnSelect succeeded");
        Assert(!p3.Deck.Cards.OfType<ThingsStarBlankQuest>().Any(),
            "ThingsForgeStarBlankRestSiteOption removed ThingsStarBlankQuest from Deck");
        RelicModel[] forgedStarRelics = p3.Relics.Where(IsStarRelic).ToArray();
        Assert(forgedStarRelics.Length == 1 && p3.Relics.Count == relicsBeforeForge + 1,
            $"ThingsForgeStarBlankRestSiteOption obtained exactly 1 Star relic (got {string.Join(",", forgedStarRelics.Select(r => r.Id.Entry))})");

        int relicsAfterForge = p3.Relics.Count;
        bool forgedAgain = await forgeOpt.OnSelect();
        Assert(!forgedAgain && p3.Relics.Count == relicsAfterForge,
            "ThingsForgeStarBlankRestSiteOption.OnSelect without quest returns false and adds no relic");

        // 3b. Determinism (same seed -> same relic) and multi-seed sweep covering Blade, Aegis, Mirror
        async Task<ModelId> ForgeStarForSeedAsync(string seed)
        {
            RunState r = SetupTestRun(seed, withAct3Map: true);
            Player pl = r.Players[0];
            await CardPileCmd.Add(r.CreateCard<ThingsStarBlankQuest>(pl), PileType.Deck);
            ThingsForgeStarBlankRestSiteOption opt = RestSiteOption.Generate(pl)
                .OfType<ThingsForgeStarBlankRestSiteOption>().Single();
            bool ok = await opt.OnSelect();
            Assert(ok && !pl.Deck.Cards.OfType<ThingsStarBlankQuest>().Any(),
                $"Forge Star succeeded and removed quest for seed {seed}");
            return pl.Relics.Where(IsStarRelic).Single().Id;
        }

        ModelId detA = await ForgeStarForSeedAsync("star-forge-det-seed");
        ModelId detB = await ForgeStarForSeedAsync("star-forge-det-seed");
        Assert(detA == detB, $"Forge Star is deterministic for identical seed ({detA.Entry} vs {detB.Entry})");

        HashSet<ModelId> seenStarIds = [];
        for (int i = 0; i < 60 && seenStarIds.Count < 3; i++)
        {
            seenStarIds.Add(await ForgeStarForSeedAsync($"star-forge-sweep-{i}"));
        }
        Assert(seenStarIds.Contains(ModelDb.Relic<ThingsStarBlade>().Id)
            && seenStarIds.Contains(ModelDb.Relic<ThingsStarAegis>().Id)
            && seenStarIds.Contains(ModelDb.Relic<ThingsStarMirror>().Id),
            $"Forge Star seed sweep produced all 3 Star relics (saw: {string.Join(", ", seenStarIds.Select(id => id.Entry))})");

        // 3c. Duplicate avoidance (pre-owning 2 of 3 guarantees rolling the 3rd) + safe fallback when owning all 3
        (ModelId OwnedA, ModelId OwnedB, ModelId ExpectedMissing)[] dupAvoidCases =
        [
            (ModelDb.Relic<ThingsStarBlade>().Id, ModelDb.Relic<ThingsStarAegis>().Id, ModelDb.Relic<ThingsStarMirror>().Id),
            (ModelDb.Relic<ThingsStarBlade>().Id, ModelDb.Relic<ThingsStarMirror>().Id, ModelDb.Relic<ThingsStarAegis>().Id),
            (ModelDb.Relic<ThingsStarAegis>().Id, ModelDb.Relic<ThingsStarMirror>().Id, ModelDb.Relic<ThingsStarBlade>().Id),
        ];
        foreach (var (ownedA, ownedB, expectedMissing) in dupAvoidCases)
        {
            RunState dupRun = SetupTestRun($"star-forge-dup-{expectedMissing.Entry}", withAct3Map: true);
            Player dupPlayer = dupRun.Players[0];
            await RelicCmd.Obtain(ModelDb.GetById<RelicModel>(ownedA).ToMutable(), dupPlayer);
            await RelicCmd.Obtain(ModelDb.GetById<RelicModel>(ownedB).ToMutable(), dupPlayer);
            await CardPileCmd.Add(dupRun.CreateCard<ThingsStarBlankQuest>(dupPlayer), PileType.Deck);
            ThingsForgeStarBlankRestSiteOption dupOpt = RestSiteOption.Generate(dupPlayer)
                .OfType<ThingsForgeStarBlankRestSiteOption>().Single();
            bool dupOk = await dupOpt.OnSelect();
            Assert(dupOk && !dupPlayer.Deck.Cards.OfType<ThingsStarBlankQuest>().Any(),
                $"Duplicate-avoiding Forge Star succeeded for missing {expectedMissing.Entry}");
            Assert(dupPlayer.GetRelicById(expectedMissing) != null,
                $"Pre-owning 2 Star relics guarantees rolling the 3rd unowned relic ({expectedMissing.Entry})");
        }

        RunState all3Run = SetupTestRun("star-forge-all3-fallback", withAct3Map: true);
        Player all3Player = all3Run.Players[0];
        await RelicCmd.Obtain<ThingsStarBlade>(all3Player);
        await RelicCmd.Obtain<ThingsStarAegis>(all3Player);
        await RelicCmd.Obtain<ThingsStarMirror>(all3Player);
        await CardPileCmd.Add(all3Run.CreateCard<ThingsStarBlankQuest>(all3Player), PileType.Deck);
        int all3RelicsBefore = all3Player.Relics.Count;
        ThingsForgeStarBlankRestSiteOption all3Opt = RestSiteOption.Generate(all3Player)
            .OfType<ThingsForgeStarBlankRestSiteOption>().Single();
        bool all3Ok = await all3Opt.OnSelect();
        Assert(all3Ok && !all3Player.Deck.Cards.OfType<ThingsStarBlankQuest>().Any()
            && all3Player.Relics.Count == all3RelicsBefore + 1,
            $"Forge Star fallback when pre-owning all 3 Star relics succeeds safely without throwing (relics={all3Player.Relics.Count})");

        // 3d. 2P multiplayer click-order independence: (P1, P2) vs (P2, P1) on identical seed
        RunState mpRunA = SetupTestRun("star-forge-mp-order", playerCount: 2, withAct3Map: true);
        await CardPileCmd.Add(mpRunA.CreateCard<ThingsStarBlankQuest>(mpRunA.Players[0]), PileType.Deck);
        await CardPileCmd.Add(mpRunA.CreateCard<ThingsStarBlankQuest>(mpRunA.Players[1]), PileType.Deck);
        ThingsForgeStarBlankRestSiteOption mpOptA0 = RestSiteOption.Generate(mpRunA.Players[0])
            .OfType<ThingsForgeStarBlankRestSiteOption>().Single();
        ThingsForgeStarBlankRestSiteOption mpOptA1 = RestSiteOption.Generate(mpRunA.Players[1])
            .OfType<ThingsForgeStarBlankRestSiteOption>().Single();
        Assert(await mpOptA0.OnSelect() && await mpOptA1.OnSelect(),
            "2P Forge Star succeeded in (P1, P2) click order");
        ModelId mpA0Relic = mpRunA.Players[0].Relics.Where(IsStarRelic).Single().Id;
        ModelId mpA1Relic = mpRunA.Players[1].Relics.Where(IsStarRelic).Single().Id;

        RunState mpRunB = SetupTestRun("star-forge-mp-order", playerCount: 2, withAct3Map: true);
        await CardPileCmd.Add(mpRunB.CreateCard<ThingsStarBlankQuest>(mpRunB.Players[0]), PileType.Deck);
        await CardPileCmd.Add(mpRunB.CreateCard<ThingsStarBlankQuest>(mpRunB.Players[1]), PileType.Deck);
        ThingsForgeStarBlankRestSiteOption mpOptB0 = RestSiteOption.Generate(mpRunB.Players[0])
            .OfType<ThingsForgeStarBlankRestSiteOption>().Single();
        ThingsForgeStarBlankRestSiteOption mpOptB1 = RestSiteOption.Generate(mpRunB.Players[1])
            .OfType<ThingsForgeStarBlankRestSiteOption>().Single();
        Assert(await mpOptB1.OnSelect() && await mpOptB0.OnSelect(),
            "2P Forge Star succeeded in (P2, P1) click order");
        ModelId mpB0Relic = mpRunB.Players[0].Relics.Where(IsStarRelic).Single().Id;
        ModelId mpB1Relic = mpRunB.Players[1].Relics.Where(IsStarRelic).Single().Id;
        Assert(mpA0Relic == mpB0Relic && mpA1Relic == mpB1Relic,
            $"2P Forge Star must be click-order independent (A=({mpA0Relic.Entry},{mpA1Relic.Entry}) vs B=({mpB0Relic.Entry},{mpB1Relic.Entry}))");

        // 4. Live combat verification: ThingsStarBlade (+6 dmg on 1st Attack/turn, +0 on 2nd, resets next turn)
        RunState runBlade = SetupTestRun("star-blade");
        Player pBlade = runBlade.Players[0];
        await RelicCmd.Obtain<ThingsStarBlade>(pBlade);
        Assert(pBlade.GetRelic<ThingsStarBlade>() != null, "Obtained ThingsStarBlade");
        var (combatBlade, _, cpBlade) = StartSimpleCombat(runBlade);
        Creature enemyBlade = combatBlade.Enemies[0];
        await Hook.BeforeSideTurnStart(combatBlade, CombatSide.Player, [cpBlade.Creature]);
        CardModel atk1 = combatBlade.CreateCard<StrikeIronclad>(cpBlade);
        CardModel atk2 = combatBlade.CreateCard<StrikeIronclad>(cpBlade);
        CardPlay playAtk1 = MakePlay(atk1, enemyBlade, 1);
        await Hook.BeforeCardPlayed(combatBlade, playAtk1);
        decimal dmg1 = Hook.ModifyDamage(runBlade, combatBlade, enemyBlade, cpBlade.Creature, 6m, ValueProp.Move,
            atk1, playAtk1, ModifyDamageHookType.All, CardPreviewMode.Normal, out _);
        Assert(dmg1 == 6m + ThingsStarBlade.DamageBonus,
            $"ThingsStarBlade adds +{ThingsStarBlade.DamageBonus} to 1st Attack damage (got {dmg1})");
        await Hook.AfterCardPlayed(combatBlade, new ThrowingPlayerChoiceContext(), playAtk1);

        CardPlay playAtk2 = MakePlay(atk2, enemyBlade, 1);
        await Hook.BeforeCardPlayed(combatBlade, playAtk2);
        decimal dmg2 = Hook.ModifyDamage(runBlade, combatBlade, enemyBlade, cpBlade.Creature, 6m, ValueProp.Move,
            atk2, playAtk2, ModifyDamageHookType.All, CardPreviewMode.Normal, out _);
        Assert(dmg2 == 6m, $"ThingsStarBlade adds +0 to 2nd Attack same turn (got {dmg2})");
        await Hook.AfterCardPlayed(combatBlade, new ThrowingPlayerChoiceContext(), playAtk2);

        SetTurnNumber(combatBlade, cpBlade, 2);
        await Hook.BeforeSideTurnStart(combatBlade, CombatSide.Player, [cpBlade.Creature]);
        CardPlay playAtk3 = MakePlay(atk1, enemyBlade, 1);
        await Hook.BeforeCardPlayed(combatBlade, playAtk3);
        decimal dmg3 = Hook.ModifyDamage(runBlade, combatBlade, enemyBlade, cpBlade.Creature, 6m, ValueProp.Move,
            atk1, playAtk3, ModifyDamageHookType.All, CardPreviewMode.Normal, out _);
        Assert(dmg3 == 6m + ThingsStarBlade.DamageBonus,
            $"ThingsStarBlade resets next turn and adds +{ThingsStarBlade.DamageBonus} again (got {dmg3})");
        DeactivateSyntheticCombat();

        // 5. Live combat verification: ThingsStarAegis (+6 Block on 1st Block-granting Skill/turn;
        //    non-block Skills do not consume it; +0 on 2nd Block-granting Skill; resets next turn)
        RunState runAegis = SetupTestRun("star-aegis");
        Player pAegis = runAegis.Players[0];
        await RelicCmd.Obtain<ThingsStarAegis>(pAegis);
        ThingsStarAegis? aegis = pAegis.GetRelic<ThingsStarAegis>();
        Assert(aegis != null, "Obtained ThingsStarAegis");
        if (aegis == null)
            throw new InvalidOperationException("Obtained ThingsStarAegis");
        int aegisFlashes = 0;
        aegis.Flashed += (_, _) => aegisFlashes++;
        var (combatAegis, _, cpAegis) = StartSimpleCombat(runAegis);
        await Hook.BeforeSideTurnStart(combatAegis, CombatSide.Player, [cpAegis.Creature]);
        Assert(aegis.Status == RelicStatus.Active, "ThingsStarAegis is Active at player turn start");

        // Regression (a): Playing a non-block Skill first does NOT consume ThingsStarAegis.
        CardModel nonBlockSkill = combatAegis.CreateCard<Zap>(cpAegis);
        CardPlay playNonBlock = MakePlay(nonBlockSkill, null, 1);
        await Hook.BeforeCardPlayed(combatAegis, playNonBlock);
        await Hook.AfterCardPlayed(combatAegis, new ThrowingPlayerChoiceContext(), playNonBlock);
        Assert(aegis.Status == RelicStatus.Active && aegisFlashes == 0,
            $"Non-block Skill does not consume ThingsStarAegis (Status={aegis.Status}, flashes={aegisFlashes})");

        // Preview check (pure ModifyBlock with cardPlay == null) still shows +6 without consuming.
        CardModel sk1 = combatAegis.CreateCard<DefendIronclad>(cpAegis);
        CardModel sk2 = combatAegis.CreateCard<DefendIronclad>(cpAegis);
        decimal previewBlk = Hook.ModifyBlock(combatAegis, cpAegis.Creature, 5m, ValueProp.Move, sk1, null, out _);
        Assert(previewBlk == 5m + ThingsStarAegis.BlockBonus && aegis.Status == RelicStatus.Active,
            $"ThingsStarAegis preview remains +{ThingsStarAegis.BlockBonus} after non-block Skill (got {previewBlk})");

        // Regression (b): Playing a Block-granting Skill right after STILL gets +6, flashes, and consumes charge.
        CardPlay playSk1 = MakePlay(sk1, null, 1);
        await Hook.BeforeCardPlayed(combatAegis, playSk1);
        decimal blk1 = await CreatureCmd.GainBlock(cpAegis.Creature, 5m, ValueProp.Move, playSk1, fast: true);
        Assert(blk1 == 5m + ThingsStarAegis.BlockBonus,
            $"ThingsStarAegis adds +{ThingsStarAegis.BlockBonus} Block to 1st Block-granting Skill (got {blk1})");
        await Hook.AfterCardPlayed(combatAegis, new ThrowingPlayerChoiceContext(), playSk1);
        Assert(aegis.Status == RelicStatus.Normal && aegisFlashes == 1,
            $"ThingsStarAegis flashes and consumes charge after 1st Block-granting Skill (Status={aegis.Status}, flashes={aegisFlashes})");

        // Regression (c): 2nd Block-granting Skill in the same turn gets +0 bonus Block.
        CardPlay playSk2 = MakePlay(sk2, null, 1);
        await Hook.BeforeCardPlayed(combatAegis, playSk2);
        decimal blk2 = await CreatureCmd.GainBlock(cpAegis.Creature, 5m, ValueProp.Move, playSk2, fast: true);
        Assert(blk2 == 5m, $"ThingsStarAegis adds +0 Block to 2nd Block-granting Skill same turn (got {blk2})");
        await Hook.AfterCardPlayed(combatAegis, new ThrowingPlayerChoiceContext(), playSk2);
        Assert(aegis.Status == RelicStatus.Normal && aegisFlashes == 1,
            $"ThingsStarAegis does not flash again on 2nd Block-granting Skill (flashes={aegisFlashes})");

        SetTurnNumber(combatAegis, cpAegis, 2);
        await Hook.BeforeSideTurnStart(combatAegis, CombatSide.Player, [cpAegis.Creature]);
        Assert(aegis.Status == RelicStatus.Active, "ThingsStarAegis resets to Active on turn 2");
        CardPlay playSk3 = MakePlay(sk1, null, 1);
        await Hook.BeforeCardPlayed(combatAegis, playSk3);
        decimal blk3 = await CreatureCmd.GainBlock(cpAegis.Creature, 5m, ValueProp.Move, playSk3, fast: true);
        Assert(blk3 == 5m + ThingsStarAegis.BlockBonus,
            $"ThingsStarAegis resets next turn and adds +{ThingsStarAegis.BlockBonus} Block again (got {blk3})");
        await Hook.AfterCardPlayed(combatAegis, new ThrowingPlayerChoiceContext(), playSk3);
        Assert(aegis.Status == RelicStatus.Normal && aegisFlashes == 2,
            $"ThingsStarAegis flashes and consumes charge again on turn 2 (Status={aegis.Status}, flashes={aegisFlashes})");
        DeactivateSyntheticCombat();

        // 6. Live combat verification: ThingsStarMirror (1st Power plays twice, 2nd Power plays once, non-Power plays once)
        RunState runMirror = SetupTestRun("star-mirror");
        Player pMirror = runMirror.Players[0];
        await RelicCmd.Obtain<ThingsStarMirror>(pMirror);
        ThingsStarMirror mirror = pMirror.GetRelic<ThingsStarMirror>()!;
        var (combatMirror, roomMirror, cpMirror) = StartSimpleCombat(runMirror);
        await Hook.AfterRoomEntered(runMirror, roomMirror);

        CardModel nonPower = combatMirror.CreateCard<StrikeIronclad>(cpMirror);
        int nonPowerCount = Hook.ModifyCardPlayCount(combatMirror, nonPower, 1, combatMirror.Enemies[0], out List<AbstractModel> nonPowerMods);
        Assert(nonPowerCount == 1 && nonPowerMods.Count == 0,
            $"ThingsStarMirror leaves non-Power play count at 1 (got {nonPowerCount})");

        CardModel power1 = combatMirror.CreateCard<Inflame>(cpMirror);
        int power1Count = Hook.ModifyCardPlayCount(combatMirror, power1, 1, null, out List<AbstractModel> power1Mods);
        Assert(power1Count == 2 && power1Mods.Contains(mirror),
            $"ThingsStarMirror doubles 1st Power play count to 2 (got {power1Count})");
        await Hook.AfterModifyingCardPlayCount(combatMirror, power1, power1Mods);

        CardModel power2 = combatMirror.CreateCard<Inflame>(cpMirror);
        int power2Count = Hook.ModifyCardPlayCount(combatMirror, power2, 1, null, out List<AbstractModel> power2Mods);
        Assert(power2Count == 1 && power2Mods.Count == 0,
            $"ThingsStarMirror leaves 2nd Power same combat at 1 (got {power2Count})");
        await mirror.AfterCombatEnd(roomMirror);
        DeactivateSyntheticCombat();
    }

    private async Task VerifyClockworkFinchQuestAndRelicsAsync()
    {
        // 1. Option 2 (STRIP_GEARS) gains +60 Gold
        RunState runGears = SetupTestRun("finch-gears", withAct3Map: true);
        Player pGears = runGears.Players[0];
        int goldBefore = pGears.Gold;
        var evGears = BeginEventForPlayer<ThingsClockworkFinchEvent>(pGears, runGears);
        Assert(evGears.CurrentOptions.Count == 2
            && evGears.CurrentOptions[0].TextKey.EndsWith(".TAKE_FINCH", StringComparison.Ordinal)
            && evGears.CurrentOptions[1].TextKey.EndsWith(".STRIP_GEARS", StringComparison.Ordinal),
            "ThingsClockworkFinchEvent exposes TAKE_FINCH and STRIP_GEARS");
        await evGears.CurrentOptions[1].Chosen();
        Assert(evGears.IsFinished && pGears.Gold == goldBefore + ThingsClockworkFinchEvent.GearsGold,
            $"STRIP_GEARS gained exact +{ThingsClockworkFinchEvent.GearsGold} Gold");

        // 2. Option 1 (TAKE_FINCH) adds ThingsBrokenFinchQuest; RestSite exposes ThingsWindFinchRestSiteOption
        RunState run1 = SetupTestRun("finch-quest", withAct3Map: true);
        Player p1 = run1.Players[0];
        var ev1 = BeginEventForPlayer<ThingsClockworkFinchEvent>(p1, run1);
        await ev1.CurrentOptions[0].Chosen();
        Assert(ev1.IsFinished && p1.Deck.Cards.OfType<ThingsBrokenFinchQuest>().Count() == 1,
            "TAKE_FINCH added ThingsBrokenFinchQuest to Deck");

        List<RestSiteOption> rest1 = RestSiteOption.Generate(p1);
        ThingsWindFinchRestSiteOption? windOpt = rest1.OfType<ThingsWindFinchRestSiteOption>().FirstOrDefault();
        Assert(windOpt != null, "RestSiteOption.Generate includes ThingsWindFinchRestSiteOption");

        // 3. Stage 1 (Card -> Relic): ThingsWindFinchRestSiteOption removes Quest card and obtains Stage 1 ThingsClockworkFinch
        bool windOk = await windOpt!.OnSelect();
        Assert(windOk, "ThingsWindFinchRestSiteOption.OnSelect succeeded");
        Assert(!p1.Deck.Cards.OfType<ThingsBrokenFinchQuest>().Any(),
            "ThingsWindFinchRestSiteOption removed ThingsBrokenFinchQuest from Deck");
        ThingsClockworkFinch? finch = p1.GetRelic<ThingsClockworkFinch>();
        Assert(finch != null, "ThingsWindFinchRestSiteOption obtained ThingsClockworkFinch");
        Assert(finch!.UpgradeStage == ThingsClockworkFinch.StageAttack
            && finch.ShowCounter
            && finch.DisplayAmount == ThingsClockworkFinch.StageAttack,
            $"Stage 1 ThingsClockworkFinch initializes at UpgradeStage=1 with ShowCounter=true & DisplayAmount=1 (stage={finch.UpgradeStage}, show={finch.ShowCounter}, display={finch.DisplayAmount})");
        Assert(ThingsClockworkFinch.EndTurnDamage == 8 && ThingsClockworkFinch.EndTurnBlock == 6,
            $"ThingsClockworkFinch constants match 8 dmg / 6 Block (got {ThingsClockworkFinch.EndTurnDamage}/{ThingsClockworkFinch.EndTurnBlock})");

        List<RestSiteOption> restStage2 = RestSiteOption.Generate(p1);
        ThingsOverclockFinchRestSiteOption? overOptStage2 = restStage2.OfType<ThingsOverclockFinchRestSiteOption>().SingleOrDefault();
        Assert(overOptStage2 != null,
            "RestSiteOption.Generate includes ThingsOverclockFinchRestSiteOption at Stage 1");
        string overStage2Desc = overOptStage2!.Description.GetFormattedText();
        AssertTextClean(overStage2Desc, "ThingsOverclockFinchRestSiteOption Stage 1->2 desc");
        Assert(overStage2Desc.Contains(ThingsClockworkFinch.EndTurnBlock.ToString(), StringComparison.Ordinal),
            $"Stage 1->2 Overclock RestSite description mentions Block={ThingsClockworkFinch.EndTurnBlock}: {overStage2Desc}");

        // 4. Combat check for Stage 1 ThingsClockworkFinch (8 Unpowered dmg + 0 Block at end of turn)
        var (combat1, _, cp1) = StartSimpleCombat(run1);
        foreach (Creature e in combat1.Enemies)
        {
            e.SetMaxHpInternal(50);
            e.SetCurrentHpInternal(50);
        }
        int enemyHpSum1 = combat1.Enemies.Sum(e => e.CurrentHp);
        await Hook.BeforeSideTurnEnd(combat1, CombatSide.Player, [cp1.Creature]);
        Assert(combat1.Enemies.Sum(e => e.CurrentHp) == enemyHpSum1 - ThingsClockworkFinch.EndTurnDamage,
            $"Stage 1 ThingsClockworkFinch dealt {ThingsClockworkFinch.EndTurnDamage} Unpowered damage at turn end");
        Assert(cp1.Creature.Block == 0,
            $"Stage 1 ThingsClockworkFinch grants 0 Block at turn end (got {cp1.Creature.Block})");
        DeactivateSyntheticCombat();

        // 5. Stage 2 (In-place upgrade): ThingsOverclockFinchRestSiteOption upgrades UpgradeStage 1 -> 2 on existing ThingsClockworkFinch
        int finchStage2Flashes = 0;
        finch.Flashed += (_, _) => finchStage2Flashes++;
        bool stage2Ok = await overOptStage2.OnSelect();
        Assert(stage2Ok, "Stage 1->2 ThingsOverclockFinchRestSiteOption.OnSelect succeeded");
        Assert(ReferenceEquals(p1.GetRelic<ThingsClockworkFinch>(), finch)
            && p1.GetRelic<ThingsClockworkFinchOverclocked>() == null,
            "Stage 1->2 upgrade keeps ThingsClockworkFinch in place without replacing with Overclocked yet");
        Assert(finch.UpgradeStage == ThingsClockworkFinch.StageDefense
            && finch.DisplayAmount == ThingsClockworkFinch.StageDefense
            && finchStage2Flashes == 1,
            $"Stage 2 ThingsClockworkFinch has UpgradeStage=2, DisplayAmount=2, Flashed once (stage={finch.UpgradeStage}, display={finch.DisplayAmount}, flashes={finchStage2Flashes})");

        // MutableClone isolation & SerializableRelic round-trip (Stage 2 + legacy Props=null -> Stage 1)
        var finchClone = (ThingsClockworkFinch)finch.MutableClone();
        Assert(finchClone.UpgradeStage == ThingsClockworkFinch.StageDefense,
            "ThingsClockworkFinch.MutableClone preserves UpgradeStage=2");
        finchClone.UpgradeStage = ThingsClockworkFinch.StageAttack;
        Assert(finch.UpgradeStage == ThingsClockworkFinch.StageDefense,
            "Mutating cloned ThingsClockworkFinch does not mutate original UpgradeStage");

        SerializableRelic savedFinch = finch.ToSerializable();
        var restoredFinch = (ThingsClockworkFinch)RelicModel.FromSerializable(savedFinch);
        Assert(restoredFinch.UpgradeStage == ThingsClockworkFinch.StageDefense
            && restoredFinch.DisplayAmount == ThingsClockworkFinch.StageDefense,
            $"Stage 2 ThingsClockworkFinch persists through Save/Load (stage={restoredFinch.UpgradeStage}, display={restoredFinch.DisplayAmount})");
        AssertTextClean(restoredFinch.DynamicDescription.GetFormattedText(), "Restored Stage 2 ThingsClockworkFinch desc");

        var legacyFinchSave = new SerializableRelic
        {
            Id = ModelDb.Relic<ThingsClockworkFinch>().Id,
            Props = null,
        };
        var legacyFinch = (ThingsClockworkFinch)RelicModel.FromSerializable(legacyFinchSave);
        Assert(legacyFinch.UpgradeStage == ThingsClockworkFinch.StageAttack
            && legacyFinch.DisplayAmount == ThingsClockworkFinch.StageAttack,
            $"Legacy ThingsClockworkFinch save (Props=null) loads cleanly at Stage 1 (stage={legacyFinch.UpgradeStage}, display={legacyFinch.DisplayAmount})");
        AssertTextClean(legacyFinch.DynamicDescription.GetFormattedText(), "Legacy Stage 1 ThingsClockworkFinch desc");

        // 6. Combat check for Stage 2 ThingsClockworkFinch (8 Unpowered dmg + 6 Unpowered Block at end of turn)
        var (combatStage2, _, cpStage2) = StartSimpleCombat(run1);
        foreach (Creature e in combatStage2.Enemies)
        {
            e.SetMaxHpInternal(50);
            e.SetCurrentHpInternal(50);
        }
        int blockBeforeStage2 = cpStage2.Creature.Block;
        int enemyHpSumStage2 = combatStage2.Enemies.Sum(e => e.CurrentHp);
        await Hook.BeforeSideTurnEnd(combatStage2, CombatSide.Player, [cpStage2.Creature]);
        Assert(combatStage2.Enemies.Sum(e => e.CurrentHp) == enemyHpSumStage2 - ThingsClockworkFinch.EndTurnDamage,
            $"Stage 2 ThingsClockworkFinch dealt {ThingsClockworkFinch.EndTurnDamage} Unpowered damage at turn end");
        Assert(cpStage2.Creature.Block == blockBeforeStage2 + ThingsClockworkFinch.EndTurnBlock,
            $"Stage 2 ThingsClockworkFinch granted {ThingsClockworkFinch.EndTurnBlock} Unpowered Block at turn end (got +{cpStage2.Creature.Block - blockBeforeStage2})");
        DeactivateSyntheticCombat();

        // 7. Stage 3 Rest Site: Overclock still injected at Stage 2 with Stage 3 description, and replaces with ThingsClockworkFinchOverclocked
        List<RestSiteOption> restStage3 = RestSiteOption.Generate(p1);
        ThingsOverclockFinchRestSiteOption? overOptStage3 = restStage3.OfType<ThingsOverclockFinchRestSiteOption>().SingleOrDefault();
        Assert(overOptStage3 != null,
            "RestSiteOption.Generate still includes ThingsOverclockFinchRestSiteOption at Stage 2");
        string overStage3Desc = overOptStage3!.Description.GetFormattedText();
        AssertTextClean(overStage3Desc, "ThingsOverclockFinchRestSiteOption Stage 2->3 desc");
        Assert(!string.Equals(overStage2Desc, overStage3Desc, StringComparison.Ordinal),
            "ThingsOverclockFinchRestSiteOption description switches for Stage 2->3 Overclock");

        bool overOk = await overOptStage3.OnSelect();
        Assert(overOk, "Stage 2->3 ThingsOverclockFinchRestSiteOption.OnSelect succeeded");
        Assert(p1.GetRelic<ThingsClockworkFinch>() == null && p1.GetRelic<ThingsClockworkFinchOverclocked>() != null,
            "Stage 2->3 ThingsOverclockFinchRestSiteOption replaced ThingsClockworkFinch with ThingsClockworkFinchOverclocked");
        List<RestSiteOption> restAfterStage3 = RestSiteOption.Generate(p1);
        Assert(!restAfterStage3.OfType<ThingsOverclockFinchRestSiteOption>().Any()
            && !restAfterStage3.OfType<ThingsWindFinchRestSiteOption>().Any(),
            "No further Finch RestSite option is injected after reaching Stage 3 Overclocked");

        // 8. Combat check for Stage 3 ThingsClockworkFinchOverclocked (+1 draw R1, +0 R2; 12 dmg + 8 Block end of turn)
        var (combat3, _, cp3) = StartSimpleCombat(run1);
        SetTurnNumber(combat3, cp3, 1);
        decimal drawR1 = Hook.ModifyHandDraw(combat3, cp3, 5m, out _);
        Assert(drawR1 == 5m + ThingsClockworkFinchOverclocked.FirstTurnDraw,
            $"ThingsClockworkFinchOverclocked grants +{ThingsClockworkFinchOverclocked.FirstTurnDraw} draw on Round 1 (got {drawR1})");
        SetTurnNumber(combat3, cp3, 2);
        decimal drawR2 = Hook.ModifyHandDraw(combat3, cp3, 5m, out _);
        Assert(drawR2 == 5m, $"ThingsClockworkFinchOverclocked grants +0 draw on Round 2 (got {drawR2})");

        foreach (Creature e in combat3.Enemies)
        {
            e.SetMaxHpInternal(50);
            e.SetCurrentHpInternal(50);
        }
        int blockBefore3 = cp3.Creature.Block;
        int enemyHpSum3 = combat3.Enemies.Sum(e => e.CurrentHp);
        await Hook.BeforeSideTurnEnd(combat3, CombatSide.Player, [cp3.Creature]);
        Assert(combat3.Enemies.Sum(e => e.CurrentHp) == enemyHpSum3 - ThingsClockworkFinchOverclocked.EndTurnDamage,
            $"ThingsClockworkFinchOverclocked dealt {ThingsClockworkFinchOverclocked.EndTurnDamage} damage at turn end");
        Assert(cp3.Creature.Block == blockBefore3 + ThingsClockworkFinchOverclocked.EndTurnBlock,
            $"ThingsClockworkFinchOverclocked granted {ThingsClockworkFinchOverclocked.EndTurnBlock} Block at turn end (got +{cp3.Creature.Block - blockBefore3})");
        DeactivateSyntheticCombat();
    }

    private async Task VerifyStampBookQuestAndGildedPassAsync()
    {
        // 1. IsAllowed: false on Glory Act, true on ThingsJourney early map with reachable RestSite+Shop, false on pre-Boss node
        RunState gloryRun = SetupTestRun("stamp-glory", withAct3Map: true);
        Assert(!ModelDb.Event<ThingsStampBookEvent>().IsAllowed(gloryRun),
            "ThingsStampBookEvent.IsAllowed is false on Glory Act");

        var (preBossRun, _, preBossMap) = SetupJourneyActRun("stamp-preboss");
        MapPoint preBossPt = preBossMap.GetAllMapPoints()
            .First(mp => mp.PointType != MapPointType.Boss && mp.Children.All(c => c.PointType == MapPointType.Boss));
        preBossRun.AddVisitedMapCoord(preBossPt.coord);
        Assert(!ModelDb.Event<ThingsStampBookEvent>().IsAllowed(preBossRun),
            "ThingsStampBookEvent.IsAllowed is false when RestSite + Shop are no longer reachable ahead");

        var (jRun, _, _) = SetupJourneyActRun("stamp-journey-allow");
        Assert(ModelDb.Event<ThingsStampBookEvent>().IsAllowed(jRun),
            "ThingsStampBookEvent.IsAllowed is true on ThingsJourney early map with reachable RestSite + Shop");

        // 2. Option 2 (TEAR_PAGE): cancel works and confirm removes 1 card cleanly
        Player jp = jRun.Players[0];
        int deckBeforeTear = jp.Deck.Cards.Count;
        var evTear = BeginEventForPlayer<ThingsStampBookEvent>(jp, jRun);
        Assert(evTear.CurrentOptions.Count == 2
            && evTear.CurrentOptions[0].TextKey.EndsWith(".TAKE_BOOK", StringComparison.Ordinal)
            && evTear.CurrentOptions[1].TextKey.EndsWith(".TEAR_PAGE", StringComparison.Ordinal),
            "ThingsStampBookEvent exposes TAKE_BOOK and TEAR_PAGE");

        using (ProbeRuntimeApi.UseSelector(new ProbeCardSelector(-1)))
            await evTear.CurrentOptions[1].Chosen();
        Assert(!evTear.IsFinished && jp.Deck.Cards.Count == deckBeforeTear,
            "TEAR_PAGE cancel returns to INITIAL with 0 cards removed");

        using (ProbeRuntimeApi.UseSelector(new ProbeCardSelector(0)))
            await evTear.CurrentOptions[1].Chosen();
        Assert(evTear.IsFinished && jp.Deck.Cards.Count == deckBeforeTear - 1,
            "TEAR_PAGE removed 1 card and finished cleanly");

        // 3a. Order A (Rest Site first -> Shop second):
        //     TAKE_BOOK -> 0/2 -> RestSite Stamp (1/2, removed from RestSite) -> Shop ThingsShopStamp (150G in RelicEntries[2])
        //     -> consumed without occupying relic bar -> 2/2 completes quest & grants ThingsGildedPass (NO 30% heal)
        Assert(ThingsStampBookQuest.TargetStamps == 2 && ThingsShopStamp.ShopStampCost == 150,
            $"StampBook target=2 & ShopStampCost=150 (got {ThingsStampBookQuest.TargetStamps} / {ThingsShopStamp.ShopStampCost})");
        var (runBook, _, _) = SetupJourneyActRun("stamp-book-quest");
        Player bp = runBook.Players[0];
        bp.Creature.SetCurrentHpInternal(40);
        int hpBeforeQuest = bp.Creature.CurrentHp;

        var evBook = BeginEventForPlayer<ThingsStampBookEvent>(bp, runBook);
        await evBook.CurrentOptions[0].Chosen();
        Assert(evBook.IsFinished, "TAKE_BOOK finishes cleanly");
        ThingsStampBookQuest? maybeBook = bp.Deck.Cards.OfType<ThingsStampBookQuest>().FirstOrDefault();
        Assert(maybeBook != null
            && maybeBook.DynamicVars["Stamps"].IntValue == 0
            && maybeBook.DynamicVars["Target"].IntValue == ThingsStampBookQuest.TargetStamps
            && !maybeBook.HasRestStamp
            && !maybeBook.HasShopStamp
            && ThingsStampBookQuest.NeedsRestStamp(bp)
            && ThingsStampBookQuest.NeedsShopStamp(bp),
            "TAKE_BOOK added ThingsStampBookQuest at 0/2 stamps");
        ThingsStampBookQuest book = maybeBook!;
        Assert(!ModelDb.Event<ThingsStampBookEvent>().IsAllowed(runBook),
            "ThingsStampBookEvent.IsAllowed is false once player owns ThingsStampBookQuest");

        // Rest Site flow: ThingsStampBookRestSiteOption appears, sets HasRestStamp=true (1/2), and disappears afterward
        List<RestSiteOption> restOpts1 = RestSiteOption.Generate(bp);
        ThingsStampBookRestSiteOption? stampRestOpt = restOpts1.OfType<ThingsStampBookRestSiteOption>().SingleOrDefault();
        Assert(stampRestOpt != null && stampRestOpt.OptionId == "THINGS_STAMP_BOOK",
            "RestSiteOption.Generate includes ThingsStampBookRestSiteOption (OptionId == THINGS_STAMP_BOOK)");
        bool restSelected = await stampRestOpt!.OnSelect();
        Assert(restSelected
            && book.HasRestStamp
            && !book.HasShopStamp
            && book.DynamicVars["Stamps"].IntValue == 1
            && bp.Deck.Cards.Contains(book)
            && bp.GetRelic<ThingsGildedPass>() == null
            && !ThingsStampBookQuest.NeedsRestStamp(bp)
            && ThingsStampBookQuest.NeedsShopStamp(bp),
            "RestSite Stamp option progresses StampBook to 1/2 (HasRestStamp=true)");

        SerializableCard savedBook = book.ToSerializable();
        var restoredBook = (ThingsStampBookQuest)CardModel.FromSerializable(savedBook);
        Assert(restoredBook.HasRestStamp && !restoredBook.HasShopStamp && restoredBook.DynamicVars["Stamps"].IntValue == 1,
            "ThingsStampBookQuest preserves HasRestStamp/HasShopStamp through Save/Load");

        Assert(!RestSiteOption.Generate(bp).OfType<ThingsStampBookRestSiteOption>().Any(),
            "ThingsStampBookRestSiteOption is no longer offered after stamping at RestSite");

        // Shop flow: MerchantInventory.CreateForNormalMerchant puts ThingsShopStamp in RelicEntries[2] at base Cost == 150
        MerchantInventory shopInvA = MerchantInventory.CreateForNormalMerchant(bp);
        Assert(shopInvA.RelicEntries.Count == 3, $"Normal merchant has 3 relic entries (got {shopInvA.RelicEntries.Count})");
        MerchantRelicEntry stampEntryA = shopInvA.RelicEntries[2];
        Assert(stampEntryA.Model is ThingsShopStamp && stampEntryA.Cost == ThingsShopStamp.ShopStampCost,
            $"Shop slot 3 rolled ThingsShopStamp at exact Cost={ThingsShopStamp.ShopStampCost} (got {stampEntryA.Model?.Id.Entry}, cost={stampEntryA.Cost})");

        await RelicCmd.Obtain(stampEntryA.Model!, bp);
        Assert(book.HasRestStamp && book.HasShopStamp && book.DynamicVars["Stamps"].IntValue == 2,
            "Purchasing ThingsShopStamp completes StampBook at 2/2");
        Assert(!bp.Relics.Any(r => r is ThingsShopStamp),
            "ThingsShopStamp is immediately removed from player Relics (does NOT occupy relic bar)");
        Assert(!bp.Deck.Cards.Contains(book), "Completed StampBook removed from Deck");
        Assert(bp.GetRelic<ThingsGildedPass>() != null, "Completed StampBook granted ThingsGildedPass");
        Assert(bp.Creature.CurrentHp == hpBeforeQuest,
            $"Completing StampBook does NOT heal 30% HP (HP remained {bp.Creature.CurrentHp})");

        // 3b. Order B (Reverse order: Shop stamp first -> 1/2, shop no longer rolls ThingsShopStamp -> Rest Site second -> GildedPass)
        var (runRev, _, _) = SetupJourneyActRun("stamp-book-reverse");
        Player rp = runRev.Players[0];
        var evRev = BeginEventForPlayer<ThingsStampBookEvent>(rp, runRev);
        await evRev.CurrentOptions[0].Chosen();
        ThingsStampBookQuest revBook = rp.Deck.Cards.OfType<ThingsStampBookQuest>().Single();

        MerchantInventory shopInvRev1 = MerchantInventory.CreateForNormalMerchant(rp);
        Assert(shopInvRev1.RelicEntries.Count == 3
            && shopInvRev1.RelicEntries[2].Model is ThingsShopStamp
            && shopInvRev1.RelicEntries[2].Cost == ThingsShopStamp.ShopStampCost,
            "Reverse flow: Shop slot 3 rolls ThingsShopStamp at 150G before stamping");
        await RelicCmd.Obtain(shopInvRev1.RelicEntries[2].Model!, rp);
        Assert(!revBook.HasRestStamp
            && revBook.HasShopStamp
            && revBook.DynamicVars["Stamps"].IntValue == 1
            && !rp.Relics.Any(r => r is ThingsShopStamp)
            && rp.Deck.Cards.Contains(revBook)
            && rp.GetRelic<ThingsGildedPass>() == null
            && !ThingsStampBookQuest.NeedsShopStamp(rp)
            && ThingsStampBookQuest.NeedsRestStamp(rp),
            "Reverse flow: Shop stamp first progresses StampBook to 1/2 and removes ThingsShopStamp immediately");

        MerchantInventory shopInvRev2 = MerchantInventory.CreateForNormalMerchant(rp);
        Assert(shopInvRev2.RelicEntries.All(e => e.Model is not ThingsShopStamp),
            "Reverse flow: subsequent Shop no longer rolls ThingsShopStamp once HasShopStamp is true");

        ThingsStampBookRestSiteOption? revRestOpt = RestSiteOption.Generate(rp)
            .OfType<ThingsStampBookRestSiteOption>().SingleOrDefault();
        Assert(revRestOpt != null, "Reverse flow: RestSite still offers ThingsStampBookRestSiteOption at 1/2");
        bool revRestOk = await revRestOpt!.OnSelect();
        Assert(revRestOk
            && revBook.HasRestStamp
            && revBook.HasShopStamp
            && revBook.DynamicVars["Stamps"].IntValue == 2
            && !rp.Deck.Cards.Contains(revBook)
            && rp.GetRelic<ThingsGildedPass>() != null,
            "Reverse flow: RestSite stamp second completes StampBook into ThingsGildedPass and removes quest");
        Assert(!RestSiteOption.Generate(rp).OfType<ThingsStampBookRestSiteOption>().Any(),
            "Reverse flow: RestSite no longer offers ThingsStampBookRestSiteOption after completion");

        // 4. Lethal combat check for ThingsGildedPass (200G -> 51 HP, one-time use, 2nd lethal kills)
        RunState passRun1 = SetupTestRun("gilded-pass-200g");
        Player gp1 = passRun1.Players[0];
        await RelicCmd.Obtain<ThingsGildedPass>(gp1);
        ThingsGildedPass pass1 = gp1.GetRelic<ThingsGildedPass>()!;
        var (_, roomPass1, cpPass1) = StartSimpleCombat(passRun1);
        passRun1.PushRoom(roomPass1);
        cpPass1.Creature.SetMaxHpInternal(80);
        cpPass1.Creature.SetCurrentHpInternal(10);
        cpPass1.Gold = 200;

        await CreatureCmd.Damage(new ThrowingPlayerChoiceContext(), cpPass1.Creature, 999m,
            ValueProp.Unblockable | ValueProp.Unpowered, (CardModel?)null, (CardPlay?)null);
        Assert(cpPass1.Creature.IsAlive, "ThingsGildedPass prevented lethal hit (200G case)");
        Assert(cpPass1.Gold == 0, $"ThingsGildedPass spent all Gold (got {cpPass1.Gold})");
        Assert(cpPass1.Creature.CurrentHp == 51,
            $"ThingsGildedPass kept 1 HP + healed (200+300)/10=50 -> 51 HP (got {cpPass1.Creature.CurrentHp})");
        Assert(pass1.WasUsed && pass1.IsUsedUp && pass1.Status == RelicStatus.Disabled,
            "ThingsGildedPass marked WasUsed=true and Status=Disabled after triggering");

        await CreatureCmd.Damage(new ThrowingPlayerChoiceContext(), cpPass1.Creature, 999m,
            ValueProp.Unblockable | ValueProp.Unpowered, (CardModel?)null, (CardPlay?)null);
        Assert(cpPass1.Creature.IsDead, "ThingsGildedPass is one-time use: second lethal hit kills player");
        DeactivateSyntheticCombat();

        // 5. Lethal combat check for ThingsGildedPass with 0 Gold -> survives with 31 HP (1 + 300/10) and 0 Gold
        RunState passRun2 = SetupTestRun("gilded-pass-0g");
        Player gp2 = passRun2.Players[0];
        await RelicCmd.Obtain<ThingsGildedPass>(gp2);
        ThingsGildedPass pass2 = gp2.GetRelic<ThingsGildedPass>()!;
        var (_, roomPass2, cpPass2) = StartSimpleCombat(passRun2);
        passRun2.PushRoom(roomPass2);
        cpPass2.Creature.SetMaxHpInternal(80);
        cpPass2.Creature.SetCurrentHpInternal(10);
        cpPass2.Gold = 0;

        await CreatureCmd.Damage(new ThrowingPlayerChoiceContext(), cpPass2.Creature, 999m,
            ValueProp.Unblockable | ValueProp.Unpowered, (CardModel?)null, (CardPlay?)null);
        Assert(cpPass2.Creature.IsAlive, "ThingsGildedPass prevented lethal hit (0G case)");
        Assert(cpPass2.Gold == 0, $"ThingsGildedPass ended with 0 Gold (got {cpPass2.Gold})");
        Assert(cpPass2.Creature.CurrentHp == 31,
            $"ThingsGildedPass with 0G kept 1 HP + healed 300/10=30 -> 31 HP (got {cpPass2.Creature.CurrentHp})");
        Assert(pass2.WasUsed && pass2.IsUsedUp && pass2.Status == RelicStatus.Disabled,
            "ThingsGildedPass (0G case) marked WasUsed=true and Status=Disabled");
        DeactivateSyntheticCombat();
    }

    private async Task VerifyRotatingBinderyAndBoundFolioAsync()
    {
        // 1. Act exclusivity: Journey Corridor exclusive (not Glory, not Overgrowth/Underdocks/Hive/Depths) & non-shared
        EventModel canonicalBindery = ModelDb.Event<ThingsRotatingBindery>();
        Assert(!canonicalBindery.IsShared, "ThingsRotatingBindery is NOT shared (individual custom builder)");
        RunState gloryRun = SetupTestRun("bindery-glory", withAct3Map: true);
        Assert(!canonicalBindery.IsAllowed(gloryRun), "ThingsRotatingBindery.IsAllowed is false on Glory Act");

        var (journeyRun, _, _) = SetupJourneyActRun("bindery-journey");
        Assert(canonicalBindery.IsAllowed(journeyRun), "ThingsRotatingBindery.IsAllowed is true on ThingsJourney");

        // 2. Empty removable deck -> GUILLOTINE_LOCKED shown & disabled
        RunState emptyRun = SetupJourneyActRun("bindery-empty").Run;
        Player emptyPlayer = emptyRun.Players[0];
        foreach (CardModel c in emptyPlayer.Deck.Cards.Where(c => c.IsRemovable).ToArray())
            await CardPileCmd.RemoveFromDeck(c);
        var evEmpty = BeginEventForPlayer<ThingsRotatingBindery>(emptyPlayer, emptyRun);
        Assert(evEmpty.CurrentOptions.Count == 2
            && evEmpty.CurrentOptions[0].TextKey.EndsWith(".TYPESET", StringComparison.Ordinal)
            && !evEmpty.CurrentOptions[0].IsLocked
            && evEmpty.CurrentOptions[1].TextKey.EndsWith(".GUILLOTINE_LOCKED", StringComparison.Ordinal)
            && evEmpty.CurrentOptions[1].IsLocked,
            "ThingsRotatingBindery locks GUILLOTINE when no removable cards remain in Deck");

        // 3. GUILLOTINE: Cancel returns cleanly to INITIAL; normal removal leaves Gold unchanged
        RunState cleanRun = SetupJourneyActRun("bindery-guillotine-clean").Run;
        Player cleanPlayer = cleanRun.Players[0];
        int deckBeforeClean = cleanPlayer.Deck.Cards.Count;
        int goldBeforeClean = cleanPlayer.Gold;
        var evClean = BeginEventForPlayer<ThingsRotatingBindery>(cleanPlayer, cleanRun);
        Assert(evClean.CurrentOptions.Count == 2
            && evClean.CurrentOptions[0].TextKey.EndsWith(".TYPESET", StringComparison.Ordinal)
            && evClean.CurrentOptions[1].TextKey.EndsWith(".GUILLOTINE", StringComparison.Ordinal)
            && !evClean.CurrentOptions[1].IsLocked,
            "ThingsRotatingBindery exposes TYPESET and unlocked GUILLOTINE");

        using (ProbeRuntimeApi.UseSelector(new ProbeCardSelector(-1)))
            await evClean.CurrentOptions[1].Chosen();
        Assert(!evClean.IsFinished && cleanPlayer.Deck.Cards.Count == deckBeforeClean
            && evClean.CurrentOptions.Count == 2
            && evClean.CurrentOptions[1].TextKey.EndsWith(".GUILLOTINE", StringComparison.Ordinal),
            "GUILLOTINE cancel returns cleanly to INITIAL without removing cards");

        CardModel firstStrike = cleanPlayer.Deck.Cards.First(c => c.IsRemovable && c.Type != CardType.Curse);
        using (ProbeRuntimeApi.UseSelector(new ProbeCardSelector(targetPredicate: c => ReferenceEquals(c, firstStrike))))
            await evClean.CurrentOptions[1].Chosen();
        Assert(evClean.IsFinished && cleanPlayer.Deck.Cards.Count == deckBeforeClean - 1
            && !cleanPlayer.Deck.Cards.Contains(firstStrike) && cleanPlayer.Gold == goldBeforeClean,
            "GUILLOTINE non-Curse removal removes selected card without granting Curse bonus");

        // 4a. GUILLOTINE on Curse -> removes Curse, grants NO Gold, and randomly downgrades 1 Upgraded card in Deck
        RunState curseRun = SetupJourneyActRun("bindery-guillotine-curse").Run;
        Player cursePlayer = curseRun.Players[0];
        CardModel injury = curseRun.CreateCard<Injury>(cursePlayer);
        await CardPileCmd.Add(injury, PileType.Deck);
        CardCmd.Upgrade(cursePlayer.Deck.Cards[0]);
        CardCmd.Upgrade(cursePlayer.Deck.Cards[1]);
        int upgradedBeforeCurse = cursePlayer.Deck.Cards.Count(c => c.IsUpgraded);
        Assert(upgradedBeforeCurse == 2, "Curse setup has 2 upgraded cards");
        int goldBeforeCurse = cursePlayer.Gold;
        var evCurse = BeginEventForPlayer<ThingsRotatingBindery>(cursePlayer, curseRun);
        using (ProbeRuntimeApi.UseSelector(new ProbeCardSelector(targetPredicate: c => ReferenceEquals(c, injury))))
            await evCurse.CurrentOptions[1].Chosen();
        Assert(evCurse.IsFinished
            && !cursePlayer.Deck.Cards.Contains(injury)
            && cursePlayer.Gold == goldBeforeCurse
            && cursePlayer.Deck.Cards.Count(c => c.IsUpgraded) == upgradedBeforeCurse - 1,
            "GUILLOTINE Curse removal granted 0 Gold and randomly downgraded 1 Upgraded card in Deck");

        // 4b. GUILLOTINE on Curse with 0 upgraded cards -> skips downgrade gracefully and grants 0 Gold
        RunState curseEmptyRun = SetupJourneyActRun("bindery-guillotine-curse-empty").Run;
        Player curseEmptyPlayer = curseEmptyRun.Players[0];
        CardModel injuryEmpty = curseEmptyRun.CreateCard<Injury>(curseEmptyPlayer);
        await CardPileCmd.Add(injuryEmpty, PileType.Deck);
        Assert(curseEmptyPlayer.Deck.Cards.All(c => !c.IsUpgraded), "Curse empty setup has 0 upgraded cards");
        int goldBeforeCurseEmpty = curseEmptyPlayer.Gold;
        var evCurseEmpty = BeginEventForPlayer<ThingsRotatingBindery>(curseEmptyPlayer, curseEmptyRun);
        using (ProbeRuntimeApi.UseSelector(new ProbeCardSelector(targetPredicate: c => ReferenceEquals(c, injuryEmpty))))
            await evCurseEmpty.CurrentOptions[1].Chosen();
        Assert(evCurseEmpty.IsFinished
            && !curseEmptyPlayer.Deck.Cards.Contains(injuryEmpty)
            && curseEmptyPlayer.Gold == goldBeforeCurseEmpty
            && curseEmptyPlayer.Deck.Cards.All(c => !c.IsUpgraded),
            "GUILLOTINE Curse removal skips downgrade gracefully when 0 upgraded cards exist");

        // 5. 3-Page Modular Flow (INITIAL -> CHOOSE_TYPE -> CHOOSE_STAMP 3-of-4 rolled -> ThingsBoundFolio)
        foreach (var (typeIdx, expectedType) in new (int Idx, CardType Type)[]
        {
            (0, CardType.Attack),
            (1, CardType.Skill),
            (2, CardType.Power),
        })
        {
            RunState craftRun = SetupJourneyActRun($"bindery-craft-{expectedType}").Run;
            Player cp = craftRun.Players[0];
            var ev = BeginEventForPlayer<ThingsRotatingBindery>(cp, craftRun);
            Assert(ev.CurrentOptions[0].HoverTips.OfType<CardHoverTip>().Any(t => t.Card is ThingsBoundFolio),
                $"INITIAL TYPESET option provides base ThingsBoundFolio CardHoverTip ({expectedType})");

            await ev.CurrentOptions[0].Chosen();
            Assert(!ev.IsFinished && ev.CurrentOptions.Count == 3
                && ev.CurrentOptions[0].TextKey.EndsWith(".ATTACK", StringComparison.Ordinal)
                && ev.CurrentOptions[1].TextKey.EndsWith(".SKILL", StringComparison.Ordinal)
                && ev.CurrentOptions[2].TextKey.EndsWith(".POWER", StringComparison.Ordinal),
                $"Page 2 CHOOSE_TYPE exposes ATTACK, SKILL, POWER ({expectedType})");
            foreach (EventOption typeOpt in ev.CurrentOptions)
                Assert(typeOpt.HoverTips.OfType<CardHoverTip>().Any(t => t.Card is ThingsBoundFolio),
                    $"CHOOSE_TYPE option {typeOpt.TextKey} carries base CardHoverTip");

            await ev.CurrentOptions[typeIdx].Chosen();
            Assert(!ev.IsFinished && ev.CurrentOptions.Count == ThingsRotatingBindery.OfferedStampCount,
                $"Page 3 CHOOSE_STAMP rolls {ThingsRotatingBindery.OfferedStampCount} options for {expectedType}");
            HashSet<string> stampKeys = ev.CurrentOptions.Select(o => o.TextKey).ToHashSet();
            Assert(stampKeys.Count == ThingsRotatingBindery.OfferedStampCount,
                $"Page 3 rolled {ThingsRotatingBindery.OfferedStampCount} distinct stamp choices for {expectedType}");
            foreach (EventOption stampOpt in ev.CurrentOptions)
                Assert(stampOpt.HoverTips.OfType<CardHoverTip>().Any(t => t.Card is ThingsBoundFolio f && f.BoundType == expectedType && f.BoundStamp != ThingsBoundFolio.FolioStamp.None),
                    $"CHOOSE_STAMP option {stampOpt.TextKey} previews composed ThingsBoundFolio");

            await ev.CurrentOptions[0].Chosen();
            Assert(ev.IsFinished, $"Choosing stamp finishes ThingsRotatingBindery ({expectedType})");
            ThingsBoundFolio? crafted = cp.Deck.Cards.OfType<ThingsBoundFolio>().FirstOrDefault();
            Assert(crafted != null && crafted.Type == expectedType && crafted.BoundType == expectedType
                && ThingsBoundFolio.GetStampsForType(expectedType).Contains(crafted.BoundStamp),
                $"Crafted ThingsBoundFolio added to Deck with Type={expectedType}, Stamp={crafted?.BoundStamp}");
        }

        // 6. All 12 Combinations: Stats, Upgrade (+4 dmg / +2 TwinPress / +4 block / -1 Cost), Portrait, Save/Load Roundtrip
        RunState serRun = SetupJourneyActRun("bindery-serial").Run;
        Player sp = serRun.Players[0];
        foreach (CardType folioType in new[] { CardType.Attack, CardType.Skill, CardType.Power })
        {
            foreach (ThingsBoundFolio.FolioStamp stamp in ThingsBoundFolio.GetStampsForType(folioType))
            {
                ThingsBoundFolio card = serRun.CreateCard<ThingsBoundFolio>(sp);
                card.BoundType = folioType;
                card.BoundStamp = stamp;
                Assert(card.Type == folioType && card.Portrait != null,
                    $"ThingsBoundFolio {folioType}/{stamp} loads Portrait non-null");
                Assert(card.EnergyCost.GetWithModifiers(CostModifiers.None) == 1, $"ThingsBoundFolio {folioType}/{stamp} base cost == 1");

                // Save/Load unupgraded + upgraded roundtrip
                SerializableCard baseSaved = card.ToSerializable();
                ThingsBoundFolio restoredBase = (ThingsBoundFolio)CardModel.FromSerializable(baseSaved);
                Assert(restoredBase.BoundType == folioType && restoredBase.BoundStamp == stamp
                    && restoredBase.Type == folioType && restoredBase.EnergyCost.GetWithModifiers(CostModifiers.None) == 1,
                    $"Base Save/Load roundtrip preserves {folioType}/{stamp}");

                CardCmd.Upgrade(card);
                Assert(card.IsUpgraded, $"CardCmd.Upgrade upgrades {folioType}/{stamp}");
                if (folioType == CardType.Attack)
                {
                    int actualDmg = stamp == ThingsBoundFolio.FolioStamp.TwinPress
                        ? card.DynamicVars["SplitDamage"].IntValue
                        : card.DynamicVars.Damage.IntValue;
                    int expectedDmg = stamp == ThingsBoundFolio.FolioStamp.TwinPress
                        ? ThingsBoundFolio.TwinPressHitDamage + ThingsBoundFolio.UpgradeTwinPressHitDamage
                        : ThingsBoundFolio.BaseAttackDamage + ThingsBoundFolio.UpgradeAttackDamage;
                    Assert(actualDmg == expectedDmg,
                        $"Upgraded {folioType}/{stamp} Damage == {expectedDmg} (got {actualDmg})");
                }
                else if (folioType == CardType.Skill)
                {
                    int expectedBlk = ThingsBoundFolio.BaseSkillBlock + ThingsBoundFolio.UpgradeSkillBlock;
                    Assert(card.DynamicVars.Block.IntValue == expectedBlk,
                        $"Upgraded {folioType}/{stamp} Block == {expectedBlk} (got {card.DynamicVars.Block.IntValue})");
                }
                else
                {
                    Assert(card.EnergyCost.GetWithModifiers(CostModifiers.None) == 0,
                        $"Upgraded Power {stamp} EnergyCost == 0 (got {card.EnergyCost.GetWithModifiers(CostModifiers.None)})");
                }

                SerializableCard upgSaved = card.ToSerializable();
                ThingsBoundFolio restoredUpg = (ThingsBoundFolio)CardModel.FromSerializable(upgSaved);
                Assert(restoredUpg.IsUpgraded && restoredUpg.BoundType == folioType && restoredUpg.BoundStamp == stamp
                    && restoredUpg.Type == folioType,
                    $"Upgraded Save/Load roundtrip preserves state for {folioType}/{stamp}");
                if (folioType == CardType.Power)
                    Assert(restoredUpg.EnergyCost.GetWithModifiers(CostModifiers.None) == 0, $"Upgraded Power {stamp} restored at Cost 0");
                else if (folioType == CardType.Skill)
                    Assert(restoredUpg.DynamicVars.Block.IntValue == ThingsBoundFolio.BaseSkillBlock + ThingsBoundFolio.UpgradeSkillBlock,
                        $"Upgraded Skill {stamp} restored at 15 Block");
                else
                {
                    int restoredDmg = stamp == ThingsBoundFolio.FolioStamp.TwinPress
                        ? restoredUpg.DynamicVars["SplitDamage"].IntValue
                        : restoredUpg.DynamicVars.Damage.IntValue;
                    int expectedRestoredDmg = stamp == ThingsBoundFolio.FolioStamp.TwinPress ? 9 : 16;
                    Assert(restoredDmg == expectedRestoredDmg,
                        $"Upgraded Attack {stamp} restored upgraded damage (expected {expectedRestoredDmg}, got {restoredDmg})");
                }
            }
        }

        // 7. Real Combat Execution of ALL 12 Folio Combinations & All 3 Custom Powers
        RunState cbtRun = SetupJourneyActRun("bindery-combat").Run;
        var (combat, _, cpCombat) = StartSimpleCombat(cbtRun);
        Creature enemy = combat.Enemies[0];
        enemy.SetMaxHpInternal(300);
        enemy.SetCurrentHpInternal(300);
        System.Reflection.MethodInfo onPlayMethod = AccessTools.Method(typeof(CardModel), "OnPlay")!;
        var ctx = new ThrowingPlayerChoiceContext();

        async Task PlayFolioInCombat(ThingsBoundFolio card, Creature? target = null)
        {
            await CardPileCmd.Add(card, PileType.Hand);
            CardPlay play = MakePlay(card, target, card.EnergyCost.GetWithModifiers(CostModifiers.All));
            await (Task)onPlayMethod.Invoke(card, [ctx, play])!;
        }

        // Prepare draw pile cards so draw stamps have plenty to draw
        for (int d = 0; d < 8; d++)
            await CardPileCmd.Add(combat.CreateCard<StrikeIronclad>(cpCombat), PileType.Draw);

        // 7a. Attack Stamps
        ThingsBoundFolio MakeCombatFolio(CardType t, ThingsBoundFolio.FolioStamp s, bool upgrade = false)
        {
            ThingsBoundFolio f = combat.CreateCard<ThingsBoundFolio>(cpCombat);
            f.BoundType = t;
            f.BoundStamp = s;
            if (upgrade)
                CardCmd.Upgrade(f);
            return f;
        }

        int hp0 = enemy.CurrentHp;
        await PlayFolioInCombat(MakeCombatFolio(CardType.Attack, ThingsBoundFolio.FolioStamp.TwinPress), enemy);
        Assert(enemy.CurrentHp == hp0 - ThingsBoundFolio.TwinPressHitDamage * ThingsBoundFolio.TwinPressHits,
            $"Attack/TwinPress dealt 7x2=14 damage (hp delta={hp0 - enemy.CurrentHp})");

        int hpTwinUpg = enemy.CurrentHp;
        await PlayFolioInCombat(MakeCombatFolio(CardType.Attack, ThingsBoundFolio.FolioStamp.TwinPress, upgrade: true), enemy);
        Assert(enemy.CurrentHp == hpTwinUpg - 18,
            $"Attack/TwinPress+ dealt 9x2=18 damage (hp delta={hpTwinUpg - enemy.CurrentHp})");

        int hpBlot = enemy.CurrentHp;
        await PlayFolioInCombat(MakeCombatFolio(CardType.Attack, ThingsBoundFolio.FolioStamp.Blotter), enemy);
        Assert(enemy.CurrentHp == hpBlot - ThingsBoundFolio.BaseAttackDamage
            && enemy.GetPowerAmount<WeakPower>() == ThingsBoundFolio.BlotterWeakStacks
            && enemy.GetPowerAmount<VulnerablePower>() == ThingsBoundFolio.BlotterVulnerableStacks,
            "Attack/Blotter dealt 12 dmg and applied 2 Weak + 2 Vulnerable");

        int handBeforeBookmark = cpCombat.PlayerCombatState!.Hand.Cards.Count;
        await PlayFolioInCombat(MakeCombatFolio(CardType.Attack, ThingsBoundFolio.FolioStamp.Bookmark), enemy);
        Assert(cpCombat.PlayerCombatState.Hand.Cards.Count == handBeforeBookmark + 1 + ThingsBoundFolio.BookmarkDrawCount,
            "Attack/Bookmark drew 2 cards");

        await PlayFolioInCombat(MakeCombatFolio(CardType.Attack, ThingsBoundFolio.FolioStamp.GiltEdge), enemy);
        Assert(cpCombat.Creature.GetPowerAmount<VigorPower>() == ThingsBoundFolio.GiltVigorStacks,
            "Attack/GiltEdge granted 6 Vigor");
        await PowerCmd.Remove<VigorPower>(cpCombat.Creature);

        // 7b. Skill Stamps
        int blkBeforeMargin = cpCombat.Creature.Block;
        int handBeforeMargin = cpCombat.PlayerCombatState.Hand.Cards.Count;
        await PlayFolioInCombat(MakeCombatFolio(CardType.Skill, ThingsBoundFolio.FolioStamp.MarginNotes));
        Assert(cpCombat.Creature.Block == blkBeforeMargin + ThingsBoundFolio.BaseSkillBlock
            && cpCombat.PlayerCombatState.Hand.Cards.Count == handBeforeMargin + 1 + ThingsBoundFolio.MarginNotesDrawCount,
            "Skill/MarginNotes granted 11 Block and drew 2 cards");

        await PlayFolioInCombat(MakeCombatFolio(CardType.Skill, ThingsBoundFolio.FolioStamp.VellumFold));
        Assert(cpCombat.Creature.GetPowerAmount<EnergyNextTurnPower>() == ThingsBoundFolio.VellumFoldEnergy,
            "Skill/VellumFold granted +1 EnergyNextTurnPower");

        await PlayFolioInCombat(MakeCombatFolio(CardType.Skill, ThingsBoundFolio.FolioStamp.BrassClasp));
        Assert(cpCombat.Creature.GetPowerAmount<BlurPower>() == ThingsBoundFolio.BrassClaspBlurStacks,
            "Skill/BrassClasp granted 2 BlurPower");

        // QuickIndex: Isolate Hand so only 1 cost-0 card and 1 cost-1 card exist besides QuickIndex itself
        foreach (CardModel c in cpCombat.PlayerCombatState.Hand.Cards.ToArray())
            await CardPileCmd.Add(c, PileType.Discard);
        CardModel angerZero = combat.CreateCard<Anger>(cpCombat);
        CardModel bashOne = combat.CreateCard<StrikeIronclad>(cpCombat);
        await CardPileCmd.Add(angerZero, PileType.Hand);
        await CardPileCmd.Add(bashOne, PileType.Hand);
        Assert(angerZero.EnergyCost.GetWithModifiers(CostModifiers.All) == 0 && bashOne.EnergyCost.GetWithModifiers(CostModifiers.All) == 1,
            "QuickIndex Hand setup has Anger(0) and Strike(1)");
        await PlayFolioInCombat(MakeCombatFolio(CardType.Skill, ThingsBoundFolio.FolioStamp.QuickIndex));
        Assert(bashOne.EnergyCost.GetWithModifiers(CostModifiers.All) == 0,
            $"Skill/QuickIndex reduced Strike(1) to 0 cost this turn (got {bashOne.EnergyCost.GetWithModifiers(CostModifiers.All)})");

        // 7c. Power Stamps + Live Power Hooks
        // Clear existing buffs first for clean counters
        foreach (PowerModel pwr in cpCombat.Creature.Powers.ToArray())
            await PowerCmd.Remove(pwr);

        // PlatingSeal -> PlatingPower(4)
        await PlayFolioInCombat(MakeCombatFolio(CardType.Power, ThingsBoundFolio.FolioStamp.PlatingSeal));
        Assert(cpCombat.Creature.GetPowerAmount<PlatingPower>() == ThingsBoundFolio.PlatingSealStacks,
            "Power/PlatingSeal granted 4 PlatingPower");

        // MarginWard -> ThingsMarginWardPower(6): Basic ignores, 1st non-Basic triggers +6 Block, 2nd ignores, resets next turn
        await PlayFolioInCombat(MakeCombatFolio(CardType.Power, ThingsBoundFolio.FolioStamp.MarginWard));
        ThingsMarginWardPower? marginWard = cpCombat.Creature.GetPower<ThingsMarginWardPower>();
        Assert(marginWard != null && marginWard.Amount == ThingsMarginWardPower.DefaultBlockAmount,
            "Power/MarginWard granted ThingsMarginWardPower(6)");

        cpCombat.Creature.LoseBlockInternal(cpCombat.Creature.Block);
        CardModel basicStrike = combat.CreateCard<StrikeIronclad>(cpCombat);
        CardPlay playBasic = MakePlay(basicStrike, enemy, 1);
        await Hook.BeforeCardPlayed(combat, playBasic);
        await Hook.AfterCardPlayed(combat, ctx, playBasic);
        Assert(cpCombat.Creature.Block == 0, "ThingsMarginWardPower ignores Basic rarity card");

        CardModel uncommonPommel = combat.CreateCard<PommelStrike>(cpCombat); // Common/non-Basic
        CardPlay playNonBasic1 = MakePlay(uncommonPommel, enemy, 1);
        await Hook.BeforeCardPlayed(combat, playNonBasic1);
        await Hook.AfterCardPlayed(combat, ctx, playNonBasic1);
        Assert(cpCombat.Creature.Block == ThingsMarginWardPower.DefaultBlockAmount,
            $"ThingsMarginWardPower granted +{ThingsMarginWardPower.DefaultBlockAmount} Block on 1st non-Basic card (got {cpCombat.Creature.Block})");

        CardModel uncommonShrug = combat.CreateCard<ShrugItOff>(cpCombat);
        CardPlay playNonBasic2 = MakePlay(uncommonShrug, null, 1);
        await Hook.BeforeCardPlayed(combat, playNonBasic2);
        await Hook.AfterCardPlayed(combat, ctx, playNonBasic2);
        Assert(cpCombat.Creature.Block == ThingsMarginWardPower.DefaultBlockAmount,
            "ThingsMarginWardPower does not re-trigger on 2nd non-Basic card in same turn");

        SetTurnNumber(combat, cpCombat, 2);
        await Hook.AfterSideTurnStart(combat, CombatSide.Player, [cpCombat.Creature]);
        cpCombat.Creature.LoseBlockInternal(cpCombat.Creature.Block);
        await Hook.BeforeCardPlayed(combat, playNonBasic2);
        await Hook.AfterCardPlayed(combat, ctx, playNonBasic2);
        Assert(cpCombat.Creature.Block == ThingsMarginWardPower.DefaultBlockAmount,
            "ThingsMarginWardPower resets next turn and grants +6 Block again");

        // InkVolley -> ThingsInkVolleyPower(8): persistent across turns, triggers every 3 cards for 8 unpowered AoE damage
        await PowerCmd.Remove<ThingsMarginWardPower>(cpCombat.Creature);
        await PlayFolioInCombat(MakeCombatFolio(CardType.Power, ThingsBoundFolio.FolioStamp.InkVolley));
        ThingsInkVolleyPower? inkVolley = cpCombat.Creature.GetPower<ThingsInkVolleyPower>();
        Assert(inkVolley != null && inkVolley.Amount == ThingsInkVolleyPower.DefaultDamageAmount,
            "Power/InkVolley granted ThingsInkVolleyPower(8)");

        int hpBeforeVolley = enemy.CurrentHp;
        CardPlay pInk1 = MakePlay(basicStrike, enemy, 1);
        await Hook.BeforeCardPlayed(combat, pInk1);
        await Hook.AfterCardPlayed(combat, ctx, pInk1);
        CardPlay pInk2 = MakePlay(uncommonShrug, null, 1);
        await Hook.BeforeCardPlayed(combat, pInk2);
        await Hook.AfterCardPlayed(combat, ctx, pInk2);
        Assert(enemy.CurrentHp == hpBeforeVolley && inkVolley!.DynamicVars["CardsLeft"].IntValue == 1,
            $"InkVolley after 2 plays: no dmg yet, CardsLeft=1 (got {inkVolley?.DynamicVars["CardsLeft"].IntValue})");

        // Cross turn boundary -> progress persists! 3rd card triggers 8 AoE dmg and resets to CardsLeft=3
        SetTurnNumber(combat, cpCombat, 3);
        await Hook.AfterSideTurnStart(combat, CombatSide.Player, [cpCombat.Creature]);
        CardPlay pInk3 = MakePlay(uncommonShrug, null, 1);
        await Hook.BeforeCardPlayed(combat, pInk3);
        await Hook.AfterCardPlayed(combat, ctx, pInk3);
        Assert(enemy.CurrentHp == hpBeforeVolley - ThingsInkVolleyPower.DefaultDamageAmount
            && inkVolley!.DynamicVars["CardsLeft"].IntValue == ThingsInkVolleyPower.TriggerThreshold,
            $"InkVolley triggered {ThingsInkVolleyPower.DefaultDamageAmount} unpowered AoE dmg on 3rd play across turns (hp delta={hpBeforeVolley - enemy.CurrentHp})");

        // LivingErrata -> ThingsLivingErrataPower(1): turn start upgrades 1 upgradable card in Hand for combat without touching Deck
        await PlayFolioInCombat(MakeCombatFolio(CardType.Power, ThingsBoundFolio.FolioStamp.LivingErrata));
        ThingsLivingErrataPower? livingErrata = cpCombat.Creature.GetPower<ThingsLivingErrataPower>();
        Assert(livingErrata != null && livingErrata.Amount == 1, "Power/LivingErrata granted ThingsLivingErrataPower(1)");

        foreach (CardModel c in cpCombat.PlayerCombatState.Hand.Cards.ToArray())
            await CardPileCmd.Add(c, PileType.Discard);
        CardModel handTarget = combat.CreateCard<StrikeIronclad>(cpCombat);
        await CardPileCmd.Add(handTarget, PileType.Hand);
        int deckUpgradedBefore = cpCombat.Deck.Cards.Count(c => c.IsUpgraded);
        await Hook.AfterPlayerTurnStart(combat, ctx, cpCombat);
        Assert(handTarget.IsUpgraded && cpCombat.Deck.Cards.Count(c => c.IsUpgraded) == deckUpgradedBefore,
            "LivingErrata upgraded Hand card at turn start without modifying Deck permanently");

        DeactivateSyntheticCombat();
    }

    private async Task VerifyStarlightBarCarAndCocktailsAsync()
    {
        // 1. IsShared=false & Act gating
        EventModel canonicalBar = ModelDb.Event<ThingsStarlightBarCar>();
        Assert(!canonicalBar.IsShared, "ThingsStarlightBarCar is NOT shared (individual cocktail builder)");
        RunState gloryRun = SetupTestRun("bar-glory");
        Assert(!canonicalBar.IsAllowed(gloryRun), "ThingsStarlightBarCar.IsAllowed is false on Glory Act");
        var (journeyRun, _, _) = SetupJourneyActRun("bar-journey");
        Assert(canonicalBar.IsAllowed(journeyRun), "ThingsStarlightBarCar.IsAllowed is true on ThingsJourney");

        // 2. Initial page has ONLY 2 options (Option B removed: MIX_COCKTAIL + SOBER_SODA)
        Player jp = journeyRun.Players[0];
        var evInit = BeginEventForPlayer<ThingsStarlightBarCar>(jp, journeyRun);
        Assert(evInit.CurrentOptions.Count == 2
            && evInit.CurrentOptions[0].TextKey.EndsWith(".MIX_COCKTAIL", StringComparison.Ordinal)
            && !evInit.CurrentOptions[0].IsLocked
            && evInit.CurrentOptions[1].TextKey.EndsWith(".SOBER_SODA", StringComparison.Ordinal)
            && !evInit.CurrentOptions[1].IsLocked,
            "ThingsStarlightBarCar exposes exact 2 options: unlocked MIX_COCKTAIL and SOBER_SODA");

        // 3. Sozu locks MIX_COCKTAIL -> MIX_COCKTAIL_LOCKED; SOBER_SODA still grants +1 Max Slot and falls back to Heal 15
        RunState sozuRun = SetupJourneyActRun("bar-sozu").Run;
        Player sp = sozuRun.Players[0];
        await RelicCmd.Obtain<Sozu>(sp);
        sp.Creature.SetCurrentHpInternal(40);
        int maxSlotsBeforeSozu = sp.MaxPotionCount;
        var evSozu = BeginEventForPlayer<ThingsStarlightBarCar>(sp, sozuRun);
        Assert(evSozu.CurrentOptions.Count == 2
            && evSozu.CurrentOptions[0].IsLocked
            && evSozu.CurrentOptions[0].TextKey.EndsWith(".MIX_COCKTAIL_LOCKED", StringComparison.Ordinal)
            && !evSozu.CurrentOptions[1].IsLocked,
            "Sozu locks MIX_COCKTAIL while keeping SOBER_SODA unlocked");
        await evSozu.CurrentOptions[1].Chosen();
        Assert(evSozu.IsFinished
            && sp.MaxPotionCount == maxSlotsBeforeSozu + ThingsStarlightBarCar.SlotGainAmount
            && sp.Creature.CurrentHp == 40 + ThingsStarlightBarCar.SodaFallbackHealAmount,
            $"SOBER_SODA with Sozu granted +1 MaxPotionCount ({sp.MaxPotionCount}) and healed {ThingsStarlightBarCar.SodaFallbackHealAmount} HP ({sp.Creature.CurrentHp})");

        // 4. SOBER_SODA without Sozu grants +1 MaxPotionCount and procures 1 random potion
        RunState sodaRun = SetupJourneyActRun("bar-soda").Run;
        Player sdp = sodaRun.Players[0];
        int slotsBeforeSoda = sdp.MaxPotionCount;
        int potionsBeforeSoda = sdp.Potions.Count();
        var evSoda = BeginEventForPlayer<ThingsStarlightBarCar>(sdp, sodaRun);
        await evSoda.CurrentOptions[1].Chosen();
        Assert(evSoda.IsFinished
            && sdp.MaxPotionCount == slotsBeforeSoda + ThingsStarlightBarCar.SlotGainAmount
            && sdp.Potions.Count() == potionsBeforeSoda + 1,
            $"SOBER_SODA granted +1 MaxPotionCount ({sdp.MaxPotionCount}) and 1 random potion ({sdp.Potions.Count()})");

        // 5. 3-stage custom cocktail builder across all 3 bases (direct procure into open slot)
        ThingsStarlightCocktailBase.CocktailBase[] allBases =
        [
            ThingsStarlightCocktailBase.CocktailBase.SunRum,
            ThingsStarlightCocktailBase.CocktailBase.TideGin,
            ThingsStarlightCocktailBase.CocktailBase.AbyssAbsinthe,
        ];
        for (int bIdx = 0; bIdx < allBases.Length; bIdx++)
        {
            ThingsStarlightCocktailBase.CocktailBase expectedBase = allBases[bIdx];
            RunState mixRun = SetupJourneyActRun($"bar-mix-{expectedBase}").Run;
            Player mp = mixRun.Players[0];
            var ev = BeginEventForPlayer<ThingsStarlightBarCar>(mp, mixRun);
            await ev.CurrentOptions[0].Chosen(); // MIX_COCKTAIL -> CHOOSE_BASE
            Assert(!ev.IsFinished && ev.CurrentOptions.Count == 3,
                $"CHOOSE_BASE exposes all 3 base spirits ({expectedBase})");
            await ev.CurrentOptions[bIdx].Chosen(); // CHOOSE_BASE -> CHOOSE_GARNISH
            Assert(!ev.IsFinished && ev.CurrentOptions.Count == ThingsStarlightBarCar.OfferedGarnishCount,
                $"CHOOSE_GARNISH rolls {ThingsStarlightBarCar.OfferedGarnishCount} garnishes for {expectedBase}");
            HashSet<string> garnishKeys = ev.CurrentOptions.Select(o => o.TextKey).ToHashSet();
            Assert(garnishKeys.Count == ThingsStarlightBarCar.OfferedGarnishCount,
                $"CHOOSE_GARNISH rolled {ThingsStarlightBarCar.OfferedGarnishCount} distinct garnish options for {expectedBase}");
            Assert(ev.CurrentOptions.All(o => o.HoverTips.Any()),
                $"Every CHOOSE_GARNISH option carries preview Potion HoverTip ({expectedBase})");

            await ev.CurrentOptions[0].Chosen();
            Assert(ev.IsFinished, $"Choosing garnish finishes ThingsStarlightBarCar ({expectedBase})");
            ThingsStarlightCocktailBase? crafted = mp.Potions.OfType<ThingsStarlightCocktailBase>().FirstOrDefault();
            Assert(crafted != null && crafted.BaseSpirit == expectedBase,
                $"Crafted cocktail procured directly into belt with BaseSpirit={expectedBase} (got {crafted?.Id.Entry})");
        }

        // 6. Full potion belt fallback -> RewardsCmd.OfferCustom offers exact crafted PotionReward
        RunState fullRun = SetupJourneyActRun("bar-full-belt").Run;
        Player fp = fullRun.Players[0];
        while (fp.HasOpenPotionSlots)
            await PotionCmd.TryToProcure(ModelDb.Potion<BlockPotion>().ToMutable(), fp);
        var evFull = BeginEventForPlayer<ThingsStarlightBarCar>(fp, fullRun);
        await evFull.CurrentOptions[0].Chosen(); // CHOOSE_BASE
        await evFull.CurrentOptions[0].Chosen(); // SUN_RUM -> CHOOSE_GARNISH
        List<Reward> offeredCocktails = [];
        RewardsSet.testSelector = async set =>
        {
            offeredCocktails.Clear();
            offeredCocktails.AddRange(set.Rewards);
            // Simulate player discarding 1 held potion while reward modal is open, then claiming the crafted cocktail!
            fp.DiscardPotionInternal(fp.Potions.First());
            foreach (Reward r in set.Rewards)
                await RunManager.Instance.RewardsSetSynchronizer.SelectLocalReward(r);
        };
        try
        {
            await evFull.CurrentOptions[0].Chosen();
        }
        finally
        {
            RewardsSet.testSelector = null;
        }
        Assert(evFull.IsFinished
            && offeredCocktails.Count == 1
            && offeredCocktails[0] is PotionReward { Potion: ThingsStarlightCocktailBase { BaseSpirit: ThingsStarlightCocktailBase.CocktailBase.SunRum } }
            && fp.Potions.Any(pot => pot is ThingsStarlightCocktailBase { BaseSpirit: ThingsStarlightCocktailBase.CocktailBase.SunRum }),
            "Full belt falls back cleanly to RewardsCmd.OfferCustom and lets player discard-and-claim crafted SunRum cocktail");

        // 7. Native SerializablePotion roundtrip across ALL 12 concrete cocktail classes
        foreach (ThingsStarlightCocktailBase.CocktailBase b in allBases)
        {
            foreach (ThingsStarlightCocktailBase.CocktailGarnish g in ThingsStarlightCocktailBase.AllGarnishes)
            {
                PotionModel mutable = ThingsStarlightCocktailBase.ResolveCanonical(b, g).ToMutable();
                SerializablePotion ser = mutable.ToSerializable(0);
                PotionModel restored = PotionModel.FromSerializable(ser);
                Assert(restored is ThingsStarlightCocktailBase rc && rc.BaseSpirit == b && rc.Garnish == g,
                    $"SerializablePotion roundtrip preserved {mutable.Id.Entry}");
            }
        }

        // 8. Live Combat OnUse Verification covering ALL 3 Bases x ALL 4 Garnishes
        RunState cbtRun = SetupJourneyActRun("bar-combat").Run;
        var (combat, _, cp) = StartSimpleCombat(cbtRun);
        try
        {
            var ctx = new ThrowingPlayerChoiceContext();
            System.Reflection.MethodInfo onUseMethod = AccessTools.Method(typeof(PotionModel), "OnUse")!;
            Creature enemy = combat.Enemies[0];
            enemy.SetMaxHpInternal(200);
            enemy.SetCurrentHpInternal(200);

            for (int i = 0; i < 6; i++)
                await CardPileCmd.Add(combat.CreateCard<StrikeIronclad>(cp), PileType.Draw);

            async Task DrinkAsync(PotionModel potion)
            {
                PotionModel mutable = potion.ToMutable();
                await PotionCmd.TryToProcure(mutable, cp);
                await (Task)onUseMethod.Invoke(mutable, [ctx, null])!;
                cp.DiscardPotionInternal(mutable);
            }

            // 8a. SunRum (+2E) + MoltenChili (+3 Strength)
            int e0 = cp.PlayerCombatState!.Energy;
            int str0 = cp.Creature.GetPowerAmount<StrengthPower>();
            await DrinkAsync(ModelDb.Potion<ThingsCocktailRumChili>());
            Assert(cp.PlayerCombatState.Energy == e0 + ThingsStarlightCocktailBase.RumEnergy
                && cp.Creature.GetPowerAmount<StrengthPower>() == str0 + ThingsStarlightCocktailBase.ChiliStrength,
                "Rum+Chili granted +2 Energy and +3 Strength");

            // 8b. TideGin (+20 Block) + MistIce (Hand cost -1 this turn)
            CardModel cost2Card = combat.CreateCard<Bash>(cp);
            await CardPileCmd.Add(cost2Card, PileType.Hand);
            int costBefore = cost2Card.EnergyCost.GetWithModifiers(CostModifiers.All);
            cp.Creature.LoseBlockInternal(cp.Creature.Block);
            await DrinkAsync(ModelDb.Potion<ThingsCocktailGinIce>());
            Assert(cp.Creature.Block == ThingsStarlightCocktailBase.GinBlock
                && cost2Card.EnergyCost.GetWithModifiers(CostModifiers.All) == Math.Max(0, costBefore - ThingsStarlightCocktailBase.IceCostReduction),
                $"Gin+Ice granted +{ThingsStarlightCocktailBase.GinBlock} Block and reduced hand card cost {costBefore}->{cost2Card.EnergyCost.GetWithModifiers(CostModifiers.All)}");

            // 8c. AbyssAbsinthe (Draw 4) + StarSugar (ALL enemies 2 Vuln + 2 Weak)
            int handBefore = cp.PlayerCombatState.Hand.Cards.Count;
            await DrinkAsync(ModelDb.Potion<ThingsCocktailAbsintheSugar>());
            Assert(cp.PlayerCombatState.Hand.Cards.Count == handBefore + ThingsStarlightCocktailBase.AbsintheDraw
                && enemy.GetPowerAmount<VulnerablePower>() == ThingsStarlightCocktailBase.SugarDebuffStacks
                && enemy.GetPowerAmount<WeakPower>() == ThingsStarlightCocktailBase.SugarDebuffStacks,
                $"Absinthe+Sugar drew {ThingsStarlightCocktailBase.AbsintheDraw} cards and applied {ThingsStarlightCocktailBase.SugarDebuffStacks} Vuln & Weak to all enemies");

            // 8d. SunRum (+2E) + AmberHoney (Heal 15 + 2 Blur)
            cp.Creature.SetCurrentHpInternal(40);
            int eHoney = cp.PlayerCombatState.Energy;
            await DrinkAsync(ModelDb.Potion<ThingsCocktailRumHoney>());
            Assert(cp.PlayerCombatState.Energy == eHoney + ThingsStarlightCocktailBase.RumEnergy
                && cp.Creature.CurrentHp == 40 + ThingsStarlightCocktailBase.HoneyHeal
                && cp.Creature.GetPowerAmount<BlurPower>() == ThingsStarlightCocktailBase.HoneyBlur,
                $"Rum+Honey granted +2E, healed {ThingsStarlightCocktailBase.HoneyHeal}, and granted {ThingsStarlightCocktailBase.HoneyBlur} Blur");
        }
        finally
        {
            DeactivateSyntheticCombat();
        }
    }

    private async Task VerifySeaSignalSwitchboxAndDerivativesAsync()
    {
        // 1. IsShared=true & Act gating
        EventModel canonicalSwitch = ModelDb.Event<ThingsSeaSignalSwitchbox>();
        Assert(canonicalSwitch.IsShared, "ThingsSeaSignalSwitchbox IS shared (IsShared == true)");
        RunState gloryRun = SetupTestRun("switch-glory");
        Assert(!canonicalSwitch.IsAllowed(gloryRun), "ThingsSeaSignalSwitchbox.IsAllowed is false on Glory Act");
        var (journeyRun, _, _) = SetupJourneyActRun("switch-journey");
        Assert(canonicalSwitch.IsAllowed(journeyRun), "ThingsSeaSignalSwitchbox.IsAllowed is true on ThingsJourney");

        // Helper: place players on early rail station with deterministic ahead modifiable Monster (>=2), Quest-marked Monster (1), and Elite (>=1)
        static (MapPoint Start, List<MapPoint> ModMonsters, MapPoint QuestMonster, List<MapPoint> ModElites) ConfigureAheadMap(
            RunState run, ThingsJourneyActMap map)
        {
            JourneyRailwayPlan plan = map.RailwayPlan;
            MapCoord startCoord = plan.StationCoords.First(c => c.row >= plan.StartRow);
            run.AddVisitedMapCoord(startCoord);
            MapPoint startPt = map.GetPoint(startCoord)!;

            // Gather all reachable unvisited non-Boss nodes ahead
            List<MapPoint> ahead = [];
            HashSet<MapCoord> seen = [startCoord];
            Queue<MapPoint> q = new();
            q.Enqueue(startPt);
            while (q.Count > 0)
            {
                MapPoint cur = q.Dequeue();
                if (cur.PointType == MapPointType.Boss)
                    continue;
                foreach (MapPoint ch in cur.Children.OrderBy(c => c.coord.row).ThenBy(c => c.coord.col))
                {
                    if (!seen.Add(ch.coord))
                        continue;
                    if (ch.PointType != MapPointType.Boss && ch.CanBeModified)
                        ahead.Add(ch);
                    if (ch.PointType != MapPointType.Boss)
                        q.Enqueue(ch);
                }
            }

            Assert(ahead.Count >= 4, $"Early railway station has >= 4 reachable modifiable nodes ahead (got {ahead.Count})");
            foreach (MapPoint pt in ahead)
                pt.PointType = MapPointType.Unknown;

            ahead[0].PointType = MapPointType.Monster;
            ahead[1].PointType = MapPointType.Monster;
            ahead[2].PointType = MapPointType.Monster;
            ahead[2].AddQuest(ModelDb.Card<ThingsBountyNotice>().ToMutable()); // Must be protected from mutation!
            ahead[3].PointType = MapPointType.Elite;

            return (startPt, [ahead[0], ahead[1]], ahead[2], [ahead[3]]);
        }

        // 2. RED_LEVER in 2-Player Multiplayer: mutates 2 Monsters -> 1 RestSite + 1 Treasure ONCE, protects Quest Monster,
        //    persists through SerializableActMap, and gives BOTH players ThingsOverrunTicket
        var (runRed, _, mapRed) = SetupJourneyActRun("switch-red-2p", playerCount: 2);
        var (_, redMonsters, redQuestMonster, _) = ConfigureAheadMap(runRed, mapRed);
        Player redP0 = runRed.Players[0];
        Player redP1 = runRed.Players[1];
        var evRed0 = BeginEventForPlayer<ThingsSeaSignalSwitchbox>(redP0, runRed);
        var evRed1 = (ThingsSeaSignalSwitchbox)RunManager.Instance.EventSynchronizer.GetEventForPlayer(redP1)!;
        Assert(evRed0.CurrentOptions.Count == 3 && !evRed0.CurrentOptions[0].IsLocked && !evRed0.CurrentOptions[1].IsLocked && !evRed0.CurrentOptions[2].IsLocked,
            "Switchbox unlocks RED_LEVER, BLUE_LEVER, and GOLD_LEVER when Monster & Elite exist ahead");
        Assert(evRed0.CurrentOptions.Select(o => o.TextKey).SequenceEqual(evRed1.CurrentOptions.Select(o => o.TextKey)),
            "Shared Switchbox presents identical options to Player 0 and Player 1");

        await evRed0.CurrentOptions[0].Chosen();
        LocalContext.NetId = redP1.NetId;
        await evRed1.CurrentOptions[0].Chosen();
        LocalContext.NetId = redP0.NetId;

        Assert(evRed0.IsFinished && evRed1.IsFinished, "RED_LEVER finishes for both players");
        Assert(redMonsters.Count(m => m.PointType == MapPointType.RestSite) == 1
            && redMonsters.Count(m => m.PointType == MapPointType.Treasure) == 1,
            "RED_LEVER mutated exact 2 Monsters into 1 RestSite and 1 Treasure ONCE across 2 players");
        Assert(redQuestMonster.PointType == MapPointType.Monster,
            "RED_LEVER strictly protected Quest-marked Monster node from mutation");

        // Verify native Save/Load serialization preserves mutated PointTypes
        SerializableActMap serializedMap = SerializableActMap.FromActMap(mapRed);
        SavedActMap reloadedMap = new(serializedMap);
        Assert(reloadedMap.GetPoint(redMonsters[0].coord)!.PointType == redMonsters[0].PointType
            && reloadedMap.GetPoint(redMonsters[1].coord)!.PointType == redMonsters[1].PointType,
            "Mutated RestSite/Treasure MapPoints persist cleanly across SerializableActMap -> SavedActMap");

        ThingsOverrunTicket? ticket0 = redP0.GetRelic<ThingsOverrunTicket>();
        ThingsOverrunTicket? ticket1 = redP1.GetRelic<ThingsOverrunTicket>();
        Assert(ticket0 != null && ticket1 != null
            && ticket0.RemainingCombats == ThingsOverrunTicket.Duration
            && ticket0.Status == RelicStatus.Normal,
            "Both players obtained ThingsOverrunTicket with RemainingCombats=2");

        // 3. ThingsOverrunTicket live combat verification: +2 Enemy Strength, flee-safe reset, +65 Gold x2 victories, then Disabled
        var (combatRed1, roomRed1, _) = StartSimpleCombat(runRed);
        try
        {
            await ticket0!.AfterRoomEntered(roomRed1);
            await ticket0.BeforeCombatStart();
            Assert(combatRed1.Enemies.All(e => e.GetPowerAmount<StrengthPower>() == ThingsOverrunTicket.EnemyStrengthAmount)
                && ticket0.AppliedThisCombat && ticket0.Status == RelicStatus.Active,
                "OverrunTicket applied +2 Strength to all enemies in BeforeCombatStart and turned Active");

            // Simulate flee (never call AfterCombatVictory) -> entering next CombatRoom resets AppliedThisCombat without burning counter
            await ticket0.AfterRoomEntered(roomRed1);
            Assert(!ticket0.AppliedThisCombat && ticket0.RemainingCombats == 2,
                "OverrunTicket flee reset clears AppliedThisCombat without decrementing RemainingCombats");

            // Win Combat #1
            await ticket0.BeforeCombatStart();
            int goldBefore1 = redP0.Gold;
            await ticket0.AfterCombatVictory(roomRed1);
            Assert(redP0.Gold == goldBefore1 + ThingsOverrunTicket.BonusGoldAmount
                && ticket0.RemainingCombats == 1 && !ticket0.IsUsedUp,
                $"OverrunTicket victory #1 granted +{ThingsOverrunTicket.BonusGoldAmount} Gold and decremented counter 2->1");

            // Win Combat #2 -> becomes Disabled
            await ticket0.AfterRoomEntered(roomRed1);
            await ticket0.BeforeCombatStart();
            int goldBefore2 = redP0.Gold;
            await ticket0.AfterCombatVictory(roomRed1);
            Assert(redP0.Gold == goldBefore2 + ThingsOverrunTicket.BonusGoldAmount
                && ticket0.RemainingCombats == 0 && ticket0.IsUsedUp && ticket0.Status == RelicStatus.Disabled,
                $"OverrunTicket victory #2 granted +{ThingsOverrunTicket.BonusGoldAmount} Gold and disabled relic (0 left)");

            // Combat #3 -> zero enemy Strength buff, zero gold
            int strBefore3 = combatRed1.Enemies[0].GetPowerAmount<StrengthPower>();
            int goldBefore3 = redP0.Gold;
            await ticket0.AfterRoomEntered(roomRed1);
            await ticket0.BeforeCombatStart();
            await ticket0.AfterCombatVictory(roomRed1);
            Assert(combatRed1.Enemies[0].GetPowerAmount<StrengthPower>() == strBefore3 && redP0.Gold == goldBefore3,
                "Disabled OverrunTicket does not buff enemies or award gold in Combat #3");
        }
        finally
        {
            DeactivateSyntheticCombat();
        }

        // 4. BLUE_LEVER in 2-Player Multiplayer: mutates 1 Elite -> Treasure ONCE, grants ThingsSignalSmokePotion (+ Sozu +55G fallback)
        var (runBlue, _, mapBlue) = SetupJourneyActRun("switch-blue-2p", playerCount: 2);
        var (_, _, _, blueElites) = ConfigureAheadMap(runBlue, mapBlue);
        Player blueP0 = runBlue.Players[0];
        Player blueP1 = runBlue.Players[1];
        await RelicCmd.Obtain<Sozu>(blueP1); // Verify P1 with Sozu gets +55 Gold fallback cleanly!
        int p1GoldBeforeBlue = blueP1.Gold;

        var evBlue0 = BeginEventForPlayer<ThingsSeaSignalSwitchbox>(blueP0, runBlue);
        var evBlue1 = (ThingsSeaSignalSwitchbox)RunManager.Instance.EventSynchronizer.GetEventForPlayer(blueP1)!;
        await evBlue0.CurrentOptions[1].Chosen();
        LocalContext.NetId = blueP1.NetId;
        await evBlue1.CurrentOptions[1].Chosen();
        LocalContext.NetId = blueP0.NetId;

        Assert(blueElites[0].PointType == MapPointType.Treasure, "BLUE_LEVER converted reachable Elite into Treasure");
        ThingsSignalSmokePotion? smokePot = blueP0.Potions.OfType<ThingsSignalSmokePotion>().FirstOrDefault();
        Assert(smokePot != null, "BLUE_LEVER granted ThingsSignalSmokePotion to Player 0");
        Assert(blueP1.Gold == p1GoldBeforeBlue + ThingsSeaSignalSwitchbox.BlockedPotionFallbackGold,
            $"BLUE_LEVER Sozu fallback granted +{ThingsSeaSignalSwitchbox.BlockedPotionFallbackGold} Gold to Player 1");

        // Live combat OnUse of ThingsSignalSmokePotion: +12 Block + ShacklingPotionPower(4) -> enemy Strength -4 this turn
        var (combatBlue, _, _) = StartSimpleCombat(runBlue);
        try
        {
            var ctx = new ThrowingPlayerChoiceContext();
            System.Reflection.MethodInfo onUseMethod = AccessTools.Method(typeof(PotionModel), "OnUse")!;
            blueP0.Creature.LoseBlockInternal(blueP0.Creature.Block);
            await (Task)onUseMethod.Invoke(smokePot!, [ctx, null])!;
            Assert(blueP0.Creature.Block == ThingsSignalSmokePotion.BlockAmount,
                $"ThingsSignalSmokePotion granted +{ThingsSignalSmokePotion.BlockAmount} Block");
            Assert(combatBlue.Enemies.All(e =>
                    e.GetPowerAmount<ShacklingPotionPower>() == ThingsSignalSmokePotion.StrengthLossAmount
                    && e.GetPowerAmount<StrengthPower>() == -ThingsSignalSmokePotion.StrengthLossAmount),
                $"ThingsSignalSmokePotion applied ShacklingPotionPower({ThingsSignalSmokePotion.StrengthLossAmount}) (-4 Str this turn) to all enemies");
        }
        finally
        {
            DeactivateSyntheticCombat();
        }

        // 5. GOLD_LEVER & ThingsStarRailTimetable: Railway -> Heal 6 + 25G; Corridor -> +1 Turn-1 Draw; duplicate -> +100G; no double-fire on same floor
        var (runGold, _, mapGold) = SetupJourneyActRun("switch-gold");
        ConfigureAheadMap(runGold, mapGold);
        Player gp = runGold.Players[0];
        var evGold = BeginEventForPlayer<ThingsSeaSignalSwitchbox>(gp, runGold);
        await evGold.CurrentOptions[2].Chosen();
        ThingsStarRailTimetable? timetable = gp.GetRelic<ThingsStarRailTimetable>();
        Assert(evGold.IsFinished && timetable != null, "GOLD_LEVER granted ThingsStarRailTimetable");

        // Duplicate GOLD_LEVER grants +100 Gold fallback
        int goldBeforeDup = gp.Gold;
        var evGoldDup = BeginEventForPlayer<ThingsSeaSignalSwitchbox>(gp, runGold);
        await evGoldDup.CurrentOptions[2].Chosen();
        Assert(gp.Gold == goldBeforeDup + ThingsSeaSignalSwitchbox.DuplicateTimetableFallbackGold,
            $"Duplicate GOLD_LEVER awarded +{ThingsSeaSignalSwitchbox.DuplicateTimetableFallbackGold} Gold");

        // Enter a Railway station on next TotalFloor -> Heal 6 & +25 Gold
        JourneyRailwayPlan goldPlan = mapGold.RailwayPlan;
        MapCoord nextRailCoord = goldPlan.StationCoords.First(c => c.row > goldPlan.StartRow);
        gp.Creature.SetCurrentHpInternal(45);
        int goldBeforeRail = gp.Gold;
        runGold.AddVisitedMapCoord(nextRailCoord);
        runGold.AppendToMapPointHistory(MapPointType.Unknown, RoomType.Event, null);
        var dummyEventRoom = new EventRoom(ModelDb.Event<ThingsCoalTender>());
        await timetable!.AfterRoomEntered(dummyEventRoom);
        Assert(gp.Creature.CurrentHp == 45 + ThingsStarRailTimetable.RailHealAmount
            && gp.Gold == goldBeforeRail + ThingsStarRailTimetable.RailGoldAmount
            && !timetable.PendingTurnOneDraw,
            $"Timetable on Railway station healed +{ThingsStarRailTimetable.RailHealAmount} and granted +{ThingsStarRailTimetable.RailGoldAmount} Gold");

        // Re-entering same TotalFloor does NOT double-trigger!
        int hpAfterRail = gp.Creature.CurrentHp;
        int goldAfterRail = gp.Gold;
        await timetable.AfterRoomEntered(dummyEventRoom);
        Assert(gp.Creature.CurrentHp == hpAfterRail && gp.Gold == goldAfterRail,
            "Timetable LastTriggeredTotalFloor prevents double-triggering on same floor reload");

        // Enter a Corridor room on next TotalFloor -> PendingTurnOneDraw = true -> Turn 1 Draw +1 -> consumed in AfterModifyingHandDraw
        MapPoint corridorNode = mapGold.GetAllMapPoints()
            .First(mp => mp.coord.row >= goldPlan.StartRow && !goldPlan.IsRailStation(mp.coord) && mp.PointType != MapPointType.Ancient && mp.PointType != MapPointType.Boss);
        runGold.AddVisitedMapCoord(corridorNode.coord);
        runGold.AppendToMapPointHistory(corridorNode.PointType, RoomType.Monster, null);
        var (combatGold, roomGold, _) = StartSimpleCombat(runGold);
        try
        {
            await timetable.AfterRoomEntered(roomGold);
            Assert(timetable.PendingTurnOneDraw && timetable.Status == RelicStatus.Active,
                "Timetable on Corridor room armed PendingTurnOneDraw and turned Active");
            SetTurnNumber(combatGold, gp, 1);
            Assert(timetable.ModifyHandDraw(gp, 5m) == 5m + ThingsStarRailTimetable.CorridorDrawAmount,
                "Timetable ModifyHandDraw adds +1 card on Turn 1");
            SetTurnNumber(combatGold, gp, 2);
            Assert(timetable.ModifyHandDraw(gp, 5m) == 5m,
                "Timetable ModifyHandDraw does NOT add cards on Turn 2");
            await timetable.AfterModifyingHandDraw();
            Assert(!timetable.PendingTurnOneDraw && timetable.Status == RelicStatus.Normal,
                "Timetable AfterModifyingHandDraw clears PendingTurnOneDraw and restores Normal status");
        }
        finally
        {
            DeactivateSyntheticCombat();
        }

        // 6. Lock verification when zero ahead modifiable Monster/Elite nodes exist
        var (runLock, _, mapLock) = SetupJourneyActRun("switch-lock");
        JourneyRailwayPlan lockPlan = mapLock.RailwayPlan;
        MapCoord lockStart = lockPlan.StationCoords.First(c => c.row >= lockPlan.StartRow);
        runLock.AddVisitedMapCoord(lockStart);
        foreach (MapPoint pt in mapLock.GetAllMapPoints())
        {
            if (pt.PointType is MapPointType.Monster or MapPointType.Elite)
                pt.PointType = MapPointType.Unknown;
        }
        var evLock = BeginEventForPlayer<ThingsSeaSignalSwitchbox>(runLock.Players[0], runLock);
        Assert(evLock.CurrentOptions[0].IsLocked && evLock.CurrentOptions[0].TextKey.EndsWith(".RED_LEVER_LOCKED", StringComparison.Ordinal)
            && evLock.CurrentOptions[1].IsLocked && evLock.CurrentOptions[1].TextKey.EndsWith(".BLUE_LEVER_LOCKED", StringComparison.Ordinal)
            && !evLock.CurrentOptions[2].IsLocked && evLock.CurrentOptions[2].TextKey.EndsWith(".GOLD_LEVER", StringComparison.Ordinal),
            "Switchbox locks RED_LEVER & BLUE_LEVER when no ahead Monsters/Elites exist, keeping GOLD_LEVER unlocked");
    }

    private async Task VerifyVanillaFlavorBatchAsync()
    {
        // =====================================================================
        // 1. ThingsDivingBell: Depth 0 surface, Depth 1 surface, Depth 2 full sweep, lethal safety
        // =====================================================================
        RunState db0 = SetupTestRun("diving-bell-0");
        Player p0 = db0.Players[0];
        int g0 = p0.Gold;
        var evDb0 = BeginEventForPlayer<ThingsDivingBell>(p0, db0);
        Assert(evDb0.CurrentOptions.Count == 2 && evDb0.Depth1Potion != null && evDb0.Depth2Relic != null,
            "ThingsDivingBell pre-rolls concrete potion & relic with 2 initial options");
        await evDb0.CurrentOptions[0].Chosen(); // SURFACE_0
        Assert(evDb0.IsFinished && p0.Gold == g0 + ThingsDivingBell.SurfaceGold,
            "ThingsDivingBell SURFACE_0 grants 40 Gold with zero damage");

        RunState db2 = SetupTestRun("diving-bell-2");
        Player p2 = db2.Players[0];
        int g2 = p2.Gold;
        int hp2 = p2.Creature.CurrentHp;
        int relBefore2 = p2.Relics.Count;
        var evDb2 = BeginEventForPlayer<ThingsDivingBell>(p2, db2);
        RelicModel expectedRelic2 = evDb2.Depth2Relic!;
        await evDb2.CurrentOptions[1].Chosen(); // DIVE_1 (-6 HP -> DEPTH_1)
        Assert(!evDb2.IsFinished && evDb2.CurrentOptions.Count == 2
            && p2.Creature.CurrentHp == hp2 - ThingsDivingBell.Dive1Damage,
            "ThingsDivingBell DIVE_1 deals 6 damage and opens DEPTH_1 with 2 options");
        await evDb2.CurrentOptions[1].Chosen(); // DIVE_2 (-10 HP -> full haul)
        Assert(evDb2.IsFinished
            && p2.Creature.CurrentHp == hp2 - ThingsDivingBell.Dive1Damage - ThingsDivingBell.Dive2Damage
            && p2.Gold >= g2 + ThingsDivingBell.SurfaceGold
            && p2.Relics.Count == relBefore2 + 1
            && p2.Relics.Any(r => r.Id == expectedRelic2.Id),
            "ThingsDivingBell DIVE_2 deals 10 damage and awards Gold + Potion + concrete Relic");

        // =====================================================================
        // 2. ThingsOneItemCurio: Pay Gold, Trade concrete Upgraded Card, Smash Glass (+Guilty+Injury)
        // =====================================================================
        RunState curPay = SetupTestRun("curio-pay");
        curPay.CurrentActIndex = 0;
        Assert(!ModelDb.Event<ThingsOneItemCurio>().IsAllowed(curPay),
            "ThingsOneItemCurio IsAllowed rejects Act 1");
        curPay.CurrentActIndex = 1;
        Assert(!ModelDb.Event<ThingsOneItemCurio>().IsAllowed(curPay),
            "ThingsOneItemCurio IsAllowed rejects Act 2");
        curPay.CurrentActIndex = 2;
        Assert(ModelDb.Event<ThingsOneItemCurio>().IsAllowed(curPay),
            "ThingsOneItemCurio IsAllowed permits Act 3 Glory");
        Player cp = curPay.Players[0];
        cp.Gold = ThingsOneItemCurio.RelicPrice + 25;
        var evCurPay = BeginEventForPlayer<ThingsOneItemCurio>(cp, curPay);
        RelicModel curRel = evCurPay.FeaturedRelic!;
        Assert(evCurPay.CurrentOptions.Count == 3 && !evCurPay.CurrentOptions[0].IsLocked,
            "ThingsOneItemCurio offers 3 isomorphic buyout options for concrete FeaturedRelic");
        await evCurPay.CurrentOptions[0].Chosen(); // PAY_GOLD
        Assert(evCurPay.IsFinished && cp.Gold == 25 && cp.Relics.Any(r => r.Id == curRel.Id),
            "ThingsOneItemCurio PAY_GOLD deducts 220 Gold and awards FeaturedRelic");

        RunState curTrade = SetupTestRun("curio-trade");
        Player ct = curTrade.Players[0];
        ct.Gold = 0;
        CardModel upgCard = ct.Deck.Cards.First(c => c.IsUpgradable && c.IsRemovable);
        CardCmd.Upgrade(upgCard);
        var evCurTrade = BeginEventForPlayer<ThingsOneItemCurio>(ct, curTrade);
        Assert(evCurTrade.CurrentOptions[0].IsLocked && !evCurTrade.CurrentOptions[1].IsLocked
            && evCurTrade.TradeCard == upgCard,
            "ThingsOneItemCurio locks PAY_GOLD at 0 Gold and targets concrete upgraded card");
        RelicModel tradeRel = evCurTrade.FeaturedRelic!;
        await evCurTrade.CurrentOptions[1].Chosen(); // TRADE_CARD
        Assert(evCurTrade.IsFinished && !ct.Deck.Cards.Contains(upgCard) && ct.Relics.Any(r => r.Id == tradeRel.Id),
            "ThingsOneItemCurio TRADE_CARD removes concrete upgraded card and awards FeaturedRelic");

        RunState curSmash = SetupTestRun("curio-smash");
        Player cs = curSmash.Players[0];
        cs.Gold = 0;
        var evCurSmash = BeginEventForPlayer<ThingsOneItemCurio>(cs, curSmash);
        RelicModel smashRel = evCurSmash.FeaturedRelic!;
        await evCurSmash.CurrentOptions[2].Chosen(); // SMASH_GLASS
        Assert(evCurSmash.IsFinished
            && cs.Relics.Any(r => r.Id == smashRel.Id)
            && cs.Deck.Cards.Any(c => c is MegaCrit.Sts2.Core.Models.Cards.Guilty)
            && cs.Deck.Cards.Any(c => c is MegaCrit.Sts2.Core.Models.Cards.Injury),
            "ThingsOneItemCurio SMASH_GLASS awards FeaturedRelic and adds Guilty + Injury");

        // =====================================================================
        // 3. ThingsSunkenPostbox: Solo cross-class swap + 2P multiplayer clockwise auto-upgrade pass
        // =====================================================================
        RunState pbSolo = SetupTestRun("postbox-solo");
        Player ps = pbSolo.Players[0];
        CardModel nonBasic = pbSolo.CreateCard(ModelDb.Card<PommelStrike>(), ps);
        await CardPileCmd.Add(nonBasic, PileType.Deck);
        var evPbSolo = BeginEventForPlayer<ThingsSunkenPostbox>(ps, pbSolo);
        Assert(evPbSolo.CurrentOptions.Count == 2 && evPbSolo.SoloBottleCard != null
            && evPbSolo.SoloBottleCard.IsUpgraded && evPbSolo.SoloBottleCard.Rarity == CardRarity.Rare,
            "ThingsSunkenPostbox solo pre-rolls concrete Upgraded cross-class Rare card");
        CardModel expectedBottle = evPbSolo.SoloBottleCard!;
        using (ProbeRuntimeApi.UseSelector(new ProbeCardSelector(targetPredicate: c => c == nonBasic)))
        {
            await evPbSolo.CurrentOptions[0].Chosen(); // SWAP_BOTTLE
        }
        Assert(evPbSolo.IsFinished && !ps.Deck.Cards.Contains(nonBasic) && ps.Deck.Cards.Contains(expectedBottle),
            "ThingsSunkenPostbox solo swaps chosen non-Basic card for concrete Upgraded cross-class Rare");

        RunState pbCoop = SetupTestRun("postbox-coop", playerCount: 2);
        Player pc0 = pbCoop.Players[0]; // Ironclad
        Player pc1 = pbCoop.Players[1]; // Silent
        CardModel p0Give = pbCoop.CreateCard(ModelDb.Card<PommelStrike>(), pc0);
        CardModel p1Give = pbCoop.CreateCard(ModelDb.Card<Survivor>(), pc1);
        await CardPileCmd.Add(p0Give, PileType.Deck);
        await CardPileCmd.Add(p1Give, PileType.Deck);
        var evCoop0 = BeginEventForPlayer<ThingsSunkenPostbox>(pc0, pbCoop);
        var evCoop1 = (ThingsSunkenPostbox)RunManager.Instance.EventSynchronizer.GetEventForPlayer(pc1)!;
        Assert(evCoop0.CurrentOptions.Count == 2 && !evCoop0.CurrentOptions[0].IsLocked
            && evCoop0.CurrentOptions[0].TextKey == evCoop1.CurrentOptions[0].TextKey,
            "ThingsSunkenPostbox 2P exposes identical shared EXCHANGE_BOTTLES option to both players");
        using (ProbeRuntimeApi.UseSelector(new ProbeCardSelector(targetPredicate: c => c == p0Give || c == p1Give)))
        {
            Task t0 = evCoop0.CurrentOptions[0].Chosen();
            LocalContext.NetId = pc1.NetId;
            Task t1 = evCoop1.CurrentOptions[0].Chosen();
            LocalContext.NetId = pc0.NetId;
            await Task.WhenAll(t0, t1);
        }
        Assert(evCoop0.IsFinished && evCoop1.IsFinished
            && !pc0.Deck.Cards.Contains(p0Give) && !pc1.Deck.Cards.Contains(p1Give)
            && pc0.Deck.Cards.Any(c => c.Id == p1Give.Id && c.IsUpgraded)
            && pc1.Deck.Cards.Any(c => c.Id == p0Give.Id && c.IsUpgraded),
            "ThingsSunkenPostbox 2P passes cards clockwise and auto-upgrades cross-class receipts");

        // =====================================================================
        // 4. ThingsWeightlessScale: Heavy Pan (-40 MaxHP + Folly + Upgrade all >=1) & Light Pan (1 card Swift 2 / LIGHT_PAN_LOCKED)
        // =====================================================================
        Assert(ThingsWeightlessScale.HeavyMaxHpLoss == 40
            && ThingsWeightlessScale.HeavyMinCost == 1
            && ThingsWeightlessScale.LightEnchantCount == 1,
            $"ThingsWeightlessScale constants == (40 MaxHP, >=1 cost, 1 Swift card), got ({ThingsWeightlessScale.HeavyMaxHpLoss}, {ThingsWeightlessScale.HeavyMinCost}, {ThingsWeightlessScale.LightEnchantCount})");
        RunState wsHeavy = SetupTestRun("scale-heavy");
        Player wh = wsHeavy.Players[0];
        CardModel heavyCard2Cost = wsHeavy.CreateCard(ModelDb.Card<Bash>(), wh);
        CardModel heavyCard1Cost = wsHeavy.CreateCard(ModelDb.Card<PommelStrike>(), wh);
        CardModel zeroCostCard = wsHeavy.CreateCard(ModelDb.Card<Anger>(), wh);
        await CardPileCmd.Add(heavyCard2Cost, PileType.Deck);
        await CardPileCmd.Add(heavyCard1Cost, PileType.Deck);
        await CardPileCmd.Add(zeroCostCard, PileType.Deck);
        int maxHpBefore = wh.Creature.MaxHp;
        var evWsH = BeginEventForPlayer<ThingsWeightlessScale>(wh, wsHeavy);
        Assert(evWsH.CurrentOptions.Count == 2 && !evWsH.CurrentOptions[0].IsLocked,
            "ThingsWeightlessScale offers 2 vanilla options when heavy cards & MaxHP qualify");
        await evWsH.CurrentOptions[0].Chosen(); // HEAVY_PAN
        Assert(evWsH.IsFinished
            && wh.Creature.MaxHp == maxHpBefore - ThingsWeightlessScale.HeavyMaxHpLoss
            && heavyCard2Cost.IsUpgraded && heavyCard1Cost.IsUpgraded && !zeroCostCard.IsUpgraded
            && wh.Deck.Cards.Any(c => c is MegaCrit.Sts2.Core.Models.Cards.Folly),
            "ThingsWeightlessScale HEAVY_PAN loses 40 MaxHP, adds vanilla Folly, and upgrades ALL >=1-cost cards while leaving 0-cost unupgraded");

        RunState wsLight = SetupTestRun("scale-light");
        Player wl = wsLight.Players[0];
        var evWsL = BeginEventForPlayer<ThingsWeightlessScale>(wl, wsLight);
        await evWsL.CurrentOptions[1].Chosen(); // LIGHT_PAN
        Assert(evWsL.IsFinished
            && wl.Deck.Cards.Count(c => c.Enchantment is MegaCrit.Sts2.Core.Models.Enchantments.Swift { Amount: ThingsWeightlessScale.SwiftAmount }) == ThingsWeightlessScale.LightEnchantCount,
            "ThingsWeightlessScale LIGHT_PAN enchants 1 random card with Swift 2");

        RunState wsLightLocked = SetupTestRun("scale-light-locked");
        Player wll = wsLightLocked.Players[0];
        foreach (CardModel c in wll.Deck.Cards.Where(c => ModelDb.Enchantment<Swift>().CanEnchant(c)))
            CardCmd.Enchant<Swift>(c, 1m);
        var evWsLL = BeginEventForPlayer<ThingsWeightlessScale>(wll, wsLightLocked);
        Assert(evWsLL.CurrentOptions.Count == 2
            && !evWsLL.CurrentOptions[0].IsLocked
            && evWsLL.CurrentOptions[1].IsLocked
            && evWsLL.CurrentOptions[1].TextKey.EndsWith(".LIGHT_PAN_LOCKED", StringComparison.Ordinal),
            "ThingsWeightlessScale locks LIGHT_PAN as LIGHT_PAN_LOCKED when no enchantable cards remain");

        // =====================================================================
        // 5. ThingsTrainAuction & ThingsCorridorAuction: Shop Relic Pool, Bidding Loop, Fold = 0 Gold Lost
        // =====================================================================
        foreach (bool isTrain in new[] { true, false })
        {
            string tag = isTrain ? "train-auction" : "corridor-auction";
            RunState aRun = SetupJourneyActRun($"{tag}-buy").Run;
            Player ap = aRun.Players[0];
            ap.Gold = 500;
            ThingsAuctionEventBase aEv = isTrain
                ? BeginEventForPlayer<ThingsTrainAuction>(ap, aRun)
                : BeginEventForPlayer<ThingsCorridorAuction>(ap, aRun);
            Assert(aEv.AuctionRelic != null && aEv.AuctionRelic.Rarity == RelicRarity.Shop,
                $"{tag} exhibits a concrete RelicRarity.Shop relic (got {aEv.AuctionRelic?.Id.Entry}, rarity={aEv.AuctionRelic?.Rarity})");
            Assert(aEv.CurrentBid == ThingsAuctionEventBase.StartingBid && aEv.CurrentOptions.Count == 2,
                $"{tag} opens at {ThingsAuctionEventBase.StartingBid}g with 2 crisp options");

            int guard = 0;
            while (!aEv.IsFinished && guard++ < 10)
                await aEv.CurrentOptions[0].Chosen();
            Assert(aEv.IsFinished
                && ap.Relics.Any(r => r.Id == aEv.AuctionRelic!.Id)
                && ap.Gold == 500 - aEv.CurrentBid
                && aEv.CurrentBid >= ThingsAuctionEventBase.StartingBid
                && aEv.CurrentBid <= ThingsAuctionEventBase.MaxBid,
                $"{tag} concludes bidding within bounded shop-calibrated price (paid {aEv.CurrentBid}g)");

            // Verify low-entry IsAllowed threshold (15g allowed, 14g blocked)
            RunState gateRun = SetupJourneyActRun($"{tag}-gate").Run;
            EventModel canonicalAuction = isTrain
                ? ModelDb.Event<ThingsTrainAuction>()
                : ModelDb.Event<ThingsCorridorAuction>();
            gateRun.Players[0].Gold = ThingsAuctionEventBase.StartingBid - 1;
            Assert(!canonicalAuction.IsAllowed(gateRun), $"{tag} IsAllowed requires at least {ThingsAuctionEventBase.StartingBid}g");
            gateRun.Players[0].Gold = ThingsAuctionEventBase.StartingBid;
            Assert(canonicalAuction.IsAllowed(gateRun), $"{tag} IsAllowed accepts opening bid {ThingsAuctionEventBase.StartingBid}g");

            // Verify walking away spends zero gold and leaves relic unowned
            RunState fRun = SetupJourneyActRun($"{tag}-leave").Run;
            Player fp = fRun.Players[0];
            fp.Gold = 300;
            ThingsAuctionEventBase fEv = isTrain
                ? BeginEventForPlayer<ThingsTrainAuction>(fp, fRun)
                : BeginEventForPlayer<ThingsCorridorAuction>(fp, fRun);
            await fEv.CurrentOptions[1].Chosen(); // LEAVE
            Assert(fEv.IsFinished && fp.Gold == 300 && !fp.Relics.Any(r => r.Id == fEv.AuctionRelic!.Id),
                $"{tag} LEAVE spends 0 Gold and does not grant relic");
        }
    }

    private static RunState SetupCustomActRun(string seed, ActModel actInstance, int playerCount = 1, bool withMap = false)
    {
        ClearRunState();
        List<Player> players = [];
        CharacterModel[] roster =
        [
            ModelDb.Character<Ironclad>(),
            ModelDb.Character<Silent>(),
            ModelDb.Character<Defect>(),
        ];
        for (int i = 0; i < playerCount; i++)
            players.Add(Player.CreateForNewRun(roster[i % roster.Length], UnlockState.all, (ulong)(i + 1)));

        List<ActModel> acts =
        [
            actInstance is Overgrowth or Underdocks ? actInstance : ModelDb.Act<Overgrowth>().ToMutable(),
            actInstance is Hive ? actInstance : ModelDb.Act<Hive>().ToMutable(),
            ModelDb.Act<Glory>().ToMutable(),
        ];
        int actIdx = actInstance is Hive ? 1 : (actInstance is Glory ? 2 : 0);
        RunState run = ProbeRuntimeApi.CreateForNewRun(players, acts, [], GameMode.Standard, 0, seed);
        run.CurrentActIndex = actIdx;
        RunManager.Instance.SetUpTest(run, new NetSingleplayerGameService(), shouldSave: false);
        LocalContext.NetId = run.Players[0].NetId;

        if (withMap)
        {
            ActModel cur = run.Act;
            cur.GenerateRooms(run.Rng.UpFront, UnlockState.all, isMultiplayer: playerCount > 1);
            run.Map = new StandardActMap(run.Rng.UpFront, cur, isMultiplayer: playerCount > 1, shouldReplaceTreasureWithElites: false);
        }

        return run;
    }

    private async Task VerifyNonTemplateBatchAsync()
    {
        // =====================================================================
        // 0. Catalog Pool Membership & Config Keys
        // =====================================================================
        ActModel overgrowth = ModelDb.Act<Overgrowth>();
        ActModel underdocks = ModelDb.Act<Underdocks>();
        ActModel hive = ModelDb.Act<Hive>();
        ActModel glory = ModelDb.Act<Glory>();
        ActModel journey = ModelDb.Act<ThingsJourney>();

        EventModel tunnelEv = ModelDb.Event<ThingsTidalSmugglerTunnel>();
        EventModel crowsEv = ModelDb.Event<ThingsThreeLyingCrows>();
        EventModel banquetEv = ModelDb.Event<ThingsSilentBanquet>();
        EventModel quarrelEv = ModelDb.Event<ThingsBitterQuarrel>();

        Assert(underdocks.AllEvents.Contains(tunnelEv)
            && !overgrowth.AllEvents.Contains(tunnelEv)
            && !hive.AllEvents.Contains(tunnelEv)
            && !glory.AllEvents.Contains(tunnelEv),
            "ThingsTidalSmugglerTunnel is Underdocks-exclusive");
        Assert(overgrowth.AllEvents.Contains(crowsEv)
            && !underdocks.AllEvents.Contains(crowsEv)
            && !hive.AllEvents.Contains(crowsEv)
            && !glory.AllEvents.Contains(crowsEv),
            "ThingsThreeLyingCrows is Overgrowth-exclusive");
        Assert(overgrowth.AllEvents.Contains(banquetEv)
            && underdocks.AllEvents.Contains(banquetEv)
            && hive.AllEvents.Contains(banquetEv)
            && glory.AllEvents.Contains(banquetEv)
            && journey.AllEvents.Contains(banquetEv),
            "ThingsSilentBanquet is present in all shared act pools");
        Assert(overgrowth.AllEvents.Contains(quarrelEv)
            && hive.AllEvents.Contains(quarrelEv)
            && !underdocks.AllEvents.Contains(quarrelEv)
            && !glory.AllEvents.Contains(quarrelEv),
            "ThingsBitterQuarrel is Overgrowth + Hive dual-pool");

        // =====================================================================
        // 1. ThingsTidalSmugglerTunnel (#7): Connect all next-row nodes / Seal fork / Leave
        // =====================================================================
        RunState ogGate = SetupCustomActRun("tunnel-og", ModelDb.Act<Overgrowth>().ToMutable(), withMap: true);
        MapPoint ogPt = ogGate.Map!.GetAllMapPoints().First(p => p.coord.row == 2);
        ogGate.AddVisitedMapCoord(ogPt.coord);
        Assert(!tunnelEv.IsAllowed(ogGate), "ThingsTidalSmugglerTunnel rejects Overgrowth");

        RunState udOpen = SetupCustomActRun("tunnel-open-2p", ModelDb.Act<Underdocks>().ToMutable(), playerCount: 2, withMap: true);
        MapPoint startOpen = udOpen.Map!.GetAllMapPoints()
            .First(p => p.coord.row >= 2 && p.coord.row <= 6
                && udOpen.Map.GetAllMapPoints().Count(n => n.coord.row == p.coord.row + 1 && n.PointType != MapPointType.Boss) > p.Children.Count);
        udOpen.AddVisitedMapCoord(startOpen.coord);
        Assert(tunnelEv.IsAllowed(udOpen), "ThingsTidalSmugglerTunnel allows Underdocks mid-act node");
        int nextRowTotal = ThingsTidalSmugglerTunnel.GetNextRowPoints(udOpen).Count;
        Assert(nextRowTotal > startOpen.Children.Count, "Underdocks test node has unconnected next-row siblings");
        int p1GoldOpen = udOpen.Players[0].Gold;
        int p2GoldOpen = udOpen.Players[1].Gold;
        var tEv1 = BeginEventForPlayer<ThingsTidalSmugglerTunnel>(udOpen.Players[0], udOpen);
        var tEv2 = (ThingsTidalSmugglerTunnel)RunManager.Instance.EventSynchronizer.GetEventForPlayer(udOpen.Players[1])!;
        await Task.WhenAll(tEv1.CurrentOptions[0].Chosen(), tEv2.CurrentOptions[0].Chosen());
        Assert(tEv1.IsFinished && tEv2.IsFinished
            && startOpen.Children.Count == nextRowTotal
            && ThingsTidalSmugglerTunnel.GetUnconnectedNextRowPoints(udOpen).Count == 0
            && udOpen.Players[0].Gold == p1GoldOpen + ThingsTidalSmugglerTunnel.OpenAllBonusGold
            && udOpen.Players[1].Gold == p2GoldOpen + ThingsTidalSmugglerTunnel.OpenAllBonusGold,
            $"ThingsTidalSmugglerTunnel OPEN_ALL_NEXT connected all {nextRowTotal} next-row nodes and awarded +25g each");

        RunState udSeal = SetupCustomActRun("tunnel-seal", ModelDb.Act<Underdocks>().ToMutable(), withMap: true);
        MapPoint startSeal = udSeal.Map!.GetAllMapPoints().First(p => p.coord.row >= 1 && p.Children.Count >= 2);
        udSeal.AddVisitedMapCoord(startSeal.coord);
        int relBeforeSeal = udSeal.Players[0].Relics.Count;
        var tsEv = BeginEventForPlayer<ThingsTidalSmugglerTunnel>(udSeal.Players[0], udSeal);
        MapPoint expectedSurvivor = ThingsTidalSmugglerTunnel.PreviewSurvivorChild(udSeal)!;
        Assert(!tsEv.CurrentOptions[1].IsLocked, "ThingsTidalSmugglerTunnel SEAL_FOR_CACHE unlocked when >=2 children");
        await tsEv.CurrentOptions[1].Chosen();
        Assert(tsEv.IsFinished
            && startSeal.Children.Count == 1
            && startSeal.Children.Single().coord.Equals(expectedSurvivor.coord)
            && udSeal.Players[0].Relics.Count == relBeforeSeal + 1,
            $"ThingsTidalSmugglerTunnel SEAL_FOR_CACHE keeps exact previewed survivor (got {startSeal.Children.Count} edges, single={startSeal.Children.FirstOrDefault()?.coord}, expected={expectedSurvivor.coord}, rel={udSeal.Players[0].Relics.Count} vs {relBeforeSeal + 1})");

        RunState udLeave = SetupCustomActRun("tunnel-leave", ModelDb.Act<Underdocks>().ToMutable(), withMap: true);
        MapPoint startLeave = udLeave.Map!.GetAllMapPoints().First(p => p.coord.row >= 1 && p.Children.Count >= 1);
        udLeave.AddVisitedMapCoord(startLeave.coord);
        int edgeCountBefore = startLeave.Children.Count;
        int leaveGoldBefore = udLeave.Players[0].Gold;
        var tlEv = BeginEventForPlayer<ThingsTidalSmugglerTunnel>(udLeave.Players[0], udLeave);
        await tlEv.CurrentOptions[2].Chosen();
        Assert(tlEv.IsFinished && startLeave.Children.Count == edgeCountBefore
            && udLeave.Players[0].Gold == leaveGoldBefore + ThingsTidalSmugglerTunnel.LeaveGold,
            "ThingsTidalSmugglerTunnel LEAVE_SUPPLIES keeps edges untouched and awards 40g");

        // =====================================================================
        // 2. ThingsThreeLyingCrows (#9): 200-seed unique solution proof + shared parity + all 4 options
        // =====================================================================
        for (int s = 0; s < 200; s++)
        {
            var (bowls, statements, truthful) = ThingsThreeLyingCrows.GeneratePuzzle((ulong)(100000 + s * 7919), s);
            int solCount = ThingsThreeLyingCrows.CountValidSolutions(statements, out ThingsThreeLyingCrows.BowlItem[]? solved);
            Assert(solCount == 1 && solved != null
                && solved[0] == bowls[0] && solved[1] == bowls[1] && solved[2] == bowls[2]
                && statements[truthful].Evaluate(bowls),
                $"ThingsThreeLyingCrows seed {s} yields EXACTLY 1 deductive solution matching hidden bowls");
        }

        RunState crRelicRun = SetupCustomActRun("crows-relic-2p", ModelDb.Act<Overgrowth>().ToMutable(), playerCount: 2);
        int crRel0 = crRelicRun.Players[0].Relics.Count;
        int crRel1 = crRelicRun.Players[1].Relics.Count;
        var crEv1 = BeginEventForPlayer<ThingsThreeLyingCrows>(crRelicRun.Players[0], crRelicRun);
        var crEv2 = (ThingsThreeLyingCrows)RunManager.Instance.EventSynchronizer.GetEventForPlayer(crRelicRun.Players[1])!;
        Assert(crEv1.RelicBowlIndex == crEv2.RelicBowlIndex
            && crEv1.GoldBowlIndex == crEv2.GoldBowlIndex
            && crEv1.TrapBowlIndex == crEv2.TrapBowlIndex
            && crEv1.TruthfulCrowIndex == crEv2.TruthfulCrowIndex,
            "ThingsThreeLyingCrows presents identical deterministic puzzle to all co-op peers");
        await Task.WhenAll(crEv1.CurrentOptions[crEv1.RelicBowlIndex].Chosen(), crEv2.CurrentOptions[crEv2.RelicBowlIndex].Chosen());
        Assert(crEv1.IsFinished && crEv2.IsFinished
            && crRelicRun.Players[0].Relics.Count == crRel0 + 1
            && crRelicRun.Players[1].Relics.Count == crRel1 + 1,
            "ThingsThreeLyingCrows correct Relic bowl grants Rare Relic to each alive player");

        RunState crGoldRun = SetupCustomActRun("crows-gold", ModelDb.Act<Overgrowth>().ToMutable());
        int crGoldBefore = crGoldRun.Players[0].Gold;
        var crGoldEv = BeginEventForPlayer<ThingsThreeLyingCrows>(crGoldRun.Players[0], crGoldRun);
        await crGoldEv.CurrentOptions[crGoldEv.GoldBowlIndex].Chosen();
        Assert(crGoldEv.IsFinished && crGoldRun.Players[0].Gold == crGoldBefore + ThingsThreeLyingCrows.GoldBowlReward,
            "ThingsThreeLyingCrows Gold bowl grants 110 Gold");

        RunState crTrapRun = SetupCustomActRun("crows-trap", ModelDb.Act<Overgrowth>().ToMutable());
        var crTrapEv = BeginEventForPlayer<ThingsThreeLyingCrows>(crTrapRun.Players[0], crTrapRun);
        await crTrapEv.CurrentOptions[crTrapEv.TrapBowlIndex].Chosen();
        Assert(!crTrapEv.IsFinished && crTrapEv.CurrentOptions.Count == 1 && !crTrapEv.CurrentOptions[0].IsLocked,
            "ThingsThreeLyingCrows Trap bowl pauses on ambush reveal page with 1 FIGHT option");

        RunState crShooRun = SetupCustomActRun("crows-shoo", ModelDb.Act<Overgrowth>().ToMutable());
        int crShooBefore = crShooRun.Players[0].Gold;
        var crShooEv = BeginEventForPlayer<ThingsThreeLyingCrows>(crShooRun.Players[0], crShooRun);
        await crShooEv.CurrentOptions[3].Chosen();
        Assert(crShooEv.IsFinished && crShooRun.Players[0].Gold == crShooBefore + ThingsThreeLyingCrows.ShooGoldReward,
            "ThingsThreeLyingCrows SHOO_CROWS grants 30 Gold safely");

        // =====================================================================
        // 3. ThingsSilentBanquet (#10): Co-op only secret Prisoner's Dilemma barrier
        // =====================================================================
        RunState bqSolo = SetupTestRun("banquet-solo", playerCount: 1);
        Assert(!banquetEv.IsAllowed(bqSolo), "ThingsSilentBanquet is strictly disallowed in single-player");

        // 3a. 2P Harmony (both Cooperate) + verify waiting suspense page before P2 picks
        RunState bqHarm = SetupTestRun("banquet-harmony", playerCount: 2);
        Assert(banquetEv.IsAllowed(bqHarm), "ThingsSilentBanquet allowed in 2P with both alive");
        int hGold0 = bqHarm.Players[0].Gold;
        int hGold1 = bqHarm.Players[1].Gold;
        int hRel0 = bqHarm.Players[0].Relics.Count;
        int hRel1 = bqHarm.Players[1].Relics.Count;
        var bh0 = BeginEventForPlayer<ThingsSilentBanquet>(bqHarm.Players[0], bqHarm);
        var bh1 = (ThingsSilentBanquet)RunManager.Instance.EventSynchronizer.GetEventForPlayer(bqHarm.Players[1])!;
        Task bh0Task = bh0.CurrentOptions[0].Chosen(); // P1 secretly picks COOPERATE
        Assert(!bh0.IsFinished && bh0.CurrentOptions.Count == 1 && bh0.CurrentOptions[0].IsLocked
            && !bh1.IsFinished && bh1.CurrentOptions.Count == 2,
            "ThingsSilentBanquet holds P1 on locked WAITING page while P2 still sees untouched secret options");
        Task bh1Task = bh1.CurrentOptions[0].Chosen(); // P2 picks COOPERATE
        await Task.WhenAll(bh0Task, bh1Task);
        Assert(bh0.IsFinished && bh1.IsFinished
            && bh0.ResolvedOutcomeKey == "REVEAL_HARMONY" && bh1.ResolvedOutcomeKey == "REVEAL_HARMONY"
            && bqHarm.Players[0].Gold == hGold0 + ThingsSilentBanquet.HarmonyGold
            && bqHarm.Players[1].Gold == hGold1 + ThingsSilentBanquet.HarmonyGold
            && bqHarm.Players[0].Relics.Count == hRel0 + 1
            && bqHarm.Players[1].Relics.Count == hRel1 + 1,
            "ThingsSilentBanquet all-cooperate grants Uncommon Relic + 60g to everyone");

        // 3b. 2P Solo Betrayal (P1 Betrays, P2 Cooperates)
        RunState bqBet = SetupTestRun("banquet-solo-betray", playerCount: 2);
        int sbGold0 = bqBet.Players[0].Gold;
        int sbGold1 = bqBet.Players[1].Gold;
        int sbRel0 = bqBet.Players[0].Relics.Count;
        int sbRel1 = bqBet.Players[1].Relics.Count;
        var bb0 = BeginEventForPlayer<ThingsSilentBanquet>(bqBet.Players[0], bqBet);
        var bb1 = (ThingsSilentBanquet)RunManager.Instance.EventSynchronizer.GetEventForPlayer(bqBet.Players[1])!;
        await Task.WhenAll(bb0.CurrentOptions[1].Chosen(), bb1.CurrentOptions[0].Chosen());
        Assert(bb0.ResolvedOutcomeKey == "REVEAL_BETRAYER_WIN" && bb1.ResolvedOutcomeKey == "REVEAL_VICTIM"
            && bqBet.Players[0].Gold == sbGold0 + ThingsSilentBanquet.SoloBetrayerGold
            && bqBet.Players[0].Relics.Count == sbRel0 + 1
            && bqBet.Players[1].Gold == sbGold1 + ThingsSilentBanquet.VictimGold
            && bqBet.Players[1].Relics.Count == sbRel1,
            "ThingsSilentBanquet lone betrayer steals Rare Relic + 150g while victim gets 15g");

        // 3c. 3P Mutual Betrayal (P1 & P2 Betray, P3 Cooperates)
        RunState bqClash = SetupCustomActRun("banquet-clash-3p", ModelDb.Act<Overgrowth>().ToMutable(), playerCount: 3);
        int cGold0 = bqClash.Players[0].Gold;
        int cGold1 = bqClash.Players[1].Gold;
        int cGold2 = bqClash.Players[2].Gold;
        var bc0 = BeginEventForPlayer<ThingsSilentBanquet>(bqClash.Players[0], bqClash);
        var bc1 = (ThingsSilentBanquet)RunManager.Instance.EventSynchronizer.GetEventForPlayer(bqClash.Players[1])!;
        var bc2 = (ThingsSilentBanquet)RunManager.Instance.EventSynchronizer.GetEventForPlayer(bqClash.Players[2])!;
        await Task.WhenAll(bc0.CurrentOptions[1].Chosen(), bc1.CurrentOptions[1].Chosen(), bc2.CurrentOptions[0].Chosen());
        Assert(bc0.ResolvedOutcomeKey == "REVEAL_CLASH_BETRAYER"
            && bc1.ResolvedOutcomeKey == "REVEAL_CLASH_BETRAYER"
            && bc2.ResolvedOutcomeKey == "REVEAL_CLASH_HONEST"
            && bqClash.Players[0].Gold == cGold0 && bqClash.Players[0].Deck.Cards.Any(static c => c is Shame)
            && bqClash.Players[1].Gold == cGold1 && bqClash.Players[1].Deck.Cards.Any(static c => c is Shame)
            && bqClash.Players[2].Gold == cGold2 + ThingsSilentBanquet.ClashHonestGold
            && !bqClash.Players[2].Deck.Cards.Any(static c => c is Shame),
            "ThingsSilentBanquet 2+ betrayers get 0g + Shame while honest player claims 90g");

        // =====================================================================
        // 4. ThingsBitterQuarrel (#11): Act gating, scaling, slip/ambush roll, & CombatState HP/Powers
        // =====================================================================
        RunState bqEarly = SetupCustomActRun("quarrel-early", ModelDb.Act<Overgrowth>().ToMutable());
        Assert(!quarrelEv.IsAllowed(bqEarly), "ThingsBitterQuarrel rejects TotalFloor < 4");

        bool sawClean = false;
        bool sawAmbush = false;
        for (int s = 0; s < 40 && (!sawClean || !sawAmbush); s++)
        {
            RunState qRun = SetupCustomActRun($"quarrel-slip-{s}", ModelDb.Act<Overgrowth>().ToMutable());
            int qGold = qRun.Players[0].Gold;
            var qEv = BeginEventForPlayer<ThingsBitterQuarrel>(qRun.Players[0], qRun);
            Assert(qEv.CurrentOptions.Count == 3, "ThingsBitterQuarrel offers 3 tactical options");
            await qEv.CurrentOptions[2].Chosen(); // LOOT_AND_SLIP
            Assert(qRun.Players[0].Gold == qGold + ThingsBitterQuarrel.OvergrowthSlipGold,
                "ThingsBitterQuarrel LOOT_AND_SLIP always awards Overgrowth 55g");
            if (qEv.IsFinished)
                sawClean = true;
            else if (qEv.CurrentOptions.Count == 1)
                sawAmbush = true;
        }
        Assert(sawClean && sawAmbush, "ThingsBitterQuarrel deterministic slip roll covers both clean getaway and twig-snap ambush");

        // Verify Hive act scaling
        RunState qHive = SetupCustomActRun("quarrel-hive", ModelDb.Act<Hive>().ToMutable());
        int qHiveGold = qHive.Players[0].Gold;
        var qHiveEv = BeginEventForPlayer<ThingsBitterQuarrel>(qHive.Players[0], qHive);
        Assert(qHiveEv.DynamicVars["VictorStr"].IntValue == ThingsBitterQuarrel.HiveVictorStrength
            && qHiveEv.DynamicVars["VictorGold"].IntValue == ThingsBitterQuarrel.HiveVictorBonusGold,
            "ThingsBitterQuarrel scales Strength (+3) and Gold (80g) in Hive");
        await qHiveEv.CurrentOptions[2].Chosen();
        Assert(qHive.Players[0].Gold == qHiveGold + ThingsBitterQuarrel.HiveSlipGold,
            "ThingsBitterQuarrel Hive slip awards 75g");

        // Verify battered HP & starting Strength/Vulnerable application on real CombatState
        RunState qCombatRun = SetupCustomActRun("quarrel-combat-victor", ModelDb.Act<Hive>().ToMutable());
        var (vCombat, _, _) = StartSimpleCombat(qCombatRun);
        var vMod = new ThingsBitterQuarrel.QuarrelCombatModifier
        {
            EncounterId = vCombat.Encounter!.Id,
            Mode = ThingsBitterQuarrel.QuarrelCombatMode.Victor,
            VictorStrength = ThingsBitterQuarrel.HiveVictorStrength,
        };
        ThingsBitterQuarrel.ApplyBatteredHp(vCombat, vMod);
        await ThingsBitterQuarrel.ApplyStartingPowersAsync(vCombat, vMod);
        Creature vEnemy = vCombat.Enemies[0];
        int expectedVictorHp = Math.Max(1, (int)Math.Round(vEnemy.MaxHp * 0.60, MidpointRounding.AwayFromZero));
        Assert(vEnemy.CurrentHp == expectedVictorHp && vEnemy.GetPowerAmount<StrengthPower>() == ThingsBitterQuarrel.HiveVictorStrength,
            $"ThingsBitterQuarrel Victor sets 60% HP ({vEnemy.CurrentHp}/{vEnemy.MaxHp}) + {ThingsBitterQuarrel.HiveVictorStrength} Strength");

        RunState qPairRun = SetupCustomActRun("quarrel-combat-pair", ModelDb.Act<Overgrowth>().ToMutable());
        var (uCombat, _, _) = StartSimpleCombat(qPairRun);
        var uMod = new ThingsBitterQuarrel.QuarrelCombatModifier
        {
            EncounterId = uCombat.Encounter!.Id,
            Mode = ThingsBitterQuarrel.QuarrelCombatMode.BackUnderdog,
            VictorStrength = ThingsBitterQuarrel.OvergrowthVictorStrength,
        };
        ThingsBitterQuarrel.ApplyBatteredHp(uCombat, uMod);
        await ThingsBitterQuarrel.ApplyStartingPowersAsync(uCombat, uMod);
        int expectedFrontHp = Math.Max(1, (int)Math.Round(uCombat.Enemies[0].MaxHp * 0.50, MidpointRounding.AwayFromZero));
        Assert(uCombat.Enemies[0].CurrentHp == expectedFrontHp
            && uCombat.Enemies[0].GetPowerAmount<VulnerablePower>() == ThingsBitterQuarrel.UnderdogVulnerableAmount,
            "ThingsBitterQuarrel BackUnderdog sets front enemy 50% HP + 3 Vulnerable");
    }

    private async Task VerifyUniqueBatchAsync()
    {
        GD.Print("[Probe] Verifying Unique Events Batch (#1, #2, #3, #6, #7, #9)...");

        // 0. Catalog, pool, settings, assets & bilingual localization parity
        EventModel[] uniqueEvents =
        [
            ModelDb.Event<ThingsStackedDeck>(),
            ModelDb.Event<ThingsRoadNotTaken>(),
            ModelDb.Event<ThingsPhilosopherStoneEvent>(),
            ModelDb.Event<ThingsGildedScarabEvent>(),
            ModelDb.Event<ThingsLingeringAlembic>(),
            ModelDb.Event<ThingsVolunteersBurden>(),
        ];

        var ogEvents = ModelDb.Act<Overgrowth>().AllEvents.ToList();
        var udEvents = ModelDb.Act<Underdocks>().AllEvents.ToList();
        var hiveEvents = ModelDb.Act<Hive>().AllEvents.ToList();
        var gloryEvents = ModelDb.Act<Glory>().AllEvents.ToList();

        Assert(ogEvents.Contains(ModelDb.Event<ThingsStackedDeck>()) && udEvents.Contains(ModelDb.Event<ThingsStackedDeck>()),
            "ThingsStackedDeck registered in Act 1 shared (Overgrowth + Underdocks)");
        Assert(!hiveEvents.Contains(ModelDb.Event<ThingsStackedDeck>()),
            "ThingsStackedDeck not registered in Hive");
        Assert(ogEvents.Contains(ModelDb.Event<ThingsRoadNotTaken>()) && hiveEvents.Contains(ModelDb.Event<ThingsRoadNotTaken>()) && gloryEvents.Contains(ModelDb.Event<ThingsRoadNotTaken>()),
            "ThingsRoadNotTaken registered in All-Act shared pool");
        Assert(ogEvents.Contains(ModelDb.Event<ThingsVolunteersBurden>()) && hiveEvents.Contains(ModelDb.Event<ThingsVolunteersBurden>()) && gloryEvents.Contains(ModelDb.Event<ThingsVolunteersBurden>()),
            "ThingsVolunteersBurden registered in All-Act shared pool");
        Assert(hiveEvents.Contains(ModelDb.Event<ThingsPhilosopherStoneEvent>()) && !ogEvents.Contains(ModelDb.Event<ThingsPhilosopherStoneEvent>()),
            "ThingsPhilosopherStoneEvent registered exclusively in Hive");
        Assert(hiveEvents.Contains(ModelDb.Event<ThingsGildedScarabEvent>()) && !ogEvents.Contains(ModelDb.Event<ThingsGildedScarabEvent>()),
            "ThingsGildedScarabEvent registered exclusively in Hive");
        Assert(hiveEvents.Contains(ModelDb.Event<ThingsLingeringAlembic>()) && gloryEvents.Contains(ModelDb.Event<ThingsLingeringAlembic>()) && !ogEvents.Contains(ModelDb.Event<ThingsLingeringAlembic>()),
            "ThingsLingeringAlembic registered in Hive + Glory dual pool");

        Assert(ModelDb.CardPool<EventCardPool>().AllCards.Contains(ModelDb.Card<ThingsPhilosopherStoneCard>()),
            "ThingsPhilosopherStoneCard registered in EventCardPool");
        Assert(ModelDb.Enchantment<ThingsBottomDecked>() != null,
            "ThingsBottomDecked enchantment auto-registered in ModelDb");
        Assert(ModelDb.Enchantment<ThingsSecondTurn>() != null,
            "ThingsSecondTurn enchantment auto-registered in ModelDb");
        Assert(ModelDb.RelicPool<EventRelicPool>().AllRelics.Contains(ModelDb.Relic<ThingsLingeringStopper>()),
            "ThingsLingeringStopper registered in EventRelicPool");

        foreach (EventModel ev in uniqueEvents)
        {
            string imgPath = $"res://images/events/{ev.Id.Entry.ToLowerInvariant()}.png";
            Assert(ResourceLoader.Exists(imgPath), $"Event art exists: {imgPath}");
            Assert(ThingsSettingsCatalog.Events.Any(c => c.GetEvent().Id == ev.Id),
                $"Settings catalog lists {ev.Id.Entry}");
        }

        Assert(ThingsSettingsCatalog.Events.First(c => c.Id == "volunteers_burden").IsCoopOnly,
            "volunteers_burden marked IsCoopOnly in ThingsSettingsCatalog");
        Assert(ResourceLoader.Exists("res://images/packed/card_portraits/event/things_philosopher_stone_card.png"),
            "Philosopher Stone card portrait exists in PCK");
        foreach (string eSlug in new[] { "things_bottom_decked", "things_second_turn" })
        {
            Assert(ResourceLoader.Exists($"res://images/enchantments/{eSlug}.png"), $"Enchantment 64px exists: {eSlug}");
        }
        foreach (string rSlug in new[] { "things_lingering_stopper" })
        {
            Assert(ResourceLoader.Exists($"res://images/relics/{rSlug}.png"), $"Relic 256px exists: {rSlug}");
            Assert(ResourceLoader.Exists($"res://images/relics/{rSlug}_packed.png"), $"Relic 85px exists: {rSlug}");
            Assert(ResourceLoader.Exists($"res://images/atlases/relic_atlas.sprites/{rSlug}.tres"), $"Relic atlas tres exists: {rSlug}");
            Assert(ResourceLoader.Exists($"res://images/atlases/relic_outline_atlas.sprites/{rSlug}.tres"), $"Relic outline tres exists: {rSlug}");
        }

        foreach (string lang in new[] { "zhs", "eng" })
        {
            SaveManager.Instance.SettingsSave.Language = lang;
            LocManager.Initialize();
            foreach (EventModel ev in uniqueEvents)
            {
                string title = ev.Title.GetFormattedText();
                Assert(!string.IsNullOrWhiteSpace(title) && !title.Contains(ev.Id.Entry),
                    $"Event title localized ({lang}): {ev.Id.Entry} -> {title}");
            }
            Assert(!ModelDb.Card<ThingsPhilosopherStoneCard>().Title.Contains("THINGS_PHILOSOPHER"),
                $"ThingsPhilosopherStoneCard title localized ({lang})");
            Assert(!ModelDb.Enchantment<ThingsBottomDecked>().Title.GetFormattedText().Contains("THINGS_BOTTOM"),
                $"ThingsBottomDecked title localized ({lang})");
            Assert(!ModelDb.Enchantment<ThingsSecondTurn>().Title.GetFormattedText().Contains("THINGS_SECOND"),
                $"ThingsSecondTurn title localized ({lang})");
            Assert(!ModelDb.Relic<ThingsLingeringStopper>().Title.GetFormattedText().Contains("THINGS_LINGERING"),
                $"ThingsLingeringStopper title localized ({lang})");
            Assert(!ModelDb.Monster<ThingsGildedScarab>().Title.GetFormattedText().Contains("THINGS_GILDED"),
                $"ThingsGildedScarab title localized ({lang})");
            string ambushDesc = new LocString("events", "THINGS_GILDED_SCARAB_EVENT.pages.INITIAL.options.AMBUSH_SCARAB.description").GetFormattedText();
            AssertTextClean(ambushDesc, $"ThingsGildedScarabEvent AMBUSH_SCARAB desc ({lang})");
        }
        SaveManager.Instance.SettingsSave.Language = "zhs";
        LocManager.Initialize();

        // 1. #1 ThingsStackedDeck + native ThingsBottomDecked & ThingsSecondTurn Enchantments
        RunState sdRun1 = SetupCustomActRun("unique-sd-bottom", ModelDb.Act<Overgrowth>().ToMutable());
        Player sdP1 = sdRun1.Players[0];
        var sdEv1 = BeginEventForPlayer<ThingsStackedDeck>(sdP1, sdRun1);
        Assert(!sdEv1.IsShared && sdEv1.CurrentOptions.Count == 3, "ThingsStackedDeck has 3 non-shared options");
        Assert(sdEv1.CompartmentCard != null && sdEv1.CompartmentCard.EnergyCost.Canonical == 0,
            "ThingsStackedDeck pre-rolls a 0-cost cross-class card");
        // Cancel restores initial without finishing
        using (ProbeRuntimeApi.UseSelector(new ProbeCardSelector(-1)))
            await sdEv1.CurrentOptions[0].Chosen();
        Assert(!sdEv1.IsFinished && sdEv1.CurrentOptions.Count == 3,
            "ThingsStackedDeck BOTTOM_DECK cancel restores initial page");
        // Enchant up to 3 cards with ThingsBottomDecked via native FromDeckForEnchantment
        using (ProbeRuntimeApi.UseSelector(new ProbeMultiCardSelector(3)))
            await sdEv1.CurrentOptions[0].Chosen();
        Assert(sdEv1.IsFinished, "ThingsStackedDeck BOTTOM_DECK finishes after enchanting 3 cards");
        var enchanted3 = sdP1.Deck.Cards.Where(c => c.Enchantment is ThingsBottomDecked).ToList();
        Assert(enchanted3.Count == 3, $"ThingsStackedDeck enchants exactly 3 cards with ThingsBottomDecked (got {enchanted3.Count})");
        // Round-trip card serialization preserves enchantment natively
        var restoredBottomCard = CardModel.FromSerializable(enchanted3[0].ToSerializable());
        Assert(restoredBottomCard.Enchantment is ThingsBottomDecked,
            "ThingsBottomDecked preserves enchantment across native SerializableCard save/load");
        // Verify ModifyShuffleOrder mirrors vanilla PerfectFit: sinks on isInitialShuffle=true, untouched on false!
        var (sdCombat1, _, _) = StartSimpleCombat(sdRun1);
        CardPile draw1 = PileType.Draw.GetPile(sdP1);
        var combatBottom3 = draw1.Cards.Where(c => c.Enchantment is ThingsBottomDecked).ToList();
        Assert(combatBottom3.Count == 3, "Combat clones retain ThingsBottomDecked enchantment");
        List<CardModel> shuffleList = [.. combatBottom3, .. draw1.Cards.Where(c => c.Enchantment is not ThingsBottomDecked)];
        foreach (CardModel c in combatBottom3)
            c.Enchantment!.ModifyShuffleOrder(sdP1, shuffleList, isInitialShuffle: false);
        Assert(combatBottom3.Contains(shuffleList[0]),
            "ThingsBottomDecked does NOT alter mid-combat reshuffles (isInitialShuffle=false)");
        foreach (CardModel c in combatBottom3)
            c.Enchantment!.ModifyShuffleOrder(sdP1, shuffleList, isInitialShuffle: true);
        Assert(shuffleList.TakeLast(3).All(c => c.Enchantment is ThingsBottomDecked),
            "ThingsBottomDecked sinks all 3 enchanted cards to the bottom on initial shuffle");
        // Rejects Innate cards from enchanting
        CardModel innateCheck = sdRun1.CreateCard<Armaments>(sdP1);
        innateCheck.AddKeyword(CardKeyword.Innate);
        Assert(!ModelDb.Enchantment<ThingsBottomDecked>().CanEnchant(innateCheck)
            && !ModelDb.Enchantment<ThingsSecondTurn>().CanEnchant(innateCheck),
            "Both Stacked Deck enchantments reject Innate cards");
        ClearSyntheticCombat();

        // ThingsSecondTurn enchantment test (use Armaments, unique card not in Ironclad starter deck)
        RunState sdRun2 = SetupCustomActRun("unique-sd-sleeve", ModelDb.Act<Underdocks>().ToMutable());
        Player sdP2 = sdRun2.Players[0];
        CardModel sleeveTarget = sdRun2.CreateCard<Armaments>(sdP2);
        await CardPileCmd.Add(sleeveTarget, PileType.Deck);
        var sdEv2 = BeginEventForPlayer<ThingsStackedDeck>(sdP2, sdRun2);
        using (ProbeRuntimeApi.UseSelector(new ProbeCardSelector(targetPredicate: c => ReferenceEquals(c, sleeveTarget))))
            await sdEv2.CurrentOptions[1].Chosen();
        Assert(sdEv2.IsFinished && sleeveTarget.Enchantment is ThingsSecondTurn,
            "ThingsStackedDeck SECOND_TURN_DRAW enchants chosen non-Innate card with ThingsSecondTurn");
        var sleeveCardRestored = CardModel.FromSerializable(sleeveTarget.ToSerializable());
        Assert(sleeveCardRestored.Enchantment is ThingsSecondTurn,
            "ThingsSecondTurn preserves enchantment across native SerializableCard save/load");
        var (sdCombat2, _, _) = StartSimpleCombat(sdRun2);
        CardPile draw2 = PileType.Draw.GetPile(sdP2);
        CardModel armedInCombat = draw2.Cards.First(c => c.Enchantment is ThingsSecondTurn);
        List<CardModel> initOrder = [armedInCombat, .. draw2.Cards.Where(c => !ReferenceEquals(c, armedInCombat))];
        armedInCombat.Enchantment!.ModifyShuffleOrder(sdP2, initOrder, isInitialShuffle: true);
        Assert(ReferenceEquals(initOrder[^1], armedInCombat),
            "ThingsSecondTurn moves enchanted card to bottom on initial shuffle (avoids Turn-1 opening hand)");
        // Move to discard and advance to Turn 2 to confirm BeforeHandDraw lifts exact Card instance to top of Draw!
        await CardPileCmd.Add(armedInCombat, PileType.Discard, skipVisuals: true);
        SetTurnNumber(sdCombat2, sdP2, 2);
        await armedInCombat.Enchantment!.BeforeHandDraw(sdP2, new ThrowingPlayerChoiceContext(), sdCombat2);
        Assert(ReferenceEquals(draw2.Cards[0], armedInCombat),
            "ThingsSecondTurn places exact enchanted card on top of DrawPile at Turn 2 start");
        ClearSyntheticCombat();

        // Flip Compartment test
        RunState sdRun3 = SetupCustomActRun("unique-sd-flip", ModelDb.Act<Overgrowth>().ToMutable());
        Player sdP3 = sdRun3.Players[0];
        int deckBeforeFlip = sdP3.Deck.Cards.Count;
        var sdEv3 = BeginEventForPlayer<ThingsStackedDeck>(sdP3, sdRun3);
        ModelId expectedFlipId = sdEv3.CompartmentCard!.Id;
        await sdEv3.CurrentOptions[2].Chosen();
        Assert(sdEv3.IsFinished && sdP3.Deck.Cards.Count == deckBeforeFlip + 1
            && sdP3.Deck.Cards.Any(c => c.Id == expectedFlipId),
            "ThingsStackedDeck FLIP_COMPARTMENT adds exact pre-rolled cross-class 0-cost card");

        // 2. #2 ThingsRoadNotTaken (real MapPointHistory)
        RunState rtEarly = SetupCustomActRun("unique-rt-early", ModelDb.Act<Overgrowth>().ToMutable());
        Assert(!ModelDb.Event<ThingsRoadNotTaken>().IsAllowed(rtEarly),
            "ThingsRoadNotTaken disallowed before TotalFloor 6");

        RunState rtRun = SetupCustomActRun("unique-rt-hist", ModelDb.Act<Overgrowth>().ToMutable());
        Player rtP = rtRun.Players[0];
        CardModel latestCard = rtRun.CreateCard<PommelStrike>(rtP);
        await CardPileCmd.Add(latestCard, PileType.Deck);
        // Populate 6 rooms: 4 Unknown + 2 Monster, with 3 distinct skipped cards + 1 gained latestCard
        for (int i = 0; i < 6; i++)
        {
            MapPointType mpType = i < 4 ? MapPointType.Unknown : MapPointType.Monster;
            RoomType rType = i < 4 ? RoomType.Event : RoomType.Monster;
            rtRun.AppendToMapPointHistory(mpType, rType, null);
        }
        var pEntry0 = rtRun.MapPointHistory[0][0].GetEntry(rtP.NetId);
        CardModel enchantedSkipped = ModelDb.Card<ShrugItOff>().ToMutable();
        enchantedSkipped.Owner = rtP;
        CardCmd.Enchant<Swift>(enchantedSkipped, 1m);
        pEntry0.CardChoices.Add(new CardChoiceHistoryEntry(enchantedSkipped, wasPicked: false));
        pEntry0.CardChoices.Add(new CardChoiceHistoryEntry(ModelDb.Card<Armaments>().ToMutable(), wasPicked: false));
        pEntry0.CardChoices.Add(new CardChoiceHistoryEntry(ModelDb.Card<Anger>().ToMutable(), wasPicked: false));
        // DeprecatedCard from an uninstalled/renamed mod must be skipped cleanly without polluting choices.
        pEntry0.CardChoices.Add(new CardChoiceHistoryEntry(ModelDb.Card<DeprecatedCard>().ToMutable(), wasPicked: false));
        var pEntryLast = rtRun.MapPointHistory[0][5].GetEntry(rtP.NetId);
        pEntryLast.CardsGained.Add(latestCard.ToSerializable());

        Assert(rtRun.TotalFloor >= 6 && ModelDb.Event<ThingsRoadNotTaken>().IsAllowed(rtRun),
            "ThingsRoadNotTaken allowed once TotalFloor >= 6");
        var rtEvRecover = BeginEventForPlayer<ThingsRoadNotTaken>(rtP, rtRun);
        // Note: BeginEventForPlayer appends 1 more Unknown entry -> 5 Unknown rooms total!
        Assert(rtEvRecover.SkippedFoundCount == 3 && rtEvRecover.RecoveryPreviews.Count == 3
            && rtEvRecover.RecoveryPreviews.All(c => c.IsUpgraded),
            $"ThingsRoadNotTaken surfaces 3 skipped cards previewed Upgraded (found={rtEvRecover.SkippedFoundCount})");
        Assert(rtEvRecover.UnknownRoomCount == 5 && rtEvRecover.UnknownGoldReward == 75,
            $"ThingsRoadNotTaken counts 5 Unknown rooms -> 75g (got {rtEvRecover.UnknownRoomCount} / {rtEvRecover.UnknownGoldReward}g)");
        Assert(ReferenceEquals(rtEvRecover.LatestRemovableCard, latestCard),
            "ThingsRoadNotTaken previews exact most recently gained removable card (PommelStrike)");
        int shrugIdx = rtEvRecover.RecoveryPreviews.ToList().FindIndex(c => c.Id == ModelDb.Card<ShrugItOff>().Id);
        Assert(shrugIdx >= 0 && rtEvRecover.RecoveryPreviews[shrugIdx].Enchantment is Swift,
            "ThingsRoadNotTaken preserves enchantment on reconstructed skipped preview and skips DeprecatedCard");
        // UseLocalSelector keeps CardSelectorStack.GetSelector(player) == null so CardSelectCmd.FromChooseACardScreen
        // actually executes ReserveChoiceId + SignalPlayerChoiceBegun + SignalPlayerChoiceEnded (catches
        // ThrowingPlayerChoiceContext -> NotImplementedException in real gameplay, F2 #65d5adb9 / #63663858).
        using (ProbeRuntimeApi.UseLocalSelector(new ProbeCardSelector(-1)))
            await rtEvRecover.CurrentOptions[0].Chosen();
        Assert(!rtEvRecover.IsFinished && rtEvRecover.CurrentOptions.Count == 3,
            "ThingsRoadNotTaken RECOVER_SKIPPED cancel restores initial options and clears settling guard");
        using (ProbeRuntimeApi.UseLocalSelector(new ProbeCardSelector(shrugIdx)))
            await rtEvRecover.CurrentOptions[0].Chosen();
        CardModel? gainedShrug = rtP.Deck.Cards.FirstOrDefault(c => c.Id == ModelDb.Card<ShrugItOff>().Id);
        Assert(rtEvRecover.IsFinished && gainedShrug != null && gainedShrug.IsUpgraded && gainedShrug.Enchantment is Swift,
            "ThingsRoadNotTaken RECOVER_SKIPPED adds chosen skipped card Upgraded with Enchantment preserved via FromChooseACardScreen");

        // Cash Unknowns + Undo Latest + Empty-history fallback
        RunState rtRun2 = SetupCustomActRun("unique-rt-cash", ModelDb.Act<Overgrowth>().ToMutable());
        Player rtP2 = rtRun2.Players[0];
        for (int i = 0; i < 6; i++)
            rtRun2.AppendToMapPointHistory(i < 3 ? MapPointType.Unknown : MapPointType.Monster, RoomType.Event, null);
        int goldBeforeRt = rtP2.Gold;
        var rtEvCash = BeginEventForPlayer<ThingsRoadNotTaken>(rtP2, rtRun2); // +1 Unknown -> 4 * 15 = 60g
        Assert(rtEvCash.SkippedFoundCount == 0 && rtEvCash.RecoveryPreviews.Count == 3,
            "ThingsRoadNotTaken cleanly falls back to 3 unlocked class cards when no skipped history");
        await rtEvCash.CurrentOptions[1].Chosen();
        Assert(rtEvCash.IsFinished && rtP2.Gold == goldBeforeRt + 60,
            $"ThingsRoadNotTaken CASH_UNKNOWNS pays exact 4*15=60g (delta={rtP2.Gold - goldBeforeRt})");

        RunState rtRun3 = SetupCustomActRun("unique-rt-undo", ModelDb.Act<Overgrowth>().ToMutable());
        Player rtP3 = rtRun3.Players[0];
        CardModel undoTarget = rtRun3.CreateCard<Anger>(rtP3);
        await CardPileCmd.Add(undoTarget, PileType.Deck);
        for (int i = 0; i < 6; i++)
            rtRun3.AppendToMapPointHistory(MapPointType.Monster, RoomType.Monster, null);
        rtRun3.MapPointHistory[0][5].GetEntry(rtP3.NetId).CardsGained.Add(undoTarget.ToSerializable());
        var rtEvUndo = BeginEventForPlayer<ThingsRoadNotTaken>(rtP3, rtRun3);
        await rtEvUndo.CurrentOptions[2].Chosen();
        Assert(rtEvUndo.IsFinished && !rtP3.Deck.Cards.Contains(undoTarget),
            "ThingsRoadNotTaken UNDO_LATEST removes latest gained card");

        // 3. #3 ThingsPhilosopherStoneEvent (STRICTLY 2 options!) + ThingsPhilosopherStoneCard
        RunState psOg = SetupCustomActRun("unique-ps-og", ModelDb.Act<Overgrowth>().ToMutable());
        Assert(!ModelDb.Event<ThingsPhilosopherStoneEvent>().IsAllowed(psOg),
            "ThingsPhilosopherStoneEvent disallowed in Overgrowth");
        RunState psRun = SetupCustomActRun("unique-ps-take", ModelDb.Act<Hive>().ToMutable());
        Player psP = psRun.Players[0];
        Assert(ModelDb.Event<ThingsPhilosopherStoneEvent>().IsAllowed(psRun),
            "ThingsPhilosopherStoneEvent allowed in Hive");
        var psEv1 = BeginEventForPlayer<ThingsPhilosopherStoneEvent>(psP, psRun);
        Assert(psEv1.CurrentOptions.Count == 2,
            $"ThingsPhilosopherStoneEvent has STRICTLY 2 options (got {psEv1.CurrentOptions.Count})");
        Assert(psEv1.CurrentOptions[1].IsLocked,
            "ThingsPhilosopherStoneEvent Option 2 locked without removable Curse");
        await psEv1.CurrentOptions[0].Chosen();
        Assert(psEv1.IsFinished && psP.Deck.Cards.OfType<ThingsPhilosopherStoneCard>().Any(),
            "ThingsPhilosopherStoneEvent TAKE_STONE adds ThingsPhilosopherStoneCard to Deck");

        // Verify Turn 2 / Turn 4 in-combat upgrade & Exhaust stop!
        var (psCombat, _, _) = StartSimpleCombat(psRun);
        ThingsPhilosopherStoneCard stoneInCombat = PileType.Draw.GetPile(psP).Cards
            .Concat(PileType.Hand.GetPile(psP).Cards)
            .Concat(PileType.Discard.GetPile(psP).Cards)
            .OfType<ThingsPhilosopherStoneCard>()
            .First();
        Assert(stoneInCombat.MaxUpgradeLevel == 0 && stoneInCombat.Keywords.Contains(CardKeyword.Unplayable),
            "ThingsPhilosopherStoneCard is Unplayable with MaxUpgradeLevel == 0");
        int CountUpgraded() => PileType.Draw.GetPile(psP).Cards
            .Concat(PileType.Hand.GetPile(psP).Cards)
            .Concat(PileType.Discard.GetPile(psP).Cards)
            .Count(c => c.IsUpgraded);
        int upg0 = CountUpgraded();
        SetTurnNumber(psCombat, psP, 1);
        await stoneInCombat.AfterPlayerTurnStart(new ThrowingPlayerChoiceContext(), psP);
        Assert(CountUpgraded() == upg0, "ThingsPhilosopherStoneCard does NOT upgrade on Turn 1");
        SetTurnNumber(psCombat, psP, 2);
        await stoneInCombat.AfterPlayerTurnStart(new ThrowingPlayerChoiceContext(), psP);
        Assert(CountUpgraded() == upg0 + 1, "ThingsPhilosopherStoneCard upgrades 1 random card on Turn 2");
        await stoneInCombat.AfterPlayerTurnStart(new ThrowingPlayerChoiceContext(), psP);
        Assert(CountUpgraded() == upg0 + 1, "ThingsPhilosopherStoneCard does NOT double-trigger on Turn 2");
        SetTurnNumber(psCombat, psP, 3);
        await stoneInCombat.AfterPlayerTurnStart(new ThrowingPlayerChoiceContext(), psP);
        Assert(CountUpgraded() == upg0 + 1, "ThingsPhilosopherStoneCard does NOT upgrade on Turn 3");
        SetTurnNumber(psCombat, psP, 4);
        await stoneInCombat.AfterPlayerTurnStart(new ThrowingPlayerChoiceContext(), psP);
        Assert(CountUpgraded() == upg0 + 2, "ThingsPhilosopherStoneCard upgrades 2nd random card on Turn 4");
        // Exhausting the card stops further upgrades!
        await CardPileCmd.Add(stoneInCombat, PileType.Exhaust, skipVisuals: true);
        SetTurnNumber(psCombat, psP, 6);
        await stoneInCombat.AfterPlayerTurnStart(new ThrowingPlayerChoiceContext(), psP);
        Assert(CountUpgraded() == upg0 + 2, "ThingsPhilosopherStoneCard stops upgrading once Exhausted");
        ClearSyntheticCombat();

        // Option 2: Devour Curse & -7 Max HP
        RunState psRun2 = SetupCustomActRun("unique-ps-devour", ModelDb.Act<Hive>().ToMutable());
        Player psP2 = psRun2.Players[0];
        await CardPileCmd.AddCurseToDeck<Injury>(psP2);
        int maxHpBeforePs = psP2.Creature.MaxHp;
        var psEv2 = BeginEventForPlayer<ThingsPhilosopherStoneEvent>(psP2, psRun2);
        Assert(psEv2.CurrentOptions.Count == 2 && !psEv2.CurrentOptions[1].IsLocked,
            "ThingsPhilosopherStoneEvent Option 2 unlocks when holding removable Curse");
        using (ProbeRuntimeApi.UseSelector(new ProbeCardSelector(targetPredicate: c => c is Injury)))
            await psEv2.CurrentOptions[1].Chosen();
        Assert(psEv2.IsFinished && !psP2.Deck.Cards.Any(c => c is Injury)
            && psP2.Creature.MaxHp == maxHpBeforePs - ThingsPhilosopherStoneEvent.CurseDevourMaxHpLoss,
            $"ThingsPhilosopherStoneEvent DEVOUR_CURSE removes Injury and loses 7 Max HP ({maxHpBeforePs} -> {psP2.Creature.MaxHp})");

        // 4. #6 ThingsGildedScarabEvent + ThingsGildedScarab + ThingsGildedScarabEncounter
        Assert(!ModelDb.Event<ThingsGildedScarabEvent>().IsAllowed(psOg),
            "ThingsGildedScarabEvent disallowed in Overgrowth");
        RunState gsSweepRun = SetupCustomActRun("unique-gs-sweep", ModelDb.Act<Hive>().ToMutable());
        Player gsSweepP = gsSweepRun.Players[0];
        int gsGoldBefore = gsSweepP.Gold;
        var gsSweepEv = BeginEventForPlayer<ThingsGildedScarabEvent>(gsSweepP, gsSweepRun);
        Assert(gsSweepEv.IsShared && gsSweepEv.CurrentOptions.Count == 2,
            "ThingsGildedScarabEvent is shared with 2 options");
        await gsSweepEv.CurrentOptions[1].Chosen();
        Assert(gsSweepEv.IsFinished && gsSweepP.Gold == gsGoldBefore + ThingsGildedScarabEvent.SweepDustGold,
            "ThingsGildedScarabEvent SWEEP_DUST awards 50g");

        // Monster & Encounter contract (1P = 500 HP, 2P = 1000 HP, zero attack intents, SaveCustomState)
        RunState gs2pRun = SetupCustomActRun("unique-gs-2p", ModelDb.Act<Hive>().ToMutable(), playerCount: 2);
        var gsEnc2p = (ThingsGildedScarabEncounter)ModelDb.Encounter<ThingsGildedScarabEncounter>().ToMutable();
        Assert(!gsEnc2p.ShouldGiveRewards, "ThingsGildedScarabEncounter.ShouldGiveRewards == false");
        CombatRoom gsRoom2p = new(gsEnc2p, gs2pRun);
        CombatState gsCombat2p = gsRoom2p.CombatState;
        foreach (Player p in gs2pRun.Players)
        {
            p.ResetCombatState();
            gsCombat2p.AddPlayer(p);
            p.PopulateCombatState(gs2pRun.Rng.Shuffle, gsCombat2p);
        }
        gsEnc2p.GenerateMonstersWithSlots(gs2pRun);
        var (scarabMonster, scarabSlot) = gsEnc2p.MonstersWithSlots[0];
        Creature scarabCreature = gsCombat2p.CreateCreature(scarabMonster, CombatSide.Enemy, scarabSlot);
        gsCombat2p.AddCreature(scarabCreature);
        scarabMonster.SetUpForCombat();
        await scarabMonster.AfterAddedToRoom();
        Assert(scarabCreature.MaxHp == 1000 && scarabCreature.CurrentHp == 1000,
            $"ThingsGildedScarab 2P exact HP = 1000 (got {scarabCreature.MaxHp})");
        scarabMonster.RollMove([]);
        Assert(scarabMonster.NextMove.Id == ThingsGildedScarab.DigPrepMoveId
            && scarabMonster.NextMove.Intents.All(i => i is not AttackIntent),
            $"ThingsGildedScarab Turn 1 move is non-attack DIG_PREP (got {scarabMonster.NextMove.Id})");
        scarabMonster.MoveStateMachine!.OnMovePerformed(scarabMonster.NextMove);
        scarabMonster.RollMove([]);
        Assert(scarabMonster.NextMove.Id == ThingsGildedScarab.ShakeGoldMoveId,
            $"ThingsGildedScarab Turn 2 move is SHAKE_GOLD (got {scarabMonster.NextMove.Id})");
        scarabMonster.MoveStateMachine!.OnMovePerformed(scarabMonster.NextMove);
        scarabMonster.RollMove([]);
        Assert(scarabMonster.NextMove.Id == ThingsGildedScarab.BurrowEscapeMoveId
            && scarabMonster.NextMove.Intents.Any(i => i is EscapeIntent),
            $"ThingsGildedScarab Turn 3 move is BURROW_ESCAPE with EscapeIntent (got {scarabMonster.NextMove.Id})");

        gsEnc2p.RecordProgress(245, wasKilled: false, escaped: true);
        var savedState = gsEnc2p.SaveCustomState();
        var loadedEnc = (ThingsGildedScarabEncounter)ModelDb.Encounter<ThingsGildedScarabEncounter>().ToMutable();
        loadedEnc.LoadCustomState(savedState);
        Assert(loadedEnc.TotalDamageDealt == 245 && !loadedEnc.WasKilled && loadedEnc.Escaped && loadedEnc.ParticipantCount == 2,
            "ThingsGildedScarabEncounter SaveCustomState/LoadCustomState round-trips accurately");

        // Resume reward tiers (1P: <50, 50..119, >=120, early kill; 2P scaling)
        Assert(ThingsGildedScarabEvent.EvaluateTier(49, false, 1) == 1
            && ThingsGildedScarabEvent.EvaluateTier(50, false, 1) == 2
            && ThingsGildedScarabEvent.EvaluateTier(119, false, 1) == 2
            && ThingsGildedScarabEvent.EvaluateTier(120, false, 1) == 3
            && ThingsGildedScarabEvent.EvaluateTier(10, true, 1) == 3
            && ThingsGildedScarabEvent.EvaluateTier(99, false, 2) == 1
            && ThingsGildedScarabEvent.EvaluateTier(100, false, 2) == 2
            && ThingsGildedScarabEvent.EvaluateTier(240, false, 2) == 3,
            "ThingsGildedScarabEvent damage tier boundaries verified for 1P and 2P");

        foreach (var (dmg, killed, expectedTier, expectedGold) in new[]
        {
            (30, false, 1, ThingsGildedScarabEvent.Tier1Gold),
            (85, false, 2, ThingsGildedScarabEvent.Tier2Gold),
            (140, false, 3, ThingsGildedScarabEvent.Tier3Gold),
            (500, true, 3, ThingsGildedScarabEvent.Tier3Gold),
        })
        {
            RunState tRun = SetupCustomActRun($"unique-gs-t{expectedTier}-{killed}", ModelDb.Act<Hive>().ToMutable());
            Player tP = tRun.Players[0];
            int g0 = tP.Gold;
            int rel0 = tP.Relics.Count;
            int pot0 = tP.Potions.Count();
            var tEv = BeginEventForPlayer<ThingsGildedScarabEvent>(tP, tRun);
            var tEnc = (ThingsGildedScarabEncounter)ModelDb.Encounter<ThingsGildedScarabEncounter>().ToMutable();
            tEnc.RecordProgress(dmg, killed, escaped: !killed);
            CombatRoom tRoom = new(tEnc, tRun);
            await tEv.Resume(tRoom);
            Assert(tEv.IsFinished && tEv.ResolvedTier == expectedTier,
                $"ThingsGildedScarabEvent Resume(dmg={dmg}, killed={killed}) resolves Tier {expectedTier}");
            Assert(tP.Gold >= g0 + expectedGold,
                $"ThingsGildedScarabEvent Tier {expectedTier} grants at least {expectedGold}g");
            if (expectedTier == 2)
                Assert(tP.Potions.Count() == pot0 + 1 || tP.Gold == g0 + expectedGold + ThingsGildedScarabEvent.Tier2PotionFallbackGold,
                    "ThingsGildedScarabEvent Tier 2 grants 1 random Potion (or fallback Gold)");
            if (expectedTier == 3)
                Assert(tP.Relics.Count == rel0 + 1 || tP.Gold == g0 + expectedGold + ThingsGildedScarabEvent.Tier3RelicFallbackGold,
                    "ThingsGildedScarabEvent Tier 3 grants 1 Rare Relic (or fallback Gold)");
        }

        // 5. #7 ThingsLingeringAlembic + ThingsLingeringStopper (Self BlockPotion + Enemy FirePotion + Option 2 random Potion)
        Assert(!ModelDb.Event<ThingsLingeringAlembic>().IsAllowed(psOg),
            "ThingsLingeringAlembic disallowed in Overgrowth");
        RunState laGlory = SetupCustomActRun("unique-la-glory", ModelDb.Act<Glory>().ToMutable());
        Assert(ModelDb.Event<ThingsLingeringAlembic>().IsAllowed(laGlory),
            "ThingsLingeringAlembic allowed in Glory");
        var laEmptyEv = BeginEventForPlayer<ThingsLingeringAlembic>(laGlory.Players[0], laGlory);
        Assert(laEmptyEv.CurrentOptions[0].IsLocked, "ThingsLingeringAlembic Option 1 locked with empty belt");
        // Option 2: random 1 potion
        int laPotBefore = laGlory.Players[0].Potions.Count();
        await laEmptyEv.CurrentOptions[1].Chosen();
        Assert(laEmptyEv.IsFinished && laGlory.Players[0].Potions.Count() == laPotBefore + 1,
            "ThingsLingeringAlembic Option 2 (COLLECT_POTION) grants 1 random potion");

        // Option 3: heal 16 HP
        RunState laHealRun = SetupCustomActRun("unique-la-heal", ModelDb.Act<Hive>().ToMutable());
        Player laHealP = laHealRun.Players[0];
        laHealP.Creature.SetCurrentHpInternal(Math.Max(1, laHealP.Creature.MaxHp - 25));
        int hpBeforeLa = laHealP.Creature.CurrentHp;
        var laHealEv = BeginEventForPlayer<ThingsLingeringAlembic>(laHealP, laHealRun);
        await laHealEv.CurrentOptions[2].Chosen();
        Assert(laHealEv.IsFinished && laHealP.Creature.CurrentHp == hpBeforeLa + ThingsLingeringAlembic.CondensateHeal,
            "ThingsLingeringAlembic Option 3 heals 16 HP");

        // Option 1: Automatic potion (FairyInABottle) is NOT distillable
        RunState laAutoRun = SetupCustomActRun("unique-la-auto", ModelDb.Act<Hive>().ToMutable());
        await PotionCmd.TryToProcure<FairyInABottle>(laAutoRun.Players[0]);
        var laAutoEv = BeginEventForPlayer<ThingsLingeringAlembic>(laAutoRun.Players[0], laAutoRun);
        Assert(laAutoEv.CurrentOptions[0].IsLocked,
            "ThingsLingeringAlembic rejects Automatic potion (FairyInABottle)");

        // Option 1 with BlockPotion (Self-target) across 3 combats + 4th spent combat
        RunState laBlockRun = SetupCustomActRun("unique-la-block", ModelDb.Act<Hive>().ToMutable());
        Player laBlockP = laBlockRun.Players[0];
        await PotionCmd.TryToProcure<BlockPotion>(laBlockP);
        var laBlockEv = BeginEventForPlayer<ThingsLingeringAlembic>(laBlockP, laBlockRun);
        Assert(!laBlockEv.CurrentOptions[0].IsLocked && laBlockEv.DistillTarget is BlockPotion,
            "ThingsLingeringAlembic unlocks with BlockPotion");
        await laBlockEv.CurrentOptions[0].Chosen();
        ThingsLingeringStopper? blockStopper = laBlockP.Relics.OfType<ThingsLingeringStopper>().FirstOrDefault();
        Assert(laBlockEv.IsFinished && !laBlockP.Potions.Any() && blockStopper != null && blockStopper.RemainingCombats == 3,
            "ThingsLingeringAlembic discards BlockPotion and grants ThingsLingeringStopper (3 charges)");
        var stopperSer = (ThingsLingeringStopper)RelicModel.FromSerializable(blockStopper!.ToSerializable());
        Assert(stopperSer.RemainingCombats == 3 && stopperSer.ResolveCanonicalPotion() is BlockPotion,
            "ThingsLingeringStopper preserves potion & counter across save/load");
        // Active stopper locks Option 1 on revisit
        await PotionCmd.TryToProcure<FirePotion>(laBlockP);
        var laRevisitEv = BeginEventForPlayer<ThingsLingeringAlembic>(laBlockP, laBlockRun);
        Assert(laRevisitEv.CurrentOptions[0].IsLocked,
            "ThingsLingeringAlembic locks Option 1 while an active ThingsLingeringStopper is held");
        for (int c = 1; c <= 3; c++)
        {
            var (_, cRoom, _) = StartSimpleCombat(laBlockRun);
            int beltBefore = laBlockP.Potions.Count();
            int blockBefore = laBlockP.Creature.Block;
            await blockStopper.AfterPlayerTurnStart(new ThrowingPlayerChoiceContext(), laBlockP);
            Assert(laBlockP.Creature.Block > blockBefore && laBlockP.Potions.Count() == beltBefore
                && blockStopper.RemainingCombats == 3 - c,
                $"ThingsLingeringStopper combat {c}/3 grants Block without removing real belt potions ({blockBefore} -> {laBlockP.Creature.Block})");
            await blockStopper.AfterCombatEnd(cRoom);
        }
        Assert(blockStopper.IsUsedUp && blockStopper.Status == RelicStatus.Disabled,
            "ThingsLingeringStopper disables after 3 combats");
        var (_, cRoom4, _) = StartSimpleCombat(laBlockRun);
        int blockBefore4 = laBlockP.Creature.Block;
        await blockStopper.AfterPlayerTurnStart(new ThrowingPlayerChoiceContext(), laBlockP);
        Assert(laBlockP.Creature.Block == blockBefore4, "Depleted ThingsLingeringStopper does NOT trigger on combat 4");
        await blockStopper.AfterCombatEnd(cRoom4);

        // Option 1 with FirePotion (AnyEnemy target)
        RunState laFireRun = SetupCustomActRun("unique-la-fire", ModelDb.Act<Glory>().ToMutable());
        Player laFireP = laFireRun.Players[0];
        await PotionCmd.TryToProcure<FirePotion>(laFireP);
        var laFireEv = BeginEventForPlayer<ThingsLingeringAlembic>(laFireP, laFireRun);
        await laFireEv.CurrentOptions[0].Chosen();
        ThingsLingeringStopper fireStopper = laFireP.Relics.OfType<ThingsLingeringStopper>().First();
        var (fCombat, _, _) = StartSimpleCombat(laFireRun);
        int totalEnemyHpBefore = fCombat.Enemies.Sum(e => e.CurrentHp);
        await fireStopper.AfterPlayerTurnStart(new ThrowingPlayerChoiceContext(), laFireP);
        Assert(fCombat.Enemies.Sum(e => e.CurrentHp) < totalEnemyHpBefore && fireStopper.RemainingCombats == 2,
            "ThingsLingeringStopper auto-targets alive enemy with FirePotion");
        ClearSyntheticCombat();

        // 6. #9 ThingsVolunteersBurden (multiplayer-only secret barrier + explicit per-player Rare Relics!)
        Assert(!ModelDb.Event<ThingsVolunteersBurden>().IsAllowed(psOg),
            "ThingsVolunteersBurden disallowed in 1P");
        RunState vbDead = SetupCustomActRun("unique-vb-dead", ModelDb.Act<Overgrowth>().ToMutable(), playerCount: 2);
        vbDead.Players[1].Creature.SetCurrentHpInternal(0);
        Assert(!ModelDb.Event<ThingsVolunteersBurden>().IsAllowed(vbDead),
            "ThingsVolunteersBurden disallowed when only 1 teammate alive");

        // Scenario A: 0 volunteers -> locked out, subsidizer refunded 0g lost, no relics
        RunState vbRun0 = SetupCustomActRun("unique-vb-none", ModelDb.Act<Overgrowth>().ToMutable(), playerCount: 3);
        Assert(ModelDb.Event<ThingsVolunteersBurden>().IsAllowed(vbRun0),
            "ThingsVolunteersBurden allowed in 3P");
        vbRun0.Players[0].Gold = 100;
        vbRun0.Players[1].Gold = 20; // < 40 -> SUBSIDIZE locked!
        vbRun0.Players[2].Gold = 100;
        var vb0_0 = BeginEventForPlayer<ThingsVolunteersBurden>(vbRun0.Players[0], vbRun0);
        var vb0_1 = (ThingsVolunteersBurden)RunManager.Instance.EventSynchronizer.GetEventForPlayer(vbRun0.Players[1])!;
        var vb0_2 = (ThingsVolunteersBurden)RunManager.Instance.EventSynchronizer.GetEventForPlayer(vbRun0.Players[2])!;
        Assert(!vb0_0.IsShared && vb0_0.CurrentOptions.Count == 3,
            "ThingsVolunteersBurden uses IsShared == false secret options");
        Assert(!vb0_0.CurrentOptions[1].IsLocked && vb0_1.CurrentOptions[1].IsLocked,
            "ThingsVolunteersBurden locks SUBSIDIZE when Gold < 40");
        // Verify concrete distinct per-player Rare Relics & identical table across all 3 peers!
        var table0 = vb0_0.GetTeamPreviewRelics();
        var table1 = vb0_1.GetTeamPreviewRelics();
        var table2 = vb0_2.GetTeamPreviewRelics();
        Assert(table0.Count == 3
            && vbRun0.Players.All(p => table0[p.NetId].Id == table1[p.NetId].Id && table0[p.NetId].Id == table2[p.NetId].Id),
            "ThingsVolunteersBurden shows identical deterministic per-player Rare Relics on all peers");
        Assert(table0.Values.Select(r => r.Id).Distinct().Count() == 3,
            "ThingsVolunteersBurden assigns 3 distinct concrete Rare Relics across 3 teammates");
        string teamRelicsStr = ((StringVar)vb0_0.DynamicVars["TeamRelics"]).StringValue;
        foreach (Player p in vbRun0.Players)
            Assert(teamRelicsStr.Contains(table0[p.NetId].Title.GetFormattedText()),
                $"ThingsVolunteersBurden TeamRelics explicitly displays {table0[p.NetId].Title.GetFormattedText()}");
        // Waiting barrier check
        int r0Before = vbRun0.Players[0].Relics.Count;
        Task t0 = vb0_0.CurrentOptions[1].Chosen(); // P0 Subsidize
        Assert(!t0.IsCompleted && !vb0_0.IsFinished && vb0_0.CurrentOptions.Count == 1 && vb0_0.CurrentOptions[0].IsLocked,
            "ThingsVolunteersBurden holds P0 on locked WAITING page until all alive players choose");
        Task t1 = vb0_1.CurrentOptions[2].Chosen(); // P1 Freeload
        Task t2 = vb0_2.CurrentOptions[2].Chosen(); // P2 Freeload
        await Task.WhenAll(t0, t1, t2);
        Assert(vb0_0.ResolvedOutcomeKey == "REVEAL_NONE_VOLUNTEERED"
            && vbRun0.Players[0].Gold == 100
            && vbRun0.Players[0].Relics.Count == r0Before,
            "ThingsVolunteersBurden 0-volunteer outcome refunds subsidy & grants no relics");

        // Scenario A2 (F2 cb9bf731): 2P both FREELOAD (both P0-first and P1-first) finish with empty CurrentOptions + IsFinished == true,
        // and in-place reload on the same IRunState aborts any stale round so fresh instances resolve cleanly without 0-button softlock.
        RunState vb2p = SetupCustomActRun("unique-vb-2p-freeload", ModelDb.Act<Overgrowth>().ToMutable(), playerCount: 2);
        var vb2pA = BeginEventForPlayer<ThingsVolunteersBurden>(vb2p.Players[0], vb2p);
        var vb2pB = (ThingsVolunteersBurden)RunManager.Instance.EventSynchronizer.GetEventForPlayer(vb2p.Players[1])!;
        int vb2pAStateChanges = 0;
        vb2pA.StateChanged += _ => vb2pAStateChanges++;
        Task vb2pTa = vb2pA.CurrentOptions[2].Chosen();
        Task vb2pTb = vb2pB.CurrentOptions[2].Chosen();
        await Task.WhenAll(vb2pTa, vb2pTb);
        Assert(vb2pA.IsFinished && vb2pB.IsFinished
            && vb2pA.ResolvedOutcomeKey == "REVEAL_NONE_VOLUNTEERED"
            && vb2pB.ResolvedOutcomeKey == "REVEAL_NONE_VOLUNTEERED"
            && vb2pA.CurrentOptions.Count == 0 && vb2pB.CurrentOptions.Count == 0
            && vb2pAStateChanges >= 2,
            "ThingsVolunteersBurden 2P all-FREELOAD emits StateChanged with IsFinished=true for Proceed button");

        // Same-IRunState reload with stale first choice must not leak old choice or leave live event with 0 buttons.
        var vbReloadStaleA = BeginEventForPlayer<ThingsVolunteersBurden>(vb2p.Players[0], vb2p);
        Task vbReloadStaleTa = vbReloadStaleA.CurrentOptions[2].Chosen();
        Assert(!vbReloadStaleTa.IsCompleted, "Precondition: stale round waiting before same-IRunState reload");
        var vbReloadFreshA = BeginEventForPlayer<ThingsVolunteersBurden>(vb2p.Players[0], vb2p);
        var vbReloadFreshB = (ThingsVolunteersBurden)RunManager.Instance.EventSynchronizer.GetEventForPlayer(vb2p.Players[1])!;
        await vbReloadStaleTa;
        Task vbReloadFreshTb = vbReloadFreshB.CurrentOptions[2].Chosen();
        Assert(!vbReloadFreshTb.IsCompleted, "Fresh round after reload must wait for both players instead of inheriting stale choice");
        Task vbReloadFreshTa = vbReloadFreshA.CurrentOptions[2].Chosen();
        await Task.WhenAll(vbReloadFreshTa, vbReloadFreshTb);
        Assert(vbReloadFreshA.IsFinished && vbReloadFreshB.IsFinished
            && vbReloadFreshA.ResolvedOutcomeKey == "REVEAL_NONE_VOLUNTEERED",
            "Fresh 2P all-FREELOAD after same-IRunState reload finishes cleanly");

        // Live abort (without teardown) must restore the 3 initial options instead of leaving 0 buttons.
        var vbAbortA = BeginEventForPlayer<ThingsVolunteersBurden>(vb2p.Players[0], vb2p);
        Task vbAbortTa = vbAbortA.CurrentOptions[2].Chosen();
        typeof(ThingsVolunteersBurden)
            .GetMethod("OnRunCleanUp", BindingFlags.Static | BindingFlags.NonPublic)!
            .Invoke(null, [RunManager.Instance]);
        await vbAbortTa;
        Assert(!vbAbortA.IsFinished && vbAbortA.CurrentOptions.Count == 3,
            $"Aborted live ThingsVolunteersBurden must restore 3 initial options (got finished={vbAbortA.IsFinished}, opts={vbAbortA.CurrentOptions.Count})");

        // Scenario B: 1 volunteer (P0) + 1 subsidizer (P1) + 1 freeloader (P2)
        RunState vbRun1 = SetupCustomActRun("unique-vb-one", ModelDb.Act<Hive>().ToMutable(), playerCount: 3);
        vbRun1.Players[0].Gold = 100;
        vbRun1.Players[1].Gold = 100;
        vbRun1.Players[2].Gold = 100;
        int p0MaxHp = vbRun1.Players[0].Creature.MaxHp;
        var vb1_0 = BeginEventForPlayer<ThingsVolunteersBurden>(vbRun1.Players[0], vbRun1);
        var vb1_1 = (ThingsVolunteersBurden)RunManager.Instance.EventSynchronizer.GetEventForPlayer(vbRun1.Players[1])!;
        var vb1_2 = (ThingsVolunteersBurden)RunManager.Instance.EventSynchronizer.GetEventForPlayer(vbRun1.Players[2])!;
        ModelId want0 = vb1_0.MyRelicPreview!.Id;
        ModelId want1 = vb1_1.MyRelicPreview!.Id;
        ModelId want2 = vb1_2.MyRelicPreview!.Id;
        await Task.WhenAll(
            vb1_0.CurrentOptions[0].Chosen(), // Volunteer
            vb1_1.CurrentOptions[1].Chosen(), // Subsidize
            vb1_2.CurrentOptions[2].Chosen()); // Freeload
        Assert(vb1_0.ResolvedOutcomeKey == "REVEAL_HERO"
            && vbRun1.Players[0].Creature.MaxHp <= p0MaxHp - ThingsVolunteersBurden.HeroMaxHpLoss + 30
            && vbRun1.Players[0].Deck.Cards.Any(c => c is Regret)
            && vbRun1.Players[0].Deck.Cards.Any(c => c is Clumsy)
            && vbRun1.Players[0].Gold >= 100 + ThingsVolunteersBurden.HeroBaseGold + ThingsVolunteersBurden.SubsidyAmount
            && vbRun1.Players[0].Relics.Any(r => r.Id == want0),
            $"ThingsVolunteersBurden lone hero loses 10 Max HP, adds Regret+Clumsy, gains 190g+, gets {want0} (gold={vbRun1.Players[0].Gold}, maxHp={vbRun1.Players[0].Creature.MaxHp}/{p0MaxHp})");
        Assert(vb1_1.ResolvedOutcomeKey == "REVEAL_SUBSIDIZER_WIN"
            && vbRun1.Players[1].Relics.Any(r => r.Id == want1)
            && (vbRun1.Players[1].Gold == 100 - ThingsVolunteersBurden.SubsidyAmount || want1.Entry == "OLD_COIN"),
            $"ThingsVolunteersBurden subsidizer pays 40g and gets {want1} (gold={vbRun1.Players[1].Gold})");
        Assert(vb1_2.ResolvedOutcomeKey == "REVEAL_FREELOADER_WIN"
            && vbRun1.Players[2].Relics.Any(r => r.Id == want2)
            && vbRun1.Players[2].Gold >= 100,
            $"ThingsVolunteersBurden freeloader pays 0g and gets {want2} (gold={vbRun1.Players[2].Gold}, hasRelic={vbRun1.Players[2].Relics.Any(r => r.Id == want2)}, key={vb1_2.ResolvedOutcomeKey})");
        GD.Print($"[Probe] VolunteersBurden Scenario B relics: P0={want0.Entry}(g={vbRun1.Players[0].Gold}), P1={want1.Entry}(g={vbRun1.Players[1].Gold}), P2={want2.Entry}(g={vbRun1.Players[2].Gold})");

        // Scenario C: 2 volunteers (P0 & P1) + 1 subsidizer (P2) -> strictly 1 hero cursed, 1 volunteer spared!
        RunState vbRun2 = SetupCustomActRun("unique-vb-two", ModelDb.Act<Glory>().ToMutable(), playerCount: 3);
        int m0 = vbRun2.Players[0].Creature.MaxHp;
        int m1 = vbRun2.Players[1].Creature.MaxHp;
        vbRun2.Players[2].Gold = 100;
        var vb2_0 = BeginEventForPlayer<ThingsVolunteersBurden>(vbRun2.Players[0], vbRun2);
        var vb2_1 = (ThingsVolunteersBurden)RunManager.Instance.EventSynchronizer.GetEventForPlayer(vbRun2.Players[1])!;
        var vb2_2 = (ThingsVolunteersBurden)RunManager.Instance.EventSynchronizer.GetEventForPlayer(vbRun2.Players[2])!;
        await Task.WhenAll(
            vb2_0.CurrentOptions[0].Chosen(),
            vb2_1.CurrentOptions[0].Chosen(),
            vb2_2.CurrentOptions[1].Chosen());
        int heroCount = (vb2_0.ResolvedOutcomeKey == "REVEAL_HERO" ? 1 : 0) + (vb2_1.ResolvedOutcomeKey == "REVEAL_HERO" ? 1 : 0);
        int sparedCount = (vb2_0.ResolvedOutcomeKey == "REVEAL_SPARED_VOLUNTEER" ? 1 : 0) + (vb2_1.ResolvedOutcomeKey == "REVEAL_SPARED_VOLUNTEER" ? 1 : 0);
        Assert(heroCount == 1 && sparedCount == 1,
            "ThingsVolunteersBurden with 2 volunteers curses strictly 1 hero and spares the other");
        int sparedIdx = vb2_0.ResolvedOutcomeKey == "REVEAL_SPARED_VOLUNTEER" ? 0 : 1;
        int sparedOrigMaxHp = sparedIdx == 0 ? m0 : m1;
        Assert(vbRun2.Players[sparedIdx].Creature.MaxHp == sparedOrigMaxHp
            && !vbRun2.Players[sparedIdx].Deck.Cards.Any(c => c is Regret or Clumsy),
            "ThingsVolunteersBurden spared volunteer suffers 0 Max HP loss and 0 curses");
    }

    private static void ClearSyntheticCombat()
    {
        CombatManager manager = CombatManager.Instance;
        typeof(CombatManager).GetField("_state", BindingFlags.NonPublic | BindingFlags.Instance)?.SetValue(manager, null);
        typeof(CombatManager).GetField("<IsInProgress>k__BackingField", BindingFlags.NonPublic | BindingFlags.Instance)?.SetValue(manager, false);
        typeof(CombatManager).GetField("_turnState", BindingFlags.NonPublic | BindingFlags.Instance)?.SetValue(manager, null);
    }

    private async Task RenderBatch2EventsAndRelicsAsync()
    {
        string? output = System.Environment.GetEnvironmentVariable("THINGS_PROBE_OUTPUT");
        if (string.IsNullOrWhiteSpace(output))
            return;
        Directory.CreateDirectory(output);

        var eventView = new SubViewport
        {
            Size = new Vector2I(1920, 1080),
            Disable3D = true,
            RenderTargetUpdateMode = SubViewport.UpdateMode.Always,
        };
        AddChild(eventView);
        GetTree().Root.Size = eventView.Size;

        async Task CaptureEventScreen(
            string key,
            string lang,
            int expectedOpts,
            Func<Player, RunState, Task<(EventModel Model, Texture2D? OverridePortrait)>> setup)
        {
            SaveManager.Instance.SettingsSave.Language = lang;
            LocManager.Initialize();
            RunState run = SetupTestRun($"render-batch2-{key}-{lang}");
            Player p = run.Players[0];
            p.Gold = 180;
            var (model, overridePortrait) = await setup(p, run);

            var world = new Control { Size = eventView.Size };
            eventView.AddChild(world);
            world.AddChild(new ColorRect { Size = eventView.Size, Color = Colors.Black });
            NEventLayout layout = GD.Load<PackedScene>(NEventLayout.defaultScenePath).Instantiate<NEventLayout>();
            world.AddChild(layout);
            layout.SetEvent(model);
            if (overridePortrait != null)
                layout.SetPortrait(overridePortrait);
            layout.SetTitle(model.Title.GetFormattedText());
            model.DynamicVars.AddTo(model.Description!);
            layout.SetDescription(model.Description!.GetFormattedText());
            layout.AddOptions(model.CurrentOptions);
            layout.OnSetupComplete();

            await ToSignal(GetTree().CreateTimer(2.4), SceneTreeTimer.SignalName.Timeout);
            await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
            await ToSignal(RenderingServer.Singleton, RenderingServer.SignalName.FramePostDraw);

            var opts = layout.OptionButtons.ToList();
            Assert(opts.Count == expectedOpts, $"Native layout renders {expectedOpts} options for {key} ({lang}), got {opts.Count}");
            var lastBtn = opts[^1];
            float bottomY = lastBtn.GlobalPosition.Y + lastBtn.Size.Y;
            Assert(bottomY <= 1048f, $"Layout {key} ({lang}) bottomY={bottomY:F1} fits in 1080p safe zone");

            using Image img = eventView.GetTexture().GetImage();
            string pngName = $"native-event-{key}-{lang}.png";
            Assert(img.SavePng(Path.Combine(output, pngName)) == Error.Ok, $"Save {pngName}");
            GD.Print($"[RenderBatch2] Saved {pngName} (opts={opts.Count}, bottomY={bottomY:F1})");

            world.QueueFree();
            await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
        }

        foreach (string lang in new[] { "zhs", "eng" })
        {
            await CaptureEventScreen("things_luggage_rack", lang, 2, async (p, run) =>
            {
                await RelicCmd.Obtain(ModelDb.Relic<Lantern>().ToMutable(), p);
                CardCmd.Upgrade(p.Deck.Cards.First(c => c.IsUpgradable));
                return (BeginEventForPlayer<ThingsLuggageRack>(p, run), null);
            });

            await CaptureEventScreen("things_after_hours_galley", lang, 2, async (p, run) =>
            {
                await PotionCmd.TryToProcure(ModelDb.Potion<FirePotion>().ToMutable(), p);
                return (BeginEventForPlayer<ThingsAfterHoursGalley>(p, run), null);
            });

            await CaptureEventScreen("things_coal_tender", lang, 2, (p, run) =>
                Task.FromResult<(EventModel, Texture2D?)>((BeginEventForPlayer<ThingsCoalTender>(p, run), null)));

            await CaptureEventScreen("things_open_sea_window", lang, 2, async (p, run) =>
            {
                await CardPileCmd.Add(run.CreateCard<PommelStrike>(p), PileType.Deck);
                await CardPileCmd.Add(run.CreateCard<ShrugItOff>(p), PileType.Deck);
                await CardPileCmd.Add(run.CreateCard<Anger>(p), PileType.Deck);
                return (BeginEventForPlayer<ThingsOpenSeaWindow>(p, run), null);
            });

            await CaptureEventScreen("things_unclaimed_freight_initial", lang, 1, (p, run) =>
                Task.FromResult<(EventModel, Texture2D?)>((BeginEventForPlayer<ThingsUnclaimedFreight>(p, run), null)));

            await CaptureEventScreen("things_unclaimed_freight_opened", lang, 2, async (p, run) =>
            {
                var ev = BeginEventForPlayer<ThingsUnclaimedFreight>(p, run);
                await ev.CurrentOptions[0].Chosen();
                Texture2D openedPortrait = ResourceLoader.Load<Texture2D>("res://images/events/things_unclaimed_freight_02.png");
                return (ev, openedPortrait);
            });

            await CaptureEventScreen("things_backward_clock", lang, 2, (p, run) =>
            {
                foreach (CardModel card in p.Deck.Cards.Where(c => c.IsUpgradable).Take(5))
                    CardCmd.Upgrade(card);
                return Task.FromResult<(EventModel, Texture2D?)>((BeginEventForPlayer<ThingsBackwardClock>(p, run), null));
            });
        }

        eventView.QueueFree();
        await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);

        // Render all 5 new event relics via native NRelic / NRelicInventoryHolder components
        SaveManager.Instance.SettingsSave.Language = "zhs";
        LocManager.Initialize();
        RunState relicRun = SetupTestRun("render-batch2-relics");
        Player rp = relicRun.Players[0];

        var relicView = new SubViewport
        {
            Size = new Vector2I(1160, 960),
            Disable3D = true,
            RenderTargetUpdateMode = SubViewport.UpdateMode.Always,
        };
        AddChild(relicView);
        GetTree().Root.Size = relicView.Size;
        var board = new Control { Size = relicView.Size };
        relicView.AddChild(board);
        board.AddChild(new ColorRect { Color = new Color("#1d232b"), Size = relicView.Size });
        var font = new SystemFont { FontNames = ["Microsoft YaHei"] };

        void LabelAt(string text, Vector2 pos, int size = 19, Color? color = null)
        {
            var label = new Label { Text = text, Position = pos };
            label.AddThemeFontOverride("font", font);
            label.AddThemeFontSizeOverride("font_size", size);
            label.AddThemeColorOverride("font_color", color ?? new Color("#eee6ce"));
            board.AddChild(label);
        }

        LabelAt("征程第二批事件遗物（5 件）· 原生 NRelic / 遗物栏组件实机渲染", new Vector2(28, 18), 24);
        LabelAt("奖励大图 (256)", new Vector2(248, 66));
        LabelAt("遗物栏 / 计数", new Vector2(452, 66));
        LabelAt("聚焦放大 (1.25×)", new Vector2(605, 66));
        LabelAt("原生灰置", new Vector2(782, 66));
        LabelAt("原版参考遗物", new Vector2(932, 66));

        static RelicModel MutableRelic(RelicModel canonical, Player owner)
        {
            RelicModel m = canonical.ToMutable();
            m.Owner = owner;
            return m;
        }

        static NRelicInventoryHolder AddRelicHolder(Control parent, RelicModel model, Vector2 position)
        {
            NRelicInventoryHolder holder = GD.Load<PackedScene>("res://scenes/relics/relic_inventory_holder.tscn")
                .Instantiate<NRelicInventoryHolder>();
            typeof(NRelicInventoryHolder).GetField("_model", BindingFlags.NonPublic | BindingFlags.Instance)!.SetValue(holder, model);
            holder.Position = position;
            parent.AddChild(holder);
            return holder;
        }

        (RelicModel Relic, RelicModel Reference, string Sub)[] rows =
        [
            (ModelDb.Relic<ThingsSilverCloche>(), ModelDb.Relic<MealTicket>(), "未打烊的餐车后厨"),
            (ModelDb.Relic<ThingsStuffedStomach>(), ModelDb.Relic<Pear>(), "未打烊的餐车后厨"),
            (ModelDb.Relic<ThingsBallastSleeper>(), ModelDb.Relic<OldCoin>(), "铅封货柜（违禁）"),
            (ModelDb.Relic<ThingsWhistleBrass>(), ModelDb.Relic<HornCleat>(), "铅封货柜（违禁）"),
            (ModelDb.Relic<ThingsOneWayTicket>(), ModelDb.Relic<DollysMirror>(), "铅封货柜（违禁）"),
        ];

        List<NRelicInventoryHolder> focusHolders = [];
        for (int i = 0; i < rows.Length; i++)
        {
            var row = rows[i];
            float y = 112 + i * 165;
            board.AddChild(new ColorRect { Position = new Vector2(20, y + 150), Size = new Vector2(1120, 1), Color = new Color("#3a424d") });
            LabelAt(row.Relic.Title.GetFormattedText(), new Vector2(28, y + 42), 22);
            LabelAt(row.Sub, new Vector2(28, y + 76), 15, new Color("#9aa6b5"));

            RelicModel bigModel = MutableRelic(row.Relic, rp);
            NRelic big = GD.Load<PackedScene>("res://scenes/relics/relic.tscn").Instantiate<NRelic>();
            big.Model = bigModel;
            typeof(NRelic).GetField("_iconSize", BindingFlags.NonPublic | BindingFlags.Instance)!.SetValue(big, NRelic.IconSize.Large);
            big.Position = new Vector2(246, y);
            big.Size = new Vector2(140, 140);
            board.AddChild(big);

            NRelicInventoryHolder normal = AddRelicHolder(board, MutableRelic(row.Relic, rp), new Vector2(474, y + 36));
            Assert(normal.Relic.Icon.Texture.GetSize() == new Vector2I(85, 85) && normal.Relic.Outline.Visible,
                row.Relic.Id.Entry + " native small icon & outline");

            NRelicInventoryHolder focus = AddRelicHolder(board, MutableRelic(row.Relic, rp), new Vector2(640, y + 36));
            typeof(NRelicInventoryHolder).GetMethod("OnFocus", BindingFlags.NonPublic | BindingFlags.Instance)!.Invoke(focus, null);
            focusHolders.Add(focus);

            RelicModel disabledModel = MutableRelic(row.Relic, rp);
            AddRelicHolder(board, disabledModel, new Vector2(788, y + 36));
            disabledModel.Status = RelicStatus.Disabled;

            AddRelicHolder(board, MutableRelic(row.Reference, rp), new Vector2(952, y + 36));
        }

        await ToSignal(GetTree().CreateTimer(0.35), SceneTreeTimer.SignalName.Timeout);
        await ToSignal(RenderingServer.Singleton, RenderingServer.SignalName.FramePostDraw);
        using (Image relicImg = relicView.GetTexture().GetImage())
            Assert(relicImg.SavePng(Path.Combine(output, "native-batch2-relics.png")) == Error.Ok, "Save native-batch2-relics.png");
        GD.Print("[RenderBatch2] Saved native-batch2-relics.png");

        relicView.QueueFree();
        await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
    }

    private static string FormatStsBbCode(string raw)
    {
        return raw
            .Replace("[gold]", "[color=#f2cf66]")
            .Replace("[/gold]", "[/color]")
            .Replace("[blue]", "[color=#6ec8ff]")
            .Replace("[/blue]", "[/color]")
            .Replace("[green]", "[color=#7be08a]")
            .Replace("[/green]", "[/color]")
            .Replace("[red]", "[color=#ff7070]")
            .Replace("[/red]", "[/color]")
            .Replace("[orange]", "[color=#ffa952]")
            .Replace("[/orange]", "[/color]")
            .Replace("[jitter]", string.Empty)
            .Replace("[/jitter]", string.Empty)
            .Replace("[sine]", string.Empty)
            .Replace("[/sine]", string.Empty);
    }

    private static NCard CreateNativeCardForRender(CardModel card)
    {
        try
        {
            NCard.InitPool();
        }
        catch (InvalidOperationException)
        {
            // Pool already initialized.
        }

        bool prevTestMode = TestMode.IsOn;
        TestMode.IsOn = false;
        try
        {
            NCard? created = NCard.Create(card);
            Assert(created != null, $"NCard.Create returned non-null for {card.Id.Entry}");
            return created!;
        }
        finally
        {
            TestMode.IsOn = prevTestMode;
        }
    }

    private async Task RenderQuestSeriesAsync()
    {
        string? output = System.Environment.GetEnvironmentVariable("THINGS_PROBE_OUTPUT");
        if (string.IsNullOrWhiteSpace(output))
            return;
        Directory.CreateDirectory(output);

        Type? atlasLoaderType = typeof(ModelDb).Assembly.GetType("MegaCrit.Sts2.Core.Assets.AtlasResourceLoader");
        ResourceFormatLoader? atlasLoader = atlasLoaderType == null
            ? null
            : (ResourceFormatLoader)Activator.CreateInstance(atlasLoaderType)!;
        if (atlasLoader != null)
            ResourceLoader.AddResourceFormatLoader(atlasLoader, atFront: false);

        var uiFont = new SystemFont { FontNames = ["Microsoft YaHei"] };

        Label AddLabel(Control parent, string text, Vector2 pos, int size = 19, Color? color = null,
            Vector2? boxSize = null, HorizontalAlignment hAlign = HorizontalAlignment.Left)
        {
            var label = new Label
            {
                Text = text,
                Position = pos,
                HorizontalAlignment = hAlign,
                AutowrapMode = boxSize.HasValue ? TextServer.AutowrapMode.WordSmart : TextServer.AutowrapMode.Off,
            };
            if (boxSize.HasValue)
                label.Size = boxSize.Value;
            label.AddThemeFontOverride("font", uiFont);
            label.AddThemeFontSizeOverride("font_size", size);
            label.AddThemeColorOverride("font_color", color ?? new Color("#eee6ce"));
            parent.AddChild(label);
            return label;
        }

        RichTextLabel AddRichText(Control parent, string stsText, Vector2 pos, Vector2 size, int fontSize = 18,
            Color? defaultColor = null, bool centered = false)
        {
            string bbcode = FormatStsBbCode(stsText);
            if (centered)
                bbcode = $"[center]{bbcode}[/center]";
            var rtl = new RichTextLabel
            {
                BbcodeEnabled = true,
                ScrollActive = false,
                FitContent = false,
                Position = pos,
                Size = size,
                Text = bbcode,
            };
            rtl.AddThemeFontOverride("normal_font", uiFont);
            rtl.AddThemeFontSizeOverride("normal_font_size", fontSize);
            rtl.AddThemeColorOverride("default_color", defaultColor ?? new Color("#e6dfd0"));
            parent.AddChild(rtl);
            return rtl;
        }

        void AddBorderedCard(Control parent, Vector2 pos, Vector2 size, Color fill, Color border, float borderPx = 2f)
        {
            parent.AddChild(new ColorRect { Position = pos, Size = size, Color = border });
            parent.AddChild(new ColorRect
            {
                Position = pos + new Vector2(borderPx, borderPx),
                Size = size - new Vector2(borderPx * 2f, borderPx * 2f),
                Color = fill,
            });
        }

        static RelicModel MutableRelic(RelicModel canonical, Player owner)
        {
            RelicModel m = canonical.ToMutable();
            m.Owner = owner;
            return m;
        }

        static NRelic AddLargeRelic(Control parent, RelicModel model, Vector2 pos, float size = 140f)
        {
            NRelic relicNode = GD.Load<PackedScene>("res://scenes/relics/relic.tscn").Instantiate<NRelic>();
            relicNode.Model = model;
            typeof(NRelic).GetField("_iconSize", BindingFlags.NonPublic | BindingFlags.Instance)!
                .SetValue(relicNode, NRelic.IconSize.Large);
            relicNode.Position = pos;
            relicNode.Size = new Vector2(size, size);
            parent.AddChild(relicNode);
            return relicNode;
        }

        static NRelicInventoryHolder AddRelicHolder(Control parent, RelicModel model, Vector2 position)
        {
            NRelicInventoryHolder holder = GD.Load<PackedScene>("res://scenes/relics/relic_inventory_holder.tscn")
                .Instantiate<NRelicInventoryHolder>();
            typeof(NRelicInventoryHolder).GetField("_model", BindingFlags.NonPublic | BindingFlags.Instance)!
                .SetValue(holder, model);
            holder.Position = position;
            parent.AddChild(holder);
            return holder;
        }

        try
        {
            // =========================================================================
            // 1. 10 Native 1920x1080 NEventLayout Event Screens (5 events x zhs & eng)
            // =========================================================================
            var eventView = new SubViewport
            {
                Size = new Vector2I(1920, 1080),
                Disable3D = true,
                RenderTargetUpdateMode = SubViewport.UpdateMode.Always,
            };
            AddChild(eventView);
            GetTree().Root.Size = eventView.Size;

            async Task CaptureQuestEventScreen(
                string key,
                string lang,
                int expectedOpts,
                bool useJourneyAct,
                Func<Player, RunState, EventModel> setup)
            {
                SaveManager.Instance.SettingsSave.Language = lang;
                LocManager.Initialize();
                RunState run = useJourneyAct
                    ? SetupJourneyActRun($"render-quest-{key}-{lang}").Run
                    : SetupTestRun($"render-quest-{key}-{lang}", withAct3Map: true);
                Player p = run.Players[0];
                p.Gold = 180;
                EventModel model = setup(p, run);

                var world = new Control { Size = eventView.Size };
                eventView.AddChild(world);
                world.AddChild(new ColorRect { Size = eventView.Size, Color = Colors.Black });
                NEventLayout layout = GD.Load<PackedScene>(NEventLayout.defaultScenePath).Instantiate<NEventLayout>();
                world.AddChild(layout);
                layout.SetEvent(model);
                if (model.Node == null)
                    model.SetNode(layout);
                model.OnRoomEnter();
                layout.SetTitle(model.Title.GetFormattedText());
                model.DynamicVars.AddTo(model.Description!);
                layout.SetDescription(model.Description!.GetFormattedText());
                layout.AddOptions(model.CurrentOptions);
                layout.OnSetupComplete();

                await ToSignal(GetTree().CreateTimer(2.4), SceneTreeTimer.SignalName.Timeout);
                await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
                await ToSignal(RenderingServer.Singleton, RenderingServer.SignalName.FramePostDraw);

                var opts = layout.OptionButtons.ToList();
                Assert(opts.Count == expectedOpts,
                    $"Quest event layout renders {expectedOpts} options for {key} ({lang}), got {opts.Count}");
                var lastBtn = opts[^1];
                float bottomY = lastBtn.GlobalPosition.Y + lastBtn.Size.Y;
                Assert(bottomY <= 1048f, $"Quest event layout {key} ({lang}) bottomY={bottomY:F1} fits in 1080p safe zone");

                using Image img = eventView.GetTexture().GetImage();
                string pngName = $"quest-event-{key}-{lang}.png";
                Assert(img.SavePng(Path.Combine(output, pngName)) == Error.Ok, $"Save {pngName}");
                GD.Print($"[RenderQuestSeries] Saved {pngName} (opts={opts.Count}, bottomY={bottomY:F1})");

                world.QueueFree();
                await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
            }

            foreach (string lang in new[] { "zhs", "eng" })
            {
                await CaptureQuestEventScreen("things_bounty_poster", lang, 2, false,
                    (p, run) => BeginEventForPlayer<ThingsBountyPoster>(p, run));
                await CaptureQuestEventScreen("things_registered_mail", lang, 2, true,
                    (p, run) => BeginEventForPlayer<ThingsRegisteredMail>(p, run));
                await CaptureQuestEventScreen("things_star_blank", lang, 2, false,
                    (p, run) => BeginEventForPlayer<ThingsStarBlank>(p, run));
                await CaptureQuestEventScreen("things_clockwork_finch_event", lang, 2, false,
                    (p, run) => BeginEventForPlayer<ThingsClockworkFinchEvent>(p, run));
                await CaptureQuestEventScreen("things_stamp_book_event", lang, 2, true,
                    (p, run) => BeginEventForPlayer<ThingsStampBookEvent>(p, run));
            }

            eventView.QueueFree();
            await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);

            // Switch to zhs for all remaining quest series panels
            SaveManager.Instance.SettingsSave.Language = "zhs";
            LocManager.Initialize();

            // =========================================================================
            // 2. 6 Native NCard Renders (zhs high-res 540x720 on clean #161b24 slate)
            // =========================================================================
            var cardView = new SubViewport
            {
                Size = new Vector2I(540, 720),
                Disable3D = true,
                RenderTargetUpdateMode = SubViewport.UpdateMode.Always,
            };
            AddChild(cardView);
            GetTree().Root.Size = cardView.Size;

            RunState cardRun = SetupJourneyActRun("render-quest-cards").Run;
            Player cardPlayer = cardRun.Players[0];

            ThingsStampBookQuest stamp0 = cardRun.CreateCard<ThingsStampBookQuest>(cardPlayer);
            ThingsStampBookQuest stamp1 = cardRun.CreateCard<ThingsStampBookQuest>(cardPlayer);
            stamp1.HasRestStamp = true;

            (string FileName, CardModel Card)[] questCardsToRender =
            [
                ("quest-card-bounty_notice-zhs.png", cardRun.CreateCard<ThingsBountyNotice>(cardPlayer)),
                ("quest-card-express_mail-zhs.png", cardRun.CreateCard<ThingsExpressMail>(cardPlayer)),
                ("quest-card-star_blank-zhs.png", cardRun.CreateCard<ThingsStarBlankQuest>(cardPlayer)),
                ("quest-card-broken_finch-zhs.png", cardRun.CreateCard<ThingsBrokenFinchQuest>(cardPlayer)),
                ("quest-card-stamp_book_0of2-zhs.png", stamp0),
                ("quest-card-stamp_book_1of2-zhs.png", stamp1),
            ];

            foreach (var (fileName, cardModel) in questCardsToRender)
            {
                var root = new Control { Size = cardView.Size };
                cardView.AddChild(root);
                root.AddChild(new ColorRect { Size = cardView.Size, Color = new Color("#161b24") });

                NCard cardNode = CreateNativeCardForRender(cardModel);
                cardNode.Position = new Vector2(cardView.Size.X * 0.5f, cardView.Size.Y * 0.5f);
                cardNode.Scale = Vector2.One * 1.48f;
                root.AddChild(cardNode);

                for (int f = 0; f < 2; f++)
                    await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
                cardNode.UpdateVisuals(PileType.Deck, CardPreviewMode.Normal);
                for (int f = 0; f < 3; f++)
                    await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
                await ToSignal(RenderingServer.Singleton, RenderingServer.SignalName.FramePostDraw);

                Assert(cardModel.Portrait != null, $"Native NCard loaded portrait for {fileName}");
                using Image img = cardView.GetTexture().GetImage();
                Assert(img.SavePng(Path.Combine(output, fileName)) == Error.Ok, $"Save {fileName}");
                GD.Print($"[RenderQuestSeries] Saved {fileName}");

                root.QueueFree();
                await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
            }

            cardView.QueueFree();
            await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);

            // =========================================================================
            // 3. 3 Native Rest Site Option Showcase Panels (1040x360 SubViewport)
            // =========================================================================
            var restView = new SubViewport
            {
                Size = new Vector2I(1040, 360),
                Disable3D = true,
                RenderTargetUpdateMode = SubViewport.UpdateMode.Always,
            };
            AddChild(restView);
            GetTree().Root.Size = restView.Size;

            async Task CaptureRestSitePanel(
                string fileName,
                string headerText,
                string customBadgeText,
                Func<RunState, Player, Task<Type>> preparePlayer)
            {
                RunState restRun = SetupTestRun($"render-rest-{fileName}", withAct3Map: true);
                Player rp = restRun.Players[0];
                rp.Creature.SetCurrentHpInternal(Math.Max(1, rp.Creature.MaxHp - 24));
                Type customType = await preparePlayer(restRun, rp);

                List<RestSiteOption> options = RestSiteOption.Generate(rp);
                RestSiteOption? maybeCustomOpt = options.FirstOrDefault(o => o.GetType() == customType);
                Assert(maybeCustomOpt != null, $"RestSiteOption.Generate produced {customType.Name} for {fileName}");
                RestSiteOption customOpt = maybeCustomOpt!;
                Assert(options.Any(o => o is HealRestSiteOption) && options.Any(o => o is SmithRestSiteOption),
                    $"RestSite option bar includes Heal and Smith for {fileName}");

                var panel = new Control { Size = restView.Size };
                restView.AddChild(panel);
                panel.AddChild(new ColorRect { Size = restView.Size, Color = new Color("#171b23") });
                panel.AddChild(new ColorRect { Position = new Vector2(0, 0), Size = new Vector2(1040, 44), Color = new Color("#11151d") });
                panel.AddChild(new ColorRect { Position = new Vector2(0, 44), Size = new Vector2(1040, 2), Color = new Color("#3a4457") });
                AddLabel(panel, headerText, new Vector2(24, 10), 20, new Color("#f2cf66"));
                AddLabel(panel, customBadgeText, new Vector2(680, 12), 16, new Color("#9eb2c9"),
                    new Vector2(336, 24), HorizontalAlignment.Right);

                var row = new HBoxContainer
                {
                    Position = new Vector2(20, 56),
                    Size = new Vector2(1000, 196),
                    Alignment = BoxContainer.AlignmentMode.Center,
                };
                row.AddThemeConstantOverride("separation", 48);
                panel.AddChild(row);

                NRestSiteButton? maybeCustomBtn = null;
                foreach (RestSiteOption opt in options)
                {
                    NRestSiteButton btn = NRestSiteButton.Create(opt);
                    row.AddChild(btn);
                    if (opt.GetType() == customType)
                        maybeCustomBtn = btn;
                }
                Assert(maybeCustomBtn != null, $"Created native NRestSiteButton for {customType.Name}");
                NRestSiteButton customBtn = maybeCustomBtn!;

                await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
                if (row.Size.Y > 192f)
                {
                    float fitScale = 186f / row.Size.Y;
                    row.PivotOffset = new Vector2(row.Size.X * 0.5f, 0f);
                    row.Scale = Vector2.One * fitScale;
                }

                // Wait for NRestSiteButton.AnimateIn() (0.5s fade-in) to settle cleanly to full opacity
                await ToSignal(GetTree().CreateTimer(0.75), SceneTreeTimer.SignalName.Timeout);
                await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
                typeof(NRestSiteButton).GetMethod("OnFocus", BindingFlags.NonPublic | BindingFlags.Instance)!
                    .Invoke(customBtn, null);
                await ToSignal(GetTree().CreateTimer(0.15), SceneTreeTimer.SignalName.Timeout);
                await ToSignal(RenderingServer.Singleton, RenderingServer.SignalName.FramePostDraw);
                Assert(customBtn.Modulate.A >= 0.95f, $"NRestSiteButton AnimateIn completed for {fileName}");

                // Bottom localized title + description bar matching native NRestSiteRoom hover readout
                AddBorderedCard(panel, new Vector2(28, 260), new Vector2(984, 84),
                    new Color("#11151d"), new Color("#c8a84e"), 1.5f);
                AddLabel(panel, $"【{customOpt.Title.GetFormattedText()}】", new Vector2(46, 270), 21,
                    new Color("#f2cf66"), new Vector2(948, 28), HorizontalAlignment.Center);
                AddRichText(panel, customOpt.Description.GetFormattedText(), new Vector2(46, 304),
                    new Vector2(948, 34), 19, new Color("#ebe4d4"), centered: true);

                await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
                await ToSignal(RenderingServer.Singleton, RenderingServer.SignalName.FramePostDraw);

                using Image img = restView.GetTexture().GetImage();
                Assert(img.SavePng(Path.Combine(output, fileName)) == Error.Ok, $"Save {fileName}");
                GD.Print($"[RenderQuestSeries] Saved {fileName} (options={options.Count})");

                panel.QueueFree();
                await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
            }

            await CaptureRestSitePanel(
                "quest-rest-forge_star-zhs.png",
                "休息处 · 未冷的星坯专属选项（原生 NRestSiteButton 选项栏）",
                "休息 + 锻造 + 铸星",
                async (run, p) =>
                {
                    await CardPileCmd.Add(run.CreateCard<ThingsStarBlankQuest>(p), PileType.Deck);
                    return typeof(ThingsForgeStarBlankRestSiteOption);
                });

            await CaptureRestSitePanel(
                "quest-rest-wind_finch-zhs.png",
                "休息处 · 停摆的机械雀一阶选项（原生 NRestSiteButton 选项栏）",
                "休息 + 锻造 + 组装上弦",
                async (run, p) =>
                {
                    await CardPileCmd.Add(run.CreateCard<ThingsBrokenFinchQuest>(p), PileType.Deck);
                    return typeof(ThingsWindFinchRestSiteOption);
                });

            await CaptureRestSitePanel(
                "quest-rest-overclock_finch-zhs.png",
                "休息处 · 发条机械雀二阶进化选项（原生 NRestSiteButton 选项栏）",
                "休息 + 锻造 + 超频改弦",
                async (_, p) =>
                {
                    await RelicCmd.Obtain<ThingsClockworkFinch>(p);
                    return typeof(ThingsOverclockFinchRestSiteOption);
                });

            restView.QueueFree();
            await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);

            // =========================================================================
            // 4. Native Map Quest Marker Panels (900x520 SubViewport) via real NNormalMapPoint
            // =========================================================================
            var mapView = new SubViewport
            {
                Size = new Vector2I(900, 520),
                Disable3D = true,
                RenderTargetUpdateMode = SubViewport.UpdateMode.Always,
            };
            AddChild(mapView);
            GetTree().Root.Size = mapView.Size;

            var mapHarmony = new Harmony("Things.QuestSeries.MapPointRender");
            _probeMapScreen = new NMapScreen();
            mapHarmony.Patch(
                AccessTools.PropertyGetter(typeof(NMapScreen), nameof(NMapScreen.Instance)),
                prefix: new HarmonyMethod(typeof(DepthsProbeNode), nameof(GetProbeMapScreenInstance)));

            try
            {
                var (mapRun, _, _) = SetupJourneyActRun("render-quest-map-points");
                Player mapPlayer = mapRun.Players[0];

                NNormalMapPoint PlaceNativeMapPoint(Control parent, MapPoint pt, Vector2 center, float scale)
                {
                    NNormalMapPoint node = NNormalMapPoint.Create(pt, _probeMapScreen!, mapRun);
                    parent.AddChild(node);
                    node.State = MapPointState.Travelable;
                    Vector2 ptSize = node.Size.X > 1f ? node.Size : new Vector2(56f, 56f);
                    node.PivotOffset = ptSize * 0.5f;
                    node.Scale = Vector2.One * scale;
                    node.Position = center - ptSize * 0.5f;
                    TextureRect questIcon = node.GetNode<TextureRect>("%QuestIcon");
                    Assert(questIcon.Visible == (pt.Quests.Count > 0),
                        $"NNormalMapPoint({pt.PointType}) _questIcon.Visible == {pt.Quests.Count > 0}");
                    return node;
                }

                async Task CaptureQuestMarkerComparison(
                    string fileName,
                    string headerTitle,
                    string leftCaption,
                    string arrowCaption,
                    string rightCaption,
                    string payoffLine,
                    string subDetail,
                    MapPointType pointType,
                    CardModel questCard)
                {
                    var root = new Control { Size = mapView.Size };
                    mapView.AddChild(root);
                    root.AddChild(new ColorRect { Size = mapView.Size, Color = new Color("#171c24") });
                    root.AddChild(new ColorRect { Position = Vector2.Zero, Size = new Vector2(900, 50), Color = new Color("#11151d") });
                    root.AddChild(new ColorRect { Position = new Vector2(0, 50), Size = new Vector2(900, 2), Color = new Color("#3a4457") });
                    AddLabel(root, headerTitle, new Vector2(26, 12), 22, new Color("#f2cf66"));

                    // Authentic Journey parchment map swatch
                    AddBorderedCard(root, new Vector2(36, 72), new Vector2(828, 296),
                        ThingsJourney.JourneyMapBgColor, new Color("#7f6c53"), 3f);

                    // Left unmarked node card + Right quest-marked node card
                    AddBorderedCard(root, new Vector2(76, 102), new Vector2(280, 236),
                        new Color("#d7cab0"), new Color("#8c7a62"), 2f);
                    AddBorderedCard(root, new Vector2(544, 102), new Vector2(280, 236),
                        new Color("#dfd2b6"), new Color("#c59736"), 3f);

                    MapPoint unmarkedPt = new(1, 4) { PointType = pointType };
                    MapPoint markedPt = new(4, 4) { PointType = pointType };
                    markedPt.AddQuest(questCard);

                    PlaceNativeMapPoint(root, unmarkedPt, new Vector2(216, 206), 2.15f);
                    PlaceNativeMapPoint(root, markedPt, new Vector2(684, 206), 2.15f);

                    AddLabel(root, leftCaption, new Vector2(76, 294), 20, new Color("#332920"),
                        new Vector2(280, 30), HorizontalAlignment.Center);
                    AddLabel(root, rightCaption, new Vector2(544, 294), 20, new Color("#6e3f08"),
                        new Vector2(280, 30), HorizontalAlignment.Center);

                    AddLabel(root, "━━▶", new Vector2(366, 184), 34, new Color("#7a4b10"),
                        new Vector2(168, 44), HorizontalAlignment.Center);
                    AddLabel(root, arrowCaption, new Vector2(360, 234), 17, new Color("#4a3a2a"),
                        new Vector2(180, 48), HorizontalAlignment.Center);

                    // Bottom Chinese payoff callout box
                    AddBorderedCard(root, new Vector2(36, 386), new Vector2(828, 110),
                        new Color("#11151d"), new Color("#c8a84e"), 2f);
                    AddLabel(root, payoffLine, new Vector2(54, 400), 23, new Color("#f2cf66"),
                        new Vector2(792, 36), HorizontalAlignment.Center);
                    AddLabel(root, subDetail, new Vector2(54, 446), 17, new Color("#c4cedd"),
                        new Vector2(792, 32), HorizontalAlignment.Center);

                    for (int f = 0; f < 3; f++)
                        await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
                    await ToSignal(RenderingServer.Singleton, RenderingServer.SignalName.FramePostDraw);

                    using Image img = mapView.GetTexture().GetImage();
                    Assert(img.SavePng(Path.Combine(output, fileName)) == Error.Ok, $"Save {fileName}");
                    GD.Print($"[RenderQuestSeries] Saved {fileName}");

                    root.QueueFree();
                    await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
                }

                await CaptureQuestMarkerComparison(
                    "quest-map-bounty_elite-zhs.png",
                    "地图任务标记 · 悬赏令（原生 NNormalMapPoint 任务标实机渲染）",
                    "普通精英节点（无标记）",
                    "撕下通缉令\n标记并狂化",
                    "悬赏标记精英（原生任务标）",
                    "悬赏狂化 +20% 生命 / +2 力量 → 稀有遗物 + 150 金币",
                    "击杀后自动清除地图任务徽章、移除悬赏令，未完成则跨幕延续标记新精英",
                    MapPointType.Elite,
                    mapRun.CreateCard<ThingsBountyNotice>(mapPlayer));

                await CaptureQuestMarkerComparison(
                    "quest-map-mail_merchant-zhs.png",
                    "地图任务标记 · 加急挂号信（原生 NNormalMapPoint 任务标实机渲染）",
                    "普通商店节点（无标记）",
                    "代为投递\n邮徽标记",
                    "挂号信标记商店（原生任务标）",
                    "到达即领 120 金币邮费 + 全场 7 折",
                    "进店即结清邮费并清除徽章，本场商店持续 7 折，离开后自动移除任务牌",
                    MapPointType.Shop,
                    mapRun.CreateCard<ThingsExpressMail>(mapPlayer));

                // Visual Journey 2-Stamp Node Pair for 错印的集章册
                {
                    var root = new Control { Size = mapView.Size };
                    mapView.AddChild(root);
                    root.AddChild(new ColorRect { Size = mapView.Size, Color = new Color("#171c24") });
                    root.AddChild(new ColorRect { Position = Vector2.Zero, Size = new Vector2(900, 50), Color = new Color("#11151d") });
                    root.AddChild(new ColorRect { Position = new Vector2(0, 50), Size = new Vector2(900, 2), Color = new Color("#3a4457") });
                    AddLabel(root, "征程双格集章路线 · 错印的集章册（休息处盖章 + 商店购章）", new Vector2(26, 12), 21, new Color("#f2cf66"));

                    AddBorderedCard(root, new Vector2(36, 72), new Vector2(828, 296),
                        ThingsJourney.JourneyMapBgColor, new Color("#7f6c53"), 3f);

                    // Stamp 1: Rest Site
                    AddBorderedCard(root, new Vector2(84, 102), new Vector2(316, 236),
                        new Color("#d7cab0"), new Color("#8c7a62"), 2.5f);
                    PlaceNativeMapPoint(root, new MapPoint(2, 6) { PointType = MapPointType.RestSite }, new Vector2(242, 206), 2.1f);
                    AddLabel(root, "印章 1/2", new Vector2(84, 114), 17, new Color("#6c5234"), new Vector2(316, 24), HorizontalAlignment.Center);
                    AddLabel(root, "休息处 · 盖章", new Vector2(84, 274), 22, new Color("#241d2a"), new Vector2(316, 30), HorizontalAlignment.Center);
                    AddLabel(root, "休息处专属选项免费落章", new Vector2(84, 306), 15, new Color("#5d4f43"), new Vector2(316, 22), HorizontalAlignment.Center);

                    // Plus
                    AddLabel(root, "+", new Vector2(416, 194), 38, new Color("#6e5224"), new Vector2(68, 44), HorizontalAlignment.Center);

                    // Stamp 2: Merchant Shop
                    AddBorderedCard(root, new Vector2(500, 102), new Vector2(316, 236),
                        new Color("#d7cab0"), new Color("#b8892d"), 2.5f);
                    PlaceNativeMapPoint(root, new MapPoint(4, 7) { PointType = MapPointType.Shop }, new Vector2(658, 206), 2.1f);
                    AddLabel(root, "印章 2/2", new Vector2(500, 114), 17, new Color("#7d520c"), new Vector2(316, 24), HorizontalAlignment.Center);
                    AddLabel(root, "商店 · 商铺印章", new Vector2(500, 274), 22, new Color("#241d2a"), new Vector2(316, 30), HorizontalAlignment.Center);
                    AddLabel(root, $"商店遗物槽固定 {ThingsShopStamp.ShopStampCost} 金币购入", new Vector2(500, 306), 15, new Color("#5d4f43"), new Vector2(316, 22), HorizontalAlignment.Center);

                    // Bottom payoff strip with native NRelic preview of ThingsGildedPass
                    AddBorderedCard(root, new Vector2(36, 386), new Vector2(828, 110),
                        new Color("#11151d"), new Color("#c8a84e"), 2f);
                    AddLargeRelic(root, MutableRelic(ModelDb.Relic<ThingsGildedPass>(), mapPlayer), new Vector2(58, 397), 88f);
                    AddLabel(root, "两章齐备（2/2）→ 自动移除集章册并换领「金边通票」", new Vector2(162, 402), 22, new Color("#f2cf66"));
                    AddLabel(root, "休息处盖章 + 商店 150 金币购入商铺印章（即刻消耗不占遗物栏），集齐直兑保命遗物",
                        new Vector2(162, 444), 16, new Color("#c4cedd"));

                    for (int f = 0; f < 3; f++)
                        await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
                    await ToSignal(RenderingServer.Singleton, RenderingServer.SignalName.FramePostDraw);

                    using Image img = mapView.GetTexture().GetImage();
                    const string pairPng = "quest-map-stamp_pair-zhs.png";
                    Assert(img.SavePng(Path.Combine(output, pairPng)) == Error.Ok, $"Save {pairPng}");
                    GD.Print($"[RenderQuestSeries] Saved {pairPng}");

                    root.QueueFree();
                    await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
                }

                mapView.QueueFree();
                await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
            }
            finally
            {
                mapHarmony.UnpatchAll(mapHarmony.Id);
                _probeMapScreen?.Free();
                _probeMapScreen = null;
            }

            // =========================================================================
            // 5. Native NRelic / NRelicInventoryHolder Payoff Boards (4 boards)
            // =========================================================================
            RunState relicRun = SetupTestRun("render-quest-relics");
            Player relicPlayer = relicRun.Players[0];

            // 5a. quest-relics-all6-zhs.png (matching native-batch2-relics.png for all 6 new quest relics)
            {
                var all6View = new SubViewport
                {
                    Size = new Vector2I(1160, 1130),
                    Disable3D = true,
                    RenderTargetUpdateMode = SubViewport.UpdateMode.Always,
                };
                AddChild(all6View);
                GetTree().Root.Size = all6View.Size;

                var board = new Control { Size = all6View.Size };
                all6View.AddChild(board);
                board.AddChild(new ColorRect { Color = new Color("#1d232b"), Size = all6View.Size });

                AddLabel(board, "长线任务事件遗物（6 件）· 原生 NRelic / 遗物栏组件实机渲染", new Vector2(28, 18), 24);
                AddLabel(board, "奖励大图 (256)", new Vector2(248, 66));
                AddLabel(board, "遗物栏 / 计数", new Vector2(452, 66));
                AddLabel(board, "聚焦放大 (1.25×)", new Vector2(605, 66));
                AddLabel(board, "原生灰置", new Vector2(782, 66));
                AddLabel(board, "原版参考遗物", new Vector2(932, 66));

                (RelicModel Relic, RelicModel Reference, string Sub)[] rows =
                [
                    (ModelDb.Relic<ThingsStarBlade>(), ModelDb.Relic<PenNib>(), "未冷的星坯 · 铸星"),
                    (ModelDb.Relic<ThingsStarAegis>(), ModelDb.Relic<Anchor>(), "未冷的星坯 · 铸星"),
                    (ModelDb.Relic<ThingsStarMirror>(), ModelDb.Relic<DollysMirror>(), "未冷的星坯 · 铸星"),
                    (ModelDb.Relic<ThingsClockworkFinch>(), ModelDb.Relic<MercuryHourglass>(), "发条机械雀 · 组装上弦"),
                    (ModelDb.Relic<ThingsClockworkFinchOverclocked>(), ModelDb.Relic<BagOfPreparation>(), "发条机械雀 · 超频改弦"),
                    (ModelDb.Relic<ThingsGildedPass>(), ModelDb.Relic<LizardTail>(), "错印的集章册 · 2/2 兑换"),
                ];

                for (int i = 0; i < rows.Length; i++)
                {
                    var row = rows[i];
                    float y = 112 + i * 165;
                    board.AddChild(new ColorRect { Position = new Vector2(20, y + 150), Size = new Vector2(1120, 1), Color = new Color("#3a424d") });
                    AddLabel(board, row.Relic.Title.GetFormattedText(), new Vector2(28, y + 42), 22);
                    AddLabel(board, row.Sub, new Vector2(28, y + 76), 15, new Color("#9aa6b5"));

                    AddLargeRelic(board, MutableRelic(row.Relic, relicPlayer), new Vector2(246, y), 140f);

                    NRelicInventoryHolder normal = AddRelicHolder(board, MutableRelic(row.Relic, relicPlayer), new Vector2(474, y + 36));
                    Assert(normal.Relic.Icon.Texture.GetSize() == new Vector2I(85, 85) && normal.Relic.Outline.Visible,
                        $"{row.Relic.Id.Entry} native small icon & outline (size={normal.Relic.Icon.Texture.GetSize()}, outlineVis={normal.Relic.Outline.Visible})");

                    NRelicInventoryHolder focus = AddRelicHolder(board, MutableRelic(row.Relic, relicPlayer), new Vector2(640, y + 36));
                    typeof(NRelicInventoryHolder).GetMethod("OnFocus", BindingFlags.NonPublic | BindingFlags.Instance)!
                        .Invoke(focus, null);

                    RelicModel disabledModel = MutableRelic(row.Relic, relicPlayer);
                    AddRelicHolder(board, disabledModel, new Vector2(788, y + 36));
                    disabledModel.Status = RelicStatus.Disabled;

                    AddRelicHolder(board, MutableRelic(row.Reference, relicPlayer), new Vector2(952, y + 36));
                }

                await ToSignal(GetTree().CreateTimer(0.35), SceneTreeTimer.SignalName.Timeout);
                await ToSignal(RenderingServer.Singleton, RenderingServer.SignalName.FramePostDraw);
                using (Image img = all6View.GetTexture().GetImage())
                    Assert(img.SavePng(Path.Combine(output, "quest-relics-all6-zhs.png")) == Error.Ok, "Save quest-relics-all6-zhs.png");
                GD.Print("[RenderQuestSeries] Saved quest-relics-all6-zhs.png");

                all6View.QueueFree();
                await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
            }

            // 5b. quest-payoff-star_3choice-zhs.png (1200x460 — 3 Star-Forged Relics side-by-side)
            {
                var starView = new SubViewport
                {
                    Size = new Vector2I(1200, 460),
                    Disable3D = true,
                    RenderTargetUpdateMode = SubViewport.UpdateMode.Always,
                };
                AddChild(starView);
                GetTree().Root.Size = starView.Size;

                var board = new Control { Size = starView.Size };
                starView.AddChild(board);
                board.AddChild(new ColorRect { Size = starView.Size, Color = new Color("#161b24") });
                board.AddChild(new ColorRect { Position = Vector2.Zero, Size = new Vector2(1200, 52), Color = new Color("#10141c") });
                board.AddChild(new ColorRect { Position = new Vector2(0, 52), Size = new Vector2(1200, 2), Color = new Color("#3c4659") });
                AddLabel(board, "未冷的星坯 · 休息处「铸星」随机星坯遗物", new Vector2(28, 12), 23, new Color("#f2cf66"));
                AddLabel(board, "原生 NRelic 大图 + 遗物栏图标实机渲染", new Vector2(820, 16), 16, new Color("#98a8bd"),
                    new Vector2(352, 24), HorizontalAlignment.Right);

                (RelicModel Relic, string RoleTag, Color Accent)[] starChoices =
                [
                    (MutableRelic(ModelDb.Relic<ThingsStarBlade>(), relicPlayer), "进攻爆发 · 首张攻击 +6 伤", new Color("#d96b52")),
                    (MutableRelic(ModelDb.Relic<ThingsStarAegis>(), relicPlayer), "稳健防御 · 首张技能 +6 格挡", new Color("#5ba4cf")),
                    (MutableRelic(ModelDb.Relic<ThingsStarMirror>(), relicPlayer), "核心翻倍 · 首张能力双打", new Color("#c78ce8")),
                ];

                for (int i = 0; i < starChoices.Length; i++)
                {
                    var (relic, roleTag, accent) = starChoices[i];
                    float x = 28 + i * 388;
                    AddBorderedCard(board, new Vector2(x, 74), new Vector2(368, 362), new Color("#1c222e"), new Color("#394356"), 2f);
                    board.AddChild(new ColorRect { Position = new Vector2(x + 2, 76), Size = new Vector2(364, 4), Color = accent });

                    AddLargeRelic(board, relic, new Vector2(x + 112, 92), 144f);
                    AddRelicHolder(board, MutableRelic(relic.CanonicalInstance, relicPlayer), new Vector2(x + 286, 94));

                    AddLabel(board, relic.Title.GetFormattedText(), new Vector2(x + 16, 244), 24, new Color("#f5ecd6"),
                        new Vector2(336, 30), HorizontalAlignment.Center);
                    AddLabel(board, roleTag, new Vector2(x + 16, 276), 15, accent,
                        new Vector2(336, 22), HorizontalAlignment.Center);
                    AddRichText(board, relic.DynamicDescription.GetFormattedText(), new Vector2(x + 20, 306),
                        new Vector2(328, 72), 17, new Color("#e6dfd0"), centered: true);
                    AddLabel(board, relic.Flavor.GetFormattedText(), new Vector2(x + 20, 386), 13, new Color("#8e9cb0"),
                        new Vector2(328, 40), HorizontalAlignment.Center);
                }

                await ToSignal(GetTree().CreateTimer(0.25), SceneTreeTimer.SignalName.Timeout);
                await ToSignal(RenderingServer.Singleton, RenderingServer.SignalName.FramePostDraw);
                using (Image img = starView.GetTexture().GetImage())
                    Assert(img.SavePng(Path.Combine(output, "quest-payoff-star_3choice-zhs.png")) == Error.Ok,
                        "Save quest-payoff-star_3choice-zhs.png");
                GD.Print("[RenderQuestSeries] Saved quest-payoff-star_3choice-zhs.png");

                starView.QueueFree();
                await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
            }

            // 5c. quest-payoff-finch_evo-zhs.png (1000x420 — 发条机械雀 → 超频机械雀 evolution)
            {
                var finchView = new SubViewport
                {
                    Size = new Vector2I(1000, 420),
                    Disable3D = true,
                    RenderTargetUpdateMode = SubViewport.UpdateMode.Always,
                };
                AddChild(finchView);
                GetTree().Root.Size = finchView.Size;

                var board = new Control { Size = finchView.Size };
                finchView.AddChild(board);
                board.AddChild(new ColorRect { Size = finchView.Size, Color = new Color("#161b24") });
                board.AddChild(new ColorRect { Position = Vector2.Zero, Size = new Vector2(1000, 52), Color = new Color("#10141c") });
                board.AddChild(new ColorRect { Position = new Vector2(0, 52), Size = new Vector2(1000, 2), Color = new Color("#3c4659") });
                AddLabel(board, "发条机械雀 · 双阶段休息处进化对比", new Vector2(28, 12), 23, new Color("#f2cf66"));

                RelicModel finchStage1 = MutableRelic(ModelDb.Relic<ThingsClockworkFinch>(), relicPlayer);
                RelicModel finchStage2 = MutableRelic(ModelDb.Relic<ThingsClockworkFinchOverclocked>(), relicPlayer);

                // Stage 1 card
                AddBorderedCard(board, new Vector2(28, 74), new Vector2(410, 322), new Color("#1c222e"), new Color("#5f748f"), 2f);
                AddLabel(board, "一阶 · 休息处「组装上弦」", new Vector2(44, 86), 16, new Color("#9cb4cf"),
                    new Vector2(378, 22), HorizontalAlignment.Center);
                AddLargeRelic(board, finchStage1, new Vector2(159, 112), 148f);
                AddRelicHolder(board, MutableRelic(ModelDb.Relic<ThingsClockworkFinch>(), relicPlayer), new Vector2(354, 114));
                AddLabel(board, finchStage1.Title.GetFormattedText(), new Vector2(44, 264), 24, new Color("#f5ecd6"),
                    new Vector2(378, 30), HorizontalAlignment.Center);
                AddRichText(board, finchStage1.DynamicDescription.GetFormattedText(), new Vector2(48, 300),
                    new Vector2(370, 86), 17, new Color("#e6dfd0"), centered: true);

                // Evolution arrow
                AddLabel(board, "━━▶", new Vector2(444, 198), 32, new Color("#f2cf66"), new Vector2(112, 40), HorizontalAlignment.Center);
                AddLabel(board, "再次休息处\n超频改弦", new Vector2(442, 244), 16, new Color("#f2cf66"), new Vector2(116, 48), HorizontalAlignment.Center);

                // Stage 2 card
                AddBorderedCard(board, new Vector2(562, 74), new Vector2(410, 322), new Color("#212633"), new Color("#d9ad48"), 2.5f);
                AddLabel(board, "二阶 · 休息处「超频改弦」", new Vector2(578, 86), 16, new Color("#f2cf66"),
                    new Vector2(378, 22), HorizontalAlignment.Center);
                AddLargeRelic(board, finchStage2, new Vector2(693, 112), 148f);
                AddRelicHolder(board, MutableRelic(ModelDb.Relic<ThingsClockworkFinchOverclocked>(), relicPlayer), new Vector2(888, 114));
                AddLabel(board, finchStage2.Title.GetFormattedText(), new Vector2(578, 264), 24, new Color("#f2cf66"),
                    new Vector2(378, 30), HorizontalAlignment.Center);
                AddRichText(board, finchStage2.DynamicDescription.GetFormattedText(), new Vector2(582, 300),
                    new Vector2(370, 86), 17, new Color("#f0eadc"), centered: true);

                await ToSignal(GetTree().CreateTimer(0.25), SceneTreeTimer.SignalName.Timeout);
                await ToSignal(RenderingServer.Singleton, RenderingServer.SignalName.FramePostDraw);
                using (Image img = finchView.GetTexture().GetImage())
                    Assert(img.SavePng(Path.Combine(output, "quest-payoff-finch_evo-zhs.png")) == Error.Ok,
                        "Save quest-payoff-finch_evo-zhs.png");
                GD.Print("[RenderQuestSeries] Saved quest-payoff-finch_evo-zhs.png");

                finchView.QueueFree();
                await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
            }

            // 5d. quest-payoff-gilded_pass-zhs.png (1000x420 — 金边通票 active → disabled + lethal formula readout)
            {
                var passView = new SubViewport
                {
                    Size = new Vector2I(1000, 420),
                    Disable3D = true,
                    RenderTargetUpdateMode = SubViewport.UpdateMode.Always,
                };
                AddChild(passView);
                GetTree().Root.Size = passView.Size;

                var board = new Control { Size = passView.Size };
                passView.AddChild(board);
                board.AddChild(new ColorRect { Size = passView.Size, Color = new Color("#161b24") });
                board.AddChild(new ColorRect { Position = Vector2.Zero, Size = new Vector2(1000, 52), Color = new Color("#10141c") });
                board.AddChild(new ColorRect { Position = new Vector2(0, 52), Size = new Vector2(1000, 2), Color = new Color("#3c4659") });
                AddLabel(board, "错印的集章册 · 「金边通票」致死换血状态对比", new Vector2(28, 12), 23, new Color("#f2cf66"));

                var activePass = (ThingsGildedPass)MutableRelic(ModelDb.Relic<ThingsGildedPass>(), relicPlayer);
                var usedPass = (ThingsGildedPass)MutableRelic(ModelDb.Relic<ThingsGildedPass>(), relicPlayer);
                usedPass.WasUsed = true;

                // Left: Active state
                AddBorderedCard(board, new Vector2(28, 70), new Vector2(416, 252), new Color("#1c222e"), new Color("#d9ad48"), 2.5f);
                AddLabel(board, "持有中 · 待触发状态", new Vector2(44, 80), 16, new Color("#f2cf66"),
                    new Vector2(384, 22), HorizontalAlignment.Center);
                AddLargeRelic(board, activePass, new Vector2(56, 108), 118f);
                AddRelicHolder(board, MutableRelic(ModelDb.Relic<ThingsGildedPass>(), relicPlayer), new Vector2(82, 230));
                AddLabel(board, activePass.Title.GetFormattedText(), new Vector2(194, 112), 23, new Color("#f5ecd6"));
                AddRichText(board, activePass.DynamicDescription.GetFormattedText(), new Vector2(194, 148),
                    new Vector2(236, 162), 16, new Color("#e6dfd0"));

                // Center arrow
                AddLabel(board, "━━▶", new Vector2(448, 168), 30, new Color("#ff7b7b"), new Vector2(104, 38), HorizontalAlignment.Center);
                AddLabel(board, "致死触发\n一次消耗", new Vector2(446, 210), 15, new Color("#ffb3b3"), new Vector2(108, 44), HorizontalAlignment.Center);

                // Right: Disabled state
                AddBorderedCard(board, new Vector2(556, 70), new Vector2(416, 252), new Color("#191e27"), new Color("#505a6b"), 2f);
                AddLabel(board, "已触发 · 原生灰置失效", new Vector2(572, 80), 16, new Color("#9aa6b5"),
                    new Vector2(384, 22), HorizontalAlignment.Center);
                NRelic disabledBig = AddLargeRelic(board, usedPass, new Vector2(584, 108), 118f);
                RelicModel usedHolderModel = MutableRelic(ModelDb.Relic<ThingsGildedPass>(), relicPlayer);
                AddRelicHolder(board, usedHolderModel, new Vector2(610, 230));
                usedHolderModel.Status = RelicStatus.Disabled;
                AddLabel(board, "金边通票（已失效）", new Vector2(722, 112), 22, new Color("#a8b2c0"));
                AddRichText(board,
                    "示例结算（200G）：\n受致死伤害 → 保留 [blue]1[/blue] 血\n先得 [gold]+300[/gold]G（共 [gold]500[/gold]G）\n清零金币回复 [green]+50[/green] 血 → [green]51 HP[/green]\n（0G 保底 [green]31 HP[/green]）",
                    new Vector2(722, 148), new Vector2(238, 162), 16, new Color("#cfd7e3"));

                // Bottom exact formula banner
                AddBorderedCard(board, new Vector2(28, 336), new Vector2(944, 68), new Color("#11151d"), new Color("#d9ad48"), 2f);
                AddLabel(board, "致死保 1 血 + 300G → 全部金币 10:1 换血", new Vector2(44, 346), 24, new Color("#f2cf66"),
                    new Vector2(912, 32), HorizontalAlignment.Center);
                AddLabel(board, "触发后立即将 Status 置为 Disabled（仅生效一次，再次致死正常阵亡）", new Vector2(44, 378), 15,
                    new Color("#aeb9c9"), new Vector2(912, 22), HorizontalAlignment.Center);

                await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
                disabledBig.Icon.Modulate = new Color("#808080");
                await ToSignal(GetTree().CreateTimer(0.25), SceneTreeTimer.SignalName.Timeout);
                await ToSignal(RenderingServer.Singleton, RenderingServer.SignalName.FramePostDraw);
                using (Image img = passView.GetTexture().GetImage())
                    Assert(img.SavePng(Path.Combine(output, "quest-payoff-gilded_pass-zhs.png")) == Error.Ok,
                        "Save quest-payoff-gilded_pass-zhs.png");
                GD.Print("[RenderQuestSeries] Saved quest-payoff-gilded_pass-zhs.png");

                passView.QueueFree();
                await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
            }
        }
        finally
        {
            if (atlasLoader != null)
                ResourceLoader.RemoveResourceFormatLoader(atlasLoader);
            SaveManager.Instance.SettingsSave.Language = "zhs";
            LocManager.Initialize();
        }
    }

    private async Task RenderRotatingBinderyAsync()
    {
        string? output = System.Environment.GetEnvironmentVariable("THINGS_PROBE_OUTPUT");
        if (string.IsNullOrWhiteSpace(output))
            return;
        Directory.CreateDirectory(output);

        Type? atlasLoaderType = typeof(ModelDb).Assembly.GetType("MegaCrit.Sts2.Core.Assets.AtlasResourceLoader");
        ResourceFormatLoader? atlasLoader = atlasLoaderType == null
            ? null
            : (ResourceFormatLoader)Activator.CreateInstance(atlasLoaderType)!;
        if (atlasLoader != null)
            ResourceLoader.AddResourceFormatLoader(atlasLoader, atFront: false);

        var uiFont = new SystemFont { FontNames = ["Microsoft YaHei"] };

        Label AddBinderyLabel(Control parent, string text, Vector2 pos, int size = 19, Color? color = null,
            Vector2? boxSize = null, HorizontalAlignment hAlign = HorizontalAlignment.Left)
        {
            var label = new Label
            {
                Text = text,
                Position = pos,
                HorizontalAlignment = hAlign,
                AutowrapMode = boxSize.HasValue ? TextServer.AutowrapMode.WordSmart : TextServer.AutowrapMode.Off,
            };
            if (boxSize.HasValue)
                label.Size = boxSize.Value;
            label.AddThemeFontOverride("font", uiFont);
            label.AddThemeFontSizeOverride("font_size", size);
            label.AddThemeColorOverride("font_color", color ?? new Color("#eee6ce"));
            parent.AddChild(label);
            return label;
        }

        RichTextLabel AddBinderyRichText(Control parent, string stsText, Vector2 pos, Vector2 size, int fontSize = 18,
            Color? defaultColor = null)
        {
            var rtl = new RichTextLabel
            {
                BbcodeEnabled = true,
                ScrollActive = false,
                FitContent = false,
                Position = pos,
                Size = size,
                Text = FormatStsBbCode(stsText),
            };
            rtl.AddThemeFontOverride("normal_font", uiFont);
            rtl.AddThemeFontSizeOverride("normal_font_size", fontSize);
            rtl.AddThemeColorOverride("default_color", defaultColor ?? new Color("#e6dfd0"));
            parent.AddChild(rtl);
            return rtl;
        }

        try
        {
            // =========================================================================
            // 1. 5 Native 1920x1080 NEventLayout Screens (Page 1 zhs/eng, Page 2, Page 3 Attack/Power)
            // =========================================================================
            var eventView = new SubViewport
            {
                Size = new Vector2I(1920, 1080),
                Disable3D = true,
                RenderTargetUpdateMode = SubViewport.UpdateMode.Always,
            };
            AddChild(eventView);
            GetTree().Root.Size = eventView.Size;

            async Task CaptureBinderyScreen(
                string fileName,
                string lang,
                int expectedOpts,
                Func<Player, RunState, Task<EventModel>> setup)
            {
                SaveManager.Instance.SettingsSave.Language = lang;
                LocManager.Initialize();
                RunState run = SetupJourneyActRun($"render-bindery-{fileName}").Run;
                Player p = run.Players[0];
                p.Gold = 180;
                EventModel model = await setup(p, run);

                var world = new Control { Size = eventView.Size };
                eventView.AddChild(world);
                world.AddChild(new ColorRect { Size = eventView.Size, Color = Colors.Black });
                NEventLayout layout = GD.Load<PackedScene>(NEventLayout.defaultScenePath).Instantiate<NEventLayout>();
                world.AddChild(layout);
                layout.SetEvent(model);
                if (model.Node == null)
                    model.SetNode(layout);
                model.OnRoomEnter();
                layout.SetTitle(model.Title.GetFormattedText());
                model.DynamicVars.AddTo(model.Description!);
                layout.SetDescription(model.Description!.GetFormattedText());
                layout.AddOptions(model.CurrentOptions);
                layout.OnSetupComplete();

                await ToSignal(GetTree().CreateTimer(2.4), SceneTreeTimer.SignalName.Timeout);
                await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
                await ToSignal(RenderingServer.Singleton, RenderingServer.SignalName.FramePostDraw);

                var opts = layout.OptionButtons.ToList();
                Assert(opts.Count == expectedOpts,
                    $"Bindery event layout renders {expectedOpts} options for {fileName} ({lang}), got {opts.Count}");
                var lastBtn = opts[^1];
                float bottomY = lastBtn.GlobalPosition.Y + lastBtn.Size.Y;
                Assert(bottomY <= 1048f, $"Bindery layout {fileName} ({lang}) bottomY={bottomY:F1} fits in 1080p safe zone");

                using Image img = eventView.GetTexture().GetImage();
                Assert(img.SavePng(Path.Combine(output, fileName)) == Error.Ok, $"Save {fileName}");
                GD.Print($"[RenderBindery] Saved {fileName} (opts={opts.Count}, bottomY={bottomY:F1})");

                world.QueueFree();
                await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
            }

            await CaptureBinderyScreen("bindery-event-initial-zhs.png", "zhs", 2, (p, run) =>
                Task.FromResult<EventModel>(BeginEventForPlayer<ThingsRotatingBindery>(p, run)));
            await CaptureBinderyScreen("bindery-event-initial-eng.png", "eng", 2, (p, run) =>
                Task.FromResult<EventModel>(BeginEventForPlayer<ThingsRotatingBindery>(p, run)));
            await CaptureBinderyScreen("bindery-event-choose_type-zhs.png", "zhs", 3, async (p, run) =>
            {
                var ev = BeginEventForPlayer<ThingsRotatingBindery>(p, run);
                await ev.CurrentOptions[0].Chosen(); // TYPESET -> CHOOSE_TYPE
                return ev;
            });
            await CaptureBinderyScreen("bindery-event-choose_stamp_attack-zhs.png", "zhs", 3, async (p, run) =>
            {
                var ev = BeginEventForPlayer<ThingsRotatingBindery>(p, run);
                await ev.CurrentOptions[0].Chosen(); // TYPESET -> CHOOSE_TYPE
                await ev.CurrentOptions[0].Chosen(); // ATTACK -> CHOOSE_STAMP
                return ev;
            });
            await CaptureBinderyScreen("bindery-event-choose_stamp_power-zhs.png", "zhs", 3, async (p, run) =>
            {
                var ev = BeginEventForPlayer<ThingsRotatingBindery>(p, run);
                await ev.CurrentOptions[0].Chosen(); // TYPESET -> CHOOSE_TYPE
                await ev.CurrentOptions[2].Chosen(); // POWER -> CHOOSE_STAMP
                return ev;
            });

            eventView.QueueFree();
            await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);

            SaveManager.Instance.SettingsSave.Language = "zhs";
            LocManager.Initialize();

            // =========================================================================
            // 2. 3 Primary Native NCard Renders (540x720 each: Attack / Skill / Power)
            // =========================================================================
            RunState cardRun = SetupJourneyActRun("render-bindery-cards").Run;
            Player cardPlayer = cardRun.Players[0];

            ThingsBoundFolio MakeFolio(CardType type, ThingsBoundFolio.FolioStamp stamp, bool upgrade = false)
            {
                ThingsBoundFolio f = cardRun.CreateCard<ThingsBoundFolio>(cardPlayer);
                f.BoundType = type;
                f.BoundStamp = stamp;
                if (upgrade)
                    CardCmd.Upgrade(f);
                return f;
            }

            {
                var cardView = new SubViewport
                {
                    Size = new Vector2I(540, 720),
                    Disable3D = true,
                    RenderTargetUpdateMode = SubViewport.UpdateMode.Always,
                };
                AddChild(cardView);
                GetTree().Root.Size = cardView.Size;

                (string FileName, ThingsBoundFolio Card)[] soloCards =
                [
                    ("bindery-card-attack-twin_press-zhs.png", MakeFolio(CardType.Attack, ThingsBoundFolio.FolioStamp.TwinPress)),
                    ("bindery-card-skill-quick_index-zhs.png", MakeFolio(CardType.Skill, ThingsBoundFolio.FolioStamp.QuickIndex)),
                    ("bindery-card-power-living_errata-zhs.png", MakeFolio(CardType.Power, ThingsBoundFolio.FolioStamp.LivingErrata)),
                ];

                foreach (var (fileName, cardModel) in soloCards)
                {
                    var root = new Control { Size = cardView.Size };
                    cardView.AddChild(root);
                    root.AddChild(new ColorRect { Size = cardView.Size, Color = new Color("#161b24") });

                    NCard cardNode = CreateNativeCardForRender(cardModel);
                    cardNode.Position = new Vector2(cardView.Size.X * 0.5f, cardView.Size.Y * 0.5f);
                    cardNode.Scale = Vector2.One * 1.48f;
                    root.AddChild(cardNode);

                    for (int f = 0; f < 2; f++)
                        await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
                    cardNode.UpdateVisuals(PileType.Deck, CardPreviewMode.Normal);
                    for (int f = 0; f < 3; f++)
                        await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
                    await ToSignal(RenderingServer.Singleton, RenderingServer.SignalName.FramePostDraw);

                    Assert(cardModel.Portrait != null, $"Native NCard loaded portrait for {fileName}");
                    using Image img = cardView.GetTexture().GetImage();
                    Assert(img.SavePng(Path.Combine(output, fileName)) == Error.Ok, $"Save {fileName}");
                    GD.Print($"[RenderBindery] Saved {fileName}");

                    root.QueueFree();
                    await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
                }

                cardView.QueueFree();
                await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
            }

            // =========================================================================
            // 3. Composite All-12 Modular NCard Grid (1520x1550)
            // =========================================================================
            {
                var gridView = new SubViewport
                {
                    Size = new Vector2I(1520, 1550),
                    Disable3D = true,
                    RenderTargetUpdateMode = SubViewport.UpdateMode.Always,
                };
                AddChild(gridView);
                GetTree().Root.Size = gridView.Size;

                var board = new Control { Size = gridView.Size };
                gridView.AddChild(board);
                board.AddChild(new ColorRect { Size = gridView.Size, Color = new Color("#161b24") });

                AddBinderyLabel(board, "「手订残卷」全 12 种装订组合 · 原生 NCard 实机渲染总览（3 版式 × 4 活字）",
                    new Vector2(44, 18), 24, new Color("#f2cf66"));

                (string Header, Color Accent, CardType Type, (ThingsBoundFolio.FolioStamp Stamp, string Sub)[] Stamps)[] rows =
                [
                    ("攻击版式 (Attack · 1费 基础12伤 / 升级+4伤；印章·复刻 7×2 / 升级 9×2)", new Color("#e87b6b"), CardType.Attack,
                    [
                        (ThingsBoundFolio.FolioStamp.TwinPress, "印章·复刻 Twin Press"),
                        (ThingsBoundFolio.FolioStamp.Blotter, "印章·墨蚀 Blotter"),
                        (ThingsBoundFolio.FolioStamp.Bookmark, "印章·折页 Bookmark"),
                        (ThingsBoundFolio.FolioStamp.GiltEdge, "印章·鎏金 Gilt Edge"),
                    ]),
                    ("技能版式 (Skill · 1费 基础11格挡 / 升级+4格挡)", new Color("#6ec8ff"), CardType.Skill,
                    [
                        (ThingsBoundFolio.FolioStamp.MarginNotes, "印章·旁注 Margin Notes"),
                        (ThingsBoundFolio.FolioStamp.VellumFold, "印章·双折 Vellum Fold"),
                        (ThingsBoundFolio.FolioStamp.QuickIndex, "印章·索引 Quick Index"),
                        (ThingsBoundFolio.FolioStamp.BrassClasp, "印章·铜扣 Brass Clasp"),
                    ]),
                    ("能力版式 (Power · 1费 / 升级0费)", new Color("#f2cf66"), CardType.Power,
                    [
                        (ThingsBoundFolio.FolioStamp.MarginWard, "印章·留白 Margin Ward"),
                        (ThingsBoundFolio.FolioStamp.InkVolley, "印章·齐鸣 Ink Volley"),
                        (ThingsBoundFolio.FolioStamp.LivingErrata, "印章·勘误 Living Errata"),
                        (ThingsBoundFolio.FolioStamp.PlatingSeal, "印章·覆甲 Plating Seal"),
                    ]),
                ];

                float[] colCenters = [230f, 583f, 937f, 1290f];
                List<NCard> gridCards = [];

                for (int r = 0; r < rows.Length; r++)
                {
                    var row = rows[r];
                    float rowTop = 74f + r * 490f;
                    board.AddChild(new ColorRect { Position = new Vector2(40, rowTop - 8f), Size = new Vector2(1440, 1), Color = new Color("#2c3543") });
                    AddBinderyLabel(board, row.Header, new Vector2(44, rowTop), 19, row.Accent);

                    for (int c = 0; c < row.Stamps.Length; c++)
                    {
                        var item = row.Stamps[c];
                        ThingsBoundFolio model = MakeFolio(row.Type, item.Stamp);
                        NCard nCard = CreateNativeCardForRender(model);
                        nCard.Position = new Vector2(colCenters[c], rowTop + 234f);
                        nCard.Scale = Vector2.One * 0.90f;
                        board.AddChild(nCard);
                        gridCards.Add(nCard);

                        AddBinderyLabel(board, item.Sub, new Vector2(colCenters[c] - 150f, rowTop + 440f),
                            15, new Color("#aeb9c9"), new Vector2(300f, 24f), HorizontalAlignment.Center);
                    }
                }

                for (int f = 0; f < 2; f++)
                    await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
                foreach (NCard gc in gridCards)
                    gc.UpdateVisuals(PileType.Deck, CardPreviewMode.Normal);
                for (int f = 0; f < 3; f++)
                    await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
                await ToSignal(RenderingServer.Singleton, RenderingServer.SignalName.FramePostDraw);

                using (Image img = gridView.GetTexture().GetImage())
                    Assert(img.SavePng(Path.Combine(output, "bindery-cards-all12-zhs.png")) == Error.Ok,
                        "Save bindery-cards-all12-zhs.png");
                GD.Print("[RenderBindery] Saved bindery-cards-all12-zhs.png");

                gridView.QueueFree();
                await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
            }

            // =========================================================================
            // 4. Upgraded (+) Comparison Row (1520x560)
            // =========================================================================
            {
                var upgView = new SubViewport
                {
                    Size = new Vector2I(1520, 560),
                    Disable3D = true,
                    RenderTargetUpdateMode = SubViewport.UpdateMode.Always,
                };
                AddChild(upgView);
                GetTree().Root.Size = upgView.Size;

                var board = new Control { Size = upgView.Size };
                upgView.AddChild(board);
                board.AddChild(new ColorRect { Size = upgView.Size, Color = new Color("#161b24") });
                AddBinderyLabel(board, "升级版「手订残卷+」代表预览（复刻 9×2 · 攻击+4 · 技能+4格挡 · 能力降为 0 费）",
                    new Vector2(44, 20), 22, new Color("#7be08a"));

                (ThingsBoundFolio Card, string Label)[] upgradedItems =
                [
                    (MakeFolio(CardType.Attack, ThingsBoundFolio.FolioStamp.TwinPress, upgrade: true), "印章·复刻+ (1费 · 9×2 伤害)"),
                    (MakeFolio(CardType.Attack, ThingsBoundFolio.FolioStamp.Blotter, upgrade: true), "印章·墨蚀+ (1费 · 16伤+2虚弱易伤)"),
                    (MakeFolio(CardType.Skill, ThingsBoundFolio.FolioStamp.BrassClasp, upgrade: true), "印章·铜扣+ (1费 · 15格挡+2残影)"),
                    (MakeFolio(CardType.Power, ThingsBoundFolio.FolioStamp.LivingErrata, upgrade: true), "印章·勘误+ (0费 · 回合开始手牌升级)"),
                ];

                float[] colCenters = [230f, 583f, 937f, 1290f];
                List<NCard> upgCards = [];
                for (int i = 0; i < upgradedItems.Length; i++)
                {
                    NCard nCard = CreateNativeCardForRender(upgradedItems[i].Card);
                    nCard.Position = new Vector2(colCenters[i], 294f);
                    nCard.Scale = Vector2.One * 0.90f;
                    board.AddChild(nCard);
                    upgCards.Add(nCard);
                    AddBinderyLabel(board, upgradedItems[i].Label, new Vector2(colCenters[i] - 165f, 504f),
                        16, new Color("#7be08a"), new Vector2(330f, 26f), HorizontalAlignment.Center);
                }

                for (int f = 0; f < 2; f++)
                    await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
                foreach (NCard uc in upgCards)
                    uc.UpdateVisuals(PileType.Deck, CardPreviewMode.Normal);
                for (int f = 0; f < 3; f++)
                    await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
                await ToSignal(RenderingServer.Singleton, RenderingServer.SignalName.FramePostDraw);

                using (Image img = upgView.GetTexture().GetImage())
                    Assert(img.SavePng(Path.Combine(output, "bindery-cards-upgraded-zhs.png")) == Error.Ok,
                        "Save bindery-cards-upgraded-zhs.png");
                GD.Print("[RenderBindery] Saved bindery-cards-upgraded-zhs.png");

                upgView.QueueFree();
                await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
            }

            // =========================================================================
            // 5. Native Power Icon & HUD Showcase Board (1260x820)
            // =========================================================================
            RunState pwrRun = SetupJourneyActRun("render-bindery-powers").Run;
            var (_, _, cpPwr) = StartSimpleCombat(pwrRun);
            try
            {
                var pwrCtx = new ThrowingPlayerChoiceContext();
                await PowerCmd.Apply<ThingsMarginWardPower>(pwrCtx, cpPwr.Creature, ThingsMarginWardPower.DefaultBlockAmount, cpPwr.Creature, null);
                await PowerCmd.Apply<ThingsInkVolleyPower>(pwrCtx, cpPwr.Creature, ThingsInkVolleyPower.DefaultDamageAmount, cpPwr.Creature, null);
                await PowerCmd.Apply<ThingsLivingErrataPower>(pwrCtx, cpPwr.Creature, 1m, cpPwr.Creature, null);
                await PowerCmd.Apply<PlatingPower>(pwrCtx, cpPwr.Creature, ThingsBoundFolio.PlatingSealStacks, cpPwr.Creature, null);

                var pwrView = new SubViewport
                {
                    Size = new Vector2I(1260, 820),
                    Disable3D = true,
                    RenderTargetUpdateMode = SubViewport.UpdateMode.Always,
                };
                AddChild(pwrView);
                GetTree().Root.Size = pwrView.Size;

                var board = new Control { Size = pwrView.Size };
                pwrView.AddChild(board);
                board.AddChild(new ColorRect { Size = pwrView.Size, Color = new Color("#1d232b") });

                AddBinderyLabel(board, "旋转书库能力图标（3 项新增能力 + 1 项原版覆甲）· 原生 NPower / PowerAtlas 实机渲染",
                    new Vector2(32, 18), 23, new Color("#f2cf66"));
                AddBinderyLabel(board, "256px 详情大图", new Vector2(46, 68), 16, new Color("#aeb9c9"));
                AddBinderyLabel(board, "原生 1× HUD", new Vector2(236, 68), 16, new Color("#aeb9c9"));
                AddBinderyLabel(board, "2.2× 实机图标", new Vector2(352, 68), 16, new Color("#aeb9c9"));
                AddBinderyLabel(board, "能力名称与战斗词条说明", new Vector2(510, 68), 16, new Color("#aeb9c9"));

                (PowerModel Model, string Tag)[] powerRows =
                [
                    (cpPwr.Creature.GetPower<ThingsMarginWardPower>()!, "能力活字 #1 · 装订留白"),
                    (cpPwr.Creature.GetPower<ThingsInkVolleyPower>()!, "能力活字 #2 · 墨印齐鸣"),
                    (cpPwr.Creature.GetPower<ThingsLivingErrataPower>()!, "能力活字 #3 · 活字勘误"),
                    (cpPwr.Creature.GetPower<PlatingPower>()!, "能力活字 #4 · 原版机制（覆甲 4）"),
                ];

                PackedScene powerScene = GD.Load<PackedScene>("res://scenes/combat/power.tscn");
                for (int i = 0; i < powerRows.Length; i++)
                {
                    var row = powerRows[i];
                    float y = 114f + i * 168f;
                    board.AddChild(new ColorRect { Position = new Vector2(28, y + 154f), Size = new Vector2(1204, 1), Color = new Color("#333d4b") });

                    var bigTex = new TextureRect
                    {
                        ExpandMode = TextureRect.ExpandModeEnum.IgnoreSize,
                        StretchMode = TextureRect.StretchModeEnum.KeepAspectCentered,
                        CustomMinimumSize = new Vector2(128, 128),
                        Texture = row.Model.BigIcon,
                        Position = new Vector2(46, y + 12f),
                        Size = new Vector2(128, 128),
                    };
                    board.AddChild(bigTex);
                    bigTex.Size = new Vector2(128, 128);

                    NPower hud1x = powerScene.Instantiate<NPower>();
                    hud1x.Model = row.Model;
                    hud1x.Position = new Vector2(258, y + 54f);
                    board.AddChild(hud1x);

                    NPower hudZoom = powerScene.Instantiate<NPower>();
                    hudZoom.Model = row.Model;
                    hudZoom.Position = new Vector2(368, y + 32f);
                    hudZoom.Scale = Vector2.One * 2.2f;
                    board.AddChild(hudZoom);

                    AddBinderyLabel(board, $"{row.Model.Title.GetFormattedText()}  ·  {row.Tag}",
                        new Vector2(510, y + 16f), 21, new Color("#eee6ce"));

                    LocString smartLoc = row.Model.SmartDescription;
                    row.Model.DynamicVars.AddTo(smartLoc);
                    smartLoc.Add("Amount", row.Model.Amount);
                    smartLoc.Add("OnPlayer", true);
                    smartLoc.Add("IsMultiplayer", false);
                    smartLoc.Add("PlayerCount", 1);
                    smartLoc.Add("OwnerName", cpPwr.Character.Title);
                    AddBinderyRichText(board, smartLoc.GetFormattedText(),
                        new Vector2(510, y + 52f), new Vector2(710, 96f), 17, new Color("#cfd8e3"));
                }

                await ToSignal(GetTree().CreateTimer(0.65), SceneTreeTimer.SignalName.Timeout);
                await ToSignal(RenderingServer.Singleton, RenderingServer.SignalName.FramePostDraw);
                using (Image img = pwrView.GetTexture().GetImage())
                    Assert(img.SavePng(Path.Combine(output, "bindery-powers-zhs.png")) == Error.Ok,
                        "Save bindery-powers-zhs.png");
                GD.Print("[RenderBindery] Saved bindery-powers-zhs.png");

                pwrView.QueueFree();
                await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
            }
            finally
            {
                DeactivateSyntheticCombat();
            }
        }
        finally
        {
            if (atlasLoader != null)
                ResourceLoader.RemoveResourceFormatLoader(atlasLoader);
            SaveManager.Instance.SettingsSave.Language = "zhs";
            LocManager.Initialize();
        }
    }

    private async Task RenderBarAndSwitchboxAsync()
    {
        string? output = System.Environment.GetEnvironmentVariable("THINGS_PROBE_OUTPUT");
        if (string.IsNullOrWhiteSpace(output))
            return;
        Directory.CreateDirectory(output);

        Type? atlasLoaderType = typeof(ModelDb).Assembly.GetType("MegaCrit.Sts2.Core.Assets.AtlasResourceLoader");
        ResourceFormatLoader? atlasLoader = atlasLoaderType == null
            ? null
            : (ResourceFormatLoader)Activator.CreateInstance(atlasLoaderType)!;
        if (atlasLoader != null)
            ResourceLoader.AddResourceFormatLoader(atlasLoader, atFront: false);

        var uiFont = new SystemFont { FontNames = ["Microsoft YaHei"] };

        Label AddUiLabel(Control parent, string text, Vector2 pos, int size = 19, Color? color = null,
            Vector2? boxSize = null, HorizontalAlignment hAlign = HorizontalAlignment.Left)
        {
            var label = new Label
            {
                Text = text,
                Position = pos,
                HorizontalAlignment = hAlign,
                AutowrapMode = boxSize.HasValue ? TextServer.AutowrapMode.WordSmart : TextServer.AutowrapMode.Off,
            };
            if (boxSize.HasValue)
                label.Size = boxSize.Value;
            label.AddThemeFontOverride("font", uiFont);
            label.AddThemeFontSizeOverride("font_size", size);
            label.AddThemeColorOverride("font_color", color ?? new Color("#eee6ce"));
            parent.AddChild(label);
            return label;
        }

        RichTextLabel AddUiRichText(Control parent, string stsText, Vector2 pos, Vector2 size, int fontSize = 16,
            Color? defaultColor = null)
        {
            var rtl = new RichTextLabel
            {
                BbcodeEnabled = true,
                ScrollActive = false,
                FitContent = false,
                Position = pos,
                Size = size,
                Text = FormatStsBbCode(stsText),
            };
            rtl.AddThemeFontOverride("normal_font", uiFont);
            rtl.AddThemeFontSizeOverride("normal_font_size", fontSize);
            rtl.AddThemeColorOverride("default_color", defaultColor ?? new Color("#e6dfd0"));
            parent.AddChild(rtl);
            return rtl;
        }

        static Control AddPanelBox(Control parent, Vector2 pos, Vector2 size, Color fill, Color border, float borderW = 2f)
        {
            var outer = new ColorRect { Position = pos, Size = size, Color = border };
            parent.AddChild(outer);
            var inner = new ColorRect
            {
                Position = new Vector2(borderW, borderW),
                Size = size - new Vector2(borderW * 2f, borderW * 2f),
                Color = fill,
            };
            outer.AddChild(inner);
            return outer;
        }

        static NRelicInventoryHolder AddRelicHolderNode(Control parent, RelicModel model, Vector2 pos)
        {
            NRelicInventoryHolder holder = GD.Load<PackedScene>("res://scenes/relics/relic_inventory_holder.tscn")
                .Instantiate<NRelicInventoryHolder>();
            typeof(NRelicInventoryHolder).GetField("_model", BindingFlags.NonPublic | BindingFlags.Instance)!
                .SetValue(holder, model);
            holder.Position = pos;
            parent.AddChild(holder);
            return holder;
        }

        static Control AddNativePotionNode(Control parent, PotionModel model, Vector2 pos, float frameSize = 80f)
        {
            var frame = new Control
            {
                Position = pos,
                Size = new Vector2(frameSize, frameSize),
                CustomMinimumSize = new Vector2(frameSize, frameSize),
            };
            parent.AddChild(frame);
            var center = new CenterContainer { Size = new Vector2(frameSize, frameSize) };
            center.SetAnchorsAndOffsetsPreset(Control.LayoutPreset.FullRect);
            frame.AddChild(center);

            NPotion nPotion = GD.Load<PackedScene>("res://scenes/potions/potion.tscn").Instantiate<NPotion>();
            nPotion.Model = model;
            nPotion.CustomMinimumSize = new Vector2(frameSize, frameSize);
            nPotion.PivotOffset = new Vector2(frameSize * 0.5f, frameSize * 0.5f);
            center.AddChild(nPotion);
            return frame;
        }

        try
        {
            // =========================================================================
            // 1. 6 Native 1920x1080 NEventLayout Screens (Bar Car x4 + Switchbox x2)
            // =========================================================================
            var eventView = new SubViewport
            {
                Size = new Vector2I(1920, 1080),
                Disable3D = true,
                RenderTargetUpdateMode = SubViewport.UpdateMode.Always,
            };
            AddChild(eventView);
            GetTree().Root.Size = eventView.Size;

            async Task CaptureEventLayout(
                string fileName,
                string lang,
                int expectedOpts,
                Func<Player, RunState, ThingsJourneyActMap, Task<EventModel>> setup)
            {
                SaveManager.Instance.SettingsSave.Language = lang;
                LocManager.Initialize();
                var (run, _, map) = SetupJourneyActRun($"render-bs-{fileName}");
                Player p = run.Players[0];
                p.Gold = 180;
                EventModel model = await setup(p, run, map);

                var world = new Control { Size = eventView.Size };
                eventView.AddChild(world);
                world.AddChild(new ColorRect { Size = eventView.Size, Color = Colors.Black });
                NEventLayout layout = GD.Load<PackedScene>(NEventLayout.defaultScenePath).Instantiate<NEventLayout>();
                world.AddChild(layout);
                layout.SetEvent(model);
                if (model.Node == null)
                    model.SetNode(layout);
                model.OnRoomEnter();
                layout.SetTitle(model.Title.GetFormattedText());
                model.DynamicVars.AddTo(model.Description!);
                layout.SetDescription(model.Description!.GetFormattedText());
                layout.AddOptions(model.CurrentOptions);
                layout.OnSetupComplete();

                await ToSignal(GetTree().CreateTimer(2.4), SceneTreeTimer.SignalName.Timeout);
                await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
                await ToSignal(RenderingServer.Singleton, RenderingServer.SignalName.FramePostDraw);

                var opts = layout.OptionButtons.ToList();
                Assert(opts.Count == expectedOpts,
                    $"RenderBarSwitchbox {fileName} ({lang}) rendered {expectedOpts} options (got {opts.Count})");
                float bottomY = opts[^1].GlobalPosition.Y + opts[^1].Size.Y;
                Assert(bottomY <= 1048f, $"RenderBarSwitchbox {fileName} ({lang}) bottomY={bottomY:F1} fits in 1080p");

                using Image img = eventView.GetTexture().GetImage();
                Assert(img.SavePng(Path.Combine(output, fileName)) == Error.Ok, $"Save {fileName}");
                GD.Print($"[RenderBarSwitchbox] Saved {fileName} (opts={opts.Count}, bottomY={bottomY:F1})");

                world.QueueFree();
                await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
            }

            await CaptureEventLayout("bar-event-initial-zhs.png", "zhs", 2, (p, run, _) =>
                Task.FromResult<EventModel>(BeginEventForPlayer<ThingsStarlightBarCar>(p, run)));
            await CaptureEventLayout("bar-event-initial-eng.png", "eng", 2, (p, run, _) =>
                Task.FromResult<EventModel>(BeginEventForPlayer<ThingsStarlightBarCar>(p, run)));
            await CaptureEventLayout("bar-event-choose_base-zhs.png", "zhs", 3, async (p, run, _) =>
            {
                var ev = BeginEventForPlayer<ThingsStarlightBarCar>(p, run);
                await ev.CurrentOptions[0].Chosen(); // MIX_COCKTAIL -> CHOOSE_BASE
                return ev;
            });
            await CaptureEventLayout("bar-event-choose_garnish-zhs.png", "zhs", 3, async (p, run, _) =>
            {
                var ev = BeginEventForPlayer<ThingsStarlightBarCar>(p, run);
                await ev.CurrentOptions[0].Chosen(); // MIX_COCKTAIL -> CHOOSE_BASE
                await ev.CurrentOptions[0].Chosen(); // SUN_RUM -> CHOOSE_GARNISH
                return ev;
            });

            static EventModel PrepareUnlockedSwitchbox(Player p, RunState run, ThingsJourneyActMap map)
            {
                JourneyRailwayPlan plan = map.RailwayPlan;
                MapCoord start = plan.StationCoords.First(c => c.row >= plan.StartRow);
                run.AddVisitedMapCoord(start);
                MapPoint startPt = map.GetPoint(start)!;
                List<MapPoint> ahead = startPt.Children.Where(c => c.PointType != MapPointType.Boss && c.CanBeModified).ToList();
                if (ahead.Count < 2)
                {
                    ahead = map.GetAllMapPoints()
                        .Where(mp => mp.coord.row > start.row && mp.PointType != MapPointType.Boss && mp.CanBeModified)
                        .Take(3)
                        .ToList();
                }
                if (ahead.Count >= 1) ahead[0].PointType = MapPointType.Monster;
                if (ahead.Count >= 2) ahead[1].PointType = MapPointType.Elite;
                return BeginEventForPlayer<ThingsSeaSignalSwitchbox>(p, run);
            }

            await CaptureEventLayout("switchbox-event-initial-zhs.png", "zhs", 3, (p, run, map) =>
                Task.FromResult(PrepareUnlockedSwitchbox(p, run, map)));
            await CaptureEventLayout("switchbox-event-initial-eng.png", "eng", 3, (p, run, map) =>
                Task.FromResult(PrepareUnlockedSwitchbox(p, run, map)));

            eventView.QueueFree();
            await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);

            SaveManager.Instance.SettingsSave.Language = "zhs";
            LocManager.Initialize();

            // =========================================================================
            // 2. Native NRelic & NRelicInventoryHolder Showcase Board (1320x580)
            // =========================================================================
            {
                RunState relRun = SetupJourneyActRun("render-bs-relics").Run;
                Player rp = relRun.Players[0];

                var relView = new SubViewport
                {
                    Size = new Vector2I(1320, 580),
                    Disable3D = true,
                    RenderTargetUpdateMode = SubViewport.UpdateMode.Always,
                };
                AddChild(relView);
                GetTree().Root.Size = relView.Size;

                var board = new Control { Size = relView.Size };
                relView.AddChild(board);
                board.AddChild(new ColorRect { Size = relView.Size, Color = new Color("#191f28") });
                AddUiLabel(board, "海上信号楼与扳道闸 · 2 件新增事件遗物（原生 NRelic / 遗物栏组件实机渲染）",
                    new Vector2(32, 18), 23, new Color("#f2cf66"));
                AddUiLabel(board, "256px 大图", new Vector2(64, 66), 15, new Color("#aeb9c9"));
                AddUiLabel(board, "常态栏位", new Vector2(226, 66), 15, new Color("#aeb9c9"));
                AddUiLabel(board, "高亮聚焦", new Vector2(342, 66), 15, new Color("#aeb9c9"));
                AddUiLabel(board, "状态切换", new Vector2(458, 66), 15, new Color("#aeb9c9"));
                AddUiLabel(board, "遗物名称、效果与风味文本", new Vector2(590, 66), 15, new Color("#aeb9c9"));

                var ticketNorm = (ThingsOverrunTicket)ModelDb.Relic<ThingsOverrunTicket>().ToMutable();
                ticketNorm.Owner = rp;
                var ticketFocus = (ThingsOverrunTicket)ModelDb.Relic<ThingsOverrunTicket>().ToMutable();
                ticketFocus.Owner = rp;
                var ticketUsed = (ThingsOverrunTicket)ModelDb.Relic<ThingsOverrunTicket>().ToMutable();
                ticketUsed.Owner = rp;
                typeof(ThingsOverrunTicket).GetProperty(nameof(ThingsOverrunTicket.RemainingCombats))!
                    .SetValue(ticketUsed, 0);

                var timeNorm = (ThingsStarRailTimetable)ModelDb.Relic<ThingsStarRailTimetable>().ToMutable();
                timeNorm.Owner = rp;
                var timeFocus = (ThingsStarRailTimetable)ModelDb.Relic<ThingsStarRailTimetable>().ToMutable();
                timeFocus.Owner = rp;
                var timeActive = (ThingsStarRailTimetable)ModelDb.Relic<ThingsStarRailTimetable>().ToMutable();
                timeActive.Owner = rp;
                typeof(ThingsStarRailTimetable).GetProperty(nameof(ThingsStarRailTimetable.PendingTurnOneDraw))!
                    .SetValue(timeActive, true);

                (RelicModel Big, RelicModel Norm, RelicModel Focus, RelicModel StateAlt, string StateCaption, string Tag)[] relRows =
                [
                    (ticketNorm, ticketNorm, ticketFocus, ticketUsed, "已耗尽 (0)", "红闸衍生 · 计数型风险回报遗物"),
                    (timeNorm, timeNorm, timeFocus, timeActive, "回廊就绪", "金闸衍生 · 铁路/回廊双轨收益遗物"),
                ];

                List<NRelicInventoryHolder> focusList = [];
                for (int i = 0; i < relRows.Length; i++)
                {
                    var row = relRows[i];
                    float y = 104f + i * 228f;
                    AddPanelBox(board, new Vector2(28, y), new Vector2(1264, 206), new Color("#202834"), new Color("#384354"), 2f);
                    var bigRelicImg = new TextureRect
                    {
                        ExpandMode = TextureRect.ExpandModeEnum.IgnoreSize,
                        StretchMode = TextureRect.StretchModeEnum.KeepAspectCentered,
                        Texture = row.Big.BigIcon,
                        Position = new Vector2(46, y + 36f),
                        Size = new Vector2(132, 132),
                    };
                    board.AddChild(bigRelicImg);
                    bigRelicImg.Size = new Vector2(132, 132);
                    AddRelicHolderNode(board, row.Norm, new Vector2(222, y + 66f));
                    NRelicInventoryHolder fHolder = AddRelicHolderNode(board, row.Focus, new Vector2(338, y + 66f));
                    focusList.Add(fHolder);
                    AddRelicHolderNode(board, row.StateAlt, new Vector2(454, y + 66f));
                    AddUiLabel(board, row.StateCaption, new Vector2(422, y + 154f), 14, new Color("#9fb0c5"),
                        new Vector2(140, 22), HorizontalAlignment.Center);

                    AddUiLabel(board, $"{row.Big.Title.GetFormattedText()}  ·  {row.Tag}",
                        new Vector2(590, y + 18f), 21, new Color("#f5ebd2"));
                    AddUiRichText(board, row.Big.DynamicDescription.GetFormattedText(),
                        new Vector2(590, y + 54f), new Vector2(680, 92f), 17, new Color("#d9e1ec"));
                    AddUiLabel(board, row.Big.Flavor.GetFormattedText(),
                        new Vector2(590, y + 152f), 14, new Color("#8e9db2"), new Vector2(680, 44f));
                }

                await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
                foreach (NRelicInventoryHolder fh in focusList)
                    typeof(NRelicInventoryHolder).GetMethod("OnFocus", BindingFlags.NonPublic | BindingFlags.Instance)!.Invoke(fh, null);
                await ToSignal(GetTree().CreateTimer(0.45), SceneTreeTimer.SignalName.Timeout);
                await ToSignal(RenderingServer.Singleton, RenderingServer.SignalName.FramePostDraw);

                using (Image img = relView.GetTexture().GetImage())
                    Assert(img.SavePng(Path.Combine(output, "bar-switchbox-relics-zhs.png")) == Error.Ok,
                        "Save bar-switchbox-relics-zhs.png");
                GD.Print("[RenderBarSwitchbox] Saved bar-switchbox-relics-zhs.png");

                relView.QueueFree();
                await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
            }

            // =========================================================================
            // 3. Native NPotion Showcase Board: Signal Smoke + All 12 Custom Cocktails (1580x1160)
            // =========================================================================
            {
                var potView = new SubViewport
                {
                    Size = new Vector2I(1580, 1160),
                    Disable3D = true,
                    RenderTargetUpdateMode = SubViewport.UpdateMode.Always,
                };
                AddChild(potView);
                GetTree().Root.Size = potView.Size;

                var board = new Control { Size = potView.Size };
                potView.AddChild(board);
                board.AddChild(new ColorRect { Size = potView.Size, Color = new Color("#171d26") });
                AddUiLabel(board, "星海吧台与海上信号楼 · 全部 13 瓶新增事件药水（原生 NPotion / PotionAtlas 实机渲染）",
                    new Vector2(32, 18), 23, new Color("#f2cf66"));

                // Top banner: Signal Smoke Potion (Switchbox Blue Lever derivative)
                PotionModel smoke = ModelDb.Potion<ThingsSignalSmokePotion>().ToMutable();
                AddPanelBox(board, new Vector2(32, 62), new Vector2(1516, 152), new Color("#1f2733"), new Color("#427285"), 2f);
                var smokeBig = new TextureRect
                {
                    ExpandMode = TextureRect.ExpandModeEnum.IgnoreSize,
                    StretchMode = TextureRect.StretchModeEnum.KeepAspectCentered,
                    Texture = smoke.LargeImage,
                    Position = new Vector2(54, 78),
                    Size = new Vector2(120, 120),
                };
                board.AddChild(smokeBig);
                smokeBig.Size = new Vector2(120, 120);
                AddNativePotionNode(board, smoke, new Vector2(204, 98), 80f);
                AddUiLabel(board, $"{smoke.Title.GetFormattedText()}  ·  海上信号楼蓝闸专属事件药水（EventPotionPool）",
                    new Vector2(316, 82), 21, new Color("#8ce0ec"));
                AddUiRichText(board, smoke.DynamicDescription.GetFormattedText(),
                    new Vector2(316, 120), new Vector2(1200, 74f), 18, new Color("#dde6f0"));

                // 3x4 Grid of all 12 modular cocktails
                (string RowTitle, Color Accent, PotionModel[] Items)[] cocktailRows =
                [
                    ("烈日朗姆基酒 · 获得 2 点能量", new Color("#f7b249"),
                    [
                        ModelDb.Potion<ThingsCocktailRumChili>().ToMutable(),
                        ModelDb.Potion<ThingsCocktailRumIce>().ToMutable(),
                        ModelDb.Potion<ThingsCocktailRumSugar>().ToMutable(),
                        ModelDb.Potion<ThingsCocktailRumHoney>().ToMutable(),
                    ]),
                    ("潮汐金酒基酒 · 获得 20 点格挡", new Color("#5fdbe8"),
                    [
                        ModelDb.Potion<ThingsCocktailGinChili>().ToMutable(),
                        ModelDb.Potion<ThingsCocktailGinIce>().ToMutable(),
                        ModelDb.Potion<ThingsCocktailGinSugar>().ToMutable(),
                        ModelDb.Potion<ThingsCocktailGinHoney>().ToMutable(),
                    ]),
                    ("深潜苦艾基酒 · 抽 4 张牌", new Color("#7ee898"),
                    [
                        ModelDb.Potion<ThingsCocktailAbsintheChili>().ToMutable(),
                        ModelDb.Potion<ThingsCocktailAbsintheIce>().ToMutable(),
                        ModelDb.Potion<ThingsCocktailAbsintheSugar>().ToMutable(),
                        ModelDb.Potion<ThingsCocktailAbsintheHoney>().ToMutable(),
                    ]),
                ];

                float cardW = 366f;
                float cardH = 248f;
                float gapX = 17f;
                for (int r = 0; r < cocktailRows.Length; r++)
                {
                    var row = cocktailRows[r];
                    float rowY = 236f + r * 304f;
                    AddUiLabel(board, row.RowTitle, new Vector2(36, rowY), 19, row.Accent);
                    for (int c = 0; c < row.Items.Length; c++)
                    {
                        PotionModel pot = row.Items[c];
                        float cx = 32f + c * (cardW + gapX);
                        float cy = rowY + 32f;
                        AddPanelBox(board, new Vector2(cx, cy), new Vector2(cardW, cardH), new Color("#202834"), new Color("#364253"), 2f);

                        var bigIcon = new TextureRect
                        {
                            ExpandMode = TextureRect.ExpandModeEnum.IgnoreSize,
                            StretchMode = TextureRect.StretchModeEnum.KeepAspectCentered,
                            Texture = pot.LargeImage,
                            Position = new Vector2(cx + 16f, cy + 16f),
                            Size = new Vector2(104, 104),
                        };
                        board.AddChild(bigIcon);
                        bigIcon.Size = new Vector2(104, 104);

                        AddNativePotionNode(board, pot, new Vector2(cx + 132f, cy + 28f), 80f);
                        AddUiLabel(board, "原生栏位", new Vector2(cx + 132f, cy + 108f), 13, new Color("#91a2b8"),
                            new Vector2(80, 18), HorizontalAlignment.Center);

                        AddUiLabel(board, pot.Title.GetFormattedText(), new Vector2(cx + 220f, cy + 26f),
                            17, new Color("#f4ead0"), new Vector2(134, 86f));
                        AddUiRichText(board, pot.DynamicDescription.GetFormattedText(),
                            new Vector2(cx + 16f, cy + 134f), new Vector2(cardW - 32f, 104f), 15, new Color("#d5dfeb"));
                    }
                }

                await ToSignal(GetTree().CreateTimer(0.5), SceneTreeTimer.SignalName.Timeout);
                await ToSignal(RenderingServer.Singleton, RenderingServer.SignalName.FramePostDraw);

                using (Image img = potView.GetTexture().GetImage())
                    Assert(img.SavePng(Path.Combine(output, "bar-switchbox-potions-all13-zhs.png")) == Error.Ok,
                        "Save bar-switchbox-potions-all13-zhs.png");
                GD.Print("[RenderBarSwitchbox] Saved bar-switchbox-potions-all13-zhs.png");

                potView.QueueFree();
                await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
            }

            // =========================================================================
            // 4. Native NNormalMapPoint Live Map-Mutation Showcase Board (1160x620)
            // =========================================================================
            {
                var mapView = new SubViewport
                {
                    Size = new Vector2I(1160, 620),
                    Disable3D = true,
                    RenderTargetUpdateMode = SubViewport.UpdateMode.Always,
                };
                AddChild(mapView);
                GetTree().Root.Size = mapView.Size;

                var mapHarmony = new Harmony("Things.Switchbox.MapPointRender");
                _probeMapScreen = new NMapScreen();
                mapHarmony.Patch(
                    AccessTools.PropertyGetter(typeof(NMapScreen), nameof(NMapScreen.Instance)),
                    prefix: new HarmonyMethod(typeof(DepthsProbeNode), nameof(GetProbeMapScreenInstance)));

                try
                {
                    var (mapRun, _, _) = SetupJourneyActRun("render-switchbox-map-mut");
                    var root = new Control { Size = mapView.Size };
                    mapView.AddChild(root);
                    root.AddChild(new ColorRect { Size = mapView.Size, Color = new Color("#171c24") });
                    AddUiLabel(root, "海上信号楼与扳道闸 · 原生地图节点实时改写对比（NNormalMapPoint 实机渲染）",
                        new Vector2(30, 18), 22, new Color("#f2cf66"));

                    void PlaceNode(MapPoint pt, Vector2 center, float scale)
                    {
                        NNormalMapPoint node = NNormalMapPoint.Create(pt, _probeMapScreen!, mapRun);
                        root.AddChild(node);
                        node.State = MapPointState.Travelable;
                        Vector2 ptSize = node.Size.X > 1f ? node.Size : new Vector2(56f, 56f);
                        node.PivotOffset = ptSize * 0.5f;
                        node.Scale = Vector2.One * scale;
                        node.Position = center - ptSize * 0.5f;
                    }

                    // Row 1: Red Lever (2x Monster -> RestSite + Treasure)
                    AddPanelBox(root, new Vector2(30, 68), new Vector2(1100, 248), ThingsJourney.JourneyMapBgColor, new Color("#a84840"), 3f);
                    AddUiLabel(root, "拉动红闸（改道快车）：前方 2 处普通怪物节点 → 1 处营火 + 1 处宝箱，并获得遗物「超速罚单」",
                        new Vector2(52, 82), 19, new Color("#5a1f1b"));
                    AddPanelBox(root, new Vector2(68, 124), new Vector2(390, 168), new Color("#d8cbb1"), new Color("#8c7a62"), 2f);
                    AddPanelBox(root, new Vector2(642, 124), new Vector2(452, 168), new Color("#e2d4b5"), new Color("#b86b35"), 3f);
                    PlaceNode(new MapPoint(1, 3) { PointType = MapPointType.Monster }, new Vector2(190, 184), 1.75f);
                    PlaceNode(new MapPoint(3, 3) { PointType = MapPointType.Monster }, new Vector2(336, 184), 1.75f);
                    AddUiLabel(root, "改写前：普通怪物 × 2", new Vector2(68, 258), 16, new Color("#3c2f23"),
                        new Vector2(390, 26), HorizontalAlignment.Center);
                    AddUiLabel(root, "━━▶", new Vector2(468, 180), 34, new Color("#7a2c24"),
                        new Vector2(164, 42), HorizontalAlignment.Center);
                    AddUiLabel(root, "实时刷新地图图标", new Vector2(468, 224), 15, new Color("#4d3c2c"),
                        new Vector2(164, 24), HorizontalAlignment.Center);
                    PlaceNode(new MapPoint(1, 5) { PointType = MapPointType.RestSite }, new Vector2(786, 184), 1.75f);
                    PlaceNode(new MapPoint(3, 5) { PointType = MapPointType.Treasure }, new Vector2(950, 184), 1.75f);
                    AddUiLabel(root, "改写后：营火 + 宝箱（读档持久化）", new Vector2(642, 258), 16, new Color("#6e3310"),
                        new Vector2(452, 26), HorizontalAlignment.Center);

                    // Row 2: Blue Lever (1x Elite -> Treasure)
                    AddPanelBox(root, new Vector2(30, 342), new Vector2(1100, 248), ThingsJourney.JourneyMapBgColor, new Color("#3c7b96"), 3f);
                    AddUiLabel(root, "扣下蓝闸（绕行信号）：前方 1 处精英节点 → 宝箱，并获得事件药水「信号烟雾弹」",
                        new Vector2(52, 356), 19, new Color("#17475e"));
                    AddPanelBox(root, new Vector2(68, 398), new Vector2(390, 168), new Color("#d8cbb1"), new Color("#8c7a62"), 2f);
                    AddPanelBox(root, new Vector2(642, 398), new Vector2(452, 168), new Color("#e2d4b5"), new Color("#327894"), 3f);
                    PlaceNode(new MapPoint(2, 4) { PointType = MapPointType.Elite }, new Vector2(263, 458), 1.85f);
                    AddUiLabel(root, "改写前：精英遭遇 × 1", new Vector2(68, 532), 16, new Color("#3c2f23"),
                        new Vector2(390, 26), HorizontalAlignment.Center);
                    AddUiLabel(root, "━━▶", new Vector2(468, 454), 34, new Color("#1e5b78"),
                        new Vector2(164, 42), HorizontalAlignment.Center);
                    AddUiLabel(root, "跳过精英拿宝藏", new Vector2(468, 498), 15, new Color("#4d3c2c"),
                        new Vector2(164, 24), HorizontalAlignment.Center);
                    PlaceNode(new MapPoint(2, 6) { PointType = MapPointType.Treasure }, new Vector2(868, 458), 1.85f);
                    AddUiLabel(root, "改写后：宝箱房（保护已贴任务节点）", new Vector2(642, 532), 16, new Color("#17475e"),
                        new Vector2(452, 26), HorizontalAlignment.Center);

                    for (int f = 0; f < 3; f++)
                        await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
                    await ToSignal(RenderingServer.Singleton, RenderingServer.SignalName.FramePostDraw);

                    using (Image img = mapView.GetTexture().GetImage())
                        Assert(img.SavePng(Path.Combine(output, "switchbox-map-mutation-zhs.png")) == Error.Ok,
                            "Save switchbox-map-mutation-zhs.png");
                    GD.Print("[RenderBarSwitchbox] Saved switchbox-map-mutation-zhs.png");

                    root.QueueFree();
                    await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
                }
                finally
                {
                    mapHarmony.UnpatchAll(mapHarmony.Id);
                    _probeMapScreen?.Free();
                    _probeMapScreen = null;
                }

                mapView.QueueFree();
                await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
            }
        }
        finally
        {
            if (atlasLoader != null)
                ResourceLoader.RemoveResourceFormatLoader(atlasLoader);
            SaveManager.Instance.SettingsSave.Language = "zhs";
            LocManager.Initialize();
        }
    }

    private async Task RenderVanillaFlavorBatchAsync()
    {
        string? output = System.Environment.GetEnvironmentVariable("THINGS_PROBE_OUTPUT");
        if (string.IsNullOrWhiteSpace(output))
            return;
        Directory.CreateDirectory(output);

        PackedScene layoutScene = ResourceLoader.Load<PackedScene>("res://scenes/events/default_event_layout.tscn");
        var eventView = new SubViewport
        {
            Size = new Vector2I(1920, 1080),
            Disable3D = true,
            RenderTargetUpdateMode = SubViewport.UpdateMode.Always,
        };
        AddChild(eventView);
        GetTree().Root.Size = eventView.Size;

        try
        {
            async Task CaptureEvent(string fileName, string lang, int expectedOpts, bool journeyAct, int playerCount, Func<Player, RunState, ThingsJourneyActMap?, Task<EventModel>> setup)
            {
                SaveManager.Instance.SettingsSave.Language = lang;
                LocManager.Initialize();

                RunState run;
                ThingsJourneyActMap? jMap = null;
                if (journeyAct)
                {
                    var jr = SetupJourneyActRun($"render-vb-{fileName}-{lang}", playerCount);
                    run = jr.Run;
                    jMap = jr.Map;
                }
                else
                {
                    run = SetupTestRun($"render-vb-{fileName}-{lang}", playerCount);
                }

                Player p = run.Players[0];
                EventModel model = await setup(p, run, jMap);

                var world = new Control { Size = eventView.Size };
                eventView.AddChild(world);
                var layout = layoutScene.Instantiate<NEventLayout>();
                world.AddChild(layout);
                layout.SetEvent(model);
                if (model.Node == null)
                    model.SetNode(layout);
                model.OnRoomEnter();
                layout.SetTitle(model.Title.GetFormattedText());
                model.DynamicVars.AddTo(model.Description!);
                layout.SetDescription(model.Description!.GetFormattedText());
                layout.AddOptions(model.CurrentOptions);
                layout.OnSetupComplete();

                await ToSignal(GetTree().CreateTimer(2.4), SceneTreeTimer.SignalName.Timeout);
                await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
                await ToSignal(RenderingServer.Singleton, RenderingServer.SignalName.FramePostDraw);

                var opts = layout.OptionButtons.ToList();
                Assert(opts.Count == expectedOpts,
                    $"RenderVanillaBatch {fileName} ({lang}) rendered {expectedOpts} options (got {opts.Count})");
                float bottomY = opts[^1].GlobalPosition.Y + opts[^1].Size.Y;
                Assert(bottomY <= 1048f, $"RenderVanillaBatch {fileName} ({lang}) bottomY={bottomY:F1} fits in 1080p");

                using Image img = eventView.GetTexture().GetImage();
                Assert(img.SavePng(Path.Combine(output, fileName)) == Error.Ok, $"Save {fileName}");
                GD.Print($"[RenderVanillaBatch] Saved {fileName} (opts={opts.Count}, bottomY={bottomY:F1})");

                world.QueueFree();
                await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
            }

            await CaptureEvent("diving-bell-initial-zhs.png", "zhs", 2, false, 1, (p, run, _) =>
                Task.FromResult<EventModel>(BeginEventForPlayer<ThingsDivingBell>(p, run)));
            await CaptureEvent("diving-bell-depth1-zhs.png", "zhs", 2, false, 1, async (p, run, _) =>
            {
                var ev = BeginEventForPlayer<ThingsDivingBell>(p, run);
                await ev.CurrentOptions[1].Chosen();
                return ev;
            });
            await CaptureEvent("one-item-curio-initial-zhs.png", "zhs", 3, false, 1, (p, run, _) =>
            {
                p.Gold = 260;
                CardModel upg = p.Deck.Cards.First(c => c.IsUpgradable && c.IsRemovable);
                CardCmd.Upgrade(upg);
                return Task.FromResult<EventModel>(BeginEventForPlayer<ThingsOneItemCurio>(p, run));
            });
            await CaptureEvent("sunken-postbox-solo-zhs.png", "zhs", 2, true, 1, async (p, run, _) =>
            {
                await CardPileCmd.Add(run.CreateCard(ModelDb.Card<PommelStrike>(), p), PileType.Deck);
                return BeginEventForPlayer<ThingsSunkenPostbox>(p, run);
            });
            await CaptureEvent("sunken-postbox-coop-zhs.png", "zhs", 2, true, 2, (p, run, _) =>
                Task.FromResult<EventModel>(BeginEventForPlayer<ThingsSunkenPostbox>(p, run)));
            await CaptureEvent("weightless-scale-initial-zhs.png", "zhs", 2, true, 1, async (p, run, _) =>
            {
                await CardPileCmd.Add(run.CreateCard(ModelDb.Card<Bash>(), p), PileType.Deck);
                return BeginEventForPlayer<ThingsWeightlessScale>(p, run);
            });
            await CaptureEvent("train-auction-initial-zhs.png", "zhs", 2, true, 1, (p, run, _) =>
            {
                p.Gold = 320;
                return Task.FromResult<EventModel>(BeginEventForPlayer<ThingsTrainAuction>(p, run));
            });
            await CaptureEvent("train-auction-bidding-zhs.png", "zhs", 2, true, 1, async (p, run, _) =>
            {
                p.Gold = 400;
                // Pick a deterministic seed where the rival raises on Round 0 so we showcase live bidding!
                for (int attempt = 0; attempt < 16; attempt++)
                {
                    var jr = SetupJourneyActRun($"render-ta-bid-{attempt}");
                    jr.Run.Players[0].Gold = 400;
                    var ev = BeginEventForPlayer<ThingsTrainAuction>(jr.Run.Players[0], jr.Run);
                    await ev.CurrentOptions[0].Chosen();
                    if (!ev.IsFinished)
                        return ev;
                }
                return BeginEventForPlayer<ThingsTrainAuction>(p, run);
            });
            await CaptureEvent("corridor-auction-initial-zhs.png", "zhs", 2, true, 1, (p, run, _) =>
            {
                p.Gold = 320;
                return Task.FromResult<EventModel>(BeginEventForPlayer<ThingsCorridorAuction>(p, run));
            });
            await CaptureEvent("switchbox-trimmed-initial-zhs.png", "zhs", 3, true, 1, (p, run, map) =>
            {
                JourneyRailwayPlan plan = map!.RailwayPlan;
                MapCoord start = plan.StationCoords.First(c => c.row >= plan.StartRow);
                run.AddVisitedMapCoord(start);
                List<MapPoint> ahead = map.GetAllMapPoints()
                    .Where(mp => mp.coord.row > start.row && mp.PointType != MapPointType.Boss && mp.CanBeModified)
                    .Take(3)
                    .ToList();
                if (ahead.Count >= 1) ahead[0].PointType = MapPointType.Monster;
                if (ahead.Count >= 2) ahead[1].PointType = MapPointType.Elite;
                return Task.FromResult<EventModel>(BeginEventForPlayer<ThingsSeaSignalSwitchbox>(p, run));
            });
        }
        finally
        {
            eventView.QueueFree();
            await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
            SaveManager.Instance.SettingsSave.Language = "zhs";
            LocManager.Initialize();
        }
    }

    private async Task RenderNonTemplateBatchAsync()
    {
        string? output = System.Environment.GetEnvironmentVariable("THINGS_PROBE_OUTPUT");
        if (string.IsNullOrWhiteSpace(output))
            return;
        Directory.CreateDirectory(output);

        PackedScene layoutScene = ResourceLoader.Load<PackedScene>("res://scenes/events/default_event_layout.tscn");
        var eventView = new SubViewport
        {
            Size = new Vector2I(1920, 1080),
            Disable3D = true,
            RenderTargetUpdateMode = SubViewport.UpdateMode.Always,
        };
        AddChild(eventView);
        GetTree().Root.Size = eventView.Size;

        try
        {
            async Task CaptureCustom(string fileName, string lang, int expectedOpts, Func<Task<EventModel>> setup)
            {
                SaveManager.Instance.SettingsSave.Language = lang;
                LocManager.Initialize();

                EventModel model = await setup();

                var world = new Control { Size = eventView.Size };
                eventView.AddChild(world);
                var layout = layoutScene.Instantiate<NEventLayout>();
                world.AddChild(layout);
                layout.SetEvent(model);
                if (model.Node == null)
                    model.SetNode(layout);
                model.OnRoomEnter();
                layout.SetTitle(model.Title.GetFormattedText());
                model.DynamicVars.AddTo(model.Description!);
                layout.SetDescription(model.Description!.GetFormattedText());
                layout.AddOptions(model.CurrentOptions);
                layout.OnSetupComplete();

                await ToSignal(GetTree().CreateTimer(2.4), SceneTreeTimer.SignalName.Timeout);
                await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
                await ToSignal(RenderingServer.Singleton, RenderingServer.SignalName.FramePostDraw);

                var opts = layout.OptionButtons.ToList();
                Assert(opts.Count == expectedOpts,
                    $"RenderNonTemplateBatch {fileName} ({lang}) rendered {expectedOpts} options (got {opts.Count})");
                if (opts.Count > 0)
                {
                    float bottomY = opts[^1].GlobalPosition.Y + opts[^1].Size.Y;
                    Assert(bottomY <= 1048f, $"RenderNonTemplateBatch {fileName} ({lang}) bottomY={bottomY:F1} fits in 1080p");
                    GD.Print($"[RenderNonTemplateBatch] Saved {fileName} (opts={opts.Count}, bottomY={bottomY:F1})");
                }
                else
                {
                    GD.Print($"[RenderNonTemplateBatch] Saved {fileName} (finished reveal page)");
                }

                using Image img = eventView.GetTexture().GetImage();
                Assert(img.SavePng(Path.Combine(output, fileName)) == Error.Ok, $"Save {fileName}");

                world.QueueFree();
                await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
            }

            await CaptureCustom("tidal-smuggler-tunnel-initial-zhs.png", "zhs", 3, () =>
            {
                RunState run = SetupCustomActRun("render-nt-tunnel-init", ModelDb.Act<Underdocks>().ToMutable(), withMap: true);
                MapPoint pt = run.Map!.GetAllMapPoints().First(p => p.coord.row >= 2 && p.Children.Count >= 2
                    && run.Map.GetAllMapPoints().Count(n => n.coord.row == p.coord.row + 1 && n.PointType != MapPointType.Boss) > p.Children.Count);
                run.AddVisitedMapCoord(pt.coord);
                return Task.FromResult<EventModel>(BeginEventForPlayer<ThingsTidalSmugglerTunnel>(run.Players[0], run));
            });

            await CaptureCustom("three-lying-crows-initial-zhs.png", "zhs", 4, () =>
            {
                RunState run = SetupCustomActRun("render-nt-crows-solo", ModelDb.Act<Overgrowth>().ToMutable(), playerCount: 1);
                return Task.FromResult<EventModel>(BeginEventForPlayer<ThingsThreeLyingCrows>(run.Players[0], run));
            });

            await CaptureCustom("three-lying-crows-coop-zhs.png", "zhs", 4, () =>
            {
                RunState run = SetupCustomActRun("render-nt-crows-coop", ModelDb.Act<Overgrowth>().ToMutable(), playerCount: 2);
                return Task.FromResult<EventModel>(BeginEventForPlayer<ThingsThreeLyingCrows>(run.Players[0], run));
            });

            await CaptureCustom("silent-banquet-initial-zhs.png", "zhs", 2, () =>
            {
                RunState run = SetupCustomActRun("render-nt-banquet-init", ModelDb.Act<Overgrowth>().ToMutable(), playerCount: 3);
                return Task.FromResult<EventModel>(BeginEventForPlayer<ThingsSilentBanquet>(run.Players[0], run));
            });

            await CaptureCustom("silent-banquet-waiting-zhs.png", "zhs", 1, () =>
            {
                RunState run = SetupCustomActRun("render-nt-banquet-wait", ModelDb.Act<Overgrowth>().ToMutable(), playerCount: 2);
                var ev0 = BeginEventForPlayer<ThingsSilentBanquet>(run.Players[0], run);
                _ = ev0.CurrentOptions[0].Chosen(); // P1 locked in; waiting on P2
                return Task.FromResult<EventModel>(ev0);
            });

            await CaptureCustom("silent-banquet-reveal-zhs.png", "zhs", 0, async () =>
            {
                RunState run = SetupCustomActRun("render-nt-banquet-reveal", ModelDb.Act<Overgrowth>().ToMutable(), playerCount: 3);
                var ev0 = BeginEventForPlayer<ThingsSilentBanquet>(run.Players[0], run);
                var ev1 = (ThingsSilentBanquet)RunManager.Instance.EventSynchronizer.GetEventForPlayer(run.Players[1])!;
                var ev2 = (ThingsSilentBanquet)RunManager.Instance.EventSynchronizer.GetEventForPlayer(run.Players[2])!;
                await Task.WhenAll(ev0.CurrentOptions[1].Chosen(), ev1.CurrentOptions[0].Chosen(), ev2.CurrentOptions[0].Chosen());
                return ev0;
            });

            await CaptureCustom("bitter-quarrel-initial-zhs.png", "zhs", 3, () =>
            {
                RunState run = SetupCustomActRun("render-nt-quarrel-init", ModelDb.Act<Overgrowth>().ToMutable(), playerCount: 1);
                return Task.FromResult<EventModel>(BeginEventForPlayer<ThingsBitterQuarrel>(run.Players[0], run));
            });
        }
        finally
        {
            eventView.QueueFree();
            await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
            SaveManager.Instance.SettingsSave.Language = "zhs";
            LocManager.Initialize();
        }
    }

    private async Task RenderUniqueBatchAsync()
    {
        string? output = System.Environment.GetEnvironmentVariable("THINGS_PROBE_OUTPUT");
        if (string.IsNullOrWhiteSpace(output))
            return;
        Directory.CreateDirectory(output);

        PackedScene layoutScene = ResourceLoader.Load<PackedScene>("res://scenes/events/default_event_layout.tscn");
        var eventView = new SubViewport
        {
            Size = new Vector2I(1920, 1080),
            Disable3D = true,
            RenderTargetUpdateMode = SubViewport.UpdateMode.Always,
        };
        AddChild(eventView);
        GetTree().Root.Size = eventView.Size;

        try
        {
            async Task CaptureCustom(string fileName, string lang, int expectedOpts, Func<Task<EventModel>> setup)
            {
                SaveManager.Instance.SettingsSave.Language = lang;
                LocManager.Initialize();

                EventModel model = await setup();

                var world = new Control { Size = eventView.Size };
                eventView.AddChild(world);
                var layout = layoutScene.Instantiate<NEventLayout>();
                world.AddChild(layout);
                layout.SetEvent(model);
                if (model.Node == null)
                    model.SetNode(layout);
                model.OnRoomEnter();
                layout.SetTitle(model.Title.GetFormattedText());
                model.DynamicVars.AddTo(model.Description!);
                layout.SetDescription(model.Description!.GetFormattedText());
                layout.AddOptions(model.CurrentOptions);
                layout.OnSetupComplete();

                await ToSignal(GetTree().CreateTimer(2.4), SceneTreeTimer.SignalName.Timeout);
                await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
                await ToSignal(RenderingServer.Singleton, RenderingServer.SignalName.FramePostDraw);

                var opts = layout.OptionButtons.ToList();
                Assert(opts.Count == expectedOpts,
                    $"RenderUniqueBatch {fileName} ({lang}) rendered {expectedOpts} options (got {opts.Count})");
                if (opts.Count > 0)
                {
                    float bottomY = opts[^1].GlobalPosition.Y + opts[^1].Size.Y;
                    Assert(bottomY <= 1052f, $"RenderUniqueBatch {fileName} ({lang}) bottomY={bottomY:F1} fits in 1080p");
                    GD.Print($"[RenderUniqueBatch] Saved {fileName} (opts={opts.Count}, bottomY={bottomY:F1})");
                }
                else
                {
                    GD.Print($"[RenderUniqueBatch] Saved {fileName} (finished reveal page)");
                }

                using Image img = eventView.GetTexture().GetImage();
                Assert(img.SavePng(Path.Combine(output, fileName)) == Error.Ok, $"Save {fileName}");

                world.QueueFree();
                await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
            }

            await CaptureCustom("stacked-deck-initial-zhs.png", "zhs", 3, () =>
            {
                RunState run = SetupCustomActRun("render-u-stacked", ModelDb.Act<Overgrowth>().ToMutable());
                return Task.FromResult<EventModel>(BeginEventForPlayer<ThingsStackedDeck>(run.Players[0], run));
            });

            await CaptureCustom("road-not-taken-initial-zhs.png", "zhs", 3, async () =>
            {
                RunState run = SetupCustomActRun("render-u-road", ModelDb.Act<Overgrowth>().ToMutable());
                Player p = run.Players[0];
                CardModel gained = run.CreateCard<PommelStrike>(p);
                await CardPileCmd.Add(gained, PileType.Deck);
                for (int i = 0; i < 6; i++)
                    run.AppendToMapPointHistory(i < 4 ? MapPointType.Unknown : MapPointType.Monster, RoomType.Event, null);
                var e0 = run.MapPointHistory[0][0].GetEntry(p.NetId);
                e0.CardChoices.Add(new CardChoiceHistoryEntry(ModelDb.Card<ShrugItOff>().ToMutable(), wasPicked: false));
                e0.CardChoices.Add(new CardChoiceHistoryEntry(ModelDb.Card<Armaments>().ToMutable(), wasPicked: false));
                e0.CardChoices.Add(new CardChoiceHistoryEntry(ModelDb.Card<Anger>().ToMutable(), wasPicked: false));
                run.MapPointHistory[0][5].GetEntry(p.NetId).CardsGained.Add(gained.ToSerializable());
                return BeginEventForPlayer<ThingsRoadNotTaken>(p, run);
            });

            await CaptureCustom("philosopher-stone-initial-zhs.png", "zhs", 2, async () =>
            {
                RunState run = SetupCustomActRun("render-u-stone", ModelDb.Act<Hive>().ToMutable());
                await CardPileCmd.AddCurseToDeck<Injury>(run.Players[0]);
                return BeginEventForPlayer<ThingsPhilosopherStoneEvent>(run.Players[0], run);
            });

            await CaptureCustom("gilded-scarab-initial-zhs.png", "zhs", 2, () =>
            {
                RunState run = SetupCustomActRun("render-u-scarab", ModelDb.Act<Hive>().ToMutable());
                return Task.FromResult<EventModel>(BeginEventForPlayer<ThingsGildedScarabEvent>(run.Players[0], run));
            });

            await CaptureCustom("lingering-alembic-initial-zhs.png", "zhs", 3, async () =>
            {
                RunState run = SetupCustomActRun("render-u-alembic", ModelDb.Act<Hive>().ToMutable());
                await PotionCmd.TryToProcure<FirePotion>(run.Players[0]);
                return BeginEventForPlayer<ThingsLingeringAlembic>(run.Players[0], run);
            });

            await CaptureCustom("volunteers-burden-initial-zhs.png", "zhs", 3, () =>
            {
                RunState run = SetupCustomActRun("render-u-burden-init", ModelDb.Act<Overgrowth>().ToMutable(), playerCount: 3);
                run.Players[0].Gold = 120;
                return Task.FromResult<EventModel>(BeginEventForPlayer<ThingsVolunteersBurden>(run.Players[0], run));
            });

            await CaptureCustom("volunteers-burden-waiting-zhs.png", "zhs", 1, () =>
            {
                RunState run = SetupCustomActRun("render-u-burden-wait", ModelDb.Act<Overgrowth>().ToMutable(), playerCount: 3);
                run.Players[0].Gold = 120;
                var ev0 = BeginEventForPlayer<ThingsVolunteersBurden>(run.Players[0], run);
                _ = ev0.CurrentOptions[1].Chosen();
                return Task.FromResult<EventModel>(ev0);
            });

            await CaptureCustom("volunteers-burden-reveal-zhs.png", "zhs", 0, async () =>
            {
                RunState run = SetupCustomActRun("render-u-burden-reveal", ModelDb.Act<Overgrowth>().ToMutable(), playerCount: 3);
                run.Players[0].Gold = 120;
                run.Players[1].Gold = 120;
                run.Players[2].Gold = 120;
                var ev0 = BeginEventForPlayer<ThingsVolunteersBurden>(run.Players[0], run);
                var ev1 = (ThingsVolunteersBurden)RunManager.Instance.EventSynchronizer.GetEventForPlayer(run.Players[1])!;
                var ev2 = (ThingsVolunteersBurden)RunManager.Instance.EventSynchronizer.GetEventForPlayer(run.Players[2])!;
                await Task.WhenAll(ev0.CurrentOptions[0].Chosen(), ev1.CurrentOptions[1].Chosen(), ev2.CurrentOptions[2].Chosen());
                return ev0;
            });

            await CaptureCustom("volunteers-burden-initial-eng.png", "eng", 3, () =>
            {
                RunState run = SetupCustomActRun("render-u-burden-eng", ModelDb.Act<Overgrowth>().ToMutable(), playerCount: 3);
                run.Players[0].Gold = 120;
                return Task.FromResult<EventModel>(BeginEventForPlayer<ThingsVolunteersBurden>(run.Players[0], run));
            });

            // Re-capture #11 Bitter Quarrel with its final bespoke artwork!
            await CaptureCustom("bitter-quarrel-initial-zhs.png", "zhs", 3, () =>
            {
                RunState run = SetupCustomActRun("render-nt-quarrel-final", ModelDb.Act<Overgrowth>().ToMutable(), playerCount: 1);
                return Task.FromResult<EventModel>(BeginEventForPlayer<ThingsBitterQuarrel>(run.Players[0], run));
            });
        }
        finally
        {
            eventView.QueueFree();
            await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
            SaveManager.Instance.SettingsSave.Language = "zhs";
            LocManager.Initialize();
        }
    }

    private sealed class ProbeCardSelector(int pickIndex = -1, Func<CardModel, bool>? targetPredicate = null) : ICardSelector
    {
        public List<CardModel> LastOffered { get; } = [];

        public Task<IEnumerable<CardModel>> GetSelectedCards(IEnumerable<CardModel> options, int minSelect, int maxSelect)
        {
            LastOffered.Clear();
            LastOffered.AddRange(options);
            if (targetPredicate != null)
            {
                CardModel? match = LastOffered.FirstOrDefault(targetPredicate);
                return Task.FromResult<IEnumerable<CardModel>>(match != null ? [match] : []);
            }
            if (pickIndex < 0 || pickIndex >= LastOffered.Count)
                return Task.FromResult<IEnumerable<CardModel>>([]);
            return Task.FromResult<IEnumerable<CardModel>>([LastOffered[pickIndex]]);
        }

        public CardRewardSelection GetSelectedCardReward(IReadOnlyList<CardCreationResult> options, IReadOnlyList<CardRewardAlternative> alternatives) =>
            new() { card = options.FirstOrDefault()?.Card };
    }

    private sealed class ProbeMultiCardSelector(int count) : ICardSelector
    {
        public List<CardModel> LastOffered { get; } = [];
        public int LastMinSelect { get; private set; }
        public int LastMaxSelect { get; private set; }

        public Task<IEnumerable<CardModel>> GetSelectedCards(IEnumerable<CardModel> options, int minSelect, int maxSelect)
        {
            LastOffered.Clear();
            LastOffered.AddRange(options);
            LastMinSelect = minSelect;
            LastMaxSelect = maxSelect;
            return Task.FromResult<IEnumerable<CardModel>>(LastOffered.Take(Math.Min(count, maxSelect)).ToList());
        }

        public CardRewardSelection GetSelectedCardReward(IReadOnlyList<CardCreationResult> options, IReadOnlyList<CardRewardAlternative> alternatives) =>
            new() { card = options.FirstOrDefault()?.Card };
    }

    private sealed class ProbeSequenceCardSelector(params Func<IReadOnlyList<CardModel>, IEnumerable<CardModel>>[] steps) : ICardSelector
    {
        private int _stepIndex;
        public List<List<CardModel>> OfferedHistory { get; } = [];

        public Task<IEnumerable<CardModel>> GetSelectedCards(IEnumerable<CardModel> options, int minSelect, int maxSelect)
        {
            List<CardModel> offered = options.ToList();
            OfferedHistory.Add(offered);
            if (_stepIndex >= steps.Length)
                return Task.FromResult<IEnumerable<CardModel>>([]);
            return Task.FromResult(steps[_stepIndex++](offered));
        }

        public CardRewardSelection GetSelectedCardReward(IReadOnlyList<CardCreationResult> options, IReadOnlyList<CardRewardAlternative> alternatives) =>
            new() { card = options.FirstOrDefault()?.Card };
    }
}
