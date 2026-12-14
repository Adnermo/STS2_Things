// Comprehensive three-phase gameplay action regression + live Godot 4.5.1 monumental preview renderer
// for Act 3 Journey Boss “日与月” ("Sun and Moon") —
// Phase 1 (Moon) -> Dawn Rest Turn -> Phase 2 (Colossal Sun) -> 2-Beat Eclipse Convergence -> Phase 3 (Total Solar Eclipse & Melting Hand).

using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Threading.Tasks;
using Godot;
using HarmonyLib;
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
using MegaCrit.Sts2.Core.Models.CardPools;
using MegaCrit.Sts2.Core.Models.Cards;
using MegaCrit.Sts2.Core.Models.Characters;
using MegaCrit.Sts2.Core.Models.Powers;
using MegaCrit.Sts2.Core.MonsterMoves.Intents;
using MegaCrit.Sts2.Core.Nodes.Audio;
using MegaCrit.Sts2.Core.Nodes.Cards;
using MegaCrit.Sts2.Core.Nodes.Combat;
using MegaCrit.Sts2.Core.Nodes.CommonUi;
using MegaCrit.Sts2.Core.Nodes.Rooms;
using MegaCrit.Sts2.Core.Nodes.Screens.Bestiary;
using MegaCrit.Sts2.Core.Random;
using MegaCrit.Sts2.Core.Rooms;
using MegaCrit.Sts2.Core.Runs;
using MegaCrit.Sts2.Core.Saves;
using MegaCrit.Sts2.Core.Unlocks;
using MegaCrit.Sts2.Core.ValueProps;
using STS2_Things.Afflictions;
using STS2_Things.Audio;
using STS2_Things.Cards;
using STS2_Things.Config;
using STS2_Things.Encounters;
using STS2_Things.Hooks;
using STS2_Things.Monsters;
#if STS2_V113_1
using STS2_Things.Platform.Dread;
#endif
using STS2_Things.Powers;
using STS2_Things.Visuals;

public partial class CaveGodProbeNode
{
    private static string SunAndMoonOutput(string root, string subdir)
    {
        string[] args = OS.GetCmdlineUserArgs();
        for (int i = 0; i < args.Length - 1; i++)
        {
            if (args[i] == "--sun-and-moon-output")
                return args[i + 1];
        }
        return Path.Combine(root, "build", "sun-and-moon-actions", subdir);
    }

    private static (CombatState state, ThingsMoonCelestial moon) SunAndMoonScenario(
        int playerCount,
        int ascension,
        string seed)
    {
        DeactivateSyntheticCombat();
        var players = Enumerable.Range(1, playerCount)
            .Select(i => Player.CreateForNewRun<Ironclad>(UnlockState.all, (ulong)i))
            .ToList();
        var acts = ActModel.GetDefaultList().Select(a => a.ToMutable()).ToList();
        var run = ProbeRuntimeApi.CreateForNewRun(players, acts, [], GameMode.Standard, ascension, seed);
        typeof(RunManager).GetProperty("State", BindingFlags.NonPublic | BindingFlags.Instance)!.SetValue(RunManager.Instance, run);
        typeof(RunManager).GetProperty("NetService")!.SetValue(RunManager.Instance, new MegaCrit.Sts2.Core.Multiplayer.NetSingleplayerGameService());
        typeof(RunManager).GetProperty("AscensionManager")!.SetValue(RunManager.Instance, ProbeRuntimeApi.Ascension(ascension));

        var encounter = (ThingsSunAndMoonBossEncounter)ModelDb.Encounter<ThingsSunAndMoonBossEncounter>().ToMutable();
        var room = new CombatRoom(encounter, run);
        run.PushRoom(room);
        foreach (var p in players)
        {
            p.ResetCombatState();
            room.CombatState.AddPlayer(p);
        }
        ActivateSyntheticCombat(room.CombatState);

        var moon = Add<ThingsMoonCelestial>(room.CombatState, ThingsSunAndMoonBossEncounter.BossSlot);
        return (room.CombatState, moon);
    }

    private async Task VerifySunAndMoonActions()
    {
        string root = Path.GetFullPath(Path.Combine(ProjectSettings.GlobalizePath("res://"), "../.."));
        string output = SunAndMoonOutput(root, "actions");
        Directory.CreateDirectory(output);

        SaveManager.Instance.InitSettingsDataForTest();
        SaveManager.Instance.SettingsSave.Language = "zhs";
        LocManager.Initialize();
        LocManager.Instance.SetLanguage("zhs");
        SaveManager.Instance.InitPrefsDataForTest();

        // 1) Encounter, TokenCardPool, Bestiary & Localization Contracts (ALL 3 Phases!)
        var enc = ModelDb.Encounter<ThingsSunAndMoonBossEncounter>();
        var moonModel = ModelDb.Monster<ThingsMoonCelestial>();
        var sunModel = ModelDb.Monster<ThingsSunCelestial>();
        var eclipseModel = ModelDb.Monster<ThingsEclipseCelestial>();
        Assert(enc.RoomType == RoomType.Boss, "SunAndMoon must be RoomType.Boss");
        Assert(enc.FullyCenterPlayers, "SunAndMoon must use monumental FullyCenterPlayers stage");
        Assert(enc.HasScene && enc.GetCameraScaling() == 0.72f, "SunAndMoon must have centered encounter scene & 0.72 camera scaling");
        Assert(enc.Slots.Contains(ThingsSunAndMoonBossEncounter.BossSlot)
            && enc.Slots.Contains(ThingsSunAndMoonBossEncounter.SunBossSlot)
            && enc.Slots.Contains(ThingsSunAndMoonBossEncounter.EclipseBossSlot),
            "SunAndMoon Slots must include boss, sun_boss, and eclipse_boss");
        Assert(enc.AllPossibleMonsters.Any(m => m is ThingsMoonCelestial)
            && enc.AllPossibleMonsters.Any(m => m is ThingsSunCelestial)
            && enc.AllPossibleMonsters.Any(m => m is ThingsEclipseCelestial),
            "SunAndMoon AllPossibleMonsters must preload Moon, Sun, AND Eclipse");

        // Verify TokenCardPool contract for both custom status cards (STS2_ThingsInit registers both via ModHelper.AddModelToPool<TokenCardPool, ...>)
        Assert(ModelDb.Card<ThingsTidalDrenchCard>().Pool is TokenCardPool, "ThingsTidalDrenchCard.Pool must be TokenCardPool");
        Assert(ModelDb.Card<ThingsSunstrokeCard>().Pool is TokenCardPool, "ThingsSunstrokeCard.Pool must be TokenCardPool");

        var gloryAct = ModelDb.Act<Glory>();
        Assert(!gloryAct.AllEncounters.Any(e => e is ThingsSunAndMoonBossEncounter),
            "SunAndMoon must remain standalone Act 3 Journey Boss and not mutate vanilla Glory pool!");

        var bgAssets = new BackgroundAssets("things_sun_and_moon_boss_encounter", new Rng(901UL));
        Assert(bgAssets.BgLayers.Count == 1 && bgAssets.FgLayer != null, "SunAndMoon native BackgroundAssets discovery");

        // Verify localized Boss names (杰作 #A0002 日 / 杰作 #A0003 月 / 未竟之作 #A???? 明), vanilla-style powers & afflictions
        Assert(enc.Title.GetFormattedText() == "杰作 #A0002 日 · #A0003 月", $"[zhs] Unexpected encounter title: {enc.Title.GetFormattedText()}");
        Assert(moonModel.Title.GetFormattedText() == "杰作 #A0003 月", $"[zhs] Unexpected moon title: {moonModel.Title.GetFormattedText()}");
        Assert(sunModel.Title.GetFormattedText() == "杰作 #A0002 日", $"[zhs] Unexpected sun title: {sunModel.Title.GetFormattedText()}");
        Assert(eclipseModel.Title.GetFormattedText() == "未竟之作 #A???? 明", $"[zhs] Unexpected eclipse title: {eclipseModel.Title.GetFormattedText()}");
        Assert(ModelDb.Power<ThingsSyzygyCoronaPower>().Title.GetFormattedText() == "合朔蚀冠", "Unexpected zhs Syzygy Corona title");
        Assert(ModelDb.Affliction<ThingsMelting>().Title.GetFormattedText() == "燃蚀", "Unexpected zhs Melting affliction title");

        LocManager.Instance.SetLanguage("eng");
        Assert(enc.Title.GetFormattedText() == "Masterpieces #A0002 Sun and #A0003 Moon", $"[eng] Unexpected encounter title: {enc.Title.GetFormattedText()}");
        Assert(moonModel.Title.GetFormattedText() == "Masterpiece #A0003: Moon", $"[eng] Unexpected moon title: {moonModel.Title.GetFormattedText()}");
        Assert(sunModel.Title.GetFormattedText() == "Masterpiece #A0002: Sun", $"[eng] Unexpected sun title: {sunModel.Title.GetFormattedText()}");
        Assert(eclipseModel.Title.GetFormattedText() == "Unfinished #A????: Solunar", $"[eng] Unexpected eclipse title: {eclipseModel.Title.GetFormattedText()}");
        Assert(new LocString("monsters", "THINGS_MOON_CELESTIAL.moves.BLOOD_MOON.title").GetFormattedText() == "Blood Moon",
            "English Blood Moon title must match polished localization and avoid Eclipse collision");
        Assert(ModelDb.Power<ThingsSyzygyCoronaPower>().Title.GetFormattedText() == "Syzygy Corona", "Unexpected eng Syzygy Corona title");
        Assert(ModelDb.Power<ThingsLunarChillCadencePower>().Title.GetFormattedText() == "Tidal Lock", "Unexpected eng Tidal Lock title");
        Assert(ModelDb.Power<ThingsSolarEmberCadencePower>().Title.GetFormattedText() == "Solar Storm", "Unexpected eng Solar Storm title");
        Assert(ModelDb.Power<ThingsSolunarCadencePower>().Title.GetFormattedText() == "Total Eclipse", "Unexpected eng Total Eclipse title");
        Assert(ModelDb.Affliction<ThingsMelting>().Title.GetFormattedText() == "Smoldering", "Unexpected eng Melting affliction title");
        foreach (string lang in new[] { "zhs", "eng" })
        {
            LocManager.Instance.SetLanguage(lang);
            foreach (string key in new[]
            {
                "THINGS_CELESTIAL_CYCLE_POWER.description",
                "THINGS_CELESTIAL_CYCLE_POWER.smartDescription",
                "THINGS_CELESTIAL_CYCLE_POWER.moonTransitionDescription",
                "THINGS_CELESTIAL_CYCLE_POWER.sunSmartDescription",
                "THINGS_CELESTIAL_CYCLE_POWER.sunTransitionDescription",
                "THINGS_LUNAR_FROST_POWER.smartDescription",
                "THINGS_LUNAR_FROST_POWER.activeDescription",
                "THINGS_LUNAR_FROST_POWER.activePendingDescription",
                "THINGS_LUNAR_CHILL_CADENCE_POWER.title",
                "THINGS_LUNAR_CHILL_CADENCE_POWER.description",
                "THINGS_LUNAR_CHILL_CADENCE_POWER.smartDescription",
                "THINGS_SOLAR_SCORCH_POWER.smartDescription",
                "THINGS_SOLAR_SCORCH_POWER.activeDescription",
                "THINGS_SOLAR_SCORCH_POWER.activePendingDescription",
                "THINGS_SOLAR_EMBER_CADENCE_POWER.title",
                "THINGS_SOLAR_EMBER_CADENCE_POWER.description",
                "THINGS_SOLAR_EMBER_CADENCE_POWER.smartDescription",
                "THINGS_SYZYGY_CORONA_POWER.smartDescription",
                "THINGS_SOLUNAR_CADENCE_POWER.title",
                "THINGS_SOLUNAR_CADENCE_POWER.description",
                "THINGS_SOLUNAR_CADENCE_POWER.smartDescription",
            })
            {
                var loc = new LocString("powers", key);
                loc.Add("Amount", 2);
                loc.Add("ThawPlays", 2);
                loc.Add("EmberPlays", 3);
                loc.Add("Interval", 3);
                loc.Add("Remaining", 2);
                loc.Add("IgniteInterval", 2);
                loc.Add("IgniteRemaining", 1);
                loc.Add("FreezeInterval", 3);
                loc.Add("FreezeRemaining", 2);
                loc.Add("FrozenCount", 2);
                loc.Add("Ticks", 3);
                loc.Add("DamagePerStack", 4);
                loc.Add("BonusDamage", 4);
                loc.Add("MeltCount", 1);
                loc.Add("MeltBlock", 4);
                string rendered = loc.GetFormattedText();
                Assert(!string.IsNullOrWhiteSpace(rendered) && !rendered.Contains('{') && !rendered.Contains('}'),
                    $"[{lang}] Bad {key}: {rendered}");
            }
        }
        LocManager.Instance.SetLanguage("zhs");
        Assert(ModelDb.Power<ThingsLunarChillCadencePower>().Title.GetFormattedText() == "潮汐锁定", "Unexpected zhs 潮汐锁定 title");
        Assert(ModelDb.Power<ThingsSolarEmberCadencePower>().Title.GetFormattedText() == "太阳风暴", "Unexpected zhs 太阳风暴 title");
        Assert(ModelDb.Power<ThingsSolunarCadencePower>().Title.GetFormattedText() == "日全食", "Unexpected zhs 日全食 title");

        // Verify the 3 new cadence power icons & packed atlas textures resolve cleanly
        foreach (string resPath in new[]
        {
            ModelDb.Power<ThingsLunarChillCadencePower>().ResolvedBigIconPath,
            ModelDb.Power<ThingsSolarEmberCadencePower>().ResolvedBigIconPath,
            ModelDb.Power<ThingsSolunarCadencePower>().ResolvedBigIconPath,
            "res://images/powers/things_lunar_chill_cadence_power_packed.png",
            "res://images/powers/things_solar_ember_cadence_power_packed.png",
            "res://images/powers/things_solunar_cadence_power_packed.png",
            "res://images/atlases/power_atlas.sprites/things_lunar_chill_cadence_power.tres",
            "res://images/atlases/power_atlas.sprites/things_solar_ember_cadence_power.tres",
            "res://images/atlases/power_atlas.sprites/things_solunar_cadence_power.tres",
        })
        {
            Assert(ResourceLoader.Exists(resPath), $"Missing cadence power icon/atlas asset: {resPath}");
        }

        static CardPlay MakePlay(CardModel card, Player player, Creature? target, int playIndex = 0, int playCount = 1) => new()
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

        // =========================================================================
        // 2) PHASE 1 (MOON): 220 HP + Full 5-Turn Deterministic Cycle (A0, 1P)
        // =========================================================================
        var (state0, moon0) = SunAndMoonScenario(playerCount: 1, ascension: 0, seed: "sunmoon-a0-3phase");
        Creature hero0 = state0.Players[0].Creature;
        Player player0 = state0.Players[0];
        await moon0.BeforeCombatStart();

        Assert(moon0.Creature.MaxHp == 220, $"A0 Moon HP expected 220, got {moon0.Creature.MaxHp}");
        var tide0 = moon0.Creature.GetPower<ThingsLunarTidePower>()!;
        Assert(tide0 != null && tide0.Amount == 1 && tide0.ActiveDamagePerTideStack == 3
            && tide0.DynamicVars["DamagePerStack"].IntValue == 3 && tide0.DynamicVars["BonusDamage"].IntValue == 3,
            "Combat start must apply 1 Lunar Tide stack (A0 +3/stack)");
        Assert(moon0.Creature.HasPower<ThingsCelestialCyclePower>(), "Combat start must apply ThingsCelestialCyclePower");
        Assert(moon0.Creature.GetPowerAmount<ArtifactPower>() == ThingsMoonCelestial.InitialArtifact,
            $"1P Moon must start with {ThingsMoonCelestial.InitialArtifact} Artifact, got {moon0.Creature.GetPowerAmount<ArtifactPower>()}");

        // Turn 1: LUNAR_PULL_MOVE (20 dmg + 1 Weak + Tide 1 -> 2)
        moon0.RollMove(state0.Allies);
        Assert(moon0.NextMove.Id == ThingsMoonCelestial.LunarPullMoveId, $"T1 expected LUNAR_PULL_MOVE, got {moon0.NextMove.Id}");
        int hpBeforeT1 = hero0.CurrentHp;
        await moon0.PerformMove();
        Assert(hpBeforeT1 - hero0.CurrentHp == 20, $"T1 LunarPull expected 20 dmg, dealt {hpBeforeT1 - hero0.CurrentHp}");
        Assert(hero0.GetPowerAmount<WeakPower>() == 1, $"T1 LunarPull expected 1 Weak, got {hero0.GetPowerAmount<WeakPower>()}");
        Assert(moon0.Creature.GetPowerAmount<ThingsLunarTidePower>() == 2, "T1 LunarPull must advance Tide -> 2");

        // Turn 2: TIDAL_SURGE_MOVE (2x12 rapid multi-hit = 24 dmg + 2x Tidal Drench -> Discard + Tide 2 -> 3)
        moon0.RollMove(state0.Allies);
        Assert(moon0.NextMove.Id == ThingsMoonCelestial.TidalSurgeMoveId, $"T2 expected TIDAL_SURGE_MOVE, got {moon0.NextMove.Id}");
        Assert(moon0.TidalSurgeDamage == 2 && moon0.TidalSurgeHitCount == 12,
            $"A0 TidalSurge expected 2x12, got {moon0.TidalSurgeDamage}x{moon0.TidalSurgeHitCount}");
        int hpBeforeT2 = hero0.CurrentHp;
        await moon0.PerformMove();
        Assert(hpBeforeT2 - hero0.CurrentHp == 24, $"T2 TidalSurge expected 2x12=24 dmg, dealt {hpBeforeT2 - hero0.CurrentHp}");
        Assert(player0.PlayerCombatState!.DiscardPile.Cards.Count(c => c is ThingsTidalDrenchCard) == 2,
            "T2 TidalSurge expected 2 Tidal Drench in Discard");
        Assert(moon0.Creature.GetPowerAmount<ThingsLunarTidePower>() == 3, "T2 TidalSurge must advance Tide -> 3");

        // Turn 3: FROST_MOON_MOVE (18 Block + fixed 1 Strength + Lunar Frost queued)
        moon0.RollMove(state0.Allies);
        Assert(moon0.NextMove.Id == ThingsMoonCelestial.FrostMoonMoveId, $"T3 expected FROST_MOON_MOVE, got {moon0.NextMove.Id}");
        await moon0.PerformMove();
        Assert(moon0.Creature.Block == 18, $"T3 FrostMoon expected 18 Block, got {moon0.Creature.Block}");
        Assert(moon0.Creature.GetPowerAmount<StrengthPower>() == 1, $"T3 FrostMoon expected 1 Strength");
        var frostPower = hero0.GetPower<ThingsLunarFrostPower>()!;
        Assert(frostPower != null && frostPower.Pending, "T3 FrostMoon must queue ThingsLunarFrostPower on player");

        // Verify Any-Type Freezing (top-up to hand.Count - 2), Anti-Softlock, No Forced Retain, Cross-Turn Discard/Draw Persistence & External Isolation!
        var hand = player0.PlayerCombatState!.Hand;
        foreach (var existing in hand.Cards.ToArray())
            await CardPileCmd.Add(existing, PileType.Discard);

        // Verify Tidal Drench OnPlay while Pending=true freezes 1 random Hand card immediately (2 plays, NOT self-decremented) WITHOUT cancelling Pending!
        MethodInfo onPlayMethod = typeof(CardModel).GetMethod("OnPlay", BindingFlags.Instance | BindingFlags.NonPublic)!;
        CardModel drenchPending = state0.CreateCard<ThingsTidalDrenchCard>(player0);
        CardModel drenchTarget1 = state0.CreateCard<StrikeIronclad>(player0);
        await CardPileCmd.Add([drenchPending, drenchTarget1], PileType.Hand);
        CardPlay drenchPendingPlay = MakePlay(drenchPending, player0, null);
        await (Task)onPlayMethod.Invoke(drenchPending, [new ThrowingPlayerChoiceContext(), drenchPendingPlay])!;
        await frostPower!.AfterCardPlayed(new ThrowingPlayerChoiceContext(), drenchPendingPlay);
        Assert(drenchTarget1.Affliction is ThingsFrozen { Amount: 2 },
            "Playing Tidal Drench must freeze 1 random Hand card at Amount=2 without decrementing from its own play");
        Assert(frostPower.Pending && frostPower.Active,
            "Playing Tidal Drench while FrostMoon is pending must preserve Pending=true and set Active=true");
        CardModel helperPlay = state0.CreateCard<StrikeIronclad>(player0);
        await frostPower.AfterCardPlayed(new ThrowingPlayerChoiceContext(), MakePlay(helperPlay, player0, moon0.Creature));
        Assert(drenchTarget1.Affliction is ThingsFrozen { Amount: 1 }, "1st subsequent card play must crack Drench-frozen card 2 -> 1");
        await frostPower.AfterCardPlayed(new ThrowingPlayerChoiceContext(), MakePlay(helperPlay, player0, moon0.Creature));
        Assert(drenchTarget1.Affliction == null && hero0.GetPower<ThingsLunarFrostPower>() == frostPower && frostPower.Pending && !frostPower.Active,
            "2nd play must thaw Drench-frozen card while keeping pending next-turn FrostMoon power alive");
        foreach (var existing in hand.Cards.ToArray())
            await CardPileCmd.Add(existing, PileType.Discard);

        // Rebalanced Any-Type Freezing (top-up to min(hand.Count - 3, 2)):
        // Step A: 5-card mixed hand (1 pre-frozen external ThingsFrozen(3) + 4 unfrozen) -> tops up to min(5 - 3, 2) = 2 total Frozen (1 newly frozen)!
        CardModel extCheck1 = state0.CreateCard<StrikeIronclad>(player0);
        CardModel extCheck2 = state0.CreateCard<StrikeIronclad>(player0);
        CardModel extCheck3 = state0.CreateCard<DefendIronclad>(player0);
        CardModel extCheck4 = state0.CreateCard<DefendIronclad>(player0);
        CardModel externalFrozen = state0.CreateCard<StrikeIronclad>(player0);
        await CardPileCmd.Add([extCheck1, extCheck2, extCheck3, extCheck4, externalFrozen], PileType.Hand);
        await CardCmd.AfflictAndPreview<ThingsFrozen>([externalFrozen], 3, CardPreviewStyle.None);
        await frostPower!.AfterPlayerTurnStartLate(new ThrowingPlayerChoiceContext(), player0);
        CardModel[] extNewly = new[] { extCheck1, extCheck2, extCheck3, extCheck4 }.Where(c => c.Affliction is ThingsFrozen).ToArray();
        Assert(extNewly.Length == 1 && externalFrozen.Affliction is ThingsFrozen { Amount: 3 },
            $"Rebalanced LunarFrost must top up 5-card hand (1 external Frozen) to 2 total Frozen (1 newly frozen), got {extNewly.Length}");
        await PowerCmd.Remove(frostPower!);
        Assert(extNewly[0].Affliction == null && externalFrozen.Affliction is ThingsFrozen { Amount: 3 },
            "Removing LunarFrost must clear owned Frozen card without stripping external ThingsFrozen");
        foreach (var existing in hand.Cards.ToArray())
            await CardPileCmd.Add(existing, PileType.Discard);

        // Step B: 5-card all-unfrozen hand -> freezes min(5 - 3, 2) = 2 cards; place externalFrozen back to verify Discard/Draw persistence & non-stripping!
        await ThingsLunarFrostPower.ApplyOrQueueAsync(new ThrowingPlayerChoiceContext(), hero0, moon0.Creature);
        frostPower = hero0.GetPower<ThingsLunarFrostPower>()!;
        CardModel atk1 = state0.CreateCard<StrikeIronclad>(player0);
        CardModel atk2 = state0.CreateCard<StrikeIronclad>(player0);
        CardModel atk3 = state0.CreateCard<StrikeIronclad>(player0);
        CardModel skl1 = state0.CreateCard<DefendIronclad>(player0);
        CardModel skl2 = state0.CreateCard<DefendIronclad>(player0);
        await CardPileCmd.Add([atk1, atk2, atk3, skl1, skl2], PileType.Hand);

        await frostPower.AfterPlayerTurnStartLate(new ThrowingPlayerChoiceContext(), player0);
        CardModel[] frostPool = [atk1, atk2, atk3, skl1, skl2];
        CardModel[] newlyFrozen = frostPool.Where(c => c.Affliction is ThingsFrozen).ToArray();
        CardModel[] unfrozenCards = frostPool.Where(c => c.Affliction == null).ToArray();
        Assert(newlyFrozen.Length == 2 && unfrozenCards.Length == 3,
            $"Rebalanced LunarFrost must freeze min(5 - 3, 2) = 2 cards on 5-card unfrozen hand, got {newlyFrozen.Length}/{unfrozenCards.Length}");
        Assert(newlyFrozen.All(c => c.Affliction is ThingsFrozen { Amount: 2 }),
            "Newly frozen cards must start at Amount=2");
        await CardPileCmd.Add(externalFrozen, PileType.Hand);
        Assert(frostPower.Active && !frostPower.Pending && frostPower.CountFrozenCardsInCycle() == 3,
            "LunarFrost must track all 3 Frozen cards across combat cycle");

        // No forced Retain + cross-turn Discard/Draw persistence (only decrements while in Hand!)
        CardModel frozenCard = newlyFrozen[0];
        CardModel otherFrozen = newlyFrozen[1];
        await frostPower.AfterCardPlayed(new ThrowingPlayerChoiceContext(), MakePlay(unfrozenCards[0], player0, moon0.Creature));
        Assert(frozenCard.Affliction is ThingsFrozen { Amount: 1 } && otherFrozen.Affliction is ThingsFrozen { Amount: 1 },
            "1st play must crack newly frozen Hand cards 2 -> 1");
        Assert(externalFrozen.Affliction is ThingsFrozen { Amount: 2 },
            "External Frozen card currently in Hand must crack 3 -> 2 on play");

        await Hook.BeforeFlush(state0, player0);
        Assert(!frozenCard.ShouldRetainThisTurn && !otherFrozen.ShouldRetainThisTurn && !externalFrozen.ShouldRetainThisTurn,
            "LunarFrost must NOT force single-turn Retain at BeforeFlush");

        await CardPileCmd.Add([frozenCard, otherFrozen, externalFrozen], PileType.Discard);
        Assert(frozenCard.Affliction is ThingsFrozen { Amount: 1 } && hero0.GetPower<ThingsLunarFrostPower>() == frostPower && frostPower.Active,
            "Moving Frozen cards to Discard must preserve Amount=1 and keep ThingsLunarFrostPower active");
        Assert(frostPower.MaxFrozenRemaining == 2 && frostPower.CountFrozenCardsInCycle() == 3,
            $"While Hand has no Frozen cards, MaxFrozenRemaining must fall back to cycle max (2), got {frostPower.MaxFrozenRemaining}");

        await frostPower.AfterCardPlayed(new ThrowingPlayerChoiceContext(), MakePlay(helperPlay, player0, moon0.Creature));
        Assert(frozenCard.Affliction is ThingsFrozen { Amount: 1 } && otherFrozen.Affliction is ThingsFrozen { Amount: 1 } && externalFrozen.Affliction is ThingsFrozen { Amount: 2 },
            "Playing a card while Frozen cards sit in Discard must NOT decrement their Amount");
        Assert(hero0.GetPower<ThingsLunarFrostPower>() == frostPower && frostPower.Active,
            "Playing a card with 0 Frozen in Hand must keep ThingsLunarFrostPower alive while Frozen cards remain in Discard");

        await CardPileCmd.Add(frozenCard, PileType.Draw);
        Assert(frozenCard.Affliction is ThingsFrozen { Amount: 1 }, "Moving Frozen card Discard -> Draw must preserve Amount=1");
        await CardPileCmd.Add(frozenCard, PileType.Hand);
        Assert(frozenCard.Affliction is ThingsFrozen { Amount: 1 } && frostPower.MaxFrozenRemaining == 1,
            "Returning Frozen card Draw -> Hand must preserve Amount=1 and prioritize Hand max over Discard");

        await frostPower.AfterCardPlayed(new ThrowingPlayerChoiceContext(), MakePlay(helperPlay, player0, moon0.Creature));
        Assert(frozenCard.Affliction == null, "Playing 1 card after redrawing Amount=1 Frozen card must shatter it cleanly");
        Assert(otherFrozen.Affliction is ThingsFrozen { Amount: 1 } && hero0.GetPower<ThingsLunarFrostPower>() == frostPower,
            "Other owned Frozen card remaining in Discard must stay at Amount=1 and keep power alive");

        // Power removal clears owned Frozen cards across ALL piles (including Discard) without stripping external ThingsFrozen!
        await PowerCmd.Remove(frostPower!);
        Assert(otherFrozen.Affliction == null, "Removing LunarFrost must clear owned Frozen cards even while in Discard");
        Assert(externalFrozen.Affliction is ThingsFrozen { Amount: 2 },
            "Removing LunarFrost MUST NOT strip unrelated external ThingsFrozen cards!");
        CardCmd.ClearAffliction(externalFrozen);

        // Verify anti-softlock safeguard (3 unplayable Wounds + 2 Strikes = 5 cards -> freezes min(5 - 3, 2) = 2 via swap, leaving >=1 Strike unfrozen!)
        for (int attempt = 0; attempt < 8; attempt++)
        {
            foreach (var existing in hand.Cards.ToArray())
                await CardPileCmd.Add(existing, PileType.Discard);
            CardModel w1 = state0.CreateCard<Wound>(player0);
            CardModel w2 = state0.CreateCard<Wound>(player0);
            CardModel w3 = state0.CreateCard<Wound>(player0);
            CardModel st1 = state0.CreateCard<StrikeIronclad>(player0);
            CardModel st2 = state0.CreateCard<StrikeIronclad>(player0);
            await CardPileCmd.Add([w1, w2, w3, st1, st2], PileType.Hand);
            await ThingsLunarFrostPower.ApplyOrQueueAsync(new ThrowingPlayerChoiceContext(), hero0, moon0.Creature);
            var softlockFrost = hero0.GetPower<ThingsLunarFrostPower>()!;
            await softlockFrost.AfterPlayerTurnStartLate(new ThrowingPlayerChoiceContext(), player0);
            int frozenTotal = new[] { w1, w2, w3, st1, st2 }.Count(c => c.Affliction is ThingsFrozen);
            Assert(frozenTotal == 2, $"Anti-softlock 5-card hand must still freeze 2 cards via Wound swap, got {frozenTotal}");
            Assert(st1.Affliction == null || st2.Affliction == null,
                $"Anti-softlock must leave at least 1 Strike unfrozen (attempt {attempt})");
            await PowerCmd.Remove(softlockFrost);
        }

        // Anti-softlock without unpicked non-playable swap candidate (3 afflicted Wounds + 1 lone Strike = 4 cards -> 4 - 3 = 1 wanted, spare the Strike!)
        foreach (var existing in hand.Cards.ToArray())
            await CardPileCmd.Add(existing, PileType.Discard);
        CardModel wBusy1 = state0.CreateCard<Wound>(player0);
        CardModel wBusy2 = state0.CreateCard<Wound>(player0);
        CardModel wBusy3 = state0.CreateCard<Wound>(player0);
        CardModel loneStrike = state0.CreateCard<StrikeIronclad>(player0);
        await CardPileCmd.Add([wBusy1, wBusy2, wBusy3, loneStrike], PileType.Hand);
        await CardCmd.AfflictAndPreview<ThingsAflame>([wBusy1, wBusy2, wBusy3], ThingsAflame.DefaultEmberPlays, CardPreviewStyle.None);
        await ThingsLunarFrostPower.ApplyOrQueueAsync(new ThrowingPlayerChoiceContext(), hero0, moon0.Creature);
        await hero0.GetPower<ThingsLunarFrostPower>()!.AfterPlayerTurnStartLate(new ThrowingPlayerChoiceContext(), player0);
        Assert(loneStrike.Affliction == null && hero0.GetPower<ThingsLunarFrostPower>() == null,
            "Anti-softlock must spare lone playable card when no unpicked non-playable candidate exists, and remove empty power");
        CardCmd.ClearAffliction(wBusy1);
        CardCmd.ClearAffliction(wBusy2);
        CardCmd.ClearAffliction(wBusy3);

        // Verify hand.Count <= 3 freezes 0 cards and removes power cleanly!
        foreach (var existing in hand.Cards.ToArray())
            await CardPileCmd.Add(existing, PileType.Discard);
        CardModel pair1 = state0.CreateCard<StrikeIronclad>(player0);
        CardModel pair2 = state0.CreateCard<DefendIronclad>(player0);
        CardModel pair3 = state0.CreateCard<Bash>(player0);
        await CardPileCmd.Add([pair1, pair2, pair3], PileType.Hand);
        await ThingsLunarFrostPower.ApplyOrQueueAsync(new ThrowingPlayerChoiceContext(), hero0, moon0.Creature);
        await hero0.GetPower<ThingsLunarFrostPower>()!.AfterPlayerTurnStartLate(new ThrowingPlayerChoiceContext(), player0);
        Assert(pair1.Affliction == null && pair2.Affliction == null && pair3.Affliction == null && hero0.GetPower<ThingsLunarFrostPower>() == null,
            "Rebalanced LunarFrost with hand.Count <= 3 must freeze 0 cards and remove power");

        // Verify 10-card Retain hand caps LunarFrost at min(10 - 3, 2) = 2 Frozen cards!
        foreach (var existing in hand.Cards.ToArray())
            await CardPileCmd.Add(existing, PileType.Discard);
        CardModel[] bigFrostHand = Enumerable.Range(0, 10).Select(_ => (CardModel)state0.CreateCard<StrikeIronclad>(player0)).ToArray();
        await CardPileCmd.Add(bigFrostHand, PileType.Hand);
        await ThingsLunarFrostPower.ApplyOrQueueAsync(new ThrowingPlayerChoiceContext(), hero0, moon0.Creature);
        var capFrost = hero0.GetPower<ThingsLunarFrostPower>()!;
        await capFrost.AfterPlayerTurnStartLate(new ThrowingPlayerChoiceContext(), player0);
        int frozenInTen = bigFrostHand.Count(c => c.Affliction is ThingsFrozen);
        Assert(frozenInTen == 2 && ThingsLunarFrostPower.MaxAfflictedCardsInHand == 2,
            $"Rebalanced LunarFrost 10-card hand must cap at 2 Frozen cards, got {frozenInTen}");
        await PowerCmd.Remove(capFrost);

        // Verify standalone Tidal Drench OnPlay (NO prior ThingsLunarFrostPower): Pending stays false, thaws in 2 other plays & removes power!
        foreach (var existing in hand.Cards.ToArray())
            await CardPileCmd.Add(existing, PileType.Discard);
        CardModel drenchSolo = state0.CreateCard<ThingsTidalDrenchCard>(player0);
        CardModel soloVictim = state0.CreateCard<DefendIronclad>(player0);
        await CardPileCmd.Add([drenchSolo, soloVictim], PileType.Hand);
        CardPlay drenchSoloPlay = MakePlay(drenchSolo, player0, null);
        await (Task)onPlayMethod.Invoke(drenchSolo, [new ThrowingPlayerChoiceContext(), drenchSoloPlay])!;
        var soloFrost = hero0.GetPower<ThingsLunarFrostPower>()!;
        Assert(soloFrost != null && !soloFrost.Pending && soloFrost.Active,
            "Standalone Tidal Drench must attach active non-pending ThingsLunarFrostPower");
        await soloFrost!.AfterCardPlayed(new ThrowingPlayerChoiceContext(), drenchSoloPlay);
        Assert(soloVictim.Affliction is ThingsFrozen { Amount: 2 }, "Standalone Tidal Drench play must leave Frozen at 2");
        await soloFrost.AfterCardPlayed(new ThrowingPlayerChoiceContext(), MakePlay(helperPlay, player0, moon0.Creature));
        await soloFrost.AfterCardPlayed(new ThrowingPlayerChoiceContext(), MakePlay(helperPlay, player0, moon0.Creature));
        Assert(soloVictim.Affliction == null && hero0.GetPower<ThingsLunarFrostPower>() == null,
            "Thawing standalone Tidal Drench card after 2 plays must clear affliction and remove ThingsLunarFrostPower");
        foreach (var existing in hand.Cards.ToArray())
            await CardPileCmd.Add(existing, PileType.Discard);
        Assert(player0.PlayerCombatState!.AllCards.All(c => c.Affliction == null),
            "All test cards must have zero lingering afflictions before Moon permanent cadence check");

        // Permanent Buff: ThingsLunarChillCadencePower (every 3 cards played -> freeze 1 random unafflicted Hand card, cross-turn persistent!)
        var lunarChill = moon0.Creature.GetPower<ThingsLunarChillCadencePower>()!;
        Assert(lunarChill != null && lunarChill.DisplayAmount == 3 && lunarChill.GetCardsRemaining(player0) == 3,
            "Moon must start with permanent ThingsLunarChillCadencePower (remaining=3)");
        CardModel lc1 = state0.CreateCard<StrikeIronclad>(player0);
        CardModel lc2 = state0.CreateCard<DefendIronclad>(player0);
        CardModel lc3 = state0.CreateCard<Bash>(player0);
        CardModel lcPreBurn = state0.CreateCard<StrikeIronclad>(player0);
        await CardPileCmd.Add([lc1, lc2, lc3, lcPreBurn], PileType.Hand);
        await CardCmd.AfflictAndPreview<ThingsAflame>([lcPreBurn], 3, CardPreviewStyle.None);
        CardModel lcTrigger = state0.CreateCard<StrikeIronclad>(player0);
        await lunarChill!.AfterCardPlayed(new ThrowingPlayerChoiceContext(), MakePlay(lcTrigger, player0, moon0.Creature));
        Assert(lunarChill.GetCardsRemaining(player0) == 2, "Moon cadence play 1 -> 2 remaining");
        // Repeated Echo Form play (PlayIndex == 1) must NOT double-count!
        await lunarChill.AfterCardPlayed(new ThrowingPlayerChoiceContext(), MakePlay(lcTrigger, player0, moon0.Creature, playIndex: 1, playCount: 2));
        Assert(lunarChill.GetCardsRemaining(player0) == 2, "Repeated PlayIndex>0 must not advance Moon cadence");
        // Cross-turn persistence check
        await Hook.BeforeFlush(state0, player0);
        await lunarChill.BeforeSideTurnStart(new ThrowingPlayerChoiceContext(), CombatSide.Player, state0.Allies, state0);
        await lunarChill.AfterCardPlayed(new ThrowingPlayerChoiceContext(), MakePlay(lcTrigger, player0, moon0.Creature));
        Assert(lunarChill.GetCardsRemaining(player0) == 1 && lunarChill.AmountLabelColor == MegaCrit.Sts2.Core.Helpers.StsColors.blue,
            "Moon cadence must persist across turn boundaries and turn blue at 1 remaining");
        // 3rd play fires freeze on 1 unafflicted card (never overwriting lcPreBurn) without self-decrementing under reversed hook order!
        CardPlay lcPlay3 = MakePlay(lcTrigger, player0, moon0.Creature);
        await lunarChill.AfterCardPlayed(new ThrowingPlayerChoiceContext(), lcPlay3);
        var lcFrost = hero0.GetPower<ThingsLunarFrostPower>()!;
        Assert(lunarChill.GetCardsRemaining(player0) == 3 && lcFrost != null && lcFrost.Active && !lcFrost.Pending,
            "Moon cadence 3rd play must reset counter to 3 and attach active ThingsLunarFrostPower");
        await lcFrost!.AfterCardPlayed(new ThrowingPlayerChoiceContext(), lcPlay3); // Reversed order: must NOT decrement freshly frozen card!
        CardModel[] lcFrozen = new[] { lc1, lc2, lc3 }.Where(c => c.Affliction is ThingsFrozen).ToArray();
        Assert(lcFrozen.Length == 1 && lcFrozen[0].Affliction is ThingsFrozen { Amount: 2 } && lcPreBurn.Affliction is ThingsAflame { Amount: 3 },
            "Moon cadence must freeze 1 unafflicted card at Amount=2 without self-decrement or overwriting existing Aflame");
        // Replaying the EXACT same CardModel (new CardPlay) must decrement 2 -> 1 (proves zero stale CardModel leak!)
        await lcFrost.AfterCardPlayed(new ThrowingPlayerChoiceContext(), MakePlay(lcTrigger, player0, moon0.Creature));
        Assert(lcFrozen[0].Affliction is ThingsFrozen { Amount: 1 },
            "Replaying the same CardModel via a new CardPlay must decrement freshly frozen card 2 -> 1");
        // Normal hook order (LunarFrost fires first, then LunarChill freezes) must also leave new card at Amount=2 and zero stale leak!
        await lunarChill.AfterCardPlayed(new ThrowingPlayerChoiceContext(), MakePlay(lcTrigger, player0, moon0.Creature)); // 2 left
        await lunarChill.AfterCardPlayed(new ThrowingPlayerChoiceContext(), MakePlay(lcTrigger, player0, moon0.Creature)); // 1 left
        CardPlay lcPlay6 = MakePlay(lcTrigger, player0, moon0.Creature);
        await lcFrost.AfterCardPlayed(new ThrowingPlayerChoiceContext(), lcPlay6); // thaws lcFrozen[0] 1 -> 0
        await lunarChill.AfterCardPlayed(new ThrowingPlayerChoiceContext(), lcPlay6); // freezes 1 fresh card at Amount=2
        CardModel lcFresh2 = new[] { lc1, lc2, lc3 }.Single(c => c.Affliction is ThingsFrozen);
        Assert(lcFresh2.Affliction is ThingsFrozen { Amount: 2 }, "Normal hook order Moon cadence freeze must stay at Amount=2");
        await hero0.GetPower<ThingsLunarFrostPower>()!.AfterCardPlayed(new ThrowingPlayerChoiceContext(), MakePlay(lcTrigger, player0, moon0.Creature));
        Assert(lcFresh2.Affliction is ThingsFrozen { Amount: 1 }, "Next play after normal-order freeze must decrement 2 -> 1 (no stale CardPlay)");
        if (hero0.GetPower<ThingsLunarFrostPower>() is { } remLcFrost)
            await PowerCmd.Remove(remLcFrost);
        CardCmd.ClearAffliction(lcPreBurn);
        // Anti-softlock: lone playable card in hand must be spared on 3rd play!
        foreach (var existing in hand.Cards.ToArray())
            await CardPileCmd.Add(existing, PileType.Discard);
        CardModel lonePlayableMoon = state0.CreateCard<StrikeIronclad>(player0);
        await CardPileCmd.Add(lonePlayableMoon, PileType.Hand);
        await lunarChill.AfterCardPlayed(new ThrowingPlayerChoiceContext(), MakePlay(lcTrigger, player0, moon0.Creature));
        await lunarChill.AfterCardPlayed(new ThrowingPlayerChoiceContext(), MakePlay(lcTrigger, player0, moon0.Creature));
        await lunarChill.AfterCardPlayed(new ThrowingPlayerChoiceContext(), MakePlay(lcTrigger, player0, moon0.Creature));
        Assert(lunarChill.GetCardsRemaining(player0) == 3 && lonePlayableMoon.Affliction == null,
            "Moon cadence must spare the lone playable card in hand (anti-softlock) while resetting counter to 3");
        // Keep 1 frozen card queued to confirm Moon lethal hit cleans up both LunarChillCadence and LunarFrost!
        foreach (var existing in hand.Cards.ToArray())
            await CardPileCmd.Add(existing, PileType.Discard);
        await CardPileCmd.Add([lc1, lc2], PileType.Hand);
        await lunarChill.AfterCardPlayed(new ThrowingPlayerChoiceContext(), MakePlay(lcTrigger, player0, moon0.Creature));
        await lunarChill.AfterCardPlayed(new ThrowingPlayerChoiceContext(), MakePlay(lcTrigger, player0, moon0.Creature));
        await lunarChill.AfterCardPlayed(new ThrowingPlayerChoiceContext(), MakePlay(lcTrigger, player0, moon0.Creature));
        Assert(hero0.HasPower<ThingsLunarFrostPower>(), "Expected active LunarFrost from Moon cadence before T4");
        foreach (var existing in hand.Cards.ToArray())
            await CardPileCmd.Add(existing, PileType.Discard);

        // Turn 4: BLOOD_MOON_MOVE ((9 + 9 + 1) x 2 = 38 dmg; resets Tide -> 1)
        moon0.RollMove(state0.Allies);
        Assert(moon0.NextMove.Id == ThingsMoonCelestial.BloodMoonMoveId, $"T4 expected BLOOD_MOON_MOVE, got {moon0.NextMove.Id}");
        hero0.SetCurrentHpInternal(80);
        int hpBeforeT4 = hero0.CurrentHp;
        await moon0.PerformMove();
        Assert(hpBeforeT4 - hero0.CurrentHp == 38, $"T4 BloodMoon expected 38 dmg, dealt {hpBeforeT4 - hero0.CurrentHp}");
        Assert(moon0.Creature.GetPowerAmount<ThingsLunarTidePower>() == 1, "T4 BloodMoon must reset Tide -> 1");

        // Turn 5: WANING_EBB_MOVE (24+1=25 dmg, 14 Block)
        moon0.RollMove(state0.Allies);
        Assert(moon0.NextMove.Id == ThingsMoonCelestial.WaningEbbMoveId, $"T5 expected WANING_EBB_MOVE");
        await CreatureCmd.LoseBlock(new ThrowingPlayerChoiceContext(), moon0.Creature, moon0.Creature.Block, null);
        hero0.SetCurrentHpInternal(80);
        int hpBeforeT5 = hero0.CurrentHp;
        await moon0.PerformMove();
        Assert(hpBeforeT5 - hero0.CurrentHp == 25, $"T5 WaningEbb expected 25 dmg, dealt {hpBeforeT5 - hero0.CurrentHp}");
        Assert(moon0.Creature.Block == 14, $"T5 WaningEbb expected 14 Block, got {moon0.Creature.Block}");

        // =========================================================================
        // 3) 2-BEAT TRANSITION (DEFEAT -> IMMEDIATE MOONSET -> NEXT TURN SUN RISE)
        // =========================================================================
        var moonCycle = moon0.Creature.GetPower<ThingsCelestialCyclePower>()!;
        await CreatureCmd.Damage(new ThrowingPlayerChoiceContext(), moon0.Creature, 9999m, ValueProp.Unblockable | ValueProp.Unpowered, null, null);
        Assert(moon0.Creature.CurrentHp == 0 && !moon0.IsMoonSetPending && moon0.IsInDawnIntermission,
            "Beat 1: 0-HP Moon must immediately trigger Moonset into Dawn intermission");
        Assert(state0.HittableEnemies.Count == 0 && moonCycle.IsTransitioning && moonCycle.ShouldStopCombatFromEnding(),
            "Beat 1: Sunk Moon must leave 0 hittable enemies while keeping combat open");
        Assert(moon0.Creature.Block == 0
            && moon0.Creature.GetPowerAmount<ThingsLunarTidePower>() == 0
            && !moon0.Creature.HasPower<ThingsLunarChillCadencePower>()
            && !hero0.HasPower<ThingsLunarFrostPower>()
            && moon0.Creature.GetPowerAmount<StrengthPower>() == 0,
            "Beat 1: Immediate Moonset must strip Block, Tide, LunarChillCadence, player LunarFrost, and Strength");
        // Lethal card play firing AfterCardPlayed after Moon hits 0 HP must NOT freeze anything!
        await CardPileCmd.Add([lc1, lc2], PileType.Hand);
        for (int k = 0; k < 3; k++)
            await lunarChill.AfterCardPlayed(new ThrowingPlayerChoiceContext(), MakePlay(lcTrigger, player0, moon0.Creature));
        Assert(lc1.Affliction == null && lc2.Affliction == null, "Dead Moon cadence must never freeze cards");
        foreach (var existing in hand.Cards.ToArray())
            await CardPileCmd.Add(existing, PileType.Discard);
        Assert(moon0.NextMove.Id == ThingsMoonCelestial.DawnRestMoveId && moon0.NextMove.Intents.Any(i => i is HiddenIntent),
            "Beat 1: Moon must immediately queue DAWN_REST_MOVE (HiddenIntent) for next enemy turn");

        // Extra damage while already sunk must be strictly idempotent (no premature Sun spawn or re-trigger)
        await CreatureCmd.Damage(new ThrowingPlayerChoiceContext(), moon0.Creature, 500m, ValueProp.Unblockable | ValueProp.Unpowered, null, null);
        Assert(!moon0.HasSpawnedSun && state0.Enemies.Count == 1 && state0.Enemies[0].Monster is ThingsMoonCelestial,
            "Extra damage against already-sunk Moon must not spawn Sun early");

        // Beat 2: Next enemy turn (1 single PerformMove!) spawns Phase 2 Sun so player fights Sun on Turn N+1!
        await moon0.PerformMove();
        Assert(moon0.HasSpawnedSun && moonCycle.TransitionComplete && !state0.ContainsCreature(moon0.Creature),
            "Beat 2: Next turn DAWN_REST_MOVE must immediately spawn Sun and cleanly remove Moon");
        Assert(state0.Enemies.Count == 1 && state0.Enemies[0].Monster is ThingsSunCelestial,
            $"Exactly 1 enemy (ThingsSunCelestial) expected after Sunrise, got {state0.Enemies.Count}");

        // Guard against duplicate PerformMove calls after Sun has already spawned
        await moon0.PerformMove();
        Assert(state0.Enemies.Count == 1 && state0.Enemies[0].Monster is ThingsSunCelestial,
            "Duplicate DawnRestMove call must remain a strict no-op");

        var sun0 = (ThingsSunCelestial)state0.Enemies[0].Monster!;
        Assert(sun0.Creature.MaxHp == 250 && sun0.Creature.CurrentHp == 250, $"A0 Sun HP expected 250, got {sun0.Creature.MaxHp}");
        var corona0 = sun0.Creature.GetPower<ThingsSolarCoronaPower>()!;
        Assert(corona0 != null && corona0.Amount == 1 && corona0.ActiveDamagePerCoronaStack == 4
            && corona0.DynamicVars["DamagePerStack"].IntValue == 4 && corona0.DynamicVars["BonusDamage"].IntValue == 4,
            "Sun must enter with 1 Solar Corona (A0 +4/stack)");
        Assert(sun0.Creature.HasPower<ThingsCelestialCyclePower>(), "Sun must enter with ThingsCelestialCyclePower for Phase 3 relay!");
        Assert(sun0.Creature.GetPowerAmount<ArtifactPower>() == ThingsSunCelestial.InitialArtifact,
            $"1P Sun must enter with {ThingsSunCelestial.InitialArtifact} Artifact, got {sun0.Creature.GetPowerAmount<ArtifactPower>()}");

        // =========================================================================
        // 4) PHASE 2 (COLOSSAL SUN): Full 5-Turn Deterministic Cycle (A0, 1P)
        // =========================================================================
        if (hero0.GetPower<WeakPower>() is { } wk) await PowerCmd.Remove(wk);
        if (hero0.GetPower<FrailPower>() is { } fr) await PowerCmd.Remove(fr);
        if (hero0.GetPower<VulnerablePower>() is { } vu) await PowerCmd.Remove(vu);

        // Sun T1: SOLAR_RAY_MOVE (22 dmg + 1 Vuln + Corona 1->2)
        sun0.RollMove(state0.Allies);
        Assert(sun0.NextMove.Id == ThingsSunCelestial.SolarRayMoveId, $"Sun T1 expected SOLAR_RAY_MOVE");
        hero0.SetCurrentHpInternal(80);
        int sunHpT1 = hero0.CurrentHp;
        await sun0.PerformMove();
        Assert(sunHpT1 - hero0.CurrentHp == 22, $"Sun T1 SolarRay expected 22 dmg, dealt {sunHpT1 - hero0.CurrentHp}");
        Assert(sun0.Creature.GetPowerAmount<ThingsSolarCoronaPower>() == 2, "Sun T1 must advance Corona -> 2");

        // Sun T2: SOLAR_PROMINENCE_MOVE (3x6=18 + 2 Sunstroke + Corona 2->3)
        if (hero0.GetPower<VulnerablePower>() is { } svuln) await PowerCmd.Remove(svuln);
        sun0.RollMove(state0.Allies);
        Assert(sun0.NextMove.Id == ThingsSunCelestial.SolarProminenceMoveId, $"Sun T2 expected SOLAR_PROMINENCE_MOVE");
        hero0.SetCurrentHpInternal(80);
        int sunHpT2 = hero0.CurrentHp;
        await sun0.PerformMove();
        Assert(sunHpT2 - hero0.CurrentHp == 18, $"Sun T2 SolarProminence expected 18 dmg, dealt {sunHpT2 - hero0.CurrentHp}");
        Assert(sun0.Creature.GetPowerAmount<ThingsSolarCoronaPower>() == 3, "Sun T2 must advance Corona -> 3");

        // Sun T3: SCORCHING_HALO_MOVE (25 Block + 1 Str + SolarScorch queued)
        sun0.RollMove(state0.Allies);
        Assert(sun0.NextMove.Id == ThingsSunCelestial.ScorchingHaloMoveId, $"Sun T3 expected SCORCHING_HALO_MOVE");
        await sun0.PerformMove();
        Assert(sun0.Creature.Block == 25, $"Sun T3 ScorchingHalo expected 25 Block, got {sun0.Creature.Block}");
        var scorchPower = hero0.GetPower<ThingsSolarScorchPower>()!;
        Assert(scorchPower != null && scorchPower.Pending, "Sun T3 must queue ThingsSolarScorchPower");

        // Rebalanced Any-Type Ignition (top-up to min(hand.Count - 3, 2)), External Isolation (NO stealing), No Forced Retain, Cross-Turn Persistence & Per-Card Independent Countdowns!
        foreach (var existing in hand.Cards.ToArray())
            await CardPileCmd.Add(existing, PileType.Discard);
        CardModel sExt1 = state0.CreateCard<StrikeIronclad>(player0);
        CardModel sExt2 = state0.CreateCard<StrikeIronclad>(player0);
        CardModel sExt3 = state0.CreateCard<DefendIronclad>(player0);
        CardModel sExt4 = state0.CreateCard<DefendIronclad>(player0);
        CardModel externalAflame = state0.CreateCard<StrikeIronclad>(player0);
        await CardPileCmd.Add([sExt1, sExt2, sExt3, sExt4, externalAflame], PileType.Hand);
        await CardCmd.AfflictAndPreview<ThingsAflame>([externalAflame], 2, CardPreviewStyle.None); // Pre-ignited external
        await scorchPower!.AfterPlayerTurnStartLate(new ThrowingPlayerChoiceContext(), player0);
        CardModel[] sExtNew = new[] { sExt1, sExt2, sExt3, sExt4 }.Where(c => c.Affliction is ThingsAflame).ToArray();
        Assert(sExtNew.Length == 1 && !scorchPower.OwnsCard(externalAflame) && externalAflame.Affliction is ThingsAflame { Amount: 2 },
            $"Rebalanced SolarScorch must top up 5-card hand (1 external Aflame) to 2 total Aflame without stealing external, got {sExtNew.Length}");
        await PowerCmd.Remove(scorchPower);
        Assert(sExtNew[0].Affliction == null && externalAflame.Affliction is ThingsAflame { Amount: 2 },
            "Removing SolarScorch must not strip external Aflame");
        foreach (var existing in hand.Cards.ToArray())
            await CardPileCmd.Add(existing, PileType.Discard);

        await ThingsSolarScorchPower.ApplyOrQueueAsync(new ThrowingPlayerChoiceContext(), hero0, sun0.Creature);
        scorchPower = hero0.GetPower<ThingsSolarScorchPower>()!;
        CardModel satk1 = state0.CreateCard<StrikeIronclad>(player0);
        CardModel satk2 = state0.CreateCard<StrikeIronclad>(player0);
        CardModel satk3 = state0.CreateCard<StrikeIronclad>(player0);
        CardModel sskl1 = state0.CreateCard<DefendIronclad>(player0);
        CardModel sskl2 = state0.CreateCard<DefendIronclad>(player0);
        await CardPileCmd.Add([satk1, satk2, satk3, sskl1, sskl2], PileType.Hand);

        await scorchPower.AfterPlayerTurnStartLate(new ThrowingPlayerChoiceContext(), player0);
        CardModel[] scorchPool = [satk1, satk2, satk3, sskl1, sskl2];
        CardModel[] newlyIgnited = scorchPool.Where(c => c.Affliction is ThingsAflame).ToArray();
        CardModel[] unburnedCards = scorchPool.Where(c => c.Affliction == null).ToArray();
        Assert(newlyIgnited.Length == 2 && unburnedCards.Length == 3,
            $"Rebalanced SolarScorch must ignite min(5 - 3, 2) = 2 cards on 5-card unfrozen hand, got {newlyIgnited.Length}/{unburnedCards.Length}");
        Assert(newlyIgnited.All(c => c.Affliction is ThingsAflame { Amount: 3 } && scorchPower.OwnsCard(c)),
            "Newly ignited cards must be owned by SolarScorch and start at per-card Amount=3");
        await CardPileCmd.Add(externalAflame, PileType.Hand);
        Assert(!scorchPower.OwnsCard(externalAflame) && externalAflame.Affliction is ThingsAflame { Amount: 2 },
            "SolarScorch must NOT steal/adopt or reset unrelated external ThingsAflame cards");

        // Play 1 card -> owned cards tick 3 -> 2 while external stays untouched at 2
        CardModel ownedBurn = newlyIgnited[0];
        CardModel ownedBurn2 = newlyIgnited[1];
        await scorchPower.AfterCardPlayed(new ThrowingPlayerChoiceContext(), MakePlay(unburnedCards[0], player0, sun0.Creature));
        Assert(ownedBurn.Affliction is ThingsAflame { Amount: 2 } && ownedBurn2.Affliction is ThingsAflame { Amount: 2 },
            "1st play must decrement owned Aflame cards 3 -> 2");
        Assert(externalAflame.Affliction is ThingsAflame { Amount: 2 },
            "SolarScorch must NOT decrement unrelated external ThingsAflame cards");

        // No forced Retain at BeforeFlush
        await Hook.BeforeFlush(state0, player0);
        Assert(!ownedBurn.ShouldRetainThisTurn && !ownedBurn2.ShouldRetainThisTurn,
            "SolarScorch must NOT force single-turn Retain at BeforeFlush");

        // Discard persistence + QueueScorch non-reset + no off-hand decrement
        await CardPileCmd.Add([ownedBurn, ownedBurn2, externalAflame], PileType.Discard);
        Assert(ownedBurn.Affliction is ThingsAflame { Amount: 2 } && hero0.GetPower<ThingsSolarScorchPower>() == scorchPower && scorchPower.Active && scorchPower.TicksRemaining == 2,
            "Moving owned Aflame cards to Discard must preserve Amount=2 and keep ThingsSolarScorchPower active");

        scorchPower.QueueScorch(3);
        Assert(scorchPower.Pending && scorchPower.Active && ownedBurn.Affliction is ThingsAflame { Amount: 2 } && ownedBurn2.Affliction is ThingsAflame { Amount: 2 } && scorchPower.TicksRemaining == 2,
            "QueueScorch(3) must NEVER reset existing burning cards' per-card Amount");

        await scorchPower.AfterCardPlayed(new ThrowingPlayerChoiceContext(), MakePlay(helperPlay, player0, sun0.Creature));
        Assert(ownedBurn.Affliction is ThingsAflame { Amount: 2 } && ownedBurn2.Affliction is ThingsAflame { Amount: 2 },
            "Playing a card while owned Aflame cards sit in Discard must NOT decrement their Amount");

        // Redraw ownedBurn (Discard -> Draw -> Hand) alongside 4 new cards -> queued scorch tops up 5-card hand to min(5 - 3, 2) = 2 Aflame (1 fresh at Amount=3) WITHOUT resetting ownedBurn (Amount=2)!
        foreach (var existing in hand.Cards.ToArray())
            await CardPileCmd.Add(existing, PileType.Discard);
        await CardPileCmd.Add(ownedBurn, PileType.Draw);
        Assert(ownedBurn.Affliction is ThingsAflame { Amount: 2 }, "Moving owned Aflame card Discard -> Draw must preserve Amount=2");
        await CardPileCmd.Add(ownedBurn, PileType.Hand);
        CardModel fresh1 = state0.CreateCard<StrikeIronclad>(player0);
        CardModel fresh2 = state0.CreateCard<DefendIronclad>(player0);
        CardModel fresh3 = state0.CreateCard<Bash>(player0);
        CardModel fresh4 = state0.CreateCard<StrikeIronclad>(player0);
        await CardPileCmd.Add([fresh1, fresh2, fresh3, fresh4], PileType.Hand);
        await scorchPower.AfterPlayerTurnStartLate(new ThrowingPlayerChoiceContext(), player0);
        CardModel[] freshIgnited = new[] { fresh1, fresh2, fresh3, fresh4 }.Where(c => c.Affliction is ThingsAflame).ToArray();
        Assert(ownedBurn.Affliction is ThingsAflame { Amount: 2 } && freshIgnited.Length == 1 && freshIgnited[0].Affliction is ThingsAflame { Amount: 3 },
            $"Queued SolarScorch must keep redrawn card at Amount=2 and ignite 1 fresh card at Amount=3 (freshCount={freshIgnited.Length})");
        CardModel freshBurn = freshIgnited[0];
        Assert(scorchPower.TicksRemaining == 2, $"TicksRemaining must report min Hand Amount (2), got {scorchPower.TicksRemaining}");

        // 2 plays in Hand: ownedBurn ticks 2 -> 1 -> Exhaust while freshBurn independently ticks 3 -> 2 -> 1 and Discard ownedBurn2 stays at 2!
        await scorchPower.AfterCardPlayed(new ThrowingPlayerChoiceContext(), MakePlay(helperPlay, player0, sun0.Creature));
        Assert(ownedBurn.Affliction is ThingsAflame { Amount: 1 } && freshBurn.Affliction is ThingsAflame { Amount: 2 } && ownedBurn2.Affliction is ThingsAflame { Amount: 2 } && scorchPower.TicksRemaining == 1,
            "1st play after redraw must tick ownedBurn 2->1 and freshBurn 3->2 while keeping Discard ownedBurn2 at 2");
        await scorchPower.AfterCardPlayed(new ThrowingPlayerChoiceContext(), MakePlay(helperPlay, player0, sun0.Creature));
        Assert(ownedBurn.Pile?.Type == PileType.Exhaust && ownedBurn.Affliction == null,
            "2nd play after redraw must Exhaust ownedBurn when its independent Amount hits 0");
        Assert(freshBurn.Pile?.Type == PileType.Hand && freshBurn.Affliction is ThingsAflame { Amount: 1 } && ownedBurn2.Affliction is ThingsAflame { Amount: 2 } && scorchPower.Active && scorchPower.TicksRemaining == 1,
            "freshBurn must independently tick 2->1 in Hand and Discard ownedBurn2 must remain at 2 when ownedBurn exhausts");

        await PowerCmd.Remove(scorchPower!);
        Assert(freshBurn.Affliction == null && ownedBurn2.Affliction == null,
            "Removing SolarScorch must clear owned Aflame cards across Hand and Discard");
        Assert(externalAflame.Affliction is ThingsAflame { Amount: 2 },
            "Removing SolarScorch MUST NOT strip unrelated external ThingsAflame cards");
        CardCmd.ClearAffliction(externalAflame);

        // Verify hand.Count <= 3 ignites 0 cards and removes power cleanly!
        foreach (var existing in hand.Cards.ToArray())
            await CardPileCmd.Add(existing, PileType.Discard);
        CardModel spair1 = state0.CreateCard<StrikeIronclad>(player0);
        CardModel spair2 = state0.CreateCard<DefendIronclad>(player0);
        CardModel spair3 = state0.CreateCard<Bash>(player0);
        await CardPileCmd.Add([spair1, spair2, spair3], PileType.Hand);
        await ThingsSolarScorchPower.ApplyOrQueueAsync(new ThrowingPlayerChoiceContext(), hero0, sun0.Creature);
        await hero0.GetPower<ThingsSolarScorchPower>()!.AfterPlayerTurnStartLate(new ThrowingPlayerChoiceContext(), player0);
        Assert(spair1.Affliction == null && spair2.Affliction == null && spair3.Affliction == null && hero0.GetPower<ThingsSolarScorchPower>() == null,
            "Rebalanced SolarScorch with hand.Count <= 3 must ignite 0 cards and remove power");

        // Verify 10-card Retain hand caps SolarScorch at min(10 - 3, 2) = 2 Aflame cards!
        foreach (var existing in hand.Cards.ToArray())
            await CardPileCmd.Add(existing, PileType.Discard);
        CardModel[] bigScorchHand = Enumerable.Range(0, 10).Select(_ => (CardModel)state0.CreateCard<StrikeIronclad>(player0)).ToArray();
        await CardPileCmd.Add(bigScorchHand, PileType.Hand);
        await ThingsSolarScorchPower.ApplyOrQueueAsync(new ThrowingPlayerChoiceContext(), hero0, sun0.Creature);
        var capScorch = hero0.GetPower<ThingsSolarScorchPower>()!;
        await capScorch.AfterPlayerTurnStartLate(new ThrowingPlayerChoiceContext(), player0);
        int aflameInTen = bigScorchHand.Count(c => c.Affliction is ThingsAflame);
        Assert(aflameInTen == 2 && ThingsSolarScorchPower.MaxAfflictedCardsInHand == 2,
            $"Rebalanced SolarScorch 10-card hand must cap at 2 Aflame cards, got {aflameInTen}");
        await PowerCmd.Remove(capScorch);

        // Permanent Buff: ThingsSolarEmberCadencePower (every 2 cards played -> ignite 1 random unafflicted Hand card, cross-turn persistent!)
        var solarEmber = sun0.Creature.GetPower<ThingsSolarEmberCadencePower>()!;
        Assert(solarEmber != null && solarEmber.DisplayAmount == 2 && solarEmber.GetCardsRemaining(player0) == 2,
            "Sun must spawn with permanent ThingsSolarEmberCadencePower (remaining=2)");
        foreach (var existing in hand.Cards.ToArray())
            await CardPileCmd.Add(existing, PileType.Discard);
        CardModel se1 = state0.CreateCard<StrikeIronclad>(player0);
        CardModel se2 = state0.CreateCard<DefendIronclad>(player0);
        CardModel sePreFrozen = state0.CreateCard<Bash>(player0);
        await CardPileCmd.Add([se1, se2, sePreFrozen], PileType.Hand);
        await CardCmd.AfflictAndPreview<ThingsFrozen>([sePreFrozen], 2, CardPreviewStyle.None);
        CardModel seTrigger = state0.CreateCard<StrikeIronclad>(player0);
        await solarEmber!.AfterCardPlayed(new ThrowingPlayerChoiceContext(), MakePlay(seTrigger, player0, sun0.Creature));
        await solarEmber.AfterCardPlayed(new ThrowingPlayerChoiceContext(), MakePlay(seTrigger, player0, sun0.Creature, playIndex: 1, playCount: 2));
        await Hook.BeforeFlush(state0, player0);
        await solarEmber.BeforeSideTurnStart(new ThrowingPlayerChoiceContext(), CombatSide.Player, state0.Allies, state0);
        Assert(solarEmber.GetCardsRemaining(player0) == 1, "Sun cadence play 1 must persist across turns and ignore repeat PlayIndex");
        CardPlay sePlay2 = MakePlay(seTrigger, player0, sun0.Creature);
        await solarEmber.AfterCardPlayed(new ThrowingPlayerChoiceContext(), sePlay2);
        var seScorch = hero0.GetPower<ThingsSolarScorchPower>()!;
        Assert(solarEmber.GetCardsRemaining(player0) == 2 && seScorch != null && seScorch.Active && !seScorch.Pending,
            "Sun cadence 2nd play must reset to 2 and attach active ThingsSolarScorchPower");
        await seScorch!.AfterCardPlayed(new ThrowingPlayerChoiceContext(), sePlay2); // Reversed hook order: no self-decrement!
        CardModel[] seIgnited = new[] { se1, se2 }.Where(c => c.Affliction is ThingsAflame).ToArray();
        Assert(seIgnited.Length == 1 && seIgnited[0].Affliction is ThingsAflame { Amount: 3 } && sePreFrozen.Affliction is ThingsFrozen { Amount: 2 },
            "Sun cadence must ignite 1 unafflicted card at Amount=3 without self-decrement or overwriting Frozen");
        await seScorch.AfterCardPlayed(new ThrowingPlayerChoiceContext(), MakePlay(seTrigger, player0, sun0.Creature));
        Assert(seIgnited[0].Affliction is ThingsAflame { Amount: 2 }, "Replaying same CardModel via new CardPlay must tick Aflame 3 -> 2");
        await PowerCmd.Remove(seScorch);
        CardCmd.ClearAffliction(sePreFrozen);

        // Verify standalone Sunstroke OnPlay (NO prior SolarScorch): ignites 1 random Hand card with independent 3-play countdown (excluding itself)!
        foreach (var existing in hand.Cards.ToArray())
            await CardPileCmd.Add(existing, PileType.Discard);
        CardModel sunstroke1 = state0.CreateCard<ThingsSunstrokeCard>(player0);
        CardModel burnVictim1 = state0.CreateCard<DefendIronclad>(player0);
        await CardPileCmd.Add([sunstroke1, burnVictim1], PileType.Hand);
        CardPlay sunstroke1Play = MakePlay(sunstroke1, player0, null);
        await (Task)onPlayMethod.Invoke(sunstroke1, [new ThrowingPlayerChoiceContext(), sunstroke1Play])!;
        await CardPileCmd.Add(sunstroke1, PileType.Exhaust);
        var soloScorch = hero0.GetPower<ThingsSolarScorchPower>()!;
        Assert(soloScorch != null && !soloScorch.Pending && soloScorch.Active && soloScorch.TicksRemaining == 3,
            "Standalone Sunstroke must attach active non-pending ThingsSolarScorchPower with 3 ticks");
        await soloScorch!.AfterCardPlayed(new ThrowingPlayerChoiceContext(), sunstroke1Play);
        Assert(soloScorch.TicksRemaining == 3 && burnVictim1.Affliction is ThingsAflame { Amount: 3 },
            "Playing Sunstroke itself must NOT consume 1 tick from its own freshly started 3-play countdown");

        // Advance 2 plays (3 -> 2 -> 1), then play a 2nd Sunstroke on the final tick: old card exhausts, newly ignited card stays at Amount=3!
        await soloScorch.AfterCardPlayed(new ThrowingPlayerChoiceContext(), MakePlay(helperPlay, player0, sun0.Creature));
        Assert(soloScorch.TicksRemaining == 2 && burnVictim1.Affliction is ThingsAflame { Amount: 2 },
            "After 1 play Sunstroke burnVictim1 must tick 3 -> 2");
        await soloScorch.AfterCardPlayed(new ThrowingPlayerChoiceContext(), MakePlay(helperPlay, player0, sun0.Creature));
        Assert(soloScorch.TicksRemaining == 1 && burnVictim1.Affliction is ThingsAflame { Amount: 1 },
            "After 2 plays Sunstroke burnVictim1 must tick 2 -> 1");
        CardModel sunstroke2 = state0.CreateCard<ThingsSunstrokeCard>(player0);
        CardModel burnVictim2 = state0.CreateCard<Bash>(player0);
        await CardPileCmd.Add([sunstroke2, burnVictim2], PileType.Hand);
        CardPlay sunstroke2Play = MakePlay(sunstroke2, player0, null);
        await (Task)onPlayMethod.Invoke(sunstroke2, [new ThrowingPlayerChoiceContext(), sunstroke2Play])!;
        await CardPileCmd.Add(sunstroke2, PileType.Exhaust);
        await soloScorch.AfterCardPlayed(new ThrowingPlayerChoiceContext(), sunstroke2Play);
        Assert(burnVictim1.Pile?.Type == PileType.Exhaust && burnVictim1.Affliction == null,
            "Old burning card must Exhaust when Sunstroke triggers final tick");
        Assert(burnVictim2.Pile?.Type == PileType.Hand && burnVictim2.Affliction is ThingsAflame { Amount: 3 } && soloScorch.Active && soloScorch.TicksRemaining == 3,
            "Card newly ignited by Sunstroke on the final tick must NOT insta-burn and must stay at Amount=3");
        await PowerCmd.Remove(soloScorch);
        Assert(burnVictim2.Affliction == null && hero0.GetPower<ThingsSolarScorchPower>() == null,
            "Removing SolarScorch must clean up Sunstroke-ignited card");
        foreach (var existing in hand.Cards.ToArray())
            await CardPileCmd.Add(existing, PileType.Discard);
        Assert(player0.PlayerCombatState!.AllCards.All(c => c.Affliction == null),
            "All test cards must have zero lingering afflictions before Sun Turn 4");

        // Sun T4: ZENITH_BLAZE_MOVE ((8+12+1)*2 = 42 dmg; resets Corona -> 1)
        sun0.RollMove(state0.Allies);
        Assert(sun0.NextMove.Id == ThingsSunCelestial.ZenithBlazeMoveId, $"Sun T4 expected ZENITH_BLAZE_MOVE");
        hero0.SetCurrentHpInternal(80);
        int sunHpT4 = hero0.CurrentHp;
        await sun0.PerformMove();
        Assert(sunHpT4 - hero0.CurrentHp == 42, $"Sun T4 ZenithBlaze expected 42 dmg, dealt {sunHpT4 - hero0.CurrentHp}");
        Assert(sun0.Creature.GetPowerAmount<ThingsSolarCoronaPower>() == 1, "Sun T4 must reset Corona -> 1");
        Assert(sun0.SolarDuskDamage == 26, $"A0 Sun SolarDuskDamage expected 26, got {sun0.SolarDuskDamage}");

        // =========================================================================
        // 5) 2-BEAT URGENT TRANSITION (PHASE 2 SUN -> PHASE 3 TOTAL SOLAR ECLIPSE!)
        // =========================================================================
        var sunCycle = sun0.Creature.GetPower<ThingsCelestialCyclePower>()!;
        Assert(sunCycle.ShouldStopCombatFromEnding(), "Sun's ThingsCelestialCyclePower must keep combat alive before Phase 3");

        // Beat 1: Lethal strike drops Sun HP to 0 -> stays unhittable, strips Block/Corona/Str, switches intent to ? (ECLIPSE_CONVERGENCE_MOVE)!
        await CreatureCmd.Damage(new ThrowingPlayerChoiceContext(), sun0.Creature, 9999m, ValueProp.Unblockable | ValueProp.Unpowered, null, null);
        Assert(sun0.Creature.CurrentHp == 0 && sun0.Creature.IsDead, "Sun HP must hit 0 on lethal strike");
        Assert(!sun0.Creature.IsHittable, "0-HP Sun waiting for Eclipse Convergence must NOT be hittable");
        Assert(sunCycle.ShouldStopCombatFromEnding(), "Combat MUST NOT end when Sun hits 0 HP");
        Assert(sun0.IsEclipsePending, "Sun must enter IsEclipsePending state at 0 HP");
        Assert(sun0.Creature.Block == 0 && !sun0.Creature.HasPower<ThingsSolarCoronaPower>() && !sun0.Creature.HasPower<StrengthPower>(),
            "0-HP Sun must strip Block & non-cycle powers");
        Assert(sun0.NextMove.Id == ThingsSunCelestial.EclipseConvergenceMoveId && sun0.NextMove.Intents.Any(i => i is UnknownIntent),
            $"0-HP Sun must immediately switch to ECLIPSE_CONVERGENCE_MOVE (?), got {sun0.NextMove.Id}");

        // Beat 2: Next Enemy Turn executes ECLIPSE_CONVERGENCE_MOVE -> spawns Phase 3 ThingsEclipseCelestial (NO second rest turn)!
        await sun0.PerformMove();
        Assert(sun0.HasSpawnedEclipse && sunCycle.TransitionComplete && !sunCycle.ShouldStopCombatFromEnding(),
            "EclipseConvergenceMove must spawn Eclipse and release Sun's cycle hold");
        Assert(!state0.ContainsCreature(sun0.Creature), "Dormant Sun must be cleanly removed after Eclipse spawns");
        Assert(state0.Enemies.Count == 1 && state0.Enemies[0].Monster is ThingsEclipseCelestial,
            $"Exactly 1 enemy (ThingsEclipseCelestial) must remain after convergence, got {state0.Enemies.Count}");

        var eclipse0 = (ThingsEclipseCelestial)state0.Enemies[0].Monster!;
        Assert(eclipse0.Creature.MaxHp == 280 && eclipse0.Creature.CurrentHp == 280, $"A0 Eclipse HP expected 280, got {eclipse0.Creature.MaxHp}");
        var syzygy0 = eclipse0.Creature.GetPower<ThingsSyzygyCoronaPower>()!;
        Assert(syzygy0 != null && syzygy0.Amount == 1 && syzygy0.ActiveDamagePerCoronaStack == 4
            && syzygy0.DynamicVars["DamagePerStack"].IntValue == 4 && syzygy0.DynamicVars["BonusDamage"].IntValue == 4,
            "Eclipse must enter combat with 1 ThingsSyzygyCoronaPower stack (A0 +4/stack)");
        Assert(eclipse0.Creature.GetPowerAmount<ArtifactPower>() == ThingsEclipseCelestial.InitialArtifact,
            $"1P Eclipse must enter with {ThingsEclipseCelestial.InitialArtifact} Artifact, got {eclipse0.Creature.GetPowerAmount<ArtifactPower>()}");

        // =========================================================================
        // 6) PHASE 3 (TOTAL SOLAR ECLIPSE): 4-Turn Cycle + Hand Melting Warning & Rescue/Exhaust!
        // =========================================================================
        // Eclipse T1: TOTALITY_DESCENT_MOVE (23 dmg + 1 Weak + 1 TidalDrench + 1 Sunstroke + Syzygy 1 -> 2; no-op 1 Vuln removed)
        int drenchBeforeE1 = player0.PlayerCombatState!.DiscardPile.Cards.Count(c => c is ThingsTidalDrenchCard);
        int sunstrokeBeforeE1 = player0.PlayerCombatState!.DiscardPile.Cards.Count(c => c is ThingsSunstrokeCard);
        eclipse0.RollMove(state0.Allies);
        Assert(eclipse0.NextMove.Id == ThingsEclipseCelestial.TotalityDescentMoveId, $"Eclipse T1 expected TOTALITY_DESCENT_MOVE");
        hero0.SetCurrentHpInternal(80);
        int eHpT1 = hero0.CurrentHp;
        await eclipse0.PerformMove();
        Assert(eHpT1 - hero0.CurrentHp == 23, $"Eclipse T1 expected 23 dmg, dealt {eHpT1 - hero0.CurrentHp}");
        Assert(hero0.GetPowerAmount<WeakPower>() >= 1 && hero0.GetPowerAmount<VulnerablePower>() == 0,
            $"Eclipse T1 must apply Weak (no-op Vulnerable removed; got Weak={hero0.GetPowerAmount<WeakPower>()}, Vuln={hero0.GetPowerAmount<VulnerablePower>()})");
        Assert(player0.PlayerCombatState.DiscardPile.Cards.Count(c => c is ThingsTidalDrenchCard) == drenchBeforeE1 + 1
            && player0.PlayerCombatState.DiscardPile.Cards.Count(c => c is ThingsSunstrokeCard) == sunstrokeBeforeE1 + 1,
            "Eclipse T1 must add 1 Tidal Drench + 1 Sunstroke to Discard");
        Assert(syzygy0!.Amount == 2, $"Eclipse T1 must advance Syzygy -> 2, got {syzygy0.Amount}");

        // Test Constant Per-Turn Melting Warning (1 card) & Rescue by Playing!
        foreach (var existing in hand.Cards.ToArray())
            await CardPileCmd.Add(existing, PileType.Discard);
        CardModel mCard1 = state0.CreateCard<StrikeIronclad>(player0);
        CardModel mCard2 = state0.CreateCard<DefendIronclad>(player0);
        CardModel mCard3 = state0.CreateCard<Bash>(player0);
        await CardPileCmd.Add([mCard1, mCard2, mCard3], PileType.Hand);

        await syzygy0.BeforeSideTurnStart(new ThrowingPlayerChoiceContext(), CombatSide.Player, state0.Allies, state0);
        await syzygy0.AfterPlayerTurnStartLate(new ThrowingPlayerChoiceContext(), player0);
        CardModel[] warnedNormal = hand.Cards.Where(c => c.Affliction is ThingsMelting).ToArray();
        Assert(warnedNormal.Length == 1, $"Normal Eclipse turn must warn exactly 1 Hand card as Melting, got {warnedNormal.Length}");

        // Playing the warned card rescues it cleanly -> BeforeFlush melts 0 cards!
        await syzygy0.AfterCardPlayed(new ThrowingPlayerChoiceContext(), MakePlay(warnedNormal[0], player0, eclipse0.Creature));
        Assert(warnedNormal[0].Affliction == null, "Playing a Melting-warned card must rescue it and clear ThingsMelting");
        int blockBeforeFlush0 = eclipse0.Creature.Block;
        await syzygy0.BeforeFlush(new ThrowingPlayerChoiceContext(), player0);
        Assert(eclipse0.Creature.Block == blockBeforeFlush0 && syzygy0.PendingMeltBlock == 0 && syzygy0.Amount == 2,
            "Rescuing all warned cards must result in 0 melts and 0 empowerment");

        // Eclipse T2: CORONAL_MELT_MOVE (24 Block + 1 Str + queues +1 bonus Melt -> 2 cards warned next turn on A0!)
        await syzygy0.BeforeSideTurnStart(new ThrowingPlayerChoiceContext(), CombatSide.Enemy, state0.Allies, state0);
        eclipse0.RollMove(state0.Allies);
        Assert(eclipse0.NextMove.Id == ThingsEclipseCelestial.CoronalMeltMoveId, $"Eclipse T2 expected CORONAL_MELT_MOVE");
        await eclipse0.PerformMove();
        Assert(eclipse0.Creature.Block == 24, $"Eclipse T2 expected 24 Block, got {eclipse0.Creature.Block}");
        Assert(eclipse0.Creature.GetPowerAmount<StrengthPower>() == 1, $"Eclipse T2 expected 1 Strength");
        Assert(syzygy0.PendingBonusMeltCount == 1, $"A0 Eclipse T2 must queue +1 bonus Melt, got {syzygy0.PendingBonusMeltCount}");

        // Next Player Turn: Bonus Melt warns 2 cards -> Player rescues 1, leaves 1 unplayed -> BeforeFlush MELTS & EXHAUSTS it (+1 Syzygy -> 3 & +8 Block!)
        foreach (var existing in hand.Cards.ToArray())
            await CardPileCmd.Add(existing, PileType.Discard);
        CardModel bCard1 = state0.CreateCard<StrikeIronclad>(player0);
        CardModel bCard2 = state0.CreateCard<DefendIronclad>(player0);
        CardModel bCard3 = state0.CreateCard<Bash>(player0);
        CardModel bCard4 = state0.CreateCard<StrikeIronclad>(player0);
        await CardPileCmd.Add([bCard1, bCard2, bCard3, bCard4], PileType.Hand);

        await syzygy0.BeforeSideTurnStart(new ThrowingPlayerChoiceContext(), CombatSide.Player, state0.Allies, state0);
        await syzygy0.AfterPlayerTurnStartLate(new ThrowingPlayerChoiceContext(), player0);
        CardModel[] warnedBonus = hand.Cards.Where(c => c.Affliction is ThingsMelting).ToArray();
        Assert(warnedBonus.Length == 2, $"After CoronalMelt on A0, must warn 2 Hand cards as Melting, got {warnedBonus.Length}");

        // Play warnedBonus[0] to rescue it; leave warnedBonus[1] in Hand to MELT (+1 Syzygy -> 3 & +4 deferred Block persisting across ClearBlock!)
        await syzygy0.AfterCardPlayed(new ThrowingPlayerChoiceContext(), MakePlay(warnedBonus[0], player0, eclipse0.Creature));
        Assert(warnedBonus[0].Affliction == null, "Rescued card must clear ThingsMelting");
        CardModel doomCard = warnedBonus[1];
        int blockBeforeMelt = eclipse0.Creature.Block;
        await syzygy0.BeforeFlush(new ThrowingPlayerChoiceContext(), player0);
        Assert(doomCard.Pile?.Type == PileType.Exhaust && doomCard.Affliction == null,
            $"Unplayed warned card must MELT and Exhaust at turn end (pile={doomCard.Pile?.Type})");
        Assert(syzygy0.Amount == 3, $"Melting 1 card must empower Syzygy 2 -> 3, got {syzygy0.Amount}");
        Assert(eclipse0.Creature.Block == blockBeforeMelt && syzygy0.PendingMeltBlock == 4,
            $"Melting 1 card on A0 must defer +4 Block across ClearBlock (blk={eclipse0.Creature.Block}, pending={syzygy0.PendingMeltBlock})");
        await eclipse0.Creature.AfterTurnStart(CombatSide.Enemy);
        await syzygy0.AfterSideTurnStart(CombatSide.Enemy, [eclipse0.Creature], state0);
        Assert(eclipse0.Creature.Block == 4 && syzygy0.PendingMeltBlock == 0,
            $"AfterSideTurnStart(Enemy) must grant persisted +4 melt Block after ClearBlock (got blk={eclipse0.Creature.Block}, pending={syzygy0.PendingMeltBlock})");

        // Eclipse T3: CORONAL_MAELSTROM_MOVE (A0 16 hits: (2 + 1 Str) x 16 = 3x16 = 48 dmg + 1 Drench + 1 Sunstroke)
        if (hero0.GetPower<VulnerablePower>() is { } evuln) await PowerCmd.Remove(evuln);
        eclipse0.RollMove(state0.Allies);
        Assert(eclipse0.NextMove.Id == ThingsEclipseCelestial.CoronalMaelstromMoveId, $"Eclipse T3 expected CORONAL_MAELSTROM_MOVE");
        Assert(eclipse0.CoronalMaelstromDamage == 2 && eclipse0.CoronalMaelstromHitCount == 16,
            $"A0 CoronalMaelstrom expected base 2x16, got {eclipse0.CoronalMaelstromDamage}x{eclipse0.CoronalMaelstromHitCount}");
        hero0.SetCurrentHpInternal(80);
        int eHpT3 = hero0.CurrentHp;
        await eclipse0.PerformMove();
        Assert(eHpT3 - hero0.CurrentHp == 48, $"Eclipse T3 CoronalMaelstrom expected (2+1)*16=48 dmg, dealt {eHpT3 - hero0.CurrentHp}");

        // Eclipse T4: DIAMOND_RING_MOVE ((10 + 3*4 + 1 Str) x 2 = 23x2 = 46 dmg; resets Syzygy -> 1; loops to CORONAL_MELT_MOVE!)
        eclipse0.RollMove(state0.Allies);
        Assert(eclipse0.NextMove.Id == ThingsEclipseCelestial.DiamondRingMoveId, $"Eclipse T4 expected DIAMOND_RING_MOVE");
        Assert(eclipse0.IsDiamondRingIntentOrActive, "DiamondRing intent must activate Syzygy Corona bonus damage");
        hero0.SetCurrentHpInternal(80);
        int eHpT4 = hero0.CurrentHp;
        await eclipse0.PerformMove();
        Assert(eHpT4 - hero0.CurrentHp == 46, $"Eclipse T4 DiamondRing expected (10+12+1)*2=46 dmg, dealt {eHpT4 - hero0.CurrentHp}");
        Assert(syzygy0.Amount == 1, "DiamondRing must reset Syzygy back to 1");
        eclipse0.RollMove(state0.Allies);
        Assert(eclipse0.NextMove.Id == ThingsEclipseCelestial.CoronalMeltMoveId,
            $"Eclipse T5 must loop cleanly back to CORONAL_MELT_MOVE, got {eclipse0.NextMove.Id}");

        // Permanent Fused Buff: ThingsSolunarCadencePower (dual independent counters: every 2 -> ignite 1, every 3 -> freeze 1; 6th play fires BOTH on distinct cards!)
        var solunar0 = eclipse0.Creature.GetPower<ThingsSolunarCadencePower>()!;
        Assert(solunar0 != null && solunar0.CustomBadgeText == "2/3" && solunar0.DisplayAmount == 2,
            $"Eclipse must spawn with ThingsSolunarCadencePower at badge '2/3', got '{solunar0?.CustomBadgeText}'");
        foreach (var existing in hand.Cards.ToArray())
            await CardPileCmd.Add(existing, PileType.Discard);
        CardModel[] solHand = Enumerable.Range(0, 7).Select(_ => (CardModel)state0.CreateCard<StrikeIronclad>(player0)).ToArray();
        CardModel solMelting = state0.CreateCard<DefendIronclad>(player0);
        await CardPileCmd.Add(solHand.Append(solMelting), PileType.Hand);
        await CardCmd.AfflictAndPreview<ThingsMelting>([solMelting], 1, CardPreviewStyle.None);
        CardModel solPlayCard = state0.CreateCard<StrikeIronclad>(player0);

        // Play 1 -> 1/2 (no trigger), persists across turn boundary
        await solunar0!.AfterCardPlayed(new ThrowingPlayerChoiceContext(), MakePlay(solPlayCard, player0, eclipse0.Creature));
        await Hook.BeforeFlush(state0, player0);
        await solunar0.BeforeSideTurnStart(new ThrowingPlayerChoiceContext(), CombatSide.Player, state0.Allies, state0);
        Assert(solunar0.CustomBadgeText == "1/2" && solHand.All(c => c.Affliction == null),
            $"Solunar play 1 expected badge '1/2' and 0 afflictions, got '{solunar0.CustomBadgeText}'");

        // Play 2 -> 2/1 (ignites 1)
        await solunar0.AfterCardPlayed(new ThrowingPlayerChoiceContext(), MakePlay(solPlayCard, player0, eclipse0.Creature));
        Assert(solunar0.CustomBadgeText == "2/1" && solHand.Count(c => c.Affliction is ThingsAflame { Amount: 3 }) == 1
            && solHand.Count(c => c.Affliction is ThingsFrozen) == 0,
            $"Solunar play 2 expected '2/1' + 1 Aflame, got '{solunar0.CustomBadgeText}'");

        // Play 3 -> 1/3 (freezes 1 distinct card)
        await solunar0.AfterCardPlayed(new ThrowingPlayerChoiceContext(), MakePlay(solPlayCard, player0, eclipse0.Creature));
        Assert(solunar0.CustomBadgeText == "1/3" && solHand.Count(c => c.Affliction is ThingsAflame) == 1
            && solHand.Count(c => c.Affliction is ThingsFrozen { Amount: 2 }) == 1,
            $"Solunar play 3 expected '1/3' + 1 Aflame + 1 Frozen, got '{solunar0.CustomBadgeText}'");

        // Play 4 -> 2/2 (ignites 2nd card)
        await solunar0.AfterCardPlayed(new ThrowingPlayerChoiceContext(), MakePlay(solPlayCard, player0, eclipse0.Creature));
        Assert(solunar0.CustomBadgeText == "2/2" && solHand.Count(c => c.Affliction is ThingsAflame) == 2
            && solHand.Count(c => c.Affliction is ThingsFrozen) == 1,
            $"Solunar play 4 expected '2/2' + 2 Aflame + 1 Frozen, got '{solunar0.CustomBadgeText}'");

        // Play 5 -> 1/1 gold dual-warning (no trigger)
        await solunar0.AfterCardPlayed(new ThrowingPlayerChoiceContext(), MakePlay(solPlayCard, player0, eclipse0.Creature));
        Assert(solunar0.CustomBadgeText == "1/1" && solunar0.AmountLabelColor == MegaCrit.Sts2.Core.Helpers.StsColors.gold,
            $"Solunar play 5 expected '1/1' gold warning, got '{solunar0.CustomBadgeText}'");

        // Play 6 -> 2/3 (BOTH ignite 1 + freeze 1 on two distinct unafflicted cards, leaving ThingsMelting intact!)
        await solunar0.AfterCardPlayed(new ThrowingPlayerChoiceContext(), MakePlay(solPlayCard, player0, eclipse0.Creature));
        Assert(solunar0.CustomBadgeText == "2/3"
            && solHand.Count(c => c.Affliction is ThingsAflame) == 3
            && solHand.Count(c => c.Affliction is ThingsFrozen) == 2
            && solMelting.Affliction is ThingsMelting,
            $"Solunar play 6 expected '2/3' + 3 Aflame + 2 Frozen + preserved Melting, got '{solunar0.CustomBadgeText}' (A={solHand.Count(c => c.Affliction is ThingsAflame)}, F={solHand.Count(c => c.Affliction is ThingsFrozen)})");
        CardCmd.ClearAffliction(solMelting);

        // Regression (F2 f4a0cd2d): Vanilla Enthralled curse ("cannot play other cards while in Hand")
        // must NEVER be afflicted by ThingsFrozen from any source (batch LunarFrost, direct FreezeCardNowAsync,
        // cadence helper, FrostBindPower, or CardCmd.Afflict), and defensive ShouldPlay must never lock it out.
        foreach (var existing in hand.Cards.ToArray())
            await CardPileCmd.Add(existing, PileType.Discard);
        CardModel enthralled = state0.CreateCard<Enthralled>(player0);
        CardModel enthralledBuddyStrike = state0.CreateCard<StrikeIronclad>(player0);
        CardModel bonusDefend1 = state0.CreateCard<DefendIronclad>(player0);
        CardModel bonusDefend2 = state0.CreateCard<DefendIronclad>(player0);
        CardModel bonusDefend3 = state0.CreateCard<DefendIronclad>(player0);
        await CardPileCmd.Add([enthralled, enthralledBuddyStrike, bonusDefend1, bonusDefend2, bonusDefend3], PileType.Hand);
        AfflictionModel frozenModel = ModelDb.Affliction<ThingsFrozen>();
        Assert(!frozenModel.CanAfflict(enthralled), "ThingsFrozen.CanAfflict must reject Enthralled to prevent permanent play lockout");
        bool directEnthralledFreeze = await ThingsLunarFrostPower.FreezeCardNowAsync(
            new ThrowingPlayerChoiceContext(), hero0, enthralled, null, 2);
        Assert(!directEnthralledFreeze && enthralled.Affliction == null,
            "FreezeCardNowAsync must refuse to freeze Enthralled");

        // Even when Hand contains [Enthralled, 1 likely-playable card] (anti-softlock fallback),
        // firing Solunar cadence's 3-play freeze trigger must NEVER freeze Enthralled (and spares the lone playable card).
        foreach (var existing in hand.Cards.ToArray())
            await CardPileCmd.Add(existing, PileType.Discard);
        await CardPileCmd.Add([enthralled, enthralledBuddyStrike], PileType.Hand);
        for (int p = 0; p < 3; p++)
            await solunar0.AfterCardPlayed(new ThrowingPlayerChoiceContext(), MakePlay(solPlayCard, player0, eclipse0.Creature));
        Assert(enthralled.Affliction is not ThingsFrozen && enthralledBuddyStrike.Affliction is not ThingsFrozen,
            $"Cadence freeze with [Enthralled, loneStrike] must skip Enthralled and spare the lone playable card (enthralled={enthralled.Affliction?.GetType().Name}, strike={enthralledBuddyStrike.Affliction?.GetType().Name})");
        if (enthralled.Affliction != null) CardCmd.ClearAffliction(enthralled);
        if (enthralledBuddyStrike.Affliction != null) CardCmd.ClearAffliction(enthralledBuddyStrike);

        // Batch LunarFrostPower with [Enthralled + 4 playables] must freeze only non-Enthralled cards.
        await CardPileCmd.Add([bonusDefend1, bonusDefend2, bonusDefend3], PileType.Hand);
        await ThingsLunarFrostPower.ApplyOrQueueAsync(
            new ThrowingPlayerChoiceContext(), hero0, eclipse0.Creature, 2);
        var lunarFrostReg = hero0.GetPower<ThingsLunarFrostPower>();
        Assert(lunarFrostReg != null, "Queued ThingsLunarFrostPower for Enthralled regression");
        await lunarFrostReg!.AfterPlayerTurnStartLate(new ThrowingPlayerChoiceContext(), player0);
        Assert(enthralled.Affliction == null,
            "ThingsLunarFrostPower batch freeze must never afflict Enthralled");
        Assert(lunarFrostReg.ShouldPlay(enthralled, AutoPlayType.None),
            "ThingsLunarFrostPower.ShouldPlay must never block Enthralled");

        // FrostBindPower (Moon Totem) with ONLY Enthralled in Hand must freeze 0 cards and stay playable.
        foreach (var existing in hand.Cards.ToArray())
            await CardPileCmd.Add(existing, PileType.Discard);
        await CardPileCmd.Add([enthralled], PileType.Hand);
        await ThingsFrostBindPower.ApplyOrQueueAsync(
            new ThrowingPlayerChoiceContext(), hero0, eclipse0.Creature, 2, 2);
        var frostBindReg = hero0.GetPower<ThingsFrostBindPower>();
        Assert(frostBindReg != null, "Queued ThingsFrostBindPower for Enthralled regression");
        await frostBindReg!.AfterPlayerTurnStartLate(new ThrowingPlayerChoiceContext(), player0);
        Assert(enthralled.Affliction == null, "ThingsFrostBindPower must never afflict Enthralled");
        Assert(frostBindReg.ShouldPlay(enthralled, AutoPlayType.None),
            "ThingsFrostBindPower.ShouldPlay must never block Enthralled");

        // Legacy-save defense: even if an older save already carries ThingsFrozen on Enthralled,
        // ThingsFrozen.ShouldPlay / ThingsLunarFrostPower.ShouldPlay / ThingsFrostBindPower.ShouldPlay must never lock it out.
        var forcedFrozen = (ThingsFrozen)frozenModel.ToMutable();
        typeof(AfflictionModel).GetProperty("Card", BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic)!
            .SetValue(forcedFrozen, enthralled);
        typeof(AfflictionModel).GetProperty("Amount", BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic)!
            .SetValue(forcedFrozen, 2);
        typeof(CardModel).GetProperty("Affliction", BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic)!
            .SetValue(enthralled, forcedFrozen);
        Assert(forcedFrozen.ShouldPlay(enthralled, AutoPlayType.None)
            && lunarFrostReg.ShouldPlay(enthralled, AutoPlayType.None)
            && frostBindReg.ShouldPlay(enthralled, AutoPlayType.None),
            "Legacy-save ThingsFrozen on Enthralled must not block playing Enthralled");
        typeof(CardModel).GetProperty("Affliction", BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic)!
            .SetValue(enthralled, null);

        // Defeating Eclipse cleanly completes the 3-Phase Boss combat AND clears both LunarFrost & SolarScorch!
        await CreatureCmd.Damage(new ThrowingPlayerChoiceContext(), eclipse0.Creature, 9999m, ValueProp.Unblockable | ValueProp.Unpowered, null, null);
        Assert(eclipse0.Creature.IsDead && state0.HittableEnemies.Count == 0, "Defeating Eclipse must leave 0 hittable enemies");
        Assert(!hero0.HasPower<ThingsLunarFrostPower>() && !hero0.HasPower<ThingsSolarScorchPower>(),
            "Defeating Eclipse must clean up both player LunarFrost and SolarScorch afflictions");
        Assert(!state0.Enemies.Any(e => e.Powers.Any(p => p.ShouldStopCombatFromEnding())),
            "No power may hold combat open once Phase-3 Total Solar Eclipse is defeated");

        // =========================================================================
        // 7) High-Ascension (A9) + 4P Multiplayer + Dread Dominion Sanity (ALL 3 Phases!)
        // =========================================================================
        var (state9, moon9) = SunAndMoonScenario(playerCount: 4, ascension: 9, seed: "sunmoon-a9-4p-3phase");
        await moon9.BeforeCombatStart();
        Assert(moon9.Creature.MaxHp >= 238 * 4, $"A9 4P Moon HP expected >= {238 * 4}, got {moon9.Creature.MaxHp}");
        Assert(moon9.FrostMoonStrength == 1, $"A9 Moon FrostMoonStrength must stay fixed at 1, got {moon9.FrostMoonStrength}");
        Assert(moon9.LunarPullDamage == 24 && moon9.FrostMoonBlock == 22 && moon9.WaningEbbDamage == 28 && moon9.WaningEbbBlock == 18 && moon9.BloodMoonBaseDamage == 10,
            $"A9 Moon stats mismatch: Pull={moon9.LunarPullDamage}, FrostBlk={moon9.FrostMoonBlock}, WaningDmg={moon9.WaningEbbDamage}, WaningBlk={moon9.WaningEbbBlock}, BloodBase={moon9.BloodMoonBaseDamage}");
        var tide9 = moon9.Creature.GetPower<ThingsLunarTidePower>()!;
        Assert(tide9 != null && tide9.ActiveDamagePerTideStack == 4 && tide9.CurrentBonusDamage == 4
            && tide9.DynamicVars["DamagePerStack"].IntValue == 4 && tide9.DynamicVars["BonusDamage"].IntValue == 4
            && ModelDb.Power<ThingsLunarTidePower>().DynamicVars["DamagePerStack"].IntValue == 3,
            $"A9 Moon LunarTide M1 mismatch: active={tide9?.ActiveDamagePerTideStack}, perStack={tide9?.DynamicVars["DamagePerStack"].IntValue}, bonus={tide9?.DynamicVars["BonusDamage"].IntValue}");

        int expectedMpArtifact = ThingsMoonCelestial.InitialArtifact + 4 - 1;
        Assert(moon9.Creature.GetPowerAmount<ArtifactPower>() == expectedMpArtifact,
            $"A9 4P Moon must start with {expectedMpArtifact} Artifact (3 + 4 - 1), got {moon9.Creature.GetPowerAmount<ArtifactPower>()}");

#if STS2_V113_1
        // Verify reworked Dread Dominion grants exact +1 Artifact on top of Moon's starting Artifact + 8 Move Block (MP-scaled) + 0 Strength!
        Assert(ThingsSunAndMoonDominion.EntryBlockAmount == 8,
            $"ThingsSunAndMoonDominion.EntryBlockAmount expected 8, got {ThingsSunAndMoonDominion.EntryBlockAmount}");
        ((RunState)state9.RunState).SetDominion(ModelDb.Dominion<ThingsSunAndMoonDominion>());
        var dominion = (ThingsSunAndMoonDominion)state9.RunState.Dominion!;
        var afterEnemiesMethod = typeof(ThingsSunAndMoonDominion).GetMethod("AfterEnemiesEnteredCombat", BindingFlags.Instance | BindingFlags.NonPublic)!;
        int moonArtBeforeDominion = moon9.Creature.GetPowerAmount<ArtifactPower>();
        await (Task)afterEnemiesMethod.Invoke(dominion, [new[] { moon9.Creature }])!;
        Assert(moon9.Creature.GetPowerAmount<ArtifactPower>() == moonArtBeforeDominion + 1 &&
               moon9.Creature.Block >= ThingsSunAndMoonDominion.EntryBlockAmount * 4 &&
               moon9.Creature.Block <= 48 &&
               moon9.Creature.GetPowerAmount<StrengthPower>() == 0,
            $"Reworked Dread Dominion must grant exact +1 Artifact ({moonArtBeforeDominion + 1}) + 4P-scaled 8 Move Block (32..48) + 0 Str (got Art={moon9.Creature.GetPowerAmount<ArtifactPower>()}, Blk={moon9.Creature.Block}, Str={moon9.Creature.GetPowerAmount<StrengthPower>()})");
#endif

        // Transition Moon -> Sun -> Eclipse on A9 4P (both now 2-beat: immediate on death -> next enemy turn spawns!)
        await CreatureCmd.Damage(new ThrowingPlayerChoiceContext(), moon9.Creature, 99999m, ValueProp.Unblockable | ValueProp.Unpowered, null, null);
        Assert(moon9.IsInDawnIntermission && !moon9.IsMoonSetPending && state9.HittableEnemies.Count == 0
            && moon9.NextMove.Id == ThingsMoonCelestial.DawnRestMoveId,
            "A9 4P lethal hit on Moon must immediately sink Moon and queue DAWN_REST_MOVE");
        // Verify enemy-turn-death safety: an intervening BeforeSideTurnStart(Player) preserves intermission & DAWN_REST_MOVE
        await moon9.BeforeSideTurnStart(new ThrowingPlayerChoiceContext(), CombatSide.Player, state9.Allies, state9);
        moon9.RollMove(state9.Allies);
        Assert(moon9.IsInDawnIntermission && !moon9.HasSpawnedSun && moon9.NextMove.Id == ThingsMoonCelestial.DawnRestMoveId,
            "A9 4P RollMove during Dawn intermission must stay locked on DAWN_REST_MOVE");
        await moon9.PerformMove(); // DAWN_REST_MOVE -> Sun (single enemy turn!)
        var sun9 = (ThingsSunCelestial)state9.Enemies[0].Monster!;
        Assert(sun9.Creature.GetPowerAmount<ArtifactPower>() == ThingsSunCelestial.InitialArtifact + 4 - 1,
            $"A9 4P Sun must start with {ThingsSunCelestial.InitialArtifact + 4 - 1} Artifact, got {sun9.Creature.GetPowerAmount<ArtifactPower>()}");
        Assert(sun9.Creature.MaxHp >= 270 * 4, $"A9 4P Sun HP expected >= {270 * 4}, got {sun9.Creature.MaxHp}");
        Assert(sun9.SolarRayDamage == 26 && sun9.SolarProminenceHitCount == 7 && sun9.ScorchingHaloBlock == 30 && sun9.SolarDuskDamage == 31 && sun9.SolarDuskBlock == 24 && sun9.ZenithBlazeBaseDamage == 9,
            $"A9 Sun stats mismatch: Ray={sun9.SolarRayDamage}, PromHits={sun9.SolarProminenceHitCount}, HaloBlk={sun9.ScorchingHaloBlock}, DuskDmg={sun9.SolarDuskDamage}, DuskBlk={sun9.SolarDuskBlock}, ZenithBase={sun9.ZenithBlazeBaseDamage}");
        var corona9 = sun9.Creature.GetPower<ThingsSolarCoronaPower>()!;
        Assert(corona9 != null && corona9.ActiveDamagePerCoronaStack == 5 && corona9.CurrentBonusDamage == 5
            && corona9.DynamicVars["DamagePerStack"].IntValue == 5 && corona9.DynamicVars["BonusDamage"].IntValue == 5
            && ModelDb.Power<ThingsSolarCoronaPower>().DynamicVars["DamagePerStack"].IntValue == 4,
            $"A9 Sun SolarCorona M1 mismatch: active={corona9?.ActiveDamagePerCoronaStack}, perStack={corona9?.DynamicVars["DamagePerStack"].IntValue}, bonus={corona9?.DynamicVars["BonusDamage"].IntValue}");

        await CreatureCmd.Damage(new ThrowingPlayerChoiceContext(), sun9.Creature, 99999m, ValueProp.Unblockable | ValueProp.Unpowered, null, null);
        await sun9.PerformMove(); // ECLIPSE_CONVERGENCE_MOVE -> Eclipse
        Assert(state9.Enemies.Count == 1 && state9.Enemies[0].Monster is ThingsEclipseCelestial, "A9 4P Eclipse must spawn cleanly");
        var eclipse9 = (ThingsEclipseCelestial)state9.Enemies[0].Monster!;
        Assert(eclipse9.Creature.GetPowerAmount<ArtifactPower>() == ThingsEclipseCelestial.InitialArtifact + 4 - 1,
            $"A9 4P Eclipse must start with {ThingsEclipseCelestial.InitialArtifact + 4 - 1} Artifact, got {eclipse9.Creature.GetPowerAmount<ArtifactPower>()}");
        Assert(eclipse9.Creature.MaxHp >= 302 * 4, $"A9 4P Eclipse HP expected >= {302 * 4}, got {eclipse9.Creature.MaxHp}");
        Assert(eclipse9.TotalityDescentDamage == 27 && eclipse9.CoronalMeltStrength == 1 && eclipse9.CoronalMeltBlock == 28 && eclipse9.DiamondRingBaseDamage == 11,
            $"A9 Eclipse stats mismatch: Totality={eclipse9.TotalityDescentDamage}, MeltStr={eclipse9.CoronalMeltStrength}, MeltBlk={eclipse9.CoronalMeltBlock}, DiamondBase={eclipse9.DiamondRingBaseDamage}");
        Assert(moon9.TidalSurgeDamage == 2 && moon9.TidalSurgeHitCount == 13,
            $"A9 Moon TidalSurge expected 2x13, got {moon9.TidalSurgeDamage}x{moon9.TidalSurgeHitCount}");
        Assert(eclipse9.CoronalMeltBonusCards == 2, $"A9 CoronalMeltBonusCards expected 2 (total 3 warned), got {eclipse9.CoronalMeltBonusCards}");
        Assert(eclipse9.CoronalMaelstromDamage == 2 && eclipse9.CoronalMaelstromHitCount == 17,
            $"A9 Eclipse CoronalMaelstrom expected base 2x17, got {eclipse9.CoronalMaelstromDamage}x{eclipse9.CoronalMaelstromHitCount}");

        // Verify shared-turn multiplayer Melting warning gives ALL 4 players the bonus count!
        var syz9 = eclipse9.Creature.GetPower<ThingsSyzygyCoronaPower>()!;
        Assert(syz9.ActiveDamagePerCoronaStack == 5 && syz9.CurrentBonusDamage == 5
            && syz9.DynamicVars["DamagePerStack"].IntValue == 5 && syz9.DynamicVars["BonusDamage"].IntValue == 5
            && ModelDb.Power<ThingsSyzygyCoronaPower>().DynamicVars["DamagePerStack"].IntValue == 4,
            $"A9 Eclipse SyzygyCorona M1 mismatch: active={syz9.ActiveDamagePerCoronaStack}, perStack={syz9.DynamicVars["DamagePerStack"].IntValue}, bonus={syz9.DynamicVars["BonusDamage"].IntValue}");
        syz9.QueueBonusMelt(eclipse9.CoronalMeltBonusCards);
        await syz9.BeforeSideTurnStart(new ThrowingPlayerChoiceContext(), CombatSide.Player, state9.Allies, state9);
        foreach (Player mp in state9.Players)
        {
            var mpHand = mp.PlayerCombatState!.Hand;
            foreach (var c in mpHand.Cards.ToArray()) await CardPileCmd.Add(c, PileType.Discard);
            for (int k = 0; k < 4; k++) await CardPileCmd.Add(state9.CreateCard<StrikeIronclad>(mp), PileType.Hand);
            await syz9.AfterPlayerTurnStartLate(new ThrowingPlayerChoiceContext(), mp);
            int warned = mpHand.Cards.Count(c => c.Affliction is ThingsMelting);
            Assert(warned == 3, $"A9 4P player must receive all 3 Melting warnings, got {warned}");
        }

        // Verify 4P melting caps Syzygy gain at +1/round (1 -> 2, no instant lock to 3!) and defers 12 * 6 = 72 Block across ClearBlock!
        Assert(syz9.MeltEmpowerBlock == 6, $"A9 MeltEmpowerBlock expected 6, got {syz9.MeltEmpowerBlock}");
        foreach (Player mp in state9.Players)
            await syz9.BeforeFlush(new ThrowingPlayerChoiceContext(), mp);
        Assert(syz9.Amount == 2 && syz9.CurrentBonusDamage == 10 && syz9.DynamicVars["BonusDamage"].IntValue == 10,
            $"A9 4P melting 12 cards in 1 round must cap Syzygy gain at +1 (1 -> 2, +10 bonus dmg), got amt={syz9.Amount}, bonus={syz9.CurrentBonusDamage}, var={syz9.DynamicVars["BonusDamage"].IntValue}");
        Assert(syz9.PendingMeltBlock == 12 * 6, $"A9 4P melting 12 cards expected 72 pending Block, got {syz9.PendingMeltBlock}");
        await eclipse9.Creature.AfterTurnStart(CombatSide.Enemy);
        await syz9.AfterSideTurnStart(CombatSide.Enemy, [eclipse9.Creature], state9);
        Assert(eclipse9.Creature.Block == 72 && syz9.PendingMeltBlock == 0,
            $"A9 4P AfterSideTurnStart(Enemy) expected 72 persisted Block after ClearBlock, got blk={eclipse9.Creature.Block}, pending={syz9.PendingMeltBlock}");

        // Verify 4P independent per-player counters on ThingsSolunarCadencePower (each player only afflicts their OWN hand!)
        var solunar9 = eclipse9.Creature.GetPower<ThingsSolunarCadencePower>()!;
        Assert(solunar9 != null, "A9 4P Eclipse must spawn with ThingsSolunarCadencePower");
        foreach (Player mp in state9.Players)
        {
            var mpHand = mp.PlayerCombatState!.Hand;
            foreach (var c in mpHand.Cards.ToArray()) await CardPileCmd.Add(c, PileType.Discard);
            for (int k = 0; k < 5; k++) await CardPileCmd.Add(state9.CreateCard<StrikeIronclad>(mp), PileType.Hand);
        }
        Player p0 = state9.Players[0], p1 = state9.Players[1], p2 = state9.Players[2], p3 = state9.Players[3];
        await solunar9!.AfterCardPlayed(new ThrowingPlayerChoiceContext(), MakePlay(state9.CreateCard<StrikeIronclad>(p0), p0, eclipse9.Creature));
        for (int k = 0; k < 2; k++)
            await solunar9.AfterCardPlayed(new ThrowingPlayerChoiceContext(), MakePlay(state9.CreateCard<StrikeIronclad>(p1), p1, eclipse9.Creature));
        for (int k = 0; k < 3; k++)
            await solunar9.AfterCardPlayed(new ThrowingPlayerChoiceContext(), MakePlay(state9.CreateCard<StrikeIronclad>(p2), p2, eclipse9.Creature));

        Assert(solunar9.GetIgniteRemaining(p0) == 1 && solunar9.GetFreezeRemaining(p0) == 2
            && p0.PlayerCombatState!.Hand.Cards.All(c => c.Affliction == null),
            "4P Player 0 (1 play) must be at 1/2 with 0 afflicted cards");
        Assert(solunar9.GetIgniteRemaining(p1) == 2 && solunar9.GetFreezeRemaining(p1) == 1
            && p1.PlayerCombatState!.Hand.Cards.Count(c => c.Affliction is ThingsAflame) == 1
            && p1.PlayerCombatState.Hand.Cards.Count(c => c.Affliction is ThingsFrozen) == 0,
            "4P Player 1 (2 plays) must be at 2/1 with exactly 1 Aflame in own hand");
        Assert(solunar9.GetIgniteRemaining(p2) == 1 && solunar9.GetFreezeRemaining(p2) == 3
            && p2.PlayerCombatState!.Hand.Cards.Count(c => c.Affliction is ThingsAflame) == 1
            && p2.PlayerCombatState.Hand.Cards.Count(c => c.Affliction is ThingsFrozen) == 1,
            "4P Player 2 (3 plays) must be at 1/3 with 1 Aflame + 1 Frozen in own hand");
        Assert(solunar9.GetIgniteRemaining(p3) == 2 && solunar9.GetFreezeRemaining(p3) == 3
            && p3.PlayerCombatState!.Hand.Cards.All(c => c.Affliction == null),
            "4P Player 3 (0 plays) must stay untouched at 2/3");

        // 8) Verify Bestiary move filtering hides internal transition states
        var showBestiary = typeof(MonsterModel).GetMethod("ShouldShowMoveInBestiary", BindingFlags.Instance | BindingFlags.NonPublic)!;
        Assert(!(bool)showBestiary.Invoke(moon9, [ThingsMoonCelestial.MoonSetMoveId])!
            && !(bool)showBestiary.Invoke(moon9, [ThingsMoonCelestial.DawnRestMoveId])!,
            "Moon Bestiary must hide MOON_SET_MOVE and DAWN_REST_MOVE");
        Assert(!(bool)showBestiary.Invoke(sun9, [ThingsSunCelestial.EclipseConvergenceMoveId])!,
            "Sun Bestiary must hide ECLIPSE_CONVERGENCE_MOVE");

        // 9) Verify Museum Archive Exhibition Banner localization keys in BOTH zhs & eng
        string zhsMoonCode = new LocString("monsters", "THINGS_MOON_CELESTIAL.bannerCode").GetFormattedText();
        string zhsMoonTitle = new LocString("monsters", "THINGS_MOON_CELESTIAL.bannerTitle").GetFormattedText();
        string zhsSunCode = new LocString("monsters", "THINGS_SUN_CELESTIAL.bannerCode").GetFormattedText();
        string zhsSunTitle = new LocString("monsters", "THINGS_SUN_CELESTIAL.bannerTitle").GetFormattedText();
        string zhsEclCode = new LocString("monsters", "THINGS_ECLIPSE_CELESTIAL.bannerCode").GetFormattedText();
        string zhsEclTitle = new LocString("monsters", "THINGS_ECLIPSE_CELESTIAL.bannerTitle").GetFormattedText();
        Assert(zhsMoonCode == "#A0003" && zhsMoonTitle.Contains("月", StringComparison.Ordinal),
            $"zhs Moon banner loc mismatch: code='{zhsMoonCode}', title='{zhsMoonTitle}'");
        Assert(zhsSunCode == "#A0002" && zhsSunTitle.Contains("日", StringComparison.Ordinal),
            $"zhs Sun banner loc mismatch: code='{zhsSunCode}', title='{zhsSunTitle}'");
        Assert(zhsEclCode == "#A????" && zhsEclTitle.Contains("明", StringComparison.Ordinal) && !zhsEclTitle.Contains("\u66C0", StringComparison.Ordinal),
            $"zhs Eclipse banner loc mismatch (must contain '明'): code='{zhsEclCode}', title='{zhsEclTitle}'");

        LocManager.Instance.SetLanguage("eng");
        string engMoonCode = new LocString("monsters", "THINGS_MOON_CELESTIAL.bannerCode").GetFormattedText();
        string engMoonTitle = new LocString("monsters", "THINGS_MOON_CELESTIAL.bannerTitle").GetFormattedText();
        string engSunCode = new LocString("monsters", "THINGS_SUN_CELESTIAL.bannerCode").GetFormattedText();
        string engSunTitle = new LocString("monsters", "THINGS_SUN_CELESTIAL.bannerTitle").GetFormattedText();
        string engEclCode = new LocString("monsters", "THINGS_ECLIPSE_CELESTIAL.bannerCode").GetFormattedText();
        string engEclTitle = new LocString("monsters", "THINGS_ECLIPSE_CELESTIAL.bannerTitle").GetFormattedText();
        Assert(engMoonCode == "#A0003" && engMoonTitle.Contains("Moon", StringComparison.Ordinal),
            $"eng Moon banner loc mismatch: code='{engMoonCode}', title='{engMoonTitle}'");
        Assert(engSunCode == "#A0002" && engSunTitle.Contains("Sun", StringComparison.Ordinal),
            $"eng Sun banner loc mismatch: code='{engSunCode}', title='{engSunTitle}'");
        Assert(engEclCode == "#A????" && engEclTitle.Contains("Solunar", StringComparison.Ordinal),
            $"eng Eclipse banner loc mismatch (must contain 'Solunar'): code='{engEclCode}', title='{engEclTitle}'");
        LocManager.Instance.SetLanguage("zhs");

        // Regression for F2 4495d0e2: NMeltingCardOverlay transient Reparent() (StartCardPlay),
        // deferred ReloadOverlay() unwrap, same-frame re-affliction, synchronous EnsureUnwrapped (pool return),
        // plus NSunAndMoonCelestialVfx DrawPrimitive at large screen coords, and F2 455895aa hanging scale & DrawPrimitive.
        {
            var hostVp = new SubViewport
            {
                Size = new Vector2I(1600, 1080),
                Disable3D = true,
                RenderTargetUpdateMode = SubViewport.UpdateMode.Always,
            };
            var handLayer = new Control { Name = "HandLayer" };
            var playLayer = new Control { Name = "PlayLayer" };
            var holder = new Control { Name = "MockCardHolder" };
            hostVp.AddChild(handLayer);
            hostVp.AddChild(playLayer);
            handLayer.AddChild(holder);
            AddChild(hostVp);

            if (Godot.FileAccess.FileExists("res://src/Core/Nodes/Cards/NCard.cs"))
            {
                var cardScene = GD.Load<PackedScene>("res://scenes/cards/card.tscn");
                var pMelt = state9.Players[0];
                var meltCard = state9.CreateCard<StrikeIronclad>(pMelt);
                await CardCmd.Afflict<ThingsMelting>(meltCard, 1m);
                var nCard = cardScene.Instantiate<NCard>();
            // Capture every scene-unique descendant under NCard.Body BEFORE wrapping (regression for
            // multiplayer StateDivergence when mods like Sparxie call NCard.GetNode("%EnergyIcon") / "%EnergyLabel").
            var uniqueBodyNodes = new List<(string Name, Node Node)>();
            void CollectUnique(Node cur)
            {
                if (cur.Owner == nCard && cur.UniqueNameInOwner)
                    uniqueBodyNodes.Add((cur.Name.ToString(), cur));
                for (int ci = 0; ci < cur.GetChildCount(); ci++)
                    CollectUnique(cur.GetChild(ci));
            }
            CollectUnique(nCard.GetNode("CardContainer"));
            Assert(uniqueBodyNodes.Any(u => u.Name == "EnergyIcon") && uniqueBodyNodes.Any(u => u.Name == "EnergyLabel"),
                "Expected vanilla card.tscn to define scene-unique %EnergyIcon and %EnergyLabel under CardContainer");
            void AssertAllUniqueNamesResolvable(string stage)
            {
                foreach (var (uName, uNode) in uniqueBodyNodes)
                {
                    Node? resolved = nCard.GetNodeOrNull($"%{uName}");
                    Assert(ReferenceEquals(resolved, uNode),
                        $"NCard unique node %{uName} broken at stage '{stage}' (owner={uNode.Owner?.Name}, unique={uNode.UniqueNameInOwner})");
                }
            }
            AssertAllUniqueNamesResolvable("before-add");
            nCard.Model = meltCard;
            holder.AddChild(nCard);
            for (int i = 0; i < 3; i++) await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
            nCard.UpdateVisuals(PileType.Hand, CardPreviewMode.Normal);
            for (int i = 0; i < 4; i++) await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);

            NMeltingCardOverlay? ov = null;
            if (nCard.OverlayContainer != null)
            {
                for (int i = 0; i < nCard.OverlayContainer.GetChildCount(); i++)
                {
                    if (nCard.OverlayContainer.GetChild(i) is NMeltingCardOverlay found)
                    {
                        ov = found;
                        break;
                    }
                }
            }
            if (ov == null)
            {
                ov = GD.Load<PackedScene>(ModelDb.Affliction<ThingsMelting>().OverlayPath).Instantiate<NMeltingCardOverlay>();
                (nCard.OverlayContainer ?? (Node)nCard).AddChild(ov);
            }
            ov.AttachBurnViewport();
            for (int i = 0; i < 2; i++) await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
            Assert(ov.IsBurnViewportAttached, "Melting overlay must attach SubViewport host before Reparent test");
            AssertAllUniqueNamesResolvable("wrapped-in-subviewport");

            // Exact NPlayerHand.StartCardPlay -> holder.Reparent(this) & ReturnHolderToHand sequence
            holder.Reparent(playLayer);
            for (int i = 0; i < 3; i++) await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
            Assert(GodotObject.IsInstanceValid(nCard.Body) && !nCard.Body.IsQueuedForDeletion(),
                "NCard.Body must survive synchronous holder.Reparent without being freed");
            Assert(GodotObject.IsInstanceValid(nCard.CardHighlight) && !nCard.CardHighlight.IsQueuedForDeletion(),
                "NCard.CardHighlight must remain alive after holder.Reparent");
            Assert(ov.IsBurnViewportAttached,
                "Transient Reparent must keep NMeltingCardOverlay burn viewport attached");
            AssertAllUniqueNamesResolvable("after-reparent-to-play");
            nCard.CardHighlight.AnimFlash();
            nCard.UpdateVisuals(PileType.Hand, CardPreviewMode.Normal);

            holder.Reparent(handLayer);
            for (int i = 0; i < 2; i++) await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
            Assert(ov.IsBurnViewportAttached && GodotObject.IsInstanceValid(nCard.Body),
                "Returning holder to hand must keep NCard.Body and burn viewport intact");
            AssertAllUniqueNamesResolvable("after-return-to-hand");

            // True removal via ClearAffliction + ReloadOverlay -> cleanly unwraps on deferred frame
            MethodInfo reloadOverlay = typeof(NCard).GetMethod("ReloadOverlay", BindingFlags.Instance | BindingFlags.NonPublic)!;
            CardCmd.ClearAffliction(meltCard);
            reloadOverlay.Invoke(nCard, null);
            for (int i = 0; i < 3; i++) await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
            Assert(GodotObject.IsInstanceValid(nCard.Body) && nCard.Body.GetParent() == nCard,
                "Clearing ThingsMelting + ReloadOverlay must restore NCard.Body directly under NCard");
            Assert(nCard.GetNodeOrNull<Node>("MeltingBurnViewportHost") == null &&
                   nCard.GetNodeOrNull<Node>("MeltingBurnParticlesHost") == null,
                "Stale burn hosts must be freed after ReloadOverlay unwrap");
            AssertAllUniqueNamesResolvable("after-reload-overlay-unwrap");
            nCard.CardHighlight.AnimFlash();
            nCard.UpdateVisuals(PileType.Hand, CardPreviewMode.Normal);

            // Same-frame clear + re-afflict must not let stale deferred unwrap strip new overlay
            await CardCmd.Afflict<ThingsMelting>(meltCard, 1m);
            reloadOverlay.Invoke(nCard, null);
            for (int i = 0; i < 3; i++) await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
            CardCmd.ClearAffliction(meltCard);
            reloadOverlay.Invoke(nCard, null);
            await CardCmd.Afflict<ThingsMelting>(meltCard, 1m);
            reloadOverlay.Invoke(nCard, null);
            for (int i = 0; i < 4; i++) await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
            Assert(GodotObject.IsInstanceValid(nCard.Body) && GodotObject.IsInstanceValid(nCard.CardHighlight),
                "Same-frame clear + re-afflict must leave NCard.Body & CardHighlight intact");
            AssertAllUniqueNamesResolvable("after-same-frame-reafflict");

            // Synchronous pool unwrap (CardPoolCleanupGuard -> EnsureUnwrapped)
            MethodInfo ensureUnwrapped = typeof(NMeltingCardOverlay).GetMethod(
                "EnsureUnwrapped", BindingFlags.Static | BindingFlags.NonPublic)!;
            ensureUnwrapped.Invoke(null, [nCard, null]);
            Assert(nCard.Body.GetParent() == nCard,
                "EnsureUnwrapped must restore NCard.Body synchronously for NodePool reuse");
            AssertAllUniqueNamesResolvable("after-ensure-unwrapped-pool-reuse");

            // Regression for F2 #64302603 / #82928353:
            // 1. EnsureUnwrappedOnAfflictionCleared synchronously restores NCard.Body when ClearAffliction fires.
            // 2. RestoreCardBodyStatic must NOT call RemoveChild(body) while a live NCardExhaustQuickVfx child
            //    sits inside CardVfxContainer (prevents NCardExhaustQuickVfx._ExitTree from prematurely calling
            //    NCard.QueueFreeSafely and double-freeing NCard back into NodePool<NCard>).
            await CardCmd.Afflict<ThingsMelting>(meltCard, 1m);
            reloadOverlay.Invoke(nCard, null);
            for (int i = 0; i < 3; i++) await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
            Assert(nCard.Body.GetParent() != nCard,
                "Expected NCard.Body wrapped inside SubViewport before ExhaustQuickVfx guard check");
            if (nCard.CardVfxContainer is { } cardVfxContainer && nCard.Body.IsAncestorOf(cardVfxContainer))
            {
                var dummyExhaustVfx = new MegaCrit.Sts2.Core.Nodes.Vfx.Cards.NCardExhaustQuickVfx();
                FieldInfo cardField = typeof(MegaCrit.Sts2.Core.Nodes.Vfx.Cards.NCardExhaustQuickVfx)
                    .GetField("_cardNode", BindingFlags.Instance | BindingFlags.NonPublic)!;
                cardField.SetValue(dummyExhaustVfx, nCard);
                cardVfxContainer.AddChild(dummyExhaustVfx);
                ensureUnwrapped.Invoke(null, [nCard, null]);
                Assert(!nCard.IsQueuedForDeletion() && GodotObject.IsInstanceValid(nCard),
                    "EnsureUnwrapped must NOT prematurely free NCard while NCardExhaustQuickVfx is active");
                Assert(nCard.Body.GetParent() != nCard,
                    "NCard.Body must stay in place until NCardExhaustQuickVfx detaches");
                FieldInfo finishField = typeof(MegaCrit.Sts2.Core.Nodes.Vfx.Cards.NCardExhaustQuickVfx)
                    .GetField("_isFinishing", BindingFlags.Instance | BindingFlags.NonPublic)!;
                finishField.SetValue(dummyExhaustVfx, true);
                cardVfxContainer.RemoveChild(dummyExhaustVfx);
                dummyExhaustVfx.QueueFree();
            }
            ensureUnwrapped.Invoke(null, [nCard, null]);
            Assert(nCard.Body.GetParent() == nCard && !nCard.IsQueuedForDeletion(),
                "EnsureUnwrapped must restore NCard.Body once NCardExhaustQuickVfx finishes");
            CardCmd.ClearAffliction(meltCard);
            reloadOverlay.Invoke(nCard, null);
            for (int i = 0; i < 2; i++) await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
            AssertAllUniqueNamesResolvable("after-exhaust-quick-vfx-guard");
            }

            // Large-coordinate FrostWind glint sweep (formerly triggered float32 shoelace triangulation errors)
            var vfxHost = new Control { Size = new Vector2(1600, 1080) };
            hostVp.AddChild(vfxHost);
            float[] sweepProgress = [0.58f, 0.595f, 0.61f, 0.625f, 0.955f, 0.975f, 0.992f];
            foreach (float prog in sweepProgress)
            {
                NSunAndMoonCelestialVfx.SpawnFrostWindDeterministic(vfxHost, new Vector2(960f, 320f), new Vector2(960f, 950f), prog, 0);
                NSunAndMoonCelestialVfx.SpawnFrostWindDeterministic(vfxHost, new Vector2(960f, 320f), new Vector2(1500f, 980f), prog, 1);
            }
            for (int i = 0; i < 2; i++) await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);

            // F2 455895aa: Hanging monsters CanChangeScale==false + non-compounding NHangingCreatureVisuals._Process
            Assert(!ModelDb.Monster<ThingsBloodwingMoth>().CanChangeScale &&
                   !ModelDb.Monster<ThingsHangingWorm>().CanChangeScale &&
                   !ModelDb.Monster<ThingsHangingCocoon>().CanChangeScale,
                "Branch-hanging monsters must report CanChangeScale == false");
            var mothVisuals = new NHangingCreatureVisuals
            {
                BaseSpineScale = new Vector2(0.32f, 0.32f),
                DefaultHangHeight = 466f,
                BestiaryCenterOffsetY = 270f,
            };
            var mothBody = new Node2D { Name = "Visuals", UniqueNameInOwner = true, Position = new Vector2(0f, -466f), Scale = new Vector2(0.32f, 0.32f) };
            var mothBounds = new Control { Name = "Bounds", UniqueNameInOwner = true, OffsetLeft = -145f, OffsetTop = -466f, OffsetRight = 145f, OffsetBottom = -106f };
            var mothCenter = new Marker2D { Name = "CenterPos", UniqueNameInOwner = true, Position = new Vector2(0f, -290f) };
            var mothIntent = new Marker2D { Name = "IntentPos", UniqueNameInOwner = true, Position = new Vector2(0f, -514f) };
            var mothOrb = new Marker2D { Name = "OrbPos", UniqueNameInOwner = true, Position = new Vector2(0f, -436f) };
            var mothTalk = new Marker2D { Name = "TalkPos", UniqueNameInOwner = true, Position = new Vector2(-150f, -310f) };
            mothVisuals.AddChild(mothBody);
            mothVisuals.AddChild(mothBounds);
            mothVisuals.AddChild(mothCenter);
            mothVisuals.AddChild(mothIntent);
            mothVisuals.AddChild(mothOrb);
            mothVisuals.AddChild(mothTalk);
            mothBody.Owner = mothVisuals;
            mothBounds.Owner = mothVisuals;
            mothCenter.Owner = mothVisuals;
            mothIntent.Owner = mothVisuals;
            mothOrb.Owner = mothVisuals;
            mothTalk.Owner = mothVisuals;
            hostVp.AddChild(mothVisuals);
            for (int i = 0; i < 2; i++) await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
            for (int step = 0; step < 12; step++)
            {
                mothVisuals.Scale = new Vector2(1.079527f, 1.079527f);
                mothVisuals._Process(1.0 / 60.0);
            }
            float maxExpectedBodyScale = mothVisuals.BaseSpineScale.X * 1.15f;
            Assert(mothVisuals.Body != null && mothVisuals.Body.Scale.X <= maxExpectedBodyScale,
                $"NHangingCreatureVisuals must never compound Scale exponentially (got {mothVisuals.Body?.Scale.X:F4}, max {maxExpectedBodyScale:F4})");

            // Large-coordinate NHangingRangedAttackVfx DrawSafeTriangle via DrawPrimitive (0 triangulation error)
            var hangVfx = new NHangingRangedAttackVfx();
            hostVp.AddChild(hangVfx);
            MethodInfo drawTri = typeof(NHangingRangedAttackVfx).GetMethod("DrawSafeTriangle", BindingFlags.Instance | BindingFlags.NonPublic)!;
            hangVfx.Draw += () => drawTri.Invoke(hangVfx, [
                new Vector2(1_000_000f, 1_000_000f),
                new Vector2(1_000_018f, 1_000_003f),
                new Vector2(1_000_004f, 1_000_014f),
                Colors.White,
            ]);
            hangVfx.QueueRedraw();
            for (int i = 0; i < 2; i++) await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);

            hostVp.QueueFree();
            for (int i = 0; i < 2; i++) await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
        }

        // =========================================================================
        // 10) Regression for F2 e9c7d118: External mod (e.g. HextechRunes) healing/reviving
        //     dormant Moon, Sun, or teetering Pillar above 0 HP must NOT leave an invisible,
        //     unhittable zombie enemy in CombatState.Enemies that softlocks Phase 3 victory.
        // =========================================================================
        {
            var (healState, healMoon) = SunAndMoonScenario(playerCount: 4, ascension: 0, seed: "sunmoon-f2-e9c7d118-heal");
            await healMoon.BeforeCombatStart();
            healMoon.RollMove(healState.Allies);

            // Phase 1 Moon -> lethal hit -> Dawn intermission
            var healMoonCycle = healMoon.Creature.GetPower<ThingsCelestialCyclePower>()!;
            await CreatureCmd.Damage(new ThrowingPlayerChoiceContext(), healMoon.Creature, 99999m, ValueProp.Unblockable | ValueProp.Unpowered, null, null);
            Assert(healMoon.Creature.CurrentHp == 0 && healMoon.IsInDawnIntermission && healMoonCycle.IsTransitioning,
                "e9c7d118: Moon must enter Dawn intermission on lethal hit");

            // Simulate external mod healing dormant Moon to 225 HP (IsDead becomes false!)
            await CreatureCmd.Heal(healMoon.Creature, 225m, playAnim: false);
            Assert(healMoon.Creature.CurrentHp == 225 && !healMoon.Creature.IsDead && !healMoon.Creature.IsHittable,
                $"e9c7d118: Healed dormant Moon must stay unhittable at 225 HP (hp={healMoon.Creature.CurrentHp}, dead={healMoon.Creature.IsDead}, hittable={healMoon.Creature.IsHittable})");
            Assert(healMoon.NextMove.Id == ThingsMoonCelestial.DawnRestMoveId,
                $"e9c7d118: Healed dormant Moon must stay queued on DAWN_REST_MOVE, got {healMoon.NextMove.Id}");

            // Enemy turn runs DAWN_REST_MOVE -> Sun spawns AND healed Moon is completely removed from CombatState!
            await healMoon.PerformMove();
            Assert(healMoon.HasSpawnedSun && healMoonCycle.TransitionComplete && !healMoonCycle.ShouldStopCombatFromEnding(),
                "e9c7d118: DAWN_REST_MOVE must complete transition even when Moon was healed above 0 HP");
            Assert(!healState.ContainsCreature(healMoon.Creature) &&
                   healMoon.Creature.CombatState == null &&
                   healMoon.Creature.Powers.Count == 0 &&
                   healState.Enemies.All(e => e.Monster is not ThingsMoonCelestial),
                $"e9c7d118: Healed Moon must be completely removed from CombatState.Enemies (contains={healState.ContainsCreature(healMoon.Creature)}, enemies={healState.Enemies.Count}, powers={healMoon.Creature.Powers.Count})");
            Assert(healState.Enemies.Count == 1 && healState.Enemies[0].Monster is ThingsSunCelestial,
                $"e9c7d118: Exactly 1 enemy (ThingsSunCelestial) must remain after Dawn, got {healState.Enemies.Count}");

            // Phase 2 Sun -> lethal hit -> Syzygy intermission -> heal Sun to 250 HP -> Enemy turn
            var healSun = (ThingsSunCelestial)healState.Enemies[0].Monster!;
            var healSunCycle = healSun.Creature.GetPower<ThingsCelestialCyclePower>()!;
            await CreatureCmd.Damage(new ThrowingPlayerChoiceContext(), healSun.Creature, 99999m, ValueProp.Unblockable | ValueProp.Unpowered, null, null);
            Assert(healSun.Creature.CurrentHp == 0 && healSun.IsEclipsePending && healSunCycle.IsTransitioning,
                "e9c7d118: Sun must enter EclipsePending intermission on lethal hit");

            await CreatureCmd.Heal(healSun.Creature, 250m, playAnim: false);
            Assert(healSun.Creature.CurrentHp == 250 && !healSun.Creature.IsDead && !healSun.Creature.IsHittable,
                $"e9c7d118: Healed dormant Sun must stay unhittable at 250 HP (hp={healSun.Creature.CurrentHp}, dead={healSun.Creature.IsDead}, hittable={healSun.Creature.IsHittable})");
            Assert(healSun.NextMove.Id == ThingsSunCelestial.EclipseConvergenceMoveId,
                $"e9c7d118: Healed dormant Sun must stay queued on ECLIPSE_CONVERGENCE_MOVE, got {healSun.NextMove.Id}");

            await healSun.PerformMove();
            Assert(healSun.HasSpawnedEclipse && healSunCycle.TransitionComplete && !healSunCycle.ShouldStopCombatFromEnding(),
                "e9c7d118: ECLIPSE_CONVERGENCE_MOVE must complete transition even when Sun was healed above 0 HP");
            Assert(!healState.ContainsCreature(healSun.Creature) &&
                   healSun.Creature.CombatState == null &&
                   healSun.Creature.Powers.Count == 0 &&
                   healState.Enemies.All(e => e.Monster is not ThingsSunCelestial),
                $"e9c7d118: Healed Sun must be completely removed from CombatState.Enemies (contains={healState.ContainsCreature(healSun.Creature)}, enemies={healState.Enemies.Count}, powers={healSun.Creature.Powers.Count})");
            Assert(healState.Enemies.Count == 1 && healState.Enemies[0].Monster is ThingsEclipseCelestial,
                $"e9c7d118: Exactly 1 enemy (ThingsEclipseCelestial) must remain after convergence, got {healState.Enemies.Count}");

            // Phase 3 Eclipse -> kill -> combat MUST end cleanly (IsEnding == true, all enemies dead)!
            var healEclipse = (ThingsEclipseCelestial)healState.Enemies[0].Monster!;
            await CreatureCmd.Damage(new ThrowingPlayerChoiceContext(), healEclipse.Creature, 99999m, ValueProp.Unblockable | ValueProp.Unpowered, null, null);
            Assert(healEclipse.Creature.IsDead && healState.Enemies.All(e => e.IsDead),
                $"e9c7d118: All enemies in CombatState must be dead after Eclipse falls (enemies={healState.Enemies.Count})");
            Assert(CombatManager.Instance.IsEnding,
                "e9c7d118: CombatManager.Instance.IsEnding must be true once Phase 3 Eclipse dies");

            // Same unconditional removal guarantee for ThingsCrumblingPillar healed while teetering
            var healPillar = (ThingsCrumblingPillar)ModelDb.Monster<ThingsCrumblingPillar>().ToMutable();
            Creature healPillarCreature = healState.CreateCreature(healPillar, CombatSide.Enemy, null);
            healState.AddCreature(healPillarCreature);
            await healPillar.AfterAddedToRoom();
            healPillar.SetUpForCombat();
            healPillar.RollMove(healState.Allies);
            await CreatureCmd.Damage(new ThrowingPlayerChoiceContext(), healPillarCreature, 99999m, ValueProp.Unblockable | ValueProp.Unpowered, null, null);
            Assert(healPillar.IsTeetering && healPillarCreature.IsDead,
                "e9c7d118: Standalone Pillar must enter teetering state on lethal hit");
            await CreatureCmd.Heal(healPillarCreature, 30m, playAnim: false);
            Assert(healPillarCreature.CurrentHp == 30 && !healPillarCreature.IsDead && !healPillarCreature.IsHittable,
                $"e9c7d118: Healed teetering Pillar must stay unhittable at 30 HP (hp={healPillarCreature.CurrentHp}, hittable={healPillarCreature.IsHittable})");
            await healPillar.PerformMove();
            Assert(healPillar.HasCollapsed &&
                   !healState.ContainsCreature(healPillarCreature) &&
                   healPillarCreature.CombatState == null &&
                   healPillarCreature.Powers.Count == 0,
                $"e9c7d118: Healed teetering Pillar must be removed from CombatState after CollapseCrushMove (contains={healState.ContainsCreature(healPillarCreature)}, powers={healPillarCreature.Powers.Count})");
            Assert(CombatManager.Instance.IsEnding,
                "e9c7d118: CombatManager.Instance.IsEnding must remain true after healed Pillar collapses");
        }

        // =========================================================================
        // 11) Regression for F2 949745dd: Premature UpdateTrack() / old NCombatRoom._ExitTree()
        //     during CombatManager.IsStarting == true && IsInProgress == false (while Moon's
        //     AfterAddedToRoom WaitLiveAsync(1.55f) suspends StartCombatInternal) must preserve
        //     StartAfterCombatSetup & PendingTrack until combat enters IsInProgress == true.
        // =========================================================================
        {
            Type playPatchType = ImplementationAssembly.GetType("STS2_Things.Audio.CustomMusicPlayPatch")!;
            Type updatePatchType = ImplementationAssembly.GetType("STS2_Things.Audio.CustomMusicStartAfterCombatSetupPatch")!;
            Type roomCleanupPatchType = ImplementationAssembly.GetType("STS2_Things.Audio.CombatRoomAudioCleanupPatch")!;
            string sunAndMoonTheme = (string)playPatchType.GetField("SunAndMoonTheme", BindingFlags.Static | BindingFlags.NonPublic)!.GetValue(null)!;
            PropertyInfo startAfterProp = playPatchType.GetProperty("StartAfterCombatSetup", BindingFlags.Static | BindingFlags.NonPublic)!;
            PropertyInfo pendingTrackProp = playPatchType.GetProperty("PendingTrack", BindingFlags.Static | BindingFlags.NonPublic)!;
            MethodInfo isPendingActiveMethod = playPatchType.GetMethod("IsPendingForActiveCombat", BindingFlags.Static | BindingFlags.NonPublic)!;
            MethodInfo isPendingStartingOrActiveMethod = playPatchType.GetMethod("IsPendingForStartingOrActiveCombat", BindingFlags.Static | BindingFlags.NonPublic)!;
            MethodInfo stopModMusicImmediateMethod = playPatchType.GetMethod("StopModMusicImmediate", BindingFlags.Static | BindingFlags.NonPublic)!;
            MethodInfo playPrefixMethod = playPatchType.GetMethod("Prefix", BindingFlags.Static | BindingFlags.NonPublic)!;
            MethodInfo updatePrefixMethod = updatePatchType.GetMethod("Prefix", BindingFlags.Static | BindingFlags.NonPublic)!;
            MethodInfo updatePostfixMethod = updatePatchType.GetMethod("Postfix", BindingFlags.Static | BindingFlags.NonPublic)!;
            MethodInfo roomCleanupPostfixMethod = roomCleanupPatchType.GetMethod("Postfix", BindingFlags.Static | BindingFlags.NonPublic)!;
            FieldInfo customBgmField = typeof(ThingsModConfig).GetField("_customBgmEnabled", BindingFlags.Static | BindingFlags.NonPublic)!;
            FieldInfo turnStateField = typeof(CombatManager).GetField("_turnState", BindingFlags.NonPublic | BindingFlags.Instance)!;

            bool prevCustomBgmEnabled = (bool)customBgmField.GetValue(null)!;
            var musicController = new NRunMusicController();
            try
            {
                customBgmField.SetValue(null, true);
                Assert(ModMusicPolicy.Enabled, "949745dd: ModMusicPolicy.Enabled must be true for custom BGM race regression");
                stopModMusicImmediateMethod.Invoke(null, [true, false]);

                var (bgmStateA, _) = SunAndMoonScenario(playerCount: 1, ascension: 0, seed: "sunmoon-f2-949745dd-bgm-a");
                object turnStateA = turnStateField.GetValue(CombatManager.Instance)!;
                PropertyInfo isInProgressProp = turnStateA.GetType().GetProperty("IsInProgress")!;
                PropertyInfo isStartingProp = turnStateA.GetType().GetProperty("IsStarting")!;

                // Window 1: CombatManager.StartCombatInternal called PlayCustomMusic(SunAndMoonTheme),
                // then suspended inside ThingsMoonCelestial.AfterAddedToRoom() -> IsStarting=true, IsInProgress=false.
                isInProgressProp.SetValue(turnStateA, false);
                isStartingProp.SetValue(turnStateA, true);
                Assert(CombatManager.Instance.IsStarting && !CombatManager.Instance.IsInProgress,
                    "949745dd: Expected synthetic combat in IsStarting=true, IsInProgress=false window");

                bool runOriginal = (bool)playPrefixMethod.Invoke(null, [musicController, sunAndMoonTheme])!;
                Assert(!runOriginal, "949745dd: CustomMusicPlayPatch.Prefix must intercept SunAndMoonTheme");
                Assert((bool)startAfterProp.GetValue(null)! &&
                       string.Equals((string?)pendingTrackProp.GetValue(null), sunAndMoonTheme, StringComparison.Ordinal),
                    "949745dd: PlayCustomMusic must arm StartAfterCombatSetup & PendingTrack");
                Assert(!(bool)isPendingActiveMethod.Invoke(null, null)! &&
                       (bool)isPendingStartingOrActiveMethod.Invoke(null, null)!,
                    "949745dd: During IsStarting window, IsPendingForActiveCombat=false and IsPendingForStartingOrActiveCombat=true");

                // Premature RunManager.EnterRoomInternal -> NRunMusicController.UpdateTrack() MUST NOT wipe pending track!
                updatePrefixMethod.Invoke(null, [musicController]);
                updatePostfixMethod.Invoke(null, [musicController]);
                Assert((bool)startAfterProp.GetValue(null)! &&
                       string.Equals((string?)pendingTrackProp.GetValue(null), sunAndMoonTheme, StringComparison.Ordinal),
                    "949745dd: Premature UpdateTrack() while IsStarting=true must preserve StartAfterCombatSetup & PendingTrack");

                // Deferred previous NCombatRoom._ExitTree() while IsStarting=true MUST NOT wipe pending track!
                roomCleanupPostfixMethod.Invoke(null, null);
                Assert((bool)startAfterProp.GetValue(null)! &&
                       string.Equals((string?)pendingTrackProp.GetValue(null), sunAndMoonTheme, StringComparison.Ordinal),
                    "949745dd: Old NCombatRoom._ExitTree() while IsStarting=true must preserve StartAfterCombatSetup & PendingTrack");

                // Window 2: StartCombatInternal finishes Moon setup -> sets IsInProgress=true, IsStarting=false -> UpdateTrack()!
                isInProgressProp.SetValue(turnStateA, true);
                isStartingProp.SetValue(turnStateA, false);
                Assert(CombatManager.Instance.IsInProgress && !CombatManager.Instance.IsStarting &&
                       (bool)isPendingActiveMethod.Invoke(null, null)!,
                    "949745dd: Once IsInProgress=true, IsPendingForActiveCombat must become true");

                updatePrefixMethod.Invoke(null, [musicController]);
                updatePostfixMethod.Invoke(null, [musicController]);
                Assert(!(bool)startAfterProp.GetValue(null)! && pendingTrackProp.GetValue(null) == null,
                    "949745dd: Post-setup UpdateTrack() with IsInProgress=true must consume pending SunAndMoonTheme");

                // Window 3: Ended combat (IsStarting=false, IsInProgress=false) MUST still clear stale pending state!
                isInProgressProp.SetValue(turnStateA, false);
                isStartingProp.SetValue(turnStateA, true);
                playPrefixMethod.Invoke(null, [musicController, sunAndMoonTheme]);
                isStartingProp.SetValue(turnStateA, false);
                updatePostfixMethod.Invoke(null, [musicController]);
                Assert(!(bool)startAfterProp.GetValue(null)! && pendingTrackProp.GetValue(null) == null,
                    "949745dd: UpdateTrack() with IsStarting=false & IsInProgress=false must clear stale StartAfterCombatSetup");

                // Window 4: Stale pending state from an older CombatState MUST be cleared when a different combat starts!
                isInProgressProp.SetValue(turnStateA, false);
                isStartingProp.SetValue(turnStateA, true);
                playPrefixMethod.Invoke(null, [musicController, sunAndMoonTheme]);
                var (bgmStateB, _) = SunAndMoonScenario(playerCount: 1, ascension: 0, seed: "sunmoon-f2-949745dd-bgm-b");
                Assert(!ReferenceEquals(bgmStateA, bgmStateB), "Expected distinct CombatState instances");
                object turnStateB = turnStateField.GetValue(CombatManager.Instance)!;
                isInProgressProp.SetValue(turnStateB, false);
                isStartingProp.SetValue(turnStateB, true);
                Assert(!(bool)isPendingStartingOrActiveMethod.Invoke(null, null)!,
                    "949745dd: Pending state bound to old CombatState must NOT match a different starting CombatState");
                updatePostfixMethod.Invoke(null, [musicController]);
                Assert(!(bool)startAfterProp.GetValue(null)! && pendingTrackProp.GetValue(null) == null,
                    "949745dd: Mismatched CombatState must clear stale StartAfterCombatSetup");
            }
            finally
            {
                stopModMusicImmediateMethod.Invoke(null, [true, false]);
                customBgmField.SetValue(null, prevCustomBgmEnabled);
                musicController.Free();
            }
        }

        DeactivateSyntheticCombat();
        GD.Print("SunAndMoon 3-Phase action regression: PASS (Moon 220 -> Dawn -> Sun 250 -> 2-Beat Eclipse Convergence -> Eclipse 280 + TidalDrench/Sunstroke Afflict + Melting Warning/Rescue/Exhaust + Dread Dominion + TokenCardPool + 4P + Banner Loc + F2 e9c7d118 Heal-During-Transition + F2 949745dd BGM-IsStarting Race OK)");
    }

    private async Task RenderSunAndMoonPreview()
    {
        string root = Path.GetFullPath(Path.Combine(ProjectSettings.GlobalizePath("res://"), "../.."));
        string output = SunAndMoonOutput(root, "preview");
        Directory.CreateDirectory(output);

        SaveManager.Instance.InitSettingsDataForTest();
        SaveManager.Instance.SettingsSave.Language = "zhs";
        LocManager.Initialize();
        LocManager.Instance.SetLanguage("zhs");
        SaveManager.Instance.InitPrefsDataForTest();
        var ext = GDExtensionManager.LoadExtension(Path.Combine(root, "addons/spine/spine_godot_extension.gdextension"));
        Assert(ext is GDExtensionManager.LoadStatus.Ok or GDExtensionManager.LoadStatus.AlreadyLoaded, "Spine unavailable");

        var (state, moon) = SunAndMoonScenario(playerCount: 4, ascension: 0, seed: "sunmoon-phase3-preview");
        await moon.BeforeCombatStart();
        moon.RollMove(state.Allies);

        var sunModel = (ThingsSunCelestial)ModelDb.Monster<ThingsSunCelestial>().ToMutable();
        sunModel.MarkRiseAlreadyTriggered();
        Creature sunCreature = state.CreateCreature(sunModel, CombatSide.Enemy, ThingsSunAndMoonBossEncounter.SunBossSlot);
        await PowerCmd.Apply<ThingsSolarCoronaPower>(new ThrowingPlayerChoiceContext(), sunCreature, 2m, sunCreature, null);

        var eclipseModel = (ThingsEclipseCelestial)ModelDb.Monster<ThingsEclipseCelestial>().ToMutable();
        eclipseModel.MarkConvergenceAlreadyTriggered();
        Creature eclipseCreature = state.CreateCreature(eclipseModel, CombatSide.Enemy, ThingsSunAndMoonBossEncounter.EclipseBossSlot);
        await PowerCmd.Apply<ThingsSyzygyCoronaPower>(new ThrowingPlayerChoiceContext(), eclipseCreature, 2m, eclipseCreature, null);

        // Pre-afflict the 2 stage showcase cards BEFORE adding NCreature nodes to the tree
        // so CombatStateTracker.NotifyCombatStateChanged has no backend subscribers during Afflict!
        var stageCardL = state.CreateCard<Bash>(state.Players[0]);
        var stageCardR = state.CreateCard<DefendIronclad>(state.Players[0]);
        await CardCmd.Afflict<ThingsMelting>(stageCardL, 1m);
        await CardCmd.Afflict<ThingsMelting>(stageCardR, 1m);

        var view = new SubViewport
        {
            Size = new Vector2I(1920, 1080),
            Disable3D = true,
            RenderTargetUpdateMode = SubViewport.UpdateMode.Always,
        };
        AddChild(view);
        GetTree().Root.Size = view.Size;

        var world = new Control { Size = view.Size };
        view.AddChild(world);

        var bgAssets = new BackgroundAssets("things_sun_and_moon_boss_encounter", new Rng(902UL));
        var bgNode = NCombatBackground.Create(bgAssets);
        bgNode.Position = new Vector2(960f, 540f);
        world.AddChild(bgNode);

        var allyContainer = new Control { Name = "AllyContainer", Position = new Vector2(960f, 540f) };
        world.AddChild(allyContainer);
        var heroNodes = new List<NCreature>();
        foreach (var p in state.Players)
        {
            var hero = GD.Load<PackedScene>("res://scenes/combat/creature.tscn").Instantiate<NCreature>();
            typeof(NCreature).GetProperty(nameof(NCreature.Entity))!.SetValue(hero, p.Creature);
            typeof(NCreature).GetProperty(nameof(NCreature.Visuals))!.SetValue(hero, p.Character.CreateVisuals());
            allyContainer.AddChild(hero);
            heroNodes.Add(hero);
        }
        NCombatRoom.PositionPlayersAndPets(heroNodes, state.Encounter!.GetCameraScaling(), state.Encounter.FullyCenterPlayers);
        MonumentalBossPartyLayoutPatch.ApplyMonumentalPartyFormation(heroNodes, isTower: false);

        var enemyContainer = new Control { Name = "EnemyContainer" };
        world.AddChild(enemyContainer);

        NCreature MountProxy(Creature entity, string scenePath, bool visible)
        {
            var node = GD.Load<PackedScene>("res://scenes/combat/creature.tscn").Instantiate<NCreature>();
            typeof(NCreature).GetProperty(nameof(NCreature.Entity))!.SetValue(node, entity);
            var vis = GD.Load<PackedScene>(scenePath).Instantiate<NCreatureVisuals>();
            typeof(NCreature).GetProperty(nameof(NCreature.Visuals))!.SetValue(node, vis);
            node.Position = new Vector2(960f, 356f);
            node.Visible = visible;
            enemyContainer.AddChild(node);
            return node;
        }

        var moonNode = MountProxy(moon.Creature, "res://scenes/creature_visuals/things_moon_celestial.tscn", visible: false);
        var sunNode = MountProxy(sunCreature, "res://scenes/creature_visuals/things_sun_celestial.tscn", visible: true);
        var eclipseNode = MountProxy(eclipseCreature, "res://scenes/creature_visuals/things_eclipse_celestial.tscn", visible: false);

        await ToSignal(GetTree().CreateTimer(0.22), SceneTreeTimer.SignalName.Timeout);
        var rig = NSunAndMoonBossBackground.Current;
        Assert(rig != null, "NSunAndMoonBossBackground.Current must be active in preview");
        rig!.SyncChamberTransform();

        async Task CapturePngAsync(string path)
        {
            await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
            await ToSignal(RenderingServer.Singleton, RenderingServer.SignalName.FramePostDraw);
            using Image img = view.GetTexture().GetImage();
            Assert(img.SavePng(path) == Error.Ok, $"Save PNG: {path}");
        }

        // Verify live Phase 1 -> Phase 2 immediate Moonset, early-End-Turn horizon finish, and seamless Dawn -> SunRise!
        rig.BeginMoonRise(0.30f);
        await ToSignal(GetTree().CreateTimer(0.42), SceneTreeTimer.SignalName.Timeout);
        Assert(rig.MoonRiseProgress >= 0.95f, $"BeginMoonRise must reach full height, got {rig.MoonRiseProgress:F3}");
        rig.BeginMoonSetToDawn(1.95f);
        Assert(rig.CurrentPhase == NSunAndMoonBossBackground.CelestialPhase.MoonSetting,
            $"BeginMoonSetToDawn must enter MoonSetting, got {rig.CurrentPhase}");
        await ToSignal(GetTree().CreateTimer(0.22), SceneTreeTimer.SignalName.Timeout);
        float midMoonRise = rig.MoonRiseProgress;
        Assert(midMoonRise > 0.10f && midMoonRise < 0.96f,
            $"Immediate Moonset must descend smoothly mid-turn, got {midMoonRise:F3}");
        float accelWait = rig.AccelerateMoonSetToHorizon(0.32f);
        Assert(accelWait > 0.15f && accelWait <= 0.33f,
            $"AccelerateMoonSetToHorizon must clamp remaining sink to <= 0.32s, got {accelWait:F3}");
        await ToSignal(GetTree().CreateTimer(accelWait + 0.12), SceneTreeTimer.SignalName.Timeout);
        Assert(rig.MoonRiseProgress <= 0.005f && rig.CurrentPhase == NSunAndMoonBossBackground.CelestialPhase.DawnRest,
            $"Moon must smoothly finish below horizon into DawnRest (rise={rig.MoonRiseProgress:F3}, phase={rig.CurrentPhase})");
        float dawnBeforeRise = rig.DawnProgress;
        Assert(dawnBeforeRise >= 0.65f, $"Dawn glow should warm smoothly during Moonset, got {dawnBeforeRise:F3}");

        // Verify live Phase 3 Eclipse, Maelstrom & Time-Dilation kinematics state machine
        rig.BeginSunRise(0.4f);
        Assert(MathF.Abs(rig.DawnProgress - dawnBeforeRise) < 0.03f,
            $"BeginSunRise must preserve continuous DawnProgress without snap (before={dawnBeforeRise:F3}, after={rig.DawnProgress:F3})");
        rig.SetDynamicSpeedTarget(1.18f, rate: 20f);
        for (int i = 0; i < 6; i++) await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
        float sunSpeed = rig.DynamicSpeedScale;

        rig.BeginEclipseWarning(1.2f);
        Assert(rig.CurrentPhase == NSunAndMoonBossBackground.CelestialPhase.SunDying, "BeginEclipseWarning must enter SunDying");
        await ToSignal(GetTree().CreateTimer(0.28), SceneTreeTimer.SignalName.Timeout);
        float warnSpeed = rig.DynamicSpeedScale;
        Assert(warnSpeed < sunSpeed - 0.08f, $"SunDying must decelerate train speed (sun={sunSpeed:F3}, warn={warnSpeed:F3})");

        rig.BeginEclipseConvergence(3.6f);
        Assert(rig.CurrentPhase == NSunAndMoonBossBackground.CelestialPhase.EclipseConverging, "BeginEclipseConvergence must enter EclipseConverging");
        await ToSignal(GetTree().CreateTimer(0.22), SceneTreeTimer.SignalName.Timeout);
        float convSpeed = rig.DynamicSpeedScale;
        Assert(convSpeed < 0.72f, $"EclipseConverging must slow train toward near time-stop, got {convSpeed:F3}");

        rig.BeginEclipseMaelstrom(0.75f);
        rig.PulseEclipseMaelstromHit(0, 16);
        Assert(rig.CurrentTidalStage == NSunAndMoonBossBackground.TidalSurgeStage.HoldFlood
            && rig.CurrentSolarFlareStage == NSunAndMoonBossBackground.SolarFlareStage.HoldFlare,
            "Coronal Maelstrom must drive BOTH TidalWave and SolarFlare simultaneously!");
        rig.BeginEclipseMaelstromEnd(1.4f);

        // Verify Moon & Eclipse hurt recoil: random off-center knock + multi-hit clamp + damped spring return to origin!
        rig.PlayMoonHurt(1.0f);
        Vector2 moonKick = rig.CurrentMoonHurtOffset;
        float moonKickLen = moonKick.Length();
        Assert(moonKickLen > 0.006f && moonKickLen <= 0.032f,
            $"PlayMoonHurt must knock Moon off-center immediately, got {moonKick} (len={moonKickLen:F4})");
        rig.PlayEclipseHurt(1.1f);
        Vector2 eclKick1 = rig.CurrentMoonHurtOffset;
        float eclDeltaLen = (eclKick1 - moonKick).Length();
        Assert(float.IsFinite(eclKick1.X) && float.IsFinite(eclKick1.Y) && eclDeltaLen > 0.008f && eclKick1.Length() <= 0.040f,
            $"PlayEclipseHurt must knock Moon off-center & stay clamped, got {eclKick1} (deltaLen={eclDeltaLen:F4})");
        await ToSignal(GetTree().CreateTimer(0.08), SceneTreeTimer.SignalName.Timeout);
        rig.PlayEclipseHurt(1.25f);
        Assert(rig.CurrentMoonHurtOffset.Length() <= 0.042f,
            $"Rapid multi-hit PlayEclipseHurt must remain safely clamped, got {rig.CurrentMoonHurtOffset}");
        await ToSignal(GetTree().CreateTimer(0.95), SceneTreeTimer.SignalName.Timeout);
        Assert(rig.CurrentMoonHurtOffset.Length() < 0.002f,
            $"Moon hurt recoil must spring smoothly back to alignment, residual={rig.CurrentMoonHurtOffset.Length():F4}");

        // Verify player party rigidly tracks BOTH heavy impact tremor & rail-joint carriage micro-sway (< 0.05px slip!)
        var carriageRoot = rig.GetNode<Control>("CarriageMotionRoot");
        rig.SetDeterministicVisualState(timeSec: 1.15f, travelOffset: 0.45f, cinematicZoom: 1.0f, cameraShake: 0.0f);
        Vector2 heroBase = heroNodes[0].GlobalPosition;
        Vector2 carriageBase = carriageRoot.GlobalPosition;
        rig.SetDeterministicVisualState(timeSec: 1.15f, travelOffset: 0.45f, cinematicZoom: 1.0f, cameraShake: 1.0f);
        Vector2 heroShakeDelta = heroNodes[0].GlobalPosition - heroBase;
        Vector2 carriageShakeDelta = carriageRoot.GlobalPosition - carriageBase;
        Assert(carriageShakeDelta.Length() > 3.0f && heroShakeDelta.DistanceTo(carriageShakeDelta) < 0.05f,
            $"Players must shake pixel-locked with CarriageMotionRoot! heroDelta={heroShakeDelta}, carriageDelta={carriageShakeDelta}");
        // Rail-joint click impulse (jointPhase = travel * 1.42 -> 0.12)
        rig.SetDeterministicVisualState(timeSec: 1.15f, travelOffset: 0.12f / 1.42f, cinematicZoom: 1.0f, cameraShake: 0.0f);
        Vector2 heroBumpDelta = heroNodes[0].GlobalPosition - heroBase;
        Vector2 carriageBumpDelta = carriageRoot.GlobalPosition - carriageBase;
        Assert(carriageBumpDelta.Y > 0.8f && MathF.Abs(heroBumpDelta.Y - carriageBumpDelta.Y) < 0.05f,
            $"Players must follow rail-joint bounce! heroBump={heroBumpDelta}, carriageBump={carriageBumpDelta}");
        rig.SetDeterministicVisualState(timeSec: 1.15f, travelOffset: 0.45f, cinematicZoom: 1.0f, cameraShake: 0.0f);
        Assert(heroNodes[0].GlobalPosition.DistanceTo(heroBase) < 0.05f,
            $"Players must restore base position when shake/sway settles (drift={heroNodes[0].GlobalPosition.DistanceTo(heroBase):F4}px)");

        // =========================================================================
        // 1) SHOWCASE STILLS (Moon Atmospheric Tidal Surge + 7 Eclipse Stills + 4 S/A Cinema Stills!)
        // =========================================================================
        // Still 0: Phase 1 Moon 【潮汐涌动】 — Proves cartoon wave cutout is 100% gone (pure optical ocean surge & mist!)
        moonNode.Visible = true; sunNode.Visible = false; eclipseNode.Visible = false;
        rig.SetDeterministicVisualState(timeSec: 1.5f, travelOffset: 0.18f, moonRise: 1.0f, moonSpin: 0.16f, luminance: 1.18f, tideLevel: 0.72f, tideFloodLevel: 1.0f, tideRecede: 0.0f, tideHitPulse: 0.75f, tideFlowTime: 1.35f, deckWetness: 0.85f, dawnProgress: 0.0f, sunDaylightMix: 0.0f, sunRise: 0.0f, flareLevel: 0.0f, flareRecede: 0.0f, deckHeat: 0.0f, eclipseMix: 0.0f, eclipseWarning: 0.0f, eclipseConvergence: 0.0f, diamondRingPulse: 0.0f, syzygyLevel: 0.0f, eclipseMelt: 0.0f, cinematicFlash: 0.0f, cinematicVignette: 0.0f, cinematicZoom: 1.0f, cameraShake: 0.0f);
        Color moonTint = rig.CurrentAllyAmbientTint;
        Assert(moonTint.B > moonTint.R + 0.05f, $"Moon ally ambient tint should be cool silver-blue, got {moonTint}");
        Assert(heroNodes[0].Visuals.Modulate.IsEqualApprox(moonTint) && heroNodes[0].Modulate.IsEqualApprox(Colors.White),
            "Ambient tint must apply strictly to NCreature.Visuals.Modulate and keep NCreature.Modulate White!");
        await CapturePngAsync(Path.Combine(output, "moon_tidal_surge_clean.png"));
        moonNode.Visible = false;

        // Still 1: Beat 1 — Eclipse Warning (Sun dims & dips slightly + cold silver-blue lunar glow under horizon!)
        sunNode.Visible = true; eclipseNode.Visible = false;
        rig.SetDeterministicVisualState(timeSec: 1.0f, travelOffset: 0.14f, moonRise: 0.0f, tideFloodLevel: 0f, tideRecede: 0f, tideHitPulse: 0f, deckWetness: 0f, dawnProgress: 1.0f, sunDaylightMix: 1.0f, sunRise: 1.0f, sunSpin: 0.24f, sunLuminance: 1.08f, flareLevel: 0f, flareRecede: 0f, flareHitPulse: 0f, deckHeat: 0f, eclipseMix: 0.0f, eclipseWarning: 0.0f, eclipseConvergence: 0.0f, diamondRingPulse: 0.0f, syzygyLevel: 0.33f, eclipseMelt: 0.0f, cinematicFlash: 0.0f, cinematicVignette: 0.0f, cinematicZoom: 1.0f);
        Color sunTint = rig.CurrentAllyAmbientTint;
        Assert(sunTint.R > sunTint.B + 0.08f, $"Sun ally ambient tint should be warm golden, got {sunTint}");
        rig.SetDeterministicVisualState(timeSec: 1.0f, travelOffset: 0.14f, moonRise: 0.0f, tideFloodLevel: 0f, tideRecede: 0f, tideHitPulse: 0f, deckWetness: 0f, dawnProgress: 1.0f, sunDaylightMix: 0.86f, sunRise: 1.0f, sunSpin: 0.24f, sunLuminance: 0.92f, flareLevel: 0f, flareRecede: 0f, flareHitPulse: 0f, deckHeat: 0f, eclipseMix: 0.0f, eclipseWarning: 1.0f, eclipseConvergence: 0.0f, diamondRingPulse: 0.0f, syzygyLevel: 0.33f, eclipseMelt: 0.0f, cinematicFlash: 0.0f, cinematicVignette: 0.22f, cinematicZoom: 1.008f);
        await CapturePngAsync(Path.Combine(output, "eclipse_01_warning.png"));

        // Still 2: Beat 2 Mid-Convergence — Sun lowered to y=0.186, dark backlit Moon rising smoothly in front of Sun (~58% merge)!
        sunNode.Visible = false; eclipseNode.Visible = false;
        rig.SetDeterministicVisualState(timeSec: 2.2f, travelOffset: 0.22f, moonRise: 0.62f, moonSpin: 0.22f, tideFloodLevel: 0f, tideRecede: 0f, tideHitPulse: 0f, deckWetness: 0f, dawnProgress: 1.0f, sunDaylightMix: 1.0f, sunRise: 1.0f, sunSpin: 0.27f, sunLuminance: 1.05f, flareLevel: 0f, flareRecede: 0f, flareHitPulse: 0f, deckHeat: 0f, eclipseMix: 0.42f, eclipseWarning: 0.65f, eclipseConvergence: 0.62f, diamondRingPulse: 0.0f, syzygyLevel: 0.45f, eclipseMelt: 0.0f, cinematicFlash: 0.0f, cinematicVignette: 0.42f, cinematicZoom: 1.044f);
        await CapturePngAsync(Path.Combine(output, "eclipse_02_partial_merge.png"));

        // Still 3: Beat 2 Peak — Baily's Beads & Blazing Diamond Ring right before Totality (~91% overlap)!
        rig.SetDeterministicVisualState(timeSec: 3.1f, travelOffset: 0.28f, moonRise: 0.91f, moonSpin: 0.25f, tideFloodLevel: 0f, tideRecede: 0f, tideHitPulse: 0f, deckWetness: 0f, dawnProgress: 1.0f, sunDaylightMix: 1.0f, sunRise: 1.0f, sunSpin: 0.30f, sunLuminance: 1.48f, flareLevel: 0f, flareRecede: 0f, flareHitPulse: 0f, deckHeat: 0f, eclipseMix: 0.86f, eclipseWarning: 0.20f, eclipseConvergence: 0.91f, diamondRingPulse: 0.85f, syzygyLevel: 0.72f, eclipseMelt: 0.0f, cinematicFlash: 0.24f, cinematicVignette: 0.50f, cinematicZoom: 1.022f);
        await CapturePngAsync(Path.Combine(output, "eclipse_03_diamond_ring.png"));

        // Still 4: Phase 3 Full Total Solar Eclipse + 4P Centered Party + Darkened Carriage + Relit Sconce + Boss HUD + Ambient Tint!
        eclipseNode.Visible = true;
        rig.SyncChamberTransform();
        rig.SetDeterministicVisualState(timeSec: 4.2f, travelOffset: 0.20f, moonRise: 1.0f, moonSpin: 0.28f, tideFloodLevel: 0f, tideRecede: 0f, tideHitPulse: 0f, deckWetness: 0f, dawnProgress: 1.0f, sunDaylightMix: 1.0f, sunRise: 1.0f, sunSpin: 0.33f, sunLuminance: 1.15f, flareLevel: 0f, flareRecede: 0f, flareHitPulse: 0f, deckHeat: 0f, eclipseMix: 1.0f, eclipseWarning: 0.0f, eclipseConvergence: 1.0f, diamondRingPulse: 0.0f, syzygyLevel: 0.78f, eclipseMelt: 0.0f, cinematicFlash: 0.0f, cinematicVignette: 0.20f, cinematicZoom: 1.0f);
        Color eclipseTint = rig.CurrentAllyAmbientTint;
        Assert(eclipseTint.R < 0.84f && eclipseTint.B > eclipseTint.R, $"Eclipse ally ambient tint should be deep umbral indigo-silver, got {eclipseTint}");
        Assert(MathF.Abs(rig.CinematicVignetteMix - 0.20f) < 0.01f && MathF.Abs(rig.CinematicZoom - 1.0f) < 0.01f,
            $"Cinematic state readback mismatch: zoom={rig.CinematicZoom:F3}, vig={rig.CinematicVignetteMix:F3}");
        Vector2 diamondAnchor = rig.GetDiamondRingGlobalPosition();
        Vector2 eclipseLimb = rig.GetEclipseLimbGlobalPosition(MathF.PI * 0.5f);
        Assert(float.IsFinite(diamondAnchor.X) && float.IsFinite(diamondAnchor.Y) && diamondAnchor.X > 600f && diamondAnchor.X < 1350f && diamondAnchor.Y > 40f && diamondAnchor.Y < 560f,
            $"GetDiamondRingGlobalPosition out of expected sky bounds: {diamondAnchor}");
        Assert(float.IsFinite(eclipseLimb.X) && float.IsFinite(eclipseLimb.Y) && eclipseLimb.Y > diamondAnchor.Y,
            $"GetEclipseLimbGlobalPosition bottom limb mismatch: {eclipseLimb} vs diamond {diamondAnchor}");
        var eclipseStateDisplay = eclipseNode.GetNode<NCreatureStateDisplay>("%HealthBar");
        var eclipseNameplate = NEclipseNameplateController.EnsureAttached(eclipseStateDisplay, eclipseCreature)!;
        Assert(eclipseNameplate != null, "NEclipseNameplateController must attach to Eclipse NCreatureStateDisplay");

        // Verify all 5 seamless 6.50s native nameplate loop phases in zhs & eng + DeathDissolve!
        eclipseNameplate!.SetDeterministicCycleTime(0.80f, forceZhs: true);
        Assert(eclipseNameplate.CurrentPhase == EclipseNameplatePhase.HoldMing
            && eclipseNameplate.CurrentMainText == "未竟之作 #A???? 明"
            && eclipseNameplate.SplitVisibility <= 0.01f,
            $"HoldMing zhs mismatch: phase={eclipseNameplate.CurrentPhase}, text='{eclipseNameplate.CurrentMainText}', splitVis={eclipseNameplate.SplitVisibility:F2}");

        eclipseNameplate.SetDeterministicCycleTime(2.50f, forceZhs: true);
        Assert(eclipseNameplate.CurrentPhase == EclipseNameplatePhase.GlitchOut
            && !string.IsNullOrEmpty(eclipseNameplate.CurrentMainText),
            $"GlitchOut zhs mismatch: phase={eclipseNameplate.CurrentPhase}");

        eclipseNameplate.SetDeterministicCycleTime(3.70f, forceZhs: true);
        Assert(eclipseNameplate.CurrentPhase == EclipseNameplatePhase.SplitHold
            && eclipseNameplate.LeftSplitText == "杰作 #A0002 日"
            && eclipseNameplate.RightSplitText == "杰作 #A0003 月"
            && eclipseNameplate.LeftSplitOffsetX < -20f
            && eclipseNameplate.RightSplitOffsetX > 20f
            && eclipseNameplate.SplitVisibility > 0.90f,
            $"SplitHold zhs mismatch: phase={eclipseNameplate.CurrentPhase}, L='{eclipseNameplate.LeftSplitText}'@{eclipseNameplate.LeftSplitOffsetX:F1}, R='{eclipseNameplate.RightSplitText}'@{eclipseNameplate.RightSplitOffsetX:F1}, vis={eclipseNameplate.SplitVisibility:F2}");

        eclipseNameplate.SetDeterministicCycleTime(5.08f, forceZhs: true);
        Assert(eclipseNameplate.CurrentPhase == EclipseNameplatePhase.GlitchMerge,
            $"GlitchMerge zhs mismatch: phase={eclipseNameplate.CurrentPhase}");

        eclipseNameplate.SetDeterministicCycleTime(5.85f, forceZhs: true);
        Assert(eclipseNameplate.CurrentPhase == EclipseNameplatePhase.Afterglow
            && eclipseNameplate.CurrentMainText == "未竟之作 #A???? 明",
            $"Afterglow zhs mismatch: phase={eclipseNameplate.CurrentPhase}, text='{eclipseNameplate.CurrentMainText}'");

        eclipseNameplate.SetDeterministicCycleTime(6.60f, forceZhs: true);
        Assert(eclipseNameplate.CurrentPhase == EclipseNameplatePhase.HoldMing,
            $"Nameplate cycle wraparound mismatch at 6.60s: phase={eclipseNameplate.CurrentPhase}");

        eclipseNameplate.SetDeterministicCycleTime(0.50f, forceZhs: false);
        Assert(eclipseNameplate.CurrentMainText == "Unfinished #A????: Solunar",
            $"HoldMing eng mismatch: '{eclipseNameplate.CurrentMainText}'");
        eclipseNameplate.SetDeterministicCycleTime(3.70f, forceZhs: false);
        Assert(eclipseNameplate.LeftSplitText == "Masterpiece #A0002: Sun"
            && eclipseNameplate.RightSplitText == "Masterpiece #A0003: Moon"
            && eclipseNameplate.LeftSplitOffsetX < -40f
            && eclipseNameplate.RightSplitOffsetX > 40f,
            $"SplitHold eng mismatch: L='{eclipseNameplate.LeftSplitText}'@{eclipseNameplate.LeftSplitOffsetX:F1}, R='{eclipseNameplate.RightSplitText}'@{eclipseNameplate.RightSplitOffsetX:F1}");

        eclipseNameplate.SetDeterministicDeathProgress(0.65f, forceZhs: true);
        Assert(eclipseNameplate.CurrentPhase == EclipseNameplatePhase.DeathDissolve,
            $"DeathDissolve mismatch: phase={eclipseNameplate.CurrentPhase}");

        eclipseNameplate.SetDeterministicCycleTime(0.90f, forceZhs: true);
        await CapturePngAsync(Path.Combine(output, "eclipse_04_totality_4p.png"));
        await CapturePngAsync(Path.Combine(output, "eclipse_nameplate_ming.png"));

        // Capture the 3 dynamic native HP-bar nameplate loop stills (Glitch -> Split 日/月 -> Merge!)
        eclipseNameplate.SetDeterministicCycleTime(2.52f, forceZhs: true);
        await CapturePngAsync(Path.Combine(output, "eclipse_nameplate_glitch.png"));
        eclipseNameplate.SetDeterministicCycleTime(3.70f, forceZhs: true);
        await CapturePngAsync(Path.Combine(output, "eclipse_nameplate_split.png"));
        eclipseNameplate.SetDeterministicCycleTime(5.08f, forceZhs: true);
        await CapturePngAsync(Path.Combine(output, "eclipse_nameplate_merge.png"));
        eclipseNameplate.SetDeterministicCycleTime(0.90f, forceZhs: true);

        // Verify & capture 5-Beat Death Finale「日月解离 · 归序黎明」stills!
        rig.SetDeterministicVisualState(timeSec: 10.10f, travelOffset: 0.22f, moonSpin: 0.30f, sunSpin: 0.35f, eclipseDeathProgress: 0.09f);
        Assert(rig.IsEclipseDeathActive && MathF.Abs(rig.EclipseDeathProgress - 0.09f) < 0.005f,
            $"Eclipse death Beat 1 readback mismatch: active={rig.IsEclipseDeathActive}, p={rig.EclipseDeathProgress:F3}");
        eclipseNameplate.SetDeterministicDeathProgress(0.22f, forceZhs: true);
        await CapturePngAsync(Path.Combine(output, "eclipse_death_01_shudder.png"));

        rig.SetDeterministicVisualState(timeSec: 10.75f, travelOffset: 0.04f, moonSpin: 0.32f, sunSpin: 0.37f, eclipseDeathProgress: 0.22f);
        Vector2 splitOriginGlobal = (rig.GetMoonCenterGlobalPosition() + rig.GetSunCenterGlobalPosition()) * 0.5f;
        var unbindStillFx = NSunAndMoonCelestialVfx.CreateDeterministicUnbindingPreview(
            world,
            splitOriginGlobal,
            rig.GetMoonCenterGlobalPosition(),
            rig.GetSunCenterGlobalPosition(),
            progress01: 0.14f);
        eclipseNameplate.SetDeterministicDeathProgress(0.56f, forceZhs: true);
        await CapturePngAsync(Path.Combine(output, "eclipse_death_02_unbinding.png"));

        rig.SetDeterministicVisualState(timeSec: 11.95f, travelOffset: 0.05f, moonSpin: 0.36f, sunSpin: 0.41f, eclipseDeathProgress: 0.47f);
        Assert(rig.LastMoonCenterUv.X < 0.34f && rig.LastSunCenterUv.X > 0.66f,
            $"Eclipse death Beat 3 twin-star horizontal separation mismatch: moon={rig.LastMoonCenterUv}, sun={rig.LastSunCenterUv}");
        unbindStillFx.UpdateDeterministicUnbinding(rig.GetMoonCenterGlobalPosition(), rig.GetSunCenterGlobalPosition(), progress01: 0.46f);
        eclipseNode.Visible = false;
        await CapturePngAsync(Path.Combine(output, "eclipse_death_03_twin_stars.png"));

        rig.SetDeterministicVisualState(timeSec: 13.05f, travelOffset: 0.08f, moonSpin: 0.40f, sunSpin: 0.45f, eclipseDeathProgress: 0.72f);
        unbindStillFx.UpdateDeterministicUnbinding(rig.GetMoonCenterGlobalPosition(), rig.GetSunCenterGlobalPosition(), progress01: 0.78f);
        await CapturePngAsync(Path.Combine(output, "eclipse_death_04_sinking.png"));

        unbindStillFx.QueueFree();
        rig.SetDeterministicVisualState(timeSec: 14.30f, travelOffset: 0.12f, moonSpin: 0.44f, sunSpin: 0.49f, eclipseDeathProgress: 1.00f);
        await CapturePngAsync(Path.Combine(output, "eclipse_death_05_dawn_aftermath.png"));

        // Restore live eclipse node & Ming nameplate for remaining stills
        eclipseNode.Visible = true;
        eclipseNameplate.SetDeterministicCycleTime(0.90f, forceZhs: true);

        // Still 4b: Eclipse Hurt Recoil — Ring-free pitch-black Moon knocked off-center, flashing the exposed golden crescent & Baily's Beads glint!
        rig.SetDeterministicVisualState(timeSec: 4.35f, travelOffset: 0.20f, moonRise: 1.0f, moonSpin: 0.28f, hurtFlash: 0.0f, tideFloodLevel: 0f, tideRecede: 0f, tideHitPulse: 0f, deckWetness: 0f, dawnProgress: 1.0f, sunDaylightMix: 1.0f, sunRise: 1.0f, sunSpin: 0.33f, sunLuminance: 1.18f, flareLevel: 0f, flareRecede: 0f, flareHitPulse: 0f, deckHeat: 0f, eclipseMix: 1.0f, eclipseWarning: 0.0f, eclipseConvergence: 1.0f, diamondRingPulse: 0.0f, syzygyLevel: 0.78f, eclipseMelt: 0.0f, cinematicFlash: 0.0f, cinematicVignette: 0.20f, cinematicZoom: 1.0f, cameraShake: 0.0f, moonHurtOffset: new Vector2(-0.020f, 0.015f), sunHurtFlash: 0.78f);
        await CapturePngAsync(Path.Combine(output, "eclipse_hurt_recoil.png"));

        // Still 5: 【日冕熔蚀】 Molten Obsidian-Gold Corona + Live Boss HUD!
        rig.SetDeterministicVisualState(timeSec: 5.0f, travelOffset: 0.24f, moonRise: 1.0f, moonSpin: 0.31f, hurtFlash: 0f, tideFloodLevel: 0f, tideRecede: 0f, tideHitPulse: 0f, deckWetness: 0f, dawnProgress: 1.0f, sunDaylightMix: 1.0f, sunRise: 1.0f, sunSpin: 0.36f, sunLuminance: 1.32f, flareLevel: 0f, flareRecede: 0f, flareHitPulse: 0f, deckHeat: 0.55f, eclipseMix: 1.0f, eclipseWarning: 0.0f, eclipseConvergence: 1.0f, diamondRingPulse: 0.0f, syzygyLevel: 0.85f, eclipseMelt: 1.0f, cinematicFlash: 0.0f, cinematicVignette: 0.22f, cinematicZoom: 1.0f, sunHurtFlash: 0.0f);
        await CapturePngAsync(Path.Combine(output, "eclipse_05_coronal_melt.png"));

        // Still 6: 【日冕海啸】 Dual Obsidian-Gold Tidal Wave + Eclipse Sun-Lances (Boss HP bar CLEARLY ABOVE waves!)
        rig.SetDeterministicVisualState(timeSec: 5.9f, travelOffset: 0.28f, moonRise: 1.0f, moonSpin: 0.34f, tideFloodLevel: 1.0f, tideRecede: 0.0f, tideHitPulse: 0.78f, tideFlowTime: 1.35f, deckWetness: 0.85f, dawnProgress: 1.0f, sunDaylightMix: 1.0f, sunRise: 1.0f, sunSpin: 0.39f, sunLuminance: 1.38f, flareLevel: 1.0f, flareRecede: 0.0f, flareHitPulse: 0.82f, flareFlowTime: 1.35f, deckHeat: 0.85f, eclipseMix: 1.0f, eclipseWarning: 0.0f, eclipseConvergence: 1.0f, diamondRingPulse: 0.0f, syzygyLevel: 0.92f, eclipseMelt: 0.0f, cinematicFlash: 0.0f, cinematicVignette: 0.26f, cinematicZoom: 1.012f);
        await CapturePngAsync(Path.Combine(output, "eclipse_06_coronal_maelstrom.png"));

        // Still 7: 【钻石环蚀】 Blinding White-Gold Diamond Ring Strike Climax!
        rig.SetDeterministicVisualState(timeSec: 6.8f, travelOffset: 0.64f, moonRise: 1.0f, moonSpin: 0.38f, tideFloodLevel: 0.0f, tideRecede: 0.0f, tideHitPulse: 0.0f, deckWetness: 0.0f, strikePulse: 0.72f, dawnProgress: 1.0f, sunDaylightMix: 1.0f, sunRise: 1.0f, sunSpin: 0.43f, sunLuminance: 2.55f, flareLevel: 0.0f, flareRecede: 0.0f, flareHitPulse: 0.0f, deckHeat: 0.45f, eclipseMix: 1.0f, eclipseWarning: 0.0f, eclipseConvergence: 1.0f, diamondRingPulse: 1.0f, syzygyLevel: 1.0f, eclipseMelt: 0.0f, cinematicFlash: 0.26f, cinematicVignette: 0.40f, cinematicZoom: 1.028f);
        await CapturePngAsync(Path.Combine(output, "eclipse_07_diamond_ring_strike.png"));

        // Still 8 (NEW A-#5): Museum Archive Banner Mid-Glitch Fusion (#A0002 + #A0003 collapsing over convergence!)
        eclipseNode.Visible = false;
        rig.SetDeterministicVisualState(timeSec: 3.18f, travelOffset: 0.28f, moonRise: 0.92f, moonSpin: 0.25f, tideFloodLevel: 0f, tideRecede: 0f, tideHitPulse: 0f, deckWetness: 0f, strikePulse: 0f, dawnProgress: 1.0f, sunDaylightMix: 1.0f, sunRise: 1.0f, sunSpin: 0.30f, sunLuminance: 1.42f, flareLevel: 0f, flareRecede: 0f, flareHitPulse: 0f, deckHeat: 0f, eclipseMix: 0.88f, eclipseWarning: 0.16f, eclipseConvergence: 0.92f, diamondRingPulse: 0.82f, syzygyLevel: 0.74f, eclipseMelt: 0.0f, cinematicFlash: 0.18f, cinematicVignette: 0.54f, cinematicZoom: 1.036f);
        var previewBanner = NSunAndMoonArchiveBanner.CreateDeterministicPreview(world, SunAndMoonBannerMode.EclipseFusion, 0.34f, view.Size, forceZhs: true);
        await CapturePngAsync(Path.Combine(output, "eclipse_banner_fusion.png"));

        // Still 9 (Archive Banner unit check, updated name #A???? / 未竟之作 · 明; no longer shown on Phase 3 entrance in live combat)
        eclipseNode.Visible = true;
        rig.SetDeterministicVisualState(timeSec: 4.35f, travelOffset: 0.21f, moonRise: 1.0f, moonSpin: 0.29f, tideFloodLevel: 0f, tideRecede: 0f, tideHitPulse: 0f, deckWetness: 0f, strikePulse: 0f, dawnProgress: 1.0f, sunDaylightMix: 1.0f, sunRise: 1.0f, sunSpin: 0.34f, sunLuminance: 1.18f, flareLevel: 0f, flareRecede: 0f, flareHitPulse: 0f, deckHeat: 0f, eclipseMix: 1.0f, eclipseWarning: 0.0f, eclipseConvergence: 1.0f, diamondRingPulse: 0.0f, syzygyLevel: 0.80f, eclipseMelt: 0.0f, cinematicFlash: 0.0f, cinematicVignette: 0.28f, cinematicZoom: 1.0f);
        previewBanner.SetDeterministicProgress(0.62f);
        await CapturePngAsync(Path.Combine(output, "eclipse_banner_resolved.png"));
        previewBanner.QueueFree();
        await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);

        // Still 10 (NEW A-#6): DiamondRingSlash Platinum Beams firing from exact 2-o'clock diamond jewel into all 4 heroes!
        rig.SetDeterministicVisualState(timeSec: 6.82f, travelOffset: 0.64f, moonRise: 1.0f, moonSpin: 0.38f, tideFloodLevel: 0f, tideRecede: 0f, tideHitPulse: 0f, deckWetness: 0f, strikePulse: 0.82f, dawnProgress: 1.0f, sunDaylightMix: 1.0f, sunRise: 1.0f, sunSpin: 0.43f, sunLuminance: 2.65f, flareLevel: 0f, flareRecede: 0f, flareHitPulse: 0f, deckHeat: 0.45f, eclipseMix: 1.0f, eclipseWarning: 0.0f, eclipseConvergence: 1.0f, diamondRingPulse: 1.0f, syzygyLevel: 1.0f, eclipseMelt: 0.0f, cinematicFlash: 0.34f, cinematicVignette: 0.44f, cinematicZoom: 1.032f);
        Vector2 slashOrigin = rig.GetDiamondRingGlobalPosition();
        var slashBeams = new List<NSunAndMoonCelestialVfx>();
        foreach (var h in heroNodes)
        {
            var b = NSunAndMoonCelestialVfx.SpawnCelestialBeam(
                slashOrigin,
                h.GlobalPosition + new Vector2(0f, -88f),
                CelestialBeamStyle.DiamondRingSlash,
                parentOverride: world,
                deterministicProgress: 0.34f);
            if (b != null) slashBeams.Add(b);
        }
        await CapturePngAsync(Path.Combine(output, "eclipse_beam_diamond_slash.png"));
        foreach (var b in slashBeams) b.QueueFree();
        slashBeams.Clear();
        await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);

        // =========================================================================
        // 2) 180-FRAME (9.0s @ 20fps) PHASE 2 -> PHASE 3 ECLIPSE CONVERGENCE & MOVES CINEMA!
        // =========================================================================
        string animDir = Path.Combine(output, "anim_eclipse_phase");
        if (Directory.Exists(animDir))
            Directory.Delete(animDir, true);
        Directory.CreateDirectory(animDir);

        var animBeams = new List<NSunAndMoonCelestialVfx>();
        const int totalFrames = 180;
        const float dt = 0.05f;
        for (int f = 0; f < totalFrames; f++)
        {
            float t = f * dt;
            float travel = t * NSunAndMoonBossBackground.BaseTravelUnitsPerSecond;
            float mSpin = (NSunAndMoonBossBackground.InitialMoonSpinPhase + t * 0.025f) % 1.0f;
            float sSpin = (NSunAndMoonBossBackground.InitialSunSpinPhase + t * 0.022f) % 1.0f;

            float moonRise = 0f, sunLum = 1.08f, eclipseMix = 0f, eclipseWarn = 0f, eclipseConv = 0f;
            float diamondPulse = 0f, syzygy = 0.33f, eclipseMelt = 0f, strike = 0f;
            float tideFlood = 0f, tideRecede = 0f, tideHit = 0f, tideFlow = 0f, deckWet = 0f;
            float flareLevel = 0f, flareRecede = 0f, flareHit = 0f, flareFlow = 0f, deckHeat = 0f;
            float cinFlash = 0f, cinVignette = 0f, cinZoom = 1.0f;

            if (f < 24)
            {
                // 0.0s .. 1.2s: Bright Phase 2 Sun -> Beat 1 Eclipse Warning (Sun dims & dips, subsurface blue lunar glow!)
                float p = f / 23.0f;
                sunNode.Visible = true;
                eclipseNode.Visible = false;
                eclipseWarn = Mathf.SmoothStep(0f, 1f, p);
                sunLum = Mathf.Lerp(1.10f, 0.90f, eclipseWarn);
                cinVignette = 0.24f * eclipseWarn;
                cinZoom = 1.0f + 0.010f * eclipseWarn;
            }
            else if (f < 96)
            {
                // 1.2s .. 4.8s: Slow majestic Sun slight descent (0.152->0.186) + Moon rising in front (0.455->0.186)
                //               -> Partial Eclipse -> Baily's Beads -> Blazing Diamond Ring -> Snap into Totality!
                float p = (f - 24) / 71.0f;
                sunNode.Visible = false;
                eclipseNode.Visible = p >= 0.94f;
                eclipseConv = p;
                moonRise = p;
                eclipseWarn = Mathf.Clamp(1.0f - p * 1.4f, 0f, 1f);
                eclipseMix = Mathf.SmoothStep(0.32f, 0.96f, p);
                // Diamond ring flashes brilliantly right around p = 0.84..0.96!
                float drEnv = MathF.Exp(-MathF.Pow((p - 0.89f) / 0.055f, 2f));
                diamondPulse = drEnv * 0.96f;
                syzygy = Mathf.Lerp(0.33f, 0.72f, eclipseMix);
                sunLum = 1.02f + drEnv * 0.88f;
                cinZoom = 1.0f + 0.052f * MathF.Sin(p * MathF.PI);
                cinVignette = Mathf.Lerp(0.24f, 0.56f, MathF.Sin(p * MathF.PI * 0.85f));
                if (p >= 0.88f)
                    cinFlash = 0.48f * MathF.Exp(-MathF.Pow((p - 0.90f) / 0.045f, 2f));
            }
            else if (f < 124)
            {
                // 4.8s .. 6.2s: 【日冕熔蚀】 Molten Obsidian-Gold Corona!
                float p = (f - 96) / 27.0f;
                sunNode.Visible = false;
                eclipseNode.Visible = true;
                eclipseConv = 1f; moonRise = 1f; eclipseMix = 1f;
                eclipseMelt = MathF.Sin(p * MathF.PI);
                syzygy = Mathf.Lerp(0.72f, 0.88f, p);
                deckHeat = 0.55f * eclipseMelt;
                sunLum = 1.12f + 0.30f * eclipseMelt;
                cinVignette = 0.22f;
            }
            else if (f < 156)
            {
                // 6.2s .. 7.8s: 【日冕海啸】 Dual Obsidian-Gold Waves + Eclipse Sun-Lances!
                sunNode.Visible = false;
                eclipseNode.Visible = true;
                eclipseConv = 1f; moonRise = 1f; eclipseMix = 1f; syzygy = 0.92f;
                cinVignette = 0.25f;
                float flow = (f - 124) * dt;
                tideFlow = flow; flareFlow = flow;
                if (f < 134)
                {
                    float p = (f - 124) / 9.0f;
                    tideFlood = flareLevel = Mathf.Clamp(p, 0.02f, 1f);
                    deckWet = deckHeat = Mathf.Clamp((p - 0.25f) * 1.4f, 0f, 1f);
                    sunLum = 1.14f + 0.28f * MathF.Sin(p * MathF.PI);
                }
                else if (f < 147)
                {
                    tideFlood = flareLevel = 1f;
                    float beat = ((f - 134) % 3) / 3.0f;
                    tideHit = flareHit = Mathf.Clamp(1.0f - beat * 1.3f, 0f, 1f);
                    deckWet = deckHeat = 0.90f;
                    sunLum = 1.24f + 0.18f * flareHit;
                }
                else
                {
                    float p = (f - 147) / 8.0f;
                    tideFlood = flareLevel = 1f;
                    tideRecede = flareRecede = Mathf.Clamp(p, 0.01f, 0.99f);
                    deckWet = deckHeat = Mathf.Lerp(0.90f, 0.18f, p);
                    sunLum = 1.14f;
                }
            }
            else
            {
                // 7.8s .. 9.0s: 【钻石环蚀】 Blinding White-Gold Diamond Ring Twin Slash Climax!
                float p = (f - 156) / 23.0f;
                sunNode.Visible = false;
                eclipseNode.Visible = true;
                eclipseConv = 1f; moonRise = 1f; eclipseMix = 1f; syzygy = 1.0f;
                float s1 = p >= 0.22f && p < 0.50f ? 1.0f - (p - 0.22f) / 0.28f : 0f;
                float s2 = p >= 0.52f && p < 0.82f ? 1.0f - (p - 0.52f) / 0.30f : 0f;
                strike = MathF.Max(s1, s2);
                diamondPulse = Mathf.Clamp(MathF.Sin(MathF.Min(p * 1.25f, 1f) * MathF.PI) * 0.95f + strike * 0.35f, 0f, 1f);
                sunLum = 1.18f + 1.35f * diamondPulse + 0.42f * strike;
                cinVignette = Mathf.Lerp(0.20f, 0.44f, diamondPulse);
                cinZoom = 1.0f + 0.028f * diamondPulse + 0.010f * strike;
                cinFlash = strike * 0.34f;
            }

            // Phase 3 entrance no longer spawns a popup banner; drive the native looping HP-bar nameplate once Totality enters!
            if (eclipseNode.Visible)
                eclipseNameplate.SetDeterministicCycleTime(MathF.Max(0f, (f - 90) * dt), forceZhs: true);

            rig.SetDeterministicVisualState(
                timeSec: t, travelOffset: travel, moonRise: moonRise, bloodMoon: 0f, luminance: 1.0f,
                frostChill: 0f, tideLevel: 0.36f, tideFloodLevel: tideFlood, tideRecede: tideRecede, tideHitPulse: tideHit,
                tideFlowTime: tideFlow, deckWetness: deckWet, hurtFlash: 0f, moonSpin: mSpin, tidePulse: 0f,
                strikePulse: strike, dawnProgress: 1.0f, sunDaylightMix: 1.0f, sunRise: 1.0f, sunSpin: sSpin,
                sunLuminance: sunLum, zenithBlaze: 0f, solarScorch: 0f, flareLevel: flareLevel,
                flareRecede: flareRecede, flareHitPulse: flareHit, flareFlowTime: flareFlow, flarePulse: 0f,
                deckHeat: deckHeat, eclipseMix: eclipseMix, eclipseWarning: eclipseWarn, eclipseConvergence: eclipseConv,
                diamondRingPulse: diamondPulse, syzygyLevel: syzygy, eclipseMelt: eclipseMelt,
                cinematicFlash: cinFlash, cinematicVignette: cinVignette, cinematicZoom: cinZoom,
                cameraShake: MathF.Max(strike * 0.90f, tideHit * 0.55f));

            // Overlay twin DiamondRingSlash optical beams on the two climax strike beats!
            foreach (var b in animBeams) b.QueueFree();
            animBeams.Clear();
            if (f is >= 161 and <= 167 || f is >= 168 and <= 175)
            {
                float beamP = f <= 167 ? (f - 161) / 6.0f : (f - 168) / 7.0f;
                Vector2 jewel = rig.GetDiamondRingGlobalPosition();
                foreach (var h in heroNodes)
                {
                    var b = NSunAndMoonCelestialVfx.SpawnCelestialBeam(
                        jewel,
                        h.GlobalPosition + new Vector2(0f, -88f),
                        CelestialBeamStyle.DiamondRingSlash,
                        parentOverride: world,
                        deterministicProgress: Mathf.Clamp(beamP, 0.05f, 0.95f));
                    if (b != null) animBeams.Add(b);
                }
            }

            await CapturePngAsync(Path.Combine(animDir, $"f_{f:D3}.png"));
        }
        foreach (var b in animBeams) b.QueueFree();
        animBeams.Clear();

        // =========================================================================
        // 2B) STILL 11 (melting_spark_and_ash.png) + 72-FRAME S+A CINEMA SPOTLIGHT GIF!
        // =========================================================================
        var cardScene = GD.Load<PackedScene>("res://scenes/cards/card.tscn");

        var stageNodeL = cardScene.Instantiate<NCard>();
        stageNodeL.Model = stageCardL;
        stageNodeL.Position = new Vector2(700f, 895f);
        stageNodeL.Scale = new Vector2(0.76f, 0.76f);
        stageNodeL.Rotation = -0.045f;
        stageNodeL.ZAsRelative = false;
        stageNodeL.ZIndex = 11;
        var stageNodeR = cardScene.Instantiate<NCard>();
        stageNodeR.Model = stageCardR;
        stageNodeR.Position = new Vector2(1220f, 895f);
        stageNodeR.Scale = new Vector2(0.76f, 0.76f);
        stageNodeR.Rotation = 0.045f;
        stageNodeR.ZAsRelative = false;
        stageNodeR.ZIndex = 11;
        world.AddChild(stageNodeL);
        world.AddChild(stageNodeR);
        for (int i = 0; i < 3; i++) await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
        stageNodeL.UpdateVisuals(PileType.Hand, CardPreviewMode.Normal);
        stageNodeR.UpdateVisuals(PileType.Hand, CardPreviewMode.Normal);
        for (int i = 0; i < 4; i++) await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);

        NMeltingCardOverlay EnsureStageMelting(NCard nc)
        {
            if (nc.OverlayContainer != null)
                for (int i = 0; i < nc.OverlayContainer.GetChildCount(); i++)
                    if (nc.OverlayContainer.GetChild(i) is NMeltingCardOverlay ov) return ov;
            var inst = GD.Load<PackedScene>(ModelDb.Affliction<ThingsMelting>().OverlayPath).Instantiate<NMeltingCardOverlay>();
            (nc.OverlayContainer ?? (Node)nc).AddChild(inst);
            return inst;
        }

        var stageOvL = EnsureStageMelting(stageNodeL);
        var stageOvR = EnsureStageMelting(stageNodeR);
        stageOvL.AttachBurnViewport();
        stageOvR.AttachBurnViewport();
        for (int i = 0; i < 3; i++) await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);

        var stageHoleL = new Vector2(0.68f, 0.34f);
        var stageHoleR = new Vector2(0.34f, 0.44f);
        Vector2 HoleWorldPos(NCard nc, Vector2 uv) =>
            nc.GetGlobalTransform() * new Vector2((uv.X - 0.5f) * 380f, (uv.Y - 0.5f) * 500f);

        // Still 11: Spatial causal chain — Eclipse limb spark puncturing left card's burn hole
        //           + glowing champagne-amber ash wisps spiraling back into Eclipse from burning right card!
        eclipseNode.Visible = true;
        sunNode.Visible = false;
        rig.SetDeterministicVisualState(timeSec: 5.2f, travelOffset: 0.22f, moonRise: 1.0f, moonSpin: 0.32f, tideFloodLevel: 0f, tideRecede: 0f, tideHitPulse: 0f, deckWetness: 0f, strikePulse: 0f, dawnProgress: 1.0f, sunDaylightMix: 1.0f, sunRise: 1.0f, sunSpin: 0.36f, sunLuminance: 1.30f, flareLevel: 0f, flareRecede: 0f, flareHitPulse: 0f, deckHeat: 0.35f, eclipseMix: 1.0f, eclipseWarning: 0.0f, eclipseConvergence: 1.0f, diamondRingPulse: 0.0f, syzygyLevel: 0.88f, eclipseMelt: 0.72f, cinematicFlash: 0.0f, cinematicVignette: 0.26f, cinematicZoom: 1.0f);
        stageOvL.SetDeterministicBurn(burnRadius: 0.072f, emberHeat: 1.28f, timeSeconds: 1.1f, burnCenterUv: stageHoleL, burnSeed: 13.7f);
        stageOvR.SetDeterministicBurn(burnRadius: 0.42f, emberHeat: 1.24f, timeSeconds: 1.9f, burnCenterUv: stageHoleR, burnSeed: 29.4f);

        Vector2 sparkTargetL = HoleWorldPos(stageNodeL, stageHoleL);
        Vector2 ashOriginR = HoleWorldPos(stageNodeR, stageHoleR);
        Vector2 sparkOrigin = rig.GetEclipseLimbGlobalPosition(MathF.PI * 0.62f);
        Vector2 ashTarget = rig.GetEclipseLimbGlobalPosition(MathF.PI * 0.36f);
        var staticSpark = NSunAndMoonCelestialVfx.SpawnMeltSparkDeterministic(world, sparkOrigin, sparkTargetL, 0.64f);
        var staticAsh = NSunAndMoonCelestialVfx.SpawnAshFeedbackDeterministic(world, ashOriginR, ashTarget, 0.56f);
        await CapturePngAsync(Path.Combine(output, "melting_spark_and_ash.png"));
        staticSpark.QueueFree();
        staticAsh.QueueFree();

        // 72-frame looping spotlight GIF (3.6s @ 20fps): Banner Fusion -> Diamond Ring Slash -> Spark & Ash Loop!
        string cinDir = Path.Combine(output, "anim_cinematic_banner_vfx");
        if (Directory.Exists(cinDir))
            Directory.Delete(cinDir, true);
        Directory.CreateDirectory(cinDir);

        NSunAndMoonArchiveBanner? spotBanner = null;
        NSunAndMoonCelestialVfx? spotSpark = null;
        NSunAndMoonCelestialVfx? spotAsh = null;
        const int cinFrames = 72;
        for (int f = 0; f < cinFrames; f++)
        {
            float t = f * 0.05f;
            float travel = 0.20f + t * NSunAndMoonBossBackground.BaseTravelUnitsPerSecond * 0.36f;
            if (f < 34)
            {
                // 0.0s .. 1.7s: #A0002 + #A0003 slide -> chromatic glitch collapse -> #A???? 未竟之作 · 明 lock!
                float p = f / 33.0f;
                stageNodeL.Visible = false;
                stageNodeR.Visible = false;
                eclipseNode.Visible = p >= 0.38f;
                float conv = Mathf.Clamp(0.84f + p * 0.34f, 0.84f, 1.0f);
                float drEnv = MathF.Exp(-MathF.Pow((p - 0.34f) / 0.14f, 2f));
                rig.SetDeterministicVisualState(timeSec: 3.0f + t, travelOffset: travel, moonRise: conv, moonSpin: 0.25f + t * 0.02f, tideFloodLevel: 0f, tideRecede: 0f, tideHitPulse: 0f, deckWetness: 0f, strikePulse: 0f, dawnProgress: 1.0f, sunDaylightMix: 1.0f, sunRise: 1.0f, sunSpin: 0.30f + t * 0.02f, sunLuminance: 1.16f + drEnv * 0.56f, flareLevel: 0f, flareRecede: 0f, flareHitPulse: 0f, deckHeat: 0f, eclipseMix: Mathf.Lerp(0.84f, 1.0f, Mathf.SmoothStep(0f, 0.45f, p)), eclipseWarning: Mathf.Max(0f, 0.22f * (1f - p * 2.4f)), eclipseConvergence: conv, diamondRingPulse: drEnv * 0.78f, syzygyLevel: 0.80f, eclipseMelt: 0f, cinematicFlash: drEnv * 0.22f, cinematicVignette: Mathf.Lerp(0.54f, 0.24f, p), cinematicZoom: Mathf.Lerp(1.040f, 1.00f, Mathf.SmoothStep(0f, 0.65f, p)));

                float bp = Mathf.Lerp(0.06f, 0.94f, p);
                if (spotBanner == null)
                    spotBanner = NSunAndMoonArchiveBanner.CreateDeterministicPreview(world, SunAndMoonBannerMode.EclipseFusion, bp, view.Size, forceZhs: true);
                else
                    spotBanner.SetDeterministicProgress(bp);
            }
            else if (f < 52)
            {
                // 1.7s .. 2.6s: DiamondRingSlash platinum diagonal lances from 2-o'clock jewel across 4P party!
                if (spotBanner != null) { spotBanner.QueueFree(); spotBanner = null; }
                stageNodeL.Visible = false;
                stageNodeR.Visible = false;
                eclipseNode.Visible = true;
                float p = (f - 34) / 17.0f;
                float sEnv = MathF.Sin(p * MathF.PI);
                float strike = p >= 0.16f && p <= 0.86f ? MathF.Sin((p - 0.16f) / 0.70f * MathF.PI) : 0f;
                rig.SetDeterministicVisualState(timeSec: 6.4f + t, travelOffset: 0.62f + p * 0.04f, moonRise: 1.0f, moonSpin: 0.38f, tideFloodLevel: 0f, tideRecede: 0f, tideHitPulse: 0f, deckWetness: 0f, strikePulse: strike * 0.88f, dawnProgress: 1.0f, sunDaylightMix: 1.0f, sunRise: 1.0f, sunSpin: 0.43f, sunLuminance: 1.45f + 1.25f * sEnv, flareLevel: 0f, flareRecede: 0f, flareHitPulse: 0f, deckHeat: 0.40f * sEnv, eclipseMix: 1.0f, eclipseWarning: 0f, eclipseConvergence: 1.0f, diamondRingPulse: Mathf.Clamp(0.45f + 0.65f * sEnv, 0f, 1f), syzygyLevel: 1.0f, eclipseMelt: 0f, cinematicFlash: strike * 0.36f, cinematicVignette: 0.24f + 0.22f * sEnv, cinematicZoom: 1.0f + 0.034f * sEnv, cameraShake: strike * 0.90f);
                foreach (var b in animBeams) b.QueueFree();
                animBeams.Clear();
                if (p >= 0.12f && p <= 0.90f)
                {
                    float beamP = Mathf.Clamp((p - 0.12f) / 0.78f, 0.02f, 0.98f);
                    Vector2 jewel = rig.GetDiamondRingGlobalPosition();
                    foreach (var h in heroNodes)
                    {
                        var b = NSunAndMoonCelestialVfx.SpawnCelestialBeam(
                            jewel,
                            h.GlobalPosition + new Vector2(0f, -88f),
                            CelestialBeamStyle.DiamondRingSlash,
                            parentOverride: world,
                            deterministicProgress: beamP);
                        if (b != null) animBeams.Add(b);
                    }
                }
            }
            else
            {
                // 2.6s .. 3.6s: Eclipse limb spark puncturing left card + glowing ash wisps rising from right card!
                foreach (var b in animBeams) b.QueueFree();
                animBeams.Clear();
                stageNodeL.Visible = true;
                stageNodeR.Visible = true;
                eclipseNode.Visible = true;
                float p = (f - 52) / 19.0f;
                float absorbPulse = p >= 0.72f ? MathF.Sin((p - 0.72f) / 0.28f * MathF.PI) * 0.42f : 0f;
                rig.SetDeterministicVisualState(timeSec: 5.0f + t, travelOffset: travel, moonRise: 1.0f, moonSpin: 0.32f + p * 0.02f, tideFloodLevel: 0f, tideRecede: 0f, tideHitPulse: 0f, deckWetness: 0f, strikePulse: 0f, dawnProgress: 1.0f, sunDaylightMix: 1.0f, sunRise: 1.0f, sunSpin: 0.36f + p * 0.02f, sunLuminance: 1.24f + absorbPulse, flareLevel: 0f, flareRecede: 0f, flareHitPulse: 0f, deckHeat: 0.30f, eclipseMix: 1.0f, eclipseWarning: 0f, eclipseConvergence: 1.0f, diamondRingPulse: 0f, syzygyLevel: 0.86f + absorbPulse * 0.25f, eclipseMelt: 0.72f, cinematicFlash: 0f, cinematicVignette: 0.26f, cinematicZoom: 1.0f, cameraShake: 0.0f);

                float holeRadiusL = p < 0.56f ? 0.004f : Mathf.Lerp(0.012f, 0.095f, Mathf.SmoothStep(0.56f, 0.96f, p));
                float holeRadiusR = Mathf.Lerp(0.11f, 1.18f, p * p * (2.0f - p));
                stageOvL.SetDeterministicBurn(burnRadius: holeRadiusL, emberHeat: p >= 0.56f ? 1.32f : 0.4f, timeSeconds: 0.6f + p * 1.4f, burnCenterUv: stageHoleL, burnSeed: 13.7f);
                stageOvR.SetDeterministicBurn(burnRadius: holeRadiusR, emberHeat: 1.22f, timeSeconds: 1.2f + p * 1.6f, burnCenterUv: stageHoleR, burnSeed: 29.4f);

                if (spotSpark == null)
                    spotSpark = NSunAndMoonCelestialVfx.SpawnMeltSparkDeterministic(world, sparkOrigin, sparkTargetL, p);
                else
                    spotSpark.SetDeterministicProgress(p);

                if (spotAsh == null)
                    spotAsh = NSunAndMoonCelestialVfx.SpawnAshFeedbackDeterministic(world, ashOriginR, ashTarget, p);
                else
                    spotAsh.SetDeterministicProgress(p);
            }

            await CapturePngAsync(Path.Combine(cinDir, $"f_{f:D3}.png"));
        }
        spotBanner?.QueueFree();
        spotSpark?.QueueFree();
        spotAsh?.QueueFree();
        foreach (var b in animBeams) b.QueueFree();
        animBeams.Clear();
        stageOvL.DetachBurnViewport();
        stageOvR.DetachBurnViewport();
        stageNodeL.QueueFree();
        stageNodeR.QueueFree();

        // =========================================================================
        // 2C) 76-FRAME (4.75s @ 16fps) 5-BEAT DEATH FINALE「日月解离 · 归序黎明」GIF!
        // =========================================================================
        string deathDir = Path.Combine(output, "anim_death_finale");
        if (Directory.Exists(deathDir))
            Directory.Delete(deathDir, true);
        Directory.CreateDirectory(deathDir);

        NSunAndMoonCelestialVfx? deathVfx = null;
        float deathTravel = 0.22f;
        const int deathFrames = 76;
        const float deathDt = 1.0f / 16.0f;
        const float deathMainDur = 4.2f;
        Vector2 deathOriginGlobal = new(view.Size.X * 0.5f, view.Size.Y * 0.22f);
        for (int f = 0; f < deathFrames; f++)
        {
            float sec = f * deathDt;
            float p = Mathf.Clamp(sec / deathMainDur, 0f, 1.15f);
            float speedEst = p < 0.39f ? 0.04f : (p < 0.55f ? Mathf.Lerp(0.04f, 0.24f, (p - 0.39f) / 0.16f) : (p < 0.91f ? Mathf.Lerp(0.24f, 0.80f, (p - 0.55f) / 0.36f) : 0.95f));
            deathTravel += deathDt * NSunAndMoonBossBackground.BaseTravelUnitsPerSecond * speedEst;

            rig.SetDeterministicVisualState(
                timeSec: 10.0f + sec,
                travelOffset: deathTravel,
                moonSpin: 0.30f + sec * 0.032f,
                sunSpin: 0.35f + sec * 0.036f,
                eclipseDeathProgress: p);

            if (sec <= NEclipseNameplateController.DeathDissolveDuration)
            {
                eclipseNode.Visible = true;
                eclipseNameplate.SetDeterministicDeathProgress(sec / NEclipseNameplateController.DeathDissolveDuration, forceZhs: true);
            }
            else
            {
                eclipseNode.Visible = false;
            }

            if (p >= 0.13f)
            {
                float fxP = Mathf.Clamp((sec - 0.546f) / 3.05f, 0f, 1f);
                if (fxP < 0.995f)
                {
                    if (deathVfx == null)
                    {
                        deathOriginGlobal = (rig.GetMoonCenterGlobalPosition() + rig.GetSunCenterGlobalPosition()) * 0.5f;
                        deathVfx = NSunAndMoonCelestialVfx.CreateDeterministicUnbindingPreview(
                            world,
                            deathOriginGlobal,
                            rig.GetMoonCenterGlobalPosition(),
                            rig.GetSunCenterGlobalPosition(),
                            fxP);
                    }
                    else
                    {
                        deathVfx.UpdateDeterministicUnbinding(
                            rig.GetMoonCenterGlobalPosition(),
                            rig.GetSunCenterGlobalPosition(),
                            fxP);
                    }
                }
                else if (deathVfx != null)
                {
                    deathVfx.QueueFree();
                    deathVfx = null;
                }
            }

            await CapturePngAsync(Path.Combine(deathDir, $"f_{f:D3}.png"));
        }
        deathVfx?.QueueFree();

        // =========================================================================
        // 2D) 78-FRAME (6.50s @ 12fps) SEAMLESS NATIVE NAMEPLATE LOOP GIF (明 → 乱码 → 日·月 → 明)!
        // =========================================================================
        string npDir = Path.Combine(output, "anim_nameplate_cycle");
        if (Directory.Exists(npDir))
            Directory.Delete(npDir, true);
        Directory.CreateDirectory(npDir);

        eclipseNode.Visible = true;
        const int npFrames = 78;
        const float npDt = NEclipseNameplateController.TotalCycleDuration / npFrames;
        for (int f = 0; f < npFrames; f++)
        {
            float cyc = f * npDt;
            float travel = 0.20f + cyc * NSunAndMoonBossBackground.BaseTravelUnitsPerSecond * 0.36f;
            rig.SetDeterministicVisualState(
                timeSec: 4.2f + cyc, travelOffset: travel, moonRise: 1.0f, moonSpin: 0.28f + cyc * 0.015f,
                tideFloodLevel: 0f, tideRecede: 0f, tideHitPulse: 0f, deckWetness: 0f,
                dawnProgress: 1.0f, sunDaylightMix: 1.0f, sunRise: 1.0f, sunSpin: 0.33f + cyc * 0.018f,
                sunLuminance: 1.15f, flareLevel: 0f, flareRecede: 0f, flareHitPulse: 0f, deckHeat: 0f,
                eclipseMix: 1.0f, eclipseWarning: 0.0f, eclipseConvergence: 1.0f, diamondRingPulse: 0.0f,
                syzygyLevel: 0.78f, eclipseMelt: 0.0f, cinematicFlash: 0.0f, cinematicVignette: 0.20f, cinematicZoom: 1.0f);
            eclipseNameplate.SetDeterministicCycleTime(cyc, forceZhs: true);
            await CapturePngAsync(Path.Combine(npDir, $"f_{f:D3}.png"));
        }

        // =========================================================================
        // 2E) 48-FRAME (4.0s @ 12fps) IMMEDIATE MOONSET -> DAWN -> NEXT-TURN SUNRISE GIF!
        // =========================================================================
        string msDir = Path.Combine(output, "anim_moon_set_sunrise");
        if (Directory.Exists(msDir))
            Directory.Delete(msDir, true);
        Directory.CreateDirectory(msDir);

        eclipseNode.Visible = false;
        moonNode.Visible = false;
        sunNode.Visible = false;
        const int msFrames = 48;
        for (int f = 0; f < msFrames; f++)
        {
            float p = f / (float)(msFrames - 1);
            float tSec = 10.0f + f * (1.0f / 12.0f);
            float travel = 1.2f + f * (1.0f / 12.0f) * NSunAndMoonBossBackground.BaseTravelUnitsPerSecond * 0.72f;

            float mRise;
            float dawn;
            float sRise;
            float sDay;
            float sLum = 1.05f;
            if (p < 0.14f)
            {
                // Full Moon right before defeat
                mRise = 1.0f;
                dawn = 0.0f;
                sRise = 0.0f;
                sDay = 0.0f;
            }
            else if (p < 0.48f)
            {
                // Beat 1: Immediate Moonset straight beneath the horizon while pre-dawn warms to 0.72
                float u = (p - 0.14f) / 0.34f;
                mRise = 1.0f - u;
                dawn = u * 0.72f;
                sRise = 0.0f;
                sDay = 0.0f;
            }
            else if (p < 0.58f)
            {
                // Serene Dawn transition between end of Turn N and Enemy Turn N Sunrise
                float u = (p - 0.48f) / 0.10f;
                mRise = 0.0f;
                dawn = 0.72f + u * 0.14f;
                sRise = 0.0f;
                sDay = 0.0f;
            }
            else if (p < 0.90f)
            {
                // Beat 2: Next turn colossal Sun rises smoothly with zero Dawn snap
                float u = (p - 0.58f) / 0.32f;
                mRise = 0.0f;
                dawn = MathF.Min(1.0f, 0.86f + u * 0.35f);
                sRise = u;
                sDay = MathF.Min(1.0f, u / 0.92f);
            }
            else
            {
                // Hold full Sun on Turn N+1
                mRise = 0.0f;
                dawn = 1.0f;
                sRise = 1.0f;
                sDay = 1.0f;
            }

            rig.SetDeterministicVisualState(
                timeSec: tSec, travelOffset: travel, moonRise: mRise, moonSpin: 0.18f + f * 0.004f,
                tideFloodLevel: 0f, tideRecede: 0f, tideHitPulse: 0f, deckWetness: 0f,
                dawnProgress: dawn, sunDaylightMix: sDay, sunRise: sRise, sunSpin: 0.24f + f * 0.004f,
                sunLuminance: sLum, flareLevel: 0f, flareRecede: 0f, flareHitPulse: 0f, deckHeat: 0f,
                eclipseMix: 0.0f, eclipseWarning: 0.0f, eclipseConvergence: 0.0f, diamondRingPulse: 0.0f,
                syzygyLevel: 0.0f, eclipseMelt: 0.0f, cinematicFlash: 0.0f, cinematicVignette: 0.08f, cinematicZoom: 1.0f);
            await CapturePngAsync(Path.Combine(msDir, $"f_{f:D3}.png"));

            if (f == 13)
                await CapturePngAsync(Path.Combine(output, "moon_transition_01_immediate_set.png"));
            else if (f == 25)
                await CapturePngAsync(Path.Combine(output, "moon_transition_02_dawn_horizon.png"));
            else if (f == 45)
                await CapturePngAsync(Path.Combine(output, "moon_transition_03_next_turn_sun.png"));
        }

        // Release the combat stage viewport & NCreature listeners before mutating card state for the Melting showcase!
        world.QueueFree();
        view.QueueFree();
        await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
        await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);

        // =========================================================================
        // 3) DEDICATED REAL PAPER BURN-THROUGH CARD SHOWCASE (3 REAL STS2 CARDS + 60-FRAME GIF!)
        // =========================================================================
        var cardView = new SubViewport
        {
            Size = new Vector2I(1420, 720),
            Disable3D = true,
            RenderTargetUpdateMode = SubViewport.UpdateMode.Always,
        };
        AddChild(cardView);
        var cardBg = new ColorRect
        {
            Size = cardView.Size,
            Color = new Color(0.055f, 0.048f, 0.088f, 1.0f),
        };
        cardView.AddChild(cardBg);

        // Place the freshly rendered Total Solar Eclipse scene behind the cards so the REAL transparent
        // burn-through holes unmistakably reveal the Eclipse sky & ocean straight through the cardstock!
        string eclipseBgPath = Path.Combine(output, "eclipse_04_totality_4p.png");
        if (File.Exists(eclipseBgPath))
        {
            var bgImg = Image.LoadFromFile(eclipseBgPath);
            if (bgImg != null)
            {
                var bgTex = ImageTexture.CreateFromImage(bgImg);
                cardView.AddChild(new TextureRect
                {
                    Texture = bgTex,
                    Size = cardView.Size,
                    ExpandMode = TextureRect.ExpandModeEnum.IgnoreSize,
                    StretchMode = TextureRect.StretchModeEnum.KeepAspectCovered,
                    Modulate = new Color(0.76f, 0.74f, 0.82f, 1.0f),
                });
            }
        }

        var p0 = state.Players[0];
        var cNormal = state.CreateCard<StrikeIronclad>(p0);
        var cMelt = state.CreateCard<Bash>(p0);
        var cWarn = state.CreateCard<DefendIronclad>(p0);
        await CardCmd.Afflict<ThingsMelting>(cMelt, 1m);
        await CardCmd.Afflict<ThingsMelting>(cWarn, 1m);

        var nL = cardScene.Instantiate<NCard>(); nL.Model = cNormal; nL.Position = new Vector2(265f, 355f); nL.Scale = new Vector2(1.02f, 1.02f);
        var nM = cardScene.Instantiate<NCard>(); nM.Model = cMelt; nM.Position = new Vector2(710f, 355f); nM.Scale = new Vector2(1.02f, 1.02f);
        var nR = cardScene.Instantiate<NCard>(); nR.Model = cWarn; nR.Position = new Vector2(1155f, 355f); nR.Scale = new Vector2(1.02f, 1.02f);
        cardView.AddChild(nL); cardView.AddChild(nM); cardView.AddChild(nR);

        for (int i = 0; i < 3; i++) await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
        nL.UpdateVisuals(PileType.Hand, CardPreviewMode.Normal);
        nM.UpdateVisuals(PileType.Hand, CardPreviewMode.Normal);
        nR.UpdateVisuals(PileType.Hand, CardPreviewMode.Normal);
        for (int i = 0; i < 5; i++) await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);

        NMeltingCardOverlay FindMelting(NCard nc)
        {
            if (nc.OverlayContainer != null)
                for (int i = 0; i < nc.OverlayContainer.GetChildCount(); i++)
                    if (nc.OverlayContainer.GetChild(i) is NMeltingCardOverlay ov) return ov;
            var inst = GD.Load<PackedScene>(ModelDb.Affliction<ThingsMelting>().OverlayPath).Instantiate<NMeltingCardOverlay>();
            (nc.OverlayContainer ?? (Node)nc).AddChild(inst);
            return inst;
        }

        var ovM = FindMelting(nM);
        var ovR = FindMelting(nR);
        ovM.AttachBurnViewport();
        ovR.AttachBurnViewport();
        for (int i = 0; i < 3; i++) await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
        Assert(ovM.IsBurnViewportAttached && ovR.IsBurnViewportAttached,
            "NMeltingCardOverlay must attach 2x transparent SubViewport burn host cleanly");

        string meltAnimDir = Path.Combine(output, "anim_melting_card");
        if (Directory.Exists(meltAnimDir))
            Directory.Delete(meltAnimDir, true);
        Directory.CreateDirectory(meltAnimDir);

        async Task CaptureCardPngAsync(string path)
        {
            await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
            await ToSignal(RenderingServer.Singleton, RenderingServer.SignalName.FramePostDraw);
            using Image img = cardView.GetTexture().GetImage();
            Assert(img.SavePng(path) == Error.Ok, $"Save card PNG: {path}");
        }

        // Distinct arbitrary burn holes on middle & right cards (upper-right art & lower-left corner border,
        // avoiding cost orb & keeping card rules legible while revealing the Eclipse right through the paper!)
        var holeM = new Vector2(0.68f, 0.35f);
        var holeR = new Vector2(0.19f, 0.79f);

        for (int f = 0; f < 60; f++)
        {
            float t = f * 0.05f;
            float rM, heatM, rR, heatR;
            if (f < 10)
            {
                // 0.0s .. 0.5s: Ignition puncture through real cardstock!
                float p = Mathf.SmoothStep(0f, 1f, f / 9.0f);
                rM = Mathf.Lerp(0.008f, 0.078f, p);
                rR = Mathf.Lerp(0.008f, 0.072f, p);
                heatM = Mathf.Lerp(1.30f, 1.02f, p);
                heatR = Mathf.Lerp(1.26f, 0.98f, p);
            }
            else if (f < 26)
            {
                // 0.5s .. 1.3s: Smoldering warning state — irregular charred paper hole slowly nibbling outward!
                float p = (f - 10) / 15.0f;
                rM = Mathf.Lerp(0.078f, 0.094f, p);
                rR = Mathf.Lerp(0.072f, 0.084f, p);
                heatM = 1.00f + 0.12f * MathF.Sin(t * 5.2f);
                heatR = 0.96f + 0.10f * MathF.Cos(t * 4.7f);
            }
            else
            {
                // 1.3s .. 3.0s: Turn-end burn-away — hole on middle card spreads outward until ENTIRE card burns to ash!
                float p = (f - 26) / 33.0f;
                float curve = p * p * (2.2f - 1.2f * p); // accelerates smoothly as fire catches whole card
                rM = Mathf.Lerp(0.094f, 1.44f, curve);
                heatM = p < 0.80f ? Mathf.Lerp(1.08f, 1.38f, MathF.Sin(p / 0.80f * MathF.PI)) : Mathf.Lerp(1.08f, 0.35f, (p - 0.80f) / 0.20f);
                // Right card stays smoldering as live comparison!
                rR = 0.084f + 0.010f * p;
                heatR = 0.98f + 0.10f * MathF.Sin(t * 5.0f);
            }

            ovM.SetDeterministicBurn(burnRadius: rM, emberHeat: heatM, timeSeconds: t, burnCenterUv: holeM, burnSeed: 13.7f);
            ovR.SetDeterministicBurn(burnRadius: rR, emberHeat: heatR, timeSeconds: t, burnCenterUv: holeR, burnSeed: 41.3f);
            await CaptureCardPngAsync(Path.Combine(meltAnimDir, $"f_{f:D3}.png"));
            if (f == 20)
                await CaptureCardPngAsync(Path.Combine(output, "melting_card_warning.png"));
            if (f == 38)
                await CaptureCardPngAsync(Path.Combine(output, "melting_card_dissolve.png"));
        }

        ovM.DetachBurnViewport();
        ovR.DetachBurnViewport();
        Assert(!ovM.IsBurnViewportAttached && !ovR.IsBurnViewportAttached,
            "DetachBurnViewport must restore NCard.Body cleanly without leaks");

        // 4) Bestiary Layout Live Render Smoke Check (Eclipse Phase + Harmony Routing!)
        var bestiaryHarmony = new Harmony("probe.sun_and_moon.bestiary");
        bestiaryHarmony.CreateClassProcessor(
            ImplementationAssembly.GetType("STS2_Things.Hooks.BestiaryBossLayoutPatch", throwOnError: true)!).Patch();
        var bestiaryView = new SubViewport
        {
            Size = new Vector2I(1920, 1080),
            Disable3D = true,
            RenderTargetUpdateMode = SubViewport.UpdateMode.Always,
        };
        AddChild(bestiaryView);
        bestiaryView.AddChild(new ColorRect { Size = bestiaryView.Size, Color = new Color(0.06f, 0.055f, 0.08f, 1f) });
        var bestiaryEntry = BestiaryEntry.FromMonster(
            ModelDb.Monster<ThingsEclipseCelestial>(),
            ModelDb.Encounter<ThingsSunAndMoonBossEncounter>(),
            RoomType.Boss);
        NBestiaryLayout? routedLayout = bestiaryEntry.CreateLayoutNode(null!);
        Assert(routedLayout is NBestiaryLayoutSunAndMoon,
            $"BestiaryEntry.CreateLayoutNode for ThingsEclipseCelestial must return NBestiaryLayoutSunAndMoon, got {routedLayout?.GetType().Name ?? "null"}");
        Assert(bestiaryEntry.CanReuseLayout(routedLayout),
            "BestiaryEntry.CanReuseLayout must return true for ThingsEclipseCelestial on NBestiaryLayoutSunAndMoon");
        var bestiaryLayout = (NBestiaryLayoutSunAndMoon)routedLayout!;
        bestiaryView.AddChild(bestiaryLayout);
        var bestiaryMoves = bestiaryLayout.Setup(bestiaryEntry, null!);
        Assert(bestiaryMoves.Count >= 6, $"Bestiary Eclipse layout must expose move previews, got {bestiaryMoves.Count}");
        for (int i = 0; i < 4; i++) await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
        await ToSignal(RenderingServer.Singleton, RenderingServer.SignalName.FramePostDraw);
        using (Image bImg = bestiaryView.GetTexture().GetImage())
            Assert(bImg.SavePng(Path.Combine(output, "bestiary_eclipse.png")) == Error.Ok, "Save bestiary_eclipse.png");
        bestiaryLayout.Cleanup();
        bestiaryView.QueueFree();
        bestiaryHarmony.UnpatchAll(bestiaryHarmony.Id);

        cardView.QueueFree();
        await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
        DeactivateSyntheticCombat();
        GD.Print($"SunAndMoon Phase 3 preview render: PASS ({totalFrames} eclipse frames + 60 melting card frames + bestiary -> {output})");
    }
}
