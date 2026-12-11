using System.Reflection;
using System.Text.Json;
using Godot;
using MegaCrit.Sts2.Core.Combat;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Ascension;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.Entities.Creatures;
using MegaCrit.Sts2.Core.Entities.Players;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.Hooks;
using MegaCrit.Sts2.Core.Map;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Models.Cards;
using MegaCrit.Sts2.Core.Models.Powers;
using MegaCrit.Sts2.Core.MonsterMoves.Intents;
using MegaCrit.Sts2.Core.Multiplayer;
using MegaCrit.Sts2.Core.Rooms;
using MegaCrit.Sts2.Core.Runs;
using MegaCrit.Sts2.Core.ValueProps;
using STS2_Things.Acts;
using STS2_Things.Afflictions;
using STS2_Things.Cards;
using STS2_Things.Encounters;
using STS2_Things.Monsters;
using STS2_Things.Powers;

public partial class DepthsProbeNode
{
    private static readonly ThrowingPlayerChoiceContext Choice = new();
    // Independent specification: include the old entries as regression controls.
    private static readonly Dictionary<Type, Type[]> StrongRosterContracts = new()
    {
        [typeof(ThingsLanternFishEncounter)] = [typeof(ThingsLanternFish), typeof(ThingsLanternFish), typeof(ThingsLanternFish)],
        [typeof(ThingsSanguineLeechEncounter)] = [typeof(ThingsSanguineLeech), typeof(ThingsSanguineLeech), typeof(ThingsSanguineLeech)],
        [typeof(ThingsLeechMotherEncounter)] = [typeof(ThingsLeechMother)],
        [typeof(ThingsSilkMothTrio)] = [typeof(ThingsSilkMoth), typeof(ThingsGreatSilkMoth), typeof(ThingsSilkMoth)],
        [typeof(ThingsChromaticSlimeWeak)] = [typeof(ThingsChromaticSlimeLarge)],
        [typeof(ThingsSpongeLeechEncounter)] = [typeof(ThingsWaterSponge), typeof(ThingsSanguineLeech), typeof(ThingsSanguineLeech)],
        [typeof(ThingsLanternSpongeEncounter)] = [typeof(ThingsLanternFish), typeof(ThingsWaterSponge), typeof(ThingsLanternFish)],
        [typeof(ThingsSilkSnailEncounter)] = [typeof(ThingsSilkMoth), typeof(ThingsRockSnail), typeof(ThingsSlimeSnail)],
        [typeof(ThingsScalePeelerEncounter)] = [typeof(ThingsScalePeeler), typeof(ThingsRockSnail), typeof(ThingsSlimeSnail)],
        [typeof(ThingsCaveMawLanternEncounter)] = [typeof(ThingsCaveMaw), typeof(ThingsLanternFish)],
    };
    private static readonly Type[] NewStrongTypes = [typeof(ThingsLanternSpongeEncounter), typeof(ThingsSilkSnailEncounter),
        typeof(ThingsCaveMawLanternEncounter), typeof(ThingsScalePeelerEncounter), typeof(ThingsChromaticSlimeWeak)];

    private sealed record Battle(RunState Run, CombatRoom Room, EncounterModel Encounter)
    {
        public CombatState State => Room.CombatState;
        public IReadOnlyList<Player> Players => Run.Players;
        public Creature[] Enemies => State.Enemies.Where(c => c.IsAlive).ToArray();
        public T Monster<T>() where T : MonsterModel => Enemies.Select(c => c.Monster).OfType<T>().Single();
    }

    private static async Task<Battle> StrongBattle(EncounterModel canonical, int players = 1, int ascension = 0, string? seed = null)
    {
        DeactivateSyntheticCombat();
        var run = CreateRun(seed ?? "variety-" + canonical.Id.Entry, players, ascension);
        run.CurrentActIndex = 1;
        typeof(RunManager).GetProperty("State", BindingFlags.NonPublic | BindingFlags.Instance)!.SetValue(RunManager.Instance, run);
        typeof(RunManager).GetProperty("AscensionManager")!.SetValue(RunManager.Instance, NativeAscension(ascension));
        typeof(RunManager).GetProperty("NetService")!.SetValue(RunManager.Instance, new NetSingleplayerGameService());
        var encounter = canonical.ToMutable();
        run.AppendToMapPointHistory(MapPointType.Monster, RoomType.Monster, encounter.Id);
        var room = new CombatRoom(encounter, run);
        run.PushRoom(room);
        foreach (var player in run.Players)
        {
            player.ResetCombatState();
            room.CombatState.AddPlayer(player);
            player.PopulateCombatState(run.Rng.Shuffle, room.CombatState);
        }
        encounter.GenerateMonstersWithSlots(run);
        foreach (var (monster, slot) in encounter.MonstersWithSlots)
        {
            var creature = room.CombatState.CreateCreature(monster, CombatSide.Enemy, slot);
            room.CombatState.AddCreature(creature);
            // CombatState.CreateCreature applies the native multiplayer HP scale.
            monster.SetUpForCombat();
            monster.RollMove(run.Players.Select(p => p.Creature));
        }
        room.CombatState.CurrentSide = CombatSide.Player;
        ActivateSyntheticCombat(room.CombatState);
        await Hook.BeforeCombatStart(run, room.CombatState);
        return new Battle(run, room, encounter);
    }

    private static Task SideEnded(Battle battle, CombatSide side, Creature[] participants)
    {
        var method = typeof(Hook).GetMethod("AfterSideTurnEnd", BindingFlags.Public | BindingFlags.Static)
            ?? typeof(Hook).GetMethod("AfterTurnEnd", BindingFlags.Public | BindingFlags.Static)!;
        return (Task)method.Invoke(null, [battle.State, side, participants])!;
    }

    private static Task SideEnding(Battle battle, CombatSide side, Creature[] participants)
    {
        var method = typeof(Hook).GetMethod("BeforeSideTurnEnd", BindingFlags.Public | BindingFlags.Static)
            ?? typeof(Hook).GetMethod("BeforeTurnEnd", BindingFlags.Public | BindingFlags.Static)!;
        object?[] args = method.GetParameters().Length == 4
            ? [battle.State, side, participants, null]
            : [battle.State, side, participants];
        return (Task)method.Invoke(null, args)!;
    }

    private static async Task EndPlayer(Battle battle, Player player)
    {
        var method = typeof(CombatManager).GetMethod("DoTurnEnd", BindingFlags.Instance | BindingFlags.NonPublic)!;
        object?[] args = method.GetParameters().Length == 3
            ? [typeof(CombatManager).GetField("_turnState", BindingFlags.Instance | BindingFlags.NonPublic)!.GetValue(CombatManager.Instance), player, Choice]
            : [player, Choice];
        await (Task)method.Invoke(CombatManager.Instance, args)!;
    }

    private async Task VerifyStrongEncounters()
    {
        Type? atlasType = typeof(ModelDb).Assembly.GetType("MegaCrit.Sts2.Core.Assets.AtlasResourceLoader");
        ResourceFormatLoader? atlas = atlasType == null ? null : (ResourceFormatLoader)Activator.CreateInstance(atlasType)!;
        if (atlas != null) ResourceLoader.AddResourceFormatLoader(atlas, true);
        var records = new List<object>();
        var normal = ModelDb.Act<ThingsDepths>().AllRegularEncounters.ToArray();
        Assert(!ModelDb.Act<MegaCrit.Sts2.Core.Models.Acts.Hive>().AllEncounters.Any(e => StrongRosterContracts.ContainsKey(e.GetType())), "Strong additions stay in Depths.");
        foreach (var canonical in normal)
        foreach (int players in new[] { 1, 2, 3, 4 })
        foreach (int ascension in new[] { 0, 20 })
        {
            var b = await StrongBattle(canonical, players, ascension);
            Type[] actual = b.Encounter.MonstersWithSlots.Select(x => x.Item1.GetType()).ToArray();
            Type[] expected = StrongRosterContracts[canonical.GetType()];
            Assert(actual.Take(expected.Length).SequenceEqual(expected), "Roster contract: " + canonical.Id.Entry);
            Assert(actual.Length == expected.Length, "No missing/extra enemy.");
            if (canonical is ThingsLanternSpongeEncounter)
            {
                Assert(b.Encounter.Slots.SequenceEqual(["fish_1", "sponge", "fish_2"]),
                    "LanternSpongeEncounter uses ['fish_1', 'sponge', 'fish_2'] slots.");
                var fishes = b.Encounter.MonstersWithSlots
                    .Where(x => x.Item1 is ThingsLanternFish)
                    .ToArray();
                Assert(fishes.Length == 2
                    && fishes[0].Item2 == "fish_1" && ((ThingsLanternFish)fishes[0].Item1).OpeningPhase == 0
                    && fishes[1].Item2 == "fish_2" && ((ThingsLanternFish)fishes[1].Item1).OpeningPhase == 1,
                    "LanternSpongeEncounter staggers fish_1 (phase 0) and fish_2 (phase 1).");
            }
            Assert(b.Enemies.Select(c => c.SlotName).Distinct().Count() == actual.Length, "Occupied slots are unique.");
            Assert(b.Enemies.All(c => b.Encounter.Slots.Contains(c.SlotName!)), "Every enemy has a declared slot.");
            var slots = b.Encounter.CreateScene();
            Assert(b.Enemies.All(c => slots.HasNode(c.SlotName!)), "Shipping scene contains every occupied slot.");
            slots.Free();
            if (players == 1 && ascension == 0)
            {
                foreach (var creature in b.Enemies)
                {
                    var visuals = creature.Monster!.CreateVisuals();
                    Assert(visuals != null && visuals.HasNode("Bounds") && visuals.HasNode("IntentPos"), "Native creature resource and HUD anchors load.");
                    _resourceFixtures.Add(visuals!);
                    foreach (string path in creature.Monster!.AssetPaths)
                        Assert(ResourceLoader.Exists(path), "Monster asset exists: " + path);
                }
                var bg = b.Encounter.CreateBackground(b.Run.Act, b.Run.Rng.UpFront);
                _resourceFixtures.Add(bg);
                Assert(bg.HasNode("Layer_00") && bg.HasNode("Foreground"), "Native custom background loads.");
            }
            records.Add(await ExerciseStrongBattle(b, ascension));
        }
        await VerifySnailInteractions();
        await VerifyMawInteractions();
        await VerifyEliteMechanics();
        if (atlas != null) ResourceLoader.RemoveResourceFormatLoader(atlas);
        File.WriteAllText(Path.Combine(_output, "strong-combat-cases.json"), JsonSerializer.Serialize(records, new JsonSerializerOptions { WriteIndented = true }));
        GD.Print($"PASS {records.Count} native strong combat cases: 1-4 players, A0/A20, eight rounds, defeat and temporary-card isolation.");
    }

    private static async Task<object> ExerciseStrongBattle(Battle b, int ascension, string? seed = null)
    {
        foreach (var player in b.Players) { player.Creature.SetMaxHpInternal(10000); player.Creature.SetCurrentHpInternal(10000); }
        var moves = new Dictionary<string, HashSet<string>>();
        for (int turn = 0; turn < 8; turn++)
        {
            b.State.CurrentSide = CombatSide.Player;
            foreach (var player in b.Players)
            {
                await player.Creature.AfterTurnStart(CombatSide.Player);
                await PlayerCmd.SetEnergy(3, player);
                await Hook.BeforeHandDraw(b.State, player, Choice);
                await CardPileCmd.Draw(Choice, 5, player);
                await Hook.AfterPlayerTurnStart(b.State, Choice, player);
                Assert(player.PlayerCombatState!.Hand.Cards.All(card => card.Owner == player), "Card ownership across combined powers.");
            }
            await SideEnding(b, CombatSide.Player, b.Players.Select(p => p.Creature).ToArray());
            foreach (var player in b.Players) await EndPlayer(b, player);
            await SideEnded(b, CombatSide.Player, b.Players.Select(p => p.Creature).ToArray());
            b.State.CurrentSide = CombatSide.Enemy;
            var participants = b.Enemies;
            foreach (var creature in participants)
            {
                await creature.AfterTurnStart(CombatSide.Enemy);
                var monster = creature.Monster!;
                if (!moves.TryGetValue(monster.Id.Entry, out var seen)) moves[monster.Id.Entry] = seen = [];
                seen.Add(monster.NextMove.Id);
                Assert(monster.NextMove.Intents.Any(), "Every move supplies an intent.");
                await monster.PerformMove();
            }
            await SideEnding(b, CombatSide.Enemy, participants);
            await SideEnded(b, CombatSide.Enemy, participants);
            b.State.CurrentSide = CombatSide.Player;
            foreach (var creature in b.Enemies) creature.Monster!.RollMove(b.Players.Select(p => p.Creature));
        }
        Assert(b.Players.All(p => p.Creature.IsAlive), "Fixture survives full state cycles.");
        foreach (var player in b.Players)
            Assert(!player.Deck.Cards.Any(c => c.Type == CardType.Status || c is ThingsSnailCrystalChip), "Temporary enemy cards never enter permanent decks.");
        int kills = 0;
        while (b.Enemies.Length > 0 && kills < 12)
        {
            var target = b.Enemies.OrderBy(c => c.Monster is ThingsHumanFaceColumn column ? column.Level : -1).First();
            await CreatureCmd.Damage(Choice, target, 99999, ValueProp.Unpowered, b.Players[0].Creature);
            Assert(!target.IsAlive, "Native lethal damage finishes the targeted enemy.");
            kills++;
        }
        Assert(b.Enemies.Length == 0, "All enemies, including column reserves and chromatic slime splits, can be defeated.");
        if (b.Encounter is ThingsChromaticSlimeWeak)
            Assert(kills == 7, $"Death-split Chromatic Slime chain requires 7 kills (1 Large -> 2 Medium -> 4 Small), got {kills}.");
        DeactivateSyntheticCombat();
        return new { encounter = b.Encounter.Id.Entry, players = b.Players.Count, ascension, seed, turns = 8, kills,
            moves = moves.ToDictionary(kv => kv.Key, kv => kv.Value.Order().ToArray()) };
    }

    private async Task VerifyStandaloneColumns()
    {
        var canonical = ModelDb.Encounter<ThingsHumanFaceColumnEncounter>();
        Assert(canonical.RoomType == RoomType.Elite, "Human-Faced Column belongs to the Depths elite pool.");
        var records = new List<object>();
        foreach (string seed in new[] { "column-solo-0", "column-solo-1", "column-solo-2" })
        foreach (int players in new[] { 1, 2, 3, 4 })
        foreach (int ascension in new[] { 0, 20 })
        {
            var b = await StrongBattle(canonical, players, ascension, seed);
            Assert(b.Enemies.Length == 3 && b.Enemies.All(c => c.Monster is ThingsHumanFaceColumn),
                "Standalone strong column has three visible discs and no companion, for every tested seed");
            var slots = b.Encounter.CreateScene();
            Assert(b.Enemies.Select(c => c.SlotName).Distinct().Count() == 3 &&
                b.Enemies.All(c => slots.HasNode(c.SlotName!)), "All three discs occupy their native scene slots");
            slots.Free();
            records.Add(await ExerciseStrongBattle(b, ascension, seed));
        }
        File.WriteAllText(Path.Combine(_output, "column-standalone-cases.json"),
            JsonSerializer.Serialize(records, new JsonSerializerOptions { WriteIndented = true }));
        GD.Print($"PASS {records.Count} standalone strong-column combat cases: three seeds, 1-4 players, A0/A20, eight rounds and defeat.");
    }

    private static async Task VerifySnailInteractions()
    {
        foreach (int players in new[] { 1, 4 })
        foreach (var canonical in new EncounterModel[] { ModelDb.Encounter<ThingsScalePeelerEncounter>(), ModelDb.Encounter<ThingsSilkSnailEncounter>() })
        {
            var b = await StrongBattle(canonical, players);
            var mender = b.Monster<ThingsSlimeSnail>();
            var rock = b.Monster<ThingsRockSnail>();
            Assert(rock.HasShell, "Mender begins with a repairable ally.");
            await mender.PerformMove();
            mender.RollMove(b.Players.Select(p => p.Creature));
            Assert(mender.NextMove.Id == "REPAIR_MOVE", "Mender advertises repair with an intact shell.");
            decimal block = rock.Creature.Block;
            await mender.PerformMove();
            decimal expectedRepair = players == 1 ? 5 : 24; // Native 4 * 1.2 scale, then truncate.
            Assert(rock.Creature.Block == block + expectedRepair, $"Repair applies native multiplayer scaling: {players}p, {block} -> {rock.Creature.Block}.");
            mender.RollMove(b.Players.Select(p => p.Creature));
            await mender.PerformMove();
            mender.RollMove(b.Players.Select(p => p.Creature));
            int crawl = rock.CrawlsRemaining;
            await CreatureCmd.Damage(Choice, rock.Creature, rock.Creature.Block, ValueProp.Unpowered, b.Players[0].Creature);
            Assert(!rock.HasShell && rock.Creature.IsAlive, "Exact-block hit breaks shell without killing.");
            Assert(mender.NextMove.Id == "BITE_MOVE", "Repair intent becomes bite when no repair target remains.");
            Assert(rock.CrawlsRemaining == crawl + 1, "Broken rock shell delays crush once.");
            DeactivateSyntheticCombat();
        }
        foreach (int players in new[] { 1, 4 })
        {
            var b = await StrongBattle(ModelDb.Encounter<ThingsSnailTrioWeak>(), players);
            var crystal = b.Monster<ThingsCrystalSnail>();
            Assert(crystal.HasShell, "Crystal snail begins with an intact shell.");
            await CreatureCmd.Damage(Choice, crystal.Creature, crystal.Creature.Block, ValueProp.Unpowered, b.Players[0].Creature);
            Assert(!crystal.HasShell && crystal.Creature.IsAlive, "Exact-block hit breaks crystal shell without killing.");
            Assert(crystal.NextMove.Id == "BARE_BUMP_MOVE", "Broken crystal shell stops retreating.");
            foreach (var player in b.Players)
                Assert(player.PlayerCombatState!.DiscardPile.Cards.OfType<ThingsSnailCrystalChip>().Count() == 1,
                    "Each player receives exactly one crystal chip.");
            DeactivateSyntheticCombat();
        }
        {
            // Verify A9+ Snail upgrades: Rock Snail starts at CRAWL_1_MOVE (1 crawl -> Crush) and Slime Snail applies 2 Weak.
            var bHigh = await StrongBattle(ModelDb.Encounter<ThingsSnailTrioWeak>(), 1, ascension: 20);
            var rockHigh = bHigh.Monster<ThingsRockSnail>();
            var slimeHigh = bHigh.Monster<ThingsSlimeSnail>();
            Assert(rockHigh.CrawlsRemaining == 1 && rockHigh.NextMove.Id == "CRAWL_1_MOVE",
                "A9+ Rock Snail starts at 1 crawl remaining (CRAWL_1_MOVE).");
            await slimeHigh.PerformMove(); // SPIT_MOVE
            Assert(bHigh.Players[0].Creature.GetPowerAmount<WeakPower>() == 2,
                "A9+ Slime Snail Spit applies 2 Weak.");
            DeactivateSyntheticCombat();
        }
        GD.Print("PASS snail repair, live intent refresh, exact shell breaks, per-player rewards, crawl delay, and A9+ upgrades.");
    }

    private static async Task VerifyMawInteractions()
    {
        foreach (var canonical in new EncounterModel[] { ModelDb.Encounter<ThingsCaveMawWeak>(), ModelDb.Encounter<ThingsCaveMawLanternEncounter>() })
        foreach (int players in new[] { 1, 4 })
        foreach (int ascension in new[] { 0, 20 })
        {
            var b = await StrongBattle(canonical, players, ascension);
            foreach (var player in b.Players) { player.Creature.SetMaxHpInternal(1000); player.Creature.SetCurrentHpInternal(1000); }
            var maw = b.Monster<ThingsCaveMaw>();
            int expectedDebris = ascension == 0 ? 2 : 3;
            int expectedBlockPerCard = ascension == 0 ? 10 : 12;
            int expectedStrengthCap = ascension == 0 ? 3 : 4;
            Assert(maw.MinInitialHp == (ascension == 0 ? 74 : 82) && maw.MaxInitialHp == (ascension == 0 ? 80 : 88),
                "Cave Maw uses updated 74-80 (A0) / 82-88 (A8+) HP band.");
            Assert(ThingsCaveMaw.BlockPerCard == expectedBlockPerCard && ThingsCaveMaw.StrengthPerMeal == expectedStrengthCap &&
                   maw.Creature.GetPower<ThingsCaveMawAppetitePower>()?.DynamicVars["BlockPerCard"].IntValue == expectedBlockPerCard &&
                   maw.Creature.GetPower<ThingsCaveMawAppetitePower>()?.DynamicVars["StrengthCap"].IntValue == expectedStrengthCap,
                $"Cave Maw exposes BlockPerCard={expectedBlockPerCard} and StrengthPerMeal={expectedStrengthCap}.");
            await maw.PerformMove();
            foreach (var player in b.Players)
            {
                var debris = player.PlayerCombatState!.Hand.Cards.OfType<Debris>().ToArray();
                Assert(debris.Length == expectedDebris && debris.All(c => c.Keywords.Contains(CardKeyword.Retain)),
                    $"Maw offers {expectedDebris} retained vanilla Debris to each player.");
                await EndPlayer(b, player);
            }
            maw.RollMove(b.Players.Select(p => p.Creature));
            Assert(maw.NextMove.Id == "DEVOUR_MOVE", "Offer transitions to Devour.");
            int expectedDevourDamage = ascension == 0 ? 14 : 17;
            Assert(maw.NextMove.Intents.OfType<SingleAttackIntent>().Single().GetTotalDamage([b.Players[0].Creature], maw.Creature) == expectedDevourDamage &&
                   maw.NextMove.Intents.OfType<BuffIntent>().Count() == 1 &&
                   maw.NextMove.Intents.OfType<DefendIntent>().Count() == 1,
                "Devour advertises SingleAttackIntent(14/17) + BuffIntent + DefendIntent.");
            await maw.Creature.AfterTurnStart(CombatSide.Enemy);
            int playerHpBefore = b.Players[0].Creature.CurrentHp;
            await maw.PerformMove();
            Assert(playerHpBefore - b.Players[0].Creature.CurrentHp == expectedDevourDamage,
                "Devour lands its 14/17 light attack before consuming Status cards.");
            int consumed = players * expectedDebris;
            decimal expectedMealBlock = consumed * expectedBlockPerCard;
            Assert(maw.Creature.Block == expectedMealBlock,
                $"Devour grants {expectedBlockPerCard} Block per consumed Status card linearly via ValueProp.Unpowered ({maw.Creature.Block} vs {expectedMealBlock}).");
            foreach (var player in b.Players)
                Assert(player.PlayerCombatState!.ExhaustPile.Cards.OfType<Debris>().Count() == expectedDebris, "Devour exhausts retained Debris for every player.");
            int expectedMealStrength = Math.Min(players > 1 ? (consumed + players - 1) / players : consumed, expectedStrengthCap);
            Assert(maw.Creature.GetPower<StrengthPower>()?.Amount == expectedMealStrength,
                $"Maw receives per-player averaged Strength ({expectedMealStrength}) capped at {expectedStrengthCap} after the meal (got {maw.Creature.GetPower<StrengthPower>()?.Amount}).");
            DeactivateSyntheticCombat();
        }
        {
            // 4P partial clear (3/8 Debris left -> ceil(3/4) = +1 Strength) and 4P Block cap with extra Status cards.
            var bPartial = await StrongBattle(ModelDb.Encounter<ThingsCaveMawWeak>(), 4, ascension: 0);
            foreach (var player in bPartial.Players) { player.Creature.SetMaxHpInternal(1000); player.Creature.SetCurrentHpInternal(1000); }
            var maw = bPartial.Monster<ThingsCaveMaw>();
            await maw.PerformMove(); // Offers 2 Debris per player (8 total).
            int toExhaust = 5;
            foreach (var player in bPartial.Players)
            {
                foreach (var d in player.PlayerCombatState!.Hand.Cards.OfType<Debris>().ToArray())
                {
                    if (toExhaust <= 0) break;
                    await CardCmd.Exhaust(Choice, d, skipVisuals: true);
                    toExhaust--;
                }
                await EndPlayer(bPartial, player);
            }
            maw.RollMove(bPartial.Players.Select(p => p.Creature));
            await maw.Creature.AfterTurnStart(CombatSide.Enemy);
            await maw.PerformMove();
            Assert(maw.Creature.GetPower<StrengthPower>()?.Amount == 1 && maw.Creature.Block == 30,
                $"4P partial Cave Maw (3/8 Debris) grants ceil(3/4)=1 Strength and 30 Block, got Str={maw.Creature.GetPower<StrengthPower>()?.Amount} Block={maw.Creature.Block}.");
            DeactivateSyntheticCombat();

            var bCap = await StrongBattle(ModelDb.Encounter<ThingsCaveMawWeak>(), 4, ascension: 0);
            foreach (var player in bCap.Players) { player.Creature.SetMaxHpInternal(1000); player.Creature.SetCurrentHpInternal(1000); }
            var mawCap = bCap.Monster<ThingsCaveMaw>();
            await mawCap.PerformMove(); // 8 Debris (cap = 4 * 2 = 8 cards -> 80 Block).
            foreach (var player in bCap.Players)
            {
                await EndPlayer(bCap, player);
                var extra = bCap.State.CreateCard<Wound>(player);
                await CardPileCmd.AddGeneratedCardToCombat(extra, PileType.Hand, null);
            }
            mawCap.RollMove(bCap.Players.Select(p => p.Creature));
            await mawCap.Creature.AfterTurnStart(CombatSide.Enemy);
            await mawCap.PerformMove();
            Assert(mawCap.Creature.Block == 80 && mawCap.Creature.GetPower<StrengthPower>()?.Amount == 3,
                $"4P Cave Maw caps Devour Block at rawPlayers * DebrisCount * BlockPerCard (80) and Strength at 3, got Block={mawCap.Creature.Block} Str={mawCap.Creature.GetPower<StrengthPower>()?.Amount}.");
            DeactivateSyntheticCombat();
        }
        Assert(!ModelDb.Card<Debris>().Keywords.Contains(CardKeyword.Retain), "Canonical Debris remains unchanged.");
        GD.Print("PASS both maw encounters, 74-80/82-88 HP, 14/17 Devour attack, 10/12 Block per Status card, 2/3 Debris, 3/4 Strength cap and canonical-card isolation.");
    }

    private static async Task VerifyEliteMechanics()
    {
        foreach (int players in new[] { 1, 4 })
        foreach (int ascension in new[] { 0, 20 })
        {
            var b = await StrongBattle(ModelDb.Encounter<ThingsReverseSalamanderElite>(), players, ascension);
            var salamander = b.Monster<ThingsReverseSalamander>();
            int expectedBlockPerPlayer = ascension == 0 ? 10 : 14;
            int expectedGrowth = ascension == 0 ? 2 : 3;
            int expectedDisplayAmount = players > 1 ? 1 : expectedGrowth;
            Assert(salamander.MinInitialHp == (ascension == 0 ? 150 : 166), "Salamander HP is 150 (A0) / 166 (A8+).");
            Assert(salamander.GrowthAmount == expectedGrowth, "Salamander GrowthAmount is 2 (A0) / 3 (A9+).");
            Assert(salamander.UnplayedRecallBlock == expectedBlockPerPlayer, "Salamander UnplayedRecallBlock is 10 (A0) / 14 (A8+).");
            var playerCreatures = b.Players.Select(p => p.Creature).ToArray();
            foreach (var p in b.Players) { p.Creature.SetMaxHpInternal(1000); p.Creature.SetCurrentHpInternal(1000); }

            // Turn 1: Play a Defend so Turn 2 offers UpstreamRecall; ending Turn 1 has no active offer -> 0 Block.
            b.State.RoundNumber = 1;
            b.State.CurrentSide = CombatSide.Player;
            foreach (var p in b.Players)
            {
                if (p.PlayerCombatState!.TurnNumber == 0) p.PlayerCombatState.IncrementTurnNumber();
                await PlayerCmd.SetEnergy(3, p);
                var defend = p.PlayerCombatState.AllCards.OfType<DefendIronclad>().First();
                if (defend.Pile?.Type != PileType.Hand) await CardPileCmd.Add(defend, PileType.Hand);
                await CardCmd.AutoPlay(Choice, defend, null, skipCardPileVisuals: true);
            }
            await SideEnding(b, CombatSide.Player, playerCreatures);
            Assert(salamander.Creature.Block == 0, "Ending Turn 1 with no offered Reflux card grants 0 Block.");
            foreach (var p in b.Players) await EndPlayer(b, p);
            await SideEnded(b, CombatSide.Player, playerCreatures);

            b.State.CurrentSide = CombatSide.Enemy;
            await Hook.BeforeSideTurnStart(b.State, CombatSide.Enemy, b.Enemies);
            await salamander.Creature.AfterTurnStart(CombatSide.Enemy);
            await Hook.AfterBlockCleared(b.State, salamander.Creature);
            await salamander.PerformMove();
            await SideEnding(b, CombatSide.Enemy, b.Enemies);
            await SideEnded(b, CombatSide.Enemy, b.Enemies);
            salamander.RollMove(playerCreatures);

            // Turn 2: UpstreamRecall is offered into Hand; leave it UNPLAYED and end Player Turn!
            b.State.RoundNumber = 2;
            b.State.CurrentSide = CombatSide.Player;
            await Hook.BeforeSideTurnStart(b.State, CombatSide.Player, playerCreatures);
            foreach (var p in b.Players)
            {
                p.PlayerCombatState!.IncrementTurnNumber();
                await p.Creature.AfterTurnStart(CombatSide.Player);
                await PlayerCmd.SetEnergy(3, p);
                await Hook.AfterPlayerTurnStart(b.State, Choice, p);
                var offeredTurn2 = p.PlayerCombatState.Hand.Cards
                    .Select(c => c.Affliction)
                    .OfType<ThingsUpstreamRecall>()
                    .ToArray();
                Assert(offeredTurn2.Length == 1 && offeredTurn2[0].Amount == expectedDisplayAmount,
                    $"Reverse Current offers last turn's played card with UpstreamRecall (Amount={expectedDisplayAmount} for {players}p, got {(offeredTurn2.Length == 1 ? offeredTurn2[0].Amount.ToString() : "count=" + offeredTurn2.Length)}).");
            }
            await SideEnding(b, CombatSide.Player, playerCreatures);
            int expectedTotalBlock = players * expectedBlockPerPlayer;
            Assert(salamander.Creature.Block == expectedTotalBlock,
                $"Unplayed UpstreamRecall grants {expectedTotalBlock} immediate Block before turn-end orbs.");
            Assert(b.Players.All(p => !p.PlayerCombatState!.AllCards.Any(c => c.Affliction is ThingsUpstreamRecall)),
                "UpstreamRecall affliction clears at turn end.");
            foreach (var p in b.Players) await EndPlayer(b, p);
            await SideEnded(b, CombatSide.Player, playerCreatures);

            // Enemy Turn 2: ClearBlock runs on AfterTurnStart, and AfterBlockCleared carries the unplayed-Reflux Block to Turn 3!
            b.State.CurrentSide = CombatSide.Enemy;
            await Hook.BeforeSideTurnStart(b.State, CombatSide.Enemy, b.Enemies);
            await salamander.Creature.AfterTurnStart(CombatSide.Enemy);
            await Hook.AfterBlockCleared(b.State, salamander.Creature);
            Assert(salamander.Creature.Block == expectedTotalBlock,
                "Unplayed UpstreamRecall Block survives Enemy-turn ClearBlock.");
            await salamander.PerformMove(); // TAIL_WAVE_MOVE (pure attack)
            await SideEnding(b, CombatSide.Enemy, b.Enemies);
            await SideEnded(b, CombatSide.Enemy, b.Enemies);
            salamander.RollMove(playerCreatures);

            b.State.RoundNumber = 3;
            b.State.CurrentSide = CombatSide.Player;
            await Hook.BeforeSideTurnStart(b.State, CombatSide.Player, playerCreatures);
            Assert(salamander.Creature.Block == expectedTotalBlock,
                $"Salamander still holds {expectedTotalBlock} Block on the next Player turn after leaving UpstreamRecall unplayed.");

            // Playing the offered UpstreamRecall card grants Strength and 0 unplayed Block.
            foreach (var p in b.Players)
            {
                p.PlayerCombatState!.IncrementTurnNumber();
                await PlayerCmd.SetEnergy(3, p);
                var defend = p.PlayerCombatState.AllCards.OfType<DefendIronclad>().First();
                if (defend.Pile?.Type != PileType.Hand) await CardPileCmd.Add(defend, PileType.Hand);
                await CardCmd.AutoPlay(Choice, defend, null, skipCardPileVisuals: true);
            }
            await SideEnding(b, CombatSide.Player, playerCreatures);
            foreach (var p in b.Players) await EndPlayer(b, p);
            await SideEnded(b, CombatSide.Player, playerCreatures);
            b.State.CurrentSide = CombatSide.Enemy;
            await Hook.BeforeSideTurnStart(b.State, CombatSide.Enemy, b.Enemies);
            await salamander.Creature.AfterTurnStart(CombatSide.Enemy);
            await Hook.AfterBlockCleared(b.State, salamander.Creature);
            Assert(salamander.Creature.Block == 0, "Previous turn's carried Block expires on the following Enemy turn.");
            await salamander.PerformMove(); // BACKWASH_MOVE
            await SideEnding(b, CombatSide.Enemy, b.Enemies);
            await SideEnded(b, CombatSide.Enemy, b.Enemies);
            salamander.RollMove(playerCreatures);

            b.State.RoundNumber = 4;
            b.State.CurrentSide = CombatSide.Player;
            await Hook.BeforeSideTurnStart(b.State, CombatSide.Player, playerCreatures);
            foreach (var p in b.Players)
            {
                p.PlayerCombatState!.IncrementTurnNumber();
                await p.Creature.AfterTurnStart(CombatSide.Player);
                await PlayerCmd.SetEnergy(3, p);
                await Hook.AfterPlayerTurnStart(b.State, Choice, p);
                var offered = p.PlayerCombatState.Hand.Cards.Single(c => c.Affliction is ThingsUpstreamRecall);
                await CardCmd.AutoPlay(Choice, offered, null, skipCardPileVisuals: true);
            }
            int expectedTurn4Str = players > 1 ? Math.Min(players, salamander.GrowthAmount) : salamander.GrowthAmount;
            Assert(salamander.Creature.GetPower<StrengthPower>()?.Amount == expectedTurn4Str,
                $"Playing UpstreamRecall grants capped Strength ({expectedTurn4Str}) for {players}p, got {salamander.Creature.GetPower<StrengthPower>()?.Amount}.");
            await SideEnding(b, CombatSide.Player, playerCreatures);
            Assert(salamander.Creature.Block == 0, "Playing UpstreamRecall incurs zero unplayed-Reflux Block.");
            foreach (var p in b.Players) await EndPlayer(b, p);
            await SideEnded(b, CombatSide.Player, playerCreatures);
            b.State.CurrentSide = CombatSide.Enemy;
            await Hook.BeforeSideTurnStart(b.State, CombatSide.Enemy, b.Enemies);
            await salamander.Creature.AfterTurnStart(CombatSide.Enemy);
            await Hook.AfterBlockCleared(b.State, salamander.Creature);
            Assert(salamander.NextMove.Id == "GATHER_MOVE", "Salamander Turn 4 executes GATHER_MOVE (Surging Flow) right after 3-hit Backwash.");
            Assert(salamander.NextMove.Intents.OfType<SingleAttackIntent>().Count() == 1 &&
                   salamander.NextMove.Intents.OfType<DefendIntent>().Count() == 1 &&
                   salamander.NextMove.Intents.OfType<DebuffIntent>().Count() == 1,
                "Surging Flow shows Attack + Defend + Debuff intents.");
            await salamander.PerformMove();
            Assert(b.Players.All(p => p.Creature.HasPower<ThingsReverseSurgePower>()),
                "Surging Flow arms ThingsReverseSurgePower on every living player for next turn.");
            await SideEnding(b, CombatSide.Enemy, b.Enemies);
            await SideEnded(b, CombatSide.Enemy, b.Enemies);
            salamander.RollMove(playerCreatures);

            // Turn 5 (Surging Flow): ALL playable cards in Hand (Attack, Skill, Power, Exhaust) get Reflux + -1 cost;
            // playing any ONE card clears Reflux and restores normal cost on all remaining cards!
            b.State.RoundNumber = 5;
            b.State.CurrentSide = CombatSide.Player;
            await Hook.BeforeSideTurnStart(b.State, CombatSide.Player, playerCreatures);
            int strBeforeSurgePlay = salamander.Creature.GetPower<StrengthPower>()?.Amount ?? 0;
            foreach (var p in b.Players)
            {
                p.PlayerCombatState!.IncrementTurnNumber();
                await p.Creature.AfterTurnStart(CombatSide.Player);
                await PlayerCmd.SetEnergy(3, p);
                var bash = b.State.CreateCard<Bash>(p);
                var demonForm = b.State.CreateCard<DemonForm>(p);
                var shockwave = b.State.CreateCard<Shockwave>(p);
                var wound = b.State.CreateCard<Wound>(p);
                await CardPileCmd.AddGeneratedCardToCombat(bash, PileType.Hand, null);
                await CardPileCmd.AddGeneratedCardToCombat(demonForm, PileType.Hand, null);
                await CardPileCmd.AddGeneratedCardToCombat(shockwave, PileType.Hand, null);
                await CardPileCmd.AddGeneratedCardToCombat(wound, PileType.Hand, null);

                await Hook.AfterPlayerTurnStart(b.State, Choice, p);
                Assert(!p.Creature.HasPower<ThingsReverseSurgePower>(), "Surging marker is consumed after opening draw.");
                Assert(bash.Affliction is ThingsUpstreamRecall bashRecall && bashRecall.Amount == expectedDisplayAmount &&
                       demonForm.Affliction is ThingsUpstreamRecall demonRecall && demonRecall.Amount == expectedDisplayAmount &&
                       shockwave.Affliction is ThingsUpstreamRecall shockRecall && shockRecall.Amount == expectedDisplayAmount,
                    $"Surging Flow afflicts all playable cards in Hand (Attack, Power, Exhaust Skill) with Reflux (Amount={expectedDisplayAmount} for {players}p).");
                Assert(wound.Affliction == null, "Surging Flow skips Unplayable cards in Hand.");
                Assert(bash.EnergyCost.GetWithModifiers(CostModifiers.All) == bash.EnergyCost.Canonical - 1 &&
                       demonForm.EnergyCost.GetWithModifiers(CostModifiers.All) == demonForm.EnergyCost.Canonical - 1 &&
                       shockwave.EnergyCost.GetWithModifiers(CostModifiers.All) == shockwave.EnergyCost.Canonical - 1,
                    "All Surging Reflux cards in Hand temporarily cost 1 less.");

                // Play the Exhaust Skill (Shockwave) as the single chosen card -> must still trigger Strength & clear all others!
                await CardCmd.AutoPlay(Choice, shockwave, null, skipCardPileVisuals: true);
                Assert(!p.PlayerCombatState.AllCards.Any(c => c.Affliction is ThingsUpstreamRecall),
                    "Playing any single Surging card immediately clears Reflux from all remaining cards.");
                Assert(bash.EnergyCost.GetWithModifiers(CostModifiers.All) == bash.EnergyCost.Canonical &&
                       demonForm.EnergyCost.GetWithModifiers(CostModifiers.All) == demonForm.EnergyCost.Canonical,
                    "Clearing Reflux immediately restores normal energy cost on remaining hand cards.");
            }
            int expectedSurgeStr = players > 1 ? Math.Min(players, expectedGrowth) : expectedGrowth;
            Assert(salamander.Creature.GetPower<StrengthPower>()?.Amount == strBeforeSurgePlay + expectedSurgeStr,
                $"Playing one Surging Reflux card per player grants stepped Strength capped at {expectedGrowth} (+{expectedSurgeStr} for {players}p, got {(salamander.Creature.GetPower<StrengthPower>()?.Amount ?? 0) - strBeforeSurgePlay}).");
            int blockBeforeTurnEnd = (int)salamander.Creature.Block;
            await SideEnding(b, CombatSide.Player, playerCreatures);
            Assert(salamander.Creature.Block == blockBeforeTurnEnd, "Zero additional unplayed-Reflux Block after playing one Surging card.");
            DeactivateSyntheticCombat();
        }

        // Dedicated check: leaving ALL Surging Flow cards unplayed grants UnplayedRecallBlock ONCE (not per card) and restores costs.
        {
            var b = await StrongBattle(ModelDb.Encounter<ThingsReverseSalamanderElite>(), 1, 20);
            var salamander = b.Monster<ThingsReverseSalamander>();
            var p = b.Players[0];
            p.Creature.SetMaxHpInternal(1000);
            p.Creature.SetCurrentHpInternal(1000);
            await PowerCmd.Apply<ThingsReverseSurgePower>(Choice, p.Creature, 1, salamander.Creature, null);
            b.State.RoundNumber = 5;
            b.State.CurrentSide = CombatSide.Player;
            await Hook.BeforeSideTurnStart(b.State, CombatSide.Player, [p.Creature]);
            p.PlayerCombatState!.IncrementTurnNumber();
            await p.Creature.AfterTurnStart(CombatSide.Player);
            await PlayerCmd.SetEnergy(3, p);
            var bash = b.State.CreateCard<Bash>(p);
            var strike = b.State.CreateCard<StrikeIronclad>(p);
            await CardPileCmd.AddGeneratedCardToCombat(bash, PileType.Hand, null);
            await CardPileCmd.AddGeneratedCardToCombat(strike, PileType.Hand, null);
            await Hook.AfterPlayerTurnStart(b.State, Choice, p);
            Assert(bash.Affliction is ThingsUpstreamRecall && strike.Affliction is ThingsUpstreamRecall,
                "Multiple hand cards receive Reflux under Surging Flow.");
            await SideEnding(b, CombatSide.Player, [p.Creature]);
            Assert(salamander.Creature.Block == 14,
                "Leaving all Surging Flow cards unplayed grants UnplayedRecallBlock (14 on A20) once per player, not per card.");
            Assert(bash.Affliction == null && strike.Affliction == null &&
                   bash.EnergyCost.GetWithModifiers(CostModifiers.All) == bash.EnergyCost.Canonical &&
                   strike.EnergyCost.GetWithModifiers(CostModifiers.All) == strike.EnergyCost.Canonical,
                "Ending turn clears all Surging Reflux afflictions and restores energy costs.");
            DeactivateSyntheticCombat();
        }

        await VerifyRadioJellyfishCardCounterMechanics();
        GD.Print("PASS Reverse Salamander stepped MP cap (1P 2/3, 2P+ +1/player capped at 2/3) & Radio Jellyfish Attack/Skill capped counter (Powers ignored).");
    }

    internal static async Task VerifyRadioJellyfishCardCounterMechanics()
    {
        // 1. Solo A0 & A20: fixed per-player Attack/Skill combined cap (opens at 2, Tune In raises cap by +1 without flat dmg/block scaling),
        //    Power cards are completely ignored (never consume slots, never advance revision, never apply Static Taint),
        //    Attacks/Skills past the limit are ignored, live intent refresh, turn-start reset, Playback -> Playback -> Tune.
        foreach (int ascension in new[] { 0, 20 })
        {
            var b = await StrongBattle(ModelDb.Encounter<ThingsRadioJellyfishElite>(), 1, ascension);
            var jelly = b.Monster<ThingsRadioJellyfish>();
            var reception = jelly.Creature.GetPower<ThingsRadioReceptionPower>()!;
            var player = b.Players[0];
            player.Creature.SetMaxHpInternal(1000);
            player.Creature.SetCurrentHpInternal(1000);
            int baseDmg = ascension == 0 ? 8 : 10;
            int soloSkill = ascension == 0 ? 4 : 5;
            int baseTuneBlock = ascension == 0 ? 10 : 14;

            Assert(reception.Amount == 2 && reception.CardLimit == 2 && jelly.CurrentCardLimit == 2,
                $"Radio Jellyfish must open with 2 Reception stacks (card limit), got {reception.Amount}.");
            Assert(jelly.NextMove.StateId == ThingsRadioJellyfish.ReplayMoveId,
                $"Expected opening REPLAY_MOVE, got {jelly.NextMove.StateId}.");
            Assert(jelly.NextMove.Intents.OfType<SingleAttackIntent>().Single().GetTotalDamage([player.Creature], jelly.Creature) == baseDmg,
                $"Radio Jellyfish opening intent must reflect {baseDmg} base damage.");
            Assert(!jelly.NextMove.Intents.OfType<DefendIntent>().Any(),
                "Radio Jellyfish opening intent must have no DefendIntent before any Skill is played.");

            // Turn 1 (Playback #1, cap = 2): play a Power FIRST (0/2 -> MUST remain 0/2, no Revision bump, no Static Taint!),
            // then 2 Attacks (fill 2/2 cap), then 1 extra Attack, 1 Skill, 1 Power (all ignored).
            b.State.CurrentSide = CombatSide.Player;
            await Hook.BeforeSideTurnStart(b.State, CombatSide.Player, [player.Creature]);
            await Hook.AfterSideTurnStart(b.State, CombatSide.Player, [player.Creature]);
            await PlayerCmd.SetEnergy(10, player);

            var openingPower = b.State.CreateCard<Inflame>(player);
            var strikes = player.PlayerCombatState!.AllCards.OfType<StrikeIronclad>().Take(3).ToList();
            var extraDefend = player.PlayerCombatState.AllCards.OfType<DefendIronclad>().First();
            var extraPower = b.State.CreateCard<Inflame>(player);
            await CardPileCmd.Add(openingPower, PileType.Hand);
            await CardPileCmd.Add(extraPower, PileType.Hand);
            foreach (var c in strikes.Cast<CardModel>().Append(extraDefend))
                if (c.Pile?.Type != PileType.Hand) await CardPileCmd.Add(c, PileType.Hand);

            // Prevent Strikes from killing Jellyfish mid-test.
            jelly.Creature.SetMaxHpInternal(1000);
            jelly.Creature.SetCurrentHpInternal(1000);

            int revisionBeforePower = reception.Revision;
            await CardCmd.AutoPlay(Choice, openingPower, null, skipCardPileVisuals: true);
            Assert(reception.Revision == revisionBeforePower,
                "Power card played with open Reception slots must not advance Revision or pulse VFX.");
            Assert(reception.GetTurnCounts() is { Attacks: 0, Skills: 0, Powers: 0, Total: 0 },
                "Power card must NOT consume a Reception slot.");
            Assert(!player.Creature.HasPower<ThingsRadioStaticPower>(),
                "Power card must NOT inflict Static Taint.");

            await CardCmd.AutoPlay(Choice, strikes[0], jelly.Creature, skipCardPileVisuals: true);
            await CardCmd.AutoPlay(Choice, strikes[1], jelly.Creature, skipCardPileVisuals: true);
            Assert(jelly.CurrentAttackBonus == 8 && reception.GetTurnCounts() is { Attacks: 2, Skills: 0, Powers: 0, Total: 2 },
                $"First 2 Attacks after ignored Power must fill cap for +8 dmg, got bonus={jelly.CurrentAttackBonus}, total={reception.GetTurnCounts().Total}.");
            Assert(jelly.NextMove.Intents.OfType<SingleAttackIntent>().Single().GetTotalDamage([player.Creature], jelly.Creature) == baseDmg + 8,
                "Live intent must immediately include +8 Attack boost.");

            int revisionAtCap = reception.Revision;
            await CardCmd.AutoPlay(Choice, strikes[2], jelly.Creature, skipCardPileVisuals: true);
            await CardCmd.AutoPlay(Choice, extraDefend, null, skipCardPileVisuals: true);
            await CardCmd.AutoPlay(Choice, extraPower, null, skipCardPileVisuals: true);
            Assert(reception.Revision == revisionAtCap,
                "Cards played past the turn's card limit must not advance Reception revision or pulse VFX.");
            Assert(reception.GetTurnCounts() is { Attacks: 2, Skills: 0, Powers: 0, Total: 2 },
                "Extra Attack/Skill/Power beyond cap 2 must be ignored.");
            Assert(jelly.CurrentAttackBonus == 8 && jelly.CurrentSkillBlockBonus == 0,
                $"Cap 2 must freeze bonuses at +8 dmg / +0 Block, got atk={jelly.CurrentAttackBonus}, blk={jelly.CurrentSkillBlockBonus}.");
            Assert(jelly.NextMove.StateId == ThingsRadioJellyfish.ReplayMoveId &&
                   !jelly.NextMove.Intents.OfType<DefendIntent>().Any(),
                "Skill past cap 2 must NOT switch to REPLAY_DEFEND_MOVE.");
            Assert(!player.Creature.HasPower<ThingsRadioStaticPower>(),
                "Power played past cap 2 must NOT inflict Static Taint.");

            await SideEnding(b, CombatSide.Player, [player.Creature]);
            await EndPlayer(b, player);
            await SideEnded(b, CombatSide.Player, [player.Creature]);

            int beforePool = player.Creature.CurrentHp + (int)player.Creature.Block;
            b.State.CurrentSide = CombatSide.Enemy;
            await jelly.Creature.AfterTurnStart(CombatSide.Enemy);
            await jelly.PerformMove();
            int afterPool = player.Creature.CurrentHp + (int)player.Creature.Block;
            Assert(jelly.Creature.Block == 0,
                $"Turn 1 Playback expected 0 Block (overflow Skill ignored), got {jelly.Creature.Block}.");
            Assert(beforePool - afterPool == baseDmg + 8,
                $"Turn 1 Playback expected {baseDmg + 8} damage, dealt {beforePool - afterPool}.");
            await Hook.AfterSideTurnEnd(b.State, CombatSide.Enemy, b.Enemies);

            // Turn 2 (Playback #2, cap = 2): counts reset to 0; play 1 Skill + 1 Power (ignored!) + 1 Attack (counts as 2nd slot!), then overflow Skill + Attack (ignored).
            jelly.Creature.LoseBlockInternal(jelly.Creature.Block);
            b.State.CurrentSide = CombatSide.Player;
            await Hook.BeforeSideTurnStart(b.State, CombatSide.Player, [player.Creature]);
            jelly.RollMove(b.State.PlayerCreatures);
            await Hook.AfterSideTurnStart(b.State, CombatSide.Player, [player.Creature]);
            Assert(reception.GetTurnCounts() is { Attacks: 0, Skills: 0, Powers: 0, Total: 0 },
                "Turn-start reset must clear Attack/Skill counts to 0.");
            Assert(jelly.NextMove.StateId == ThingsRadioJellyfish.ReplaySecondMoveId,
                $"Expected REPLAY_SECOND_MOVE on Turn 2, got {jelly.NextMove.StateId}.");

            await PlayerCmd.SetEnergy(10, player);
            var t2Def1 = b.State.CreateCard<DefendIronclad>(player);
            var t2PowIgnored = b.State.CreateCard<Inflame>(player);
            var t2Atk2 = b.State.CreateCard<StrikeIronclad>(player);
            var t2DefOverflow = b.State.CreateCard<DefendIronclad>(player);
            var t2AtkOverflow = b.State.CreateCard<StrikeIronclad>(player);
            foreach (CardModel c in new CardModel[] { t2Def1, t2PowIgnored, t2Atk2, t2DefOverflow, t2AtkOverflow })
                await CardPileCmd.Add(c, PileType.Hand);

            await CardCmd.AutoPlay(Choice, t2Def1, null, skipCardPileVisuals: true);
            await CardCmd.AutoPlay(Choice, t2PowIgnored, null, skipCardPileVisuals: true);
            await CardCmd.AutoPlay(Choice, t2Atk2, jelly.Creature, skipCardPileVisuals: true);
            await CardCmd.AutoPlay(Choice, t2DefOverflow, null, skipCardPileVisuals: true);
            await CardCmd.AutoPlay(Choice, t2AtkOverflow, jelly.Creature, skipCardPileVisuals: true);

            Assert(reception.GetTurnCounts() is { Attacks: 1, Skills: 1, Powers: 0, Total: 2 },
                "Turn 2 must skip Power and count the first 2 Attack/Skill cards (1 Skill + 1 Attack).");
            Assert(jelly.NextMove.StateId == ThingsRadioJellyfish.ReplaySecondDefendMoveId &&
                   jelly.NextMove.Intents.OfType<DefendIntent>().Any(),
                "Playing Skill within cap on Playback #2 must switch to REPLAY_SECOND_DEFEND_MOVE.");
            Assert(!player.Creature.HasPower<ThingsRadioStaticPower>(),
                "Turn 2 Power must NOT inflict Static Taint.");
            int expectedTurn2Dmg = baseDmg + 4;
            Assert(jelly.NextMove.Intents.OfType<SingleAttackIntent>().Single().GetTotalDamage([player.Creature], jelly.Creature) == expectedTurn2Dmg,
                $"Intent damage must equal base + 1 counted Attack ({expectedTurn2Dmg}).");

            await SideEnding(b, CombatSide.Player, [player.Creature]);
            await EndPlayer(b, player);
            await SideEnded(b, CombatSide.Player, [player.Creature]);

            beforePool = player.Creature.CurrentHp + (int)player.Creature.Block;
            b.State.CurrentSide = CombatSide.Enemy;
            await jelly.Creature.AfterTurnStart(CombatSide.Enemy);
            await jelly.PerformMove();
            afterPool = player.Creature.CurrentHp + (int)player.Creature.Block;
            Assert(jelly.Creature.Block == soloSkill && beforePool - afterPool == expectedTurn2Dmg,
                $"Turn 2 must deal {expectedTurn2Dmg} and gain {soloSkill} Block, got dmg={beforePool - afterPool}, blk={jelly.Creature.Block}.");
            await Hook.AfterSideTurnEnd(b.State, CombatSide.Enemy, b.Enemies);

            // Turn 3 (Tune In, cap still 2): ignores Power, counts 1 Attack + 1 Skill, ignores 3rd Attack/Skill, then raises cap 2 -> 3 with NO base dmg/block increase!
            jelly.Creature.LoseBlockInternal(jelly.Creature.Block);
            b.State.CurrentSide = CombatSide.Player;
            await Hook.BeforeSideTurnStart(b.State, CombatSide.Player, [player.Creature]);
            jelly.RollMove(b.State.PlayerCreatures);
            await Hook.AfterSideTurnStart(b.State, CombatSide.Player, [player.Creature]);
            Assert(jelly.NextMove.StateId == ThingsRadioJellyfish.TuneMoveId && jelly.IsTuningTurn,
                $"Expected TUNE_MOVE on Turn 3, got {jelly.NextMove.StateId}.");

            await PlayerCmd.SetEnergy(10, player);
            var tunePowerIgnored = b.State.CreateCard<Inflame>(player);
            var tuneStrike = b.State.CreateCard<StrikeIronclad>(player);
            var tuneDefend = b.State.CreateCard<DefendIronclad>(player);
            var tuneStrikeOverflow = b.State.CreateCard<StrikeIronclad>(player);
            foreach (CardModel c in new CardModel[] { tunePowerIgnored, tuneStrike, tuneDefend, tuneStrikeOverflow })
                await CardPileCmd.Add(c, PileType.Hand);
            await CardCmd.AutoPlay(Choice, tunePowerIgnored, null, skipCardPileVisuals: true);
            await CardCmd.AutoPlay(Choice, tuneStrike, jelly.Creature, skipCardPileVisuals: true);
            await CardCmd.AutoPlay(Choice, tuneDefend, null, skipCardPileVisuals: true);
            await CardCmd.AutoPlay(Choice, tuneStrikeOverflow, jelly.Creature, skipCardPileVisuals: true);

            Assert(jelly.NextMove.StateId == ThingsRadioJellyfish.TuneAttackMoveId &&
                   jelly.NextMove.Intents.OfType<SingleAttackIntent>().Any(),
                "Playing an Attack within cap on Tune In turn must switch to TUNE_ATTACK_MOVE.");
            Assert(reception.GetTurnCounts() is { Attacks: 1, Skills: 1, Powers: 0, Total: 2 } &&
                   !player.Creature.HasPower<ThingsRadioStaticPower>(),
                "Tune In turn must ignore Power and cap Attack/Skill at 2.");

            await SideEnding(b, CombatSide.Player, [player.Creature]);
            await EndPlayer(b, player);
            await SideEnded(b, CombatSide.Player, [player.Creature]);

            beforePool = player.Creature.CurrentHp + (int)player.Creature.Block;
            b.State.CurrentSide = CombatSide.Enemy;
            await jelly.Creature.AfterTurnStart(CombatSide.Enemy);
            await jelly.PerformMove();
            afterPool = player.Creature.CurrentHp + (int)player.Creature.Block;
            Assert(beforePool - afterPool == 4,
                $"Turn 3 Tune attack expected 4 bonus dmg (no Static Taint), dealt {beforePool - afterPool}.");
            Assert(jelly.Creature.Block == baseTuneBlock + soloSkill,
                $"Turn 3 Tune Block expected {baseTuneBlock + soloSkill}, got {jelly.Creature.Block}.");
            Assert(reception.Amount == 3 && reception.CardLimit == 3 && jelly.CurrentCardLimit == 3,
                $"Tune In must increment Reception card limit 2 -> 3, got {reception.Amount}.");
            Assert(jelly.PlaybackBaseDamage == baseDmg && jelly.TuneBaseBlock == baseTuneBlock,
                $"Tune In must NOT raise base Playback dmg ({jelly.PlaybackBaseDamage} vs {baseDmg}) or Tune Block ({jelly.TuneBaseBlock} vs {baseTuneBlock}).");

            // Turn 4 (Playback #1 post-Tune, cap = 3): Power ignored, next 3 Attacks/Skills (2 Atk + 1 Skl) all count, 4th Attack ignored!
            jelly.Creature.LoseBlockInternal(jelly.Creature.Block);
            b.State.CurrentSide = CombatSide.Player;
            await Hook.BeforeSideTurnStart(b.State, CombatSide.Player, [player.Creature]);
            jelly.RollMove(b.State.PlayerCreatures);
            await Hook.AfterSideTurnStart(b.State, CombatSide.Player, [player.Creature]);
            await PlayerCmd.SetEnergy(10, player);
            var t4PowIgnored = b.State.CreateCard<Inflame>(player);
            var t4Atk1 = b.State.CreateCard<StrikeIronclad>(player);
            var t4Def1 = b.State.CreateCard<DefendIronclad>(player);
            var t4Atk2 = b.State.CreateCard<StrikeIronclad>(player);
            var t4AtkOverflow = b.State.CreateCard<StrikeIronclad>(player);
            foreach (CardModel c in new CardModel[] { t4PowIgnored, t4Atk1, t4Def1, t4Atk2, t4AtkOverflow })
                await CardPileCmd.Add(c, PileType.Hand);
            await CardCmd.AutoPlay(Choice, t4PowIgnored, null, skipCardPileVisuals: true);
            await CardCmd.AutoPlay(Choice, t4Atk1, jelly.Creature, skipCardPileVisuals: true);
            await CardCmd.AutoPlay(Choice, t4Def1, null, skipCardPileVisuals: true);
            await CardCmd.AutoPlay(Choice, t4Atk2, jelly.Creature, skipCardPileVisuals: true);
            await CardCmd.AutoPlay(Choice, t4AtkOverflow, jelly.Creature, skipCardPileVisuals: true);

            Assert(reception.GetTurnCounts() is { Attacks: 2, Skills: 1, Powers: 0, Total: 3 },
                "After Tune In (cap 3), Power must be ignored, first 3 Attack/Skill cards must count, and 4th must be ignored.");
            Assert(jelly.CurrentAttackBonus == 8 && jelly.CurrentSkillBlockBonus == soloSkill,
                $"Turn 4 bonuses expected +8 dmg / +{soloSkill} Block, got atk={jelly.CurrentAttackBonus}, blk={jelly.CurrentSkillBlockBonus}.");
            Assert(!player.Creature.HasPower<ThingsRadioStaticPower>(),
                "Turn 4 Power must NOT inflict Static Taint.");
            Assert(reception.DynamicVars["CardLimit"].IntValue == 3 &&
                   reception.DynamicVars["CapturedCount"].IntValue == 3 &&
                   reception.DynamicVars["TeamCardLimit"].IntValue == 3,
                "Reception DynamicVars must reflect live 3/3 count after Tune In.");

            // Legacy mid-combat save safety: if Static Taint already exists on a player, killing the last Jellyfish still removes it.
            await PowerCmd.Apply<ThingsRadioStaticPower>(Choice, player.Creature, 2m, jelly.Creature, null);
            await CreatureCmd.Kill(jelly.Creature, force: true);
            Assert(!player.Creature.HasPower<ThingsRadioStaticPower>(),
                "Defeating the last Receiver Jellyfish must still clear any legacy Static Taint.");
            DeactivateSyntheticCombat();
        }

        // 2. Multiplayer 4P: independent per-player Attack/Skill cap of 2 (team cap 8), Powers ignored with no Static Taint,
        //    and inverse-proportional 1/N gain.
        {
            var b = await StrongBattle(ModelDb.Encounter<ThingsRadioJellyfishElite>(), 4, 0);
            var jelly = b.Monster<ThingsRadioJellyfish>();
            jelly.Creature.SetMaxHpInternal(5000);
            jelly.Creature.SetCurrentHpInternal(5000);
            foreach (var p in b.Players)
            {
                p.Creature.SetMaxHpInternal(1000);
                p.Creature.SetCurrentHpInternal(1000);
            }
            var reception = jelly.Creature.GetPower<ThingsRadioReceptionPower>()!;
            b.State.CurrentSide = CombatSide.Player;
            await Hook.BeforeSideTurnStart(b.State, CombatSide.Player, b.Players.Select(p => p.Creature).ToArray());
            await Hook.AfterSideTurnStart(b.State, CombatSide.Player, b.Players.Select(p => p.Creature).ToArray());

            // Player 0 plays 1 Power (ignored!) + 1 Attack + 1 Skill -> fills P0's cap (2/2), zero Static Taint!
            await PlayerCmd.SetEnergy(10, b.Players[0]);
            var p0Power = b.State.CreateCard<Inflame>(b.Players[0]);
            await CardPileCmd.Add(p0Power, PileType.Hand);
            await CardCmd.AutoPlay(Choice, p0Power, null, skipCardPileVisuals: true);
            Assert(reception.GetTurnCounts() is { Attacks: 0, Skills: 0, Powers: 0, Total: 0 } &&
                   b.Players.All(p => !p.Creature.HasPower<ThingsRadioStaticPower>()),
                "4P Power card must neither consume a slot nor apply Static Taint.");

            var p0Strike = b.Players[0].PlayerCombatState!.AllCards.OfType<StrikeIronclad>().First();
            if (p0Strike.Pile?.Type != PileType.Hand) await CardPileCmd.Add(p0Strike, PileType.Hand);
            await CardCmd.AutoPlay(Choice, p0Strike, jelly.Creature, skipCardPileVisuals: true);
            Assert(jelly.CurrentAttackBonus == 1 && reception.GetTurnCounts().Attacks == 1,
                $"4P 1 Attack must trigger 1:1 for +1 dmg (4/4), got bonus={jelly.CurrentAttackBonus}.");

            var p0Def = b.Players[0].PlayerCombatState!.AllCards.OfType<DefendIronclad>().First();
            if (p0Def.Pile?.Type != PileType.Hand) await CardPileCmd.Add(p0Def, PileType.Hand);
            await CardCmd.AutoPlay(Choice, p0Def, null, skipCardPileVisuals: true);

            // P0 plays extra 3rd Attack -> ignored because P0 already reached 2/2!
            var p0OverflowStrike = b.State.CreateCard<StrikeIronclad>(b.Players[0]);
            await CardPileCmd.Add(p0OverflowStrike, PileType.Hand);
            await CardCmd.AutoPlay(Choice, p0OverflowStrike, jelly.Creature, skipCardPileVisuals: true);
            Assert(reception.GetTurnCounts() is { Attacks: 1, Skills: 1, Powers: 0, Total: 2 },
                "P0's overflow Attack beyond personal cap 2 must be ignored.");

            // Remaining 3 players STILL each have their own independent 2-card cap (1 Attack + 1 Skill each -> team 4 Atk + 4 Skl = 8/8).
            for (int i = 1; i < 4; i++)
            {
                await PlayerCmd.SetEnergy(10, b.Players[i]);
                var s = b.Players[i].PlayerCombatState!.AllCards.OfType<StrikeIronclad>().First();
                if (s.Pile?.Type != PileType.Hand) await CardPileCmd.Add(s, PileType.Hand);
                await CardCmd.AutoPlay(Choice, s, jelly.Creature, skipCardPileVisuals: true);
                var d = b.Players[i].PlayerCombatState!.AllCards.OfType<DefendIronclad>().First();
                if (d.Pile?.Type != PileType.Hand) await CardPileCmd.Add(d, PileType.Hand);
                await CardCmd.AutoPlay(Choice, d, null, skipCardPileVisuals: true);
            }
            var p1OverflowStrike = b.State.CreateCard<StrikeIronclad>(b.Players[1]);
            await CardPileCmd.Add(p1OverflowStrike, PileType.Hand);
            await CardCmd.AutoPlay(Choice, p1OverflowStrike, jelly.Creature, skipCardPileVisuals: true);

            Assert(reception.GetTurnCounts() is { Attacks: 4, Skills: 4, Powers: 0, Total: 8 },
                $"4P independent cap 2 must yield 4 Atk + 4 Skl = 8, got {reception.GetTurnCounts()}.");
            Assert(jelly.CurrentAttackBonus == 4 && jelly.CurrentSkillBlockBonus == 4,
                $"4P 4 Attacks + 4 Skills must yield +4 dmg & +4 base Block, got atk={jelly.CurrentAttackBonus}, blk={jelly.CurrentSkillBlockBonus}.");
            Assert(reception.DynamicVars["CapturedCount"].IntValue == 8 &&
                   reception.DynamicVars["TeamCardLimit"].IntValue == 8,
                "4P DynamicVars must reflect 8/8 total counted across 4 living players.");

            // Execute Playback: all 4 players take 8+4 = 12 (no Static Taint on P0!).
            int[] beforePools = b.Players.Select(p => p.Creature.CurrentHp + (int)p.Creature.Block).ToArray();
            b.State.CurrentSide = CombatSide.Enemy;
            await jelly.Creature.AfterTurnStart(CombatSide.Enemy);
            await jelly.PerformMove();
            for (int i = 0; i < 4; i++)
            {
                int piLost = beforePools[i] - (b.Players[i].Creature.CurrentHp + (int)b.Players[i].Creature.Block);
                Assert(piLost == 12, $"4P player #{i} must take 12 dmg (no Static Taint), got {piLost}.");
            }
            Assert(jelly.Creature.Block >= 16, $"4P Skill Block must scale via native ValueProp.Move, got {jelly.Creature.Block}.");
            DeactivateSyntheticCombat();
        }

        // 3. Inverse-proportional math checks for 1P/2P/3P/4P/8P/16P (monotonic on 1..4P, exact scale invariance at 3 cards/player).
        Assert(ThingsRadioReceptionPower.ComputeInverseScaledBonus(3, 4, 1) == 12 &&
               ThingsRadioReceptionPower.ComputeInverseScaledBonus(6, 4, 2) == 12 &&
               ThingsRadioReceptionPower.ComputeInverseScaledBonus(9, 4, 3) == 12 &&
               ThingsRadioReceptionPower.ComputeInverseScaledBonus(12, 4, 4) == 12 &&
               ThingsRadioReceptionPower.ComputeInverseScaledBonus(24, 4, 8) == 12 &&
               ThingsRadioReceptionPower.ComputeInverseScaledBonus(48, 4, 16) == 12,
            "Inverse-proportional scaling must keep 3 Attacks/player equal to +12 across 1P..16P.");
        // 3P strict monotonic check for solo=4: 1->1, 2->3, 3->4, 4->5, 5->7, 6->8
        int[] p3 = Enumerable.Range(1, 6).Select(k => ThingsRadioReceptionPower.ComputeInverseScaledBonus(k, 4, 3)).ToArray();
        Assert(p3.SequenceEqual([1, 3, 4, 5, 7, 8]), $"3P attack progression mismatch: [{string.Join(",", p3)}].");

        // 4. Verify Static Taint & Reception power icon textures load & decode cleanly from PCK (no missing_power fallback).
        foreach (PowerModel power in new PowerModel[] { ModelDb.Power<ThingsRadioReceptionPower>(), ModelDb.Power<ThingsRadioStaticPower>() })
        {
            Assert(ResourceLoader.Exists(power.PackedIconPath) && !power.ResolvedBigIconPath.Contains("missing_power"),
                $"Power icon resource missing for {power.Id}: packed={power.PackedIconPath}, big={power.ResolvedBigIconPath}.");
            Assert(power.BigIcon is { } big && big.GetSize() == new Vector2(256, 256),
                $"Power BigIcon for {power.Id} must decode to 256x256.");
            Assert(power.Icon is { } icon && icon.GetWidth() == 64 && icon.GetHeight() == 64,
                $"Power packed Icon for {power.Id} must decode to 64x64.");
        }
    }

    private static async Task VerifyBowlbugProgenitorMechanics()
    {
        foreach (int ascension in new[] { 0, 20 })
        {
            var b = await StrongBattle(ModelDb.Encounter<ThingsBowlbugProgenitorBossEncounter>(), 1, ascension);
            foreach (var creature in b.Enemies) await creature.Monster!.AfterAddedToRoom();
            var boss = b.Monster<ThingsBowlbugProgenitor>();
            var player = b.Players[0];
            player.Creature.SetMaxHpInternal(2000);
            player.Creature.SetCurrentHpInternal(2000);
            Creature[] targets = [player.Creature];

            var instinct = boss.Creature.GetPower<ThingsBowlbugProgenitorPower>()!;
            int threshold = instinct.Amount;

            // 1. SUMMON_MOVE: gains 20 Block + summons 1 Bowlbug; fully-blocked hit must NOT tick down instinct!
            Assert(boss.NextMove.Id == "SUMMON_MOVE", "Progenitor Turn 1 starts on SUMMON_MOVE.");
            b.State.CurrentSide = CombatSide.Enemy;
            await boss.Creature.AfterTurnStart(CombatSide.Enemy);
            await boss.PerformMove();
            Assert(boss.Creature.Block == 20, "SUMMON_MOVE grants 20 Block.");
            var enemyTurnBug = b.State.Enemies.Single(c => c != boss.Creature && c.IsAlive);
            enemyTurnBug.Monster!.RollMove(targets);
            Assert(enemyTurnBug.Monster.NextMove.Id != "STUNNED",
                $"Enemy-turn SUMMON_MOVE Bowlbug must NOT be double-stunned on the next turn (got {enemyTurnBug.Monster.NextMove.Id}).");
            var strike = player.PlayerCombatState!.AllCards.OfType<StrikeIronclad>().First();
            if (strike.Pile?.Type != PileType.Hand) await CardPileCmd.Add(strike, PileType.Hand);
            await PlayerCmd.SetEnergy(3, player);
            await CardCmd.AutoPlay(Choice, strike, boss.Creature, skipCardPileVisuals: true);
            Assert(instinct.Amount == threshold,
                $"Fully blocked attack must not advance Nest-Protecting Instinct ({instinct.Amount} vs {threshold}).");

            // 2. DISRUPT_MOVE -> 3. RALLY_MOVE
            boss.RollMove(targets);
            Assert(boss.NextMove.Id == "DISRUPT_MOVE", "Progenitor Turn 2 is DISRUPT_MOVE.");
            await boss.Creature.AfterTurnStart(CombatSide.Enemy);
            await boss.PerformMove();
            // Clear Weak from player so player attacks below are exact, and clear Weak does not affect boss damage.
            if (player.Creature.GetPower<WeakPower>() is { } weak) await PowerCmd.Remove(weak);

            boss.RollMove(targets);
            Assert(boss.NextMove.Id == "RALLY_MOVE", "Progenitor Turn 3 is RALLY_MOVE.");
            await boss.Creature.AfterTurnStart(CombatSide.Enemy);
            await boss.PerformMove();
            var siphon = boss.Creature.GetPower<ThingsBowlbugSiphonPower>();
            Assert(siphon is { Amount: 4 }, "RALLY_MOVE grants Siphon(4) to Progenitor.");
            Assert(boss.Creature.GetPower<StrengthPower>()?.Amount == 3, "RALLY_MOVE grants +3 Strength.");

            // Roll Turn 4: HEAVY_SLAM_MOVE!
            boss.RollMove(targets);
            Assert(boss.NextMove.Id == "HEAVY_SLAM_MOVE", "Progenitor Turn 4 replaces Prepare with HEAVY_SLAM_MOVE.");
            int baseSlam = ascension == 0 ? 12 : 14;
            int liveBugs = ThingsBowlbugProgenitor.CountLiveBowlbugs(b.State);
            Assert(liveBugs >= 2, $"Expected at least 2 live Bowlbugs on Turn 4, got {liveBugs}.");

            b.State.CurrentSide = CombatSide.Player;
            siphon!.RefreshProjectedVigor();
            int expectedIntentWithAllBugs = baseSlam + 3 + 4 * liveBugs;
            Assert(boss.NextMove.Intents.OfType<SingleAttackIntent>().Single().GetTotalDamage(targets, boss.Creature) == expectedIntentWithAllBugs,
                $"Siphon live-previews {expectedIntentWithAllBugs} Heavy Slam damage during Player Turn 4.");
            Assert(siphon.DynamicVars["ProjectedVigor"].IntValue == 4 * liveBugs,
                "Siphon ProjectedVigor matches 4x live Bowlbugs.");

            // Kill 1 Bowlbug during Player Turn 4 -> live intent drops by 4!
            var victimBug = b.State.Enemies.First(c => c.IsAlive && c.Monster is (MegaCrit.Sts2.Core.Models.Monsters.BowlbugEgg or MegaCrit.Sts2.Core.Models.Monsters.BowlbugNectar or MegaCrit.Sts2.Core.Models.Monsters.BowlbugRock or MegaCrit.Sts2.Core.Models.Monsters.BowlbugSilk));
            await CreatureCmd.Kill(victimBug);
            int remainingBugs = ThingsBowlbugProgenitor.CountLiveBowlbugs(b.State);
            Assert(remainingBugs == liveBugs - 1, "Killing one Bowlbug decrements live Bowlbug count.");
            Assert(boss.NextMove.Intents.OfType<SingleAttackIntent>().Single().GetTotalDamage(targets, boss.Creature) == baseSlam + 3 + 4 * remainingBugs,
                "Killing a Bowlbug immediately lowers Progenitor's Heavy Slam intent by 4.");

            // End Player Turn 4 -> Siphon converts to Swarm Vigor without double-counting!
            await SideEnding(b, CombatSide.Player, targets);
            await EndPlayer(b, player);
            await SideEnded(b, CombatSide.Player, targets);
            Assert(boss.Creature.GetPower<ThingsBowlbugSiphonPower>() == null, "Siphon expires at Player Turn end.");
            Assert(boss.Creature.GetPower<ThingsBowlbugVigorPower>()?.Amount == 4 * remainingBugs,
                "Siphon converts into 4x remaining Bowlbugs of Swarm Vigor.");

            // Enemy Turn 4: HEAVY_SLAM_MOVE deals exact damage, consumes Swarm Vigor, and applies Swarm Carapace!
            b.State.CurrentSide = CombatSide.Enemy;
            await Hook.BeforeSideTurnStart(b.State, CombatSide.Enemy, b.Enemies);
            await boss.Creature.AfterTurnStart(CombatSide.Enemy);
            await Hook.AfterBlockCleared(b.State, boss.Creature);
            int hpBeforeSlam = player.Creature.CurrentHp;
            await boss.PerformMove();
            int expectedSlamDealt = baseSlam + 3 + 4 * remainingBugs;
            Assert(hpBeforeSlam - player.Creature.CurrentHp == expectedSlamDealt,
                $"HEAVY_SLAM_MOVE deals {expectedSlamDealt} damage ({hpBeforeSlam - player.Creature.CurrentHp}).");
            Assert(boss.Creature.GetPower<ThingsBowlbugVigorPower>() == null,
                "Swarm Vigor is consumed after Heavy Slam.");

            int carapacePerBug = ascension == 0 ? 5 : 7;
            Assert(boss.Creature.GetPower<ThingsBowlbugCarapacePower>()?.Amount == carapacePerBug,
                "HEAVY_SLAM_MOVE applies Swarm Carapace (5 A0 / 7 A8+).");
            Assert(boss.Creature.Block == remainingBugs * carapacePerBug,
                $"Swarm Carapace immediately grants {remainingBugs * carapacePerBug} Block.");

            // Player Turn 5: Unblocked damage ticks down instinct & spawning a Bowlbug dynamically grants +Carapace Block!
            b.State.CurrentSide = CombatSide.Player;
            int blockBeforeSpawn = (int)boss.Creature.Block;
            string openSlot = b.Encounter.Slots.First(slot => b.State.Enemies.All(e => !e.IsAlive || e.SlotName != slot));
            await CreatureCmd.Add<MegaCrit.Sts2.Core.Models.Monsters.BowlbugEgg>(b.State, openSlot);
            Assert(boss.Creature.Block == blockBeforeSpawn + carapacePerBug,
                "Spawning a Bowlbug while Swarm Carapace is active grants +5/+7 Block.");

            // Deal powered attack while Bowlbug lives -> Protect the Master reduces player Attack damage by 25% (20 -> 15)!
            int currentBlock = (int)boss.Creature.Block;
            int hpBeforePoweredHit = boss.Creature.CurrentHp;
            await CreatureCmd.Damage(Choice, boss.Creature, currentBlock + 20m, MegaCrit.Sts2.Core.ValueProps.ValueProp.Move, player.Creature);
            int expectedReducedTotal = (int)((currentBlock + 20) * 0.75m);
            int expectedPoweredUnblocked = Math.Max(0, expectedReducedTotal - currentBlock);
            Assert(hpBeforePoweredHit - boss.Creature.CurrentHp == expectedPoweredUnblocked,
                $"Protect the Master must reduce powered player Attack by 25% (expected {expectedPoweredUnblocked}, got {hpBeforePoweredHit - boss.Creature.CurrentHp}).");
            int thresholdAfterPowered = instinct.Amount;

            // Deal unblocked damage past Block -> instinct ticks down by UnblockedDamage only!
            currentBlock = (int)boss.Creature.Block;
            int hpBeforeHit = boss.Creature.CurrentHp;
            await CreatureCmd.Damage(Choice, boss.Creature, currentBlock + 10m, MegaCrit.Sts2.Core.ValueProps.ValueProp.Unpowered, player.Creature);
            int actualUnblocked = hpBeforeHit - boss.Creature.CurrentHp;
            Assert(actualUnblocked == 10 && instinct.Amount == thresholdAfterPowered - actualUnblocked,
                $"Nest-Protecting Instinct decrements strictly by unblocked damage ({instinct.Amount} vs {thresholdAfterPowered - actualUnblocked}).");

            // Player Turn 5b: Breaking Nest-Protecting Instinct during Player Turn spawns 2 STUNNED Bowlbugs
            // that skip the immediately following Enemy Turn (even after OnSideSwitch clears SpawnedThisTurn!)
            // and then cleanly resume their native opening moves on the next turn.
            b.State.CurrentSide = CombatSide.Player;
            var bugsBeforeBreak = b.State.Enemies.Where(c => c != boss.Creature && c.IsAlive).ToHashSet();
            int remainingInstinct = instinct.Amount;
            int bossBlockBeforeBreak = (int)boss.Creature.Block;
            await CreatureCmd.Damage(Choice, boss.Creature, bossBlockBeforeBreak + remainingInstinct,
                MegaCrit.Sts2.Core.ValueProps.ValueProp.Unpowered, player.Creature);
            var newlySpawnedBugs = b.State.Enemies
                .Where(c => c != boss.Creature && c.IsAlive && !bugsBeforeBreak.Contains(c))
                .ToArray();
            Assert(newlySpawnedBugs.Length == 2,
                $"Breaking Nest-Protecting Instinct during Player Turn must spawn 2 Bowlbugs, got {newlySpawnedBugs.Length}.");
            foreach (var bug in newlySpawnedBugs)
            {
                Assert(bug.Monster!.NextMove.Id == "STUNNED" && bug.Monster.NextMove.Intents.Any(i => i is StunIntent),
                    $"Player-turn instinct-spawned {bug.Monster.Id.Entry} must start STUNNED (got {bug.Monster.NextMove.Id}).");
            }

            // Simulate native Player -> Enemy OnSideSwitch (which resets SpawnedThisTurn = false) and execute newly spawned bugs!
            b.State.CurrentSide = CombatSide.Enemy;
            foreach (var bug in newlySpawnedBugs)
                bug.OnSideSwitch();
            int hpBeforeNewBugsAct = player.Creature.CurrentHp;
            foreach (var bug in newlySpawnedBugs)
                await bug.Monster!.PerformMove();
            Assert(player.Creature.CurrentHp == hpBeforeNewBugsAct,
                $"Player-turn spawned Bowlbugs must deal 0 damage on the immediate Enemy Turn (lost {hpBeforeNewBugsAct - player.Creature.CurrentHp}).");
            foreach (var bug in newlySpawnedBugs)
            {
                bug.Monster!.RollMove(targets);
                Assert(bug.Monster.NextMove.Id != "STUNNED",
                    $"Instinct-spawned {bug.Monster.Id.Entry} must cleanly resume native moves on the next turn (still {bug.Monster.NextMove.Id}).");
            }

            // Enemy Turn 5: REST_MOVE & Swarm Carapace expires at BeforeSideTurnStart(CombatSide.Enemy)!
            boss.RollMove(targets);
            Assert(boss.NextMove.Id == "REST_MOVE", "Progenitor Turn 5 is REST_MOVE.");
            b.State.CurrentSide = CombatSide.Enemy;
            await Hook.BeforeSideTurnStart(b.State, CombatSide.Enemy, b.Enemies);
            Assert(boss.Creature.GetPower<ThingsBowlbugCarapacePower>() == null,
                "Swarm Carapace expires at the start of Progenitor's next turn.");

            DeactivateSyntheticCombat();
        }
        GD.Print("PASS Bowlbug Progenitor unblocked-damage instinct, player-turn summon stun, Siphon->Vigor live intent & conversion, and Heavy Slam + Swarm Carapace.");
    }
}
