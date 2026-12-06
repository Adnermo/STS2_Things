using System.Collections;
using System.Reflection;
using System.Runtime.Loader;
using Godot;
using HarmonyLib;
using MegaCrit.Sts2.Core.Combat;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Context;
using MegaCrit.Sts2.Core.Entities.Ascension;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.Entities.Creatures;
using MegaCrit.Sts2.Core.Entities.Powers;
using MegaCrit.Sts2.Core.Entities.Encounters;
using MegaCrit.Sts2.Core.Entities.Players;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.Helpers;
using MegaCrit.Sts2.Core.Hooks;
using MegaCrit.Sts2.Core.Modding;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Models.Cards;
using MegaCrit.Sts2.Core.Models.Characters;
using MegaCrit.Sts2.Core.Models.Monsters;
using MegaCrit.Sts2.Core.Models.Powers;
using MegaCrit.Sts2.Core.Models.Relics;
using MegaCrit.Sts2.Core.MonsterMoves.Intents;
using MegaCrit.Sts2.Core.MonsterMoves.MonsterMoveStateMachine;
using MegaCrit.Sts2.Core.Rooms;
using MegaCrit.Sts2.Core.Runs;
using MegaCrit.Sts2.Core.Saves.Runs;
using MegaCrit.Sts2.Core.TestSupport;
using MegaCrit.Sts2.Core.Unlocks;
using MegaCrit.Sts2.Core.ValueProps;

public partial class GravetideSlugProbeNode : Node
{
    private const string BossTypeName = "STS2_Things.Monsters.ThingsGravetideSlug";
    private const string SlugBaseTypeName = "STS2_Things.Monsters.GravetideSlugBase";
    private const string SlugTypeName = "STS2_Things.Monsters.ThingsGravetideCorpseSlug";
    private const string CorpseTypeName = "STS2_Things.Monsters.ThingsGravetideSlugCorpse";
    private const string DigestionTypeName = "STS2_Things.Powers.ThingsGravetideDigestionPower";
    private const string MinionTypeName = "STS2_Things.Powers.ThingsGravetideMinionPower";
    private const string EncounterTypeName = "STS2_Things.Encounters.ThingsGravetideSlugBossEncounter";

    private static readonly Assembly ImplementationAssembly = typeof(STS2_ThingsInit).Assembly;

    public override async void _Ready()
    {
        try
        {
            TestMode.TurnOnInternal();
            InitializeModelDb();
            VerifyModelCategories();
            VerifyDevourAnimationContract();
            VerifyEncounterContract();
            VerifyFixedSeedReproducibility();
            VerifyCloneAndSerializationContract();
            await VerifyAttendantHpContract();
            await VerifyAttendantPowerContract();
            await VerifyRavenousPowerContract();
            await VerifySummonMoveContract();
            await VerifyGoopCorpseDigestionDeferral();
            await VerifyCorpseNativeHpScaling();
            await VerifyDeathReplacement();
            await VerifyPreventedDeathDoesNotCreateCorpse();
            await VerifyDigestionContract();
            await VerifyFestivePopperOpeningKillDigestion();
            await VerifyBossDeathDoesNotLeaveCorpseCombat();
            await VerifyRegentReflectEnemyTurnKills();
            GD.Print("Gravetide Slug behavior probe: PASS");
            GetTree().Quit(0);
        }
        catch (Exception exception)
        {
            GD.PushError(exception.ToString());
            GetTree().Quit(1);
        }
        finally
        {
            DeactivateSyntheticCombat();
        }
    }

    private static void InitializeModelDb()
    {
        AssemblyLoadContext.Default.Resolving += ResolveRuntimeDependency;
        EnsureRuntimeDependency("System.IO.Hashing");

        Type[] modTypes = ImplementationAssembly.GetTypes();
        Type[] modelTypes = AbstractModelSubtypes.All
            .Concat(modTypes.Where(type =>
                !type.IsAbstract && typeof(AbstractModel).IsAssignableFrom(type)))
            .Distinct()
            .ToArray();
        typeof(ReflectionHelper).GetField(
                "_modTypes", BindingFlags.NonPublic | BindingFlags.Static)!
            .SetValue(null, modTypes);
        RegisterSyntheticMod(ImplementationAssembly);

        PropertyInfo? managerState = typeof(ModManager).GetProperty(
            "State", BindingFlags.Public | BindingFlags.Static);
        if (managerState != null)
        {
            managerState.SetValue(null, Enum.Parse(managerState.PropertyType, "Initialized"));
        }

        Type? assemblyInfo = typeof(ModelDb).Assembly.GetType(
            "MegaCrit.Sts2.Core.Modding.AssemblyInfo");
        assemblyInfo?.GetMethod("Init", BindingFlags.Public | BindingFlags.Static)?
            .Invoke(null, null);
        typeof(ModelDb).GetMethod("ResetForTest", BindingFlags.Public | BindingFlags.Static)?
            .Invoke(null, null);

        MethodInfo init = typeof(ModelDb).GetMethods(BindingFlags.Public | BindingFlags.Static)
            .Single(method => method.Name == "Init");
        init.Invoke(null, init.GetParameters().Length == 0 ? null : [modelTypes]);

        Type serializationCache = typeof(ModelDb).Assembly.GetType(
            "MegaCrit.Sts2.Core.Multiplayer.Serialization.ModelIdSerializationCache",
            throwOnError: true)!;
        serializationCache.GetMethod("Init", BindingFlags.Public | BindingFlags.Static)!
            .Invoke(null, null);
        typeof(ModelDb).GetMethod("InitIds", BindingFlags.Public | BindingFlags.Static)!
            .Invoke(null, null);

        // The normal loader calls STS2_ThingsInit before ModelDb setup. The
        // isolated probe intentionally builds its own model database, so apply
        // the narrowly scoped Ravenous adapter here as well.
        new Harmony("STS2_Things.GravetideSlugProbe").PatchAll(ImplementationAssembly);
    }

    private static void RegisterSyntheticMod(Assembly implementationAssembly)
    {
        Assembly gameAssembly = typeof(ModManager).Assembly;
        Type modType = gameAssembly.GetType(
            "MegaCrit.Sts2.Core.Modding.Mod", throwOnError: true)!;
        Type manifestType = gameAssembly.GetType(
            "MegaCrit.Sts2.Core.Modding.ModManifest", throwOnError: true)!;
        object mod = Activator.CreateInstance(modType)!;
        object manifest = Activator.CreateInstance(manifestType)!;
        manifestType.GetField("id")!.SetValue(manifest, "STS2_Things");
        manifestType.GetField("name")?.SetValue(manifest, "STS2_Things Gravetide Probe");
        manifestType.GetField("affectsGameplay")?.SetValue(manifest, true);
        modType.GetField("path")!.SetValue(mod, "probe://STS2_Things");
        modType.GetField("manifest")!.SetValue(mod, manifest);
        FieldInfo stateField = modType.GetField("state")!;
        stateField.SetValue(mod, Enum.Parse(stateField.FieldType, "Loaded"));

        if (modType.GetField("assemblies")?.GetValue(mod) is IList assemblies)
        {
            assemblies.Add(implementationAssembly);
        }
        else
        {
            modType.GetField("assembly")!.SetValue(mod, implementationAssembly);
        }

        IList mods = (IList)typeof(ModManager)
            .GetField("_mods", BindingFlags.NonPublic | BindingFlags.Static)!
            .GetValue(null)!;
        mods.Clear();
        mods.Add(mod);
    }

    private static void VerifyModelCategories()
    {
        RequireModelType<MonsterModel>(BossTypeName);
        RequireModelType<MonsterModel>(SlugTypeName);
        RequireModelType<MonsterModel>(CorpseTypeName);
        RequireModelType<PowerModel>(DigestionTypeName);
        RequireModelType<PowerModel>(MinionTypeName);
        RequireModelType<EncounterModel>(EncounterTypeName);
        _ = RequireType("STS2_Things.Hooks.GravetideRavenousPowerPatch");
    }

    private static void VerifyDevourAnimationContract()
    {
        Type slugBaseType = RequireType(SlugBaseTypeName);
        Type digestionType = RequireType(DigestionTypeName);

        Assert(ReadConstant<string>(slugBaseType, "DevourStartTrigger") ==
               CorpseSlug.devourStartTrigger,
            "Gravetide Slug does not use the native Corpse Slug devour-start trigger.");
        Assert(ReadConstant<string>(slugBaseType, "DevourEndTrigger") ==
               CorpseSlug.devourEndTrigger,
            "Gravetide Slug does not use the native Corpse Slug devour-end trigger.");
        Assert(ReadConstant<float>(digestionType, "DevourDownDuration") == 0.5f &&
               ReadConstant<float>(digestionType, "DevourUpDuration") == 0.5f,
            "Gravetide digestion no longer matches the native 0.5-second down/up timing.");

        PropertyInfo? isDevouring = slugBaseType.GetProperty(
            "IsDevouring", BindingFlags.Instance | BindingFlags.NonPublic);
        Assert(isDevouring?.PropertyType == typeof(bool) && isDevouring.CanWrite,
            "Gravetide Slug is missing its mutable devour animation state.");
    }

    private static void VerifyEncounterContract()
    {
        EncounterModel canonical = CanonicalEncounter();
        Assert(canonical.RoomType == RoomType.Boss,
            "Gravetide encounter is not a boss room.");

        string[] slots = canonical.Slots.ToArray();
        Assert(slots.Length == 7,
            $"Expected one boss slot plus six slug slots, found {slots.Length} slots.");
        Assert(slots.Distinct(StringComparer.Ordinal).Count() == slots.Length,
            "Gravetide encounter contains duplicate slot names.");

        Type[] possibleTypes = canonical.AllPossibleMonsters
            .Select(monster => monster.GetType())
            .ToArray();
        foreach (string typeName in new[]
                 {
                     BossTypeName, SlugTypeName, CorpseTypeName,
                 })
        {
            Type expectedType = RequireType(typeName);
            Assert(possibleTypes.Contains(expectedType),
                $"AllPossibleMonsters omits {expectedType.Name}.");
        }

        Type bossType = RequireType(BossTypeName);
        Type slugType = RequireType(SlugTypeName);
        string? expectedSignature = null;
        for (int playerCount = 1; playerCount <= 4; playerCount++)
        {
            RunState runState = CreateRun(
                playerCount, "GRAVETIDE_ENCOUNTER_LAYOUT");
            EncounterModel encounter = canonical.ToMutable();
            encounter.GenerateMonstersWithSlots(runState);
            var opening = encounter.MonstersWithSlots.ToArray();

            Assert(opening.Length == 3,
                $"Opening wave contains {opening.Length} monsters instead of one boss and two slugs.");
            Assert(opening.Count(entry => entry.Item1.GetType() == bossType) == 1,
                "Opening wave does not contain exactly one Gravetide Slug.");
            Assert(opening.Count(entry => entry.Item1.GetType() == slugType) == 2,
                "Opening wave does not contain exactly two half-health Corpse Slugs.");
            Assert(opening.All(entry => entry.Item2 != null && slots.Contains(entry.Item2)),
                "Opening wave uses a slot outside EncounterModel.Slots.");
            Assert(opening.Select(entry => entry.Item2).Distinct(StringComparer.Ordinal).Count() == 3,
                "Opening wave places multiple monsters in the same slot.");

            string bossSlot = opening.Single(entry => entry.Item1.GetType() == bossType).Item2!;
            string[] slugSlots = slots.Where(slot => slot != bossSlot).ToArray();
            Assert(slugSlots.Length == 6,
                "The boss slot does not leave exactly six Corpse Slug slots.");
            string[] openingSlugSlots = opening
                .Where(entry => entry.Item1.GetType() == slugType)
                .Select(entry => entry.Item2!)
                .ToArray();
            Assert(openingSlugSlots.SequenceEqual(
                    new[] { slugSlots[0], slugSlots[5] },
                    StringComparer.Ordinal),
                "Opening attendants are not in the intended left/right slots 1 and 6.");

            int[] starterMoves = opening
                .Where(entry => entry.Item1.GetType() == slugType)
                .Select(entry => (int)(entry.Item1.GetType()
                    .GetProperty("StarterMoveIndex")!.GetValue(entry.Item1)
                    ?? throw new InvalidOperationException("StarterMoveIndex was null.")))
                .ToArray();
            Assert(starterMoves.Distinct().Count() == 2 &&
                   starterMoves.All(index => index is >= 0 and <= 2),
                "Opening attendants do not start on two distinct native moves.");

            string signature = string.Join("|", opening.Select(entry =>
                $"{entry.Item1.GetType().Name}:{entry.Item2}:" +
                $"{(entry.Item1.GetType() == slugType ? entry.Item1.GetType().GetProperty("StarterMoveIndex")!.GetValue(entry.Item1) : "boss")}"));
            expectedSignature ??= signature;
            Assert(string.Equals(signature, expectedSignature, StringComparison.Ordinal),
                "Encounter generation changed with player count and would desynchronize peers.");
        }
    }

    private static async Task VerifyAttendantHpContract()
    {
        MonsterModel attendant = CanonicalMonster(SlugTypeName);
        Assert(attendant.MinInitialHp == 7 && attendant.MaxInitialHp == 12,
            $"Gravetide attendant range is {attendant.MinInitialHp}-{attendant.MaxInitialHp}; " +
            "expected 7-12 at every difficulty.");

        for (int playerCount = 1; playerCount <= 4; playerCount++)
        {
            Scenario scenario = CreateScenario(playerCount, $"GRAVETIDE_ATTENDANT_HP_{playerCount}");
            Creature attendantCreature = AddMonster(
                scenario, SlugTypeName, "corpse_slug_slot_1");
            await attendantCreature.AfterAddedToRoom();
            int expectedMin = (int)Creature.ScaleHpForMultiplayer(
                7m,
                scenario.Room.CombatState.Encounter,
                playerCount,
                scenario.RunState.CurrentActIndex);
            int expectedMax = (int)Creature.ScaleHpForMultiplayer(
                12m,
                scenario.Room.CombatState.Encounter,
                playerCount,
                scenario.RunState.CurrentActIndex);
            Assert(attendantCreature.CurrentHp >= expectedMin &&
                   attendantCreature.CurrentHp <= expectedMax &&
                   attendantCreature.MaxHp == attendantCreature.CurrentHp,
                $"{playerCount}-player Gravetide attendant spawned at " +
                $"{attendantCreature.CurrentHp}/{attendantCreature.MaxHp}; expected " +
                $"the scaled 7-12 range {expectedMin}-{expectedMax}.");
        }
    }

    private static void VerifyFixedSeedReproducibility()
    {
        Type slugType = RequireType(SlugTypeName);
        string? expectedSignature = null;
        for (int playerCount = 1; playerCount <= 4; playerCount++)
        {
            for (int replay = 0; replay < 8; replay++)
            {
                RunState runState = CreateRun(
                    playerCount, "GRAVETIDE_FIXED_SEED_REPLAY");
                EncounterModel encounter = CanonicalEncounter().ToMutable();
                encounter.GenerateMonstersWithSlots(runState);
                string signature = string.Join("|", encounter.MonstersWithSlots.Select(entry =>
                {
                    object move = entry.Item1.GetType() == slugType
                        ? entry.Item1.GetType().GetProperty("StarterMoveIndex")!
                            .GetValue(entry.Item1)
                            ?? throw new InvalidOperationException(
                                "StarterMoveIndex was null during replay verification.")
                        : "boss";
                    return $"{entry.Item1.Id.Entry}:{entry.Item2}:{move}";
                }));
                expectedSignature ??= signature;
                Assert(string.Equals(signature, expectedSignature, StringComparison.Ordinal),
                    $"Fixed-seed opening drifted for {playerCount} players replay {replay}: " +
                    $"{signature} != {expectedSignature}.");
            }
        }
    }

    private static void VerifyCloneAndSerializationContract()
    {
        Type slugBaseType = RequireType(SlugBaseTypeName);
        Type slugType = RequireType(SlugTypeName);
        Type corpseType = RequireType(CorpseTypeName);
        var source = (MonsterModel)CanonicalMonster(SlugTypeName).ToMutable();
        PropertyInfo starterMove = slugType.GetProperty("StarterMoveIndex")
            ?? throw new MissingMemberException(slugType.FullName, "StarterMoveIndex");
        PropertyInfo isDevouring = slugBaseType.GetProperty(
                "IsDevouring", BindingFlags.Instance | BindingFlags.NonPublic)
            ?? throw new MissingMemberException(slugBaseType.FullName, "IsDevouring");
        starterMove.SetValue(source, 2);
        isDevouring.SetValue(source, true);

        var clone = (MonsterModel)source.MutableClone();
        Assert(!ReferenceEquals(source, clone),
            "Mutable Gravetide attendant clone reused the source instance.");
        Assert((int)(starterMove.GetValue(clone) ?? -1) == 2 &&
               (bool)(isDevouring.GetValue(clone) ?? false),
            "Mutable Gravetide attendant clone lost its deterministic move or visual state.");
        starterMove.SetValue(source, 1);
        isDevouring.SetValue(source, false);
        Assert((int)(starterMove.GetValue(clone) ?? -1) == 2 &&
               (bool)(isDevouring.GetValue(clone) ?? false),
            "Mutable Gravetide attendant clone aliases source state.");

        PropertyInfo digestionDelay = corpseType.GetProperty(
                "DelayDigestionUntilNextEnemyTurn")
            ?? throw new MissingMemberException(
                corpseType.FullName, "DelayDigestionUntilNextEnemyTurn");
        Assert(digestionDelay.PropertyType == typeof(bool),
            "Gravetide Goop corpse deferral is not a bool state.");
        var delayedCorpse = (MonsterModel)CanonicalMonster(CorpseTypeName).ToMutable();
        digestionDelay.SetValue(delayedCorpse, true);
        var delayedCorpseClone = (MonsterModel)delayedCorpse.MutableClone();
        Assert((bool)(digestionDelay.GetValue(delayedCorpseClone) ?? false),
            "Mutable Gravetide corpse clone lost its digestion deferral state.");

        Type serializationCache = typeof(ModelDb).Assembly.GetType(
            "MegaCrit.Sts2.Core.Multiplayer.Serialization.ModelIdSerializationCache",
            throwOnError: true)!;
        uint hash = (uint)(serializationCache.GetProperty(
                "Hash", BindingFlags.Public | BindingFlags.Static)!
            .GetValue(null)
            ?? 0u);
        Assert(hash != 0u, "Model ID serialization cache did not produce a gameplay hash.");
        string dump = (string)(serializationCache.GetMethod(
                "Dump", BindingFlags.Public | BindingFlags.Static)!
            .Invoke(null, null)
            ?? string.Empty);
        foreach (string typeName in new[]
                 {
                     BossTypeName, SlugTypeName, CorpseTypeName,
                     DigestionTypeName, MinionTypeName, EncounterTypeName,
                 })
        {
            AbstractModel model = CanonicalModel(RequireType(typeName));
            Assert(dump.IndexOf(model.Id.Entry, StringComparison.Ordinal) >= 0,
                $"Model ID cache omits Gravetide entry {model.Id.Entry}.");
        }
    }

    private static async Task VerifyAttendantPowerContract()
    {
        Scenario scenario = CreateScenario(1, "GRAVETIDE_ATTENDANT_POWER");
        Creature slug = AddMonster(scenario, SlugTypeName, "corpse_slug_slot_1");
        await slug.AfterAddedToRoom();
        RavenousPower ravenous = slug.Powers.OfType<RavenousPower>().SingleOrDefault()
            ?? throw new InvalidOperationException(
                "A half-health Gravetide Corpse Slug did not receive native Ravenous.");
        int expectedRavenousStrength = AscensionHelper.GetValueIfAscension(
            AscensionLevel.DeadlyEnemies, 5, 4);
        Assert(ravenous.Amount == expectedRavenousStrength,
            $"Gravetide Ravenous has {ravenous.Amount} Strength; " +
            $"expected native {expectedRavenousStrength}.");
        Assert(slug.IsSecondaryEnemy,
            "A Gravetide Corpse Slug is not marked as a secondary attendant.");
        PowerModel marker = slug.Powers.SingleOrDefault(
                power => power.GetType() == RequireType(MinionTypeName))
            ?? throw new InvalidOperationException(
                "A Gravetide Corpse Slug did not receive its minion marker.");
        Assert(!marker.ShouldPowerBeRemovedAfterOwnerDeath(),
            "The Gravetide minion marker is removed during native death cleanup.");
        Assert(!marker.ShouldOwnerDeathTriggerFatal(),
            "The Gravetide minion marker allows Fatal rewards.");
    }

    private static async Task VerifyRavenousPowerContract()
    {
        Scenario scenario = CreateScenario(1, "GRAVETIDE_RAVENOUS");
        Creature boss = AddMonster(scenario, BossTypeName, "gravetide_boss");
        Creature survivor = AddMonster(scenario, SlugTypeName, "corpse_slug_slot_1");
        Creature victim = AddMonster(scenario, SlugTypeName, "corpse_slug_slot_6");

        ActivateSyntheticCombat(scenario.Room.CombatState);
        try
        {
            await boss.AfterAddedToRoom();
            await survivor.AfterAddedToRoom();
            await victim.AfterAddedToRoom();
            RavenousPower ravenous = survivor.Powers.OfType<RavenousPower>().Single();
            int strengthBefore = GetStrength(survivor);

            await CreatureCmd.Kill(victim);

            Assert(GetStrength(survivor) == strengthBefore + ravenous.Amount,
                "Native Ravenous did not grant its full Strength amount to a Gravetide attendant.");
            Assert(survivor.IsStunned,
                "Native Ravenous did not retain its stunned recovery turn on a Gravetide attendant.");
            Assert(GetIsDevouring(survivor),
                "Native Ravenous did not enter the Gravetide devour animation state.");
        }
        finally
        {
            DeactivateSyntheticCombat();
        }
    }

    private static async Task VerifySummonMoveContract()
    {
        Type slugType = RequireType(SlugTypeName);
        Type corpseType = RequireType(CorpseTypeName);
        for (int playerCount = 1; playerCount <= 4; playerCount++)
        {
            Scenario scenario = CreateScenario(
                playerCount, $"GRAVETIDE_SUMMON_{playerCount}");
            string[] slugSlots = Enumerable.Range(0, 6)
                .Select(STS2_Things.Encounters.ThingsGravetideSlugBossEncounter.GetCorpseSlugSlotName)
                .ToArray();
            Creature boss = AddMonster(scenario, BossTypeName, "gravetide_boss");
            Creature openingLeft = AddMonster(scenario, SlugTypeName, slugSlots[0]);
            Creature openingRight = AddMonster(scenario, SlugTypeName, slugSlots[5]);

            ActivateSyntheticCombat(scenario.Room.CombatState);
            try
            {
                await boss.AfterAddedToRoom();
                await openingLeft.AfterAddedToRoom();
                await openingRight.AfterAddedToRoom();

                Assert(RollBossMove(boss).Id == "WHIP_SLAP_MOVE",
                    "Gravetide boss no longer starts with Whip Slap.");
                MarkBossMovePerformed(boss);
                Assert(RollBossMove(boss).Id == "GLOMP_MOVE",
                    "Gravetide boss did not advance from Whip Slap to Glomp.");
                MarkBossMovePerformed(boss);
                MoveState goop = RollBossMove(boss);
                Assert(goop.Id == "GOOP_MOVE",
                    "Gravetide boss did not advance from Glomp to Goop.");
                Assert(goop.Intents.OfType<DebuffIntent>().Any() && goop.Intents.OfType<SummonIntent>().Any(),
                    "Gravetide Goop must expose both DebuffIntent and SummonIntent since it creates a corpse.");
                await goop.PerformMove(scenario.Room.CombatState.PlayerCreatures);
                MarkBossMovePerformed(boss);

                Assert(scenario.Room.CombatState.PlayerCreatures.All(player =>
                        player.Powers.OfType<FrailPower>().Any(power => power.Amount == 2)),
                    "Gravetide Goop no longer applies its native Frail effect.");
                Creature[] goopCorpses = scenario.Room.CombatState.Enemies
                    .Where(creature => creature.Monster?.GetType() == corpseType)
                    .OrderBy(creature => creature.SlotName ?? string.Empty, StringComparer.Ordinal)
                    .ToArray();
                Assert(goopCorpses.Length == 1 && goopCorpses[0].SlotName == slugSlots[1],
                    "Gravetide Goop did not create one corpse in the first vacant slug slot.");

                var summon = RollBossMove(boss);
                Assert(summon.Id == "SUMMON_CORPSE_SLUGS_MOVE",
                    "Gravetide boss did not expose its two-slug summon move while slots were vacant.");
                await summon.PerformMove(scenario.Room.CombatState.PlayerCreatures);
                MarkBossMovePerformed(boss);

                Creature[] summoned = scenario.Room.CombatState.Enemies
                    .Where(creature => creature.Monster?.GetType() == slugType)
                    .Where(creature => creature != openingLeft && creature != openingRight)
                    .OrderBy(creature => creature.SlotName ?? string.Empty, StringComparer.Ordinal)
                    .ToArray();
                Assert(summoned.Length == 2,
                    $"{playerCount}-player summon created {summoned.Length} slugs instead of two.");
                Assert(summoned.Select(creature => creature.SlotName ?? string.Empty).SequenceEqual(
                        new[] { slugSlots[2], slugSlots[3] }, StringComparer.Ordinal),
                    "Gravetide summon did not fill the first two vacant slots deterministically.");
                Assert(summoned.All(creature => creature.Powers.OfType<RavenousPower>().Any()),
                    "A summoned Gravetide Corpse Slug did not restore native Ravenous.");

                Creature[] growingSlugs = scenario.Room.CombatState.Enemies
                    .Where(creature => creature.IsAlive && creature.Monster?.GetType() == slugType)
                    .OrderBy(creature => creature.SlotName ?? string.Empty, StringComparer.Ordinal)
                    .ToArray();
                int bossStrengthBeforeGrowth = GetStrength(boss);
                int[] slugStrengthBeforeGrowth = growingSlugs
                    .Select(GetStrength)
                    .ToArray();
                decimal expectedGrowthBlock = boss.Block + Hook.ModifyBlock(
                    scenario.Room.CombatState, boss, 10m, ValueProp.Move, null, null, out _);

                MoveState growth = RollBossMove(boss);
                Assert(growth.Id == "GROW_MOVE",
                    "Gravetide boss did not follow a successful summon with Growth.");
                await growth.PerformMove(scenario.Room.CombatState.PlayerCreatures);
                MarkBossMovePerformed(boss);

                Assert(GetStrength(boss) == bossStrengthBeforeGrowth + 1,
                    "Gravetide Growth did not grant the boss one Strength.");
                Assert(boss.Block == expectedGrowthBlock,
                    $"Gravetide Growth left the boss at {boss.Block} Block; " +
                    $"expected its multiplayer-scaled 10-point move block ({expectedGrowthBlock}).");
                for (int index = 0; index < growingSlugs.Length; index++)
                {
                    Assert(GetStrength(growingSlugs[index]) == slugStrengthBeforeGrowth[index] + 1,
                        "Gravetide Growth did not grant every living Corpse Slug one Strength.");
                }

                foreach (string slot in slugSlots)
                {
                    if (!scenario.Room.CombatState.Enemies.Any(creature =>
                            string.Equals(creature.SlotName, slot, StringComparison.Ordinal)))
                    {
                        _ = AddMonster(scenario, SlugTypeName, slot);
                    }
                }
                Assert(scenario.Room.CombatState.Enemies.Count(creature =>
                        creature.SlotName is { } slot &&
                        slugSlots.Contains(slot, StringComparer.Ordinal)) == 6,
                    "The summon-full test did not occupy all six dedicated slug slots.");

                Assert(RollBossMove(boss).Id == "WHIP_SLAP_MOVE",
                    "Gravetide boss did not resume Whip Slap after Growth.");
                MarkBossMovePerformed(boss);
                Assert(RollBossMove(boss).Id == "GLOMP_MOVE",
                    "Gravetide boss did not preserve its normal cycle after Growth.");
                MarkBossMovePerformed(boss);
                MoveState fullGoop = RollBossMove(boss);
                Assert(fullGoop.Id == "GOOP_MOVE",
                    "Gravetide boss did not preserve Goop before its next summon branch.");
                int bossStrengthBeforeFullBranch = GetStrength(boss);
                decimal bossBlockBeforeFullBranch = boss.Block;
                await fullGoop.PerformMove(scenario.Room.CombatState.PlayerCreatures);
                MarkBossMovePerformed(boss);
                Assert(RollBossMove(boss).Id == "WHIP_SLAP_MOVE",
                    "Gravetide boss exposed an empty summon turn with all slug slots occupied.");
                Assert(GetStrength(boss) == bossStrengthBeforeFullBranch &&
                       boss.Block == bossBlockBeforeFullBranch,
                    "A full slug board still triggered Gravetide Growth without a summon.");
            }
            finally
            {
                DeactivateSyntheticCombat();
            }
        }
    }

    private static MoveState RollBossMove(Creature boss)
    {
        MonsterModel monster = boss.Monster
            ?? throw new InvalidOperationException("Gravetide boss creature has no monster model.");
        monster.RollMove(boss.CombatState?.PlayerCreatures
            ?? throw new InvalidOperationException("Gravetide boss has no combat state."));
        return monster.NextMove;
    }

    private static void MarkBossMovePerformed(Creature boss)
    {
        MonsterModel monster = boss.Monster
            ?? throw new InvalidOperationException("Gravetide boss creature has no monster model.");
        (monster.MoveStateMachine
            ?? throw new InvalidOperationException("Gravetide boss has no move state machine."))
            .OnMovePerformed(monster.NextMove);
    }

    private static bool GetIsDevouring(Creature creature)
    {
        Type slugBaseType = RequireType(SlugBaseTypeName);
        PropertyInfo state = slugBaseType.GetProperty(
                "IsDevouring", BindingFlags.Instance | BindingFlags.NonPublic)
            ?? throw new MissingMemberException(slugBaseType.FullName, "IsDevouring");
        return (bool)(state.GetValue(creature.Monster)
            ?? throw new InvalidOperationException("Gravetide devour state was null."));
    }

    private static async Task VerifyGoopCorpseDigestionDeferral()
    {
        Type corpseType = RequireType(CorpseTypeName);
        for (int playerCount = 1; playerCount <= 4; playerCount++)
        {
            Scenario scenario = CreateScenario(
                playerCount, $"GRAVETIDE_GOOP_DEFERRAL_{playerCount}");
            Creature boss = AddMonster(scenario, BossTypeName, "gravetide_boss");

            ActivateSyntheticCombat(scenario.Room.CombatState);
            try
            {
                await boss.AfterAddedToRoom();

                Assert(RollBossMove(boss).Id == "WHIP_SLAP_MOVE",
                    "Gravetide boss no longer starts with Whip Slap.");
                MarkBossMovePerformed(boss);
                Assert(RollBossMove(boss).Id == "GLOMP_MOVE",
                    "Gravetide boss did not advance from Whip Slap to Glomp.");
                MarkBossMovePerformed(boss);
                MoveState goop = RollBossMove(boss);
                Assert(goop.Id == "GOOP_MOVE",
                    "Gravetide boss did not expose Goop before corpse deferral verification.");
                await goop.PerformMove(scenario.Room.CombatState.PlayerCreatures);
                MarkBossMovePerformed(boss);

                Creature freshCorpse = scenario.Room.CombatState.Enemies
                    .Single(creature => creature.Monster?.GetType() == corpseType);
                Assert(GetCorpseDigestionDelay(freshCorpse),
                    "A corpse created by Gravetide Goop was not marked for one-turn deferral.");
                int strengthBefore = GetStrength(boss);

                await DispatchAfterSideTurnEndHook(
                    scenario.Room.CombatState,
                    CombatSide.Enemy,
                    scenario.Room.CombatState.Enemies.ToArray());
                Assert(scenario.Room.CombatState.ContainsCreature(freshCorpse),
                    "Gravetide consumed its Goop corpse during the same enemy turn.");
                Assert(!GetCorpseDigestionDelay(freshCorpse),
                    "The Goop corpse did not become eligible after its spawning enemy turn.");
                Assert(GetStrength(boss) == strengthBefore,
                    "Same-turn Goop corpse digestion still granted Strength.");

                await DispatchAfterSideTurnEndHook(
                    scenario.Room.CombatState,
                    CombatSide.Enemy,
                    scenario.Room.CombatState.Enemies.ToArray());
                Assert(!scenario.Room.CombatState.ContainsCreature(freshCorpse),
                    "Gravetide did not consume its Goop corpse on the following enemy turn.");
                Assert(GetStrength(boss) == strengthBefore + 1,
                    "Following-turn Goop corpse digestion did not grant Strength.");
            }
            finally
            {
                DeactivateSyntheticCombat();
            }
        }
    }

    private static bool GetCorpseDigestionDelay(Creature corpse)
    {
        Type corpseType = RequireType(CorpseTypeName);
        PropertyInfo property = corpseType.GetProperty(
                "DelayDigestionUntilNextEnemyTurn")
            ?? throw new MissingMemberException(
                corpseType.FullName, "DelayDigestionUntilNextEnemyTurn");
        return (bool)(property.GetValue(corpse.Monster)
            ?? throw new InvalidOperationException(
                "Gravetide corpse digestion deferral state was null."));
    }

    private static async Task VerifyCorpseNativeHpScaling()
    {
        for (int playerCount = 1; playerCount <= 4; playerCount++)
        {
            Scenario scenario = CreateScenario(
                playerCount, $"GRAVETIDE_CORPSE_HP_{playerCount}");
            Creature corpse = AddMonster(scenario, CorpseTypeName, "corpse_hp_slot");
            await corpse.AfterAddedToRoom();
            int expectedHp = (int)Creature.ScaleHpForMultiplayer(
                6m,
                scenario.Room.CombatState.Encounter,
                playerCount,
                scenario.RunState.CurrentActIndex);
            Assert(corpse.MaxHp == expectedHp && corpse.CurrentHp == expectedHp,
                $"{playerCount}-player corpse HP is {corpse.CurrentHp}/{corpse.MaxHp}; " +
                $"expected native monster scaling {expectedHp}/{expectedHp}.");
        }
    }

    private static async Task VerifyDeathReplacement()
    {
        for (int playerCount = 1; playerCount <= 4; playerCount++)
        {
            Scenario scenario = CreateScenario(
                playerCount, $"GRAVETIDE_DEATH_REPLACEMENT_{playerCount}");
            Creature boss = AddMonster(scenario, BossTypeName, "gravetide_boss");
            Creature slug = AddMonster(scenario, SlugTypeName, "corpse_slug_slot_4");

            ActivateSyntheticCombat(scenario.Room.CombatState);
            try
            {
                await boss.AfterAddedToRoom();
                await slug.AfterAddedToRoom();
                await CreatureCmd.Kill(slug);

                Creature[] replacements = scenario.Room.CombatState.Enemies
                    .Where(creature => creature.Monster?.GetType() == RequireType(CorpseTypeName))
                    .ToArray();
                Assert(replacements.Length == 1,
                    $"A dead Gravetide Corpse Slug produced {replacements.Length} corpses.");
                Assert(replacements[0].SlotName == slug.SlotName,
                    "The spawned corpse did not preserve the dead slug's slot.");
                int expectedHp = (int)Creature.ScaleHpForMultiplayer(
                    6m,
                    scenario.Room.CombatState.Encounter,
                    playerCount,
                    scenario.RunState.CurrentActIndex);
                Assert(replacements[0].CurrentHp == expectedHp &&
                       replacements[0].MaxHp == expectedHp,
                    $"{playerCount}-player death replacement was " +
                    $"{replacements[0].CurrentHp}/{replacements[0].MaxHp}; " +
                    $"expected native scaling {expectedHp}/{expectedHp}.");
                Assert(!scenario.Room.CombatState.ContainsCreature(slug) && slug.IsDead,
                    "CreatureCmd.Kill did not complete the attendant's native death/removal path.");
                Assert(slug.Powers.Any(power =>
                        power.GetType() == RequireType(MinionTypeName)),
                    "Native death cleanup removed the attendant's minion marker.");
                Assert(scenario.Room.CombatState.EscapedCreatures.Count == 0,
                    "Killing an attendant or creating its corpse was recorded as an escape.");
            }
            finally
            {
                DeactivateSyntheticCombat();
            }
        }
    }

    private static async Task VerifyPreventedDeathDoesNotCreateCorpse()
    {
        Scenario scenario = CreateScenario(1, "GRAVETIDE_PREVENTED_DEATH");
        _ = AddMonster(scenario, BossTypeName, "gravetide_boss");
        Creature slug = AddMonster(scenario, SlugTypeName, "corpse_slug_slot_2");

        ActivateSyntheticCombat(scenario.Room.CombatState);
        try
        {
            await ProbeRuntimeApi.AfterDeath(slug.Monster!,
                new BlockingPlayerChoiceContext(), slug,
                wasRemovalPrevented: true, deathAnimLength: 0f);
            Assert(scenario.Room.CombatState.Enemies.All(creature =>
                    creature.Monster?.GetType() != RequireType(CorpseTypeName)),
                "A prevented attendant death created a corpse.");
        }
        finally
        {
            DeactivateSyntheticCombat();
        }
    }

    private static async Task VerifyDigestionContract()
    {
        for (int playerCount = 1; playerCount <= 4; playerCount++)
        {
            Scenario scenario = CreateScenario(
                playerCount, $"GRAVETIDE_DIGESTION_{playerCount}");
            Creature boss = AddMonster(scenario, BossTypeName, "gravetide_boss");
            Creature corpseA = AddMonster(scenario, CorpseTypeName, "corpse_slug_slot_1");
            Creature corpseB = AddMonster(scenario, CorpseTypeName, "corpse_slug_slot_5");
            Creature livingSlug = AddMonster(scenario, SlugTypeName, "corpse_slug_slot_3");

            ActivateSyntheticCombat(scenario.Room.CombatState);
            try
            {
                await boss.AfterAddedToRoom();
                await corpseA.AfterAddedToRoom();
                await corpseB.AfterAddedToRoom();
                await livingSlug.AfterAddedToRoom();
                PowerModel digestion = boss.Powers.SingleOrDefault(
                        power => power.GetType() == RequireType(DigestionTypeName))
                    ?? throw new InvalidOperationException(
                        "Gravetide Slug did not begin combat with Digestion.");

                int expectedHeal = (int)Math.Ceiling(boss.MaxHp * 0.05m);
                Assert(digestion.StackType == PowerStackType.None,
                    "Digestion exposes an amount label instead of a stackless icon.");
                Assert(digestion.Amount == expectedHeal,
                    $"{playerCount}-player Digestion stores {digestion.Amount}; " +
                    $"expected the scaled boss's 5% heal amount {expectedHeal}.");
                int damagedHp = Math.Max(1, boss.MaxHp - expectedHeal - 5);
                boss.SetCurrentHpInternal(damagedHp);

                var choiceContext = new BlockingPlayerChoiceContext();
                await digestion.AfterSideTurnEnd(
                    choiceContext, CombatSide.Player, scenario.Room.CombatState.Allies);
                Assert(boss.CurrentHp == damagedHp,
                    "Digestion healed at the end of the player side turn.");
                Assert(scenario.Room.CombatState.ContainsCreature(corpseA) &&
                       scenario.Room.CombatState.ContainsCreature(corpseB),
                    "Digestion cleared corpses before the enemy side turn ended.");

                await DispatchAfterSideTurnEndHook(
                    scenario.Room.CombatState,
                    CombatSide.Enemy,
                    scenario.Room.CombatState.Enemies.ToArray());
                Assert(!scenario.Room.CombatState.ContainsCreature(corpseA) &&
                       !scenario.Room.CombatState.ContainsCreature(corpseB),
                    "One Digestion trigger did not clear every corpse.");
                Assert(scenario.Room.CombatState.ContainsCreature(livingSlug),
                    "Digestion removed a living Corpse Slug instead of only corpses.");
                Assert(boss.CurrentHp == damagedHp + expectedHeal,
                    $"Digestion healed {boss.CurrentHp - damagedHp}; expected exactly {expectedHeal}.");
                Assert(GetStrength(boss) == 1,
                    $"Digestion granted {GetStrength(boss)} Strength; expected exactly 1.");
                Assert(scenario.Room.CombatState.EscapedCreatures.Count == 0,
                    "Consumed corpses were recorded as escaped enemies and would reduce rewards.");

                int hpAfterFirstTrigger = boss.CurrentHp;
                await DispatchAfterSideTurnEndHook(
                    scenario.Room.CombatState,
                    CombatSide.Enemy,
                    scenario.Room.CombatState.Enemies.ToArray());
                Assert(boss.CurrentHp == hpAfterFirstTrigger && GetStrength(boss) == 1,
                    "Digestion triggered again with no corpse present.");
            }
            finally
            {
                DeactivateSyntheticCombat();
            }
        }
    }

    private static async Task VerifyFestivePopperOpeningKillDigestion()
    {
        Scenario scenario = CreateScenario(1, "GRAVETIDE_FESTIVE_POPPER_T1");
        Player player = scenario.RunState.Players[0];
        player.AddRelicInternal(
            ModelDb.Relic<MegaCrit.Sts2.Core.Models.Relics.FestivePopper>().ToMutable());

        Creature boss = AddMonster(scenario, BossTypeName, "gravetide_boss");
        Creature slugLeft = AddMonster(scenario, SlugTypeName, "corpse_slug_slot_1");
        Creature slugRight = AddMonster(scenario, SlugTypeName, "corpse_slug_slot_6");

        ActivateSyntheticCombat(scenario.Room.CombatState);
        try
        {
            await boss.AfterAddedToRoom();
            await slugLeft.AfterAddedToRoom();
            await slugRight.AfterAddedToRoom();

            // Simulate the player-reported opening: Festive Popper (9 unpowered AoE damage on Turn 1)
            // kills a low-HP opening attendant (8 HP) while the other attendant (12 HP) survives.
            slugLeft.SetMaxHpInternal(8);
            slugLeft.SetCurrentHpInternal(8);
            slugRight.SetMaxHpInternal(12);
            slugRight.SetCurrentHpInternal(12);
            int bossHpBefore = Math.Max(1, boss.MaxHp - 25);
            boss.SetCurrentHpInternal(bossHpBefore);

            await Hook.AfterPlayerTurnStart(
                scenario.Room.CombatState,
                new BlockingPlayerChoiceContext(),
                player);

            Assert(slugLeft.IsDead && !scenario.Room.CombatState.ContainsCreature(slugLeft),
                "Festive Popper Turn 1 damage did not kill the 8 HP Gravetide attendant.");
            Assert(slugRight.IsAlive && slugRight.CurrentHp == 3,
                $"Surviving attendant ended at {slugRight.CurrentHp} HP after Festive Popper; expected 3.");

            Creature[] spawnedCorpses = scenario.Room.CombatState.Enemies
                .Where(creature => creature.Monster?.GetType() == RequireType(CorpseTypeName))
                .ToArray();
            Assert(spawnedCorpses.Length == 1 && spawnedCorpses[0].SlotName == "corpse_slug_slot_1",
                $"Festive Popper opening kill spawned {spawnedCorpses.Length} corpses instead of 1 in corpse_slug_slot_1.");
            Creature corpse = spawnedCorpses[0];

            int expectedHeal = (int)Math.Ceiling(boss.MaxHp * 0.05m);
            int bossHpAfterPopper = boss.CurrentHp;

            // Enemy Turn 1 end: Gravetide Digestion must consume the corpse cleanly and exit devour_loop
            // without throwing (regression guard for v0.114.0 RemoveCreatureWithoutDeathOrEscape).
            await DispatchAfterSideTurnEndHook(
                scenario.Room.CombatState,
                CombatSide.Enemy,
                scenario.Room.CombatState.Enemies.ToArray());

            Assert(!scenario.Room.CombatState.ContainsCreature(corpse),
                "Gravetide Digestion did not remove the Festive Popper corpse at enemy turn end.");
            Assert(!GetIsDevouring(boss),
                "Gravetide boss remained stuck in devour_loop after consuming the Festive Popper corpse.");
            Assert(GetStrength(boss) == 1,
                $"Gravetide boss has {GetStrength(boss)} Strength after consuming the Festive Popper corpse; expected 1.");
            Assert(boss.CurrentHp == Math.Min(boss.MaxHp, bossHpAfterPopper + expectedHeal),
                $"Gravetide boss HP is {boss.CurrentHp} after Festive Popper corpse digestion; expected {Math.Min(boss.MaxHp, bossHpAfterPopper + expectedHeal)}.");
            Assert(scenario.Room.CombatState.EscapedCreatures.Count == 0,
                "Festive Popper corpse consumption recorded an escaped enemy.");
        }
        finally
        {
            DeactivateSyntheticCombat();
        }
    }

    private static async Task VerifyBossDeathDoesNotLeaveCorpseCombat()
    {
        for (int playerCount = 1; playerCount <= 4; playerCount++)
        {
            Scenario scenario = CreateScenario(
                playerCount, $"GRAVETIDE_BOSS_DEATH_{playerCount}");
            Creature boss = AddMonster(scenario, BossTypeName, "gravetide_boss");
            Creature slugA = AddMonster(scenario, SlugTypeName, "corpse_slug_slot_1");
            Creature slugB = AddMonster(scenario, SlugTypeName, "corpse_slug_slot_3");
            Creature corpseA = AddMonster(scenario, CorpseTypeName, "corpse_slug_slot_4");
            Creature corpseB = AddMonster(scenario, CorpseTypeName, "corpse_slug_slot_6");

            ActivateSyntheticCombat(scenario.Room.CombatState);
            try
            {
                await boss.AfterAddedToRoom();
                foreach (Creature minion in new[] { slugA, slugB, corpseA, corpseB })
                    await minion.AfterAddedToRoom();

                Assert(new[] { slugA, slugB, corpseA, corpseB }
                        .All(creature => creature.IsSecondaryEnemy),
                    "A Gravetide attendant or corpse is primary and would prolong combat.");
                await CreatureCmd.Kill(boss);

                Assert(boss.IsDead,
                    "CreatureCmd.Kill did not kill the Gravetide boss.");
                Assert(scenario.Room.CombatState.Enemies.Count == 0,
                    "Native boss-death cleanup left an attendant or corpse in combat.");
                Assert(new[] { slugA, slugB, corpseA, corpseB }
                        .All(creature => creature.IsDead && creature.CombatState == null),
                    "Native primary/secondary cleanup did not kill and detach every minion.");
                Assert(!scenario.Room.CombatState.Enemies.Any(creature =>
                        creature.Monster?.GetType() == RequireType(CorpseTypeName)),
                    "An attendant created a new corpse while the boss-death chain was running.");
                Assert(CombatManager.Instance.IsEnding,
                    "Combat is not in the native ending state after boss and minion cleanup.");
                Assert(!Hook.ShouldStopCombatFromEnding(scenario.Room.CombatState),
                    "A corpse or Digestion hook still votes to stop combat from ending after boss death.");
                Assert(scenario.Room.CombatState.EscapedCreatures.Count == 0,
                    "Boss-death cleanup recorded a minion as escaped.");

                scenario.Room.OnCombatEnded();
                Assert(Math.Abs(scenario.Room.GoldProportion - 1f) < 0.0001f,
                    $"Boss-death cleanup reduced gold proportion to {scenario.Room.GoldProportion}.");
                Assert(scenario.Room.Encounter.ShouldGiveRewards &&
                       scenario.Room.Encounter.MinGoldReward == 100 &&
                       scenario.Room.Encounter.MaxGoldReward == 100,
                    "The encounter no longer follows the normal boss reward contract.");
                Assert(scenario.Room.ExtraRewards.Count == 0,
                    "Minion cleanup injected duplicate encounter rewards.");
            }
            finally
            {
                DeactivateSyntheticCombat();
            }
        }
    }

    private static async Task VerifyRegentReflectEnemyTurnKills()
    {
        await VerifyReflectCase1_WhipSlapHit1KillWithPendingSibling();
        await VerifyReflectCase2_WhipSlapHit2KillWithAlreadyActedSibling();
        await VerifyReflectCase3_GlompKillAfterBossSummonsFreshSlugsSameTurn();
        await VerifyReflectCase4_GlompKillSameTurnAsBossGoopDelayedCorpse();
        await VerifyReflectCase5_LastSmallSlugDiesToReflect();
        await VerifyReflectCase6_TwoPlayerBothReflectKill();
        await VerifyReflectCase7_ReflectKillWithGremlinHorn();
        await VerifyReflectCase8_BossDiesToReflectWithLivingSlugs();
        await VerifyReflectCase9_SiblingAlreadyStunnedWhenOtherDiesToReflect();
        GD.Print("Gravetide Slug Regent Reflect regression: 9/9 PASS");
    }

    private static async Task VerifyReflectCase1_WhipSlapHit1KillWithPendingSibling()
    {
        (RunState run, CombatState state, Creature boss, Creature s1, Creature s2) =
            await SetupReflectFight(1, "REFLECT_C1", s1Starter: 0, s2Starter: 1);
        try
        {
            s1.SetMaxHpInternal(3);
            s1.SetCurrentHpInternal(3); // WhipSlap 3x2 kills on hit 1.
            await ApplyReflect(run.Players[0], 40m);
            boss.SetCurrentHpInternal(boss.MaxHp - 30);

            int hpBefore = boss.CurrentHp;
            await ExecuteFullEnemyTurnAndAdvance(state);

            Assert(s1.IsDead && !state.ContainsCreature(s1), "Reflect C1: s1 should be dead and removed.");
            Assert(CountLivingCorpses(state) == 0, "Reflect C1: boss should have consumed s1 corpse.");
            Assert(s2.IsAlive && !GetIsDevouring(s2), "Reflect C1: s2 should have woken from devour stun on its turn.");
            Assert(GetStrength(s2) >= 4, "Reflect C1: s2 should have gained Ravenous strength.");
            Assert(GetStrength(boss) == 1 && boss.CurrentHp > hpBefore, "Reflect C1: boss should have healed and gained 1 Strength.");
            Assert(state.CurrentSide == CombatSide.Player && state.RoundNumber == 2, "Reflect C1: round should advance to 2.");

            await ApplyReflect(run.Players[0], 40m);
            await ExecuteFullEnemyTurnAndAdvance(state);
            Assert(state.CurrentSide == CombatSide.Player && state.RoundNumber == 3, "Reflect C1: round should advance to 3.");
        }
        finally
        {
            DeactivateSyntheticCombat();
        }
    }

    private static async Task VerifyReflectCase2_WhipSlapHit2KillWithAlreadyActedSibling()
    {
        (RunState run, CombatState state, _, Creature s1, Creature s2) =
            await SetupReflectFight(1, "REFLECT_C2", s1Starter: 2, s2Starter: 0);
        try
        {
            // s1 goes first (Goop), s2 goes second (WhipSlap 3x2) and dies on hit 2 (5 HP).
            s2.SetMaxHpInternal(5);
            s2.SetCurrentHpInternal(5);
            await ApplyReflect(run.Players[0], 40m);

            await ExecuteFullEnemyTurnAndAdvance(state);

            Assert(s2.IsDead && !state.ContainsCreature(s2), "Reflect C2: s2 should be dead and removed.");
            Assert(CountLivingCorpses(state) == 0, "Reflect C2: s2 corpse should be consumed.");
            Assert(s1.IsAlive && GetIsDevouring(s1), "Reflect C2: already-acted s1 should stay devouring until Round 2.");
            Assert(s1.Monster!.NextMove.Id == "STUNNED",
                $"Reflect C2: s1 Round 2 intent should be STUNNED, got {s1.Monster.NextMove.Id}.");
            Assert(state.RoundNumber == 2, "Reflect C2: round should advance to 2.");

            await ExecuteFullEnemyTurnAndAdvance(state);
            Assert(!GetIsDevouring(s1), "Reflect C2: s1 should exit devouring after Round 2 STUNNED.");
            Assert(state.RoundNumber == 3 && s1.Monster.NextMove.Id != "STUNNED",
                $"Reflect C2: s1 Round 3 should resume cycle, got {s1.Monster.NextMove.Id}.");
        }
        finally
        {
            DeactivateSyntheticCombat();
        }
    }

    private static async Task VerifyReflectCase3_GlompKillAfterBossSummonsFreshSlugsSameTurn()
    {
        (RunState run, CombatState state, Creature boss, Creature s1, Creature s2) =
            await SetupReflectFight(1, "REFLECT_C3", s1Starter: 1, s2Starter: 2);
        try
        {
            var summonState = (MoveState)boss.Monster!.MoveStateMachine!.States["SUMMON_CORPSE_SLUGS_MOVE"];
            boss.Monster.SetMoveImmediate(summonState, forceTransition: true);

            s1.SetMaxHpInternal(8);
            s1.SetCurrentHpInternal(8); // Glomp 8 kills s1 on hit 1.
            await ApplyReflect(run.Players[0], 40m);

            await ExecuteFullEnemyTurnAndAdvance(state);

            Assert(s1.IsDead && !state.ContainsCreature(s1), "Reflect C3: s1 should be dead and removed.");
            Assert(CountLivingCorpses(state) == 0, "Reflect C3: s1 corpse should be digested.");
            Creature[] livingSlugs = state.Enemies
                .Where(e => e.IsAlive && e.Monster?.GetType().FullName == SlugTypeName)
                .ToArray();
            Assert(livingSlugs.Length == 3,
                $"Reflect C3: expected 3 living slugs (s2 + 2 summoned), got {livingSlugs.Length}.");
            foreach (Creature fresh in livingSlugs.Where(e => e != s2))
            {
                Assert(fresh.Monster!.NextMove.Id == "STUNNED",
                    $"Reflect C3: fresh summoned slug should be STUNNED in Round 2, got {fresh.Monster.NextMove.Id}.");
            }

            await ExecuteFullEnemyTurnAndAdvance(state);
            Assert(state.RoundNumber == 3, "Reflect C3: Round 3 reached cleanly after fresh slugs perform STUNNED.");
            foreach (Creature fresh in livingSlugs.Where(e => e != s2))
            {
                Assert(!GetIsDevouring(fresh) && fresh.Monster!.NextMove.Id == "WHIP_SLAP_MOVE",
                    $"Reflect C3: fresh slug Round 3 next move expected WHIP_SLAP_MOVE, got {fresh.Monster!.NextMove.Id}.");
            }
        }
        finally
        {
            DeactivateSyntheticCombat();
        }
    }

    private static async Task VerifyReflectCase4_GlompKillSameTurnAsBossGoopDelayedCorpse()
    {
        (RunState run, CombatState state, Creature boss, Creature s1, _) =
            await SetupReflectFight(1, "REFLECT_C4", s1Starter: 1, s2Starter: 2);
        try
        {
            var goopState = (MoveState)boss.Monster!.MoveStateMachine!.States["GOOP_MOVE"];
            boss.Monster.SetMoveImmediate(goopState, forceTransition: true);

            s1.SetMaxHpInternal(8);
            s1.SetCurrentHpInternal(8);
            await ApplyReflect(run.Players[0], 40m);

            await ExecuteFullEnemyTurnAndAdvance(state);
            Assert(s1.IsDead && !state.ContainsCreature(s1), "Reflect C4: s1 should be dead and removed.");
            Assert(CountLivingCorpses(state) == 1,
                $"Reflect C4: expected 1 delayed Goop corpse remaining, got {CountLivingCorpses(state)}.");
            Assert(GetStrength(boss) == 1, "Reflect C4: boss should digest s1 corpse (+1 Strength).");

            await ExecuteFullEnemyTurnAndAdvance(state);
            Assert(CountLivingCorpses(state) == 0, "Reflect C4: delayed Goop corpse should digest on Round 2.");
            Assert(GetStrength(boss) == 2, "Reflect C4: boss should have +2 Strength after Round 2.");
        }
        finally
        {
            DeactivateSyntheticCombat();
        }
    }

    private static async Task VerifyReflectCase5_LastSmallSlugDiesToReflect()
    {
        (RunState run, CombatState state, Creature boss, Creature s1, Creature s2) =
            await SetupReflectFight(1, "REFLECT_C5", s1Starter: 1, s2Starter: 2);
        try
        {
            CombatManager.Instance.RemoveCreature(s2);
            state.RemoveCreature(s2);
            s1.SetMaxHpInternal(8);
            s1.SetCurrentHpInternal(8);
            await ApplyReflect(run.Players[0], 40m);

            await ExecuteFullEnemyTurnAndAdvance(state);
            Assert(state.Enemies.Count == 1 && state.Enemies[0] == boss, "Reflect C5: only boss should remain.");
            Assert(state.RoundNumber == 2 && !GetIsDevouring(boss), "Reflect C5: Round 2 reached and boss exited devour.");
        }
        finally
        {
            DeactivateSyntheticCombat();
        }
    }

    private static async Task VerifyReflectCase6_TwoPlayerBothReflectKill()
    {
        (RunState run, CombatState state, _, Creature s1, _) =
            await SetupReflectFight(2, "REFLECT_C6", s1Starter: 1, s2Starter: 0);
        try
        {
            s1.SetMaxHpInternal(8);
            s1.SetCurrentHpInternal(8);
            await ApplyReflect(run.Players[0], 40m);
            await ApplyReflect(run.Players[1], 40m);

            await ExecuteFullEnemyTurnAndAdvance(state);
            Assert(s1.IsDead && !state.ContainsCreature(s1), "Reflect C6: s1 should be dead and removed in 2P.");
            Assert(CountLivingCorpses(state) == 0, "Reflect C6: corpse should be consumed in 2P.");
            Assert(state.RoundNumber == 2, "Reflect C6: round should advance to 2 in 2P.");
        }
        finally
        {
            DeactivateSyntheticCombat();
        }
    }

    private static async Task VerifyReflectCase7_ReflectKillWithGremlinHorn()
    {
        (RunState run, CombatState state, _, Creature s1, _) =
            await SetupReflectFight(1, "REFLECT_C7", s1Starter: 1, s2Starter: 2);
        try
        {
            Player player = run.Players[0];
            player.AddRelicInternal(ModelDb.Relic<GremlinHorn>().ToMutable());
            // Seed Draw pile so CheckIfDrawIsPossibleAndShowThoughtBubbleIfNot never touches unloaded LocString in headless probe.
            CardModel drawCard = state.CreateCard<StrikeRegent>(player);
            await CardPileCmd.Add(drawCard, PileType.Draw);
            s1.SetMaxHpInternal(8);
            s1.SetCurrentHpInternal(8);
            await ApplyReflect(player, 40m);

            await ExecuteFullEnemyTurnAndAdvance(state);
            Assert(s1.IsDead && !state.ContainsCreature(s1), "Reflect C7: s1 should be dead and removed with GremlinHorn.");
            Assert(state.RoundNumber == 2, "Reflect C7: round should advance to 2 with GremlinHorn.");
        }
        finally
        {
            DeactivateSyntheticCombat();
        }
    }

    private static async Task VerifyReflectCase8_BossDiesToReflectWithLivingSlugs()
    {
        (RunState run, CombatState state, Creature boss, Creature s1, Creature s2) =
            await SetupReflectFight(1, "REFLECT_C8", s1Starter: 1, s2Starter: 0);
        try
        {
            boss.SetCurrentHpInternal(4); // Boss WhipSlap 5x2 kills boss on hit 1.
            await ApplyReflect(run.Players[0], 40m);

            state.CurrentSide = CombatSide.Enemy;
            foreach (Creature creature in state.Creatures)
                creature.OnSideSwitch();
            await boss.TakeTurn();

            Assert(IsSyntheticCombatEnding(), "Reflect C8: combat should be ending when boss dies to Reflect.");
            Assert(boss.IsDead && s1.IsDead && s2.IsDead, "Reflect C8: boss and secondary slugs should all be dead.");
            Assert(CountLivingCorpses(state) == 0, "Reflect C8: no corpses should remain when boss dies to Reflect.");
        }
        finally
        {
            DeactivateSyntheticCombat();
        }
    }

    private static async Task VerifyReflectCase9_SiblingAlreadyStunnedWhenOtherDiesToReflect()
    {
        (RunState run, CombatState state, _, Creature s1, Creature s2) =
            await SetupReflectFight(1, "REFLECT_C9", s1Starter: 1, s2Starter: 0);
        try
        {
            Creature s3 = AddSortedMonster(state, SlugTypeName, "gravetide_corpse_slug_2");
            await s3.AfterAddedToRoom();
            s3.PrepareForNextTurn(state.PlayerCreatures);
            await CreatureCmd.Stun(s2, _ => Task.CompletedTask);

            s1.SetMaxHpInternal(8);
            s1.SetCurrentHpInternal(8);
            await ApplyReflect(run.Players[0], 40m);

            await ExecuteFullEnemyTurnAndAdvance(state);
            Assert(s1.IsDead && !state.ContainsCreature(s1), "Reflect C9: s1 should be dead and removed.");
            Assert(state.RoundNumber == 2, "Reflect C9: round should advance to 2.");
            await ExecuteFullEnemyTurnAndAdvance(state);
            Assert(state.RoundNumber == 3, "Reflect C9: round should advance to 3.");
        }
        finally
        {
            DeactivateSyntheticCombat();
        }
    }

    private static async Task ExecuteFullEnemyTurnAndAdvance(CombatState state)
    {
        state.CurrentSide = CombatSide.Enemy;
        foreach (Creature creature in state.Creatures)
            creature.OnSideSwitch();

        await InvokeExecuteEnemyTurnWithoutChecksum(state);

        foreach (Creature enemy in state.Enemies.ToList())
            enemy.PrepareForNextTurn(state.PlayerCreatures);

        await Hook.AfterSideTurnStart(state, CombatSide.Player, state.PlayerCreatures.ToList());
    }

    private static async Task InvokeExecuteEnemyTurnWithoutChecksum(CombatState state)
    {
        CombatManager manager = CombatManager.Instance;
        FieldInfo? turnStateField = typeof(CombatManager).GetField(
            "_turnState", BindingFlags.NonPublic | BindingFlags.Instance);
        object? turnState = turnStateField?.GetValue(manager);
        if (turnState != null)
        {
            MethodInfo checkWin = typeof(CombatManager).GetMethods(BindingFlags.NonPublic | BindingFlags.Instance)
                .Single(m => m.Name == "CheckWinCondition" && m.GetParameters().Length == 1);
            MethodInfo endEnemyTurn = typeof(CombatManager).GetMethod(
                "EndEnemyTurn", BindingFlags.NonPublic | BindingFlags.Instance)!;
            PropertyInfo isInProgress = turnState.GetType().GetProperty("IsInProgress")!;

            foreach (Creature enemy in state.Enemies.ToList())
            {
                if (!state.ContainsCreature(enemy))
                    continue;
                await enemy.TakeTurn();
                bool ended = await (Task<bool>)checkWin.Invoke(manager, [turnState])!;
                if (ended || !(bool)isInProgress.GetValue(turnState)!)
                    return;
            }
            await (Task)endEnemyTurn.Invoke(manager, [turnState])!;
            return;
        }

        MethodInfo legacyCheckWin = typeof(CombatManager).GetMethods(BindingFlags.NonPublic | BindingFlags.Instance)
            .Single(m => m.Name == "CheckWinCondition" && m.GetParameters().Length == 0);
        MethodInfo legacyEndEnemyTurn = typeof(CombatManager).GetMethod(
            "EndEnemyTurn", BindingFlags.NonPublic | BindingFlags.Instance)!;
        foreach (Creature enemy in state.Enemies.ToList())
        {
            if (!state.ContainsCreature(enemy))
                continue;
            await enemy.TakeTurn();
            bool ended = await (Task<bool>)legacyCheckWin.Invoke(manager, null)!;
            if (ended || !manager.IsInProgress)
                return;
        }
        await (Task)legacyEndEnemyTurn.Invoke(manager, null)!;
    }

    private static bool IsSyntheticCombatEnding()
    {
        CombatManager manager = CombatManager.Instance;
        if (manager.IsEnding)
            return true;
        FieldInfo? turnStateField = typeof(CombatManager).GetField(
            "_turnState", BindingFlags.NonPublic | BindingFlags.Instance);
        object? turnState = turnStateField?.GetValue(manager);
        MethodInfo? isCombatEnding = typeof(CombatManager).GetMethod(
            "IsCombatEnding", BindingFlags.NonPublic | BindingFlags.Instance);
        if (turnState != null && isCombatEnding != null && isCombatEnding.GetParameters().Length == 1)
            return (bool)(isCombatEnding.Invoke(manager, [turnState]) ?? false);
        return false;
    }

    private static async Task ApplyReflect(Player player, decimal block)
    {
        player.Creature.GainBlockInternal(block);
        await PowerCmd.Apply<ReflectPower>(
            new BlockingPlayerChoiceContext(), player.Creature, 1m, player.Creature, null);
    }

    private static async Task<(RunState Run, CombatState State, Creature Boss, Creature S1, Creature S2)> SetupReflectFight(
        int playerCount,
        string seed,
        int s1Starter,
        int s2Starter)
    {
        Player[] players = Enumerable.Range(1, playerCount)
            .Select(index => Player.CreateForNewRun<Regent>(UnlockState.all, (ulong)index))
            .ToArray();
        RunState run = RunState.CreateForTest(players, seed: seed);
        EncounterModel encounter = CanonicalEncounter().ToMutable();
        var room = new CombatRoom(encounter, run);
        run.PushRoom(room);
        CombatState state = room.CombatState;
        foreach (Player player in players)
        {
            player.ResetCombatState();
            state.AddPlayer(player);
        }

        Creature boss = AddSortedMonster(state, BossTypeName, "gravetide_slug");
        Creature s1 = AddSortedMonster(state, SlugTypeName, "gravetide_corpse_slug_1", s1Starter);
        Creature s2 = AddSortedMonster(state, SlugTypeName, "gravetide_corpse_slug_6", s2Starter);

        ActivateSyntheticCombat(state);
        await boss.AfterAddedToRoom();
        await s1.AfterAddedToRoom();
        await s2.AfterAddedToRoom();
        boss.PrepareForNextTurn(state.PlayerCreatures);
        s1.PrepareForNextTurn(state.PlayerCreatures);
        s2.PrepareForNextTurn(state.PlayerCreatures);
        return (run, state, boss, s1, s2);
    }

    private static Creature AddSortedMonster(
        CombatState state,
        string typeName,
        string slot,
        int? starterMoveIndex = null)
    {
        MonsterModel monster = CanonicalMonster(typeName).ToMutable();
        if (starterMoveIndex.HasValue)
        {
            monster.GetType().GetProperty("StarterMoveIndex")!.SetValue(monster, starterMoveIndex.Value);
        }
        Creature creature = state.CreateCreature(monster, CombatSide.Enemy, slot);
        state.AddCreature(creature);
        monster.SetUpForCombat();
        state.SortEnemiesBySlotName();
        return creature;
    }

    private static int CountLivingCorpses(CombatState state) =>
        state.Enemies.Count(enemy => enemy.IsAlive && enemy.Monster?.GetType().FullName == CorpseTypeName);

    private static int GetStrength(Creature creature)
    {
        return creature.Powers
            .Where(power => power is StrengthPower)
            .Sum(power => power.Amount);
    }

    private static async Task DispatchAfterSideTurnEndHook(
        CombatState combatState,
        CombatSide side,
        IEnumerable<Creature> participants)
    {
        // The public dispatcher was renamed from AfterTurnEnd in v0.107.1 to
        // AfterSideTurnEnd in v0.109.0; the model hook signature stayed stable.
        MethodInfo dispatcher = typeof(Hook).GetMethod(
                "AfterSideTurnEnd", BindingFlags.Public | BindingFlags.Static)
            ?? typeof(Hook).GetMethod(
                "AfterTurnEnd", BindingFlags.Public | BindingFlags.Static)
            ?? throw new MissingMethodException(
                typeof(Hook).FullName, "AfterSideTurnEnd/AfterTurnEnd");
        Task task = (Task)(dispatcher.Invoke(null, [combatState, side, participants])
            ?? throw new InvalidOperationException(
                $"{dispatcher.Name} returned null."));
        await task;
    }

    private static Scenario CreateScenario(int playerCount, string seed)
    {
        RunState runState = CreateRun(playerCount, seed);
        EncounterModel encounter = CanonicalEncounter().ToMutable();
        var room = new CombatRoom(encounter, runState);
        runState.PushRoom(room);
        foreach (Player player in runState.Players)
        {
            player.ResetCombatState();
            room.CombatState.AddPlayer(player);
        }
        return new Scenario(runState, room);
    }

    private static RunState CreateRun(int playerCount, string seed)
    {
        Player[] players = Enumerable.Range(1, playerCount)
            .Select(index => Player.CreateForNewRun<Ironclad>(UnlockState.all, (ulong)index))
            .ToArray();
        return RunState.CreateForTest(players, seed: seed);
    }

    private static Creature AddMonster(Scenario scenario, string typeName, string slot)
    {
        MonsterModel monster = CanonicalMonster(typeName).ToMutable();
        Creature creature = scenario.Room.CombatState.CreateCreature(
            monster, CombatSide.Enemy, slot);
        scenario.Room.CombatState.AddCreature(creature);
        // Mirror CombatManager.AddCreature for the synthetic room so move-state
        // tests and Ravenous's native stun contract use initialized state.
        monster.SetUpForCombat();
        return creature;
    }

    private static void ActivateSyntheticCombat(CombatState state)
    {
        LocalContext.NetId = state.Players[0].NetId;
        CombatManager manager = CombatManager.Instance;
        FieldInfo? legacyStateField = typeof(CombatManager).GetField(
            "_state", BindingFlags.NonPublic | BindingFlags.Instance);
        if (legacyStateField != null)
        {
            legacyStateField.SetValue(manager, state);
            typeof(CombatManager).GetField(
                    "<IsInProgress>k__BackingField",
                    BindingFlags.NonPublic | BindingFlags.Instance)!
                .SetValue(manager, true);
        }
        else
        {
            FieldInfo turnStateField = typeof(CombatManager).GetField(
                    "_turnState", BindingFlags.NonPublic | BindingFlags.Instance)
                ?? throw new MissingFieldException(typeof(CombatManager).FullName, "_turnState");
            object turnState = Activator.CreateInstance(
                    turnStateField.FieldType,
                    BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic,
                    binder: null,
                    args: [state],
                    culture: null)
                ?? throw new InvalidOperationException("Could not create the V113 combat turn state.");
            turnState.GetType().GetProperty("IsInProgress")!.SetValue(turnState, true);
            turnState.GetType().GetProperty("IsStarting")!.SetValue(turnState, false);
            turnStateField.SetValue(manager, turnState);
        }
        ProbeRuntimeApi.EnterCombat(state);
        manager.StateTracker.SetState(state);
    }

    private static void DeactivateSyntheticCombat()
    {
        LocalContext.NetId = null;
        CombatManager manager = CombatManager.Instance;
        FieldInfo? legacyStateField = typeof(CombatManager).GetField(
            "_state", BindingFlags.NonPublic | BindingFlags.Instance);
        if (legacyStateField != null)
        {
            typeof(CombatManager).GetField(
                    "<IsInProgress>k__BackingField",
                    BindingFlags.NonPublic | BindingFlags.Instance)?
                .SetValue(manager, false);
            legacyStateField.SetValue(manager, null);
            return;
        }

        FieldInfo turnStateField = typeof(CombatManager).GetField(
                "_turnState", BindingFlags.NonPublic | BindingFlags.Instance)
            ?? throw new MissingFieldException(typeof(CombatManager).FullName, "_turnState");
        object? turnState = turnStateField.GetValue(manager);
        turnState?.GetType().GetMethod("Cancel", BindingFlags.Public | BindingFlags.Instance)?
            .Invoke(turnState, null);
        turnStateField.SetValue(manager, null);
    }

    private static EncounterModel CanonicalEncounter()
    {
        return (EncounterModel)CanonicalModel(RequireType(EncounterTypeName));
    }

    private static MonsterModel CanonicalMonster(string typeName)
    {
        return (MonsterModel)CanonicalModel(RequireType(typeName));
    }

    private static AbstractModel CanonicalModel(Type type)
    {
        string lookupName = typeof(MonsterModel).IsAssignableFrom(type)
            ? "Monster"
            : typeof(PowerModel).IsAssignableFrom(type)
                ? "Power"
                : typeof(EncounterModel).IsAssignableFrom(type)
                    ? "Encounter"
                    : throw new InvalidOperationException(
                        $"No probe ModelDb lookup is defined for {type.FullName}.");
        MethodInfo lookup = typeof(ModelDb)
            .GetMethods(BindingFlags.Public | BindingFlags.Static)
            .Single(method =>
                method.Name == lookupName &&
                method.IsGenericMethodDefinition &&
                method.GetParameters().Length == 0);
        return (AbstractModel)(lookup.MakeGenericMethod(type).Invoke(null, null)
            ?? throw new InvalidOperationException(
                $"ModelDb.{lookupName}<{type.Name}> returned null."));
    }

    private static Type RequireModelType<TBase>(string fullName) where TBase : AbstractModel
    {
        Type type = RequireType(fullName);
        Assert(typeof(TBase).IsAssignableFrom(type),
            $"{type.FullName} does not derive from {typeof(TBase).Name}.");
        _ = CanonicalModel(type);
        return type;
    }

    private static Type RequireType(string fullName)
    {
        return ImplementationAssembly.GetType(fullName, throwOnError: false)
            ?? throw new TypeLoadException($"Implementation is missing required type {fullName}.");
    }

    private static T ReadConstant<T>(Type owner, string name)
    {
        FieldInfo field = owner.GetField(
                name, BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic)
            ?? throw new MissingFieldException(owner.FullName, name);
        return (T)(field.GetRawConstantValue()
            ?? throw new InvalidOperationException($"{owner.FullName}.{name} is not a constant."));
    }

    private static void EnsureRuntimeDependency(string assemblyName)
    {
        if (AppDomain.CurrentDomain.GetAssemblies().Any(assembly =>
                string.Equals(assembly.GetName().Name, assemblyName, StringComparison.Ordinal)))
        {
            return;
        }

        string path = FindRuntimeDependencyPath(assemblyName)
            ?? throw new FileNotFoundException(
                $"Could not locate probe runtime dependency {assemblyName}.dll.");
        AssemblyLoadContext.Default.LoadFromAssemblyPath(path);
    }

    private static Assembly? ResolveRuntimeDependency(
        AssemblyLoadContext context,
        AssemblyName assemblyName)
    {
        if (string.IsNullOrWhiteSpace(assemblyName.Name))
        {
            return null;
        }
        string? path = FindRuntimeDependencyPath(assemblyName.Name);
        return path == null ? null : context.LoadFromAssemblyPath(path);
    }

    private static string? FindRuntimeDependencyPath(string assemblyName)
    {
        string configuration =
#if DEBUG
            "Debug";
#else
            "Release";
#endif
        string projectRoot = ProjectSettings.GlobalizePath("res://");
        string? assemblyDirectory = Path.GetDirectoryName(
            typeof(GravetideSlugProbeNode).Assembly.Location);
        string[] candidates =
        [
            Path.Combine(projectRoot, ".godot", "mono", "temp", "bin", configuration,
                $"{assemblyName}.dll"),
            Path.Combine(projectRoot, ".godot", "mono", "temp", "bin", "Debug",
                $"{assemblyName}.dll"),
            Path.Combine(projectRoot, ".godot", "mono", "temp", "bin", "Release",
                $"{assemblyName}.dll"),
            Path.Combine(assemblyDirectory ?? string.Empty, $"{assemblyName}.dll")
        ];
        return candidates.FirstOrDefault(File.Exists);
    }

    private static void Assert(bool condition, string message)
    {
        if (!condition)
        {
            throw new InvalidOperationException(message);
        }
    }

    private sealed record Scenario(RunState RunState, CombatRoom Room);
}
