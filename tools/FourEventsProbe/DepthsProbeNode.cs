using System.Reflection;
using System.Runtime.Loader;
using System.Text.Json;
using System.Text.RegularExpressions;
using Godot;
using Godot.Bridge;
using HarmonyLib;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Context;
using MegaCrit.Sts2.Core.Entities.CardRewardAlternatives;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.Entities.Players;
using MegaCrit.Sts2.Core.Entities.Relics;
using MegaCrit.Sts2.Core.Events;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.HoverTips;
using MegaCrit.Sts2.Core.Localization;
using MegaCrit.Sts2.Core.Map;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Models.Acts;
using MegaCrit.Sts2.Core.Models.Cards;
using MegaCrit.Sts2.Core.Models.Characters;
using MegaCrit.Sts2.Core.Models.Enchantments;
using MegaCrit.Sts2.Core.Models.Potions;
using MegaCrit.Sts2.Core.Multiplayer;
using MegaCrit.Sts2.Core.Multiplayer.Serialization;
using MegaCrit.Sts2.Core.Nodes.Events;
using MegaCrit.Sts2.Core.Nodes.HoverTips;
using MegaCrit.Sts2.Core.Rooms;
using MegaCrit.Sts2.Core.Runs;
using MegaCrit.Sts2.Core.Saves;
using MegaCrit.Sts2.Core.Saves.Runs;
using MegaCrit.Sts2.Core.TestSupport;
using MegaCrit.Sts2.Core.Unlocks;
using STS2_Things.Acts;
using STS2_Things.Config;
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
            ScriptManagerBridge.LookupScriptsInAssembly(typeof(ThingsChronometerRig).Assembly);

            modHarmony = new Harmony("FourEventsProbe.ModPatches");
            modHarmony.PatchAll(typeof(ThingsChronometerRig).Assembly);

            SaveManager.Instance.InitSettingsDataForTest();
            SaveManager.Instance.InitPrefsDataForTest();
            SaveManager.Instance.SettingsSave.Language = "zhs";
            LocManager.Initialize();
            NHoverTipSet.shouldBlockHoverTips = true;

            VerifyCatalogAndResources();
            VerifyLocalizationInBothLanguages();
            await VerifyChronometerRigAsync();
            await VerifySilveredGalleryAsync();
            await VerifyCrackedBrazierAsync();
            await VerifySiltWinchAsync();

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
                        "THINGS_CHRONOMETER_RIG",
                        "THINGS_SILVERED_GALLERY",
                        "THINGS_CRACKED_BRAZIER",
                        "THINGS_SILT_WINCH",
                    },
                }, new JsonSerializerOptions { WriteIndented = true }));
            }

            NHoverTipSet.shouldBlockHoverTips = originalHoverBlock;
            modHarmony.UnpatchAll(modHarmony.Id);
            ClearRunState();
            GD.Print($"Four events probe: PASS ({_checks} assertions)");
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
        run.AppendToMapPointHistory(MapPointType.Unknown, RoomType.Event, canonical.Id);
        RunManager.Instance.EventSynchronizer.BeginEvent(canonical, false);
        EventModel? local = RunManager.Instance.EventSynchronizer.GetEventForPlayer(player);
        Assert(local is TEvent, $"BeginEvent created mutable instance for {typeof(TEvent).Name}");
        return (TEvent)local!;
    }

    private void VerifyCatalogAndResources()
    {
        Glory glory = ModelDb.Act<Glory>();
        ThingsDepths depths = ModelDb.Act<ThingsDepths>();

        Assert(glory.AllEvents.Contains(ModelDb.Event<ThingsChronometerRig>()),
            "Glory.AllEvents includes ThingsChronometerRig");
        Assert(glory.AllEvents.Contains(ModelDb.Event<ThingsSilveredGallery>()),
            "Glory.AllEvents includes ThingsSilveredGallery");
        Assert(depths.AllEvents.Contains(ModelDb.Event<ThingsCrackedBrazier>()),
            "ThingsDepths.AllEvents includes ThingsCrackedBrazier");
        Assert(depths.AllEvents.Contains(ModelDb.Event<ThingsSiltWinch>()),
            "ThingsDepths.AllEvents includes ThingsSiltWinch");

        ThingsModConfig.SetValues(new Dictionary<string, object?>
        {
            [ThingsModConfig.EventChronometerRigEnabled] = false,
            [ThingsModConfig.EventSilveredGalleryEnabled] = false,
            [ThingsModConfig.EventCrackedBrazierEnabled] = false,
            [ThingsModConfig.EventSiltWinchEnabled] = false,
        });
        Assert(!glory.AllEvents.Contains(ModelDb.Event<ThingsChronometerRig>()),
            "Disabling excludes ThingsChronometerRig from Glory");
        Assert(!glory.AllEvents.Contains(ModelDb.Event<ThingsSilveredGallery>()),
            "Disabling excludes ThingsSilveredGallery from Glory");
        Assert(!depths.AllEvents.Contains(ModelDb.Event<ThingsCrackedBrazier>()),
            "Disabling excludes ThingsCrackedBrazier from Depths");
        Assert(!depths.AllEvents.Contains(ModelDb.Event<ThingsSiltWinch>()),
            "Disabling excludes ThingsSiltWinch from Depths");
        ThingsModConfig.SetValues(ThingsModConfig.Entries.ToDictionary(e => e.Key, e => (object?)e.Default));

        if (_hasVanillaPck)
        {
            foreach ((string path, Vector2I size) in new (string, Vector2I)[]
            {
                ("res://images/events/things_chronometer_rig.png", new Vector2I(3440, 1616)),
                ("res://images/events/things_silvered_gallery.png", new Vector2I(3440, 1616)),
                ("res://images/events/things_cracked_brazier.png", new Vector2I(3440, 1616)),
                ("res://images/events/things_silt_winch.png", new Vector2I(3440, 1616)),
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

            RunState run = SetupTestRun($"loc4-{lang}");
            Player p = run.Players[0];

            var cr = BeginEventForPlayer<ThingsChronometerRig>(p, run);
            AssertTextClean(cr.Title.GetFormattedText(), $"CR Title ({lang})");
            AssertTextClean(cr.Description!.GetFormattedText(), $"CR Init ({lang})");
            foreach (string opt in new[] { "GEAR", "GEAR_NO_CARD", "GEAR_NO_GOLD", "PIN", "PIN_LOW_HP", "PIN_NO_CARD", "OIL_POTION", "OIL_GOLD" })
                AssertTextClean(FormatEventLoc(cr, $"THINGS_CHRONOMETER_RIG.pages.INITIAL.options.{opt}.description"), $"CR opt {opt} ({lang})");
            foreach (string titleKey in new[] { "OIL_POTION", "OIL_GOLD" })
                AssertTextClean(FormatEventLoc(cr, $"THINGS_CHRONOMETER_RIG.pages.INITIAL.options.{titleKey}.title"), $"CR opt {titleKey} title ({lang})");
            foreach (string page in new[] { "GEAR.description", "PIN.description", "PIN.loss", "OIL_POTION.description", "OIL_GOLD.description", "ABORTED.description" })
                AssertTextClean(FormatEventLoc(cr, $"THINGS_CHRONOMETER_RIG.pages.{page}"), $"CR page {page} ({lang})");

            var sg = BeginEventForPlayer<ThingsSilveredGallery>(p, run);
            AssertTextClean(sg.Title.GetFormattedText(), $"SG Title ({lang})");
            AssertTextClean(sg.Description!.GetFormattedText(), $"SG Init ({lang})");
            foreach (string opt in new[] { "DUPLICATE_RARE", "DUPLICATE_ANY", "DUPLICATE_LOCKED", "PAWN", "PAWN_NO_RELIC", "PAWN_NO_CARD", "PAWN_NO_GOLD", "POLISH_UPGRADE", "POLISH_HEAL" })
                AssertTextClean(FormatEventLoc(sg, $"THINGS_SILVERED_GALLERY.pages.INITIAL.options.{opt}.description"), $"SG opt {opt} ({lang})");
            foreach (string titleKey in new[] { "POLISH_UPGRADE", "POLISH_HEAL" })
                AssertTextClean(FormatEventLoc(sg, $"THINGS_SILVERED_GALLERY.pages.INITIAL.options.{titleKey}.title"), $"SG opt {titleKey} title ({lang})");
            foreach (string page in new[] { "DUPLICATE.description", "PAWN.description", "POLISH_UPGRADE.description", "POLISH_HEAL.description", "ABORTED.description" })
                AssertTextClean(FormatEventLoc(sg, $"THINGS_SILVERED_GALLERY.pages.{page}"), $"SG page {page} ({lang})");

            var cb = BeginEventForPlayer<ThingsCrackedBrazier>(p, run);
            AssertTextClean(cb.Title.GetFormattedText(), $"CB Title ({lang})");
            AssertTextClean(cb.Description!.GetFormattedText(), $"CB Init ({lang})");
            foreach (string opt in new[] { "TEMPER", "TEMPER_LOW_HP", "TEMPER_NO_CARD", "BURN_CARD", "BURN_NO_CARD", "LEAVE" })
                AssertTextClean(FormatEventLoc(cb, $"THINGS_CRACKED_BRAZIER.pages.INITIAL.options.{opt}.description"), $"CB opt {opt} ({lang})");
            AssertTextClean(FormatEventLoc(cb, "THINGS_CRACKED_BRAZIER.pages.INITIAL.options.LEAVE.title"), $"CB opt LEAVE title ({lang})");
            foreach (string page in new[] { "TEMPER.description", "TEMPER.loss", "BURN_CARD.description", "BURN_RARE.description", "LEAVE.description", "ABORTED.description" })
                AssertTextClean(FormatEventLoc(cb, $"THINGS_CRACKED_BRAZIER.pages.{page}"), $"CB page {page} ({lang})");

            var sw = BeginEventForPlayer<ThingsSiltWinch>(p, run);
            AssertTextClean(sw.Title.GetFormattedText(), $"SW Title ({lang})");
            AssertTextClean(sw.Description!.GetFormattedText(), $"SW Init ({lang})");
            foreach (string opt in new[] { "HAUL_1_GOLD", "HAUL_1", "CUT_POUCH" })
                AssertTextClean(FormatEventLoc(sw, $"THINGS_SILT_WINCH.pages.INITIAL.options.{opt}.description"), $"SW opt {opt} ({lang})");
            foreach (string titleKey in new[] { "HAUL_1_GOLD", "CUT_POUCH" })
                AssertTextClean(FormatEventLoc(sw, $"THINGS_SILT_WINCH.pages.INITIAL.options.{titleKey}.title"), $"SW opt {titleKey} title ({lang})");
            foreach (string sub in new[]
            {
                "DEPTH_2.description", "DEPTH_2.options.HAUL_2_POTION.description", "DEPTH_2.options.HAUL_2_GOLD.description", "DEPTH_2.options.STOP_1.description",
                "DEPTH_3.description", "DEPTH_3.options.HAUL_3.description", "DEPTH_3.options.HAUL_3_LOW_HP.description", "DEPTH_3.options.HAUL_3_EMPTY.description", "DEPTH_3.options.STOP_2.description",
                "HAUL_1.loss", "HAUL_3.description", "HAUL_3.loss", "STOP_1.description", "STOP_2.description", "CUT_POUCH.description"
            })
                AssertTextClean(FormatEventLoc(sw, $"THINGS_SILT_WINCH.pages.{sub}"), $"SW sub {sub} ({lang})");
        }
    }

    private async Task VerifyChronometerRigAsync()
    {
        // Option 1: Gear (Imbued on Skill for 150 Gold) + cancel before spending Gold
        RunState run1 = SetupTestRun("cr-gear");
        Player p1 = run1.Players[0];
        p1.Gold = 200;
        CardModel defend = p1.Deck.Cards.First(c => c is DefendIronclad);
        CardModel strike = p1.Deck.Cards.First(c => c is StrikeIronclad);
        var ev1 = BeginEventForPlayer<ThingsChronometerRig>(p1, run1);
        Assert(ev1.CurrentOptions.Count == 3, "ChronometerRig shows 3 initial options");

        var cancel = new ProbeCardSelector(-1);
        using (ProbeRuntimeApi.UseSelector(cancel))
            await ev1.CurrentOptions[0].Chosen();
        Assert(!ev1.IsFinished && p1.Gold == 200 && !cancel.LastOffered.Contains(strike) && cancel.LastOffered.Contains(defend),
            "Imbued only offers Skills and canceling preserves 200 Gold");

        var pickDefend = new ProbeCardSelector(targetPredicate: c => c == defend);
        using (ProbeRuntimeApi.UseSelector(pickDefend))
            await ev1.CurrentOptions[0].Chosen();
        Assert(ev1.IsFinished && ThingsChronometerRig.GearGoldCost == 150
               && p1.Gold == 200 - ThingsChronometerRig.GearGoldCost && defend.Enchantment is Imbued,
            "Gear deducts 150 Gold and enchants Defend with Imbued");

        // Option 2: Pin (PerfectFit for 7 Max HP) + cancel before Max HP loss
        RunState run2 = SetupTestRun("cr-pin");
        Player p2 = run2.Players[0];
        int maxHpBefore = p2.Creature.MaxHp;
        CardModel bash = p2.Deck.Cards.First(c => c is Bash);
        var ev2 = BeginEventForPlayer<ThingsChronometerRig>(p2, run2);
        Assert(ev2.CurrentOptions[1].WillKillPlayer != null, "Pin advertises Max HP loss");
        using (ProbeRuntimeApi.UseSelector(new ProbeCardSelector(-1)))
            await ev2.CurrentOptions[1].Chosen();
        Assert(!ev2.IsFinished && p2.Creature.MaxHp == maxHpBefore, "Canceling Pin preserves Max HP");

        using (ProbeRuntimeApi.UseSelector(new ProbeCardSelector(targetPredicate: c => c == bash)))
            await ev2.CurrentOptions[1].Chosen();
        Assert(ev2.IsFinished && ThingsChronometerRig.PinMaxHpLoss == 7
               && p2.Creature.MaxHp == maxHpBefore - ThingsChronometerRig.PinMaxHpLoss && bash.Enchantment is PerfectFit,
            "Pin deducts 7 Max HP and enchants Bash with PerfectFit");

        // Option 3a: Oil Potion (free random Potion when potion slots open)
        RunState run3 = SetupTestRun("cr-oil-potion");
        Player p3 = run3.Players[0];
        int potsBefore = p3.Potions.Count();
        int gBefore = p3.Gold;
        var ev3 = BeginEventForPlayer<ThingsChronometerRig>(p3, run3);
        Assert(!ev3.CurrentOptions[2].IsLocked && ev3.CurrentOptions[2].TextKey.Contains("OIL_POTION", StringComparison.Ordinal),
            "ChronometerRig option 3 is OIL_POTION when potion slots open");
        await ev3.CurrentOptions[2].Chosen();
        Assert(ev3.IsFinished && p3.Potions.Count() == potsBefore + 1 && p3.Gold == gBefore,
            "OIL_POTION grants 1 free Potion with Gold unchanged");

        // Option 3b: Oil Gold fallback (+35 Gold when potion belt is full)
        RunState runOilGold = SetupTestRun("cr-oil-gold");
        Player pOilGold = runOilGold.Players[0];
        while (pOilGold.HasOpenPotionSlots)
            await PotionCmd.TryToProcure(ModelDb.Potion<BlockPotion>().ToMutable(), pOilGold);
        int gFullBefore = pOilGold.Gold;
        var evOilGold = BeginEventForPlayer<ThingsChronometerRig>(pOilGold, runOilGold);
        Assert(!evOilGold.CurrentOptions[2].IsLocked && evOilGold.CurrentOptions[2].TextKey.Contains("OIL_GOLD", StringComparison.Ordinal),
            "ChronometerRig option 3 switches to OIL_GOLD when potion belt is full");
        await evOilGold.CurrentOptions[2].Chosen();
        Assert(evOilGold.IsFinished && ThingsChronometerRig.OilFallbackGold == 35
               && pOilGold.Gold == gFullBefore + ThingsChronometerRig.OilFallbackGold,
            "OIL_GOLD fallback grants 35 Gold");

        // Locks & IsAllowed check: low gold & low max HP
        RunState runLocks = SetupTestRun("cr-locks");
        Player pLocks = runLocks.Players[0];
        pLocks.Gold = ThingsChronometerRig.GearGoldCost - 1;
        pLocks.Creature.SetMaxHpInternal(ThingsChronometerRig.PinMaxHpLoss);
        Assert(!ModelDb.Event<ThingsChronometerRig>().IsAllowed(runLocks),
            "ChronometerRig IsAllowed false when Gold < 150 and Max HP <= 7");
        var evLocks = BeginEventForPlayer<ThingsChronometerRig>(pLocks, runLocks);
        Assert(evLocks.CurrentOptions[0].IsLocked && evLocks.CurrentOptions[1].IsLocked
               && !evLocks.CurrentOptions[2].IsLocked && evLocks.CurrentOptions[2].TextKey.Contains("OIL_POTION", StringComparison.Ordinal),
            "Low gold & low Max HP lock options 0 and 1 cleanly while leaving OIL_POTION unlocked");
    }

    private async Task VerifySilveredGalleryAsync()
    {
        // Option 1: Duplicate Rare (preserves Upgrade + Enchantment, adds 1 Shame curse, 0 HP loss!)
        RunState run1 = SetupTestRun("sg-rare");
        Player p1 = run1.Players[0];
        CardModel rareCard = run1.CreateCard<Feed>(p1);
        CardCmd.Upgrade(rareCard);
        CardCmd.Enchant<Sharp>(rareCard, 2m);
        await CardPileCmd.Add(rareCard, PileType.Deck);
        int hp1 = p1.Creature.CurrentHp;
        int deckBefore = p1.Deck.Cards.Count;

        var ev1 = BeginEventForPlayer<ThingsSilveredGallery>(p1, run1);
        Assert(ev1.CurrentOptions[0].WillKillPlayer == null, "Duplicate has no HP loss");
        var cancelDup = new ProbeCardSelector(-1);
        using (ProbeRuntimeApi.UseSelector(cancelDup))
            await ev1.CurrentOptions[0].Chosen();
        Assert(!ev1.IsFinished && p1.Creature.CurrentHp == hp1 && !p1.Deck.Cards.Any(c => c is Shame)
               && cancelDup.LastOffered.All(c => c.Rarity == CardRarity.Rare),
            "Duplicate only offers Rare cards when Rare exists, and cancel preserves HP without adding Shame");

        using (ProbeRuntimeApi.UseSelector(new ProbeCardSelector(targetPredicate: c => c == rareCard)))
            await ev1.CurrentOptions[0].Chosen();
        List<CardModel> clones = p1.Deck.Cards.Where(c => c.Id == rareCard.Id).ToList();
        Assert(ev1.IsFinished && p1.Creature.CurrentHp == hp1
               && p1.Deck.Cards.Count == deckBefore + 2 && clones.Count == 2
               && clones.All(c => c.IsUpgraded && c.Enchantment is Sharp)
               && p1.Deck.Cards.Count(c => c is Shame) == 1,
            "Duplicate clones Rare card preserving Upgrade & Enchantment and adds 1 Shame with 0 HP loss");

        // Fallback duplicate when NO Rare card in deck -> any card offered + 1 Shame
        RunState runNoRare = SetupTestRun("sg-norare");
        Player pNoRare = runNoRare.Players[0];
        CardModel bashNoRare = pNoRare.Deck.Cards.First(c => c is Bash);
        var evNoRare = BeginEventForPlayer<ThingsSilveredGallery>(pNoRare, runNoRare);
        Assert(!evNoRare.CurrentOptions[0].IsLocked && evNoRare.CurrentOptions[0].TextKey.Contains("DUPLICATE_ANY", StringComparison.Ordinal),
            "Without Rare cards, Duplicate smoothly falls back to DUPLICATE_ANY");
        using (ProbeRuntimeApi.UseSelector(new ProbeCardSelector(targetPredicate: c => c == bashNoRare)))
            await evNoRare.CurrentOptions[0].Chosen();
        Assert(evNoRare.IsFinished && pNoRare.Deck.Cards.Count(c => c.Id == bashNoRare.Id) == 2
               && pNoRare.Deck.Cards.Count(c => c is Shame) == 1,
            "Fallback duplicate clones chosen non-Rare card and adds 1 Shame");

        // Option 2: Pawn 75 Gold + Upgraded card -> Rare Relic (cancel returns cleanly)
        RunState run2 = SetupTestRun("sg-pawn");
        Player p2 = run2.Players[0];
        p2.Gold = 120;
        CardModel upgradedStrike = p2.Deck.Cards.First(c => c is StrikeIronclad);
        CardCmd.Upgrade(upgradedStrike);
        int relicsBefore = p2.Relics.Count;
        var ev2 = BeginEventForPlayer<ThingsSilveredGallery>(p2, run2);
        var cancelPawn = new ProbeCardSelector(-1);
        using (ProbeRuntimeApi.UseSelector(cancelPawn))
            await ev2.CurrentOptions[1].Chosen();
        Assert(!ev2.IsFinished && p2.Gold == 120 && cancelPawn.LastOffered.All(c => c.IsUpgraded),
            "Pawn only offers Upgraded cards and cancel preserves Gold");

        using (ProbeRuntimeApi.UseSelector(new ProbeCardSelector(targetPredicate: c => c == upgradedStrike)))
            await ev2.CurrentOptions[1].Chosen();
        Assert(ev2.IsFinished && ThingsSilveredGallery.PawnGoldCost == 75
               && p2.Gold == 120 - ThingsSilveredGallery.PawnGoldCost
               && !p2.Deck.Cards.Contains(upgradedStrike) && p2.Relics.Count == relicsBefore + 1
               && p2.Relics[^1].Rarity == RelicRarity.Rare,
            "Pawn spends 75 Gold, removes upgraded Strike, and grants 1 Rare Relic");

        // Option 3a: Polish Upgrade (free random Upgrade when upgradable cards exist)
        RunState run3 = SetupTestRun("sg-polish-upgrade");
        Player p3 = run3.Players[0];
        p3.Creature.SetCurrentHpInternal(40);
        int upgradedCountBefore = p3.Deck.Cards.Count(c => c.IsUpgraded);
        var ev3 = BeginEventForPlayer<ThingsSilveredGallery>(p3, run3);
        Assert(!ev3.CurrentOptions[2].IsLocked && ev3.CurrentOptions[2].TextKey.Contains("POLISH_UPGRADE", StringComparison.Ordinal),
            "SilveredGallery option 3 is POLISH_UPGRADE when upgradable cards exist");
        await ev3.CurrentOptions[2].Chosen();
        Assert(ev3.IsFinished && p3.Deck.Cards.Count(c => c.IsUpgraded) == upgradedCountBefore + 1
               && p3.Creature.CurrentHp == 40,
            "POLISH_UPGRADE upgrades 1 random card with HP unchanged");

        // Option 3b: Polish Heal fallback (+10 HP when all cards are already upgraded)
        RunState runHeal = SetupTestRun("sg-polish-heal");
        Player pHeal = runHeal.Players[0];
        foreach (CardModel c in pHeal.Deck.Cards.Where(c => c.IsUpgradable).ToList())
            CardCmd.Upgrade(c);
        pHeal.Creature.SetCurrentHpInternal(40);
        var evHeal = BeginEventForPlayer<ThingsSilveredGallery>(pHeal, runHeal);
        Assert(!evHeal.CurrentOptions[2].IsLocked && evHeal.CurrentOptions[2].TextKey.Contains("POLISH_HEAL", StringComparison.Ordinal),
            "SilveredGallery option 3 switches to POLISH_HEAL when no upgradable cards remain");
        await evHeal.CurrentOptions[2].Chosen();
        Assert(evHeal.IsFinished && ThingsSilveredGallery.PolishFallbackHeal == 10
               && pHeal.Creature.CurrentHp == 40 + ThingsSilveredGallery.PolishFallbackHeal,
            "POLISH_HEAL heals 10 HP");
    }

    private async Task VerifyCrackedBrazierAsync()
    {
        // Option 1: Temper -> Tezcatara's Ember (0 cost + Eternal + non-X filter) for 8 Max HP + 2 Eternal Burns
        RunState run1 = SetupTestRun("cb-temper");
        Player p1 = run1.Players[0];
        CardModel bash = p1.Deck.Cards.First(c => c is Bash);
        CardModel whirlwind = run1.CreateCard<Whirlwind>(p1);
        await CardPileCmd.Add(whirlwind, PileType.Deck);
        int maxHpBefore = p1.Creature.MaxHp;

        var ev1 = BeginEventForPlayer<ThingsCrackedBrazier>(p1, run1);
        Assert(ev1.CurrentOptions.Count == 2 && !ev1.CurrentOptions[0].IsLocked && !ev1.CurrentOptions[1].IsLocked
               && ev1.CurrentOptions[0].WillKillPlayer != null,
            "CrackedBrazier shows 2 initial options [TEMPER, BURN_CARD] with Max HP warning on TEMPER");
        CardHoverTip? burnTip = ev1.CurrentOptions[0].HoverTips.OfType<CardHoverTip>().FirstOrDefault(tip => tip.Card is Burn);
        Assert(burnTip != null && burnTip.Card.Type == CardType.Status && burnTip.Card.Keywords.Contains(CardKeyword.Eternal) && !burnTip.Card.IsRemovable,
            "Temper option hover tips preview Burn status card with Eternal keyword attached");

        var cancelSel = new ProbeCardSelector(-1);
        using (ProbeRuntimeApi.UseSelector(cancelSel))
            await ev1.CurrentOptions[0].Chosen();
        Assert(!ev1.IsFinished && p1.Creature.MaxHp == maxHpBefore && !cancelSel.LastOffered.Contains(whirlwind)
               && !p1.Deck.Cards.Any(c => c is Burn),
            "Temper excludes X-cost cards and cancel preserves Max HP without adding Eternal Burns");

        using (ProbeRuntimeApi.UseSelector(new ProbeCardSelector(targetPredicate: c => c == bash)))
            await ev1.CurrentOptions[0].Chosen();
        List<CardModel> burns = p1.Deck.Cards.Where(c => c is Burn).ToList();
        CardModel? burn = burns.FirstOrDefault();
        Assert(ev1.IsFinished && ThingsCrackedBrazier.TemperMaxHpLoss == 8
               && ThingsCrackedBrazier.TemperEternalBurnCount == 2
               && p1.Creature.MaxHp == maxHpBefore - ThingsCrackedBrazier.TemperMaxHpLoss
               && bash.Enchantment is TezcatarasEmber
               && bash.EnergyCost.GetWithModifiers(CostModifiers.None) == 0
               && bash.Keywords.Contains(CardKeyword.Eternal)
               && burns.Count == ThingsCrackedBrazier.TemperEternalBurnCount
               && burns.All(b => b.Type == CardType.Status
                                 && !b.CanonicalKeywords.Contains(CardKeyword.Eternal)
                                 && b.Keywords.Contains(CardKeyword.Eternal)
                                 && !b.IsRemovable),
            "Temper deducts 8 Max HP, adds 2 non-canonical Eternal Burn status cards, drops cost to 0, and grants Eternal via Tezcatara's Ember");

        CardModel clonedBurn = (CardModel)burn!.MutableClone();
        Assert(clonedBurn.Keywords.Contains(CardKeyword.Eternal) && !clonedBurn.IsRemovable,
            "MutableClone preserves added Eternal keyword on Burn");

        SerializableCard savedBurn = burn.ToSerializable();
        Assert(savedBurn.Props?.bools?.Any(b => b.name == "ThingsEternalKeyword" && b.value) == true,
            "Eternal Burn writes ThingsEternalKeyword into SerializableCard.Props.bools");

        var writer = new PacketWriter();
        writer.Reset();
        savedBurn.Serialize(writer);
        var reader = new PacketReader();
        reader.Reset(writer.Buffer);
        var packetBurn = new SerializableCard();
        packetBurn.Deserialize(reader);
        CardModel restoredFromPacket = CardModel.FromSerializable(packetBurn);
        Assert(restoredFromPacket is Burn && restoredFromPacket.Keywords.Contains(CardKeyword.Eternal) && !restoredFromPacket.IsRemovable,
            "Multiplayer packet roundtrip preserves Eternal keyword on Burn");

        string jsonBurn = JsonSerializer.Serialize(savedBurn, JsonSerializationUtility.GetTypeInfo<SerializableCard>());
        SerializableCard? fromJson = JsonSerializer.Deserialize(jsonBurn, JsonSerializationUtility.GetTypeInfo<SerializableCard>());
        CardModel restoredFromJson = CardModel.FromSerializable(fromJson!);
        Assert(restoredFromJson is Burn && restoredFromJson.Keywords.Contains(CardKeyword.Eternal) && !restoredFromJson.IsRemovable,
            "JSON save/load roundtrip preserves Eternal keyword on Burn");

        CardModel plainBurn = run1.CreateCard<Burn>(p1);
        Assert(plainBurn.ToSerializable().Props == null && bash.ToSerializable().Props == null,
            "Plain Burn and Tezcatara's Ember cards do not emit extra ThingsEternalKeyword props");

        // Option 2a: Burn Common card -> 0 HP loss, remove, adds 1 Disperse-enchanted Burn, NO Common Relic
        RunState run2 = SetupTestRun("cb-burn-common");
        Player p2 = run2.Players[0];
        CardModel strike = p2.Deck.Cards.First(c => c is StrikeIronclad);
        int hp2 = p2.Creature.CurrentHp;
        int relics2 = p2.Relics.Count;
        var ev2 = BeginEventForPlayer<ThingsCrackedBrazier>(p2, run2);
        Assert(ev2.CurrentOptions[1].WillKillPlayer == null, "BURN_CARD has no HP damage");
        using (ProbeRuntimeApi.UseSelector(new ProbeCardSelector(-1)))
            await ev2.CurrentOptions[1].Chosen();
        Assert(!ev2.IsFinished && p2.Creature.CurrentHp == hp2 && !p2.Deck.Cards.Any(c => c is Burn),
            "Cancel burn preserves HP and adds no Burn");

        using (ProbeRuntimeApi.UseSelector(new ProbeCardSelector(targetPredicate: c => c == strike)))
            await ev2.CurrentOptions[1].Chosen();
        CardModel? dispersedBurn2 = p2.Deck.Cards.FirstOrDefault(c => c is Burn);
        Assert(ev2.IsFinished && p2.Creature.CurrentHp == hp2
               && !p2.Deck.Cards.Contains(strike)
               && !p2.Deck.Cards.Any(c => c is Guilty)
               && dispersedBurn2 != null
               && dispersedBurn2.Enchantment is ThingsDisperse
               && dispersedBurn2.Keywords.Contains(CardKeyword.Ethereal)
               && p2.Relics.Count == relics2,
            "Burning non-Rare removes card, adds 1 Disperse-enchanted Burn with Ethereal and 0 HP loss");

        CardModel restoredDispersedBurn = CardModel.FromSerializable(dispersedBurn2!.ToSerializable());
        Assert(restoredDispersedBurn is Burn
               && restoredDispersedBurn.Enchantment is ThingsDisperse
               && restoredDispersedBurn.Keywords.Contains(CardKeyword.Ethereal),
            "Disperse-enchanted Burn survives SerializableCard roundtrip");

        // Option 2b: Burn Rare card -> 0 HP loss, remove, adds 1 Disperse-enchanted Burn, AND grants 1 Common Relic!
        RunState run3 = SetupTestRun("cb-burn-rare");
        Player p3 = run3.Players[0];
        CardModel rareBurn = run3.CreateCard<Feed>(p3);
        await CardPileCmd.Add(rareBurn, PileType.Deck);
        int hp3 = p3.Creature.CurrentHp;
        int maxHp3 = p3.Creature.MaxHp;
        int relics3 = p3.Relics.Count;
        var ev3 = BeginEventForPlayer<ThingsCrackedBrazier>(p3, run3);
        using (ProbeRuntimeApi.UseSelector(new ProbeCardSelector(targetPredicate: c => c == rareBurn)))
            await ev3.CurrentOptions[1].Chosen();
        int maxHpGain3 = Math.Max(0, p3.Creature.MaxHp - maxHp3);
        CardModel? dispersedBurn3 = p3.Deck.Cards.FirstOrDefault(c => c is Burn);
        Assert(ev3.IsFinished && p3.Creature.CurrentHp == hp3 + maxHpGain3
               && !p3.Deck.Cards.Contains(rareBurn)
               && !p3.Deck.Cards.Any(c => c is Guilty)
               && dispersedBurn3 != null
               && dispersedBurn3.Enchantment is ThingsDisperse
               && dispersedBurn3.Keywords.Contains(CardKeyword.Ethereal)
               && p3.Relics.Count == relics3 + 1
               && p3.Relics[^1].Rarity == RelicRarity.Common,
            $"Burning Rare card grants 1 bonus Common Relic + 1 Disperse Burn (hp={p3.Creature.CurrentHp}, expected={hp3 + maxHpGain3}, relic={p3.Relics[^1].Id.Entry})");

        // Single-locked check: low Max HP locks TEMPER while BURN_CARD remains unlocked -> 2 options, NO LEAVE fallback
        RunState runSingleLock = SetupTestRun("cb-single-lock");
        Player pSingleLock = runSingleLock.Players[0];
        pSingleLock.Creature.SetMaxHpInternal(ThingsCrackedBrazier.TemperMaxHpLoss);
        var evSingleLock = BeginEventForPlayer<ThingsCrackedBrazier>(pSingleLock, runSingleLock);
        Assert(evSingleLock.CurrentOptions.Count == 2
               && evSingleLock.CurrentOptions[0].IsLocked && evSingleLock.CurrentOptions[0].TextKey.EndsWith(".TEMPER_LOW_HP", StringComparison.Ordinal)
               && !evSingleLock.CurrentOptions[1].IsLocked,
            "CrackedBrazier keeps 2 options without LEAVE when only TEMPER is locked");

        // All-locked zero-softlock fallback: low Max HP + no removable cards locks BOTH options and appends LEAVE as 3rd option
        RunState runAllLocked = SetupTestRun("cb-all-locked");
        Player pAllLocked = runAllLocked.Players[0];
        foreach (CardModel c in pAllLocked.Deck.Cards.ToList())
            await CardPileCmd.RemoveFromDeck(c);
        CardModel eternalBurn = runAllLocked.CreateCard<Burn>(pAllLocked);
        eternalBurn.AddKeyword(CardKeyword.Eternal);
        await CardPileCmd.Add(eternalBurn, PileType.Deck);
        pAllLocked.Creature.SetMaxHpInternal(ThingsCrackedBrazier.TemperMaxHpLoss);
        Assert(!ModelDb.Event<ThingsCrackedBrazier>().IsAllowed(runAllLocked),
            "CrackedBrazier IsAllowed false when Max HP <= 8 and no removable cards exist");
        var evAllLocked = BeginEventForPlayer<ThingsCrackedBrazier>(pAllLocked, runAllLocked);
        Assert(evAllLocked.CurrentOptions.Count == 3
               && evAllLocked.CurrentOptions[0].IsLocked && evAllLocked.CurrentOptions[0].TextKey.EndsWith(".TEMPER_LOW_HP", StringComparison.Ordinal)
               && evAllLocked.CurrentOptions[1].IsLocked && evAllLocked.CurrentOptions[1].TextKey.EndsWith(".BURN_NO_CARD", StringComparison.Ordinal)
               && !evAllLocked.CurrentOptions[2].IsLocked && evAllLocked.CurrentOptions[2].TextKey.EndsWith(".LEAVE", StringComparison.Ordinal),
            "All-locked CrackedBrazier appends zero-softlock LEAVE fallback as 3rd option");
        await evAllLocked.CurrentOptions[2].Chosen();
        Assert(evAllLocked.IsFinished, "CrackedBrazier all-locked LEAVE fallback finishes cleanly");
    }

    private async Task VerifySiltWinchAsync()
    {
        // Full 3-stage escalation (Gold path): Haul 1 (-30G -> 3 upgraded Common/Uncommon card choices) -> Haul 2 (Clumsy + 55G + Potion) -> Haul 3 (-8 Max HP + Uncommon/Rare Relic + Decay)
        RunState run1 = SetupTestRun("sw-deep");
        Player p1 = run1.Players[0];
        p1.Gold = 50;
        int hp0 = p1.Creature.CurrentHp;
        int maxHp0 = p1.Creature.MaxHp;
        int deckBefore = p1.Deck.Cards.Count;
        int potsBefore = p1.Potions.Count();
        int relicsBefore = p1.Relics.Count;

        var ev1 = BeginEventForPlayer<ThingsSiltWinch>(p1, run1);
        Assert(ev1.CurrentOptions.Count == 2
               && ev1.CurrentOptions[0].TextKey.Contains("HAUL_1_GOLD", StringComparison.Ordinal)
               && ev1.CurrentOptions[0].WillKillPlayer == null,
            "SiltWinch shows HAUL_1_GOLD when Gold >= 30");
        var rewardSel = new ProbeCardSelector();
        using (ProbeRuntimeApi.UseSelector(rewardSel))
            await ev1.CurrentOptions[0].Chosen();

        Assert(!ev1.IsFinished && ThingsSiltWinch.Pull1GoldCost == 30
               && p1.Gold == 50 - ThingsSiltWinch.Pull1GoldCost
               && p1.Creature.CurrentHp == hp0,
            "Haul 1 Gold path spends 30G with 0 HP damage and keeps event open on DEPTH_2");
        Assert(rewardSel.LastRewardCards.Count == 3
               && rewardSel.LastRewardCards.All(c => c.Rarity is CardRarity.Common or CardRarity.Uncommon && (!c.IsUpgradable || c.IsUpgraded)),
            "Haul 1 offers 3 upgraded Common/Uncommon card choices");
        Assert(p1.Deck.Cards.Count == deckBefore + 1, "Haul 1 card reward adds selected upgraded card to deck");
        Assert(ev1.CurrentOptions.Count == 2
               && ev1.CurrentOptions[0].TextKey.Contains("HAUL_2_POTION", StringComparison.Ordinal)
               && ev1.CurrentOptions[0].WillKillPlayer == null,
            "DEPTH_2 offers HAUL_2_POTION (no HP damage) and STOP_1");

        await ev1.CurrentOptions[0].Chosen();
        Assert(!ev1.IsFinished && ThingsSiltWinch.Pull2Gold == 55
               && p1.Creature.CurrentHp == hp0
               && p1.Gold == 50 - ThingsSiltWinch.Pull1GoldCost + ThingsSiltWinch.Pull2Gold
               && p1.Potions.Count() == potsBefore + 1
               && p1.Deck.Cards.OfType<Clumsy>().Count() == 1,
            "Haul 2 adds 1 Clumsy, grants 55 Gold + 1 Potion with 0 HP loss, and transitions to DEPTH_3");
        Assert(ev1.CurrentOptions.Count == 2 && ev1.CurrentOptions[0].WillKillPlayer != null,
            "DEPTH_3 offers HAUL_3 (Max HP warning) and STOP_2");

        await ev1.CurrentOptions[0].Chosen();
        int haul3RelicMaxHpBonus = p1.Relics[^1].Id.Entry switch { "PEAR" => 10, "MANGO" => 14, _ => 0 };
        Assert(ev1.IsFinished && ThingsSiltWinch.Pull3MaxHpLoss == 8
               && p1.Creature.MaxHp == maxHp0 - ThingsSiltWinch.Pull3MaxHpLoss + haul3RelicMaxHpBonus
               && p1.Relics.Count == relicsBefore + 1
               && p1.Relics[^1].Rarity is RelicRarity.Uncommon or RelicRarity.Rare
               && p1.Deck.Cards.OfType<Decay>().Count() == 1,
            "Haul 3 deducts 8 Max HP, grants Uncommon/Rare Relic, and adds 1 Decay");

        // Haul 1 low-gold HP fallback (-5 HP) + lethal check
        RunState runLowGold = SetupTestRun("sw-low-gold");
        Player pLow = runLowGold.Players[0];
        pLow.Gold = 0;
        int hpLow = pLow.Creature.CurrentHp;
        var evLow = BeginEventForPlayer<ThingsSiltWinch>(pLow, runLowGold);
        Assert(evLow.CurrentOptions[0].TextKey.EndsWith(".HAUL_1", StringComparison.Ordinal)
               && evLow.CurrentOptions[0].WillKillPlayer != null,
            "Low gold switches Haul 1 to HAUL_1 HP fallback with damage warning");
        using (ProbeRuntimeApi.UseSelector(new ProbeCardSelector()))
            await evLow.CurrentOptions[0].Chosen();
        Assert(!evLow.IsFinished && ThingsSiltWinch.Pull1FallbackDamage == 5
               && pLow.Creature.CurrentHp == hpLow - ThingsSiltWinch.Pull1FallbackDamage && pLow.Gold == 0,
            "Haul 1 HP fallback deals 5 HP damage and reaches DEPTH_2");

        RunState runLethal = SetupTestRun("sw-haul1-lethal");
        Player pLethal = runLethal.Players[0];
        pLethal.Gold = 0;
        pLethal.Creature.SetCurrentHpInternal(ThingsSiltWinch.Pull1FallbackDamage);
        Assert(!ModelDb.Event<ThingsSiltWinch>().IsAllowed(runLethal),
            "SiltWinch IsAllowed false at 0 Gold and <=5 HP");
        var evLethal = BeginEventForPlayer<ThingsSiltWinch>(pLethal, runLethal);
        Assert(evLethal.CurrentOptions[0].WillKillPlayer!(pLethal), "Lethal Haul 1 fallback warns player");
        await evLethal.CurrentOptions[0].Chosen();
        Assert(evLethal.IsFinished && pLethal.Creature.IsDead, "Lethal Haul 1 fallback kills cleanly");

        // Haul 2 full-potion fallback grants +20 extra Gold (total +75 Gold), and Stop works cleanly
        RunState runFull = SetupTestRun("sw-full-pot");
        Player pFull = runFull.Players[0];
        while (pFull.HasOpenPotionSlots)
            await PotionCmd.TryToProcure(ModelDb.Potion<BlockPotion>().ToMutable(), pFull);
        pFull.Gold = 50;
        var evFull = BeginEventForPlayer<ThingsSiltWinch>(pFull, runFull);
        using (ProbeRuntimeApi.UseSelector(new ProbeCardSelector()))
            await evFull.CurrentOptions[0].Chosen();
        Assert(evFull.CurrentOptions[0].TextKey.Contains("HAUL_2_GOLD", StringComparison.Ordinal),
            "Full potion slots shows HAUL_2_GOLD upfront");
        await evFull.CurrentOptions[0].Chosen();
        Assert(!evFull.IsFinished && ThingsSiltWinch.Pull2PotionFallbackGold == 20
               && pFull.Gold == 50 - ThingsSiltWinch.Pull1GoldCost + ThingsSiltWinch.Pull2Gold + ThingsSiltWinch.Pull2PotionFallbackGold
               && pFull.Deck.Cards.OfType<Clumsy>().Count() == 1,
            "Haul 2 full-potion fallback grants 75 Gold total + 1 Clumsy");
        await evFull.CurrentOptions[1].Chosen();
        Assert(evFull.IsFinished, "STOP_2 finishes event cleanly");

        // Early STOP_1 works + CUT_POUCH grants 25 Gold
        RunState runStop1 = SetupTestRun("sw-stop1");
        Player pStop1 = runStop1.Players[0];
        var evStop1 = BeginEventForPlayer<ThingsSiltWinch>(pStop1, runStop1);
        using (ProbeRuntimeApi.UseSelector(new ProbeCardSelector()))
            await evStop1.CurrentOptions[0].Chosen();
        await evStop1.CurrentOptions[1].Chosen();
        Assert(evStop1.IsFinished, "STOP_1 finishes cleanly after Haul 1");

        RunState runPouch = SetupTestRun("sw-pouch");
        Player pPouch = runPouch.Players[0];
        int gBefore = pPouch.Gold;
        var evPouch = BeginEventForPlayer<ThingsSiltWinch>(pPouch, runPouch);
        Assert(evPouch.CurrentOptions.Count == 2 && !evPouch.CurrentOptions[1].IsLocked
               && evPouch.CurrentOptions[1].TextKey.Contains("CUT_POUCH", StringComparison.Ordinal),
            "SiltWinch option 2 is CUT_POUCH");
        await evPouch.CurrentOptions[1].Chosen();
        Assert(evPouch.IsFinished && ThingsSiltWinch.PouchGold == 25
               && pPouch.Gold == gBefore + ThingsSiltWinch.PouchGold,
            "CUT_POUCH finishes cleanly and grants 25 Gold");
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
            ("chronometer_rig", (p, r) => BeginEventForPlayer<ThingsChronometerRig>(p, r), 3),
            ("silvered_gallery", (p, r) => BeginEventForPlayer<ThingsSilveredGallery>(p, r), 3),
            ("cracked_brazier", (p, r) => BeginEventForPlayer<ThingsCrackedBrazier>(p, r), 2),
            ("silt_winch", (p, r) => BeginEventForPlayer<ThingsSiltWinch>(p, r), 2),
        ];

        foreach (string lang in new[] { "zhs", "eng" })
        foreach (var (key, begin, expectedOpts) in items)
        {
            SaveManager.Instance.SettingsSave.Language = lang;
            LocManager.Initialize();
            RunState run = SetupTestRun($"render4-{key}-{lang}");
            Player p = run.Players[0];
            p.Gold = 200;
            CardModel previewRare = run.CreateCard<Feed>(p);
            CardCmd.Upgrade(previewRare);
            await CardPileCmd.Add(previewRare, PileType.Deck);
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
        public List<CardModel> LastRewardCards { get; } = [];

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

        public CardRewardSelection GetSelectedCardReward(IReadOnlyList<CardCreationResult> options, IReadOnlyList<CardRewardAlternative> alternatives)
        {
            LastRewardCards.Clear();
            LastRewardCards.AddRange(options.Select(o => o.Card));
            return new() { card = options.FirstOrDefault()?.Card };
        }
    }
}
