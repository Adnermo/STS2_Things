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
using MegaCrit.Sts2.Core.Entities.Enchantments;
using MegaCrit.Sts2.Core.Entities.Players;
using MegaCrit.Sts2.Core.Entities.Potions;
using MegaCrit.Sts2.Core.Entities.Relics;
using MegaCrit.Sts2.Core.Entities.RestSite;
using MegaCrit.Sts2.Core.Entities.Rewards;
using MegaCrit.Sts2.Core.Events;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.Hooks;
using MegaCrit.Sts2.Core.Localization;
using MegaCrit.Sts2.Core.Modding;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Models.Acts;
using MegaCrit.Sts2.Core.Models.CardPools;
using MegaCrit.Sts2.Core.Models.Cards;
using MegaCrit.Sts2.Core.Models.Characters;
using MegaCrit.Sts2.Core.Models.Enchantments;
using MegaCrit.Sts2.Core.Models.PotionPools;
using MegaCrit.Sts2.Core.Models.Potions;
using MegaCrit.Sts2.Core.Models.Powers;
using MegaCrit.Sts2.Core.Models.Relics;
using MegaCrit.Sts2.Core.Multiplayer;
using MegaCrit.Sts2.Core.Nodes.Events;
using MegaCrit.Sts2.Core.Nodes.HoverTips;
using MegaCrit.Sts2.Core.Rooms;
using MegaCrit.Sts2.Core.Runs;
using MegaCrit.Sts2.Core.Saves;
using MegaCrit.Sts2.Core.TestSupport;
using MegaCrit.Sts2.Core.Unlocks;
using MegaCrit.Sts2.Core.ValueProps;
using STS2_Things.Acts;
using STS2_Things.Config;
using STS2_Things.Encounters;
using STS2_Things.Enchantments;
using STS2_Things.Events;

public partial class DepthsProbeNode : Node
{
    private static int _checks;
    private string _root = null!;
    private bool _hasVanillaPck;

    private static void Assert(bool ok, string message)
    {
        if (!ok)
            throw new InvalidOperationException(message);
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
        Harmony? modHarmony = null;
        bool originalHoverBlock = NHoverTipSet.shouldBlockHoverTips;
        try
        {
            _root = Path.GetFullPath(Path.Combine(ProjectSettings.GlobalizePath("res://"), "../.."));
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

            STS2_Things.Platform.Sts2VersionSeam.InitializeBeforeModelDatabase();
            InitializeModelDb();
            ScriptManagerBridge.LookupScriptsInAssembly(typeof(ModelDb).Assembly);
            ScriptManagerBridge.LookupScriptsInAssembly(typeof(ThingsGildedPress).Assembly);

            modHarmony = new Harmony("FiveEventsProbe.ModPatches");
            modHarmony.PatchAll(typeof(ThingsGildedPress).Assembly);

            SaveManager.Instance.InitSettingsDataForTest();
            SaveManager.Instance.InitPrefsDataForTest();
            SaveManager.Instance.SettingsSave.Language = "zhs";
            LocManager.Initialize();
            NHoverTipSet.shouldBlockHoverTips = true;

            VerifyCatalogAndResources();
            VerifyLocalizationInBothLanguages();
            await VerifyGildedPressAsync();
            await VerifyCrookedCounterweightAsync();
            await VerifyAntSortingTableAsync();
            await VerifyGrudgeVendingMachineAsync();
            await VerifyBlindCrabInkwellAsync();

            if (_hasVanillaPck)
                await RenderLiveUiAsync();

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
                        "v113.1",
#endif
                    vanillaPckLoaded = _hasVanillaPck,
                    events = new[]
                    {
                        "THINGS_GILDED_PRESS",
                        "THINGS_CROOKED_COUNTERWEIGHT",
                        "THINGS_ANT_SORTING_TABLE",
                        "THINGS_GRUDGE_VENDING_MACHINE",
                        "THINGS_BLIND_CRAB_INKWELL",
                    },
                    enchantment = "THINGS_WEIGHTED",
                }, new JsonSerializerOptions { WriteIndented = true }));
            }

            NHoverTipSet.shouldBlockHoverTips = originalHoverBlock;
            modHarmony.UnpatchAll(modHarmony.Id);
            ClearRunState();
            GD.Print($"Five events probe: PASS ({_checks} assertions)");
            GetTree().Quit(0);
        }
        catch (Exception ex)
        {
            NHoverTipSet.shouldBlockHoverTips = originalHoverBlock;
            modHarmony?.UnpatchAll(modHarmony.Id);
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

    private static RunState SetupTestRun(string seed, int playerCount = 1)
    {
        ClearRunState();
        List<Player> players = [];
        CharacterModel[] roster = [ModelDb.Character<Ironclad>(), ModelDb.Character<Silent>()];
        for (int i = 0; i < playerCount; i++)
            players.Add(Player.CreateForNewRun(roster[i % roster.Length], UnlockState.all, (ulong)(i + 1)));

        List<ActModel> acts = ActModel.GetDefaultList().Select(a => a.ToMutable()).ToList();
        RunState run = ProbeRuntimeApi.CreateForNewRun(players, acts, [], GameMode.Standard, 0, seed);
        RunManager.Instance.SetUpTest(run, new NetSingleplayerGameService(), shouldSave: false);
        LocalContext.NetId = run.Players[0].NetId;
        return run;
    }

    private static TEvent BeginEventForPlayer<TEvent>(Player player, RunState run) where TEvent : EventModel
    {
        LocalContext.NetId = player.NetId;
        EventModel canonical = ModelDb.Event<TEvent>();
        RunManager.Instance.EventSynchronizer.BeginEvent(canonical, false);
        EventModel? local = RunManager.Instance.EventSynchronizer.GetEventForPlayer(player);
        Assert(local is TEvent, $"BeginEvent created mutable instance for {typeof(TEvent).Name}");
        return (TEvent)local!;
    }

    private static CombatRoom CreateCombatRoom(EncounterModel enc, RunState run)
    {
        var room = new CombatRoom(enc, run);
        run.PushRoom(room);
        foreach (Player pl in run.Players)
        {
            pl.Creature.CombatState?.RemoveCreature(pl.Creature);
            pl.ResetCombatState();
            room.CombatState.AddPlayer(pl);
        }
        enc.GenerateMonstersWithSlots(run);
        foreach (var (monster, slot) in enc.MonstersWithSlots)
        {
            Creature creature = room.CombatState.CreateCreature(monster, CombatSide.Enemy, slot);
            room.CombatState.AddCreature(creature);
            monster.SetUpForCombat();
        }
        room.CombatState.CurrentSide = CombatSide.Player;
        return room;
    }

    private static void DetachPlayers(CombatRoom room, RunState run)
    {
        foreach (Player pl in run.Players)
        {
            if (pl.Creature.CombatState == room.CombatState)
                room.CombatState.RemoveCreature(pl.Creature);
        }
    }

    private void VerifyCatalogAndResources()
    {
        Overgrowth overgrowth = ModelDb.Act<Overgrowth>();
        Underdocks underdocks = ModelDb.Act<Underdocks>();
        Hive hive = ModelDb.Act<Hive>();
        ThingsDepths depths = ModelDb.Act<ThingsDepths>();

        Assert(overgrowth.AllEvents.Contains(ModelDb.Event<ThingsBlindCrabInkwell>()),
            "Overgrowth.AllEvents includes ThingsBlindCrabInkwell");
        Assert(underdocks.AllEvents.Contains(ModelDb.Event<ThingsBlindCrabInkwell>()),
            "Underdocks.AllEvents includes ThingsBlindCrabInkwell");
        Assert(hive.AllEvents.Contains(ModelDb.Event<ThingsAntSortingTable>()),
            "Hive.AllEvents includes ThingsAntSortingTable");
        Assert(depths.AllEvents.Contains(ModelDb.Event<ThingsGildedPress>()),
            "ThingsDepths.AllEvents includes ThingsGildedPress");
        Assert(depths.AllEvents.Contains(ModelDb.Event<ThingsCrookedCounterweight>()),
            "ThingsDepths.AllEvents includes ThingsCrookedCounterweight");
        Assert(depths.AllEvents.Contains(ModelDb.Event<ThingsGrudgeVendingMachine>()),
            "ThingsDepths.AllEvents includes ThingsGrudgeVendingMachine");

        ThingsModConfig.SetValues(new Dictionary<string, object?>
        {
            [ThingsModConfig.EventGildedPressEnabled] = false,
            [ThingsModConfig.EventCrookedCounterweightEnabled] = false,
            [ThingsModConfig.EventAntSortingTableEnabled] = false,
            [ThingsModConfig.EventGrudgeVendingMachineEnabled] = false,
            [ThingsModConfig.EventBlindCrabInkwellEnabled] = false,
        });
        Assert(!overgrowth.AllEvents.Contains(ModelDb.Event<ThingsBlindCrabInkwell>()),
            "Disabling excludes ThingsBlindCrabInkwell from Overgrowth");
        Assert(!underdocks.AllEvents.Contains(ModelDb.Event<ThingsBlindCrabInkwell>()),
            "Disabling excludes ThingsBlindCrabInkwell from Underdocks");
        Assert(!hive.AllEvents.Contains(ModelDb.Event<ThingsAntSortingTable>()),
            "Disabling excludes ThingsAntSortingTable from Hive");
        Assert(!depths.AllEvents.Contains(ModelDb.Event<ThingsGildedPress>()),
            "Disabling excludes ThingsGildedPress from Depths");
        Assert(!depths.AllEvents.Contains(ModelDb.Event<ThingsCrookedCounterweight>()),
            "Disabling excludes ThingsCrookedCounterweight from Depths");
        Assert(!depths.AllEvents.Contains(ModelDb.Event<ThingsGrudgeVendingMachine>()),
            "Disabling excludes ThingsGrudgeVendingMachine from Depths");
        ThingsModConfig.SetValues(ThingsModConfig.Entries.ToDictionary(e => e.Key, e => (object?)e.Default));

        if (_hasVanillaPck)
        {
            foreach ((string path, Vector2I size) in new (string, Vector2I)[]
            {
                ("res://images/events/things_gilded_press.png", new Vector2I(3440, 1616)),
                ("res://images/events/things_crooked_counterweight.png", new Vector2I(3440, 1616)),
                ("res://images/events/things_ant_sorting_table.png", new Vector2I(3440, 1616)),
                ("res://images/events/things_grudge_vending_machine.png", new Vector2I(3440, 1616)),
                ("res://images/events/things_blind_crab_inkwell.png", new Vector2I(3440, 1616)),
                ("res://images/enchantments/things_weighted.png", new Vector2I(64, 64)),
                ("res://images/enchantments/things_counterfeit_approval.png", new Vector2I(64, 64)),
            })
            {
                Texture2D? tex = ResourceLoader.Load<Texture2D>(path);
                Assert(tex != null && tex.GetSize() == size, $"Loaded {path} at {size.X}x{size.Y}");
            }
        }
    }

    private static void AssertTextClean(string text, string label)
    {
        Assert(!string.IsNullOrWhiteSpace(text), $"Empty loc text: {label}");
        Assert(!Regex.IsMatch(text, @"\{[A-Za-z0-9_:.]+\}"), $"Unresolved placeholder in {label}: {text}");
    }

    private static string FormatEventLoc(EventModel model, string fullKey)
    {
        var s = new LocString("events", fullKey);
        model.DynamicVars.AddTo(s);
        return s.GetFormattedText();
    }

    private void VerifyLocalizationInBothLanguages()
    {
        if (!_hasVanillaPck)
            return;

        foreach (string lang in new[] { "zhs", "eng" })
        {
            SaveManager.Instance.SettingsSave.Language = lang;
            LocManager.Initialize();

            RunState run = SetupTestRun($"loc5-{lang}");
            Player p = run.Players[0];

            var gp = BeginEventForPlayer<ThingsGildedPress>(p, run);
            AssertTextClean(gp.Title.GetFormattedText(), $"GP Title ({lang})");
            AssertTextClean(gp.Description!.GetFormattedText(), $"GP Init ({lang})");
            foreach (string opt in new[] { "SEAL", "SEAL_LOW_HP", "SEAL_NO_CARD", "SEAL_NO_GOLD", "WAX_MOLD", "WAX_MOLD_NO_CARD", "WAX_MOLD_NO_GOLD", "LEAVE" })
                AssertTextClean(FormatEventLoc(gp, $"THINGS_GILDED_PRESS.pages.INITIAL.options.{opt}.description"), $"GP opt {opt} ({lang})");
            AssertTextClean(FormatEventLoc(gp, "THINGS_GILDED_PRESS.pages.INITIAL.options.LEAVE.title"), $"GP opt LEAVE title ({lang})");
            foreach (string page in new[] { "SEAL.description", "SEAL.loss", "WAX_MOLD.description", "LEAVE.description", "ABORTED.description" })
                AssertTextClean(FormatEventLoc(gp, $"THINGS_GILDED_PRESS.pages.{page}"), $"GP page {page} ({lang})");

            var cc = BeginEventForPlayer<ThingsCrookedCounterweight>(p, run);
            AssertTextClean(cc.Title.GetFormattedText(), $"CC Title ({lang})");
            AssertTextClean(cc.Description!.GetFormattedText(), $"CC Init ({lang})");
            foreach (string opt in new[] { "WEIGHT", "WEIGHT_CURSE", "WEIGHT_NO_CARD", "WATCH", "WATCH_LOW_HP", "WATCH_NO_CARD", "SHIM_UPGRADE", "SHIM_NO_CARD", "LEAVE" })
                AssertTextClean(FormatEventLoc(cc, $"THINGS_CROOKED_COUNTERWEIGHT.pages.INITIAL.options.{opt}.description"), $"CC opt {opt} ({lang})");
            foreach (string titleKey in new[] { "WEIGHT_CURSE", "SHIM_UPGRADE", "SHIM_NO_CARD", "LEAVE" })
                AssertTextClean(FormatEventLoc(cc, $"THINGS_CROOKED_COUNTERWEIGHT.pages.INITIAL.options.{titleKey}.title"), $"CC opt {titleKey} title ({lang})");
            foreach (string page in new[] { "WEIGHT.description", "WEIGHT_CURSE.description", "WATCH.description", "WATCH.loss", "SHIM_UPGRADE.description", "LEAVE.description", "ABORTED.description" })
                AssertTextClean(FormatEventLoc(cc, $"THINGS_CROOKED_COUNTERWEIGHT.pages.{page}"), $"CC page {page} ({lang})");

            var ast = BeginEventForPlayer<ThingsAntSortingTable>(p, run);
            AssertTextClean(ast.Title.GetFormattedText(), $"AST Title ({lang})");
            AssertTextClean(ast.Description!.GetFormattedText(), $"AST Init ({lang})");
            foreach (string opt in new[] { "CULL", "CULL_NO_PAIRS", "GLUE", "GLUE_NO_CARD", "GLUE_NO_GOLD", "LEAVE" })
                AssertTextClean(FormatEventLoc(ast, $"THINGS_ANT_SORTING_TABLE.pages.INITIAL.options.{opt}.description"), $"AST opt {opt} ({lang})");
            AssertTextClean(FormatEventLoc(ast, "THINGS_ANT_SORTING_TABLE.pages.INITIAL.options.LEAVE.title"), $"AST opt LEAVE title ({lang})");
            foreach (string page in new[] { "CULL.description", "GLUE.description", "LEAVE.description" })
                AssertTextClean(FormatEventLoc(ast, $"THINGS_ANT_SORTING_TABLE.pages.{page}"), $"AST page {page} ({lang})");

            var gvm = BeginEventForPlayer<ThingsGrudgeVendingMachine>(p, run);
            AssertTextClean(gvm.Title.GetFormattedText(), $"GVM Title ({lang})");
            AssertTextClean(gvm.Description!.GetFormattedText(), $"GVM Init ({lang})");
            foreach (string opt in new[] { "INSERT_COIN", "COIN_FULL", "COIN_NO_GOLD", "KICK_ONCE" })
                AssertTextClean(FormatEventLoc(gvm, $"THINGS_GRUDGE_VENDING_MACHINE.pages.INITIAL.options.{opt}.description"), $"GVM opt {opt} ({lang})");
            foreach (string titleKey in new[] { "INSERT_COIN", "KICK_ONCE" })
                AssertTextClean(FormatEventLoc(gvm, $"THINGS_GRUDGE_VENDING_MACHINE.pages.INITIAL.options.{titleKey}.title"), $"GVM opt {titleKey} title ({lang})");
            foreach (string sub in new[]
            {
                "KICK_1.description", "KICK_1.options.KICK_TWICE_POTION.description", "KICK_1.options.KICK_TWICE_DEBT.description",
                "KICK_2_POTION.description", "KICK_2_DEBT.description", "KICK_2.options.KICK_THRICE.description", "KICK_3.description"
            })
                AssertTextClean(FormatEventLoc(gvm, $"THINGS_GRUDGE_VENDING_MACHINE.pages.{sub}"), $"GVM sub {sub} ({lang})");

            var bci = BeginEventForPlayer<ThingsBlindCrabInkwell>(p, run);
            AssertTextClean(bci.Title.GetFormattedText(), $"BCI Title ({lang})");
            AssertTextClean(bci.Description!.GetFormattedText(), $"BCI Init ({lang})");
            foreach (string opt in new[] { "SOAK", "SOAK_NO_CARD", "REWRITE", "REWRITE_NO_CARD", "RINSE" })
                AssertTextClean(FormatEventLoc(bci, $"THINGS_BLIND_CRAB_INKWELL.pages.INITIAL.options.{opt}.description"), $"BCI opt {opt} ({lang})");
            AssertTextClean(FormatEventLoc(bci, "THINGS_BLIND_CRAB_INKWELL.pages.INITIAL.options.RINSE.title"), $"BCI opt RINSE title ({lang})");
            foreach (string page in new[] { "SOAK.description", "SOAK.loss", "REWRITE.description", "RINSE.description" })
                AssertTextClean(FormatEventLoc(bci, $"THINGS_BLIND_CRAB_INKWELL.pages.{page}"), $"BCI page {page} ({lang})");

            EnchantmentModel w = ModelDb.Enchantment<ThingsWeighted>().ToMutable();
            AssertTextClean(w.Title.GetFormattedText(), $"Weighted Title ({lang})");
            AssertTextClean(w.DynamicDescription.GetFormattedText(), $"Weighted Desc ({lang})");

            EnchantmentModel ca = ModelDb.Enchantment<ThingsCounterfeitApproval>().ToMutable();
            AssertTextClean(ca.Title.GetFormattedText(), $"CounterfeitApproval Title ({lang})");
            AssertTextClean(ca.DynamicDescription.GetFormattedText(), $"CounterfeitApproval Desc ({lang})");
        }
        SaveManager.Instance.SettingsSave.Language = "zhs";
        LocManager.Initialize();
    }

    private async Task VerifyGildedPressAsync()
    {
        // Option 1 (SEAL): requires MaxHP > 7 AND Gold >= 100
        RunState runSealGoldLock = SetupTestRun("gp-seal-no-gold");
        Player pSealNoGold = runSealGoldLock.Players[0];
        pSealNoGold.Gold = ThingsGildedPress.SealGoldCost - 1;
        var evSealNoGold = BeginEventForPlayer<ThingsGildedPress>(pSealNoGold, runSealGoldLock);
        Assert(evSealNoGold.CurrentOptions.Count == 2
               && evSealNoGold.CurrentOptions[0].IsLocked
               && evSealNoGold.CurrentOptions[0].TextKey.EndsWith(".SEAL_NO_GOLD", StringComparison.Ordinal)
               && !evSealNoGold.CurrentOptions[1].IsLocked,
            "SEAL locks with SEAL_NO_GOLD when Gold < 100 while WAX_MOLD remains unlocked at 99 Gold (2 options, no LEAVE fallback)");

        RunState run = SetupTestRun("gp-seal");
        Player p = run.Players[0];
        p.Gold = 120;
        CardModel inflame = run.CreateCard<Inflame>(p); // Power -> both RoyallyApproved & CounterfeitApproval reject Powers
        await CardPileCmd.Add(inflame, PileType.Deck);
        CardModel strike = p.Deck.Cards.First(c => c is StrikeIronclad);
        var ev1 = BeginEventForPlayer<ThingsGildedPress>(p, run);
        Assert(ev1.CurrentOptions.Count == 2 && !ev1.CurrentOptions[0].IsLocked && !ev1.CurrentOptions[1].IsLocked
               && ev1.CurrentOptions[0].WillKillPlayer != null,
            "GildedPress unlocks both initial options [SEAL, WAX_MOLD] with Max HP warning on SEAL");

        int maxHpBefore = p.Creature.MaxHp;
        int goldBeforeSeal = p.Gold;
        var cancelSel = new ProbeCardSelector(-1);
        using (ProbeRuntimeApi.UseSelector(cancelSel))
            await ev1.CurrentOptions[0].Chosen();
        Assert(!ev1.IsFinished && p.Creature.MaxHp == maxHpBefore && p.Gold == goldBeforeSeal,
            "Canceling SEAL keeps event open and preserves Max HP and Gold");
        Assert(!cancelSel.LastOffered.Contains(inflame) && cancelSel.LastOffered.Contains(strike),
            "RoyallyApproved excludes Power Inflame and includes Attack Strike");

        var pickStrike = new ProbeCardSelector(targetPredicate: c => c == strike);
        using (ProbeRuntimeApi.UseSelector(pickStrike))
            await ev1.CurrentOptions[0].Chosen();
        Assert(ev1.IsFinished && ThingsGildedPress.SealMaxHpLoss == 7 && ThingsGildedPress.SealGoldCost == 100
               && p.Creature.MaxHp == maxHpBefore - ThingsGildedPress.SealMaxHpLoss
               && p.Gold == goldBeforeSeal - ThingsGildedPress.SealGoldCost,
            "SEAL deducts 7 Max HP and 100 Gold and finishes");
        Assert(strike.Enchantment is RoyallyApproved
               && strike.Keywords.Contains(CardKeyword.Innate)
               && strike.Keywords.Contains(CardKeyword.Retain),
            "SEAL grants RoyallyApproved + Innate + Retain");

        // Option 2: Wax Mold (ThingsCounterfeitApproval for 55 Gold, Attack/Skill only)
        RunState run2 = SetupTestRun("gp-counterfeit");
        Player p2 = run2.Players[0];
        p2.Gold = 100;
        CardModel inflame2 = run2.CreateCard<Inflame>(p2);
        await CardPileCmd.Add(inflame2, PileType.Deck);
        CardModel bash = p2.Deck.Cards.First(c => c is Bash);
        var ev2 = BeginEventForPlayer<ThingsGildedPress>(p2, run2);
        var cancelMold = new ProbeCardSelector(-1);
        using (ProbeRuntimeApi.UseSelector(cancelMold))
            await ev2.CurrentOptions[1].Chosen();
        Assert(!ev2.IsFinished && p2.Gold == 100
               && !cancelMold.LastOffered.Contains(inflame2) && cancelMold.LastOffered.Contains(bash),
            "CounterfeitApproval excludes Power Inflame, includes Attack Bash, and cancel keeps Gold");

        var pickBash = new ProbeCardSelector(targetPredicate: c => c == bash);
        using (ProbeRuntimeApi.UseSelector(pickBash))
            await ev2.CurrentOptions[1].Chosen();
        Assert(ev2.IsFinished && ThingsGildedPress.MoldGoldCost == 55
               && p2.Gold == 100 - ThingsGildedPress.MoldGoldCost
               && bash.Enchantment is ThingsCounterfeitApproval,
            "Wax Mold deducts 55 Gold and grants ThingsCounterfeitApproval");

        // Verify CounterfeitApproval combat lifecycle: Innate + Retain until first play, preserves native keywords, resets next combat
        CardModel nativeRetainCard = run2.CreateCard<DefendIronclad>(p2);
        nativeRetainCard.AddKeyword(CardKeyword.Retain);
        CardCmd.Enchant<ThingsCounterfeitApproval>(nativeRetainCard, 1m);
        await CardPileCmd.Add(nativeRetainCard, PileType.Deck);

        CardModel restoredBash = CardModel.FromSerializable(bash.ToSerializable());
        Assert(restoredBash.Enchantment is ThingsCounterfeitApproval,
            "ThingsCounterfeitApproval survives SerializableCard roundtrip");

        CombatRoom room = CreateCombatRoom(ModelDb.Encounter<ThingsLanternFishWeak>().ToMutable(), run2);
        try
        {
            p2.PopulateCombatState(run2.Rng.Shuffle, room.CombatState);
            CardModel combatBash = p2.PlayerCombatState!.AllCards.First(c => c.Id == bash.Id && c.Enchantment is ThingsCounterfeitApproval);
            CardModel combatRetainDefend = p2.PlayerCombatState.AllCards.First(c => c.Enchantment is ThingsCounterfeitApproval && c.Id == nativeRetainCard.Id);

            Assert(combatBash.Enchantment!.Status == EnchantmentStatus.Normal
                   && combatBash.Keywords.Contains(CardKeyword.Innate)
                   && combatBash.Keywords.Contains(CardKeyword.Retain)
                   && combatBash.ShouldRetainThisTurn,
                "Before first play, CounterfeitApproval grants Innate and Retain in combat");

            // Simulate first play of combatBash -> triggers AfterCardPlayed hook
            CardPlay bashPlay = new()
            {
                Card = combatBash,
                Player = p2,
                Target = room.CombatState.Enemies[0],
                ResultPile = PileType.Discard,
                Resources = new ResourceInfo { EnergySpent = 2, EnergyValue = 2, StarsSpent = 0, StarValue = 0 },
                IsAutoPlay = false,
                PlayIndex = 0,
                PlayCount = 1,
            };
            await Hook.AfterCardPlayed(room.CombatState, new ThrowingPlayerChoiceContext(), bashPlay);

            Assert(combatBash.Enchantment.Status == EnchantmentStatus.Disabled
                   && !combatBash.Keywords.Contains(CardKeyword.Innate)
                   && !combatBash.Keywords.Contains(CardKeyword.Retain)
                   && !combatBash.ShouldRetainThisTurn,
                "After first play, CounterfeitApproval disables and removes its Innate and Retain");
            Assert(combatRetainDefend.Enchantment!.Status == EnchantmentStatus.Normal
                   && combatRetainDefend.Keywords.Contains(CardKeyword.Innate),
                "Playing one CounterfeitApproval card does not disable another CounterfeitApproval card");

            CardPlay defendPlay = new()
            {
                Card = combatRetainDefend,
                Player = p2,
                Target = null,
                ResultPile = PileType.Discard,
                Resources = new ResourceInfo { EnergySpent = 1, EnergyValue = 1, StarsSpent = 0, StarValue = 0 },
                IsAutoPlay = false,
                PlayIndex = 0,
                PlayCount = 1,
            };
            await Hook.AfterCardPlayed(room.CombatState, new ThrowingPlayerChoiceContext(), defendPlay);
            Assert(combatRetainDefend.Enchantment.Status == EnchantmentStatus.Disabled
                   && !combatRetainDefend.Keywords.Contains(CardKeyword.Innate)
                   && combatRetainDefend.Keywords.Contains(CardKeyword.Retain)
                   && combatRetainDefend.ShouldRetainThisTurn,
                "After first play, CounterfeitApproval strips its Innate while preserving native Retain");

            Assert(bash.Enchantment!.Status == EnchantmentStatus.Normal,
                "Deck copy remains Normal so next combat starts fresh with Innate + Retain");
        }
        finally
        {
            DetachPlayers(room, run2);
        }

        // Low gold & low max HP locks + IsAllowed gate + zero-softlock LEAVE fallback as 3rd option
        RunState runLocked = SetupTestRun("gp-locks");
        Player pLocked = runLocked.Players[0];
        pLocked.Creature.SetMaxHpInternal(ThingsGildedPress.SealMaxHpLoss);
        pLocked.Gold = ThingsGildedPress.MoldGoldCost - 1;
        Assert(!ModelDb.Event<ThingsGildedPress>().IsAllowed(runLocked),
            "GildedPress IsAllowed false when Max HP <= 7 and Gold < 55");
        var evLocked = BeginEventForPlayer<ThingsGildedPress>(pLocked, runLocked);
        Assert(evLocked.CurrentOptions.Count == 3
               && evLocked.CurrentOptions[0].IsLocked && evLocked.CurrentOptions[1].IsLocked
               && !evLocked.CurrentOptions[2].IsLocked && evLocked.CurrentOptions[2].TextKey.EndsWith(".LEAVE", StringComparison.Ordinal),
            "Low Max HP + low Gold locks Options 0 & 1 and appends zero-softlock LEAVE fallback as 3rd option");
        int lockedGoldBefore = pLocked.Gold;
        await evLocked.CurrentOptions[2].Chosen();
        Assert(evLocked.IsFinished && pLocked.Gold == lockedGoldBefore,
            "GildedPress all-locked LEAVE fallback finishes cleanly without changing Gold");
    }

    private async Task VerifyCrookedCounterweightAsync()
    {
        // Option 1a: WEIGHT_CURSE (no upgraded cards in deck -> add 1 Clumsy + apply Weighted, 0 HP loss)
        RunState run = SetupTestRun("cc-weight-curse");
        Player p = run.Players[0];
        CardModel strike = p.Deck.Cards.First(c => c is StrikeIronclad);
        CardModel defend = p.Deck.Cards.First(c => c is DefendIronclad);
        CardModel utility = run.CreateCard<BattleTrance>(p); // Skill with no Damage or Block -> excluded from Weighted
        CardModel whirlwind = run.CreateCard<Whirlwind>(p);  // X-cost -> excluded
        await CardPileCmd.Add([utility, whirlwind], PileType.Deck);

        var ev1 = BeginEventForPlayer<ThingsCrookedCounterweight>(p, run);
        Assert(ev1.CurrentOptions[0].TextKey.Contains("WEIGHT_CURSE", StringComparison.Ordinal)
               && ev1.CurrentOptions[0].WillKillPlayer == null,
            "Starter deck without upgraded cards exposes WEIGHT_CURSE with 0 HP damage");
        var cancelSel = new ProbeCardSelector(-1);
        using (ProbeRuntimeApi.UseSelector(cancelSel))
            await ev1.CurrentOptions[0].Chosen();
        Assert(!ev1.IsFinished && !cancelSel.LastOffered.Contains(utility) && !cancelSel.LastOffered.Contains(whirlwind)
               && cancelSel.LastOffered.Contains(strike) && cancelSel.LastOffered.Contains(defend)
               && !p.Deck.Cards.Any(c => c is Clumsy),
            "Weighted filters out non-dmg/block Skills and X-cost cards while keeping Attacks & Defends, and cancel adds no Clumsy");

        // Apply Weighted to Strike via WEIGHT_CURSE
        int hpBefore = p.Creature.CurrentHp;
        int strikeCostBefore = strike.EnergyCost.GetWithModifiers(CostModifiers.None);
        using (ProbeRuntimeApi.UseSelector(new ProbeCardSelector(targetPredicate: c => c == strike)))
            await ev1.CurrentOptions[0].Chosen();
        Assert(ev1.IsFinished && p.Creature.CurrentHp == hpBefore && p.Deck.Cards.Count(c => c is Clumsy) == 1,
            "WEIGHT_CURSE deals 0 HP damage, adds 1 Clumsy, and finishes");
        Assert(strike.Enchantment is ThingsWeighted
               && strike.EnergyCost.GetWithModifiers(CostModifiers.None) == strikeCostBefore + 1,
            "ThingsWeighted permanently increases cost by +1");

        // Also apply Weighted to Defend in another event to test BOTH damage & block 2x in real combat!
        var evDef = BeginEventForPlayer<ThingsCrookedCounterweight>(p, run);
        int defCostBefore = defend.EnergyCost.GetWithModifiers(CostModifiers.None);
        using (ProbeRuntimeApi.UseSelector(new ProbeCardSelector(targetPredicate: c => c == defend)))
            await evDef.CurrentOptions[0].Chosen();
        Assert(defend.Enchantment is ThingsWeighted
               && defend.EnergyCost.GetWithModifiers(CostModifiers.None) == defCostBefore + 1,
            "ThingsWeighted applies cleanly to Defend as well");

        // Serialization round-trip preserves Weighted cost + enchantment
        CardModel reloadedStrike = CardModel.FromSerializable(strike.ToSerializable());
        Assert(reloadedStrike.Enchantment is ThingsWeighted && reloadedStrike.EnergyCost.GetWithModifiers(CostModifiers.None) == strikeCostBefore + 1,
            "Weighted survives ToSerializable/FromSerializable");

        // Combat check: Hook damage multiplier = 2x and Hook block multiplier = 2x
        EncounterModel enc = ModelDb.Encounter<ThingsLanternFishWeak>().ToMutable();
        CombatRoom room = CreateCombatRoom(enc, run);
        p.PopulateCombatState(run.Rng.Shuffle, room.CombatState);
        ActivateSyntheticCombat(room.CombatState);
        try
        {
            CardModel combatStrike = PileType.Draw.GetPile(p).Cards.First(c => c.Id == strike.Id && c.Enchantment is ThingsWeighted);
            CardModel combatDefend = PileType.Draw.GetPile(p).Cards.First(c => c.Id == defend.Id && c.Enchantment is ThingsWeighted);
            Creature target = room.CombatState.Enemies.First();
            decimal modifiedDmg = Hook.ModifyDamage(run, room.CombatState, target, p.Creature, 6m, ValueProp.Move, combatStrike, null, ModifyDamageHookType.All, CardPreviewMode.None, out _);
            decimal modifiedBlk = Hook.ModifyBlock(room.CombatState, p.Creature, 5m, ValueProp.Move, combatDefend, null, out _);
            Assert(modifiedDmg == 12m, $"Weighted Attack deals double damage (expected 12, got {modifiedDmg})");
            Assert(modifiedBlk == 10m, $"Weighted Block card grants double block (expected 10, got {modifiedBlk})");
        }
        finally
        {
            DeactivateSyntheticCombat();
            DetachPlayers(room, run);
        }

        // Option 1b: WEIGHT (downgrade 1 upgraded card -> apply Weighted, 0 HP loss, 0 Clumsy)
        RunState runDown = SetupTestRun("cc-weight-downgrade");
        Player pDown = runDown.Players[0];
        CardModel bashUp = pDown.Deck.Cards.First(c => c is Bash);
        CardCmd.Upgrade(bashUp);
        CardModel strikeDown = pDown.Deck.Cards.First(c => c is StrikeIronclad);
        int hpDown = pDown.Creature.CurrentHp;
        var evDown = BeginEventForPlayer<ThingsCrookedCounterweight>(pDown, runDown);
        Assert(evDown.CurrentOptions[0].TextKey.EndsWith(".WEIGHT", StringComparison.Ordinal)
               && evDown.CurrentOptions[0].WillKillPlayer == null,
            "Deck with an upgraded card exposes WEIGHT downgrade path");

        // Cancel on 2nd pick preserves upgrade and adds no Weighted
        using (ProbeRuntimeApi.UseSelector(new SequentialCardSelector([bashUp, null])))
            await evDown.CurrentOptions[0].Chosen();
        Assert(!evDown.IsFinished && bashUp.IsUpgraded && strikeDown.Enchantment == null,
            "Canceling 2nd pick on WEIGHT preserves upgrade and enchantment");

        using (ProbeRuntimeApi.UseSelector(new SequentialCardSelector([bashUp, strikeDown])))
            await evDown.CurrentOptions[0].Chosen();
        Assert(evDown.IsFinished && !bashUp.IsUpgraded && strikeDown.Enchantment is ThingsWeighted
               && pDown.Creature.CurrentHp == hpDown && !pDown.Deck.Cards.Any(c => c is Clumsy),
            "WEIGHT downgrades chosen upgraded card and enchants target with Weighted at 0 HP loss and 0 Clumsy");

        // Option 2: Watch (SlumberingEssence for 5 Max HP)
        RunState run2 = SetupTestRun("cc-watch");
        Player p2 = run2.Players[0];
        CardModel bludgeon = run2.CreateCard<Bludgeon>(p2);
        await CardPileCmd.Add(bludgeon, PileType.Deck);
        int maxHp2 = p2.Creature.MaxHp;
        var ev2 = BeginEventForPlayer<ThingsCrookedCounterweight>(p2, run2);
        Assert(ev2.CurrentOptions[1].WillKillPlayer != null, "Watch advertises Max HP loss");
        using (ProbeRuntimeApi.UseSelector(new ProbeCardSelector(targetPredicate: c => c == bludgeon)))
            await ev2.CurrentOptions[1].Chosen();
        Assert(ev2.IsFinished && ThingsCrookedCounterweight.WatchMaxHpLoss == 5
               && p2.Creature.MaxHp == maxHp2 - ThingsCrookedCounterweight.WatchMaxHpLoss
               && bludgeon.Enchantment is SlumberingEssence,
            "Watch deducts 5 Max HP and grants SlumberingEssence");

        // Option 3a: Shim Upgrade (random Basic/Common upgrade)
        RunState run3 = SetupTestRun("cc-shim-upgrade");
        Player p3 = run3.Players[0];
        p3.Creature.SetCurrentHpInternal(40);
        int hp3 = p3.Creature.CurrentHp;
        int upgradedBefore = p3.Deck.Cards.Count(c => c.IsUpgraded);
        var ev3 = BeginEventForPlayer<ThingsCrookedCounterweight>(p3, run3);
        Assert(!ev3.CurrentOptions[2].IsLocked && ev3.CurrentOptions[2].TextKey.Contains("SHIM_UPGRADE", StringComparison.Ordinal),
            "CrookedCounterweight option 3 is SHIM_UPGRADE when Basic/Common upgradables exist");
        await ev3.CurrentOptions[2].Chosen();
        Assert(ev3.IsFinished && p3.Deck.Cards.Count(c => c.IsUpgraded) == upgradedBefore + 1
               && p3.Creature.CurrentHp == hp3,
            "SHIM_UPGRADE upgrades 1 random Basic/Common card with HP unchanged");

        // Option 3b: SHIM_NO_CARD lock when all Basic/Common cards are already upgraded (no LEAVE while other options remain unlocked)
        RunState runShimLocked = SetupTestRun("cc-shim-locked");
        Player pShimLocked = runShimLocked.Players[0];
        foreach (CardModel c in pShimLocked.Deck.Cards.Where(c => c.IsUpgradable && c.Rarity is CardRarity.Basic or CardRarity.Common).ToList())
            CardCmd.Upgrade(c);
        var evShimLocked = BeginEventForPlayer<ThingsCrookedCounterweight>(pShimLocked, runShimLocked);
        Assert(evShimLocked.CurrentOptions.Count == 3
               && evShimLocked.CurrentOptions[2].IsLocked
               && evShimLocked.CurrentOptions[2].TextKey.EndsWith(".SHIM_NO_CARD", StringComparison.Ordinal),
            "CrookedCounterweight locks option 3 with SHIM_NO_CARD when no Basic/Common upgradables remain without appending LEAVE");

        // Zero-softlock fallback: LEAVE appended as 4th option ONLY when all 3 options (WEIGHT, WATCH, SHIM) are locked
        RunState runAllLocked = SetupTestRun("cc-all-locked");
        Player pAllLocked = runAllLocked.Players[0];
        foreach (CardModel c in pAllLocked.Deck.Cards.ToList())
            await CardPileCmd.RemoveFromDeck(c);
        await CardPileCmd.Add(runAllLocked.CreateCard<Injury>(pAllLocked), PileType.Deck);
        pAllLocked.Creature.SetMaxHpInternal(ThingsCrookedCounterweight.WatchMaxHpLoss);
        Assert(!ModelDb.Event<ThingsCrookedCounterweight>().IsAllowed(runAllLocked),
            "CrookedCounterweight IsAllowed false when no Weighted card exists and Max HP <= 5");
        var evAllLocked = BeginEventForPlayer<ThingsCrookedCounterweight>(pAllLocked, runAllLocked);
        Assert(evAllLocked.CurrentOptions.Count == 4
               && evAllLocked.CurrentOptions[0].IsLocked && evAllLocked.CurrentOptions[0].TextKey.EndsWith(".WEIGHT_NO_CARD", StringComparison.Ordinal)
               && evAllLocked.CurrentOptions[1].IsLocked && evAllLocked.CurrentOptions[1].TextKey.EndsWith(".WATCH_LOW_HP", StringComparison.Ordinal)
               && evAllLocked.CurrentOptions[2].IsLocked && evAllLocked.CurrentOptions[2].TextKey.EndsWith(".SHIM_NO_CARD", StringComparison.Ordinal)
               && !evAllLocked.CurrentOptions[3].IsLocked && evAllLocked.CurrentOptions[3].TextKey.EndsWith(".LEAVE", StringComparison.Ordinal),
            "All 3 locked options append zero-softlock LEAVE as 4th option");
        await evAllLocked.CurrentOptions[3].Chosen();
        Assert(evAllLocked.IsFinished, "CrookedCounterweight all-locked LEAVE fallback finishes cleanly");
    }

    private async Task VerifyAntSortingTableAsync()
    {
        // Case 1: Cull Duplicate Pair removes BOTH matching copies and adds 1 Doubt curse (0 HP damage)
        RunState run1 = SetupTestRun("ast-cull");
        Player p1 = run1.Players[0];
        CardModel strike1 = p1.Deck.Cards.First(c => c is StrikeIronclad);
        CardModel strike2 = p1.Deck.Cards.Skip(1).First(c => c is StrikeIronclad);
        int strikeCountBefore = p1.Deck.Cards.Count(c => c is StrikeIronclad);
        int deckBefore = p1.Deck.Cards.Count;
        int hpBefore = p1.Creature.CurrentHp;

        var ev1 = BeginEventForPlayer<ThingsAntSortingTable>(p1, run1);
        Assert(!ev1.CurrentOptions[0].IsLocked && ev1.CurrentOptions[0].WillKillPlayer == null,
            "Cull unlocked with duplicate Strikes and has no HP damage");

        // Cancel on 2nd pick preserves HP, cards, and adds 0 Doubt
        using (ProbeRuntimeApi.UseSelector(new SequentialCardSelector([strike1, null])))
            await ev1.CurrentOptions[0].Chosen();
        Assert(!ev1.IsFinished && p1.Creature.CurrentHp == hpBefore && p1.Deck.Cards.Count == deckBefore
               && !p1.Deck.Cards.Any(c => c is Doubt),
            "Canceling 2nd duplicate card aborts cleanly without removal or Doubt");

        using (ProbeRuntimeApi.UseSelector(new SequentialCardSelector([strike1, strike2])))
            await ev1.CurrentOptions[0].Chosen();
        Assert(ev1.IsFinished && p1.Creature.CurrentHp == hpBefore,
            "Cull deals 0 HP damage");
        Assert(p1.Deck.Cards.Count == deckBefore - 1
               && p1.Deck.Cards.Count(c => c is StrikeIronclad) == strikeCountBefore - 2
               && p1.Deck.Cards.Count(c => c is Doubt) == 1,
            "Cull removes 2 matching Strike copies and adds 1 Doubt curse");

        // 1 HP survival check on Cull
        RunState runLowHp = SetupTestRun("ast-cull-1hp");
        Player pLowHp = runLowHp.Players[0];
        pLowHp.Creature.SetCurrentHpInternal(1);
        CardModel ls1 = pLowHp.Deck.Cards.First(c => c is StrikeIronclad);
        CardModel ls2 = pLowHp.Deck.Cards.Skip(1).First(c => c is StrikeIronclad);
        var evLowHp = BeginEventForPlayer<ThingsAntSortingTable>(pLowHp, runLowHp);
        using (ProbeRuntimeApi.UseSelector(new SequentialCardSelector([ls1, ls2])))
            await evLowHp.CurrentOptions[0].Chosen();
        Assert(evLowHp.IsFinished && !pLowHp.Creature.IsDead && pLowHp.Creature.CurrentHp == 1
               && pLowHp.Deck.Cards.Count(c => c is Doubt) == 1,
            "1 HP player survives Cull cleanly and takes 1 Doubt");

        // Lock when no duplicate removable cards remain + Glue (Goopy for 45G); POWDER removed + team >= 45G gate + anti-softlock LEAVE
        RunState run2 = SetupTestRun("ast-glue-gate", playerCount: 2);
        Player p2 = run2.Players[0];
        Player p2Peer = run2.Players[1];
        p2.Gold = 100;
        p2Peer.Gold = ThingsAntSortingTable.GlueGoldCost - 1;
        Assert(!ModelDb.Event<ThingsAntSortingTable>().IsAllowed(run2),
            "AntSortingTable IsAllowed requires all living teammates to have at least 45 Gold");
        p2Peer.Gold = ThingsAntSortingTable.GlueGoldCost;
        Assert(ModelDb.Event<ThingsAntSortingTable>().IsAllowed(run2),
            "AntSortingTable IsAllowed succeeds when all living teammates have at least 45 Gold");

        HashSet<ModelId> seen = [];
        foreach (CardModel c in p2.Deck.Cards.ToList())
        {
            if (!seen.Add(c.Id) && c.IsRemovable)
                await CardPileCmd.RemoveFromDeck(c);
        }
        CardModel defend = p2.Deck.Cards.First(c => c is DefendIronclad);
        var evNoPairs = BeginEventForPlayer<ThingsAntSortingTable>(p2, run2);
        Assert(evNoPairs.CurrentOptions.Count == 2
               && evNoPairs.CurrentOptions[0].IsLocked
               && evNoPairs.CurrentOptions[0].Title.LocEntryKey.Contains("CULL_NO_PAIRS")
               && !evNoPairs.CurrentOptions[1].IsLocked,
            "Unique deck exposes 2 options (no POWDER), locks CULL with CULL_NO_PAIRS, keeps GLUE unlocked");

        using (ProbeRuntimeApi.UseSelector(new ProbeCardSelector(targetPredicate: c => c == defend)))
            await evNoPairs.CurrentOptions[1].Chosen();
        Assert(evNoPairs.IsFinished && ThingsAntSortingTable.GlueGoldCost == 45
               && p2.Gold == 100 - ThingsAntSortingTable.GlueGoldCost
               && defend.Enchantment is Goopy && defend.Keywords.Contains(CardKeyword.Exhaust),
            "Glue deducts 45 Gold and grants Goopy + Exhaust to Defend");

        // After Goopy is applied and no duplicates remain, both CULL and GLUE lock -> anti-softlock LEAVE appears
        var evAllLocked = BeginEventForPlayer<ThingsAntSortingTable>(p2, run2);
        Assert(evAllLocked.CurrentOptions.Count == 3
               && evAllLocked.CurrentOptions[0].IsLocked
               && evAllLocked.CurrentOptions[1].IsLocked
               && !evAllLocked.CurrentOptions[2].IsLocked
               && evAllLocked.CurrentOptions[2].TextKey.EndsWith(".LEAVE", StringComparison.Ordinal),
            "AntSortingTable exposes anti-softlock LEAVE only when both CULL and GLUE are locked");
        await evAllLocked.CurrentOptions[2].Chosen();
        Assert(evAllLocked.IsFinished, "AntSortingTable fallback LEAVE finishes cleanly");
    }

    private async Task VerifyGrudgeVendingMachineAsync()
    {
        // Case 1: Buy Potion via TRAY sub-page (40 Gold)
        RunState run1 = SetupTestRun("gvm-buy");
        Player p1 = run1.Players[0];
        p1.Gold = 100;
        var ev1 = BeginEventForPlayer<ThingsGrudgeVendingMachine>(p1, run1);
        Assert(ev1.CurrentOptions.Count == 2 && !ev1.CurrentOptions[0].IsLocked && !ev1.CurrentOptions[1].IsLocked,
            "GrudgeVendingMachine exposes 2 unlocked initial options [INSERT_COIN, KICK_ONCE] when gold >= 40 and open potion slots");
        await ev1.CurrentOptions[0].Chosen();
        Assert(!ev1.IsFinished && ev1.CurrentOptions.Count >= 2,
            "Insert Coin opens potion tray sub-page with potion choices + BACK");
        // Cancel via BACK keeps 100 Gold
        await ev1.CurrentOptions[^1].Chosen();
        Assert(!ev1.IsFinished && p1.Gold == 100, "Tray BACK returns to INITIAL without spending Gold");

        await ev1.CurrentOptions[0].Chosen();
        await ev1.CurrentOptions[0].Chosen(); // Pick 1st offered potion
        Assert(ev1.IsFinished && ThingsGrudgeVendingMachine.CoinCost == 40
               && p1.Gold == 100 - ThingsGrudgeVendingMachine.CoinCost
               && p1.Potions.Any(),
            "Buying potion deducts 40 Gold and adds 1 chosen Potion");

        // Full potion belt locks INSERT_COIN with COIN_FULL while keeping 2 options total with KICK_ONCE unlocked
        while (p1.HasOpenPotionSlots)
            await PotionCmd.TryToProcure(ModelDb.Potion<BlockPotion>().ToMutable(), p1);
        var evFull = BeginEventForPlayer<ThingsGrudgeVendingMachine>(p1, run1);
        Assert(evFull.CurrentOptions.Count == 2
               && evFull.CurrentOptions[0].IsLocked && evFull.CurrentOptions[0].Title.LocEntryKey.Contains("COIN_FULL")
               && !evFull.CurrentOptions[1].IsLocked && evFull.CurrentOptions[1].TextKey.EndsWith(".KICK_ONCE", StringComparison.Ordinal),
            "Full potion belt locks Option 0 with COIN_FULL while keeping 2 options total with KICK_ONCE unlocked");

        // Case 2a: 3-Kick progression without potions (free +40G -> Debt + Common Relic -> -50% Gold + Shame + Rare Relic, 0 HP damage)
        RunState runKick = SetupTestRun("gvm-kick3-debt");
        Player pK = runKick.Players[0];
        pK.Gold = 100;
        int relic0 = pK.Relics.Count;
        int hp0 = pK.Creature.CurrentHp;
        var evKick = BeginEventForPlayer<ThingsGrudgeVendingMachine>(pK, runKick);
        Assert(evKick.CurrentOptions[1].WillKillPlayer == null, "KICK_ONCE deals 0 HP damage");
        await evKick.CurrentOptions[1].Chosen(); // KICK_ONCE
        Assert(!evKick.IsFinished
               && ThingsGrudgeVendingMachine.Kick1Gold == 40
               && pK.Creature.CurrentHp == hp0
               && pK.Gold == 100 + ThingsGrudgeVendingMachine.Kick1Gold
               && evKick.CurrentOptions.Count == 2
               && evKick.CurrentOptions[0].TextKey.Contains("KICK_TWICE_DEBT", StringComparison.Ordinal)
               && evKick.CurrentOptions[0].WillKillPlayer == null,
            "Kick 1 grants 40 Gold with 0 HP damage and reveals KICK_TWICE_DEBT / STOP when holding no potions");

        int maxHpBeforeKick2 = pK.Creature.MaxHp;
        await evKick.CurrentOptions[0].Chosen(); // KICK_TWICE_DEBT
        int maxHpGainKick2 = Math.Max(0, pK.Creature.MaxHp - maxHpBeforeKick2);
        Assert(!evKick.IsFinished
               && pK.Creature.CurrentHp == hp0 + maxHpGainKick2
               && pK.Deck.Cards.Count(c => c is Debt) == 1
               && pK.Relics.Count == relic0 + 1
               && pK.Relics[^1].Rarity == RelicRarity.Common
               && evKick.CurrentOptions[0].WillKillPlayer == null,
            "Kick 2 (Debt path) adds 1 Debt, grants Common relic with 0 HP damage, and opens KICK_THRICE / STOP");

        int goldBeforeKick3 = pK.Gold;
        int hpAfterKick2 = pK.Creature.CurrentHp;
        int maxHpBeforeKick3 = pK.Creature.MaxHp;
        await evKick.CurrentOptions[0].Chosen(); // KICK_THRICE
        int maxHpGainKick3 = Math.Max(0, pK.Creature.MaxHp - maxHpBeforeKick3);
        int expectedGoldAfterKick3 = goldBeforeKick3 - (goldBeforeKick3 / 2) + (pK.Relics[^1].Id.Entry == "OLD_COIN" ? 300 : 0);
        Assert(evKick.IsFinished
               && pK.Creature.CurrentHp == hpAfterKick2 + maxHpGainKick3
               && pK.Gold == expectedGoldAfterKick3,
            "Kick 3 steals 50% Gold with 0 HP damage and finishes event");
        Assert(pK.Relics.Count == relic0 + 2 && pK.Relics[^1].Rarity == RelicRarity.Rare,
            "Kick 3 grants Rare relic");
        Assert(pK.Deck.Cards.Count(c => c is Shame) == 1,
            "Kick 3 adds exactly 1 Shame curse to Deck");

        // Case 2b: Kick 2 Potion confiscation path (holding 1 Potion -> KICK_TWICE_POTION discards potion, 0 Debt, Common Relic)
        RunState runKickPot = SetupTestRun("gvm-kick2-potion");
        Player pPot = runKickPot.Players[0];
        await PotionCmd.TryToProcure(ModelDb.Potion<BlockPotion>().ToMutable(), pPot);
        int potRelic0 = pPot.Relics.Count;
        var evKickPot = BeginEventForPlayer<ThingsGrudgeVendingMachine>(pPot, runKickPot);
        await evKickPot.CurrentOptions[1].Chosen(); // KICK_ONCE
        Assert(evKickPot.CurrentOptions[0].TextKey.Contains("KICK_TWICE_POTION", StringComparison.Ordinal),
            "Potion holder sees KICK_TWICE_POTION after Kick 1");
        await evKickPot.CurrentOptions[0].Chosen(); // KICK_TWICE_POTION
        Assert(!evKickPot.IsFinished && !pPot.Potions.Any() && !pPot.Deck.Cards.Any(c => c is Debt)
               && pPot.Relics.Count == potRelic0 + 1 && pPot.Relics[^1].Rarity == RelicRarity.Common,
            "KICK_TWICE_POTION confiscates held potion for Common relic without adding Debt");
        await evKickPot.CurrentOptions[1].Chosen(); // STOP
        Assert(evKickPot.IsFinished, "STOP after Kick 2 finishes cleanly");

        // Early stop on Kick 1 & 1 HP survival across all 3 kicks
        RunState runStop = SetupTestRun("gvm-kick-stop");
        Player pStop = runStop.Players[0];
        var evStop = BeginEventForPlayer<ThingsGrudgeVendingMachine>(pStop, runStop);
        await evStop.CurrentOptions[1].Chosen();
        await evStop.CurrentOptions[1].Chosen(); // STOP
        Assert(evStop.IsFinished, "STOP after Kick 1 finishes cleanly");

        RunState run1Hp = SetupTestRun("gvm-kick-1hp");
        Player p1Hp = run1Hp.Players[0];
        p1Hp.Creature.SetCurrentHpInternal(1);
        var ev1Hp = BeginEventForPlayer<ThingsGrudgeVendingMachine>(p1Hp, run1Hp);
        await ev1Hp.CurrentOptions[1].Chosen();
        await ev1Hp.CurrentOptions[0].Chosen();
        await ev1Hp.CurrentOptions[0].Chosen();
        Assert(ev1Hp.IsFinished && !p1Hp.Creature.IsDead && p1Hp.Creature.CurrentHp >= 1,
            "1 HP player survives full 3-kick escalation cleanly");
    }

    private async Task VerifyBlindCrabInkwellAsync()
    {
        // Case 1: Soak Attack / enemy-targeting Skill with Inky (-6 HP) + verify target filtering + verify combat Weak application!
        RunState run1 = SetupTestRun("bci-inky");
        Player p1 = run1.Players[0];
        CardModel strike = p1.Deck.Cards.First(c => c is StrikeIronclad);
        CardModel randomAttack = run1.CreateCard<SwordBoomerang>(p1); // TargetType.RandomEnemy -> must be excluded!
        CardModel taunt = run1.CreateCard<Taunt>(p1); // TargetType.AnyEnemy Skill -> must be included!
        CardModel shockwave = run1.CreateCard<Shockwave>(p1); // TargetType.AllEnemies Skill -> must be included!
        CardModel defend = p1.Deck.Cards.First(c => c is DefendIronclad);
        await CardPileCmd.Add(randomAttack, PileType.Deck);
        await CardPileCmd.Add(taunt, PileType.Deck);
        await CardPileCmd.Add(shockwave, PileType.Deck);

        var ev1 = BeginEventForPlayer<ThingsBlindCrabInkwell>(p1, run1);
        Assert(ev1.CurrentOptions[0].WillKillPlayer != null, "SOAK advertises HP damage");
        var cancelSel = new ProbeCardSelector(-1);
        using (ProbeRuntimeApi.UseSelector(cancelSel))
            await ev1.CurrentOptions[0].Chosen();
        Assert(!ev1.IsFinished && !cancelSel.LastOffered.Contains(defend) && !cancelSel.LastOffered.Contains(randomAttack)
               && cancelSel.LastOffered.Contains(strike) && cancelSel.LastOffered.Contains(taunt)
               && cancelSel.LastOffered.Contains(shockwave),
            "Inky excludes Defend (Self) and SwordBoomerang (RandomEnemy) while including Strike, Taunt (AnyEnemy Skill), and Shockwave (AllEnemies Skill)");

        int hpBefore = p1.Creature.CurrentHp;
        using (ProbeRuntimeApi.UseSelector(new ProbeCardSelector(targetPredicate: c => c == strike)))
            await ev1.CurrentOptions[0].Chosen();
        Assert(ev1.IsFinished && ThingsBlindCrabInkwell.PinchDamage == 6
               && p1.Creature.CurrentHp == hpBefore - ThingsBlindCrabInkwell.PinchDamage
               && strike.Enchantment is Inky,
            "Soak deals 6 HP damage and grants Inky to Strike");

        // Verify Inky applies WeakPower in combat cleanly
        EncounterModel enc = ModelDb.Encounter<ThingsLanternFishWeak>().ToMutable();
        CombatRoom room = CreateCombatRoom(enc, run1);
        p1.PopulateCombatState(run1.Rng.Shuffle, room.CombatState);
        ActivateSyntheticCombat(room.CombatState);
        try
        {
            CardModel combatStrike = PileType.Draw.GetPile(p1).Cards.First(c => c.Enchantment is Inky);
            Creature enemy = room.CombatState.Enemies.First();
            CardPlay fakePlay = new()
            {
                Card = combatStrike,
                Player = p1,
                Target = enemy,
                ResultPile = PileType.Discard,
                Resources = new ResourceInfo { EnergySpent = 1, EnergyValue = 1, StarsSpent = 0, StarValue = 0 },
                IsAutoPlay = false,
                PlayIndex = 0,
                PlayCount = 1,
            };
            await combatStrike.Enchantment!.OnPlay(new BlockingPlayerChoiceContext(), fakePlay);
            Assert(enemy.GetPowerAmount<WeakPower>() == ThingsBlindCrabInkwell.InkyWeakAmount,
                "Inky-enchanted Strike applies 1 Weak in combat");
        }
        finally
        {
            DeactivateSyntheticCombat();
            DetachPlayers(room, run1);
        }

        // Case 1b: Soak AnyEnemy Skill (Taunt) with Inky cleanly + verify combat Weak application
        RunState run1Skill = SetupTestRun("bci-inky-skill");
        Player p1Skill = run1Skill.Players[0];
        CardModel tauntSkill = run1Skill.CreateCard<Taunt>(p1Skill);
        CardModel randomAttackSkill = run1Skill.CreateCard<SwordBoomerang>(p1Skill);
        CardModel defendSkill = p1Skill.Deck.Cards.First(c => c is DefendIronclad);
        await CardPileCmd.Add(tauntSkill, PileType.Deck);
        await CardPileCmd.Add(randomAttackSkill, PileType.Deck);

        var ev1Skill = BeginEventForPlayer<ThingsBlindCrabInkwell>(p1Skill, run1Skill);
        int hpSkillBefore = p1Skill.Creature.CurrentHp;
        var skillSel = new ProbeCardSelector(targetPredicate: c => c == tauntSkill);
        using (ProbeRuntimeApi.UseSelector(skillSel))
            await ev1Skill.CurrentOptions[0].Chosen();
        Assert(ev1Skill.IsFinished && p1Skill.Creature.CurrentHp == hpSkillBefore - ThingsBlindCrabInkwell.PinchDamage
               && tauntSkill.Enchantment is Inky
               && skillSel.LastOffered.Contains(tauntSkill)
               && !skillSel.LastOffered.Contains(defendSkill)
               && !skillSel.LastOffered.Contains(randomAttackSkill),
            "Soak enchants AnyEnemy Skill (Taunt) with Inky while excluding Defend and SwordBoomerang");

        EncounterModel encSkill = ModelDb.Encounter<ThingsLanternFishWeak>().ToMutable();
        CombatRoom roomSkill = CreateCombatRoom(encSkill, run1Skill);
        p1Skill.PopulateCombatState(run1Skill.Rng.Shuffle, roomSkill.CombatState);
        ActivateSyntheticCombat(roomSkill.CombatState);
        try
        {
            CardModel combatTaunt = PileType.Draw.GetPile(p1Skill).Cards.First(c => c is Taunt && c.Enchantment is Inky);
            Creature enemy = roomSkill.CombatState.Enemies.First();
            CardPlay fakePlay = new()
            {
                Card = combatTaunt,
                Player = p1Skill,
                Target = enemy,
                ResultPile = PileType.Discard,
                Resources = new ResourceInfo { EnergySpent = 1, EnergyValue = 1, StarsSpent = 0, StarValue = 0 },
                IsAutoPlay = false,
                PlayIndex = 0,
                PlayCount = 1,
            };
            await combatTaunt.Enchantment!.OnPlay(new BlockingPlayerChoiceContext(), fakePlay);
            Assert(enemy.GetPowerAmount<WeakPower>() == ThingsBlindCrabInkwell.InkyWeakAmount,
                "Inky-enchanted Taunt applies 1 Weak in combat");
        }
        finally
        {
            DeactivateSyntheticCombat();
            DetachPlayers(roomSkill, run1Skill);
        }

        // Case 1c: Lethal Soak at 6 HP kills cleanly without enchanting post-mortem
        RunState run1Lethal = SetupTestRun("bci-soak-lethal");
        Player p1Lethal = run1Lethal.Players[0];
        p1Lethal.Creature.SetCurrentHpInternal(ThingsBlindCrabInkwell.PinchDamage);
        CardModel strikeLethal = p1Lethal.Deck.Cards.First(c => c is StrikeIronclad);
        var ev1Lethal = BeginEventForPlayer<ThingsBlindCrabInkwell>(p1Lethal, run1Lethal);
        Assert(ev1Lethal.CurrentOptions[0].WillKillPlayer!(p1Lethal), "Lethal SOAK warns player");
        using (ProbeRuntimeApi.UseSelector(new ProbeCardSelector(targetPredicate: c => c == strikeLethal)))
            await ev1Lethal.CurrentOptions[0].Chosen();
        Assert(p1Lethal.Creature.IsDead && ev1Lethal.IsFinished && strikeLethal.Enchantment == null,
            "Lethal Soak kills player without enchanting post-mortem");

        // Case 2: Rewrite 1 non-Curse card -> 1 Colorless card (free, 0 HP damage; cancel preserves deck)
        RunState run2 = SetupTestRun("bci-rewrite");
        Player p2 = run2.Players[0];
        CardModel injury = run2.CreateCard<Injury>(p2);
        await CardPileCmd.Add(injury, PileType.Deck);
        CardModel strike2 = p2.Deck.Cards.First(c => c is StrikeIronclad);
        int deckCount2 = p2.Deck.Cards.Count;
        int hp2Before = p2.Creature.CurrentHp;

        var ev2 = BeginEventForPlayer<ThingsBlindCrabInkwell>(p2, run2);
        Assert(ev2.CurrentOptions[1].WillKillPlayer == null, "REWRITE deals 0 HP damage");
        using (ProbeRuntimeApi.UseSelector(new ProbeCardSelector(-1)))
            await ev2.CurrentOptions[1].Chosen();
        Assert(!ev2.IsFinished && p2.Creature.CurrentHp == hp2Before && p2.Deck.Cards.Contains(strike2),
            "Canceling Rewrite keeps event open and preserves deck");

        var rewriteSelector = new ProbeCardSelector(targetPredicate: c => c == strike2);
        using (ProbeRuntimeApi.UseSelector(rewriteSelector))
            await ev2.CurrentOptions[1].Chosen();
        Assert(ev2.IsFinished && p2.Creature.CurrentHp == hp2Before && p2.Deck.Cards.Count == deckCount2,
            "Rewrite transforms 1 card with 0 HP damage without changing total deck size");
        Assert(!rewriteSelector.LastOffered.Contains(injury),
            "Rewrite excludes Curse cards");
        Assert(!p2.Deck.Cards.Contains(strike2) && p2.Deck.Cards.Any(c => c.Pool is ColorlessCardPool),
            "Rewrite transforms chosen Strike into 1 random Colorless card");

        // Case 3: Rinse Hands (+8 HP heal)
        RunState run3 = SetupTestRun("bci-rinse");
        Player p3 = run3.Players[0];
        p3.Creature.SetCurrentHpInternal(40);
        var ev3 = BeginEventForPlayer<ThingsBlindCrabInkwell>(p3, run3);
        Assert(!ev3.CurrentOptions[2].IsLocked && ev3.CurrentOptions[2].TextKey.Contains("RINSE", StringComparison.Ordinal),
            "BlindCrabInkwell option 3 is RINSE");
        await ev3.CurrentOptions[2].Chosen();
        Assert(ev3.IsFinished && ThingsBlindCrabInkwell.RinseHeal == 8
               && p3.Creature.CurrentHp == 40 + ThingsBlindCrabInkwell.RinseHeal,
            "RINSE heals 8 HP");
    }

    private async Task RenderLiveUiAsync()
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

        (string Key, Func<Player, RunState, EventModel> Begin, int ExpectedOpts)[] items =
        [
            ("gilded_press", (p, r) => BeginEventForPlayer<ThingsGildedPress>(p, r), 2),
            ("crooked_counterweight", (p, r) => BeginEventForPlayer<ThingsCrookedCounterweight>(p, r), 3),
            ("ant_sorting_table", (p, r) => BeginEventForPlayer<ThingsAntSortingTable>(p, r), 2),
            ("grudge_vending_machine", (p, r) => BeginEventForPlayer<ThingsGrudgeVendingMachine>(p, r), 2),
            ("blind_crab_inkwell", (p, r) => BeginEventForPlayer<ThingsBlindCrabInkwell>(p, r), 3),
        ];

        foreach (string lang in new[] { "zhs", "eng" })
        foreach (var (key, begin, expectedOpts) in items)
        {
            SaveManager.Instance.SettingsSave.Language = lang;
            LocManager.Initialize();
            RunState run = SetupTestRun($"render5-{key}-{lang}");
            Player p = run.Players[0];
            p.Gold = 100;
            EventModel model = begin(p, run);

            var world = new Control { Size = eventView.Size };
            eventView.AddChild(world);
            world.AddChild(new ColorRect { Size = eventView.Size, Color = Colors.Black });
            NEventLayout layout = GD.Load<PackedScene>(NEventLayout.defaultScenePath).Instantiate<NEventLayout>();
            world.AddChild(layout);
            layout.SetEvent(model);
            layout.SetTitle(model.Title.GetFormattedText());
            layout.SetDescription(model.Description!.GetFormattedText());
            layout.AddOptions(model.CurrentOptions);
            layout.OnSetupComplete();

            await ToSignal(GetTree().CreateTimer(2.4), SceneTreeTimer.SignalName.Timeout);
            await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
            await ToSignal(RenderingServer.Singleton, RenderingServer.SignalName.FramePostDraw);

            var opts = layout.OptionButtons.ToList();
            Assert(opts.Count == expectedOpts, $"Native layout renders {expectedOpts} options for {key} ({lang})");
            var lastBtn = opts[^1];
            float bottomY = lastBtn.GlobalPosition.Y + lastBtn.Size.Y;
            Assert(bottomY <= 1048f, $"Layout {key} ({lang}) bottomY={bottomY:F1} fits in 1080p safe zone");

            using Image img = eventView.GetTexture().GetImage();
            string pngName = $"native-event-{key}-{lang}.png";
            Assert(img.SavePng(Path.Combine(output, pngName)) == Error.Ok, $"Save {pngName}");

            world.QueueFree();
            await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
        }
        eventView.QueueFree();
        await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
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

    private sealed class SequentialCardSelector(IReadOnlyList<CardModel?> picks) : ICardSelector
    {
        private int _index;
        public Task<IEnumerable<CardModel>> GetSelectedCards(IEnumerable<CardModel> options, int minSelect, int maxSelect)
        {
            CardModel? wanted = _index < picks.Count ? picks[_index++] : null;
            List<CardModel> list = options.ToList();
            if (wanted == null || !list.Contains(wanted))
                return Task.FromResult<IEnumerable<CardModel>>([]);
            return Task.FromResult<IEnumerable<CardModel>>([wanted]);
        }

        public CardRewardSelection GetSelectedCardReward(IReadOnlyList<CardCreationResult> options, IReadOnlyList<CardRewardAlternative> alternatives) =>
            new() { card = options.FirstOrDefault()?.Card };
    }
}
