// Native headless gameplay regression + live Godot 4.5.1 preview renderer
// for ThingsCorridorMason + ThingsCrumblingPillar (Act 3 Normal Duo Encounter: 残廊石匠与拱柱).
using System.Reflection;
using System.Text.Json;
using Godot;
using HarmonyLib;
using MegaCrit.Sts2.Core.Animation;
using MegaCrit.Sts2.Core.Bindings.MegaSpine;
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
using MegaCrit.Sts2.Core.Models.Characters;
using MegaCrit.Sts2.Core.Models.Powers;
using MegaCrit.Sts2.Core.MonsterMoves.Intents;
using MegaCrit.Sts2.Core.Nodes.Combat;
using MegaCrit.Sts2.Core.Nodes.Rooms;
using MegaCrit.Sts2.Core.Rooms;
using MegaCrit.Sts2.Core.Runs;
using MegaCrit.Sts2.Core.Saves;
using MegaCrit.Sts2.Core.Settings;
using MegaCrit.Sts2.Core.Unlocks;
using MegaCrit.Sts2.Core.ValueProps;
using STS2_Things.Encounters;
using STS2_Things.Monsters;
using STS2_Things.Powers;
using STS2_Things.Visuals;

public partial class CaveGodProbeNode
{
    private static string CorridorMasonOutput(string root, string subdir)
    {
        var args = OS.GetCmdlineUserArgs();
        int index = Array.IndexOf(args, "--corridor-mason-output");
        return index >= 0 && index + 1 < args.Length
            ? args[index + 1]
            : Path.Combine(root, "build/corridor-mason-actions", subdir);
    }

    private static Creature? _corridorWatchedPillar;
    private static readonly List<string> _corridorPillarTriggerAnims = [];

    private static void RecordCorridorPillarTriggerAnim(Creature creature, string triggerName)
    {
        if (ReferenceEquals(creature, _corridorWatchedPillar))
            _corridorPillarTriggerAnims.Add(triggerName);
    }

    private static bool CorridorMasonCreatureNode(Creature __instance, ref NCreature? __result)
    {
        if (__instance.Monster is not (ThingsCorridorMason or ThingsCrumblingPillar)) return true;
        __result = ActionRoom?.GetCreatureNode(__instance);
        return false;
    }

    private static (CombatState state, ThingsCrumblingPillar pillar, ThingsCorridorMason mason) CorridorMasonScenario(
        int playerCount,
        int ascension = 0,
        string seed = "corridor-mason-probe")
    {
        var players = Enumerable.Range(1, playerCount)
            .Select(i => Player.CreateForNewRun<Ironclad>(UnlockState.all, (ulong)i))
            .ToArray();
        var run = RunState.CreateForTest(players, seed: seed, ascensionLevel: ascension);
        typeof(RunManager).GetProperty("State", BindingFlags.NonPublic | BindingFlags.Instance)!.SetValue(RunManager.Instance, run);
        typeof(RunManager).GetProperty("AscensionManager")!.SetValue(RunManager.Instance, ProbeRuntimeApi.Ascension(ascension));
        ProbeRuntimeApi.PrepareSelectors(run);

        var encounter = (ThingsCorridorMasonEncounter)ModelDb.Encounter<ThingsCorridorMasonEncounter>().ToMutable();
        var room = new CombatRoom(encounter, run);
        run.PushRoom(room);
        foreach (var player in players)
        {
            player.ResetCombatState();
            room.CombatState.AddPlayer(player);
            player.PopulateCombatState(player.RunState.Rng.Shuffle, room.CombatState);
            player.Creature.SetMaxHpInternal(1000);
            player.Creature.SetCurrentHpInternal(1000);
        }

        var pillar = (ThingsCrumblingPillar)ModelDb.Monster<ThingsCrumblingPillar>().ToMutable();
        pillar.ConfigureInitialHp(pillar.MinInitialHp, hasMasonPartner: true);
        var pillarCreature = room.CombatState.CreateCreature(pillar, CombatSide.Enemy, ThingsCorridorMasonEncounter.PillarSlot);
        room.CombatState.AddCreature(pillarCreature);

        var mason = (ThingsCorridorMason)ModelDb.Monster<ThingsCorridorMason>().ToMutable();
        var masonCreature = room.CombatState.CreateCreature(mason, CombatSide.Enemy, ThingsCorridorMasonEncounter.MasonSlot);
        room.CombatState.AddCreature(masonCreature);

        ActivateSyntheticCombat(room.CombatState);
        return (room.CombatState, pillar, mason);
    }

    private async Task VerifyCorridorMasonActions()
    {
        string root = Path.GetFullPath(Path.Combine(ProjectSettings.GlobalizePath("res://"), "../.."));
        string output = CorridorMasonOutput(root, "actions");
        Directory.CreateDirectory(output);

        // 1. Encounter contract & Glory pool isolation
        var enc = ModelDb.Encounter<ThingsCorridorMasonEncounter>();
        Assert(enc.RoomType == RoomType.Monster, "Encounter must be Monster room");
        Assert(!enc.IsWeak, "Corridor Mason duo must be Normal/Strong (IsWeak=false)");
        Assert(enc.HasScene, "Corridor Mason encounter must have custom scene");
        Assert(enc.Slots.SequenceEqual(["pillar", "mason"]), "Slots must be [pillar, mason]");
        var glory = ModelDb.Act<Glory>();
        Assert(!glory.AllEncounters.Any(e => e.Id == enc.Id), "Encounter must NOT alter vanilla Glory pool");

        // Verify power icons & Spine scenes exist in PCK/res://
        Assert(ResourceLoader.Exists("res://images/powers/things_crumbling_pillar_power.png"), "Missing 256 power icon");
        Assert(ResourceLoader.Exists("res://images/powers/things_crumbling_pillar_power_packed.png"), "Missing 64 power icon");
        Assert(ResourceLoader.Exists("res://scenes/creature_visuals/corridor_mason.tscn"), "Missing corridor_mason.tscn");
        Assert(ResourceLoader.Exists("res://scenes/creature_visuals/crumbling_pillar.tscn"), "Missing crumbling_pillar.tscn");
        Assert(ResourceLoader.Exists("res://scenes/encounters/things_corridor_mason_encounter.tscn"), "Missing encounter scene");
        Assert(ResourceLoader.Exists("res://scenes/backgrounds/things_corridor_mason_encounter/things_corridor_mason_encounter_background.tscn"), "Missing background scene");

        // 2. Live A0 duo gameplay: 50% cover -> defeat pillar -> teetering (22 intent) -> topple 22 dmg -> slot free -> Mason rebuilds!
        var (state, pillar, mason) = CorridorMasonScenario(playerCount: 1, ascension: 0, seed: "mason-a0-core");
        try
        {
            Creature player = state.Players[0].Creature;
            await pillar.BeforeCombatStart();
            await pillar.AfterAddedToRoom();
            await mason.BeforeCombatStart();
            await mason.AfterAddedToRoom();

            pillar.SetUpForCombat();
            mason.SetUpForCombat();
            pillar.Creature.OnSideSwitch();
            mason.Creature.OnSideSwitch();
            pillar.RollMove([player]);
            mason.RollMove([player]);

            Assert(pillar.Creature.MaxHp == 58, $"Expected Pillar A0 HP 58, got {pillar.Creature.MaxHp}");
            Assert(mason.Creature.MaxHp >= 160 && mason.Creature.MaxHp <= 166, $"Expected Mason A0 HP 160..166, got {mason.Creature.MaxHp}");
            Assert(mason.ChiselStrikeDamage == 19 && mason.MalletFlurryDamage == 10 && mason.BolsterStrengthGain == 2,
                $"Expected A0 Mason stats ChiselStrike=19, MalletFlurry=10, BolsterStrength=2, got {mason.ChiselStrikeDamage}, {mason.MalletFlurryDamage}, {mason.BolsterStrengthGain}");
            Assert(pillar.Creature.HasPower<MinionPower>(), "Pillar must have MinionPower");
            Assert(pillar.Creature.HasPower<ThingsCrumblingPillarPower>(), "Pillar must have ThingsCrumblingPillarPower");
            Assert(pillar.NextMove.Id == ThingsCrumblingPillar.StandGuardMoveId, "Pillar must start on STAND_GUARD_MOVE");

            // 2a. Standing Pillar gives Mason 50% Powered Attack cover (preview + live)
            decimal previewCovered = Hook.ModifyDamage(state.RunState, state, mason.Creature, player, 20m, ValueProp.Move, null, null, ModifyDamageHookType.All, CardPreviewMode.Normal, out _);
            Assert(previewCovered == 10m, $"Hover preview on covered Mason must be 10, got {previewCovered}");

            int masonHpBefore = mason.Creature.CurrentHp;
            await CreatureCmd.Damage(Choice, [mason.Creature], 20m, ValueProp.Move, player, null, null);
            Assert(masonHpBefore - mason.Creature.CurrentHp == 10, $"Live covered hit on Mason must deal 10, dealt {masonHpBefore - mason.Creature.CurrentHp}");

            // 2b. Unpowered damage bypasses Pillar cover
            masonHpBefore = mason.Creature.CurrentHp;
            await CreatureCmd.Damage(Choice, [mason.Creature], 10m, ValueProp.Unpowered, player, null, null);
            Assert(masonHpBefore - mason.Creature.CurrentHp == 10, "Unpowered damage must bypass 50% cover");

            // 2c. Apply temporary Weak to Pillar before killing it, verify debuff gets purged cleanly on fracture!
            await PowerCmd.Apply<WeakPower>(Choice, pillar.Creature, 2m, player, null);
            await CreatureCmd.GainBlock(pillar.Creature, 5m, ValueProp.Move, null);

            // Kill Pillar while Mason is alive!
            await CreatureCmd.Damage(Choice, [pillar.Creature], 999m, ValueProp.Move, player, null, null);
            Assert(pillar.Creature.IsDead, "Pillar must be at 0 HP (IsDead)");
            Assert(pillar.IsTeetering, "Pillar must enter teetering state");
            Assert(state.ContainsCreature(pillar.Creature), "Teetering Pillar must remain in CombatState until collapse");
            Assert(!Hook.ShouldAllowHitting(state, pillar.Creature), "Teetering Pillar must be untargetable");
            Assert(!pillar.Creature.HasPower<WeakPower>(), "Temporary Weak must be purged on fracture");
            Assert(pillar.Creature.Block == 0, "Block must be cleared on fracture");
            Assert(pillar.NextMove.Id == ThingsCrumblingPillar.CollapseCrushMoveId, $"Expected COLLAPSE_CRUSH_MOVE, got {pillar.NextMove.Id}");
            var collapseIntent = pillar.NextMove.Intents.OfType<SingleAttackIntent>().Single();
            int intentDmg = collapseIntent.GetSingleDamage([player], pillar.Creature);
            Assert(intentDmg == 22, $"Expected teetering Pillar intent damage == 22, got {intentDmg}");

            // 2d. Mason IMMEDIATELY loses 50% cover once Pillar fractures!
            decimal previewUncovered = Hook.ModifyDamage(state.RunState, state, mason.Creature, player, 20m, ValueProp.Move, null, null, ModifyDamageHookType.All, CardPreviewMode.Normal, out _);
            Assert(previewUncovered == 20m, $"Mason cover must drop immediately when Pillar teeters, got {previewUncovered}");

            // 2e. Enemy Turn 1: Pillar acts FIRST (CollapseCrushMove -> 22 dmg -> removed!), then Mason performs Turn 1 move!
            await CreatureCmd.GainBlock(player, 10m, ValueProp.Move, null);
            int playerHpBefore = player.CurrentHp;
            await pillar.Creature.TakeTurn();
            Assert(player.Block == 0, $"Expected 10 Block absorbed by 22 collapse, remaining={player.Block}");
            Assert(playerHpBefore - player.CurrentHp == 12, $"Expected 12 HP lost after 10 Block on 22 collapse, lost {playerHpBefore - player.CurrentHp}");
            Assert(pillar.HasCollapsed, "Pillar must be marked HasCollapsed");
            Assert(!state.ContainsCreature(pillar.Creature), "Collapsed Pillar must be removed from CombatState.Enemies");

            // Mason completes his Turn 1 move (Chisel Strike) -> transitions state machine to PillarCheckBranch!
            await mason.Creature.TakeTurn();

            // 2f. End of Enemy Turn 1 -> Mason rolls Turn 2 intent -> MUST choose REBUILD_PILLAR_MOVE and hoist a 44 HP Pillar!
            mason.RollMove([player]);
            Assert(mason.NextMove.Id == ThingsCorridorMason.RebuildPillarMoveId,
                $"Expected Mason to choose REBUILD_PILLAR_MOVE when pillar is gone, got {mason.NextMove.Id}");
            await mason.Creature.TakeTurn();
            Assert(mason.RebuildCount == 1, $"Expected RebuildCount == 1, got {mason.RebuildCount}");
            Assert(mason.Creature.Block == mason.RebuildSelfBlock, $"Expected Mason Block {mason.RebuildSelfBlock}, got {mason.Creature.Block}");

            Creature? rebuiltCreature = state.Enemies.FirstOrDefault(e => e.Monster is ThingsCrumblingPillar && e.IsAlive);
            Assert(rebuiltCreature != null, "Mason must summon a fresh living ThingsCrumblingPillar");
            Assert(rebuiltCreature!.SlotName == ThingsCorridorMasonEncounter.PillarSlot, $"Rebuilt Pillar slot must be 'pillar', got '{rebuiltCreature.SlotName}'");
            Assert(rebuiltCreature.MaxHp == 44, $"First rebuilt Pillar HP must be 44, got {rebuiltCreature.MaxHp}");
            Assert(rebuiltCreature.HasPower<MinionPower>(), "Rebuilt Pillar must have MinionPower");
            Assert(rebuiltCreature.HasPower<ThingsCrumblingPillarPower>(), "Rebuilt Pillar must have ThingsCrumblingPillarPower");

            // Verify Turn 1 Chisel Strike applied Weak to player, AND Rebuilt Pillar restored 50% cover:
            // 20 * 0.75 (Weak) * 0.50 (Cover) = 7.50m; after clearing Weak -> exact 10m!
            Assert(player.HasPower<WeakPower>(), "Mason Chisel Strike must have applied Weak to player");
            decimal previewWeakAndCovered = Hook.ModifyDamage(state.RunState, state, mason.Creature, player, 20m, ValueProp.Move, null, null, ModifyDamageHookType.All, CardPreviewMode.Normal, out _);
            Assert(previewWeakAndCovered == 7.5m, $"Weak + Rebuilt Pillar 50% cover must yield 7.5, got {previewWeakAndCovered}");
            await PowerCmd.Remove(player.GetPower<WeakPower>()!);
            decimal previewRecovered = Hook.ModifyDamage(state.RunState, state, mason.Creature, player, 20m, ValueProp.Move, null, null, ModifyDamageHookType.All, CardPreviewMode.Normal, out _);
            Assert(previewRecovered == 10m, $"Rebuilt Pillar must restore 50% cover on Mason, got {previewRecovered}");

            // 2g. Simulate next turn side-switch -> kill rebuilt pillar -> collapse -> second rebuild (36 HP)!
            foreach (Creature e in state.Enemies.ToList()) e.OnSideSwitch();
            await CreatureCmd.Damage(Choice, [rebuiltCreature], 999m, ValueProp.Move, player, null, null);
            await rebuiltCreature.TakeTurn();
            Assert(!state.ContainsCreature(rebuiltCreature), "Second collapsed Pillar must leave CombatState");
            mason.RollMove([player]);
            Assert(mason.NextMove.Id == ThingsCorridorMason.RebuildPillarMoveId, "Mason must queue second rebuild");
            await mason.Creature.TakeTurn();
            Creature? rebuilt2 = state.Enemies.FirstOrDefault(e => e.Monster is ThingsCrumblingPillar && e.IsAlive);
            Assert(rebuilt2 != null && rebuilt2.MaxHp == 36, $"Second rebuilt Pillar HP must be 36, got {rebuilt2?.MaxHp}");

            // 2h. Edge case: Teetering Pillar + Mason dies same turn -> ZERO soft-lock (no combat hold)!
            await CreatureCmd.Damage(Choice, [rebuilt2!], 999m, ValueProp.Move, player, null, null);
            var p2 = (ThingsCrumblingPillar)rebuilt2!.Monster!;
            Assert(p2.IsTeetering, "Rebuilt Pillar 2 should be teetering");
            await CreatureCmd.Damage(Choice, [mason.Creature], 999m, ValueProp.Move, player, null, null);
            Assert(mason.Creature.IsDead, "Mason must die");
            bool anyStopsCombat = state.Enemies.Any(e => e.Powers.Any(pw => pw.ShouldStopCombatFromEnding()));
            Assert(!anyStopsCombat, "Teetering Pillar must NOT stop combat from ending once Mason dies");
            bool anyPrimaryAlive = state.Enemies.Any(e => e.IsAlive && e.IsPrimaryEnemy);
            Assert(!anyPrimaryAlive, "No primary enemy alive after Mason dies");
        }
        finally
        {
            DeactivateSyntheticCombat();
        }

        // 3. Ascension A9+ scaling + 4P multiplayer scaling check
        var (stateA9, pillarA9, masonA9) = CorridorMasonScenario(playerCount: 4, ascension: 9, seed: "mason-a9-4p");
        try
        {
            await pillarA9.BeforeCombatStart();
            await pillarA9.AfterAddedToRoom();
            await masonA9.BeforeCombatStart();
            await masonA9.AfterAddedToRoom();
            Assert(pillarA9.CollapseDamage == 26, $"Expected A9 CollapseDamage 26, got {pillarA9.CollapseDamage}");
            Assert(masonA9.ChiselStrikeDamage == 22, $"Expected A9 ChiselStrike 22, got {masonA9.ChiselStrikeDamage}");
            Assert(masonA9.MalletFlurryDamage == 11, $"Expected A9 MalletFlurry 11, got {masonA9.MalletFlurryDamage}");
            Assert(masonA9.BolsterStrengthGain == 3, $"Expected A9 BolsterStrengthGain 3, got {masonA9.BolsterStrengthGain}");
            Assert(pillarA9.MinInitialHp == 64, $"Expected A9 Pillar base HP 64, got {pillarA9.MinInitialHp}");
            Assert(masonA9.MinInitialHp == 174 && masonA9.MaxInitialHp == 180,
                $"Expected A9 Mason base HP 174..180, got {masonA9.MinInitialHp}..{masonA9.MaxInitialHp}");
        }
        finally
        {
            DeactivateSyntheticCombat();
        }

        // 4. F2 regression: CollapseCrushMove when Pillar Creature is at 0 HP with a live NCombatRoom.Instance
        //    and NO active NCreature node must not invoke CreatureCmd.TriggerAnim (which logs
        //    "[ERROR] Attempted to play animation on creature ... but its creature node doesn't exist!")
        //    and must still deal exact collapse damage.
        {
            var (stateNoNode, pillarNoNode, masonNoNode) = CorridorMasonScenario(playerCount: 1, ascension: 0, seed: "mason-collapse-no-node");
            var probeRoom = new CaveGodProbeRoom();
            AddChild(probeRoom);
            ActionRoom = probeRoom;
            _corridorWatchedPillar = pillarNoNode.Creature;
            _corridorPillarTriggerAnims.Clear();
            var collapseHarmony = new Harmony("ThingsCorridorMason.CollapseNoNodeProbe");
            try
            {
                collapseHarmony.Patch(
                    AccessTools.PropertyGetter(typeof(NCombatRoom), nameof(NCombatRoom.Instance)),
                    prefix: new HarmonyMethod(typeof(CaveGodProbeNode), nameof(ActionRoomGetter)));
                collapseHarmony.Patch(
                    AccessTools.Method(typeof(CreatureCmd), nameof(CreatureCmd.TriggerAnim), [typeof(Creature), typeof(string), typeof(float)]),
                    prefix: new HarmonyMethod(typeof(CaveGodProbeNode), nameof(RecordCorridorPillarTriggerAnim)));

                Creature player = stateNoNode.Players[0].Creature;
                await pillarNoNode.BeforeCombatStart();
                await pillarNoNode.AfterAddedToRoom();
                await masonNoNode.BeforeCombatStart();
                await masonNoNode.AfterAddedToRoom();
                pillarNoNode.SetUpForCombat();
                masonNoNode.SetUpForCombat();
                pillarNoNode.Creature.OnSideSwitch();
                masonNoNode.Creature.OnSideSwitch();
                pillarNoNode.RollMove([player]);
                masonNoNode.RollMove([player]);

                await CreatureCmd.Damage(Choice, [pillarNoNode.Creature], 999m, ValueProp.Move, player, null, null);
                Assert(pillarNoNode.Creature.CurrentHp == 0 && pillarNoNode.Creature.IsDead && pillarNoNode.IsTeetering,
                    "Pillar must be at 0 HP and teetering before missing-node collapse check");
                Assert(NCombatRoom.Instance != null &&
                       NCombatRoom.Instance.GetCreatureNode(pillarNoNode.Creature) == null &&
                       !NCombatRoom.Instance.RemovingCreatureNodes.Any(c => c.Entity == pillarNoNode.Creature),
                    "Probe combat room must contain no active or removing NCreature node for the pillar");

                _corridorPillarTriggerAnims.Clear();
                int hpBefore = player.CurrentHp;
                await pillarNoNode.Creature.TakeTurn();

                Assert(_corridorPillarTriggerAnims.Count == 0,
                    $"CollapseCrushMove called CreatureCmd.TriggerAnim on 0-HP pillar with no NCreature node: [{string.Join(", ", _corridorPillarTriggerAnims)}]");
                Assert(hpBefore - player.CurrentHp == pillarNoNode.CollapseDamage && pillarNoNode.CollapseDamage == 22,
                    $"CollapseCrushMove without NCreature node dealt {hpBefore - player.CurrentHp}, expected exact {pillarNoNode.CollapseDamage}");
                Assert(pillarNoNode.HasCollapsed && !stateNoNode.ContainsCreature(pillarNoNode.Creature),
                    "Collapsed pillar without NCreature node was not removed from CombatState");
            }
            finally
            {
                collapseHarmony.UnpatchAll(collapseHarmony.Id);
                _corridorWatchedPillar = null;
                _corridorPillarTriggerAnims.Clear();
                ActionRoom = null;
                probeRoom.QueueFree();
                await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
                DeactivateSyntheticCombat();
            }
        }

        File.WriteAllText(Path.Combine(output, "summary.json"), JsonSerializer.Serialize(new
        {
            pass = true,
            a0PillarHp = 58,
            a9PillarHp = 64,
            a0MasonHp = 160,
            a9MasonHp = 174,
            a0BolsterStrength = 2,
            a9BolsterStrength = 3,
            a0CollapseDamage = 22,
            a9CollapseDamage = 26,
            rebuildSequenceHp = new[] { 44, 36 },
            coverReductionPct = 50,
            softLockChecksPassed = true,
            missingNodeCollapseChecked = true,
        }, new JsonSerializerOptions { WriteIndented = true }));

        GD.Print("ThingsCorridorMason action regression: PASS (cover=50%, teeter->22dmg->collapse->rebuild=44->36, missing-node 0-HP collapse clean, A9+4P OK)");
    }

    private async Task RenderCorridorMasonPreview()
    {
        string root = Path.GetFullPath(Path.Combine(ProjectSettings.GlobalizePath("res://"), "../.."));
        string output = CorridorMasonOutput(root, "preview");
        Directory.CreateDirectory(output);
        foreach (string f in Directory.GetFiles(output, "frame_*.png")) File.Delete(f);
        foreach (string f in Directory.GetFiles(output, "collapse_closeup_*.png")) File.Delete(f);

        SaveManager.Instance.InitSettingsDataForTest();
        SaveManager.Instance.SettingsSave.Language = "zhs";
        LocManager.Initialize();
        LocManager.Instance.SetLanguage("zhs");
        SaveManager.Instance.InitPrefsDataForTest();
        SaveManager.Instance.PrefsSave.FastMode = FastModeType.Normal;

        var status = GDExtensionManager.LoadExtension(Path.Combine(root, "addons/spine/spine_godot_extension.gdextension"));
        Assert(status is GDExtensionManager.LoadStatus.Ok or GDExtensionManager.LoadStatus.AlreadyLoaded, "Spine unavailable");

        GetTree().Root.Size = new Vector2I(1920, 1080);
        var viewport = new SubViewport
        {
            Size = new Vector2I(1920, 1080),
            Disable3D = true,
            RenderTargetUpdateMode = SubViewport.UpdateMode.Always,
        };
        AddChild(viewport);

        var (state, pillar, mason) = CorridorMasonScenario(playerCount: 1, ascension: 0, seed: "mason-preview");
        Creature player = state.Players[0].Creature;
        var room = new CaveGodProbeRoom();
        viewport.AddChild(room);
        ActionRoom = room;

        const string bgPath = "res://scenes/backgrounds/things_corridor_mason_encounter/things_corridor_mason_encounter_background.tscn";
        var bg = GD.Load<PackedScene>(bgPath).Instantiate<NJourneyCorridorBackground>();
        bg.Position = new Vector2(960f, 540f);
        bg.Scale = Vector2.One * (1080f / 1296f);
        var bgLayer = GD.Load<PackedScene>("res://scenes/backgrounds/things_corridor_mason_encounter/layers/things_corridor_mason_encounter_bg_00_a.tscn").Instantiate<Control>();
        bgLayer.Visible = true;
        bg.GetNode<Control>("Layer_00").AddChild(bgLayer);
        var fgLayer = GD.Load<PackedScene>("res://scenes/backgrounds/things_corridor_mason_encounter/layers/things_corridor_mason_encounter_fg_a.tscn").Instantiate<Control>();
        fgLayer.Visible = true;
        bg.GetNode<Control>("Foreground").AddChild(fgLayer);
        room.AddChild(bg);
        typeof(NCombatRoom).GetProperty(nameof(NCombatRoom.Background))!.SetValue(room, bg);

        var vfxLayer = new Control { Name = "PreviewVfxContainer", MouseFilter = Control.MouseFilterEnum.Ignore };
        room.AddChild(vfxLayer);

        // Bold floating native-style "22" Attack Intent badge positioned cleanly above the enlarged 0.47-scale Marble Column!
        var intentBadge = new Control
        {
            Name = "TeeterIntentBadge",
            Position = new Vector2(1165f, 196f),
            Visible = false,
            ZIndex = 90,
        };
        var intentBg = new ColorRect
        {
            Color = new Color(0.14f, 0.05f, 0.05f, 0.86f),
            Position = new Vector2(-46f, -24f),
            Size = new Vector2(92f, 48f),
        };
        var intentLabel = new Label
        {
            Text = "⚔ 22",
            Position = new Vector2(-40f, -18f),
            Size = new Vector2(80f, 38f),
            HorizontalAlignment = HorizontalAlignment.Center,
            VerticalAlignment = VerticalAlignment.Center,
            Modulate = new Color(1.0f, 0.36f, 0.24f, 1.0f),
        };
        intentLabel.AddThemeFontSizeOverride("font_size", 28);
        intentBadge.AddChild(intentBg);
        intentBadge.AddChild(intentLabel);
        vfxLayer.AddChild(intentBadge);

        var nodes = (List<NCreature>)typeof(NCombatRoom).GetField("_creatureNodes", BindingFlags.Instance | BindingFlags.NonPublic)!.GetValue(room)!;
        Vector2 pillarPos = new(1195f, 760f);
        Vector2 masonPos = new(1615f, 748f);
        Vector2 playerPos = new(560f, 760f);

        var harmony = new Harmony("ThingsCorridorMason.PreviewRender");
        harmony.Patch(AccessTools.PropertyGetter(typeof(NCombatRoom), nameof(NCombatRoom.Instance)),
            prefix: new HarmonyMethod(typeof(CaveGodProbeNode), nameof(ActionRoomGetter)));
        harmony.Patch(AccessTools.Method(CombatManager.Instance.StateTracker.GetType(), "NotifyCombatStateChanged"),
            prefix: new HarmonyMethod(typeof(CaveGodProbeNode), nameof(SkipGreedyUiNotification)));
        harmony.Patch(AccessTools.Method(typeof(Creature), nameof(Creature.GetCreatureNode)),
            prefix: new HarmonyMethod(typeof(CaveGodProbeNode), nameof(CorridorMasonCreatureNode)));
        if (AccessTools.PropertyGetter(typeof(RunManager), nameof(RunManager.IsSingleplayerOrFakeMultiplayer)) is { } spGetter)
            harmony.Patch(spGetter, prefix: new HarmonyMethod(typeof(CaveGodProbeNode), nameof(TetraSingleplayerFallback)));
        if (AccessTools.Method(typeof(NCreature), "OnPowerFlashed") is { } onFlashed)
            harmony.Patch(onFlashed, prefix: new HarmonyMethod(typeof(CaveGodProbeNode), nameof(SkipGreedyUiNotification)));
        harmony.Patch(AccessTools.Method(typeof(NCreature), nameof(NCreature.UpdateIntent)),
            prefix: new HarmonyMethod(typeof(CaveGodProbeNode), nameof(SkipGreedyIntent)));
        if (AccessTools.Method(typeof(NCombatRoom), "UpdateCreatureNavigation") is { } updateNav)
            harmony.Patch(updateNav, prefix: new HarmonyMethod(typeof(CaveGodProbeNode), nameof(SkipGreedyUiNotification)));

        try
        {
            var refreshValues = typeof(NCreatureStateDisplay).GetMethod("RefreshValues", BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic);

            NCreature SpawnNode(Creature entity, string scenePath, Vector2 pos)
            {
                var nc = GD.Load<PackedScene>("res://scenes/combat/creature.tscn").Instantiate<NCreature>();
                typeof(NCreature).GetProperty(nameof(NCreature.Entity))!.SetValue(nc, entity);
                var vis = GD.Load<PackedScene>(scenePath).Instantiate<NCreatureVisuals>();
                typeof(NCreature).GetProperty(nameof(NCreature.Visuals))!.SetValue(nc, vis);
                nc.Position = pos;
                ActionRoom = null;
                nodes.Add(nc);
                room.AddChild(nc);
                return nc;
            }

            var pillarNc = SpawnNode(pillar.Creature, "res://scenes/creature_visuals/crumbling_pillar.tscn", pillarPos);
            var masonNc = SpawnNode(mason.Creature, "res://scenes/creature_visuals/corridor_mason.tscn", masonPos);
            for (int i = 0; i < 6; i++) await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
            ActionRoom = room;

            bg.SetMood(JourneySkyMood.Dusk, instant: true);
            bg.RefreshBindingsAndApply();

            var pillarSprite = pillarNc.Visuals.GetNode<Node2D>("Visuals");
            var masonSprite = masonNc.Visuals.GetNode<Node2D>("Visuals");
            foreach (var sp in new[] { pillarSprite, masonSprite })
                sp.Call("set_update_mode", ClassDB.ClassGetIntegerConstant("SpineConstant", "UpdateMode_Manual"));

            var pillarSkel = pillarSprite.Call("get_skeleton").AsGodotObject()!;
            var pillarState = pillarSprite.Call("get_animation_state").AsGodotObject()!;
            var masonSkel = masonSprite.Call("get_skeleton").AsGodotObject()!;
            var masonState = masonSprite.Call("get_animation_state").AsGodotObject()!;

            var pillarDisplay = (NCreatureStateDisplay?)typeof(NCreature).GetField("_stateDisplay", BindingFlags.Instance | BindingFlags.NonPublic)?.GetValue(pillarNc);
            var masonDisplay = (NCreatureStateDisplay?)typeof(NCreature).GetField("_stateDisplay", BindingFlags.Instance | BindingFlags.NonPublic)?.GetValue(masonNc);

            await pillar.BeforeCombatStart();
            await pillar.AfterAddedToRoom();
            await mason.BeforeCombatStart();
            await mason.AfterAddedToRoom();
            foreach (var d in new[] { pillarDisplay, masonDisplay })
            {
                if (d != null)
                {
                    d.Modulate = Colors.White;
                    refreshValues?.Invoke(d, null);
                }
            }

            void PlayClip(GodotObject st, GodotObject sk, string clip, bool loop, string? chainLoop = "idle_loop")
            {
                st.Call("clear_tracks");
                sk.Call("set_to_setup_pose");
                using Variant ev = st.Call("set_animation", clip, loop, 0);
                var tr = ev.AsGodotObject()!;
                tr.Call("set_mix_duration", 0f);
                if (!loop && chainLoop != null)
                    st.Call("add_animation", chainLoop, 0f, true, 0);
            }

            PlayClip(pillarState, pillarSkel, "idle_loop", loop: true);
            PlayClip(masonState, masonSkel, "idle_loop", loop: true);
            pillarSprite.Call("update_skeleton", 0.0001f);
            masonSprite.Call("update_skeleton", 0.0001f);
            ActionSprites = [pillarSprite, masonSprite];
            for (int i = 0; i < 4; i++) await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);

            // Capture full 1920x1080 wide framing shot at Dusk
            bg._Process(0.016);
            await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
            RenderingServer.ForceDraw(false);
            using (var fullImg = viewport.GetTexture().GetImage())
                fullImg.SavePng(Path.Combine(output, "full_dusk_duo.png"));

            const float fps = 20f;
            const float dt = 1f / fps;
            int globalFrame = 0;
            var manifest = new List<object>();
            var cropRect = new Rect2I(460, 45, 1440, 810);
            var closeupRect = new Rect2I(480, 210, 1020, 574);

            async Task StepSegment(string segId, string label, float dur, Func<float, Task>? onTime = null)
            {
                int steps = Math.Max(1, (int)Math.Ceiling(dur * fps));
                for (int s = 0; s <= steps; s++)
                {
                    float t = Math.Min(s * dt, dur);
                    if (onTime != null) await onTime(t);
                    float stepDt = s == 0 ? 0.0001f : dt;
                    pillarSprite.Call("update_skeleton", stepDt);
                    masonSprite.Call("update_skeleton", stepDt);
                    bg._Process(dt);
                    foreach (Node child in vfxLayer.GetChildren())
                    {
                        if (child is NMarbleCollapseVfx mvfx)
                            mvfx._Process(dt);
                    }
                    await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
                    RenderingServer.ForceDraw(false);

                    using var full = viewport.GetTexture().GetImage();
                    using var cropped = full.GetRegion(cropRect);
                    cropped.Resize(960, 540, Image.Interpolation.Lanczos);
                    string fname = $"frame_{globalFrame:D4}.png";
                    cropped.SavePng(Path.Combine(output, fname));
                    manifest.Add(new { frame = globalFrame, file = fname, segment = segId, label, t = Math.Round(t, 3) });
                    globalFrame++;
                }
            }

            // 1. Duo idle in worn Dusk Journey Corridor (enlarged 0.47 monumental Marble Column + forward-grip Mason)
            await StepSegment("duo_idle", "残廊石匠 + 宏伟残破大理石柱 · 正握待机与 50% 掩护", 1.50f);

            // 2. Mason Chisel Strike (140° overhead forward-grip blacksmith mallet smash + sparks!)
            PlayClip(masonState, masonSkel, "attack", loop: false);
            await StepSegment("chisel_strike", "残廊石匠 · 石凿重击（正握高举蓄力挥锤）", 1.10f);

            // 3. Player shatters Pillar -> fracture (0.78s) -> teeter_loop (balance-edge cliff physics + RED 22 Intent!)
            PlayClip(pillarState, pillarSkel, "fracture", loop: false, chainLoop: "teeter_loop");
            pillar.Creature.SetCurrentHpInternal(0);
            if (pillarDisplay != null) pillarDisplay.Modulate = new Color(1f, 1f, 1f, 0.0f);
            intentBadge.Visible = true;
            await StepSegment("pillar_teeter", "大理石柱断裂 · 摇摇欲坠悬停临界（意图 22 伤害）", 1.85f, async t =>
            {
                float pulse = 1f + 0.07f * Mathf.Sin(t * 9f);
                intentBadge.Scale = new Vector2(pulse, pulse);
                await Task.CompletedTask;
            });

            // 4. Next Enemy Turn: Pillar accelerates quadratically leftward (`collapse` 1.35s, impact @ 0.58s) + NMarbleCollapseVfx!
            intentBadge.Visible = false;
            PlayClip(pillarState, pillarSkel, "collapse", loop: false, chainLoop: null);
            bool vfxSpawned = false;
            int closeIdx = 0;
            float[] closeTimes = [0.26f, 0.46f, 0.60f, 0.80f];
            await StepSegment("pillar_collapse", "石柱整体加速倾倒 · 撞地炸裂（22 点伤害）!", 1.35f, async t =>
            {
                if (!vfxSpawned && t >= 0.58f)
                {
                    vfxSpawned = true;
                    vfxLayer.AddChild(NMarbleCollapseVfx.CreateStandalone(pillarPos + new Vector2(-215f, -20f), playerPos));
                }
                if (closeIdx < closeTimes.Length && t >= closeTimes[closeIdx])
                {
                    await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
                    RenderingServer.ForceDraw(false);
                    using var fullRef = viewport.GetTexture().GetImage();
                    using var closeRef = fullRef.GetRegion(closeupRect);
                    closeRef.SavePng(Path.Combine(output, $"collapse_closeup_{closeIdx}.png"));
                    closeIdx++;
                }
                await Task.CompletedTask;
            });

            // 5. Mason `build` (`立柱重修` 1.30s) -> crane hoists & drops a fresh 40 HP Marble Pillar (`summon` 0.95s)!
            PlayClip(masonState, masonSkel, "build", loop: false);
            bool pillarRebuilt = false;
            await StepSegment("mason_rebuild", "残廊石匠 · 立柱重修（蓄力拉吊、重力落柱 40 HP）", 1.50f, async t =>
            {
                if (!pillarRebuilt && t >= 0.52f)
                {
                    pillarRebuilt = true;
                    pillar.Creature.SetMaxHpInternal(40);
                    pillar.Creature.SetCurrentHpInternal(40);
                    if (pillarDisplay != null)
                    {
                        pillarDisplay.Modulate = Colors.White;
                        refreshValues?.Invoke(pillarDisplay, null);
                    }
                    PlayClip(pillarState, pillarSkel, "summon", loop: false, chainLoop: "idle_loop");
                }
                await Task.CompletedTask;
            });

            File.WriteAllText(Path.Combine(output, "frames.json"),
                JsonSerializer.Serialize(manifest, new JsonSerializerOptions { WriteIndented = true }));
            GD.Print($"ThingsCorridorMason preview render: PASS ({globalFrame} frames -> {output})");
        }
        finally
        {
            harmony.UnpatchAll(harmony.Id);
            nodes.Clear();
            ActionRoom = null;
            ActionSprites = [];
            room.QueueFree();
            viewport.QueueFree();
            await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
            DeactivateSyntheticCombat();
            await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
        }
    }
}
