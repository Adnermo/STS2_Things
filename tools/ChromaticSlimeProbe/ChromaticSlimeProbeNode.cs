using System.Reflection;
using System.Runtime.Loader;
using Godot;
using MegaCrit.Sts2.Core.Combat;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Ascension;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.Entities.Creatures;
using MegaCrit.Sts2.Core.Entities.Players;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.Hooks;
using MegaCrit.Sts2.Core.HoverTips;
using MegaCrit.Sts2.Core.Localization;
using MegaCrit.Sts2.Core.Map;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Models.Cards;
using MegaCrit.Sts2.Core.Models.Characters;
using MegaCrit.Sts2.Core.Models.Powers;
using MegaCrit.Sts2.Core.MonsterMoves.Intents;
using MegaCrit.Sts2.Core.MonsterMoves.MonsterMoveStateMachine;
using MegaCrit.Sts2.Core.Multiplayer;
using MegaCrit.Sts2.Core.Rooms;
using MegaCrit.Sts2.Core.Runs;
using MegaCrit.Sts2.Core.Saves;
using MegaCrit.Sts2.Core.TestSupport;
using MegaCrit.Sts2.Core.Unlocks;
using MegaCrit.Sts2.Core.ValueProps;
using STS2_Things.Acts;
using STS2_Things.Encounters;
using STS2_Things.Monsters;
using STS2_Things.Powers;

public partial class ChromaticSlimeProbeNode : Node
{
    private static readonly ThrowingPlayerChoiceContext Choice = new();
    private static int _checks;
    private string _root = null!;

    public override void _Ready()
    {
        AssemblyLoadContext.Default.Resolving += ResolveRuntimeDependency;
        _ = RunProbe();
    }

    private async Task RunProbe()
    {
        try
        {
            _root = Path.GetFullPath(Path.Combine(ProjectSettings.GlobalizePath("res://"), "../.."));
            TestMode.TurnOnInternal();
            string mcpPck = Path.GetFullPath(Path.Combine(_root, "../STS2-MCP/.state/runtimes/v115/00ba6d0a8508/game/SlayTheSpire2.pck"));
            string vanillaPck = File.Exists(mcpPck)
                ? mcpPck
                : "D:/Steam/steamapps/common/Slay the Spire 2/SlayTheSpire2.pck";
            ProjectSettings.LoadResourcePack(vanillaPck);
            string pack = System.Environment.GetEnvironmentVariable("THINGS_PROBE_PCK")
                ?? new[]
                {
                    Path.Combine(_root, "build/v115.0/STS2_Things.pck"),
                    Path.Combine(_root, "build/v111.1/STS2_Things.pck"),
                    Path.Combine(_root, "build/unified/STS2_Things.pck"),
                }.FirstOrDefault(File.Exists)
                ?? Path.Combine(_root, "build/v115.0/STS2_Things.pck");
            Assert(File.Exists(pack), $"Shipping mod PCK exists at {pack}.");
            Assert(ProjectSettings.LoadResourcePack(pack), "Shipping mod PCK mounts cleanly.");

            SaveManager.Instance.InitSettingsDataForTest();
            SaveManager.Instance.InitPrefsDataForTest();
            SaveManager.Instance.SettingsSave.Language = "eng";
            InitializeModelDb();
            LocManager.Initialize();

            await VerifyPoolsLocalizationAndResources();
            await VerifyLargeStatsMovesAndNoHalfHpSplit();
            await VerifyLargeDeathSplitsAndStrains();
            await VerifyMediumDeathSplitsSimultaneousAoEAndWinCondition();
            await VerifyMultiplayerAndAscensionScaling();
            await VerifyEnemyTurnPoisonDeath();

            if (OS.GetCmdlineUserArgs().Contains("--visual"))
                await RenderVisualProbe();

            DeactivateSyntheticCombat();
            GD.Print($"Chromatic Slime probe: PASS ({_checks} assertions)");
            GetTree().Quit(0);
        }
        catch (Exception exception)
        {
            GD.PushError(exception.ToString());
            GetTree().Quit(1);
        }
    }

    private static async Task<Fixture> Scenario(int players = 1, int ascension = 0)
    {
        DeactivateSyntheticCombat();
        var party = Enumerable.Range(1, players)
            .Select(i => Player.CreateForNewRun<Ironclad>(UnlockState.all, (ulong)i))
            .ToList();
        var run = ProbeRuntimeApi.CreateForNewRun(
            party,
            ActModel.GetDefaultList().Select(act => act.ToMutable()).ToList(),
            [],
            GameMode.Standard,
            ascension,
            $"chromatic-slime-p{players}-a{ascension}");
        run.CurrentActIndex = 1;
        typeof(RunManager).GetProperty("State", BindingFlags.NonPublic | BindingFlags.Instance)!
            .SetValue(RunManager.Instance, run);
        typeof(RunManager).GetProperty("AscensionManager")!
            .SetValue(RunManager.Instance, ProbeRuntimeApi.Ascension(ascension));
        typeof(RunManager).GetProperty("NetService")!
            .SetValue(RunManager.Instance, new NetSingleplayerGameService());

        var encounter = (ThingsChromaticSlimeWeak)ModelDb.Encounter<ThingsChromaticSlimeWeak>().ToMutable();
        run.AppendToMapPointHistory(MapPointType.Monster, RoomType.Monster, encounter.Id);
        var room = new CombatRoom(encounter, run);
        run.PushRoom(room);

        foreach (var player in party)
        {
            player.ResetCombatState();
            room.CombatState.AddPlayer(player);
            player.PopulateCombatState(run.Rng.Shuffle, room.CombatState);
        }

        encounter.GenerateMonstersWithSlots(run);
        var addedEnemies = new List<Creature>();
        foreach (var (monster, slot) in encounter.MonstersWithSlots)
        {
            var entity = room.CombatState.CreateCreature(monster, CombatSide.Enemy, slot);
            room.CombatState.AddCreature(entity);
            monster.SetUpForCombat();
            monster.RollMove(party.Select(player => player.Creature));
            addedEnemies.Add(entity);
        }

        room.CombatState.CurrentSide = CombatSide.Player;
        ActivateSyntheticCombat(room.CombatState);
        foreach (Creature enemy in addedEnemies)
            await enemy.AfterAddedToRoom();
        await Hook.BeforeCombatStart(run, room.CombatState);
        foreach (var player in party)
            await Hook.BeforeHandDraw(room.CombatState, player, Choice);
        return new Fixture(run, room, party, encounter);
    }

    private static async Task RunEnemyTurnAndPrepareNextPlayerTurn(Fixture s)
    {
        s.Room.CombatState.CurrentSide = CombatSide.Enemy;
        var actors = s.Room.CombatState.Enemies.Where(c => c.IsAlive).ToList();
        foreach (Creature enemy in actors)
        {
            if (s.Room.CombatState.ContainsCreature(enemy) && enemy.IsAlive)
                await enemy.Monster!.PerformMove();
        }
        s.Room.CombatState.CurrentSide = CombatSide.Player;
        foreach (Creature enemy in s.Room.CombatState.Enemies.Where(c => c.IsAlive))
        {
            enemy.OnSideSwitch();
            enemy.PrepareForNextTurn(s.Players.Select(p => p.Creature));
        }
    }

    private static Task AttackCardHit(CardModel card, Creature target, decimal damage)
    {
        return DamageCmd.Attack(damage).FromCard(card, null).Targeting(target).Execute(Choice);
    }

    private static CardModel MakeOwnedAttack(Player owner)
    {
        CardModel card = ModelDb.Card<StrikeIronclad>().ToMutable();
        card.Owner = owner;
        return card;
    }

    private static CardModel MakeOwnedSkill(Player owner)
    {
        CardModel card = ModelDb.Card<DefendIronclad>().ToMutable();
        card.Owner = owner;
        return card;
    }

    private static CardModel MakeOwnedPower(Player owner)
    {
        CardModel card = ModelDb.Card<Inflame>().ToMutable();
        card.Owner = owner;
        return card;
    }

    private static void AssertCleanLoc(string text, string label)
    {
        Assert(!string.IsNullOrWhiteSpace(text), $"Empty localization for {label}.");
        Assert(!text.Contains('{') && !text.Contains('}'), $"Unresolved SmartFormat placeholder in {label}: {text}");
    }

    private static async Task VerifyPoolsLocalizationAndResources()
    {
        var depths = ModelDb.Act<ThingsDepths>();
        Assert(depths.AllRegularEncounters.Any(e => e is ThingsChromaticSlimeWeak),
            "ThingsChromaticSlimeWeak is registered in Depths regular encounter pool.");
        Assert(!depths.AllWeakEncounters.Any(e => e is ThingsChromaticSlimeWeak),
            "ThingsChromaticSlimeWeak is NOT in Depths weak pool.");

        var enc = ModelDb.Encounter<ThingsChromaticSlimeWeak>();
        Assert(!enc.IsWeak, "Encounter IsWeak is false.");
        Assert(enc.Slots.SequenceEqual(["small_1", "med_1", "small_2", "large", "small_3", "med_2", "small_4"]),
            "Encounter defines all 7 non-overlapping split slots.");

        MonsterModel[] monsters =
        [
            ModelDb.Monster<ThingsChromaticSlimeLarge>(),
            ModelDb.Monster<ThingsChromaticSlimeMediumCrimson>(),
            ModelDb.Monster<ThingsChromaticSlimeMediumAmber>(),
            ModelDb.Monster<ThingsChromaticSlimeMediumAzure>(),
            ModelDb.Monster<ThingsChromaticSlimeSmallCrimson>(),
            ModelDb.Monster<ThingsChromaticSlimeSmallAmber>(),
            ModelDb.Monster<ThingsChromaticSlimeSmallAzure>(),
        ];
        foreach (var m in monsters)
        {
            string vp = (string)typeof(MonsterModel).GetProperty("VisualsPath", BindingFlags.NonPublic | BindingFlags.Instance)!
                .GetValue(m)!;
            Assert(ResourceLoader.Exists(vp), $"Visuals scene exists for {m.Id.Entry}: {vp}");
        }

        string[] distinctVisuals = monsters
            .Select(m => (string)typeof(MonsterModel).GetProperty("VisualsPath", BindingFlags.NonPublic | BindingFlags.Instance)!.GetValue(m)!)
            .Distinct(StringComparer.Ordinal)
            .OrderBy(p => p, StringComparer.Ordinal)
            .ToArray();
        Assert(
            distinctVisuals.SequenceEqual([
                "res://scenes/creature_visuals/chromatic_slime_large.tscn",
                "res://scenes/creature_visuals/chromatic_slime_medium.tscn",
                "res://scenes/creature_visuals/chromatic_slime_small.tscn",
            ]),
            $"Chromatic Slime family shares exactly 3 tier scenes (got {string.Join(", ", distinctVisuals)}).");

        var guardType = typeof(ThingsChromaticSlimeWeak).Assembly.GetType("STS2_Things.Hooks.ThreadedScenePreloadGuardPatch");
        Assert(guardType != null, "ThreadedScenePreloadGuardPatch type exists.");
        var shouldSerialize = guardType!.GetMethod("ShouldSerializeScene", BindingFlags.NonPublic | BindingFlags.Static)!;
        Assert((bool)shouldSerialize.Invoke(null, ["res://scenes/creature_visuals/chromatic_slime_medium.tscn"])!,
            "Preload guard serializes chromatic_slime_medium.tscn.");
        Assert((bool)shouldSerialize.Invoke(null, ["res://scenes/backgrounds/things_chromatic_slime_weak/things_chromatic_slime_weak_background.tscn"])!,
            "Preload guard serializes Chromatic Slime background scene.");
        Assert(!(bool)shouldSerialize.Invoke(null, ["res://scenes/creature_visuals/ironclad.tscn"])!,
            "Preload guard leaves vanilla creature scenes untouched.");

        var power = ModelDb.Power<ThingsChromaticFissionPower>();
        Assert(!power.ShouldScaleInMultiplayer, "Chromatic Fission must NOT double-scale in multiplayer.");

        // Check both languages on canonical preview + live Large & live Medium hover tips
        var sLive = await Scenario();
        int largeSplitHp = Math.Max(1, sLive.Large.Creature.MaxHp / ThingsChromaticFissionPower.SplitHpDivisor);
        var largeFission = sLive.Large.Creature.GetPower<ThingsChromaticFissionPower>()!;

        // Spawn a live Medium Crimson via lethal overkill attack to verify live medium hover tip too
        var sMed = await Scenario();
        int medExpectedHp = Math.Max(1, sMed.Large.Creature.MaxHp / ThingsChromaticFissionPower.SplitHpDivisor);
        await AttackCardHit(MakeOwnedAttack(sMed.Player), sMed.Large.Creature, sMed.Large.Creature.CurrentHp + 10);
        Creature liveMedCrimson = sMed.Room.CombatState.Enemies.Single(c => c.IsAlive && c.Monster is ThingsChromaticSlimeMediumCrimson);
        int smallExpectedHp = Math.Max(1, medExpectedHp / ThingsChromaticFissionPower.SplitHpDivisor);
        var medFission = liveMedCrimson.GetPower<ThingsChromaticFissionPower>()!;

        foreach (string lang in new[] { "eng", "zhs" })
        {
            SaveManager.Instance.SettingsSave.Language = lang;
            LocManager.Initialize();

            foreach (string key in new[]
            {
                "THINGS_CHROMATIC_FISSION_POWER.largeDescription",
                "THINGS_CHROMATIC_FISSION_POWER.mediumDescription",
            })
            {
                Assert(LocString.Exists("powers", key), $"Missing power key {key} ({lang}).");
            }

            foreach (string removedKey in new[]
            {
                "THINGS_CHROMATIC_FISSION_POWER.pendingSplitDescription",
                "THINGS_CHROMATIC_FISSION_POWER.pendingMediumSplitDescription",
            })
            {
                Assert(!LocString.Exists("powers", removedKey), $"Obsolete key {removedKey} should be removed ({lang}).");
            }

            foreach (string removedMoveKey in new[]
            {
                "THINGS_CHROMATIC_SLIME_LARGE.moves.SPLIT.title",
                "THINGS_CHROMATIC_SLIME_MEDIUM_CRIMSON.moves.SPLIT.title",
                "THINGS_CHROMATIC_SLIME_MEDIUM_AMBER.moves.SPLIT.title",
                "THINGS_CHROMATIC_SLIME_MEDIUM_AZURE.moves.SPLIT.title",
            })
            {
                Assert(!LocString.Exists("monsters", removedMoveKey), $"Obsolete move key {removedMoveKey} should be removed ({lang}).");
            }

            // Canonical Description & SmartDescription preview (immutable)
            AssertCleanLoc(power.Title.GetFormattedText(), $"Power.Title ({lang})");
            AssertCleanLoc(power.Description.GetFormattedText(), $"Power.Description ({lang})");
            var canonicalSmart = power.SmartDescription;
            canonicalSmart.Add("Amount", 60);
            canonicalSmart.Add("OwnerName", ModelDb.Monster<ThingsChromaticSlimeLarge>().Title);
            power.DynamicVars.AddTo(canonicalSmart);
            AssertCleanLoc(canonicalSmart.GetFormattedText(), $"Power.CanonicalSmart ({lang})");

            // Live Large tooltip
            string largeTip = largeFission.HoverTips.OfType<HoverTip>().First().Description;
            AssertCleanLoc(largeTip, $"Large.HoverTip ({lang})");
            Assert(largeTip.Contains($"[blue]{largeSplitHp}[/blue]"),
                $"Large tooltip shows exact half MaxHp ({largeSplitHp}) in {lang}: {largeTip}");

            // Live Medium tooltip
            string medTip = medFission.HoverTips.OfType<HoverTip>().First().Description;
            AssertCleanLoc(medTip, $"Medium.HoverTip ({lang})");
            Assert(medTip.Contains($"[blue]{smallExpectedHp}[/blue]"),
                $"Medium tooltip shows exact half MaxHp ({smallExpectedHp}) in {lang}: {medTip}");
            string expectedSmallTitle = ModelDb.Monster<ThingsChromaticSlimeSmallCrimson>().Title.GetFormattedText();
            Assert(medTip.Contains(expectedSmallTitle),
                $"Medium tooltip names its child {expectedSmallTitle} in {lang}: {medTip}");
        }

        SaveManager.Instance.SettingsSave.Language = "eng";
        LocManager.Initialize();
        Assert(ModelDb.Monster<ThingsChromaticSlimeLarge>().Title.GetFormattedText() == "Chromatic Slime (L)", "ENG large title.");
        Assert(power.Title.GetFormattedText() == "Chromatic Fission", "ENG power title.");
        Assert((power.Description.GetFormattedText().Contains("When this creature dies") || power.Description.GetFormattedText().Contains("Upon death")) && power.Description.GetFormattedText().Contains("Crimson"),
            "ENG power description describes death-triggered split and Crimson.");
        Assert(power.HoverTips.OfType<HoverTip>().Any(t => t.Id.Contains("BLOCK", StringComparison.OrdinalIgnoreCase)),
            "Power includes Block hover tip.");
        Assert(power.HoverTips.OfType<HoverTip>().Any(t => t.Id.Contains("WEAK", StringComparison.OrdinalIgnoreCase)),
            "Power includes Weak hover tip.");

        SaveManager.Instance.SettingsSave.Language = "zhs";
        LocManager.Initialize();
        Assert(ModelDb.Monster<ThingsChromaticSlimeLarge>().Title.GetFormattedText() == "异彩史莱姆（大）", "ZHS large title.");
        Assert(power.Title.GetFormattedText() == "异彩裂变", "ZHS power title.");
        Assert(power.Description.GetFormattedText().Contains("死亡时") && power.Description.GetFormattedText().Contains("炽红"),
            "ZHS power description describes death-triggered split and 炽红.");

        SaveManager.Instance.SettingsSave.Language = "eng";
        LocManager.Initialize();
        GD.Print("PASS Depths regular pool, 7-slot layout, ZHS/ENG death-split localization, and visual scene resources.");
    }

    private static async Task VerifyLargeStatsMovesAndNoHalfHpSplit()
    {
        // 1P A0 base stats + original 3-move prismatic cycle
        var s = await Scenario(players: 1, ascension: 0);
        Assert(s.Large.MinInitialHp == 64 && s.Large.MaxInitialHp == 70,
            $"Large A0 HP updated to 64..70 (got {s.Large.MinInitialHp}..{s.Large.MaxInitialHp}).");
        Assert(s.Large.Creature.HasPower<ThingsChromaticFissionPower>(), "Large starts combat with Chromatic Fission.");
        var fission = s.Large.Creature.GetPower<ThingsChromaticFissionPower>()!;
        int expectedLargeSplit = Math.Max(1, s.Large.Creature.MaxHp / ThingsChromaticFissionPower.SplitHpDivisor);
        Assert(fission.Amount == expectedLargeSplit,
            $"Chromatic Fission Amount equals MaxHp / 3 ({expectedLargeSplit}, got {fission.Amount}).");
        Assert(fission.DisplayAmount == expectedLargeSplit,
            $"DisplayAmount equals MaxHp / 3 ({expectedLargeSplit}, got {fission.DisplayAmount}).");
        Assert(s.Large.Creature.SlotName == "large", "Large occupies 'large' slot.");

        string[] cycle = ["PRISM_SPLASH_MOVE", "REFRACTIVE_GEL_MOVE", "CHROMATIC_SLAM_MOVE"];
        for (int turn = 0; turn < 6; turn++)
        {
            if (turn > 0)
            {
                s.Large.MoveStateMachine!.OnMovePerformed(s.Large.NextMove);
                s.Large.RollMove([s.Player.Creature]);
            }
            Assert(s.Large.NextMove.Id == cycle[turn % 3], $"Large deterministic cycle turn {turn}: {s.Large.NextMove.Id}");
        }

        // Half-HP and 1-HP NEVER interrupt intent or trigger a split on Large!
        var sExec = await Scenario(players: 1, ascension: 0);
        await CreatureCmd.SetMaxHp(sExec.Player.Creature, 250);
        await CreatureCmd.Heal(sExec.Player.Creature, 250);
        Creature large = sExec.Large.Creature;
        int halfHp = large.MaxHp / 2;

        // Drop to 49% HP
        await AttackCardHit(MakeOwnedAttack(sExec.Player), large, large.CurrentHp - (halfHp - 1));
        Assert(large.IsAlive && large.CurrentHp == halfHp - 1, "Large dropped below 50% HP.");
        Assert(sExec.Large.NextMove.Id == "PRISM_SPLASH_MOVE", "Dropping to 49% HP NEVER interrupts Large intent.");
        Assert(sExec.Room.CombatState.Enemies.Count(c => c.IsAlive) == 1, "No children spawned at 49% HP.");
        Assert(!GetIsSplitExecuted(large.GetPower<ThingsChromaticFissionPower>()!), "Fission NOT executed at 49% HP.");

        // Turn 1 executes PRISM_SPLASH_MOVE normally instead of splitting
        await RunEnemyTurnAndPrepareNextPlayerTurn(sExec);
        Assert(large.IsAlive && sExec.Room.CombatState.Enemies.Count(c => c.IsAlive) == 1, "Enemy Turn at 49% HP does NOT split.");
        int slimedAfterT1 = sExec.Player.PlayerCombatState!.DiscardPile.Cards.Count(c => c is Slimed);
        Assert(slimedAfterT1 == 2, $"PRISM_SPLASH_MOVE adds 2 Slimed to Discard (got {slimedAfterT1}).");
        Assert(sExec.Large.NextMove.Id == "REFRACTIVE_GEL_MOVE", "T2 rolls REFRACTIVE_GEL_MOVE.");

        // Drop to 20% HP -> still no split; Turn 2 executes REFRACTIVE_GEL_MOVE
        int target20 = Math.Max(2, large.MaxHp / 5);
        await AttackCardHit(MakeOwnedAttack(sExec.Player), large, large.CurrentHp - target20);
        Assert(large.CurrentHp == target20 && sExec.Large.NextMove.Id == "REFRACTIVE_GEL_MOVE",
            "Dropping to 20% HP NEVER interrupts Large intent.");
        await RunEnemyTurnAndPrepareNextPlayerTurn(sExec);
        Assert(large.IsAlive && sExec.Room.CombatState.Enemies.Count(c => c.IsAlive) == 1, "Enemy Turn at 20% HP does NOT split.");
        Assert(large.Block == 9, $"REFRACTIVE_GEL_MOVE grants 9 Block at A0 (got {large.Block}).");
        Assert(large.GetPowerAmount<StrengthPower>() == 2,
            $"REFRACTIVE_GEL_MOVE grants +2 Strength at A0 (got {large.GetPowerAmount<StrengthPower>()}).");
        Assert(sExec.Large.NextMove.Id == "CHROMATIC_SLAM_MOVE", "T3 rolls CHROMATIC_SLAM_MOVE.");

        // Drop through Block straight to 1 HP -> still NEVER splits! Turn 3 executes CHROMATIC_SLAM_MOVE
        await CreatureCmd.Damage(Choice, large, large.Block + large.CurrentHp - 1, ValueProp.Unpowered, sExec.Player.Creature);
        Assert(large.IsAlive && large.CurrentHp == 1, "Large reduced to exactly 1 HP.");
        Assert(sExec.Large.NextMove.Id == "CHROMATIC_SLAM_MOVE", "1-HP Large keeps CHROMATIC_SLAM_MOVE intent.");
        int hpBeforeSlam = sExec.Player.Creature.CurrentHp;
        await RunEnemyTurnAndPrepareNextPlayerTurn(sExec);
        Assert(large.IsAlive && sExec.Room.CombatState.Enemies.Count(c => c.IsAlive) == 1, "Enemy Turn at 1 HP does NOT split.");
        Assert(hpBeforeSlam - sExec.Player.Creature.CurrentHp == 28,
            $"CHROMATIC_SLAM_MOVE deals 26 + 2 Str = 28 dmg at A0 (got {hpBeforeSlam - sExec.Player.Creature.CurrentHp}).");

        // Dynamic MaxHp change updates DisplayAmount + tooltip live
        await CreatureCmd.SetMaxHp(large, 100);
        var liveFission = large.GetPower<ThingsChromaticFissionPower>()!;
        Assert(liveFission.DisplayAmount == 33, $"DisplayAmount tracks live MaxHp/3 (expected 33, got {liveFission.DisplayAmount}).");
        string updatedTip = liveFission.HoverTips.OfType<HoverTip>().First().Description;
        Assert(updatedTip.Contains("[blue]33[/blue]"), $"Tooltip updates live when MaxHp changes: {updatedTip}");

        // Half-HP and 1-HP NEVER split on Medium either!
        await AttackCardHit(MakeOwnedAttack(sExec.Player), large, 20);
        var meds = sExec.Room.CombatState.Enemies.Where(c => c.IsAlive).ToList();
        Assert(meds.Count == 2 && meds.All(m => m.MaxHp == 33 && m.CurrentHp == 33),
            "Killing 100-MaxHp Large spawns 2 Mediums at 33/33 HP.");
        Creature medA = meds[0];
        Creature medB = meds[1];
        string medAIntent = medA.Monster!.NextMove.Id;
        string medBIntent = medB.Monster!.NextMove.Id;
        await AttackCardHit(MakeOwnedAttack(sExec.Player), medA, medA.CurrentHp - 13); // ~39% HP
        await AttackCardHit(MakeOwnedAttack(sExec.Player), medB, medB.CurrentHp - 1);  // 1 HP
        Assert(medA.CurrentHp == 13 && medA.Monster.NextMove.Id == medAIntent, "Medium at ~39% HP never changes intent or splits.");
        Assert(medB.CurrentHp == 1 && medB.Monster.NextMove.Id == medBIntent, "Medium at 1 HP never changes intent or splits.");
        await RunEnemyTurnAndPrepareNextPlayerTurn(sExec);
        Assert(sExec.Room.CombatState.Enemies.Count(c => c.IsAlive) == 2 && medA.IsAlive && medB.IsAlive,
            "Mediums at 40% and 1 HP survive Enemy Turn without splitting.");

        GD.Print("PASS Large base HP/cycle unchanged and half-HP/1-HP NEVER splits Large or Medium.");
    }

    private static async Task VerifyLargeDeathSplitsAndStrains()
    {
        // Case A1: Powered Attack kill with exact boundary OverkillDamage == 5 -> Crimson + Azure
        {
            var s = await Scenario();
            Creature large = s.Large.Creature;
            int expectedSplitHp = Math.Max(1, large.MaxHp / ThingsChromaticFissionPower.SplitHpDivisor);
            await AttackCardHit(MakeOwnedAttack(s.Player), large, large.CurrentHp - 10);
            Assert(large.IsAlive && large.CurrentHp == 10, "Chipped Large to 10 HP without splitting.");

            await AttackCardHit(MakeOwnedAttack(s.Player), large, 15); // OverkillDamage == 5
            Assert(!large.IsAlive, "Large killed by Attack with exact Overkill == 5.");
            Assert(!s.Room.CombatState.EscapedCreatures.Any(), "Death split produces zero escaped creatures.");

            var meds = s.Room.CombatState.Enemies.Where(c => c.IsAlive).ToList();
            Assert(meds.Count == 2, $"Large death spawns 2 Mediums (got {meds.Count}).");
            Creature left = meds.Single(c => c.SlotName == "med_1");
            Creature right = meds.Single(c => c.SlotName == "med_2");
            Assert(left.Monster is ThingsChromaticSlimeMediumCrimson, "Overkill == 5 spawns Crimson in med_1.");
            Assert(right.Monster is ThingsChromaticSlimeMediumAzure, "Overkill == 5 spawns Azure in med_2.");
            Assert(left.MaxHp == expectedSplitHp && left.CurrentHp == expectedSplitHp,
                $"Left Medium has exact Large.MaxHp / 3 ({expectedSplitHp}, got {left.CurrentHp}/{left.MaxHp}).");
            Assert(right.MaxHp == expectedSplitHp && right.CurrentHp == expectedSplitHp,
                $"Right Medium has exact Large.MaxHp / 3 ({expectedSplitHp}, got {right.CurrentHp}/{right.MaxHp}).");
            Assert(left.GetPower<ThingsChromaticFissionPower>()?.DisplayAmount == Math.Max(1, expectedSplitHp / ThingsChromaticFissionPower.SplitHpDivisor),
                "Medium Crimson receives Chromatic Fission with DisplayAmount == Medium.MaxHp / 3.");
            Assert(right.GetPower<ThingsChromaticFissionPower>()?.DisplayAmount == Math.Max(1, expectedSplitHp / ThingsChromaticFissionPower.SplitHpDivisor),
                "Medium Azure receives Chromatic Fission with DisplayAmount == Medium.MaxHp / 3.");
            Assert(left.Monster!.NextMove.Id == "STUNNED" && left.Monster.NextMove.Intents.Any(i => i is StunIntent)
                && right.Monster!.NextMove.Id == "STUNNED" && right.Monster.NextMove.Intents.Any(i => i is StunIntent),
                $"Player-turn split Mediums must start STUNNED for 1 turn (got left={left.Monster!.NextMove.Id}, right={right.Monster!.NextMove.Id}).");

            // End player turn -> stunned Mediums take turn dealing 0 damage, then resume staggered opening moves next turn.
            int hpBeforeStunTurn = s.Player.Creature.CurrentHp;
            s.Room.CombatState.CurrentSide = CombatSide.Enemy;
            foreach (Creature m in meds)
            {
                m.OnSideSwitch();
                await m.TakeTurn();
            }
            Assert(s.Player.Creature.CurrentHp == hpBeforeStunTurn,
                "Stunned split Mediums must deal 0 damage on the enemy turn immediately after split.");
            s.Room.CombatState.CurrentSide = CombatSide.Player;
            foreach (Creature m in meds)
            {
                m.OnSideSwitch();
                m.PrepareForNextTurn([s.Player.Creature]);
            }
            Assert(left.Monster.NextMove.Id == "CRIMSON_REND_MOVE" && right.Monster.NextMove.Id == "TIDE_MIST_MOVE",
                $"Mediums must resume staggered opening moves after stun (got left={left.Monster.NextMove.Id}, right={right.Monster.NextMove.Id}).");
        }

        // Case A2: 1-shot burst kill from full HP with Overkill > 5 -> STILL splits into Crimson + Azure at Large.MaxHp / 3!
        {
            var s = await Scenario();
            Creature large = s.Large.Creature;
            int expectedSplitHp = Math.Max(1, large.MaxHp / ThingsChromaticFissionPower.SplitHpDivisor);
            await AttackCardHit(MakeOwnedAttack(s.Player), large, large.CurrentHp + 20);
            var meds = s.Room.CombatState.Enemies.Where(c => c.IsAlive).ToList();
            Assert(meds.Count == 2, "1-shot lethal Attack from full HP splits on death (2 Mediums).");
            Assert(meds.Single(c => c.SlotName == "med_1").Monster is ThingsChromaticSlimeMediumCrimson,
                "1-shot Overkill > 5 spawns Crimson.");
            Assert(meds.Single(c => c.SlotName == "med_2").Monster is ThingsChromaticSlimeMediumAzure,
                "1-shot Overkill > 5 spawns Azure.");
            Assert(meds.All(m => m.MaxHp == expectedSplitHp && m.CurrentHp == expectedSplitHp),
                "1-shot split Mediums get exact Large.MaxHp / 3.");
        }

        // Case B1: Powered Attack kill with OverkillDamage == 4 -> Amber + Crimson (Amber gets OpeningBlock)
        {
            var s = await Scenario();
            Creature large = s.Large.Creature;
            int expectedSplitHp = Math.Max(1, large.MaxHp / ThingsChromaticFissionPower.SplitHpDivisor);
            await AttackCardHit(MakeOwnedAttack(s.Player), large, large.CurrentHp + 4);
            var meds = s.Room.CombatState.Enemies.Where(c => c.IsAlive).ToList();
            Assert(meds.Count == 2, "Overkill == 4 spawns 2 Mediums.");
            Creature med1 = meds.Single(c => c.SlotName == "med_1");
            Creature med2 = meds.Single(c => c.SlotName == "med_2");
            Assert(med1.Monster is ThingsChromaticSlimeMediumAmber, "Overkill == 4 spawns Amber in med_1.");
            Assert(med1.Block == 6, $"Medium Amber gains 6 OpeningBlock at A0 (got {med1.Block}).");
            Assert(med2.Monster is ThingsChromaticSlimeMediumCrimson, "Overkill == 4 spawns Crimson in med_2.");
            Assert(meds.All(m => m.MaxHp == expectedSplitHp && m.CurrentHp == expectedSplitHp),
                "Overkill == 4 Mediums get exact Large.MaxHp / 3.");
        }

        // Case B2: Powered Attack exact lethal (OverkillDamage == 0) -> Amber + Crimson
        {
            var s = await Scenario();
            Creature large = s.Large.Creature;
            int expectedSplitHp = Math.Max(1, large.MaxHp / ThingsChromaticFissionPower.SplitHpDivisor);
            await AttackCardHit(MakeOwnedAttack(s.Player), large, large.CurrentHp);
            var meds = s.Room.CombatState.Enemies.Where(c => c.IsAlive).ToList();
            Assert(meds.Count == 2
                && meds.Single(c => c.SlotName == "med_1").Monster is ThingsChromaticSlimeMediumAmber
                && meds.Single(c => c.SlotName == "med_2").Monster is ThingsChromaticSlimeMediumCrimson
                && meds.All(m => m.MaxHp == expectedSplitHp && m.CurrentHp == expectedSplitHp),
                "Exact lethal Powered Attack (Overkill == 0) spawns Amber + Crimson at Large.MaxHp / 3.");
        }

        // Case C1: Skill card kill (even with Overkill == 30) -> Azure + Amber
        {
            var s = await Scenario();
            Creature large = s.Large.Creature;
            int expectedSplitHp = Math.Max(1, large.MaxHp / ThingsChromaticFissionPower.SplitHpDivisor);
            await AttackCardHit(MakeOwnedSkill(s.Player), large, large.CurrentHp + 30);
            var meds = s.Room.CombatState.Enemies.Where(c => c.IsAlive).ToList();
            Assert(meds.Count == 2
                && meds.Single(c => c.SlotName == "med_1").Monster is ThingsChromaticSlimeMediumAzure
                && meds.Single(c => c.SlotName == "med_2").Monster is ThingsChromaticSlimeMediumAmber
                && meds.Single(c => c.SlotName == "med_2").Block == 6
                && meds.All(m => m.MaxHp == expectedSplitHp && m.CurrentHp == expectedSplitHp),
                "Skill card kill spawns Azure + Amber (with OpeningBlock) at Large.MaxHp / 3.");
        }

        // Case C2: Power card kill -> Azure + Amber
        {
            var s = await Scenario();
            Creature large = s.Large.Creature;
            int expectedSplitHp = Math.Max(1, large.MaxHp / ThingsChromaticFissionPower.SplitHpDivisor);
            await AttackCardHit(MakeOwnedPower(s.Player), large, large.CurrentHp + 20);
            var meds = s.Room.CombatState.Enemies.Where(c => c.IsAlive).ToList();
            Assert(meds.Count == 2
                && meds.Single(c => c.SlotName == "med_1").Monster is ThingsChromaticSlimeMediumAzure
                && meds.Single(c => c.SlotName == "med_2").Monster is ThingsChromaticSlimeMediumAmber
                && meds.All(m => m.MaxHp == expectedSplitHp && m.CurrentHp == expectedSplitHp),
                "Power card kill spawns Azure + Amber at Large.MaxHp / 3.");
        }

        // Case C3: Unpowered / Thorns damage kill -> Azure + Amber
        {
            var s = await Scenario();
            Creature large = s.Large.Creature;
            int expectedSplitHp = Math.Max(1, large.MaxHp / ThingsChromaticFissionPower.SplitHpDivisor);
            await CreatureCmd.Damage(Choice, large, large.CurrentHp + 25, ValueProp.Unpowered, s.Player.Creature);
            var meds = s.Room.CombatState.Enemies.Where(c => c.IsAlive).ToList();
            Assert(meds.Count == 2
                && meds.Single(c => c.SlotName == "med_1").Monster is ThingsChromaticSlimeMediumAzure
                && meds.Single(c => c.SlotName == "med_2").Monster is ThingsChromaticSlimeMediumAmber
                && meds.All(m => m.MaxHp == expectedSplitHp && m.CurrentHp == expectedSplitHp),
                "Unpowered damage kill spawns Azure + Amber at Large.MaxHp / 3.");
        }

        // Case C4: Non-lethal Attack chip followed by direct CreatureCmd.Kill (Doom-style) -> Azure + Amber
        {
            var s = await Scenario();
            Creature large = s.Large.Creature;
            int expectedSplitHp = Math.Max(1, large.MaxHp / ThingsChromaticFissionPower.SplitHpDivisor);
            await AttackCardHit(MakeOwnedAttack(s.Player), large, 20);
            await CreatureCmd.Kill(large);
            var meds = s.Room.CombatState.Enemies.Where(c => c.IsAlive).ToList();
            Assert(meds.Count == 2
                && meds.Single(c => c.SlotName == "med_1").Monster is ThingsChromaticSlimeMediumAzure
                && meds.Single(c => c.SlotName == "med_2").Monster is ThingsChromaticSlimeMediumAmber
                && meds.All(m => m.MaxHp == expectedSplitHp && m.CurrentHp == expectedSplitHp),
                "Direct Doom-style CreatureCmd.Kill after Attack chip does NOT leak stale Attack info; spawns Azure + Amber.");
        }

        GD.Print("PASS all Large death-split strain rules (Overkill >= 5, Overkill < 5, Skill/Power/Unpowered/Kill) and exact Large.MaxHp/3 HP.");
    }

    private static async Task VerifyMediumDeathSplitsSimultaneousAoEAndWinCondition()
    {
        // 1. Simultaneous AoE kill of BOTH Mediums (Crimson + Azure) + full combat win condition checks
        {
            var s = await Scenario();
            Creature large = s.Large.Creature;
            var largeFission = large.GetPower<ThingsChromaticFissionPower>()!;
            Assert(!CombatManager.Instance.IsEnding && Hook.ShouldStopCombatFromEnding(s.Room.CombatState),
                "Combat does not end while Large carries Chromatic Fission.");

            int medHp = Math.Max(1, large.MaxHp / ThingsChromaticFissionPower.SplitHpDivisor);
            int smallHp = Math.Max(1, medHp / ThingsChromaticFissionPower.SplitHpDivisor);

            await AttackCardHit(MakeOwnedAttack(s.Player), large, large.CurrentHp + 10);
            Assert(!CombatManager.Instance.IsEnding, "Killing Large does NOT end combat.");
            Assert(GetIsSplitCompleted(largeFission) && !largeFission.ShouldStopCombatFromEnding(),
                "Dead Large's completed fission power stops holding combat open.");

            var meds = s.Room.CombatState.Enemies.Where(c => c.IsAlive).ToList();
            Assert(meds.Count == 2, "2 Mediums alive after Large dies.");
            Creature medCrimson = meds.Single(c => c.SlotName == "med_1");
            Creature medAzure = meds.Single(c => c.SlotName == "med_2");
            Assert(medCrimson.Monster is ThingsChromaticSlimeMediumCrimson && medAzure.Monster is ThingsChromaticSlimeMediumAzure,
                "med_1 Crimson, med_2 Azure.");

            // Simultaneous AoE kills BOTH Mediums in one Damage call
            await CreatureCmd.Damage(Choice, meds, 500, ValueProp.Move, s.Player.Creature, MakeOwnedAttack(s.Player), null);
            Assert(!CombatManager.Instance.IsEnding, "Simultaneous AoE kill of both Mediums does NOT end combat (4 Smalls spawn).");

            var smalls = s.Room.CombatState.Enemies.Where(c => c.IsAlive).ToList();
            Assert(smalls.Count == 4, $"Simultaneous AoE kill of 2 Mediums spawns 4 Smalls (got {smalls.Count}).");
            Assert(smalls.Select(c => c.SlotName).OrderBy(n => n).SequenceEqual(["small_1", "small_2", "small_3", "small_4"]),
                "All 4 Smalls occupy small_1..small_4 with zero slot collisions.");
            Assert(smalls.Where(c => c.SlotName is "small_1" or "small_2").All(c =>
                c.Monster is ThingsChromaticSlimeSmallCrimson && c.MaxHp == smallHp && c.CurrentHp == smallHp),
                $"med_1 Crimson spawns 2x Small Crimson with exact Medium.MaxHp/2 ({smallHp}).");
            Assert(smalls.Where(c => c.SlotName is "small_3" or "small_4").All(c =>
                c.Monster is ThingsChromaticSlimeSmallAzure && c.MaxHp == smallHp && c.CurrentHp == smallHp),
                $"med_2 Azure spawns 2x Small Azure with exact Medium.MaxHp/2 ({smallHp}).");
            Assert(smalls.All(c => !c.HasPower<ThingsChromaticFissionPower>()),
                "Terminal Smalls NEVER receive ThingsChromaticFissionPower.");
            Assert(smalls.All(c => c.Monster!.NextMove.Id == "STUNNED" && c.Monster.NextMove.Intents.Any(i => i is StunIntent)),
                "Player-turn split Smalls must start STUNNED for 1 turn.");
            int hpBeforeSmallStunTurn = s.Player.Creature.CurrentHp;
            s.Room.CombatState.CurrentSide = CombatSide.Enemy;
            foreach (Creature sm in smalls)
            {
                sm.OnSideSwitch();
                await sm.TakeTurn();
            }
            Assert(s.Player.Creature.CurrentHp == hpBeforeSmallStunTurn,
                "Stunned split Smalls must deal 0 damage on the enemy turn immediately after split.");
            s.Room.CombatState.CurrentSide = CombatSide.Player;
            foreach (Creature sm in smalls)
            {
                sm.OnSideSwitch();
                sm.PrepareForNextTurn([s.Player.Creature]);
            }
            Assert(smalls.All(c => c.Monster!.NextMove.Id != "STUNNED" && c.Monster.NextMove.Intents.Any()),
                "Split Smalls must resume normal opening intents on the turn after stun.");
            Assert(!Hook.ShouldStopCombatFromEnding(s.Room.CombatState),
                "With only terminal Smalls left, no ShouldStopCombatFromEnding power remains.");

            // Kill Smalls one by one; combat stays active until final Small dies, then IsEnding == true
            for (int i = 0; i < smalls.Count; i++)
            {
                await AttackCardHit(MakeOwnedAttack(s.Player), smalls[i], smalls[i].Block + smalls[i].CurrentHp + 10);
                if (i < smalls.Count - 1)
                    Assert(!CombatManager.Instance.IsEnding, $"Combat continues while Smalls remain ({smalls.Count - 1 - i} left).");
            }
            Assert(s.Room.CombatState.Enemies.All(c => !c.IsAlive), "Killing all 4 Smalls spawns nothing.");
            Assert(!Hook.ShouldStopCombatFromEnding(s.Room.CombatState), "No lingering ShouldStopCombatFromEnding powers after full clear.");
            Assert(CombatManager.Instance.IsEnding, "CombatManager.Instance.IsEnding becomes true cleanly after final Small dies.");
        }

        // 2. Medium Amber death splits into 2x Small Amber with OpeningBlock == 3 (A0)
        {
            var s = await Scenario(players: 1, ascension: 0);
            int medHp = Math.Max(1, s.Large.Creature.MaxHp / ThingsChromaticFissionPower.SplitHpDivisor);
            int smallHp = Math.Max(1, medHp / ThingsChromaticFissionPower.SplitHpDivisor);
            await AttackCardHit(MakeOwnedAttack(s.Player), s.Large.Creature, s.Large.Creature.CurrentHp); // Amber + Crimson
            Creature medAmber = s.Room.CombatState.Enemies.Single(c => c.IsAlive && c.Monster is ThingsChromaticSlimeMediumAmber);
            await CreatureCmd.Damage(Choice, medAmber, medAmber.Block + medAmber.CurrentHp + 10, ValueProp.Unpowered, s.Player.Creature);

            var smallAmbers = s.Room.CombatState.Enemies.Where(c => c.IsAlive && c.Monster is ThingsChromaticSlimeSmallAmber).ToList();
            Assert(smallAmbers.Count == 2, $"Medium Amber death spawns 2x Small Amber (got {smallAmbers.Count}).");
            Assert(smallAmbers.All(c => c.MaxHp == smallHp && c.CurrentHp == smallHp),
                $"Small Ambers get exact Medium.MaxHp/3 ({smallHp}).");
            Assert(smallAmbers.All(c => c.Block == 3),
                $"Small Ambers enter with 3 OpeningBlock at A0 (got {string.Join(",", smallAmbers.Select(c => c.Block))}).");
            Assert(smallAmbers.All(c => !c.HasPower<ThingsChromaticFissionPower>()), "Small Ambers have no fission power.");
        }

        // 3. 1-MaxHp parent edge case -> minimum 1 HP children at every split tier
        {
            var s = await Scenario();
            Creature large = s.Large.Creature;
            await CreatureCmd.SetMaxHp(large, 1);
            await AttackCardHit(MakeOwnedAttack(s.Player), large, 10);
            var meds = s.Room.CombatState.Enemies.Where(c => c.IsAlive).ToList();
            Assert(meds.Count == 2 && meds.All(m => m.MaxHp == 1 && m.CurrentHp == 1),
                "1-MaxHp Large splits into 2x 1/1 Mediums.");
            Assert(meds.All(m => m.GetPower<ThingsChromaticFissionPower>()?.DisplayAmount == 1),
                "1-MaxHp Mediums carry Chromatic Fission with DisplayAmount == 1.");

            await CreatureCmd.Damage(Choice, meds, 10, ValueProp.Unpowered, s.Player.Creature);
            var smalls = s.Room.CombatState.Enemies.Where(c => c.IsAlive).ToList();
            Assert(smalls.Count == 4 && smalls.All(sm => sm.MaxHp == 1 && sm.CurrentHp == 1 && !sm.HasPower<ThingsChromaticFissionPower>()),
                "1-MaxHp Mediums split into 4x terminal 1/1 Smalls.");
        }

        GD.Print("PASS Medium same-color death splits (Crimson/Amber/Azure), simultaneous AoE 4-Small split, win condition, and 1-HP edge case.");
    }

    private static async Task VerifyMultiplayerAndAscensionScaling()
    {
        foreach (var (players, ascension) in new[] { (1, 20), (2, 0), (4, 0), (4, 20) })
        {
            var s = await Scenario(players, ascension);
            Creature large = s.Large.Creature;
            if (players == 1 && ascension == 20)
            {
                Assert(s.Large.MinInitialHp == 72 && s.Large.MaxInitialHp == 78, "Large A20 HP updated to 72..78.");
                await s.Large.PerformMove(); // PRISM_SPLASH_MOVE
                Assert(s.Player.PlayerCombatState!.DrawPile.Cards.Count(c => c is Slimed) == 1 &&
                       s.Player.PlayerCombatState.DiscardPile.Cards.Count(c => c is Slimed) == 1,
                    "A9+ PRISM_SPLASH_MOVE splits Slimed into 1 Draw + 1 Discard.");
            }

            int expectedMedHp = Math.Max(1, large.MaxHp / ThingsChromaticFissionPower.SplitHpDivisor);
            int expectedSmallHp = Math.Max(1, expectedMedHp / ThingsChromaticFissionPower.SplitHpDivisor);
            int totalEffectiveHp = large.MaxHp + 2 * expectedMedHp + 4 * expectedSmallHp;
            if (players == 4 && ascension == 20)
            {
                Assert(totalEffectiveHp is >= 650 and <= 800,
                    $"4P A20 total effective HP must stay within 650..800 (got {totalEffectiveHp} from L={large.MaxHp}, M={expectedMedHp}, S={expectedSmallHp}).");
            }

            var largeFission = large.GetPower<ThingsChromaticFissionPower>()!;
            Assert(largeFission.Amount == expectedMedHp && largeFission.DisplayAmount == expectedMedHp,
                $"{players}P A{ascension} Large fission matches Large.MaxHp/3 ({expectedMedHp}, got {largeFission.Amount}/{largeFission.DisplayAmount}).");

            // Exact lethal attack -> Amber + Crimson so we also verify A20 OpeningBlock scaling
            await AttackCardHit(MakeOwnedAttack(s.Player), large, large.CurrentHp);
            var meds = s.Room.CombatState.Enemies.Where(c => c.IsAlive).ToList();
            Assert(meds.Count == 2 && meds.All(m => m.MaxHp == expectedMedHp && m.CurrentHp == expectedMedHp),
                $"{players}P A{ascension} Mediums get exact Large.MaxHp/3 ({expectedMedHp}, no double-scaling; got {string.Join(",", meds.Select(m => m.MaxHp))}).");

            decimal blockMult = players <= 2
                ? players
                : players * ProbeRuntimeApi.MultiplayerScaling(s.Encounter, s.Run.CurrentActIndex);
            int baseMedBlock = ascension >= (int)AscensionLevel.ToughEnemies ? 8 : 6;
            int expectedMedBlock = (int)(baseMedBlock * blockMult);
            Creature medAmber = meds.Single(m => m.Monster is ThingsChromaticSlimeMediumAmber);
            Assert(medAmber.Block == expectedMedBlock,
                $"{players}P A{ascension} Medium Amber OpeningBlock == {expectedMedBlock} (got {medAmber.Block}).");
            var medFission = medAmber.GetPower<ThingsChromaticFissionPower>()!;
            Assert(medFission.Amount == expectedSmallHp && medFission.DisplayAmount == expectedSmallHp,
                $"{players}P A{ascension} Medium fission matches Medium.MaxHp/3 ({expectedSmallHp}, got {medFission.Amount}/{medFission.DisplayAmount}).");

            if (players == 1 && ascension == 20)
            {
                Creature medCrimson = meds.Single(m => m.Monster is ThingsChromaticSlimeMediumCrimson);
                await ((MoveState)medCrimson.Monster!.MoveStateMachine!.States["CRYSTAL_SURGE_MOVE"]).PerformMove([s.Player.Creature]);
                Assert(medCrimson.GetPowerAmount<StrengthPower>() == 3, "A9+ Medium Crimson Crystal Surge grants +3 Strength.");
            }

            await CreatureCmd.Damage(Choice, medAmber, medAmber.Block + medAmber.CurrentHp + 10, ValueProp.Unpowered, s.Player.Creature);
            var smalls = s.Room.CombatState.Enemies.Where(c => c.IsAlive && c.Monster is ThingsChromaticSlimeSmallAmber).ToList();
            int baseSmallBlock = ascension >= (int)AscensionLevel.ToughEnemies ? 5 : 3;
            int expectedSmallBlock = (int)(baseSmallBlock * blockMult);
            Assert(smalls.Count == 2 && smalls.All(sm => sm.MaxHp == expectedSmallHp && sm.CurrentHp == expectedSmallHp),
                $"{players}P A{ascension} Smalls get exact Medium.MaxHp/3 ({expectedSmallHp}, no double-scaling).");
            Assert(smalls.All(sm => sm.Block == expectedSmallBlock),
                $"{players}P A{ascension} Small Amber OpeningBlock == {expectedSmallBlock} (got {string.Join(",", smalls.Select(sm => sm.Block))}).");
        }

        // Verify A9+ Azure Slimes (Medium + Small) apply 2 Weak instead of 1 Weak.
        {
            var sAz = await Scenario(players: 1, ascension: 20);
            await CreatureCmd.SetMaxHp(sAz.Player.Creature, 250);
            await CreatureCmd.Heal(sAz.Player.Creature, 250);
            await AttackCardHit(MakeOwnedAttack(sAz.Player), sAz.Large.Creature, sAz.Large.Creature.CurrentHp + 10); // Overkill >= 5 -> Crimson + Azure
            Creature medAzure = sAz.Room.CombatState.Enemies.Single(c => c.IsAlive && c.Monster is ThingsChromaticSlimeMediumAzure);
            await ((MoveState)medAzure.Monster!.MoveStateMachine!.States["TIDE_MIST_MOVE"]).PerformMove([sAz.Player.Creature]);
            Assert(sAz.Player.Creature.GetPowerAmount<WeakPower>() == 2, "A9+ Medium Azure Tide Mist applies 2 Weak.");
            await PowerCmd.Remove(sAz.Player.Creature.GetPower<WeakPower>()!);
            await CreatureCmd.Damage(Choice, medAzure, medAzure.CurrentHp + 10, ValueProp.Unpowered, sAz.Player.Creature);
            Creature smallAzure = sAz.Room.CombatState.Enemies.First(c => c.IsAlive && c.Monster is ThingsChromaticSlimeSmallAzure);
            await ((MoveState)smallAzure.Monster!.MoveStateMachine!.States["ACID_DROP_MOVE"]).PerformMove([sAz.Player.Creature]);
            Assert(sAz.Player.Creature.GetPowerAmount<WeakPower>() == 2, "A9+ Small Azure Acid Drop applies 2 Weak.");
        }

        GD.Print("PASS 1P/2P/4P and A0/A20 exact one-third-MaxHp death-split chain and A9+ Chromatic Slime upgrades.");
    }

    private static async Task VerifyEnemyTurnPoisonDeath()
    {
        var s = await Scenario(players: 1, ascension: 0);
        await CreatureCmd.SetMaxHp(s.Player.Creature, 200);
        await CreatureCmd.Heal(s.Player.Creature, 200);
        Creature large = s.Large.Creature;
        int expectedMedHp = Math.Max(1, large.MaxHp / ThingsChromaticFissionPower.SplitHpDivisor);
        int expectedSmallHp = Math.Max(1, expectedMedHp / ThingsChromaticFissionPower.SplitHpDivisor);

        // Apply lethal Poison to Large, then enter Enemy Turn start
        await PowerCmd.Apply<PoisonPower>(Choice, large, large.CurrentHp + 10, s.Player.Creature, null);
        s.Room.CombatState.CurrentSide = CombatSide.Enemy;
        await Hook.AfterSideTurnStart(s.Room.CombatState, CombatSide.Enemy, [large]);

        Assert(!large.IsAlive, "Poison kills Large at start of Enemy Turn.");
        Assert(!CombatManager.Instance.IsEnding, "Combat does NOT end after Enemy-Turn Poison kills Large.");

        var meds = s.Room.CombatState.Enemies.Where(c => c.IsAlive).ToList();
        Assert(meds.Count == 2, $"Enemy-turn Poison death spawns 2 Mediums (got {meds.Count}).");
        Assert(meds.Single(c => c.SlotName == "med_1").Monster is ThingsChromaticSlimeMediumAzure,
            "Poison kill spawns Azure in med_1.");
        Assert(meds.Single(c => c.SlotName == "med_2").Monster is ThingsChromaticSlimeMediumAmber,
            "Poison kill spawns Amber in med_2.");
        Assert(meds.All(m => m.MaxHp == expectedMedHp && m.CurrentHp == expectedMedHp),
            $"Poison-split Mediums have exact Large.MaxHp/2 ({expectedMedHp}).");
        Assert(meds.All(m => m.Monster!.SpawnedThisTurn),
            "Mediums spawned during Enemy Turn have SpawnedThisTurn == true.");

        // Executing TakeTurn() during the same Enemy Turn must NOT let newborns act!
        int playerHpBefore = s.Player.Creature.CurrentHp;
        foreach (Creature m in meds)
            await m.TakeTurn();
        Assert(s.Player.Creature.CurrentHp == playerHpBefore,
            "Mediums spawned by Enemy-Turn Poison do NOT attack on the same turn they spawned.");

        // Transition to next Player Turn -> OnSideSwitch + PrepareForNextTurn -> valid intents rolled!
        s.Room.CombatState.CurrentSide = CombatSide.Player;
        foreach (Creature m in meds)
        {
            m.OnSideSwitch();
            m.PrepareForNextTurn(s.Players.Select(p => p.Creature));
        }
        Assert(meds.All(m => !m.Monster!.SpawnedThisTurn), "OnSideSwitch clears SpawnedThisTurn.");
        Assert(meds.All(m => m.Monster!.NextMove != null && m.Monster.NextMove.Id != "STUNNED" && !string.IsNullOrEmpty(m.Monster.NextMove.Id) && m.Monster.NextMove.Intents.Any()),
            "Poison-spawned Mediums roll valid non-stunned intents on the next Player Turn (no double-stun).");

        // Now kill one Medium via Enemy-Turn Poison as well
        Creature medAzure = meds.Single(c => c.Monster is ThingsChromaticSlimeMediumAzure);
        await PowerCmd.Apply<PoisonPower>(Choice, medAzure, medAzure.CurrentHp + 10, s.Player.Creature, null);
        s.Room.CombatState.CurrentSide = CombatSide.Enemy;
        await Hook.AfterSideTurnStart(s.Room.CombatState, CombatSide.Enemy, meds);

        Assert(!medAzure.IsAlive, "Poison kills Medium Azure at start of Enemy Turn.");
        var smallAzures = s.Room.CombatState.Enemies.Where(c => c.IsAlive && c.Monster is ThingsChromaticSlimeSmallAzure).ToList();
        Assert(smallAzures.Count == 2 && smallAzures.All(sm => sm.MaxHp == expectedSmallHp && sm.CurrentHp == expectedSmallHp),
            $"Medium Enemy-Turn Poison kill spawns 2x Small Azure at Medium.MaxHp/2 ({expectedSmallHp}).");
        Assert(smallAzures.All(sm => sm.Monster!.SpawnedThisTurn),
            "Smalls spawned by Enemy-Turn Poison have SpawnedThisTurn == true.");

        s.Room.CombatState.CurrentSide = CombatSide.Player;
        foreach (Creature sm in smallAzures)
        {
            sm.OnSideSwitch();
            sm.PrepareForNextTurn(s.Players.Select(p => p.Creature));
        }
        Assert(smallAzures.All(sm => sm.Monster!.NextMove != null && sm.Monster.NextMove.Id != "STUNNED" && sm.Monster.NextMove.Intents.Any()),
            "Poison-spawned Smalls roll valid non-stunned intents on the next Player Turn (no double-stun).");

        GD.Print("PASS Enemy-Turn Poison death splits (Large -> Medium -> Small), SpawnedThisTurn guard, and next-turn intent rollout.");
    }

    private static bool GetIsSplitExecuted(ThingsChromaticFissionPower power) =>
        (bool)typeof(ThingsChromaticFissionPower).GetProperty("IsSplitExecuted", BindingFlags.NonPublic | BindingFlags.Instance)!.GetValue(power)!;

    private static bool GetIsSplitCompleted(ThingsChromaticFissionPower power) =>
        (bool)typeof(ThingsChromaticFissionPower).GetProperty("IsSplitCompleted", BindingFlags.NonPublic | BindingFlags.Instance)!.GetValue(power)!;

    private static void Assert(bool condition, string message)
    {
        if (!condition)
            throw new Exception(message);
        _checks++;
    }

    private sealed record Fixture(RunState Run, CombatRoom Room, List<Player> Players, EncounterModel Encounter)
    {
        public Player Player => Players[0];
        public ThingsChromaticSlimeLarge Large => (ThingsChromaticSlimeLarge)Encounter.MonstersWithSlots
            .First(m => m.Item1 is ThingsChromaticSlimeLarge).Item1;
    }
}
