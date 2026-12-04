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
using MegaCrit.Sts2.Core.Localization;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Models.Acts;
using MegaCrit.Sts2.Core.Models.CardPools;
using MegaCrit.Sts2.Core.Models.Cards;
using MegaCrit.Sts2.Core.Models.Characters;
using MegaCrit.Sts2.Core.Models.Powers;
using MegaCrit.Sts2.Core.MonsterMoves.Intents;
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
using STS2_Things.Cards;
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

        // Verify localized Boss names (杰作 #A0002 日 / 杰作 #A0003 月 / 未竟之作 #A???? 曀), vanilla-style powers & afflictions
        Assert(enc.Title.GetFormattedText() == "杰作 #A0002 日 · #A0003 月", $"[zhs] Unexpected encounter title: {enc.Title.GetFormattedText()}");
        Assert(moonModel.Title.GetFormattedText() == "杰作 #A0003 月", $"[zhs] Unexpected moon title: {moonModel.Title.GetFormattedText()}");
        Assert(sunModel.Title.GetFormattedText() == "杰作 #A0002 日", $"[zhs] Unexpected sun title: {sunModel.Title.GetFormattedText()}");
        Assert(eclipseModel.Title.GetFormattedText() == "未竟之作 #A???? 曀", $"[zhs] Unexpected eclipse title: {eclipseModel.Title.GetFormattedText()}");
        Assert(ModelDb.Power<ThingsSyzygyCoronaPower>().Title.GetFormattedText() == "合朔蚀冠", "Unexpected zhs Syzygy Corona title");
        Assert(ModelDb.Affliction<ThingsMelting>().Title.GetFormattedText() == "燃蚀", "Unexpected zhs Melting affliction title");

        LocManager.Instance.SetLanguage("eng");
        Assert(enc.Title.GetFormattedText() == "Masterpieces #A0002 & #A0003", $"[eng] Unexpected encounter title: {enc.Title.GetFormattedText()}");
        Assert(moonModel.Title.GetFormattedText() == "Masterpiece #A0003: Moon", $"[eng] Unexpected moon title: {moonModel.Title.GetFormattedText()}");
        Assert(sunModel.Title.GetFormattedText() == "Masterpiece #A0002: Sun", $"[eng] Unexpected sun title: {sunModel.Title.GetFormattedText()}");
        Assert(eclipseModel.Title.GetFormattedText() == "Unfinished #A????: Eclipse", $"[eng] Unexpected eclipse title: {eclipseModel.Title.GetFormattedText()}");
        Assert(new LocString("monsters", "THINGS_MOON_CELESTIAL.moves.BLOOD_MOON.title").GetFormattedText() == "Blood Moon Rising",
            "English Blood Moon title must be renamed to avoid Eclipse collision");
        Assert(ModelDb.Power<ThingsSyzygyCoronaPower>().Title.GetFormattedText() == "Syzygy Corona", "Unexpected eng Syzygy Corona title");
        Assert(ModelDb.Affliction<ThingsMelting>().Title.GetFormattedText() == "Smoldering", "Unexpected eng Melting affliction title");
        LocManager.Instance.SetLanguage("zhs");

        static CardPlay MakePlay(CardModel card, Player player, Creature? target) => new()
        {
            Card = card,
            Player = player,
            Target = target,
            ResultPile = PileType.Discard,
            Resources = new ResourceInfo { EnergySpent = 1, EnergyValue = 1, StarsSpent = 0, StarValue = 0 },
            IsAutoPlay = false,
            PlayIndex = 0,
            PlayCount = 1,
        };

        // =========================================================================
        // 2) PHASE 1 (MOON): Rebalanced 280 HP + Full 5-Turn Deterministic Cycle (A0, 1P)
        // =========================================================================
        var (state0, moon0) = SunAndMoonScenario(playerCount: 1, ascension: 0, seed: "sunmoon-a0-3phase");
        Creature hero0 = state0.Players[0].Creature;
        Player player0 = state0.Players[0];
        await moon0.BeforeCombatStart();

        Assert(moon0.Creature.MaxHp == 280, $"A0 Moon HP expected 280, got {moon0.Creature.MaxHp}");
        Assert(moon0.Creature.GetPowerAmount<ThingsLunarTidePower>() == 1, "Combat start must apply 1 Lunar Tide stack");
        Assert(moon0.Creature.HasPower<ThingsCelestialCyclePower>(), "Combat start must apply ThingsCelestialCyclePower");

        // Turn 1: LUNAR_PULL_MOVE (16 dmg + 1 Weak + Tide 1 -> 2)
        moon0.RollMove(state0.Allies);
        Assert(moon0.NextMove.Id == ThingsMoonCelestial.LunarPullMoveId, $"T1 expected LUNAR_PULL_MOVE, got {moon0.NextMove.Id}");
        int hpBeforeT1 = hero0.CurrentHp;
        await moon0.PerformMove();
        Assert(hpBeforeT1 - hero0.CurrentHp == 16, $"T1 LunarPull expected 16 dmg, dealt {hpBeforeT1 - hero0.CurrentHp}");
        Assert(hero0.GetPowerAmount<WeakPower>() == 1, $"T1 LunarPull expected 1 Weak, got {hero0.GetPowerAmount<WeakPower>()}");
        Assert(moon0.Creature.GetPowerAmount<ThingsLunarTidePower>() == 2, "T1 LunarPull must advance Tide -> 2");

        // Turn 2: TIDAL_SURGE_MOVE (1x15 rapid multi-hit = 15 dmg + 2x Tidal Drench -> Discard + Tide 2 -> 3)
        moon0.RollMove(state0.Allies);
        Assert(moon0.NextMove.Id == ThingsMoonCelestial.TidalSurgeMoveId, $"T2 expected TIDAL_SURGE_MOVE, got {moon0.NextMove.Id}");
        int hpBeforeT2 = hero0.CurrentHp;
        await moon0.PerformMove();
        Assert(hpBeforeT2 - hero0.CurrentHp == 15, $"T2 TidalSurge expected 1x15=15 dmg, dealt {hpBeforeT2 - hero0.CurrentHp}");
        Assert(player0.PlayerCombatState!.DiscardPile.Cards.Count(c => c is ThingsTidalDrenchCard) == 2,
            "T2 TidalSurge expected 2 Tidal Drench in Discard");
        Assert(moon0.Creature.GetPowerAmount<ThingsLunarTidePower>() == 3, "T2 TidalSurge must advance Tide -> 3");

        // Turn 3: FROST_MOON_MOVE (26 Block + 1 Strength + Lunar Frost queued)
        moon0.RollMove(state0.Allies);
        Assert(moon0.NextMove.Id == ThingsMoonCelestial.FrostMoonMoveId, $"T3 expected FROST_MOON_MOVE, got {moon0.NextMove.Id}");
        await moon0.PerformMove();
        Assert(moon0.Creature.Block == 26, $"T3 FrostMoon expected 26 Block, got {moon0.Creature.Block}");
        Assert(moon0.Creature.GetPowerAmount<StrengthPower>() == 1, $"T3 FrostMoon expected 1 Strength");
        var frostPower = hero0.GetPower<ThingsLunarFrostPower>()!;
        Assert(frostPower != null && frostPower.Pending, "T3 FrostMoon must queue ThingsLunarFrostPower on player");

        // Verify Skill-Only Freezing + Cross-Source Frozen Isolation (pre-frozen external card is NOT stripped on LunarFrost removal!)
        var hand = player0.PlayerCombatState!.Hand;
        foreach (var existing in hand.Cards.ToArray())
            await CardPileCmd.Add(existing, PileType.Discard);

        CardModel atk1 = state0.CreateCard<StrikeIronclad>(player0);
        CardModel atk2 = state0.CreateCard<StrikeIronclad>(player0);
        CardModel externalFrozen = state0.CreateCard<StrikeIronclad>(player0);
        CardModel skl1 = state0.CreateCard<DefendIronclad>(player0);
        CardModel skl2 = state0.CreateCard<DefendIronclad>(player0);
        await CardPileCmd.Add([atk1, atk2, externalFrozen, skl1, skl2], PileType.Hand);
        await CardCmd.AfflictAndPreview<ThingsFrozen>([externalFrozen], 3, CardPreviewStyle.None);

        await frostPower!.AfterPlayerTurnStartLate(new ThrowingPlayerChoiceContext(), player0);
        Assert(skl1.Affliction is ThingsFrozen { Amount: 2 } && skl2.Affliction is ThingsFrozen { Amount: 2 },
            "LunarFrost must freeze ALL Skills in mixed hand");
        Assert(atk1.Affliction == null && atk2.Affliction == null, "LunarFrost must NOT freeze Attack cards");

        await frostPower!.AfterCardPlayed(new ThrowingPlayerChoiceContext(), MakePlay(atk1, player0, moon0.Creature));
        Assert(skl1.Affliction is ThingsFrozen { Amount: 1 }, "1st play must crack frozen Skills to 1");
        await PowerCmd.Remove(frostPower!);
        Assert(skl1.Affliction == null && skl2.Affliction == null, "Removing LunarFrost must clear its owned frozen Skills");
        Assert(externalFrozen.Affliction is ThingsFrozen, "Removing LunarFrost MUST NOT strip unrelated external ThingsFrozen cards!");
        CardCmd.ClearAffliction(externalFrozen);

        // Turn 4: BLOOD_MOON_MOVE ((9 + 9 + 1) x 2 = 38 dmg; resets Tide -> 1)
        moon0.RollMove(state0.Allies);
        Assert(moon0.NextMove.Id == ThingsMoonCelestial.BloodMoonMoveId, $"T4 expected BLOOD_MOON_MOVE, got {moon0.NextMove.Id}");
        hero0.SetCurrentHpInternal(80);
        int hpBeforeT4 = hero0.CurrentHp;
        await moon0.PerformMove();
        Assert(hpBeforeT4 - hero0.CurrentHp == 38, $"T4 BloodMoon expected 38 dmg, dealt {hpBeforeT4 - hero0.CurrentHp}");
        Assert(moon0.Creature.GetPowerAmount<ThingsLunarTidePower>() == 1, "T4 BloodMoon must reset Tide -> 1");

        // Turn 5: WANING_EBB_MOVE
        moon0.RollMove(state0.Allies);
        Assert(moon0.NextMove.Id == ThingsMoonCelestial.WaningEbbMoveId, $"T5 expected WANING_EBB_MOVE");
        await CreatureCmd.LoseBlock(new ThrowingPlayerChoiceContext(), moon0.Creature, moon0.Creature.Block, null);
        hero0.SetCurrentHpInternal(80);
        int hpBeforeT5 = hero0.CurrentHp;
        await moon0.PerformMove();
        Assert(hpBeforeT5 - hero0.CurrentHp == 21, $"T5 WaningEbb expected 21 dmg, dealt {hpBeforeT5 - hero0.CurrentHp}");

        // =========================================================================
        // 3) 4-BEAT TRANSITION (PHASE 1 MOON -> DAWN REST -> PHASE 2 COLOSSAL SUN)
        // =========================================================================
        var moonCycle = moon0.Creature.GetPower<ThingsCelestialCyclePower>()!;
        await CreatureCmd.Damage(new ThrowingPlayerChoiceContext(), moon0.Creature, 9999m, ValueProp.Unblockable | ValueProp.Unpowered, null, null);
        Assert(moon0.Creature.CurrentHp == 0 && moon0.IsMoonSetPending && moonCycle.ShouldStopCombatFromEnding(),
            "Beat 1: 0-HP Moon must stay alive in CombatState with ? intent");
        Assert(moon0.NextMove.Id == ThingsMoonCelestial.MoonSetMoveId && moon0.NextMove.Intents.Any(i => i is UnknownIntent),
            "Beat 1: Moon must switch to MOON_SET_MOVE (?)");

        await moon0.PerformMove(); // Beat 2: Moonset
        Assert(moon0.IsInDawnIntermission && state0.HittableEnemies.Count == 0 && moonCycle.ShouldStopCombatFromEnding(),
            "Beat 2-3: Dawn Rest Turn must have 0 hittable enemies while combat stays open");

        await moon0.BeforeSideTurnStart(new ThrowingPlayerChoiceContext(), CombatSide.Player, state0.Allies, state0);
        await moon0.PerformMove(); // Beat 4: Sunrise -> spawns Phase 2 Sun!
        Assert(moon0.HasSpawnedSun && moonCycle.TransitionComplete && !state0.ContainsCreature(moon0.Creature),
            "Beat 4: DawnRestMove must spawn Sun and cleanly remove Moon");
        Assert(state0.Enemies.Count == 1 && state0.Enemies[0].Monster is ThingsSunCelestial,
            $"Exactly 1 enemy (ThingsSunCelestial) expected after Sunrise, got {state0.Enemies.Count}");

        var sun0 = (ThingsSunCelestial)state0.Enemies[0].Monster!;
        Assert(sun0.Creature.MaxHp == 300 && sun0.Creature.CurrentHp == 300, $"A0 Sun HP expected 300, got {sun0.Creature.MaxHp}");
        Assert(sun0.Creature.GetPowerAmount<ThingsSolarCoronaPower>() == 1, "Sun must enter with 1 Solar Corona");
        Assert(sun0.Creature.HasPower<ThingsCelestialCyclePower>(), "Sun must enter with ThingsCelestialCyclePower for Phase 3 relay!");

        // =========================================================================
        // 4) PHASE 2 (COLOSSAL SUN): Full 5-Turn Deterministic Cycle (A0, 1P)
        // =========================================================================
        if (hero0.GetPower<WeakPower>() is { } wk) await PowerCmd.Remove(wk);
        if (hero0.GetPower<FrailPower>() is { } fr) await PowerCmd.Remove(fr);
        if (hero0.GetPower<VulnerablePower>() is { } vu) await PowerCmd.Remove(vu);

        // Sun T1: SOLAR_RAY_MOVE (18 dmg + 1 Vuln + Corona 1->2)
        sun0.RollMove(state0.Allies);
        Assert(sun0.NextMove.Id == ThingsSunCelestial.SolarRayMoveId, $"Sun T1 expected SOLAR_RAY_MOVE");
        hero0.SetCurrentHpInternal(80);
        int sunHpT1 = hero0.CurrentHp;
        await sun0.PerformMove();
        Assert(sunHpT1 - hero0.CurrentHp == 18, $"Sun T1 SolarRay expected 18 dmg, dealt {sunHpT1 - hero0.CurrentHp}");
        Assert(sun0.Creature.GetPowerAmount<ThingsSolarCoronaPower>() == 2, "Sun T1 must advance Corona -> 2");

        // Sun T2: SOLAR_PROMINENCE_MOVE (4x5=20 + 2 Sunstroke + Corona 2->3)
        if (hero0.GetPower<VulnerablePower>() is { } svuln) await PowerCmd.Remove(svuln);
        sun0.RollMove(state0.Allies);
        Assert(sun0.NextMove.Id == ThingsSunCelestial.SolarProminenceMoveId, $"Sun T2 expected SOLAR_PROMINENCE_MOVE");
        hero0.SetCurrentHpInternal(80);
        int sunHpT2 = hero0.CurrentHp;
        await sun0.PerformMove();
        Assert(sunHpT2 - hero0.CurrentHp == 20, $"Sun T2 SolarProminence expected 20 dmg, dealt {sunHpT2 - hero0.CurrentHp}");
        Assert(sun0.Creature.GetPowerAmount<ThingsSolarCoronaPower>() == 3, "Sun T2 must advance Corona -> 3");

        // Sun T3: SCORCHING_HALO_MOVE (28 Block + 1 Str + SolarScorch queued)
        sun0.RollMove(state0.Allies);
        Assert(sun0.NextMove.Id == ThingsSunCelestial.ScorchingHaloMoveId, $"Sun T3 expected SCORCHING_HALO_MOVE");
        await sun0.PerformMove();
        var scorchPower = hero0.GetPower<ThingsSolarScorchPower>()!;
        Assert(scorchPower != null && scorchPower.Pending, "Sun T3 must queue ThingsSolarScorchPower");

        // Verify Attack Ignition + Adoption of already-Aflame Attack
        foreach (var existing in hand.Cards.ToArray())
            await CardPileCmd.Add(existing, PileType.Discard);
        CardModel satk1 = state0.CreateCard<StrikeIronclad>(player0);
        CardModel satk2 = state0.CreateCard<StrikeIronclad>(player0);
        CardModel sskl1 = state0.CreateCard<DefendIronclad>(player0);
        await CardPileCmd.Add([satk1, satk2, sskl1], PileType.Hand);
        await CardCmd.AfflictAndPreview<ThingsAflame>([satk2], 1, CardPreviewStyle.None); // Pre-ignited (e.g. Sunscorched)
        await scorchPower!.AfterPlayerTurnStartLate(new ThrowingPlayerChoiceContext(), player0);
        Assert(scorchPower!.OwnsCard(satk1) && scorchPower.OwnsCard(satk2) && !scorchPower.OwnsCard(sskl1),
            "SolarScorch must ignite Attacks AND adopt already-Aflame Attacks while leaving Skills untouched");
        await PowerCmd.Remove(scorchPower!);

        // Sun T4: ZENITH_BLAZE_MOVE ((10+12+1)*2 = 46 dmg; resets Corona -> 1)
        sun0.RollMove(state0.Allies);
        Assert(sun0.NextMove.Id == ThingsSunCelestial.ZenithBlazeMoveId, $"Sun T4 expected ZENITH_BLAZE_MOVE");
        hero0.SetCurrentHpInternal(80);
        int sunHpT4 = hero0.CurrentHp;
        await sun0.PerformMove();
        Assert(sunHpT4 - hero0.CurrentHp == 46, $"Sun T4 ZenithBlaze expected 46 dmg, dealt {sunHpT4 - hero0.CurrentHp}");
        Assert(sun0.Creature.GetPowerAmount<ThingsSolarCoronaPower>() == 1, "Sun T4 must reset Corona -> 1");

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
        Assert(eclipse0.Creature.MaxHp == 320 && eclipse0.Creature.CurrentHp == 320, $"A0 Eclipse HP expected 320, got {eclipse0.Creature.MaxHp}");
        var syzygy0 = eclipse0.Creature.GetPower<ThingsSyzygyCoronaPower>()!;
        Assert(syzygy0 != null && syzygy0.Amount == 1, "Eclipse must enter combat with 1 ThingsSyzygyCoronaPower stack");

        // =========================================================================
        // 6) PHASE 3 (TOTAL SOLAR ECLIPSE): 4-Turn Cycle + Hand Melting Warning & Rescue/Exhaust!
        // =========================================================================
        // Eclipse T1: TOTALITY_DESCENT_MOVE (18 dmg + 1 Weak + 1 Vuln + 1 TidalDrench + 1 Sunstroke + Syzygy 1 -> 2)
        int drenchBeforeE1 = player0.PlayerCombatState!.DiscardPile.Cards.Count(c => c is ThingsTidalDrenchCard);
        int sunstrokeBeforeE1 = player0.PlayerCombatState!.DiscardPile.Cards.Count(c => c is ThingsSunstrokeCard);
        eclipse0.RollMove(state0.Allies);
        Assert(eclipse0.NextMove.Id == ThingsEclipseCelestial.TotalityDescentMoveId, $"Eclipse T1 expected TOTALITY_DESCENT_MOVE");
        hero0.SetCurrentHpInternal(80);
        int eHpT1 = hero0.CurrentHp;
        await eclipse0.PerformMove();
        Assert(eHpT1 - hero0.CurrentHp == 18, $"Eclipse T1 expected 18 dmg, dealt {eHpT1 - hero0.CurrentHp}");
        Assert(hero0.GetPowerAmount<WeakPower>() >= 1 && hero0.GetPowerAmount<VulnerablePower>() >= 1,
            "Eclipse T1 must apply Weak & Vulnerable");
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
        Assert(eclipse0.Creature.Block == blockBeforeFlush0 && syzygy0.Amount == 2,
            "Rescuing all warned cards must result in 0 melts and 0 empowerment");

        // Eclipse T2: CORONAL_MELT_MOVE (26 Block + 1 Str + queues +1 bonus Melt -> 2 cards warned next turn on A0!)
        await syzygy0.BeforeSideTurnStart(new ThrowingPlayerChoiceContext(), CombatSide.Enemy, state0.Allies, state0);
        eclipse0.RollMove(state0.Allies);
        Assert(eclipse0.NextMove.Id == ThingsEclipseCelestial.CoronalMeltMoveId, $"Eclipse T2 expected CORONAL_MELT_MOVE");
        await eclipse0.PerformMove();
        Assert(eclipse0.Creature.Block == 26, $"Eclipse T2 expected 26 Block, got {eclipse0.Creature.Block}");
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

        // Play warnedBonus[0] to rescue it; leave warnedBonus[1] in Hand to MELT!
        await syzygy0.AfterCardPlayed(new ThrowingPlayerChoiceContext(), MakePlay(warnedBonus[0], player0, eclipse0.Creature));
        Assert(warnedBonus[0].Affliction == null, "Rescued card must clear ThingsMelting");
        CardModel doomCard = warnedBonus[1];
        int blockBeforeMelt = eclipse0.Creature.Block;
        await syzygy0.BeforeFlush(new ThrowingPlayerChoiceContext(), player0);
        Assert(doomCard.Pile?.Type == PileType.Exhaust && doomCard.Affliction == null,
            $"Unplayed warned card must MELT and Exhaust at turn end (pile={doomCard.Pile?.Type})");
        Assert(syzygy0.Amount == 3, $"Melting 1 card must empower Syzygy 2 -> 3, got {syzygy0.Amount}");
        Assert(eclipse0.Creature.Block == blockBeforeMelt + 8,
            $"Melting 1 card on A0 must grant +8 Block (expected {blockBeforeMelt + 8}, got {eclipse0.Creature.Block})");

        // Eclipse T3: CORONAL_MAELSTROM_MOVE ((3 + 1 Str) x 6 = 24 dmg + 1 Drench + 1 Sunstroke)
        if (hero0.GetPower<VulnerablePower>() is { } evuln) await PowerCmd.Remove(evuln);
        eclipse0.RollMove(state0.Allies);
        Assert(eclipse0.NextMove.Id == ThingsEclipseCelestial.CoronalMaelstromMoveId, $"Eclipse T3 expected CORONAL_MAELSTROM_MOVE");
        hero0.SetCurrentHpInternal(80);
        int eHpT3 = hero0.CurrentHp;
        await eclipse0.PerformMove();
        Assert(eHpT3 - hero0.CurrentHp == 24, $"Eclipse T3 CoronalMaelstrom expected (3+1)*6=24 dmg, dealt {eHpT3 - hero0.CurrentHp}");

        // Eclipse T4: DIAMOND_RING_MOVE ((12 + 3*5 + 1 Str) x 2 = 28x2 = 56 dmg; resets Syzygy -> 1; loops to CORONAL_MELT_MOVE!)
        eclipse0.RollMove(state0.Allies);
        Assert(eclipse0.NextMove.Id == ThingsEclipseCelestial.DiamondRingMoveId, $"Eclipse T4 expected DIAMOND_RING_MOVE");
        Assert(eclipse0.IsDiamondRingIntentOrActive, "DiamondRing intent must activate Syzygy Corona bonus damage");
        hero0.SetCurrentHpInternal(80);
        int eHpT4 = hero0.CurrentHp;
        await eclipse0.PerformMove();
        Assert(eHpT4 - hero0.CurrentHp == 56, $"Eclipse T4 DiamondRing expected (12+15+1)*2=56 dmg, dealt {eHpT4 - hero0.CurrentHp}");
        Assert(syzygy0.Amount == 1, "DiamondRing must reset Syzygy back to 1");
        eclipse0.RollMove(state0.Allies);
        Assert(eclipse0.NextMove.Id == ThingsEclipseCelestial.CoronalMeltMoveId,
            $"Eclipse T5 must loop cleanly back to CORONAL_MELT_MOVE, got {eclipse0.NextMove.Id}");

        // Defeating Eclipse cleanly completes the 3-Phase Boss combat!
        await CreatureCmd.Damage(new ThrowingPlayerChoiceContext(), eclipse0.Creature, 9999m, ValueProp.Unblockable | ValueProp.Unpowered, null, null);
        Assert(eclipse0.Creature.IsDead && state0.HittableEnemies.Count == 0, "Defeating Eclipse must leave 0 hittable enemies");
        Assert(!state0.Enemies.Any(e => e.Powers.Any(p => p.ShouldStopCombatFromEnding())),
            "No power may hold combat open once Phase-3 Total Solar Eclipse is defeated");

        // =========================================================================
        // 7) High-Ascension (A9) + 4P Multiplayer + Dread Dominion Sanity (ALL 3 Phases!)
        // =========================================================================
        var (state9, moon9) = SunAndMoonScenario(playerCount: 4, ascension: 9, seed: "sunmoon-a9-4p-3phase");
        await moon9.BeforeCombatStart();
        Assert(moon9.Creature.MaxHp >= 305 * 4, $"A9 4P Moon HP expected >= {305 * 4}, got {moon9.Creature.MaxHp}");

#if STS2_V113_1
        // Verify reworked Dread Dominion grants 1 Artifact + 18 Block (and 0 Strength so 1x18 TidalSurge doesn't explode!)
        ((RunState)state9.RunState).SetDominion(ModelDb.Dominion<ThingsSunAndMoonDominion>());
        var dominion = (ThingsSunAndMoonDominion)state9.RunState.Dominion!;
        var afterEnemiesMethod = typeof(ThingsSunAndMoonDominion).GetMethod("AfterEnemiesEnteredCombat", BindingFlags.Instance | BindingFlags.NonPublic)!;
        await (Task)afterEnemiesMethod.Invoke(dominion, [new[] { moon9.Creature }])!;
        // ArtifactPower natively scales with player count in 4P multiplayer (1 x 4 = 4)!
        Assert(moon9.Creature.GetPowerAmount<ArtifactPower>() >= 1 && moon9.Creature.Block == 18 && moon9.Creature.GetPowerAmount<StrengthPower>() == 0,
            $"Reworked Dread Dominion must grant Artifact (>=1, 4P scaled) + 18 Block + 0 Str (got Art={moon9.Creature.GetPowerAmount<ArtifactPower>()}, Blk={moon9.Creature.Block}, Str={moon9.Creature.GetPowerAmount<StrengthPower>()})");
#endif

        // Transition Moon -> Sun -> Eclipse on A9 4P
        await CreatureCmd.Damage(new ThrowingPlayerChoiceContext(), moon9.Creature, 99999m, ValueProp.Unblockable | ValueProp.Unpowered, null, null);
        await moon9.PerformMove(); // MOON_SET_MOVE
        await moon9.PerformMove(); // DAWN_REST_MOVE -> Sun
        var sun9 = (ThingsSunCelestial)state9.Enemies[0].Monster!;
        Assert(sun9.Creature.MaxHp >= 325 * 4, $"A9 4P Sun HP expected >= {325 * 4}, got {sun9.Creature.MaxHp}");

        await CreatureCmd.Damage(new ThrowingPlayerChoiceContext(), sun9.Creature, 99999m, ValueProp.Unblockable | ValueProp.Unpowered, null, null);
        await sun9.PerformMove(); // ECLIPSE_CONVERGENCE_MOVE -> Eclipse
        Assert(state9.Enemies.Count == 1 && state9.Enemies[0].Monster is ThingsEclipseCelestial, "A9 4P Eclipse must spawn cleanly");
        var eclipse9 = (ThingsEclipseCelestial)state9.Enemies[0].Monster!;
        Assert(eclipse9.Creature.MaxHp >= 350 * 4, $"A9 4P Eclipse HP expected >= {350 * 4}, got {eclipse9.Creature.MaxHp}");
        Assert(eclipse9.CoronalMeltBonusCards == 2, $"A9 CoronalMeltBonusCards expected 2 (total 3 warned), got {eclipse9.CoronalMeltBonusCards}");
        Assert(eclipse9.CoronalMaelstromHitCount == 7, $"A9 CoronalMaelstromHitCount expected 7, got {eclipse9.CoronalMaelstromHitCount}");

        // Verify shared-turn multiplayer Melting warning gives ALL 4 players the bonus count!
        var syz9 = eclipse9.Creature.GetPower<ThingsSyzygyCoronaPower>()!;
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
        Assert(zhsEclCode == "#A????" && zhsEclTitle.Contains("\u66C0", StringComparison.Ordinal),
            $"zhs Eclipse banner loc mismatch (must contain U+66C0 '曀'): code='{zhsEclCode}', title='{zhsEclTitle}'");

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
        Assert(engEclCode == "#A????" && engEclTitle.Contains("Eclipse", StringComparison.Ordinal),
            $"eng Eclipse banner loc mismatch: code='{engEclCode}', title='{engEclTitle}'");
        LocManager.Instance.SetLanguage("zhs");

        DeactivateSyntheticCombat();
        GD.Print("SunAndMoon 3-Phase action regression: PASS (Moon 280 -> Dawn -> Sun 300 -> 2-Beat Eclipse Convergence -> Eclipse 320 + Melting Warning/Rescue/Exhaust + Dread Dominion + TokenCardPool + 4P + Banner Loc OK)");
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

        // Verify live Phase 3 Eclipse, Maelstrom & Time-Dilation kinematics state machine
        rig.BeginSunRise(0.4f);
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
        rig.PulseEclipseMaelstromHit(0, 6);
        Assert(rig.CurrentTidalStage == NSunAndMoonBossBackground.TidalSurgeStage.HoldFlood
            && rig.CurrentSolarFlareStage == NSunAndMoonBossBackground.SolarFlareStage.HoldFlare,
            "Coronal Maelstrom must drive BOTH TidalWave and SolarFlare simultaneously!");
        rig.BeginEclipseMaelstromEnd(1.4f);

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
        await CapturePngAsync(Path.Combine(output, "eclipse_04_totality_4p.png"));

        // Still 5: 【日冕熔蚀】 Molten Obsidian-Gold Corona + Live Boss HUD!
        rig.SetDeterministicVisualState(timeSec: 5.0f, travelOffset: 0.24f, moonRise: 1.0f, moonSpin: 0.31f, tideFloodLevel: 0f, tideRecede: 0f, tideHitPulse: 0f, deckWetness: 0f, dawnProgress: 1.0f, sunDaylightMix: 1.0f, sunRise: 1.0f, sunSpin: 0.36f, sunLuminance: 1.32f, flareLevel: 0f, flareRecede: 0f, flareHitPulse: 0f, deckHeat: 0.55f, eclipseMix: 1.0f, eclipseWarning: 0.0f, eclipseConvergence: 1.0f, diamondRingPulse: 0.0f, syzygyLevel: 0.85f, eclipseMelt: 1.0f, cinematicFlash: 0.0f, cinematicVignette: 0.22f, cinematicZoom: 1.0f);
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

        // Still 9 (NEW A-#5): Museum Archive Banner Resolved (#A???? / 未竟之作 · 曀 — verifies U+66C0 glyph & HUD clearance!)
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

        NSunAndMoonArchiveBanner? animBanner = null;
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

            // Drive Museum Archive Fusion Banner smoothly across Totality transition (f = 78..122)
            if (f is >= 78 and <= 122)
            {
                float bp = (f - 78) / 44.0f;
                if (animBanner == null)
                    animBanner = NSunAndMoonArchiveBanner.CreateDeterministicPreview(world, SunAndMoonBannerMode.EclipseFusion, bp, view.Size, forceZhs: true);
                else
                    animBanner.SetDeterministicProgress(bp);
            }
            else if (animBanner != null)
            {
                animBanner.QueueFree();
                animBanner = null;
            }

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
        animBanner?.QueueFree();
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
                // 0.0s .. 1.7s: #A0002 + #A0003 slide -> chromatic glitch collapse -> #A???? 未竟之作 · 曀 lock!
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
