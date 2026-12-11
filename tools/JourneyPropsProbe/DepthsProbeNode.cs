using System.Reflection;
using System.Runtime.Loader;
using Godot;
using Godot.Bridge;
using HarmonyLib;
using MegaCrit.Sts2.Core.Assets;
using MegaCrit.Sts2.Core.Combat;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Context;
using MegaCrit.Sts2.Core.Entities.Ascension;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.Entities.Creatures;
using MegaCrit.Sts2.Core.Entities.Intents;
using MegaCrit.Sts2.Core.Entities.Players;
using MegaCrit.Sts2.Core.GameActions;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.Localization;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Models.Cards;
using MegaCrit.Sts2.Core.Models.Characters;
using MegaCrit.Sts2.Core.Models.Monsters;
using MegaCrit.Sts2.Core.Models.Powers;
using MegaCrit.Sts2.Core.MonsterMoves.Intents;
using MegaCrit.Sts2.Core.Multiplayer;
using MegaCrit.Sts2.Core.Multiplayer.Serialization;
using MegaCrit.Sts2.Core.Nodes.Combat;
using MegaCrit.Sts2.Core.Nodes.Rooms;
using MegaCrit.Sts2.Core.Random;
using MegaCrit.Sts2.Core.Rooms;
using MegaCrit.Sts2.Core.Runs;
using MegaCrit.Sts2.Core.Saves;
using MegaCrit.Sts2.Core.TestSupport;
using MegaCrit.Sts2.Core.Unlocks;
using MegaCrit.Sts2.Core.ValueProps;
using MegaCrit.Sts2.addons.mega_text;
using STS2_Things.Encounters;
using STS2_Things.Features.JourneyProps;
using STS2_Things.Monsters;
using STS2_Things.Visuals;

public partial class DepthsProbeNode : Node
{
    private static int _checks;

    private static void Assert(bool ok, string text)
    {
        if (!ok)
            throw new InvalidOperationException($"ASSERT FAILED: {text}");
        _checks++;
    }

    private static bool SkipUiGuard() => false;

    public override void _Ready()
    {
        AssemblyLoadContext.Default.Resolving += ResolveRuntimeDependency;
        EnsureRuntimeDependency("Sentry");
        EnsureRuntimeDependency("Sentry.Godot");
        _ = RunAsync();
    }

    private async Task CaptureAsync(SubViewport view, string filePath)
    {
        await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
        await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
        await ToSignal(RenderingServer.Singleton, RenderingServer.SignalName.FramePostDraw);
        using Image img = view.GetTexture().GetImage();
        Assert(img.SavePng(filePath) == Error.Ok, $"Save PNG: {filePath}");
    }

    private async Task RunAsync()
    {
        try
        {
            string root = Path.GetFullPath(Path.Combine(ProjectSettings.GlobalizePath("res://"), "../.."));
            string modPck = System.Environment.GetEnvironmentVariable("THINGS_PROBE_PCK")
                ?? Path.Combine(root, "build", "v115.0", "STS2_Things.pck");
            string outputDir = System.Environment.GetEnvironmentVariable("THINGS_PROBE_OUTPUT")
                ?? Path.Combine(root, "build", "journey-props-probe");
            Directory.CreateDirectory(outputDir);

            TestMode.TurnOnInternal();
            Assert(ProjectSettings.LoadResourcePack("D:/Steam/steamapps/common/Slay the Spire 2/SlayTheSpire2.pck"), "Load vanilla PCK");
            Assert(ProjectSettings.LoadResourcePack(modPck), $"Load mod PCK ({modPck})");

            InitializeModelDb();
            ScriptManagerBridge.LookupScriptsInAssembly(typeof(ModelDb).Assembly);
            ScriptManagerBridge.LookupScriptsInAssembly(typeof(NJourneyPropLayer).Assembly);

            SaveManager.Instance.InitSettingsDataForTest();
            SaveManager.Instance.InitPrefsDataForTest();
            SaveManager.Instance.SettingsSave.Language = "zhs";
            LocManager.Initialize();

            Type? atlasLoaderType = typeof(ModelDb).Assembly.GetType("MegaCrit.Sts2.Core.Assets.AtlasResourceLoader");
            ResourceFormatLoader? atlasLoader = atlasLoaderType == null ? null : (ResourceFormatLoader)Activator.CreateInstance(atlasLoaderType)!;
            if (atlasLoader != null)
                ResourceLoader.AddResourceFormatLoader(atlasLoader, true);

            // Install all STS2_Things Harmony patches for real combat verification!
            var modHarmony = new Harmony("JourneyPropsProbe.ModPatches");
            modHarmony.PatchAll(typeof(NJourneyPropLayer).Assembly);

            var hostHarmony = new Harmony("JourneyPropsProbe.HostGuards");
            hostHarmony.Patch(
                AccessTools.Method(typeof(CombatStateTracker), "NotifyCombatStateChanged"),
                prefix: new HarmonyMethod(typeof(DepthsProbeNode), nameof(SkipUiGuard)));

            VerifyAssetsAndLocalization();
            await VerifyCombatLogicAndPickupsAsync();
            await VerifyArmedParallelTrainCombatAsync();
            await VerifyLayoutAvoidanceShakeAndRendersAsync(outputDir);

            GD.Print($"JOURNEY_PROPS_PROBE_PASS checks={_checks} output={outputDir}");
            GetTree().Quit(0);
        }
        catch (Exception ex)
        {
            GD.PushError(ex.ToString());
            GetTree().Quit(1);
        }
        finally
        {
            DeactivateSyntheticCombat();
        }
    }

    private static void VerifyAssetsAndLocalization()
    {
        Assert(ThingsJourneyPropCatalog.All.Count == 31, $"Exactly 31 pure front-elevation props & architectural structures registered (got {ThingsJourneyPropCatalog.All.Count})");
        foreach (ThingsJourneyPropSpec spec in ThingsJourneyPropCatalog.All)
        {
            Texture2D? tex = ResourceLoader.Load<Texture2D>(spec.TexturePath);
            Assert(tex != null && tex.GetWidth() >= 64 && tex.GetHeight() >= 64, $"Load prop texture {spec.TexturePath}");
            string zhsTitle = new LocString("monsters", spec.LocKey + ".name").GetFormattedText();
            Assert(!string.IsNullOrWhiteSpace(zhsTitle) && !zhsTitle.Contains(spec.LocKey), $"Resolve zhs title for {spec.Id}: {zhsTitle}");

            // Enforce HP tiering: non-reward props stay low (~8-18 HP); reward-bearing functional props are higher (>= 18 HP)
            if (spec.IsFunctional)
                Assert(spec.MinHp >= 18 && spec.MaxHp >= 22, $"Reward prop {spec.Id} has high strategic HP ({spec.MinHp}-{spec.MaxHp})");
            else
                Assert(spec.MinHp >= 8 && spec.MaxHp <= 18, $"Non-reward prop {spec.Id} has low HP ({spec.MinHp}-{spec.MaxHp})");
        }

        Shader? propLightShader = ResourceLoader.Load<Shader>("res://shaders/backgrounds/journey_prop_lighting.gdshader");
        Assert(propLightShader != null, "Load journey_prop_lighting.gdshader from PCK");
        Shader? castShadowShader = ResourceLoader.Load<Shader>("res://shaders/backgrounds/journey_actor_shadow.gdshader");
        Assert(castShadowShader != null, "Load journey_actor_shadow.gdshader from PCK");

        string[] pickupTexPaths =
        [
            ThingsJourneyPropCatalog.PickupGoldPouchTexture,
            ThingsJourneyPropCatalog.PickupEnergyCoreTexture,
            ThingsJourneyPropCatalog.PickupTeaPotTexture,
            ThingsJourneyPropCatalog.PickupWaterPitcherTexture,
        ];
        foreach (string path in pickupTexPaths)
        {
            Texture2D? tex = ResourceLoader.Load<Texture2D>(path);
            Assert(tex != null && tex.GetWidth() >= 64 && tex.GetHeight() >= 64, $"Load pickup texture {path}");
        }

        PackedScene? visualsScene = ResourceLoader.Load<PackedScene>(ThingsCombatPropMonster.PropVisualsScenePath);
        Assert(visualsScene != null, "Load things_combat_prop.tscn from PCK");

        Assert(ModelDb.Monster<ThingsCombatPropMonster>().ShouldShowInCompendium == false, "Prop hidden from Compendium");

        // Armed Parallel Forest Train assets & localization
        Assert(ThingsJourneyPropCatalog.ParallelTrainCars.Count == 6, "Exactly 6 armed parallel train carriage specs registered");
        Assert(ThingsJourneyPropCatalog.GetEligibleProps(JourneyPropSceneKind.TrainParallelForest).Count == 0, "TrainParallelForest reserves exclusive destructible building slot");

        Texture2D? intactTurret = ResourceLoader.Load<Texture2D>(ThingsJourneyPropCatalog.ParallelTurretIntactTexture);
        Texture2D? wreckedTurret = ResourceLoader.Load<Texture2D>(ThingsJourneyPropCatalog.ParallelTurretWreckedTexture);
        Assert(intactTurret != null && intactTurret.GetWidth() == 512 && intactTurret.GetHeight() == 288, "Load intact parallel turret sprite (512x288)");
        Assert(wreckedTurret != null && wreckedTurret.GetWidth() == 512 && wreckedTurret.GetHeight() == 288, "Load wrecked parallel turret sprite (512x288)");

        (string Path, int W, int H)[] articulatedParts =
        [
            ("res://images/rooms/journey_train/journey_train_parallel_turret_base.png", 512, 288),
            ("res://images/rooms/journey_train/journey_train_parallel_turret_housing.png", 512, 288),
            ("res://images/rooms/journey_train/journey_train_parallel_turret_mantlet_front.png", 512, 288),
            ("res://images/rooms/journey_train/journey_train_parallel_turret_gear.png", 128, 128),
            ("res://images/rooms/journey_train/journey_train_parallel_turret_barrel.png", 320, 128),
            ("res://images/rooms/journey_train/journey_train_parallel_turret_cupola_wrap.png", 1024, 256),
            ("res://images/rooms/journey_train/journey_train_parallel_turret_dome_cap.png", 256, 256),
            ("res://images/rooms/journey_train/journey_train_parallel_turret_drum.png", 144, 144),
            ("res://images/rooms/journey_train/journey_train_parallel_turret_lamp.png", 96, 96),
            ("res://images/rooms/journey_train/journey_train_parallel_turret_lamp_front.png", 96, 96),
            ("res://images/rooms/journey_train/journey_train_parallel_turret_muzzle_front.png", 96, 96),
        ];
        foreach ((string partPath, int pw, int ph) in articulatedParts)
        {
            Texture2D? partTex = ResourceLoader.Load<Texture2D>(partPath);
            Assert(partTex != null && partTex.GetWidth() == pw && partTex.GetHeight() == ph, $"Load articulated turret part {partPath} ({pw}x{ph})");
        }

        Shader? parallelCarShader = ResourceLoader.Load<Shader>("res://shaders/backgrounds/train_parallel_car_lighting.gdshader");
        Assert(parallelCarShader != null, "Load train_parallel_car_lighting.gdshader from PCK");
        Shader? parallelTurret2DShader = ResourceLoader.Load<Shader>(NParallelTurret2D.Turret2DShaderPath);
        Assert(parallelTurret2DShader != null, "Load train_parallel_turret_2d.gdshader from PCK");

        foreach (ThingsJourneyPropSpec carSpec in ThingsJourneyPropCatalog.ParallelTrainCars)
        {
            Assert(carSpec.IsParallelTrainCar, $"Car spec {carSpec.Id} flagged as parallel train car");
            Assert(carSpec.MinHp == 40 && carSpec.MaxHp == 50, $"Car spec {carSpec.Id} base HP in 40..50");
            string carZhsTitle = new LocString("monsters", carSpec.LocKey + ".name").GetFormattedText();
            Assert(!string.IsNullOrWhiteSpace(carZhsTitle) && !carZhsTitle.Contains(carSpec.LocKey), $"Resolve zhs car title for {carSpec.Id}: {carZhsTitle}");
        }

        string volleyTitle = new LocString("monsters", "THINGS_COMBAT_PROP_MONSTER.moves.PARALLEL_MG_VOLLEY.title").GetFormattedText();
        Assert(!string.IsNullOrWhiteSpace(volleyTitle) && !volleyTitle.Contains("PARALLEL_MG_VOLLEY"), $"Resolve zhs volley move title: {volleyTitle}");
    }

    private static async Task VerifyCombatLogicAndPickupsAsync()
    {
        DeactivateSyntheticCombat();

        Player p1 = Player.CreateForNewRun<Ironclad>(UnlockState.all, 1);
        Player p2 = Player.CreateForNewRun<Ironclad>(UnlockState.all, 2);
        RunState run = ProbeRuntimeApi.CreateForNewRun(
            [p1, p2],
            ActModel.GetDefaultList().Select(a => a.ToMutable()).ToList(),
            [],
            GameMode.Standard,
            0,
            "journey-props-combat-test");

        typeof(RunManager).GetProperty("State", BindingFlags.NonPublic | BindingFlags.Instance)!.SetValue(RunManager.Instance, run);
        typeof(RunManager).GetProperty("NetService")!.SetValue(RunManager.Instance, new NetSingleplayerGameService());
        typeof(RunManager).GetProperty("AscensionManager")!.SetValue(RunManager.Instance, ProbeRuntimeApi.Ascension(0));

        var encounter = ModelDb.Encounter<ThingsTicketInspectorEncounter>().ToMutable();
        var room = new CombatRoom(encounter, run);
        run.PushRoom(room);
        p1.ResetCombatState();
        p2.ResetCombatState();
        room.CombatState.AddPlayer(p1);
        room.CombatState.AddPlayer(p2);

        Creature realEnemy = room.CombatState.CreateCreature(
            ModelDb.Monster<ThingsTicketInspector>().ToMutable(),
            CombatSide.Enemy,
            null);
        room.CombatState.AddCreature(realEnemy);
        ActivateSyntheticCombat(room.CombatState);

        // 1. Force 3 functional props: Coin Coffer, Aether Lantern, Stone Amphora (testing all pickup actions + gold auto-collect!)
        ThingsJourneyPropSpec cofferSpec = ThingsJourneyPropCatalog.FindById("corridor_coin_coffer")!;
        ThingsJourneyPropSpec lanternSpec = ThingsJourneyPropCatalog.FindById("corridor_aether_lantern")!;
        ThingsJourneyPropSpec amphoraSpec = ThingsJourneyPropCatalog.FindById("corridor_stone_amphora")!;
        ThingsJourneyPropCombatSession session = ThingsJourneyPropRegistry.GetOrCreateSession(
            room.CombatState,
            JourneyPropSceneKind.CorridorIntact,
            [cofferSpec, lanternSpec, amphoraSpec]);

        Assert(session.Props.Count == 3, "Spawned 3 props");
        ThingsPropInstance coffer = session.Props[0];
        ThingsPropInstance lantern = session.Props[1];
        ThingsPropInstance basin = session.Props[2];

        // 2. Strict detached isolation from CombatState.Enemies / HittableEnemies / GetOpponentsOf
        Assert(room.CombatState.Enemies.Count == 1 && room.CombatState.Enemies[0] == realEnemy, "Props excluded from CombatState.Enemies");
        Assert(!room.CombatState.HittableEnemies.Contains(coffer.ShadowCreature), "Props excluded from HittableEnemies");
        Assert(!room.CombatState.GetOpponentsOf(p1.Creature).Contains(coffer.ShadowCreature), "Props excluded from GetOpponentsOf");
        Assert(coffer.ReservedCombatId == 56u && lantern.ReservedCombatId == 57u && basin.ReservedCombatId == 58u, "Reserved CombatIds in 56..63");
        Assert(room.CombatState.GetCreature(56u) == coffer.ShadowCreature, "CombatState.GetCreature resolves prop by reserved CombatId");

        // 3. Strict targeting rules: ONLY single-target Attack cards allowed!
        CardModel strike = room.CombatState.CreateCard<StrikeIronclad>(p1);
        CardModel defend = room.CombatState.CreateCard<DefendIronclad>(p1);
        CardModel aoeAttack = room.CombatState.CreateCard<AstralPulse>(p1);
        CardModel boomerang = room.CombatState.CreateCard<SwordBoomerang>(p1);
        CardModel darkShackles = room.CombatState.CreateCard<DarkShackles>(p1); // Single-target Skill!

        Assert(strike.IsValidTarget(coffer.ShadowCreature), "Single-target Attack (Strike) CAN target living prop");
        Assert(!defend.IsValidTarget(coffer.ShadowCreature), "Self Skill (Defend) CANNOT target prop");
        Assert(!aoeAttack.IsValidTarget(coffer.ShadowCreature), "AoE Attack (AstralPulse) CANNOT target prop");
        Assert(!boomerang.IsValidTarget(coffer.ShadowCreature), "Random Attack (SwordBoomerang) CANNOT target prop");
        Assert(!darkShackles.IsValidTarget(coffer.ShadowCreature), "Single-target Skill/Debuff (DarkShackles) CANNOT target prop");

        // 4. 100% Debuff / Power immunity
        Assert(!coffer.ShadowCreature.CanReceivePowers, "Prop CanReceivePowers is false");
        await PowerCmd.Apply<VulnerablePower>(new ThrowingPlayerChoiceContext(), coffer.ShadowCreature, 2m, p1.Creature, null);
        await PowerCmd.Apply<PoisonPower>(new ThrowingPlayerChoiceContext(), coffer.ShadowCreature, 5m, p1.Creature, null);
        Assert(coffer.ShadowCreature.Powers.Count == 0, "Prop rejected Vulnerable and Poison powers");

        // 5. AoE enemy damage ignores props completely
        int cofferInitialHp = coffer.ShadowCreature.CurrentHp;
        await CreatureCmd.Damage(new ThrowingPlayerChoiceContext(), room.CombatState.HittableEnemies, 10m, ValueProp.Move, p1.Creature, aoeAttack, null);
        Assert(coffer.ShadowCreature.CurrentHp == cofferInitialHp, "AoE damage on HittableEnemies dealt 0 damage to prop");

        // 6. Single-target Attack non-lethal hit + lethal break + WasTargetKilled == false!
        IEnumerable<DamageResult> partialRes = await CreatureCmd.Damage(
            new ThrowingPlayerChoiceContext(),
            coffer.ShadowCreature,
            6m,
            ValueProp.Move,
            p1.Creature,
            strike,
            null);
        DamageResult firstHit = partialRes.Single();
        Assert(firstHit.UnblockedDamage == 6 && !firstHit.WasTargetKilled, "Non-lethal prop hit dealt 6 damage");
        Assert(coffer.ShadowCreature.CurrentHp == cofferInitialHp - 6 && !coffer.IsBroken, "Prop remains intact after partial hit");

        IEnumerable<DamageResult> breakRes = await CreatureCmd.Damage(
            new ThrowingPlayerChoiceContext(),
            coffer.ShadowCreature,
            99m,
            ValueProp.Move,
            p1.Creature,
            strike,
            null);
        DamageResult breakHit = breakRes.Single();
        Assert(!breakHit.WasTargetKilled, "WasTargetKilled forced FALSE so Sunder/Feed/HandOfGreed/Timber NEVER trigger!");
        Assert(coffer.ShadowCreature.CurrentHp == 0 && coffer.IsBroken, "Prop broke cleanly at 0 HP");
        Assert(room.CombatState.GetCreature(56u) == coffer.ShadowCreature, "Dead prop still resolves via GetCreature for co-op cancellation");
        Assert(!strike.IsValidTarget(coffer.ShadowCreature), "Broken prop is no longer a valid Attack target");
        Assert(session.Pickups.Count == 1 && session.Pickups[0].Kind == JourneyFloorPickupKind.GoldPouch, "Broken Coin Coffer spawned GoldPouch");

        // Break Lantern (EnergyCore) and Basin (WaterPitcher) too!
        await CreatureCmd.Damage(new ThrowingPlayerChoiceContext(), lantern.ShadowCreature, 99m, ValueProp.Move, p1.Creature, strike, null);
        await CreatureCmd.Damage(new ThrowingPlayerChoiceContext(), basin.ShadowCreature, 99m, ValueProp.Move, p2.Creature, strike, null);
        Assert(session.Pickups.Count == 3, "All 3 broken functional props spawned pickups");

        // Direct CreatureCmd.Kill on prop must be a clean no-op
        await CreatureCmd.Kill(coffer.ShadowCreature);

        // 7. Test NetAction serialize/deserialize roundtrip + co-op single-consumer guard!
        ThingsFloorPickupInstance goldPickup = session.Pickups[0];
        ThingsFloorPickupInstance energyPickup = session.Pickups[1];
        ThingsFloorPickupInstance waterPickup = session.Pickups[2];

        var netAction = new ThingsNetUseFloorPickupAction { PickupId = goldPickup.PickupId, HasTarget = true, TargetCombatId = 1u };
        var writer = new PacketWriter();
        netAction.Serialize(writer);
        var reader = new PacketReader();
        reader.Reset(writer.Buffer);
        var roundtripped = new ThingsNetUseFloorPickupAction();
        roundtripped.Deserialize(reader);
        Assert(roundtripped.PickupId == goldPickup.PickupId && roundtripped.HasTarget && roundtripped.TargetCombatId == 1u, "ThingsNetUseFloorPickupAction roundtrip");

        int p1GoldBefore = p1.Gold;
        int p2GoldBefore = p2.Gold;
        System.Reflection.MethodInfo execMethod = typeof(GameAction).GetMethod("ExecuteAction", BindingFlags.NonPublic | BindingFlags.Instance)!;

        // P1 collects gold pouch
        await (Task)execMethod.Invoke(new ThingsUseFloorPickupAction(p1, goldPickup.PickupId, null), null)!;
        Assert(goldPickup.IsConsumed && p1.Gold == p1GoldBefore + goldPickup.GoldAmount, "GoldPouch granted exact gold to P1");

        // P2 concurrent click on SAME pickup must be rejected cleanly (first-come-first-served)
        await (Task)execMethod.Invoke(new ThingsUseFloorPickupAction(p2, goldPickup.PickupId, null), null)!;
        Assert(p2.Gold == p2GoldBefore, "Co-op duplicate pickup click cleanly ignored");

        // Energy Core grants +1 Energy
        int energyBefore = p1.PlayerCombatState!.Energy;
        await (Task)execMethod.Invoke(new ThingsUseFloorPickupAction(p1, energyPickup.PickupId, null), null)!;
        Assert(p1.PlayerCombatState.Energy == energyBefore + 1, "EnergyCore granted +1 Energy");

        // Water Pitcher grants +10 Block
        int blockBefore = p2.Creature.Block;
        await (Task)execMethod.Invoke(new ThingsUseFloorPickupAction(p2, waterPickup.PickupId, null), null)!;
        Assert(p2.Creature.Block == blockBefore + ThingsJourneyPropCatalog.WaterPitcherBlockAmount, "WaterPitcher granted +10 Block");

        // 8. Test second combat session for TeaPot (+6 Heal), RandomPotion (no RemoveBeforeUse crash!), and Victory Auto-Collect Gold!
        DeactivateSyntheticCombat();
        var room2 = new CombatRoom(ModelDb.Encounter<ThingsTicketInspectorEncounter>().ToMutable(), run);
        run.PushRoom(room2);
        p1.ResetCombatState();
        room2.CombatState.AddPlayer(p1);
        Creature enemy2 = room2.CombatState.CreateCreature(ModelDb.Monster<ThingsTicketInspector>().ToMutable(), CombatSide.Enemy, null);
        room2.CombatState.AddCreature(enemy2);
        ActivateSyntheticCombat(room2.CombatState);

        ThingsJourneyPropCombatSession trainSession = ThingsJourneyPropRegistry.GetOrCreateSession(
            room2.CombatState,
            JourneyPropSceneKind.TrainIntact,
            [
                ThingsJourneyPropCatalog.FindById("train_dining_booth_table")!,
                ThingsJourneyPropCatalog.FindById("train_potion_cabinet")!,
                ThingsJourneyPropCatalog.FindById("train_fare_box")!,
            ]);

        p1.Creature.SetCurrentHpInternal(Math.Max(1, p1.Creature.MaxHp - 15));
        int hpBeforeTea = p1.Creature.CurrentHp;

        foreach (ThingsPropInstance prop in trainSession.Props)
        {
            await CreatureCmd.Damage(new ThrowingPlayerChoiceContext(), prop.ShadowCreature, 99m, ValueProp.Move, p1.Creature, strike, null);
        }

        ThingsFloorPickupInstance teaPickup = trainSession.Pickups.Single(x => x.Kind == JourneyFloorPickupKind.TeaPot);
        ThingsFloorPickupInstance potionPickup = trainSession.Pickups.Single(x => x.Kind == JourneyFloorPickupKind.RandomPotion);
        ThingsFloorPickupInstance fareGoldPickup = trainSession.Pickups.Single(x => x.Kind == JourneyFloorPickupKind.GoldPouch);

        // TeaPot heals +6 HP
        await (Task)execMethod.Invoke(new ThingsUseFloorPickupAction(p1, teaPickup.PickupId, null), null)!;
        Assert(p1.Creature.CurrentHp == hpBeforeTea + ThingsJourneyPropCatalog.TeaPotHealAmount, "TeaPot healed exact 6 HP");

        // RandomPotion executes safely without throwing on belt RemoveBeforeUse()!
        Assert(potionPickup.CanonicalPotion != null, "Potion rack spawned a valid combat potion");
        uint? potionTargetId = potionPickup.CanonicalPotion!.TargetType switch
        {
            TargetType.AnyEnemy => enemy2.CombatId,
            TargetType.AnyPlayer or TargetType.Self => p1.Creature.CombatId,
            _ => null,
        };
        int beltCountBefore = p1.Potions.Count();
        await (Task)execMethod.Invoke(new ThingsUseFloorPickupAction(p1, potionPickup.PickupId, potionTargetId), null)!;
        Assert(potionPickup.IsConsumed, "Floor potion executed & marked consumed cleanly");
        Assert(p1.Potions.Count() == beltCountBefore, "Floor potion did NOT enter permanent potion belt");

        // Victory auto-collects uncollected GoldPouch cleanly and idempotently!
        int goldBeforeVictory = p1.Gold;
        await ThingsJourneyPropRegistry.CollectRemainingGoldOnVictoryAsync(room2.CombatState);
        Assert(fareGoldPickup.IsConsumed && p1.Gold == goldBeforeVictory + fareGoldPickup.GoldAmount, "Uncollected GoldPouch auto-collected on victory");
        await ThingsJourneyPropRegistry.CollectRemainingGoldOnVictoryAsync(room2.CombatState);
        Assert(p1.Gold == goldBeforeVictory + fareGoldPickup.GoldAmount, "Victory gold auto-collect is idempotent");

        DeactivateSyntheticCombat();
    }

    private static async Task VerifyArmedParallelTrainCombatAsync()
    {
        DeactivateSyntheticCombat();

        // 1. Verify multiplayer HP scaling formula (base 40..50, +25% per extra player capped at 8P)
        Assert(ThingsJourneyPropRegistry.ComputeParallelCarHp(40, 1) == 40, "1P parallel car HP scale = 1.0x");
        Assert(ThingsJourneyPropRegistry.ComputeParallelCarHp(40, 2) == 50, "2P parallel car HP scale = 1.25x");
        Assert(ThingsJourneyPropRegistry.ComputeParallelCarHp(48, 3) == 72, "3P parallel car HP scale = 1.50x");
        Assert(ThingsJourneyPropRegistry.ComputeParallelCarHp(40, 4) == 70, "4P parallel car HP scale = 1.75x");

        Player p1 = Player.CreateForNewRun<Ironclad>(UnlockState.all, 1);
        Player p2 = Player.CreateForNewRun<Ironclad>(UnlockState.all, 2);
        RunState run = ProbeRuntimeApi.CreateForNewRun(
            [p1, p2],
            ActModel.GetDefaultList().Select(a => a.ToMutable()).ToList(),
            [],
            GameMode.Standard,
            0,
            "parallel-armed-train-combat-test");

        typeof(RunManager).GetProperty("State", BindingFlags.NonPublic | BindingFlags.Instance)!.SetValue(RunManager.Instance, run);
        typeof(RunManager).GetProperty("NetService")!.SetValue(RunManager.Instance, new NetSingleplayerGameService());
        typeof(RunManager).GetProperty("AscensionManager")!.SetValue(RunManager.Instance, ProbeRuntimeApi.Ascension(0));

        var encounter = ModelDb.Encounter<ThingsTicketInspectorEncounter>().ToMutable();
        var room = new CombatRoom(encounter, run);
        run.PushRoom(room);
        p1.ResetCombatState();
        p2.ResetCombatState();
        room.CombatState.AddPlayer(p1);
        room.CombatState.AddPlayer(p2);

        Creature realEnemy = room.CombatState.CreateCreature(
            ModelDb.Monster<ThingsTicketInspector>().ToMutable(),
            CombatSide.Enemy,
            null);
        room.CombatState.AddCreature(realEnemy);
        ActivateSyntheticCombat(room.CombatState);

        ThingsJourneyPropCombatSession session = ThingsJourneyPropRegistry.GetOrCreateSession(
            room.CombatState,
            JourneyPropSceneKind.TrainParallelForest);

        Assert(session.IsParallelTrainSession, "TrainParallelForest session flagged as parallel train session");
        Assert(session.Props.Count == 6, $"Spawned full 6-car armed consist (got {session.Props.Count})");
        Assert(session.ActiveParallelCarIndex is >= 1 and <= 4, $"Initial aligned parallel car starts on interior car (got {session.ActiveParallelCarIndex})");
        Assert(session.ParallelSwitchCooldownTurns == 0, "Initial switch cooldown is 0");

        // Verify reserved CombatIds 56..61, MP-scaled HP [50..63] for 2P, and strict detachment from Enemies!
        for (int i = 0; i < session.Props.Count; i++)
        {
            ThingsPropInstance car = session.Props[i];
            Assert(car.IsParallelTrainCar && car.ParallelCarIndex == i, $"Car slot {i} index matches consist");
            Assert(car.ReservedCombatId == 56u + (uint)i, $"Car {i} reserved CombatId {56 + i}");
            Assert(car.ShadowCreature.MaxHp is >= 50 and <= 63, $"2P car {i} HP scaled cleanly (got {car.ShadowCreature.MaxHp})");
            Assert(!room.CombatState.Enemies.Contains(car.ShadowCreature), $"Car {i} excluded from CombatState.Enemies");
            Assert(!room.CombatState.HittableEnemies.Contains(car.ShadowCreature), $"Car {i} excluded from HittableEnemies");
            Assert(!car.ShadowCreature.CanReceivePowers, $"Car {i} immune to powers/debuffs");
            Assert(car.PropMonster.IsActiveTarget == (i == session.ActiveParallelCarIndex), $"Only car {session.ActiveParallelCarIndex} is active initially");
        }

        // Verify targeting exclusivity: ONLY active car accepts single-target Attack!
        ThingsPropInstance activeCar = session.ActiveParallelCarProp!;
        ThingsPropInstance inactiveCar = session.Props.First(p => p.ParallelCarIndex != activeCar.ParallelCarIndex);
        CardModel strike = room.CombatState.CreateCard<StrikeIronclad>(p1);
        CardModel aoeAttack = room.CombatState.CreateCard<AstralPulse>(p1);
        CardModel darkShackles = room.CombatState.CreateCard<DarkShackles>(p1);

        Assert(strike.IsValidTarget(activeCar.ShadowCreature), "Single-target Attack CAN target active parallel car");
        Assert(!strike.IsValidTarget(inactiveCar.ShadowCreature), "Single-target Attack CANNOT target inactive parallel car");
        Assert(!aoeAttack.IsValidTarget(activeCar.ShadowCreature), "AoE Attack CANNOT target active parallel car");
        Assert(!darkShackles.IsValidTarget(activeCar.ShadowCreature), "Skill/Debuff CANNOT target active parallel car");

        // Verify native MultiAttackIntent (2x2 base; 2x3 on DeadlyEnemies)
        Assert(activeCar.PropMonster.NextMove != null, "Active parallel car initialized NextMove");
        MultiAttackIntent mgIntent = activeCar.PropMonster.NextMove!.Intents.OfType<MultiAttackIntent>().Single();
        Assert(mgIntent.Repeats == 2, $"Base machine gun intent repeats == 2 (got {mgIntent.Repeats})");
        Assert(mgIntent.GetTotalDamage([p1.Creature], activeCar.ShadowCreature) == 4, "Base machine gun intent total damage == 4 (2x2)");

        // Execute enemy turn gunfire during peaceful Ticket Inspector check -> must hold fire!
        int p1HpBefore = p1.Creature.CurrentHp;
        int p2HpBefore = p2.Creature.CurrentHp;
        int shotsFiredCount = 0;
        session.ParallelCarShotFired += (_, _, _) => shotsFiredCount++;

        await ThingsJourneyPropRegistry.ExecuteParallelTrainEnemyTurnAsync(room.CombatState);
        Assert(shotsFiredCount == 0 && p1.Creature.CurrentHp == p1HpBefore && p2.Creature.CurrentHp == p2HpBefore,
            "Parallel car holds fire while Ticket Inspector inspection is still peaceful");

        // Provoke Ticket Inspector -> enemy turn fires exact 2x2 damage + Block absorption!
        await ((ThingsTicketInspector)realEnemy.Monster!).OnProvokedAsync();
        await CreatureCmd.GainBlock(p1.Creature, 2m, ValueProp.Move, null);

        await ThingsJourneyPropRegistry.ExecuteParallelTrainEnemyTurnAsync(room.CombatState);
        Assert(shotsFiredCount == 2, $"Enemy turn fired exactly 2 machine-gun shots (got {shotsFiredCount})");
        Assert(p1.Creature.Block == 0 && p1.Creature.CurrentHp == p1HpBefore - 2, $"P1 with 2 Block took 2 HP from 2x2 volley (lost {p1HpBefore - p1.Creature.CurrentHp})");
        Assert(p2.Creature.CurrentHp == p2HpBefore - 4, $"Unblocked P2 took exact 4 HP from 2x2 volley (lost {p2HpBefore - p2.Creature.CurrentHp})");

        // Verify Ascension DeadlyEnemies scaling (2x3 = 6 total dmg)
        int deadlyAscension = (int)AscensionLevel.DeadlyEnemies;
        typeof(RunManager).GetProperty("AscensionManager")!.SetValue(RunManager.Instance, ProbeRuntimeApi.Ascension(deadlyAscension));
        Assert(activeCar.PropMonster.MachineGunHitCount == 3, $"DeadlyEnemies scales machine gun to 2x3 (got {activeCar.PropMonster.MachineGunHitCount})");
        Assert(mgIntent.Repeats == 3, "MultiAttackIntent dynamically reflects DeadlyEnemies 2x3");
        typeof(RunManager).GetProperty("AscensionManager")!.SetValue(RunManager.Instance, ProbeRuntimeApi.Ascension(0));

        // Break active car -> must NOT set WasTargetKilled, must drop GoldPouch (12..20), set 1-2 turn cooldown!
        int wreckedCarIndex = activeCar.ParallelCarIndex;
        int wreckEvents = 0;
        int switchEvents = 0;
        int lastCooldown = -1;
        int switchedToIndex = -1;
        session.ParallelCarWrecked += (_, _, cd) =>
        {
            wreckEvents++;
            lastCooldown = cd;
        };
        session.ParallelCarSwitched += (newIdx, _) =>
        {
            switchEvents++;
            switchedToIndex = newIdx;
        };

        DamageResult wreckHit = (await CreatureCmd.Damage(
            new ThrowingPlayerChoiceContext(),
            activeCar.ShadowCreature,
            999m,
            ValueProp.Move,
            p1.Creature,
            strike,
            null)).Single();

        Assert(!wreckHit.WasTargetKilled, "Wrecking parallel car forces WasTargetKilled == false (no Fatal procs)");
        Assert(activeCar.IsBroken && !activeCar.PropMonster.IsActiveTarget, "Wrecked car marked broken & untargetable");
        Assert(wreckEvents == 1, "ParallelCarWrecked event fired");
        Assert(lastCooldown is 1 or 2, $"Wreck switch cooldown deterministically 1 or 2 turns (got {lastCooldown})");
        Assert(session.ActiveParallelCarProp == null && session.IsSwitchingParallelCar, "Train enters silent cooldown while wrecked");
        Assert(session.Pickups.Count == 1 && session.Pickups[0].Kind == JourneyFloorPickupKind.GoldPouch, "Wrecked car dropped guaranteed GoldPouch");
        Assert(session.Pickups[0].GoldAmount is >= 12 and <= 20, $"GoldPouch in 12..20 range (got {session.Pickups[0].GoldAmount})");

        // Tick enemy turn(s) through the 1-2 turn cooldown: ZERO gunfire during cooldown, then switches to undamaged car!
        for (int turn = 0; turn < lastCooldown; turn++)
        {
            int p2HpTurn = p2.Creature.CurrentHp;
            await ThingsJourneyPropRegistry.ExecuteParallelTrainEnemyTurnAsync(room.CombatState);
            Assert(p2.Creature.CurrentHp == p2HpTurn, $"Turn {turn + 1}/{lastCooldown} of cooldown deals 0 machine-gun damage");
        }

        Assert(switchEvents == 1, "ParallelCarSwitched fired after cooldown elapsed");
        Assert(switchedToIndex >= 0 && switchedToIndex != wreckedCarIndex, $"Switched to a different undamaged car ({switchedToIndex} != {wreckedCarIndex})");
        ThingsPropInstance secondCar = session.ActiveParallelCarProp!;
        Assert(secondCar != null && secondCar.ParallelCarIndex == switchedToIndex && !secondCar.IsBroken, "Newly aligned car is active and intact");
        Assert(strike.IsValidTarget(secondCar!.ShadowCreature), "Single-target Attack can target newly aligned car");

        // Next enemy turn resumes firing from the newly aligned carriage!
        int p2BeforeSecondVolley = p2.Creature.CurrentHp;
        await ThingsJourneyPropRegistry.ExecuteParallelTrainEnemyTurnAsync(room.CombatState);
        Assert(p2.Creature.CurrentHp == p2BeforeSecondVolley - 4, "Newly aligned car fires 2x2 machine-gun volley on next enemy turn");

        // Destroy ALL remaining 5 carriages in sequence; verify it NEVER revisits a wrecked car & goes permanently silent after car 6!
        var brokenIndices = new HashSet<int> { wreckedCarIndex };
        while (session.HasUndamagedParallelCar)
        {
            ThingsPropInstance current = session.ActiveParallelCarProp!;
            Assert(!brokenIndices.Contains(current.ParallelCarIndex), $"Never switched back to already-wrecked car {current.ParallelCarIndex}");
            await CreatureCmd.Damage(new ThrowingPlayerChoiceContext(), current.ShadowCreature, 999m, ValueProp.Move, p1.Creature, strike, null);
            brokenIndices.Add(current.ParallelCarIndex);

            int cd = session.ParallelSwitchCooldownTurns;
            for (int t = 0; t < cd; t++)
                await ThingsJourneyPropRegistry.ExecuteParallelTrainEnemyTurnAsync(room.CombatState);
        }

        Assert(brokenIndices.Count == 6, "Destroyed all 6 carriages of the parallel consist");
        Assert(session.Pickups.Count == 6, "All 6 wrecked carriages dropped GoldPouches");
        Assert(session.ActiveParallelCarProp == null && session.ParallelSwitchCooldownTurns == 0, "All-wrecked consist has no active car and 0 cooldown");

        int p2HpAfterAllWrecked = p2.Creature.CurrentHp;
        await ThingsJourneyPropRegistry.ExecuteParallelTrainEnemyTurnAsync(room.CombatState);
        await ThingsJourneyPropRegistry.ExecuteParallelTrainEnemyTurnAsync(room.CombatState);
        Assert(p2.Creature.CurrentHp == p2HpAfterAllWrecked, "All-wrecked train stays permanently silent on future enemy turns");

        // Victory auto-collect gathers all 6 dropped Gold Pouches cleanly!
        int goldBeforeAllCollect = p1.Gold;
        int expectedGold = session.Pickups.Sum(static pk => pk.GoldAmount);
        await ThingsJourneyPropRegistry.CollectRemainingGoldOnVictoryAsync(room.CombatState);
        Assert(p1.Gold == goldBeforeAllCollect + expectedGold, $"Victory auto-collect granted all 6 wrecked car GoldPouches (+{expectedGold}g)");

        DeactivateSyntheticCombat();
    }

    private async Task VerifyLayoutAvoidanceShakeAndRendersAsync(string outputDir)
    {
        var view = new SubViewport
        {
            Size = new Vector2I(1920, 1080),
            Disable3D = true,
            RenderTargetUpdateMode = SubViewport.UpdateMode.Always,
        };
        AddChild(view);
        GetTree().Root.Size = view.Size;

        // Realistic 1920x1080 4-player + 2-enemy exclusion hitboxes matching STS2 combat layout
        Rect2[] standardCombatExclusions =
        [
            new(175f, 520f, 155f, 225f), // Player 1
            new(355f, 540f, 155f, 225f), // Player 2
            new(535f, 560f, 155f, 225f), // Player 3
            new(1140f, 430f, 220f, 310f), // Enemy 1
            new(1425f, 445f, 230f, 300f), // Enemy 2
        ];

        Rect2[] sunMoonPartyExclusions =
        [
            new(610f, 535f, 145f, 215f),
            new(795f, 535f, 145f, 215f),
            new(980f, 535f, 145f, 215f),
            new(1165f, 535f, 145f, 215f),
        ];

        // Render 1 (V4): Corridor Intact Daylight — Non-Cartoon STS2 Cultist & Slime Boss Portraits + New Arched Stone Shrine, Gargoyle Plinth & Stone Lectern!
        await VerifyAndRenderSceneAsync(
            view,
            "journey_corridor_01",
            JourneyPropSceneKind.CorridorIntact,
            standardCombatExclusions,
            [
                ThingsJourneyPropCatalog.FindById("corridor_painting_cultist")!,
                ThingsJourneyPropCatalog.FindById("corridor_painting_slime_boss")!,
                ThingsJourneyPropCatalog.FindById("corridor_stone_arch_shrine")!,
                ThingsJourneyPropCatalog.FindById("corridor_gargoyle_plinth")!,
                ThingsJourneyPropCatalog.FindById("corridor_stone_lectern")!,
            ],
            Path.Combine(outputDir, "render_v4_corridor01_gallery_arch.png"),
            showDeepBlueBarSample: true,
            testCarriageShake: false,
            corridorMood: JourneySkyMood.Daylight);

        // Render 2 (V4): Corridor Worn 01 Dusk — New Corrupt Heart Portrait + Weathered Spire Tapestry + Full-Scale Spire Obelisk & Stone Brazier under Sunset Glow!
        await VerifyAndRenderSceneAsync(
            view,
            "journey_corridor_worn_01",
            JourneyPropSceneKind.CorridorWorn,
            standardCombatExclusions,
            [
                ThingsJourneyPropCatalog.FindById("corridor_painting_heart")!,
                ThingsJourneyPropCatalog.FindById("corridor_banner_spire")!,
                ThingsJourneyPropCatalog.FindById("corridor_spire_obelisk")!,
                ThingsJourneyPropCatalog.FindById("corridor_stone_brazier")!,
            ],
            Path.Combine(outputDir, "render_v4_corridor_worn_dusk_arch.png"),
            showDeepBlueBarSample: false,
            testCarriageShake: false,
            corridorMood: JourneySkyMood.Dusk);

        // Render 3 (V4): Corridor Ruined 01 Starry Night — Non-Cartoon Lagavulin Oil Painting + Full-Scale Spire Obelisk + Springwater Amphora (100% clear of rubble/armillary!)
        await VerifyAndRenderSceneAsync(
            view,
            "journey_corridor_ruined_01",
            JourneyPropSceneKind.CorridorRuined,
            [
                new(175f, 520f, 155f, 225f),
                new(355f, 540f, 155f, 225f),
                new(1460f, 445f, 220f, 300f),
            ],
            [
                ThingsJourneyPropCatalog.FindById("corridor_painting_lagavulin")!,
                ThingsJourneyPropCatalog.FindById("corridor_spire_obelisk")!,
                ThingsJourneyPropCatalog.FindById("corridor_stone_amphora")!,
            ],
            Path.Combine(outputDir, "render_v4_corridor_ruined01_arch.png"),
            showDeepBlueBarSample: false,
            testCarriageShake: false,
            corridorMood: JourneySkyMood.StarryNight);

        // Render 4 (V4): Corridor Ruined 02 Starry Night — Weathered Spire Tapestry + Gargoyle Plinth + Broken Balustrade 100% clear of left collapsed column!
        await VerifyAndRenderSceneAsync(
            view,
            "journey_corridor_ruined_02",
            JourneyPropSceneKind.CorridorRuined,
            [
                new(175f, 520f, 155f, 225f),
                new(355f, 540f, 155f, 225f),
                new(1480f, 455f, 210f, 290f),
            ],
            [
                ThingsJourneyPropCatalog.FindById("corridor_banner_spire")!,
                ThingsJourneyPropCatalog.FindById("corridor_gargoyle_plinth")!,
                ThingsJourneyPropCatalog.FindById("corridor_broken_balustrade")!,
            ],
            Path.Combine(outputDir, "render_v4_corridor_ruined02_arch.png"),
            showDeepBlueBarSample: false,
            testCarriageShake: false,
            corridorMood: JourneySkyMood.StarryNight);

        // Render 5 (V4): Train Intact — Window-Harmonious Neow, Spire Chart & Time Eater Portraits + Brass Steam Radiator, Velvet Bench, Brass Clock Pillar & Window Dining Table!
        await VerifyAndRenderSceneAsync(
            view,
            "journey_train_intact",
            JourneyPropSceneKind.TrainIntact,
            standardCombatExclusions,
            [
                ThingsJourneyPropCatalog.FindById("train_painting_whale")!,
                ThingsJourneyPropCatalog.FindById("train_painting_spire_map")!,
                ThingsJourneyPropCatalog.FindById("train_painting_time_eater")!,
                ThingsJourneyPropCatalog.FindById("train_steam_radiator")!,
                ThingsJourneyPropCatalog.FindById("train_velvet_bench")!,
                ThingsJourneyPropCatalog.FindById("train_brass_clock_pillar")!,
            ],
            Path.Combine(outputDir, "render_v4_train_intact_gallery_arch.png"),
            showDeepBlueBarSample: true,
            testCarriageShake: true);

        // Render 6 (V4): Train Ruined — Bent Carriage Railing + Front Fare Box + Brass Luggage Stand + Steam Radiator!
        await VerifyAndRenderSceneAsync(
            view,
            "journey_train_ruined",
            JourneyPropSceneKind.TrainRuined,
            standardCombatExclusions,
            [
                ThingsJourneyPropCatalog.FindById("train_iron_railing_post")!,
                ThingsJourneyPropCatalog.FindById("train_fare_box")!,
                ThingsJourneyPropCatalog.FindById("train_luggage_rack_stand")!,
                ThingsJourneyPropCatalog.FindById("train_steam_radiator")!,
            ],
            Path.Combine(outputDir, "render_v4_train_ruined_arch.png"),
            showDeepBlueBarSample: false,
            testCarriageShake: true);

        // Render 7 (V4): Sun & Moon Boss Blood Moon — Bent Railing, Steam Radiator, Brass Clock Pillar & Dynamo Lamp under Blood Sun lighting!
        await VerifyAndRenderSceneAsync(
            view,
            "things_sun_and_moon_boss_encounter",
            JourneyPropSceneKind.SunAndMoonRuinedTrain,
            sunMoonPartyExclusions,
            [
                ThingsJourneyPropCatalog.FindById("train_iron_railing_post")!,
                ThingsJourneyPropCatalog.FindById("train_steam_radiator")!,
                ThingsJourneyPropCatalog.FindById("train_brass_clock_pillar")!,
                ThingsJourneyPropCatalog.FindById("train_dynamo_lamp")!,
            ],
            Path.Combine(outputDir, "render_v4_sun_and_moon_arch.png"),
            showDeepBlueBarSample: false,
            testCarriageShake: true,
            sunMoonBloodMix: 0.72f);

        // Render 8 & 9 (V5): Armed Parallel Forest Train — Intact rooftop machine gun + vanilla 2x3 intent + deep-blue HP bar,
        // AND Wrecked/Charred Car 1 (blown-off turret stump + dark smoke + deck Gold Pouch) coupled beside firing Car 2 tracers!
        await VerifyAndRenderArmedParallelTrainAsync(view, outputDir);

        view.QueueFree();
    }

    private async Task VerifyAndRenderArmedParallelTrainAsync(SubViewport view, string outputDir)
    {
        var assets = new BackgroundAssets("journey_train_parallel_forest_open_deck", new Rng(909UL));
        NCombatBackground bgInstance = NCombatBackground.Create(assets);
        bgInstance.Position = new Vector2(960f, 540f);
        float scale = (1080f / 1296f) * NThingsBackgroundViewportFitter.OverscanMargin;
        bgInstance.Scale = new Vector2(scale, scale);
        view.AddChild(bgInstance);

        NJourneyTrainBackground? train = bgInstance as NJourneyTrainBackground ?? FindNode<NJourneyTrainBackground>(bgInstance);
        Assert(train != null, "Loaded NJourneyTrainBackground for journey_train_parallel_forest_open_deck");

        train!.SetParallelAutoChoreography(false);
        train.SetDeterministicState(2.4f, 0.35f);
        train.SetDeterministicParallelState(NJourneyTrainBackground.ParallelTrainMotionState.Matching, carPositionIndex: 1.0f, effectIntensity: 0.0f);
        train.RefreshBindingsAndApply();

        await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
        await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);

        NJourneyPropLayer? propLayer = FindPropLayer(bgInstance);
        Assert(propLayer != null && propLayer.SceneKind == JourneyPropSceneKind.TrainParallelForest,
            $"Parallel Forest Train mounts NJourneyPropLayer with TrainParallelForest (got {propLayer?.SceneKind})");

        // Verify PURE 2D cylindrical turntable aiming accuracy across far-left, standard-1P, dead-front, AND front-right player positions!
        Vector2[] aimCheckTargets =
        [
            new(-740f, 135f), // Far-left 4P P1 -> front-left cylindrical yaw (~-60 deg)
            new(-460f, 145f), // Standard 1P chest -> front-left cylindrical yaw (~-47 deg)
            new(0f, 155f),    // Dead-center foreground deck -> dead-front cylindrical yaw (~0 deg staring at camera!)
            new(360f, 145f),  // Right-side target -> front-right cylindrical yaw (~+40 deg)
        ];
        foreach (Vector2 targetPos in aimCheckTargets)
        {
            Vector3 fwdVec = train.AimParallelTurretAtRoomPos(1, targetPos, snapImmediate: true, recoilNorm: 0.0f);
            Vector2 trunnionPos = train.GetParallelTurretTrunnionRoomPos(1);
            Vector2 barrelDir2D = train.GetParallelTurretBarrelDirectionRoom(1);
            Vector2 idealDir2D = (targetPos - trunnionPos).Normalized();
            float aimDot2D = barrelDir2D.Dot(idealDir2D);
            Assert(aimDot2D > 0.998f, $"2D cylindrical barrel direction matches exact 2D screen target ray to {targetPos} (dot2D={aimDot2D:F5})");
            Assert(fwdVec.Z > 0.40f, $"2D cylindrical turret genuinely turns FORWARD toward foreground deck (+Z={fwdVec.Z:F3}) for {targetPos}");
            Assert(fwdVec.Y < -0.10f, $"2D cylindrical turret pitches DOWNWARD (-Y={fwdVec.Y:F3}) for {targetPos}");
        }

        // Render V7A (Close-up 8-angle 360-degree pure 2D cylindrical turntable showcase!)
        await RenderTurret2DTurntableAuditAsync(view, Path.Combine(outputDir, "render_v7_turret_2d_turntable_audit.png"));

        // Render V7B: Intact Armed Car 1 with pure 2D cylindrical turret rotated front-left facing foreground player deck,
        // crimson lock-on beam from exact projected 2D muzzle, real vanilla 2x3 intent, and deep-blue 34/46 HP bar!
        ThingsJourneyPropSpec car1Spec = ThingsJourneyPropCatalog.ParallelTrainCars[1];
        train.SetDeterministicParallelCarVisualState(1, damageRatio: 0.25f, wreckedProgress: 0.0f, targetHighlight: 0.85f);
        train.AimParallelTurretAtRoomPos(1, new Vector2(-480f, 145f), snapImmediate: true, recoilNorm: 0.0f, aimGlintNorm: 0.55f);

        Vector2 trunnionRoomPos = train.GetParallelTurretTrunnionRoomPos(1);
        Transform2D bgToViewport = train.GetGlobalTransformWithCanvas();
        Vector2 intentScreen = bgToViewport * (trunnionRoomPos + new Vector2(-132f, -44f));
        Vector2 hpBarScreen = bgToViewport * new Vector2(0f, -261f);

        Control? sampleIntent = BuildSampleMultiAttackIntent(car1Spec, intentScreen);
        Control? sampleHpBar = BuildSampleParallelHealthBar(car1Spec, hpBarScreen, currentHp: 34, maxHp: 46);
        if (sampleIntent != null)
            view.AddChild(sampleIntent);
        if (sampleHpBar != null)
            view.AddChild(sampleHpBar);

        await CaptureAsync(view, Path.Combine(outputDir, "render_v7_parallel_train_2d_armed_intact.png"));

        sampleIntent?.QueueFree();
        sampleHpBar?.QueueFree();
        await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);

        // Render V7C: Multi-angle 2D cylindrical rotation contrast across 3 visible carriages:
        // Car 0 (left) patrolling in classic side-profile (-84 deg), Car 1 (center) rotated steep front-left
        // locked onto foreground deck with crimson laser, Car 2 (right) rotated front-right (+38 deg)!
        train.SetDeterministicParallelCarVisualState(1, damageRatio: 0.0f, wreckedProgress: 0.0f, targetHighlight: 0.0f);
        train.SetDeterministicParallelTurret2DAngles(0, yawDeg: -84.0f, pitchDownDeg: 10.0f);
        train.AimParallelTurretAtRoomPos(1, new Vector2(-280f, 150f), snapImmediate: true, recoilNorm: 0.0f, aimGlintNorm: 0.55f);
        train.SetDeterministicParallelTurret2DAngles(2, yawDeg: 38.0f, pitchDownDeg: 26.0f, lampAlert: 0.65f);
        await CaptureAsync(view, Path.Combine(outputDir, "render_v7_parallel_train_2d_rotation_angles.png"));

        // Render V7D: Wrecked charred Car 1 (blown-off stump + Gold Pouch dropped on deck) sliding left beside
        // intact Car 2 whose 2D cylindrical turret rotated forward toward our deck firing muzzle flash + tracer!
        train.SetDeterministicParallelState(NJourneyTrainBackground.ParallelTrainMotionState.Accelerating, carPositionIndex: 1.56f, effectIntensity: 0.85f);
        train.SetDeterministicParallelCarVisualState(1, damageRatio: 1.0f, wreckedProgress: 1.0f, targetHighlight: 0.0f);
        train.SetDeterministicParallelCarVisualState(2, damageRatio: 0.0f, wreckedProgress: 0.0f, targetHighlight: 0.0f);
        train.TriggerPreviewMachineGunVolley(
            2,
            [
                new Vector2(-460f, 145f),
                new Vector2(-460f, 145f),
            ],
            tracerProgress: 0.54f);

        var droppedGold = new ThingsFloorPickupInstance
        {
            PickupId = 99,
            SourcePropSlotIndex = 1,
            Kind = JourneyFloorPickupKind.GoldPouch,
            GoldAmount = 18,
        };
        propLayer!.SpawnFloorPickupAt(droppedGold, new Vector2(145f, 118f), startHeightPx: 18f);

        await CaptureAsync(view, Path.Combine(outputDir, "render_v7_parallel_train_2d_firing_and_wrecked.png"));

        bgInstance.QueueFree();
        await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
    }

    private async Task RenderTurret2DTurntableAuditAsync(SubViewport view, string outputPngPath)
    {
        var board = new Control
        {
            Name = "Turret2DTurntableBoard",
            Size = new Vector2(1920f, 1080f),
            ZAsRelative = false,
            ZIndex = 40,
        };
        board.AddChild(new ColorRect
        {
            Size = new Vector2(1920f, 1080f),
            Color = new Color(0.11f, 0.15f, 0.16f, 1.0f),
        });

        (string Title, float Yaw, float Pitch, float Flash, float Alert)[] poses =
        [
            ("Yaw -90° (Left Side Profile)", -90f, 10f, 0.0f, 0.15f),
            ("Yaw -55° (Front-Left P1)", -55f, 22f, 0.0f, 0.55f),
            ("Yaw -25° (Steep Front-Left)", -25f, 28f, 0.0f, 0.90f),
            ("Yaw 0° (DEAD FRONT + Firing!)", 0f, 24f, 0.95f, 1.00f),
            ("Yaw +30° (Front-Right)", 30f, 24f, 0.0f, 0.70f),
            ("Yaw +65° (Right-Front)", 65f, 18f, 0.0f, 0.35f),
            ("Yaw +90° (Right Profile)", 90f, 10f, 0.0f, 0.15f),
            ("Yaw +145° (Rear 3/4 Hatch/Drum)", 145f, 8f, 0.0f, 0.15f),
        ];

        for (int i = 0; i < poses.Length; i++)
        {
            int col = i % 4;
            int row = i / 4;
            float tileX = 48f + col * 462f;
            float tileY = 56f + row * 504f;

            var tile = new ColorRect
            {
                Position = new Vector2(tileX, tileY),
                Size = new Vector2(438f, 466f),
                Color = new Color(0.16f, 0.21f, 0.21f, 1.0f),
            };
            board.AddChild(tile);

            // Simulated train roof steel deck line under each 2D cylindrical turret pedestal
            tile.AddChild(new ColorRect
            {
                Position = new Vector2(16f, 336f),
                Size = new Vector2(406f, 30f),
                Color = new Color(0.28f, 0.32f, 0.35f, 1.0f),
            });

            var turret = new NParallelTurret2D
            {
                Position = new Vector2(219f, 340f),
                Scale = new Vector2(1.22f, 1.22f),
            };
            tile.AddChild(turret);
            turret.EnsureBuilt();
            turret.SetTargetAngles(poses[i].Yaw, poses[i].Pitch, snapImmediate: true);
            turret.SetDeterministicFx(
                recoilNorm: poses[i].Flash > 0.1f ? 0.55f : 0.0f,
                muzzleFlashNorm: poses[i].Flash,
                lampAlert: poses[i].Alert,
                barrelHeat: poses[i].Flash > 0.1f ? 0.90f : 0.0f);
            turret.SetLightingAndDamageState(2.4f, 0.78f, 0.0f, 0.0f, 0.0f, poses[i].Alert);

            var lbl = new Label
            {
                Text = poses[i].Title,
                Position = new Vector2(18f, 14f),
                Modulate = new Color(0.95f, 0.92f, 0.80f, 1.0f),
            };
            tile.AddChild(lbl);
        }

        view.AddChild(board);
        await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
        await CaptureAsync(view, outputPngPath);
        board.QueueFree();
        await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
    }

    private static Control? BuildSampleMultiAttackIntent(ThingsJourneyPropSpec carSpec, Vector2 screenPos)
    {
        PackedScene? intentScene = ResourceLoader.Load<PackedScene>("res://scenes/combat/intent.tscn");
        if (intentScene == null)
            return null;

        var propMonster = (ThingsCombatPropMonster)ModelDb.Monster<ThingsCombatPropMonster>().ToMutable();
        propMonster.ConfigureProp(carSpec);
        var shadow = new Creature(propMonster, CombatSide.Enemy, null);
        propMonster.InitializeParallelTrainMoveState();
        MultiAttackIntent intent = propMonster.NextMove!.Intents.OfType<MultiAttackIntent>().Single();

        Control intentNode = intentScene.Instantiate<Control>();
        intentNode.Position = screenPos;
        intentNode.ZAsRelative = false;
        intentNode.ZIndex = 10;

        intentNode.TreeEntered += () =>
        {
            Callable.From(() =>
            {
                if (!GodotObject.IsInstanceValid(intentNode))
                    return;

                Sprite2D? sprite = intentNode.GetNodeOrNull<Sprite2D>("%Intent");
                MegaRichTextLabel? valueLabel = intentNode.GetNodeOrNull<MegaRichTextLabel>("%Value");
                Control? holder = intentNode.GetNodeOrNull<Control>("%IntentHolder");
                if (holder != null)
                    holder.Modulate = Colors.White;

                string framePath = IntentAnimData.GetAnimationFrame(IntentAnimData.attack1, 0);
                Texture2D? iconTex = ResourceLoader.Load<Texture2D>(framePath);
                if (sprite != null && iconTex != null)
                    sprite.Texture = iconTex;

                if (valueLabel != null)
                    valueLabel.Text = intent.GetIntentLabel([], shadow).GetFormattedText();
            }).CallDeferred();
        };

        return intentNode;
    }

    private static Control? BuildSampleParallelHealthBar(ThingsJourneyPropSpec carSpec, Vector2 screenPos, int currentHp, int maxHp)
    {
        PackedScene? stateDisplayScene = ResourceLoader.Load<PackedScene>("res://scenes/combat/creature_state_display.tscn");
        if (stateDisplayScene == null)
            return null;

        var propMonster = (ThingsCombatPropMonster)ModelDb.Monster<ThingsCombatPropMonster>().ToMutable();
        propMonster.ConfigureProp(carSpec);
        var shadow = new Creature(propMonster, CombatSide.Enemy, null);
        shadow.SetMaxHpInternal(maxHp);
        shadow.SetCurrentHpInternal(currentHp);

        NCreatureStateDisplay display = stateDisplayScene.Instantiate<NCreatureStateDisplay>();
        display.Position = screenPos;
        display.ZAsRelative = false;
        display.ZIndex = 10;

        display.TreeEntered += () =>
        {
            Callable.From(() =>
            {
                if (!GodotObject.IsInstanceValid(display))
                    return;
                display.SetCreature(shadow);
                var dummyBounds = new Control
                {
                    GlobalPosition = screenPos + new Vector2(-115f, -150f),
                    Size = new Vector2(230f, 150f),
                };
                display.SetCreatureBounds(dummyBounds);
                display.Modulate = Colors.White;
                display.Visible = true;
                display.ShowNameplate();
            }).CallDeferred();
        };

        return display;
    }

    private async Task VerifyAndRenderSceneAsync(
        SubViewport view,
        string bgId,
        JourneyPropSceneKind sceneKind,
        Rect2[] exclusionRects,
        ThingsJourneyPropSpec[] previewSpecs,
        string outputPngPath,
        bool showDeepBlueBarSample,
        bool testCarriageShake,
        JourneySkyMood corridorMood = JourneySkyMood.Daylight,
        float sunMoonBloodMix = 0.0f)
    {
        var assets = new BackgroundAssets(bgId, new Rng(501UL));
        NCombatBackground bgInstance = NCombatBackground.Create(assets);
        bgInstance.Position = new Vector2(960f, 540f);
        float scale = (1080f / 1296f) * NThingsBackgroundViewportFitter.OverscanMargin;
        bgInstance.Scale = new Vector2(scale, scale);
        view.AddChild(bgInstance);

        if (bgInstance is NJourneyCorridorBackground corridor)
        {
            corridor.SetMood(corridorMood, instant: true);
            corridor.RefreshBindingsAndApply();
        }
        else if (bgInstance is NJourneyTrainBackground train)
        {
            train.SetDeterministicState(2.4f, 0.35f);
            train.RefreshBindingsAndApply();
        }
        else if (FindNode<NSunAndMoonBossBackground>(bgInstance) is { } sunMoon)
        {
            sunMoon.SetDeterministicVisualState(timeSec: 2.4f, travelOffset: 0.35f, moonRise: 1.0f, bloodMoon: sunMoonBloodMix, luminance: sunMoonBloodMix > 0.1f ? 2.1f : 1.0f);
        }

        await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
        await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);

        NJourneyPropLayer? propLayer = FindPropLayer(bgInstance);
        Assert(propLayer != null, $"NJourneyPropLayer mounted automatically on {bgId}");

        // 1. Stress-test 25 deterministic seeds for 0px overlap against monster/player/HUD hitboxes AND background rubble/obstacle zones!
        IReadOnlyList<Rect2> bgObstacles = ThingsJourneyPropCatalog.GetBackgroundObstacles(sceneKind, propLayer!.CorridorLayout);
        Transform2D layerXform = propLayer.GetGlobalTransform();
        var globalObstacleRects = new List<Rect2>(bgObstacles.Count);
        foreach (Rect2 obs in bgObstacles)
        {
            Vector2 p0 = layerXform * obs.Position;
            Vector2 p1 = layerXform * obs.End;
            globalObstacleRects.Add(new Rect2(
                MathF.Min(p0.X, p1.X),
                MathF.Min(p0.Y, p1.Y),
                MathF.Abs(p1.X - p0.X),
                MathF.Abs(p1.Y - p0.Y)));
        }

        for (uint seed = 100u; seed < 125u; seed++)
        {
            List<Rect2> placed = propLayer.PopulatePreviewProps(sceneKind, seed, exclusionRects);
            for (int i = 0; i < placed.Count; i++)
            {
                for (int e = 0; e < exclusionRects.Length; e++)
                {
                    Assert(!placed[i].Intersects(exclusionRects[e]),
                        $"Seed {seed} on {sceneKind}: prop {i} {placed[i]} overlapped exclusion {e} {exclusionRects[e]}");
                }
                for (int o = 0; o < globalObstacleRects.Count; o++)
                {
                    Assert(!placed[i].Intersects(globalObstacleRects[o]),
                        $"Seed {seed} on {sceneKind} ({propLayer.CorridorLayout}): prop {i} {placed[i]} overlapped background obstacle {o} {globalObstacleRects[o]}");
                }
                for (int j = i + 1; j < placed.Count; j++)
                {
                    Assert(!placed[i].Intersects(placed[j]),
                        $"Seed {seed} on {sceneKind}: prop {i} overlapped prop {j}");
                }
            }

            if (sceneKind is JourneyPropSceneKind.TrainRuined or JourneyPropSceneKind.SunAndMoonRuinedTrain)
            {
                Assert(propLayer.PropNodes.All(p => p.PropSpec?.Id != "train_velvet_bench"), "Velvet bench excluded from Ruined Train");
                Assert(propLayer.PropNodes.All(p => p.PropSpec?.Id != "train_dining_booth_table"), "Window dining table excluded from Ruined Train");
                Assert(propLayer.PropNodes.All(p => p.PropSpec?.IsWallMounted != true), "Intact Train wall art excluded from Ruined Train");
            }
            if (sceneKind == JourneyPropSceneKind.TrainIntact)
            {
                Assert(propLayer.PropNodes.All(p => p.PropSpec?.Id != "train_iron_railing_post"), "Bent railing excluded from Intact Train");
            }
        }

        // 2. Populate curated beauty preview with sample pickups and verify live shader lighting & cast shadows!
        propLayer!.PopulatePreviewProps(sceneKind, 777u, exclusionRects, previewSpecs, spawnSamplePickups: true);
        Assert(propLayer.PropNodes.Count >= 2, $"Curated preview placed props on {sceneKind} (count={propLayer.PropNodes.Count})");
        foreach (NJourneyPropNode pn in propLayer.PropNodes)
        {
            Assert(pn.HasDynamicLightingMaterial, $"Prop {pn.PropSpec?.Id} bound to journey_prop_lighting.gdshader");
            Assert(pn.HasDynamicCastShadow, $"Prop {pn.PropSpec?.Id} bound to journey_actor_shadow.gdshader");
        }
        GD.Print($"PREVIEW [{sceneKind}] placed: " + string.Join(", ", propLayer.PropNodes.Select(p => $"{p.PropSpec?.Id}@({p.Position.X:F0},{p.Position.Y:F0})")));

        // 3. Test motion & shake sync 1:1 with CarriageMotionRoot!
        if (testCarriageShake && propLayer.GetParent() is Control motionRoot)
        {
            await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
            NJourneyPropNode firstProp = propLayer.PropNodes[0];
            Vector2 beforePropGlobal = firstProp.GlobalPosition;
            Vector2? beforePickupGlobal = propLayer.PickupNodes.Count > 0 ? propLayer.PickupNodes[0].GlobalPosition : null;

            Vector2 origPos = motionRoot.Position;
            motionRoot.Position = origPos + new Vector2(18f, -12f);

            // Sample synchronously before background _Process resets deterministic timeSec on next frame!
            Vector2 afterPropGlobal = firstProp.GlobalPosition;
            float movedDist = afterPropGlobal.DistanceTo(beforePropGlobal);
            Assert(movedDist > 12f, $"Prop synced with CarriageMotionRoot shake/sway (moved {movedDist:F1}px)");

            if (beforePickupGlobal.HasValue && propLayer.PickupNodes.Count > 0)
            {
                float pickupMoved = propLayer.PickupNodes[0].GlobalPosition.DistanceTo(beforePickupGlobal.Value);
                Assert(MathF.Abs(pickupMoved - movedDist) < 2.0f, $"Floor pickup synced 1:1 with motion root ({pickupMoved:F1}px vs {movedDist:F1}px)");
            }

            motionRoot.Position = origPos;
        }

        // 4. Optional live deep-blue vanilla HP bar visual sample overlay on the first prop!
        Control? sampleBar = null;
        if (showDeepBlueBarSample && propLayer.PropNodes.Count > 0)
        {
            sampleBar = BuildSampleDeepBlueHealthBar(propLayer.PropNodes[0]);
            if (sampleBar != null)
                view.AddChild(sampleBar);
        }

        // 5. Render clean 1920x1080 screenshot
        await CaptureAsync(view, outputPngPath);

        sampleBar?.QueueFree();
        bgInstance.QueueFree();
        await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
    }

    /// <summary>
    /// Instantiates the REAL vanilla <c>NHealthBar</c> scene on a detached prop <see cref="Creature"/>
    /// to visually confirm our <see cref="STS2_Things.Hooks.JourneyPropDeepBlueHealthBarPatch"/> renders
    /// the exact vanilla HP bar frame with deep-blue fill and navy text outline!
    /// </summary>
    private static Control? BuildSampleDeepBlueHealthBar(NJourneyPropNode propNode)
    {
        if (propNode.PropSpec == null)
            return null;

        PackedScene? stateDisplayScene = ResourceLoader.Load<PackedScene>("res://scenes/combat/creature_state_display.tscn");
        if (stateDisplayScene == null)
            return null;

        var propMonster = (ThingsCombatPropMonster)ModelDb.Monster<ThingsCombatPropMonster>().ToMutable();
        propMonster.ConfigureProp(propNode.PropSpec);
        var shadow = new Creature(propMonster, CombatSide.Enemy, null);
        shadow.SetMaxHpInternal(propNode.PropSpec.MaxHp);
        shadow.SetCurrentHpInternal(Math.Max(1, propNode.PropSpec.MaxHp - 7));

        NCreatureStateDisplay display = stateDisplayScene.Instantiate<NCreatureStateDisplay>();
        display.Position = propNode.GlobalPosition + new Vector2(0f, 10f);
        display.ZAsRelative = false;
        display.ZIndex = 10;

        // Wire creature & bounds once inside tree
        display.TreeEntered += () =>
        {
            Callable.From(() =>
            {
                if (!GodotObject.IsInstanceValid(display))
                    return;
                display.SetCreature(shadow);
                var dummyBounds = new Control
                {
                    GlobalPosition = propNode.GlobalPosition + new Vector2(-68f, -160f),
                    Size = new Vector2(136f, 160f),
                };
                display.SetCreatureBounds(dummyBounds);
                display.Modulate = Colors.White;
                display.Visible = true;
                display.ShowNameplate();
            }).CallDeferred();
        };

        return display;
    }

    private static NJourneyPropLayer? FindPropLayer(Node root) => FindNode<NJourneyPropLayer>(root);

    private static T? FindNode<T>(Node root) where T : Node
    {
        if (root is T match)
            return match;
        for (int i = 0; i < root.GetChildCount(); i++)
        {
            T? found = FindNode<T>(root.GetChild(i));
            if (found != null)
                return found;
        }
        return null;
    }
}
