using System.Reflection;
using System.Runtime.Loader;
using System.Text.Json;
using System.Security.Cryptography;
using Godot;
using Godot.Bridge;
using HarmonyLib;
using MegaCrit.Sts2.Core.Combat;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Context;
using MegaCrit.Sts2.Core.Entities.Players;
using MegaCrit.Sts2.Core.Entities.Creatures;
using MegaCrit.Sts2.Core.Entities.Ascension;
using MegaCrit.Sts2.Core.Entities.Relics;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.Hooks;
using MegaCrit.Sts2.Core.Localization;
using MegaCrit.Sts2.Core.Modding;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Models.CardPools;
using MegaCrit.Sts2.Core.Models.Characters;
using MegaCrit.Sts2.Core.Models.Cards;
using MegaCrit.Sts2.Core.Models.Potions;
using MegaCrit.Sts2.Core.Models.RelicPools;
using MegaCrit.Sts2.Core.Multiplayer;
using MegaCrit.Sts2.Core.Multiplayer.Serialization;
using MegaCrit.Sts2.Core.Rooms;
using MegaCrit.Sts2.Core.Runs;
using MegaCrit.Sts2.Core.Saves;
using MegaCrit.Sts2.Core.Saves.Runs;
using MegaCrit.Sts2.Core.TestSupport;
using MegaCrit.Sts2.Core.Unlocks;
using STS2_Things.Acts;
using STS2_Things.Cards;
using STS2_Things.Encounters;
using STS2_Things.Events;
using STS2_Things.Relics;

public partial class DepthsProbeNode : Node
{
    private string _root = null!;
    private static int _checks;
    private static readonly ThrowingPlayerChoiceContext Choice = new();
    private static bool SkipUiGuard() => false;
    private static void Assert(bool condition, string message)
    {
        if (!condition) throw new InvalidOperationException(message);
        _checks++;
    }
    public override void _Ready()
    {
        AssemblyLoadContext.Default.Resolving += ResolveRuntimeDependency;
        EnsureRuntimeDependency("Sentry"); EnsureRuntimeDependency("Sentry.Godot");
        _ = Run();
    }
    private async Task Run()
    {
        try
        {
            _root = Path.GetFullPath(Path.Combine(ProjectSettings.GlobalizePath("res://"), "../.."));
            TestMode.TurnOnInternal();
            string vanillaPck = System.Environment.GetEnvironmentVariable("THINGS_VANILLA_PCK")
                ?? "D:/Steam/steamapps/common/Slay the Spire 2/SlayTheSpire2.pck";
            Assert(ProjectSettings.LoadResourcePack(vanillaPck), "Native PCK");
            Assert(ProjectSettings.LoadResourcePack(System.Environment.GetEnvironmentVariable("THINGS_PROBE_PCK")!), "Final mod PCK");
            ModHelper.AddModelToPool<IroncladCardPool, ThingsCollision>();
            ModHelper.AddModelToPool<DefectCardPool, ThingsReuse>();
            ModHelper.AddModelToPool<DefectCardPool, ThingsGeneReprogramming>();
            ModHelper.AddModelToPool<DefectCardPool, ThingsComputeReallocation>();
            ModHelper.AddModelToPool<EventCardPool, ThingsSurrender>();
            ModHelper.AddModelToPool<SilentCardPool, ThingsSoulfyshDisease>();
            ModHelper.AddModelToPool<SilentCardPool, ThingsPackUp>();
            ModHelper.AddModelToPool<SilentCardPool, ThingsDestroyEvidence>();
            ModHelper.AddModelToPool<NecrobinderCardPool, ThingsPamper>();
            ModHelper.AddModelToPool<NecrobinderCardPool, ThingsSoulPlunder>();
            ModHelper.AddModelToPool<TokenCardPool, ThingsLeechParasite>();
            ModHelper.AddModelToPool<TokenCardPool, ThingsSnailCrystalChip>();
            ModHelper.AddModelToPool<TokenCardPool, ThingsCaveGodBrokenBladeTrial>();
            ModHelper.AddModelToPool<TokenCardPool, ThingsCaveGodShatteredShieldTrial>();

            ModHelper.AddModelToPool<EventRelicPool, ThingsWhiteFlag>();
            ModHelper.AddModelToPool<EventRelicPool, ThingsCurseRemover>();
            ModHelper.AddModelToPool<EventRelicPool, ThingsMagicGlove>();
            ModHelper.AddModelToPool<EventRelicPool, ThingsAlmondWater>();
            ModHelper.AddModelToPool<EventRelicPool, ThingsMedusaHair>();
            ModHelper.AddModelToPool<EventRelicPool, ThingsShadowClaimTicket>();
            ModHelper.AddModelToPool<EventRelicPool, ThingsBottledEcho>();
            ModHelper.AddModelToPool<EventRelicPool, ThingsMycelialDeposit>();
            ModHelper.AddModelToPool<EventRelicPool, ThingsBorrowedEmber>();
            ModHelper.AddModelToPool<EventRelicPool, ThingsAnestheticChart>();
            ModHelper.AddModelToPool<EventRelicPool, ThingsReturnReceipt>();
            ModHelper.AddModelToPool<EventRelicPool, ThingsNarrowViewfinder>();
            ModHelper.AddModelToPool<EventRelicPool, ThingsHotWaxParcel>();
            ModHelper.AddModelToPool<EventRelicPool, ThingsChilledWaxParcel>();
            typeof(ThingsAnestheticChart).Assembly.GetType("STS2_Things.Platform.Sts2VersionSeam")!
                .GetMethod("InitializeBeforeModelDatabase",BindingFlags.Static|BindingFlags.Public)!.Invoke(null,null);
            InitializeModelDb();
            ScriptManagerBridge.LookupScriptsInAssembly(typeof(ModelDb).Assembly);
            SaveManager.Instance.InitSettingsDataForTest(); SaveManager.Instance.InitPrefsDataForTest();
            var host = new Harmony("DepthsRiskEventsProbe.UiHost");
            host.Patch(AccessTools.Method(typeof(CombatStateTracker), "NotifyCombatStateChanged"),
                prefix: new HarmonyMethod(typeof(DepthsProbeNode), nameof(SkipUiGuard)));
            foreach (string lang in new[] {"zhs", "eng"})
            {
                SaveManager.Instance.SettingsSave.Language = lang; LocManager.Initialize();
                await VerifyBranches();
                await VerifyAnesthesia();
                await VerifyAllOtherDepthsEvents(lang);
            }
            if (System.Environment.GetEnvironmentVariable("THINGS_RISK_RENDER") == "1") await RenderEventLayouts();
            host.UnpatchAll(host.Id); DeactivateSyntheticCombat();
            EventModel[] updatedEvents =
            [
                ModelDb.Event<ThingsRealityAlignedHouses>(),
                ModelDb.Event<ThingsShadowCloakroom>(),
                ModelDb.Event<ThingsEchoingWell>(),
                ModelDb.Event<ThingsPoliteMaw>(),
                ModelDb.Event<ThingsMycelialBank>(),
                ModelDb.Event<ThingsUnlitFire>(),
                ModelDb.Event<ThingsRelicWorkshop>(),
                ModelDb.Event<ThingsPotionTasting>(),
                ModelDb.Event<ThingsNarrowGate>(),
                ModelDb.Event<ThingsBitingChest>(),
                ModelDb.Event<ThingsCrowdedWard>(),
            ];
            foreach (var canonical in updatedEvents)
            {
                Assert(ModelDb.Act<ThingsDepths>().AllEvents.Any(e => e.Id == canonical.Id), "Depths event in pool: " + canonical.Id.Entry);
                foreach (string path in canonical.GetAssetPaths(NewRun("asset-check"))) Assert(ResourceLoader.Exists(path), "Event asset: " + path);
            }
            var icon = ModelDb.Relic<ThingsAnestheticChart>();
            Assert(icon.Icon.GetSize() == new Vector2(85,85) && icon.BigIcon.GetSize() == new Vector2(256,256), "Relic sizes");
            Assert(icon.IconOutline.GetSize() == new Vector2(85,85), "Relic outline");
            Assert(!icon.ToMutable().IsTradable, "Debt cannot be traded away");
            foreach (string key in new[] {"things_biting_chest","things_crowded_ward"})
            {
                using var packed = ResourceLoader.Load<Texture2D>($"res://images/events/{key}.png").GetImage();
                using var selected = Image.LoadFromFile(Path.Combine(_root,$"images/events/{key}.png"));
                bool wasCompressed = packed.IsCompressed();
                if (wasCompressed) packed.Decompress();
                packed.Convert(Image.Format.Rgba8);selected.Convert(Image.Format.Rgba8);
                Assert(packed.GetSize() == new Vector2I(3440,1616),"Native portrait canvas");
                if (!wasCompressed)
                    Assert(SHA256.HashData(packed.GetData()).SequenceEqual(SHA256.HashData(selected.GetData())),"Final packaged portrait pixels: "+key);
                else
                    Assert(packed.GetSize() == selected.GetSize() && packed.GetData().Length == selected.GetData().Length, "Final BC7 packaged portrait dimensions: "+key);
            }
            var output = System.Environment.GetEnvironmentVariable("THINGS_PROBE_OUTPUT")!;
            File.WriteAllText(Path.Combine(output, "behavior-report.json"), JsonSerializer.Serialize(new
            {
                assertions = _checks, languages = new[] {"zhs", "eng"}, simulatedPlayerCounts = new[] {1,2,3,4},
                checks = "Both chest RNG outcomes, deterministic seed, all five choices, repeat clicks, depleted bags, HP cap, lethal warnings, owner isolation, native hand draw, modifiers, two-combat expiry and save round trip",
                limitation = "Native single-process model probe; not a real multiplayer session"
            }, new JsonSerializerOptions {WriteIndented = true}));
            GD.Print($"Depths risk events probe: PASS ({_checks} assertions)"); GetTree().Quit(0);
        }
        catch (Exception e) {GD.PushError(e.ToString()); GetTree().Quit(1);}
    }
    private RunState NewRun(string seed, int count = 1)
    {
        DeactivateSyntheticCombat();
        var players = Enumerable.Range(1,count).Select(i => Player.CreateForNewRun<Ironclad>(UnlockState.all,(ulong)i)).ToList();
        var run = ProbeRuntimeApi.CreateForNewRun(players, ActModel.GetDefaultList().Select(a => a.ToMutable()).ToList(), [], GameMode.Standard,0,seed);
        foreach (var p in players)
            if (!p.RelicGrabBag.IsPopulated) p.RelicGrabBag.Populate(p,run.Rng.UpFront);
        typeof(RunManager).GetProperty("State",BindingFlags.NonPublic|BindingFlags.Instance)!.SetValue(RunManager.Instance,run);
        typeof(RunManager).GetProperty("NetService")!.SetValue(RunManager.Instance,new NetSingleplayerGameService());
        typeof(RunManager).GetProperty("AscensionManager")!.SetValue(RunManager.Instance,ProbeRuntimeApi.Ascension(0));
        LocalContext.NetId = players[0].NetId;
        return run;
    }
    private async Task<T> Begin<T>(Player owner) where T : EventModel
    {
        var model = (T)ModelDb.Event<T>().ToMutable();
        var method = typeof(EventModel).GetMethods().Single(m => m.Name == nameof(EventModel.BeginEvent));
        var args = method.GetParameters().Select(p => p.ParameterType == typeof(Player) ? (object)owner : p.ParameterType == typeof(bool) ? false : null).ToArray();
        await (Task)method.Invoke(model,args)!;
        foreach (var option in model.CurrentOptions)
        {
            // NEventOptionButton._Ready supplies the event vars before formatting.
            model.DynamicVars.AddTo(option.Description);
            model.DynamicVars.AddTo(option.Title);
            Assert(!option.Description.GetFormattedText().Contains('{'), "Formatted option " + option.TextKey);
            Assert(!string.IsNullOrWhiteSpace(option.Title.GetFormattedText()), "Option title " + option.TextKey);
        }
        return model;
    }
    private async Task VerifyBranches()
    {
        bool won = false, bittenLeave = false, retryWon = false, retryFailed = false;
        for (int seed = 0; seed < 40 && !(won && bittenLeave && retryWon && retryFailed); seed++)
        {
            var run = NewRun("risk-chest-" + seed, 2); var p = run.Players[0];
            int hp = p.Creature.CurrentHp, maxHp = p.Creature.MaxHp, relics = p.Relics.Count, deck = p.Deck.Cards.Count;
            var model = await Begin<ThingsBitingChest>(p); var option = model.CurrentOptions[0];
            Assert(!option.IsLocked, "Rare relic is available");
            await option.Chosen();
            bool victory = p.Relics.Count == relics + 1;
            if (victory)
            {
                won = true;
                Assert(model.IsFinished, "Chest finishes on Stage 1 success");
                int maxHpGain = Math.Max(0, p.Creature.MaxHp - maxHp);
                Assert(p.Relics.Last().Rarity == RelicRarity.Rare && p.Creature.CurrentHp == hp + maxHpGain && p.Deck.Cards.Count == deck, "Success gives rare relic only");
                int afterHp = p.Creature.CurrentHp, afterRelics = p.Relics.Count, afterDeck = p.Deck.Cards.Count;
                await option.Chosen();
                Assert(p.Creature.CurrentHp == afterHp && p.Relics.Count == afterRelics && p.Deck.Cards.Count == afterDeck, "No repeated reward");
            }
            else
            {
                Assert(!model.IsFinished && ThingsBitingChest.BiteDamage == 16
                    && p.Creature.CurrentHp == hp - ThingsBitingChest.BiteDamage
                    && p.Deck.Cards.Count == deck
                    && model.CurrentOptions.Count == 2
                    && model.CurrentOptions[0].TextKey.EndsWith(".REACH_AGAIN", StringComparison.Ordinal)
                    && model.CurrentOptions[1].TextKey.EndsWith(".LEAVE", StringComparison.Ordinal),
                    "Stage 1 failure deals 16 HP without Injury yet and opens Stage 2 (REACH_AGAIN / LEAVE)");
                Assert(model.CurrentOptions[0].WillKillPlayer == null, "Stage 2 REACH_AGAIN deals no HP damage");

                if (!bittenLeave)
                {
                    bittenLeave = true;
                    await model.CurrentOptions[1].Chosen();
                    Assert(model.IsFinished && p.Creature.CurrentHp == hp - ThingsBitingChest.BiteDamage && p.Deck.Cards.Count == deck && p.Relics.Count == relics,
                        "Stage 2 LEAVE finishes cleanly with no extra damage or curse");
                }
                else
                {
                    int hpBeforeRetry = p.Creature.CurrentHp, maxHpBeforeRetry = p.Creature.MaxHp;
                    await model.CurrentOptions[0].Chosen();
                    Assert(model.IsFinished, "Stage 2 REACH_AGAIN finishes event");
                    if (p.Relics.Count == relics + 1)
                    {
                        retryWon = true;
                        int retryMaxHpGain = Math.Max(0, p.Creature.MaxHp - maxHpBeforeRetry);
                        Assert(p.Relics.Last().Rarity == RelicRarity.Rare && p.Creature.CurrentHp == hpBeforeRetry + retryMaxHpGain && p.Deck.Cards.Count == deck,
                            "Stage 2 success grants Rare Relic with no extra damage or curse");
                    }
                    else
                    {
                        retryFailed = true;
                        Assert(p.Creature.CurrentHp == hpBeforeRetry && p.Deck.Cards.Count == deck + 1 && p.Deck.Cards.Last() is Injury,
                            "Stage 2 failure grants Injury only with 0 extra HP loss");
                    }
                }
            }
            Assert(run.Players[1].Creature.CurrentHp == run.Players[1].Creature.MaxHp && run.Players[1].Deck.Cards.Count == deck, "Personal chest result");
            var repeat = NewRun("risk-chest-" + seed); var repeatModel = await Begin<ThingsBitingChest>(repeat.Players[0]);
            int previous = repeat.Players[0].Relics.Count; await repeatModel.CurrentOptions[0].Chosen();
            Assert((repeat.Players[0].Relics.Count == previous + 1) == victory, "Seed replay keeps Stage 1 outcome");
        }
        Assert(won && bittenLeave && retryWon && retryFailed, "All 4 two-stage chest outcomes tested");

        // Option 1a: WEDGE_POTION (discard 1 chosen potion for Common relic; BACK cancels cleanly)
        var wedgePotRun = NewEventTestRun("chest-wedge-potion", gold: 100);
        var pWedgePot = wedgePotRun.Players[0];
        await PotionCmd.TryToProcure<PotionShapedRock>(pWedgePot);
        var offeredPot = pWedgePot.Potions.First();
        int potHp = pWedgePot.Creature.CurrentHp, potMaxHp = pWedgePot.Creature.MaxHp, potGold = pWedgePot.Gold, potRelics = pWedgePot.Relics.Count;
        var evWedgePot = await Begin<ThingsBitingChest>(pWedgePot);
        Assert(evWedgePot.CurrentOptions[1].TextKey.EndsWith(".WEDGE_POTION", StringComparison.Ordinal) && evWedgePot.CurrentOptions[1].WillKillPlayer == null, "Potion holder sees WEDGE_POTION");
        await evWedgePot.CurrentOptions[1].Chosen();
        Assert(!evWedgePot.IsFinished && evWedgePot.CurrentOptions.Count >= 2, "WEDGE_POTION opens potion menu");
        await evWedgePot.CurrentOptions[^1].Chosen(); // BACK
        Assert(!evWedgePot.IsFinished && pWedgePot.Potions.Contains(offeredPot) && pWedgePot.Relics.Count == potRelics, "WEDGE_POTION BACK preserves potion");
        await evWedgePot.CurrentOptions[1].Chosen();
        var chosenPotionOpt = evWedgePot.CurrentOptions[0];
        await chosenPotionOpt.Chosen();
        await chosenPotionOpt.Chosen();
        int potMaxHpGain = Math.Max(0, pWedgePot.Creature.MaxHp - potMaxHp);
        Assert(evWedgePot.IsFinished && !pWedgePot.Potions.Contains(offeredPot) && pWedgePot.Gold == potGold && pWedgePot.Creature.CurrentHp == potHp + potMaxHpGain && pWedgePot.Relics.Count == potRelics + 1 && pWedgePot.Relics.Last().Rarity == RelicRarity.Common, "WEDGE_POTION discards potion for Common relic without HP or Gold loss");

        // Option 1b: WEDGE_GOLD (55G -> Common relic, 0 HP loss when no potions held)
        var wedgeGoldRun = NewEventTestRun("chest-wedge-gold", gold: 100);
        var pWedgeGold = wedgeGoldRun.Players[0];
        int goldHp = pWedgeGold.Creature.CurrentHp, goldMaxHp = pWedgeGold.Creature.MaxHp, goldRelics = pWedgeGold.Relics.Count;
        var evWedgeGold = await Begin<ThingsBitingChest>(pWedgeGold);
        Assert(evWedgeGold.CurrentOptions[1].TextKey.EndsWith(".WEDGE_GOLD", StringComparison.Ordinal) && evWedgeGold.CurrentOptions[1].WillKillPlayer == null, "55+ Gold without potions sees WEDGE_GOLD");
        var wedgeGoldOpt = evWedgeGold.CurrentOptions[1];
        await wedgeGoldOpt.Chosen(); await wedgeGoldOpt.Chosen();
        int goldMaxHpGain = Math.Max(0, pWedgeGold.Creature.MaxHp - goldMaxHp);
        Assert(evWedgeGold.IsFinished && ThingsBitingChest.WedgeGoldCost == 55 && pWedgeGold.Gold == 100 - ThingsBitingChest.WedgeGoldCost && pWedgeGold.Creature.CurrentHp == goldHp + goldMaxHpGain && pWedgeGold.Relics.Count == goldRelics + 1 && pWedgeGold.Relics.Last().Rarity == RelicRarity.Common, "WEDGE_GOLD spends 55G for Common relic");

        // Option 1c: WEDGE HP fallback (10 HP -> Common relic when no potions and < 55G)
        var wedgeHpRun = NewEventTestRun("chest-wedge-hp", gold: ThingsBitingChest.WedgeGoldCost - 1);
        var pWedgeHp = wedgeHpRun.Players[0];
        int wHp = pWedgeHp.Creature.CurrentHp, wMaxHp = pWedgeHp.Creature.MaxHp, wRelics = pWedgeHp.Relics.Count;
        var evWedgeHp = await Begin<ThingsBitingChest>(pWedgeHp);
        Assert(evWedgeHp.CurrentOptions[1].TextKey.EndsWith(".WEDGE", StringComparison.Ordinal) && evWedgeHp.CurrentOptions[1].WillKillPlayer != null, "Low gold without potions falls back to WEDGE");
        var wedgeHpOpt = evWedgeHp.CurrentOptions[1];
        await wedgeHpOpt.Chosen(); await wedgeHpOpt.Chosen();
        int wMaxHpGain = Math.Max(0, pWedgeHp.Creature.MaxHp - wMaxHp);
        Assert(evWedgeHp.IsFinished && ThingsBitingChest.WedgeFallbackDamage == 10 && pWedgeHp.Creature.CurrentHp == wHp - ThingsBitingChest.WedgeFallbackDamage + wMaxHpGain && pWedgeHp.Gold == ThingsBitingChest.WedgeGoldCost - 1 && pWedgeHp.Relics.Count == wRelics + 1 && pWedgeHp.Relics.Last().Rarity == RelicRarity.Common, "WEDGE deals 10 HP for Common relic");

        // Option 2: COINS (+50 Gold)
        var coinsRun = NewEventTestRun("chest-coins", gold: 40);
        var pCoins = coinsRun.Players[0];
        int coinsHp = pCoins.Creature.CurrentHp, coinsRelics = pCoins.Relics.Count;
        var evCoins = await Begin<ThingsBitingChest>(pCoins);
        Assert(evCoins.CurrentOptions[2].TextKey.EndsWith(".COINS", StringComparison.Ordinal), "Chest option 2 is COINS");
        var coinsOpt = evCoins.CurrentOptions[2];
        await coinsOpt.Chosen(); await coinsOpt.Chosen();
        Assert(evCoins.IsFinished && ThingsBitingChest.LooseGold == 50 && pCoins.Creature.CurrentHp == coinsHp && pCoins.Gold == 40 + ThingsBitingChest.LooseGold && pCoins.Relics.Count == coinsRelics, "COINS grants 50 Gold once");

        var emptyRun = NewRun("empty-chest"); var empty = emptyRun.Players[0];
        empty.RelicGrabBag.LoadFromSerializable(new SerializableRelicGrabBag
        {
            RelicIdLists = new Dictionary<RelicRarity,List<ModelId>>
            {
                [RelicRarity.Rare] = [], [RelicRarity.Common] = []
            }
        });
        var emptyEvent = await Begin<ThingsBitingChest>(empty);
        Assert(emptyEvent.CurrentOptions[0].IsLocked && emptyEvent.CurrentOptions[1].IsLocked && !emptyEvent.CurrentOptions[2].IsLocked && emptyEvent.CurrentOptions[2].TextKey.EndsWith(".COINS", StringComparison.Ordinal), "Exhausted rarity keeps COINS safe choice");

        var lethalRun = NewEventTestRun("lethal-warning", gold: 0);
        await CreatureCmd.SetCurrentHp(lethalRun.Players[0].Creature, ThingsBitingChest.WedgeFallbackDamage);
        Assert(!ModelDb.Event<ThingsBitingChest>().IsAllowed(lethalRun), "BitingChest IsAllowed false at <=10 HP, <55G, 0 potions");
        var lethal = await Begin<ThingsBitingChest>(lethalRun.Players[0]);
        Assert(lethal.CurrentOptions[0].WillKillPlayer!(lethalRun.Players[0]) && lethal.CurrentOptions[1].WillKillPlayer!(lethalRun.Players[0]), "Native lethal warning on REACH and WEDGE");
        int lethalRelics = lethalRun.Players[0].Relics.Count;
        await lethal.CurrentOptions[1].Chosen();
        Assert(lethalRun.Players[0].Creature.IsDead && lethal.IsFinished && lethalRun.Players[0].Relics.Count == lethalRelics, "Lethal wedge kills cleanly without granting relic");
        Assert(lethal.Description != null && lethal.Description.GetRawText() == new LocString("events", "THINGS_BITING_CHEST.pages.WEDGED.loss").GetRawText(), "Custom WEDGED.loss description");
        Assert(new LocString("events", "THINGS_BITING_CHEST.loss").Exists(), "THINGS_BITING_CHEST.loss exists");

        int biteSeed = Enumerable.Range(0, 20).First(seed =>
        {
            var r = NewRun("lethal-bite-" + seed);
            var ev = Begin<ThingsBitingChest>(r.Players[0]).GetAwaiter().GetResult();
            int before = r.Players[0].Creature.CurrentHp;
            ev.CurrentOptions[0].Chosen().GetAwaiter().GetResult();
            return r.Players[0].Creature.CurrentHp < before;
        });
        var biteRun = NewRun("lethal-bite-" + biteSeed); await CreatureCmd.SetCurrentHp(biteRun.Players[0].Creature, 10);
        int biteDeckBefore = biteRun.Players[0].Deck.Cards.Count;
        var biteEvent = await Begin<ThingsBitingChest>(biteRun.Players[0]);
        await biteEvent.CurrentOptions[0].Chosen();
        Assert(biteRun.Players[0].Creature.IsDead && biteRun.Players[0].Deck.Cards.Count == biteDeckBefore && biteEvent.Description != null && biteEvent.Description.GetRawText() == new LocString("events", "THINGS_BITING_CHEST.pages.BITTEN.loss").GetRawText(), "Custom BITTEN.loss description without post-mortem curse");

        foreach (int branch in new[] {0,1})
        {
            var run = NewRun("ward-choice-" + branch, 4); var p = run.Players[0];
            Assert(!ModelDb.Event<ThingsCrowdedWard>().IsAllowed(run), "Ward IsAllowed false at full HP");
            await CreatureCmd.SetCurrentHp(p.Creature,10);
            Assert(ModelDb.Event<ThingsCrowdedWard>().IsAllowed(run), "Ward IsAllowed true at <=75% HP");
            int deck = p.Deck.Cards.Count, gold = p.Gold; var model = await Begin<ThingsCrowdedWard>(p);
            Assert(model.CurrentOptions.Count == 2
                && model.CurrentOptions[0].TextKey.EndsWith(".TREAT", StringComparison.Ordinal)
                && model.CurrentOptions[1].TextKey.EndsWith(".ANESTHETIZE", StringComparison.Ordinal),
                "Ward exposes 2 options (TREAT, ANESTHETIZE)");
            var opt = model.CurrentOptions[branch];
            await opt.Chosen(); await opt.Chosen();
            Assert(model.IsFinished, "Ward finishes once");
            Assert(ThingsCrowdedWard.LocalHeal == 32, "Ward heal constant");
            Assert(p.Creature.CurrentHp == (branch == 0 ? p.Creature.MaxHp : 10 + ThingsCrowdedWard.LocalHeal), "Ward healing amount");
            Assert(p.Gold == gold, "No ward option spends gold");
            Assert(p.Deck.Cards.Count == deck + (branch == 0 ? 1 : 0), "Only full treatment adds curse");
            Assert(branch != 0 || (p.Deck.Cards.Last() is Normality normality && !normality.Keywords.Contains(MegaCrit.Sts2.Core.Entities.Cards.CardKeyword.Eternal)), "Native treatment curse");
            Assert(p.Relics.OfType<ThingsAnestheticChart>().Count() == (branch == 1 ? 1 : 0), "Only anesthesia adds debt");
            Assert(run.Players.Skip(1).All(other => other.Relics.All(r => r is not ThingsAnestheticChart) && other.Creature.CurrentHp == other.Creature.MaxHp), "Ward is personal");
        }
        var nearFull = NewRun("ward-cap"); var fullPlayer = nearFull.Players[0];
        int capGold = fullPlayer.Gold;
        await CreatureCmd.SetCurrentHp(fullPlayer.Creature,fullPlayer.Creature.MaxHp-1);
        var cap = await Begin<ThingsCrowdedWard>(fullPlayer); await cap.CurrentOptions[1].Chosen();
        Assert(fullPlayer.Creature.CurrentHp == fullPlayer.Creature.MaxHp && fullPlayer.Gold == capGold, "Heal caps at native max HP without spending gold");
        var poorWardRun = NewEventTestRun("ward-poor", gold: 0); var poorPlayer = poorWardRun.Players[0];
        await CreatureCmd.SetCurrentHp(poorPlayer.Creature, 10);
        var poorWard = await Begin<ThingsCrowdedWard>(poorPlayer);
        Assert(poorWard.CurrentOptions.Count == 2
            && poorWard.CurrentOptions[0].TextKey.EndsWith(".TREAT", StringComparison.Ordinal)
            && poorWard.CurrentOptions[1].TextKey.EndsWith(".ANESTHETIZE", StringComparison.Ordinal),
            "0 Gold keeps Ward options as TREAT and ANESTHETIZE");
        await poorWard.CurrentOptions[1].Chosen();
        Assert(poorWard.IsFinished && poorPlayer.Creature.CurrentHp == 10 + ThingsCrowdedWard.LocalHeal && poorPlayer.Gold == 0, "Ward ANESTHETIZE heals 32 HP with 0 Gold spent");
    }
    private async Task VerifyAnesthesia()
    {
        foreach (int count in new[] {1,2,3,4})
        {
            var run = NewRun("anesthesia-" + count,count); var owner = run.Players[0];
            var ward = await Begin<ThingsCrowdedWard>(owner); await ward.CurrentOptions[1].Chosen();
            var chart = owner.Relics.OfType<ThingsAnestheticChart>().Single();
            Assert(chart.RemainingCombats == 2 && !chart.IsTradable, "Saved personal two-combat debt");
            for (int fight = 0; fight < 3; fight++)
            {
                var encounter = ModelDb.Encounter<ThingsLanternFishWeak>().ToMutable();
                var room = new CombatRoom(encounter,run); run.PushRoom(room);
                foreach (var p in run.Players) {p.ResetCombatState();room.CombatState.AddPlayer(p);p.PopulateCombatState(run.Rng.Shuffle,room.CombatState);}
                // An empty synthetic arena is already "over"; native combat
                // hooks deliberately stop there. Keep real living opponents.
                encounter.GenerateMonstersWithSlots(run);
                foreach (var (monster, slot) in encounter.MonstersWithSlots)
                {
                    var creature = room.CombatState.CreateCreature(monster,CombatSide.Enemy,slot);
                    room.CombatState.AddCreature(creature); monster.SetUpForCombat();
                }
                room.CombatState.CurrentSide = CombatSide.Player;
                ActivateSyntheticCombat(room.CombatState);
                foreach (var p in run.Players)
                {
                    await Hook.BeforeHandDraw(room.CombatState,p,Choice);
                    decimal draw = Hook.ModifyHandDraw(room.CombatState,p,5,out var modifiers);
                    await Hook.AfterModifyingHandDraw(room.CombatState,modifiers);
                    Assert(ThingsAnestheticChart.DrawPenalty == 1 && draw == (p == owner && fight < 2 ? 4 : 5), $"Native opening draw party={count} fight={fight} owner={p==owner} draw={draw} remaining={chart.RemainingCombats} applied={chart.AppliedThisCombat} modifiers={string.Join(',',modifiers.Select(m=>m.Id.Entry))}");
                    await CardPileCmd.Draw(Choice,draw,p,fromHandDraw:true);
                    Assert(p.PlayerCombatState!.Hand.Cards.Count == draw, "Actual native hand size");
                }
                if (fight < 2)
                {
                    var writer = new PacketWriter {WarnOnGrow=false};chart.ToSerializable().Serialize(writer);
                    var reader = new PacketReader();reader.Reset(writer.Buffer);
                    var serial = new SerializableRelic();serial.Deserialize(reader);
                    var saved = (ThingsAnestheticChart)RelicModel.FromSerializable(serial); saved.Owner = owner;
                    Assert(saved.AppliedThisCombat && saved.RemainingCombats == chart.RemainingCombats, $"Mid-combat debt saved: originalApplied={chart.AppliedThisCombat}, restoredApplied={saved.AppliedThisCombat}, originalCount={chart.RemainingCombats}, restoredCount={saved.RemainingCombats}");
                    Assert(saved.ModifyHandDraw(owner,5) == 5, "Reload does not reapply opening penalty");
                    await saved.AfterCombatEnd(room); await saved.AfterCombatEnd(room);
                    Assert(saved.RemainingCombats == chart.RemainingCombats-1, "Saved debt consumes exactly once");
                    await CardPileCmd.Draw(Choice,1,owner);
                    Assert(owner.PlayerCombatState!.Hand.Cards.Count == 5, "Card-driven draw is unaffected");
                }
                owner.PlayerCombatState!.IncrementTurnNumber();
                Assert(chart.ModifyHandDraw(owner,5) == 5, "Later turns unaffected");
                await Hook.AfterCombatEnd(run,room.CombatState,room);
                Assert(chart.RemainingCombats == Math.Max(0,1-fight), "Exactly two combat charges");
                DeactivateSyntheticCombat();
            }
            Assert(chart.IsUsedUp && chart.Status == RelicStatus.Disabled && chart.DisplayAmount == 0, "Expiry is native greyed relic");
            var restored = (ThingsAnestheticChart)RelicModel.FromSerializable(chart.ToSerializable());
            Assert(restored.IsUsedUp && restored.Status == RelicStatus.Disabled, "Spent debt save round trip");
        }
    }
}
