// Native headless gameplay + Spine visual regression for Act 1B Underdocks Weak encounter:
//   - ThingsLagavulinHatchlingWeak (1x ThingsLagavulinHatchling)
//   - ThingsJuvenileSleepPower (opening dormancy, blocked hit non-wake, unblocked wake+stun, 2T natural wake without stun)
//   - ThingsJuvenileSiphonPower (combined -1 temp Str & Dex, Artifact clean block, cleanse refund, turn-end restore)
//   - ThingsShellMoltingPower (T3 10/12 Block + +2/3 permanent Str if unbroken, instant cancel on Block break)
using System.Reflection;
using Godot;
using HarmonyLib;
using MegaCrit.Sts2.Core.Combat;
using MegaCrit.Sts2.Core.Commands;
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
using MegaCrit.Sts2.Core.Rooms;
using MegaCrit.Sts2.Core.Runs;
using MegaCrit.Sts2.Core.Unlocks;
using MegaCrit.Sts2.Core.ValueProps;
using STS2_Things.Config;
using STS2_Things.Encounters;
using STS2_Things.Hooks;
using STS2_Things.Monsters;
using STS2_Things.Powers;
using STS2_Things.Visuals;

public partial class CaveGodProbeNode
{
    private static bool LagavulinHatchlingCreatureNode(Creature __instance, ref NCreature? __result)
    {
        if (__instance.Monster is not ThingsLagavulinHatchling && !__instance.IsPlayer)
            return true;
        __result = ActionRoom?.GetCreatureNode(__instance);
        return false;
    }

    private static CombatState BuildLagavulinHatchlingScenario(
        int playerCount,
        int ascension,
        string seed,
        out ThingsLagavulinHatchling hatchling)
    {
        var players = Enumerable.Range(1, playerCount)
            .Select(i => Player.CreateForNewRun<Ironclad>(UnlockState.all, (ulong)i))
            .ToArray();
        var run = RunState.CreateForTest(players, seed: seed, ascensionLevel: ascension);
        typeof(RunManager).GetProperty("State", BindingFlags.NonPublic | BindingFlags.Instance)!.SetValue(RunManager.Instance, run);
        typeof(RunManager).GetProperty("AscensionManager")!.SetValue(RunManager.Instance, ProbeRuntimeApi.Ascension(ascension));
        ProbeRuntimeApi.PrepareSelectors(run);

        var mutableEnc = (EncounterModel)ModelDb.Encounter<ThingsLagavulinHatchlingWeak>().ToMutable();
        mutableEnc.GenerateMonstersWithSlots(run);
        var room = new CombatRoom(mutableEnc, run);
        run.PushRoom(room);

        foreach (var player in players)
        {
            player.ResetCombatState();
            room.CombatState.AddPlayer(player);
            player.PopulateCombatState(player.RunState.Rng.Shuffle, room.CombatState);
            player.Creature.SetMaxHpInternal(1000);
            player.Creature.SetCurrentHpInternal(1000);
        }

        ThingsLagavulinHatchling? found = null;
        foreach (var (monster, slot) in mutableEnc.MonstersWithSlots)
        {
            var creature = room.CombatState.CreateCreature(monster, CombatSide.Enemy, slot);
            room.CombatState.AddCreature(creature);
            if (monster is ThingsLagavulinHatchling h)
                found = h;
        }

        if (found == null)
            throw new InvalidOperationException("ThingsLagavulinHatchlingWeak did not spawn ThingsLagavulinHatchling.");

        hatchling = found;
        ActivateSyntheticCombat(room.CombatState);
        return room.CombatState;
    }

    private static async Task StartLagavulinHatchlingCombatAsync(CombatState state, ThingsLagavulinHatchling hatchling)
    {
        await hatchling.BeforeCombatStart();
        await hatchling.AfterAddedToRoom();
        hatchling.SetUpForCombat();
        hatchling.Creature.OnSideSwitch();
        hatchling.RollMove(state.PlayerCreatures);

        state.CurrentSide = CombatSide.Player;
        await Hook.BeforeSideTurnStart(state, CombatSide.Player, state.PlayerCreatures);
        await Hook.AfterSideTurnStart(state, CombatSide.Player, state.PlayerCreatures);
    }

    private static async Task StepLagavulinEnemyTurnAsync(CombatState state, ThingsLagavulinHatchling hatchling)
    {
        await Hook.BeforeSideTurnEnd(state, CombatSide.Player, state.PlayerCreatures);
        await Hook.AfterSideTurnEnd(state, CombatSide.Player, state.PlayerCreatures);

        state.CurrentSide = CombatSide.Enemy;
        Creature[] living = state.Enemies.Where(e => e.IsAlive).ToArray();
        foreach (Creature e in living) e.BeforeTurnStart(CombatSide.Enemy);
        await Hook.BeforeSideTurnStart(state, CombatSide.Enemy, living);

        foreach (Creature e in living)
        {
            if (!e.IsAlive) continue;
            await e.AfterTurnStart(CombatSide.Enemy);
            await Hook.AfterBlockCleared(state, e);
        }

        await Hook.AfterSideTurnStart(state, CombatSide.Enemy, living);

        if (hatchling.Creature.IsAlive)
        {
            await hatchling.Creature.TakeTurn();
        }

        await Hook.BeforeSideTurnEnd(state, CombatSide.Enemy, state.Enemies.Where(e => e.IsAlive).ToArray());
        await Hook.AfterSideTurnEnd(state, CombatSide.Enemy, state.Enemies.Where(e => e.IsAlive).ToArray());

        if (hatchling.Creature.IsAlive)
        {
            hatchling.Creature.OnSideSwitch();
            hatchling.RollMove(state.PlayerCreatures);
        }

        state.RoundNumber++;
        state.CurrentSide = CombatSide.Player;
        await Hook.BeforeSideTurnStart(state, CombatSide.Player, state.PlayerCreatures);
        foreach (Creature p in state.PlayerCreatures)
        {
            if (!p.IsAlive) continue;
            await p.AfterTurnStart(CombatSide.Player);
            await Hook.AfterBlockCleared(state, p);
        }
        await Hook.AfterSideTurnStart(state, CombatSide.Player, state.PlayerCreatures);
    }

    private static async Task DealDamageToHatchlingAsync(Creature attacker, Creature target, int amount)
    {
        await CreatureCmd.Damage(
            new ThrowingPlayerChoiceContext(),
            target,
            amount,
            ValueProp.Move,
            attacker);
    }

    private async Task VerifyLagavulinHatchlingActions()
    {
        string root = Path.GetFullPath(Path.Combine(ProjectSettings.GlobalizePath("res://"), "../.."));
        LocManager.Initialize();
        LocManager.Instance.SetLanguage("zhs");

        var spineStatus = GDExtensionManager.LoadExtension(Path.Combine(root, "addons/spine/spine_godot_extension.gdextension"));
        if (spineStatus is not (GDExtensionManager.LoadStatus.Ok or GDExtensionManager.LoadStatus.AlreadyLoaded))
            throw new InvalidOperationException($"Spine GDExtension failed to load: {spineStatus}");

        var harmony = new Harmony("sts2_things.lagavulin_hatchling.probe");
        try
        {
            Type udPoolPatch = AccessTools.TypeByName("STS2_Things.Hooks.UnderdocksEncounterPoolPatch")!;
            Type udBossPatch = AccessTools.TypeByName("STS2_Things.Hooks.UnderdocksBossDiscoveryPatch")!;
            harmony.Patch(AccessTools.Method(typeof(Underdocks), nameof(Underdocks.GenerateAllEncounters)),
                postfix: new HarmonyMethod(AccessTools.Method(udPoolPatch, "Postfix")!));
            harmony.Patch(AccessTools.PropertyGetter(typeof(Underdocks), nameof(Underdocks.BossDiscoveryOrder)),
                postfix: new HarmonyMethod(AccessTools.Method(udBossPatch, "Postfix")!));

            var getNodeMethod = typeof(Creature).GetMethod("GetCreatureNode", BindingFlags.Public | BindingFlags.Instance);
            if (getNodeMethod != null)
            {
                harmony.Patch(getNodeMethod, prefix: new HarmonyMethod(typeof(CaveGodProbeNode), nameof(LagavulinHatchlingCreatureNode)));
            }

            int assertions = 0;
            void Check(bool cond, string msg)
            {
                if (!cond)
                    throw new InvalidOperationException($"[LagavulinHatchlingProbe] FAIL: {msg}");
                assertions++;
            }

            // ---------------------------------------------------------- Suite 1: Catalog, Config, Underdocks Pool & Loc
            var enc = ModelDb.Encounter<ThingsLagavulinHatchlingWeak>();
            var mon = ModelDb.Monster<ThingsLagavulinHatchling>();
            Check(enc.RoomType == RoomType.Monster, "Encounter must be RoomType.Monster");
            Check(enc.IsWeak, "Encounter must be Weak pool (IsWeak == true)");
            Check(enc.AllPossibleMonsters.Any(m => m is ThingsLagavulinHatchling), "AllPossibleMonsters must include ThingsLagavulinHatchling");
            Check(EncounterSelectionPolicy.EnabledKey(enc) == ThingsModConfig.EncounterLagavulinHatchlingWeakEnabled, "EnabledKey mismatch");
            Check(EncounterSelectionPolicy.WeightKey(enc) == ThingsModConfig.EncounterLagavulinHatchlingWeakWeightPercent, "WeightKey mismatch");
            Check(EncounterSelectionPolicy.StatKey(enc) == ThingsModConfig.EncounterLagavulinHatchlingWeakStatPercent, "StatKey mismatch");
            Check(ThingsSettingsCatalog.Encounters.Any(e => e.Id == "lagavulin_hatchling_weak"), "ThingsSettingsCatalog missing lagavulin_hatchling_weak");

            bool prevEnabled = ThingsModConfig.GetBool(ThingsModConfig.EncounterLagavulinHatchlingWeakEnabled);
            try
            {
                ThingsModConfig.SetValue(ThingsModConfig.EncounterLagavulinHatchlingWeakEnabled, true);
                var underdocksAll = ModelDb.Act<Underdocks>().GenerateAllEncounters().ToList();
                Check(underdocksAll.Any(e => e is ThingsLagavulinHatchlingWeak), "Underdocks pool missing ThingsLagavulinHatchlingWeak when enabled");

                ThingsModConfig.SetValue(ThingsModConfig.EncounterLagavulinHatchlingWeakEnabled, false);
                var underdocksOff = ModelDb.Act<Underdocks>().GenerateAllEncounters().ToList();
                Check(!underdocksOff.Any(e => e is ThingsLagavulinHatchlingWeak), "Underdocks pool still contains ThingsLagavulinHatchlingWeak when disabled");
            }
            finally
            {
                ThingsModConfig.SetValue(ThingsModConfig.EncounterLagavulinHatchlingWeakEnabled, prevEnabled);
            }

            // Verify eng & zhs localization strings exist and contain no missing-key placeholders
            foreach (string lang in new[] { "eng", "zhs" })
            {
                LocManager.Instance.SetLanguage(lang);
                string mName = mon.Title.GetFormattedText();
                string eTitle = enc.Title.GetFormattedText();
                string p1 = ModelDb.Power<ThingsJuvenileSleepPower>().Title.GetFormattedText();
                string p2 = ModelDb.Power<ThingsJuvenileSiphonPower>().Title.GetFormattedText();
                string p3 = ModelDb.Power<ThingsShellMoltingPower>().Title.GetFormattedText();
                Check(!string.IsNullOrWhiteSpace(mName) && !mName.Contains("THINGS_"), $"Missing monster name in {lang}: {mName}");
                Check(!string.IsNullOrWhiteSpace(eTitle) && !eTitle.Contains("THINGS_"), $"Missing encounter title in {lang}: {eTitle}");
                Check(!string.IsNullOrWhiteSpace(p1) && !p1.Contains("THINGS_"), $"Missing JuvenileSleep loc in {lang}: {p1}");
                Check(!string.IsNullOrWhiteSpace(p2) && !p2.Contains("THINGS_"), $"Missing JuvenileSiphon loc in {lang}: {p2}");
                Check(!string.IsNullOrWhiteSpace(p3) && !p3.Contains("THINGS_"), $"Missing ShellMolting loc in {lang}: {p3}");
            }
            LocManager.Instance.SetLanguage("zhs");
            GD.Print($"[Suite 1] Catalog/Pool/Config/Loc OK ({assertions} checks)");

            // ---------------------------------------------------------- Suite 2: Scene & Spine 4.2 Rig Verification
            const string scenePath = "res://scenes/creature_visuals/lagavulin_hatchling.tscn";
            Check(ResourceLoader.Exists(scenePath), $"Missing creature visuals scene: {scenePath}");
            var packed = ResourceLoader.Load<PackedScene>(scenePath);
            Check(packed != null, $"Failed to load PackedScene: {scenePath}");
            var inst = packed!.Instantiate<NThingsSpineCreatureVisuals>();
            AddChild(inst);
            try
            {
                Check(inst.GetNodeOrNull<Node2D>("%Visuals") != null, "Missing %Visuals SpineSprite");
                Check(inst.GetNodeOrNull<Control>("%Bounds") != null, "Missing %Bounds");
                Check(inst.GetNodeOrNull<Marker2D>("%CenterPos") != null, "Missing %CenterPos");
                Check(inst.GetNodeOrNull<Marker2D>("%IntentPos") != null, "Missing %IntentPos");
                Check(inst.GetNodeOrNull<Marker2D>("%SleepVfxPos") != null, "Missing %SleepVfxPos");

                var spineObj = inst.GetNode("%Visuals");
                var skelData = spineObj.Get("skeleton_data_res").AsGodotObject();
                Check(skelData != null, "SpineSprite skeleton_data_res is null");
                string[] expectedAnims =
                [
                    "sleep_loop", "hurt_sleeping", "wake_up", "idle_loop", "molting_idle_loop",
                    "attack_siphon", "attack_snip", "shell_tuck", "attack_double", "hurt", "die",
                    "attack", "cast", "power_up", "summon", "revive",
                ];
                var animState = spineObj.Call("get_animation_state").AsGodotObject();
                Check(animState != null, "SpineSprite get_animation_state() returned null");
                foreach (string animName in expectedAnims)
                {
                    var entry = animState!.Call("set_animation", animName, false, 0).AsGodotObject();
                    Check(entry != null, $"Missing Spine animation '{animName}'");
                    spineObj.Call("update_skeleton", 0.05f);
                }
            }
            finally
            {
                inst.QueueFree();
            }
            GD.Print($"[Suite 2] Scene + 16 Spine 4.2 clips stepped cleanly ({assertions} checks)");

            // ---------------------------------------------------------- Suite 3 & 4: Opening Sleep -> Blocked Hit -> Unblocked Wake+Stun -> Full 4-Turn Cycle (Unbroken T3 -> +2 Str)
            {
                var state = BuildLagavulinHatchlingScenario(1, 0, "LAGA_A0_CYCLE", out var h);
                var player = state.PlayerCreatures[0];
                await StartLagavulinHatchlingCombatAsync(state, h);

                Check(h.Creature.MaxHp >= 42 && h.Creature.MaxHp <= 46, $"A0 HP out of [42,46]: {h.Creature.MaxHp}");
                Check(!h.IsAwake, "Hatchling must start asleep (!IsAwake)");
                Check(h.Creature.GetPowerAmount<PlatingPower>() == 6, $"A0 opening Plating expected 6, got {h.Creature.GetPowerAmount<PlatingPower>()}");
                Check(h.Creature.GetPowerAmount<ThingsJuvenileSleepPower>() == 2, $"Opening JuvenileSleep expected 2, got {h.Creature.GetPowerAmount<ThingsJuvenileSleepPower>()}");
                Check(h.Creature.Block == 6, $"Round 1 opening Plating Block expected 6, got {h.Creature.Block}");
                Check(h.NextMove.StateId == ThingsLagavulinHatchling.SleepMoveId, $"Opening intent expected SLEEP_MOVE, got {h.NextMove.StateId}");

                // 6 dmg (1x Strike): fully absorbed by Plating 6 -> MUST STAY ASLEEP!
                int hpBefore = h.Creature.CurrentHp;
                await DealDamageToHatchlingAsync(player, h.Creature, 6);
                Check(h.Creature.CurrentHp == hpBefore, "6 dmg should be fully blocked by 6 Plating Block");
                Check(h.Creature.Block == 0, "Block should drop to 0 after 6 dmg");
                Check(!h.IsAwake, "Blocked hit must NOT wake hatchling");
                Check(h.Creature.HasPower<ThingsJuvenileSleepPower>(), "Blocked hit must keep JuvenileSleepPower");
                Check(h.Creature.HasPower<PlatingPower>(), "Blocked hit must keep PlatingPower");
                Check(h.NextMove.StateId == ThingsLagavulinHatchling.SleepMoveId, "Blocked hit must keep SLEEP_MOVE intent");

                // Follow-up 3 unblocked dmg -> WAKES IMMEDIATELY, strips Plating & Sleep, STUNS 1 turn!
                await DealDamageToHatchlingAsync(player, h.Creature, 3);
                Check(h.Creature.CurrentHp == hpBefore - 3, "3 unblocked dmg should land");
                Check(h.IsAwake, "Unblocked dmg must set IsAwake = true");
                Check(!h.Creature.HasPower<ThingsJuvenileSleepPower>(), "Unblocked dmg must remove JuvenileSleepPower");
                Check(!h.Creature.HasPower<PlatingPower>(), "Unblocked dmg must strip PlatingPower");
                Check(h.NextMove.Intents.Any(i => i is StunIntent), $"Waking by damage must Stun hatchling (intents: {string.Join(",", h.NextMove.Intents.Select(i => i.GetType().Name))})");

                // Enemy Stun turn: deals 0 damage, queues DROWSY_PINCH_MOVE next!
                int pHpBefore = player.CurrentHp;
                await StepLagavulinEnemyTurnAsync(state, h);
                Check(player.CurrentHp == pHpBefore, "Stunned turn must deal 0 damage");
                Check(h.NextMove.StateId == ThingsLagavulinHatchling.DrowsyPinchMoveId, $"Post-stun intent expected DROWSY_PINCH_MOVE, got {h.NextMove.StateId}");

                // Awake T1: DROWSY_PINCH_MOVE -> 8 dmg + -1 temp Str & -1 temp Dex!
                pHpBefore = player.CurrentHp;
                await StepLagavulinEnemyTurnAsync(state, h);
                Check(player.CurrentHp == pHpBefore - 8, $"A0 DROWSY_PINCH expected 8 dmg, took {pHpBefore - player.CurrentHp}");
                Check(player.GetPowerAmount<ThingsJuvenileSiphonPower>() == 1, $"Player should have JuvenileSiphon(1), got {player.GetPowerAmount<ThingsJuvenileSiphonPower>()}");
                Check(player.GetPowerAmount<StrengthPower>() == -1, $"Player should have -1 Str during next turn, got {player.GetPowerAmount<StrengthPower>()}");
                Check(player.GetPowerAmount<DexterityPower>() == -1, $"Player should have -1 Dex during next turn, got {player.GetPowerAmount<DexterityPower>()}");
                Check(h.NextMove.StateId == ThingsLagavulinHatchling.TimidSnipMoveId, $"Awake T2 intent expected TIMID_SNIP_MOVE, got {h.NextMove.StateId}");

                // Awake T2: Player turn ends -> Siphon restores Str/Dex to 0; TIMID_SNIP deals 5 dmg!
                pHpBefore = player.CurrentHp;
                await StepLagavulinEnemyTurnAsync(state, h);
                Check(!player.HasPower<ThingsJuvenileSiphonPower>(), "JuvenileSiphon must expire at player turn end");
                Check(player.GetPowerAmount<StrengthPower>() == 0, $"Strength must restore to 0, got {player.GetPowerAmount<StrengthPower>()}");
                Check(player.GetPowerAmount<DexterityPower>() == 0, $"Dexterity must restore to 0, got {player.GetPowerAmount<DexterityPower>()}");
                Check(player.CurrentHp == pHpBefore - 5, $"A0 TIMID_SNIP expected 5 dmg, took {pHpBefore - player.CurrentHp}");
                Check(h.NextMove.StateId == ThingsLagavulinHatchling.ShellRetreatMoveId, $"Awake T3 intent expected SHELL_RETREAT_MOVE, got {h.NextMove.StateId}");

                // Awake T3: SHELL_RETREAT_MOVE -> 0 dmg, 10 Block + ShellMolting(2), IsMolting == true!
                pHpBefore = player.CurrentHp;
                await StepLagavulinEnemyTurnAsync(state, h);
                Check(player.CurrentHp == pHpBefore, "SHELL_RETREAT must deal 0 dmg");
                Check(h.Creature.Block == 10, $"A0 SHELL_RETREAT expected 10 Block, got {h.Creature.Block}");
                Check(h.Creature.GetPowerAmount<ThingsShellMoltingPower>() == 2, $"A0 ShellMolting expected 2, got {h.Creature.GetPowerAmount<ThingsShellMoltingPower>()}");
                Check(h.IsMolting, "IsMolting must be true while ShellMolting + Block > 0");
                Check(h.NextMove.StateId == ThingsLagavulinHatchling.FranticClawMoveId, $"Awake T4 intent expected FRANTIC_CLAW_MOVE, got {h.NextMove.StateId}");

                // Do NOT break Block -> T4 Enemy start grants +2 permanent Str, FRANTIC_CLAW deals (4+2)*2 = 12 dmg, loops back to DROWSY_PINCH!
                pHpBefore = player.CurrentHp;
                await StepLagavulinEnemyTurnAsync(state, h);
                Check(!h.Creature.HasPower<ThingsShellMoltingPower>(), "ShellMolting must remove itself at Enemy turn start");
                Check(h.Creature.GetPowerAmount<StrengthPower>() == 2, $"Unbroken T3 Block must grant +2 permanent Strength, got {h.Creature.GetPowerAmount<StrengthPower>()}");
                Check(player.CurrentHp == pHpBefore - 12, $"Unbroken T3 FRANTIC_CLAW expected (4+2)*2=12 dmg, took {pHpBefore - player.CurrentHp}");
                Check(h.NextMove.StateId == ThingsLagavulinHatchling.DrowsyPinchMoveId, $"Post-T4 must loop to DROWSY_PINCH_MOVE, got {h.NextMove.StateId}");
            }
            GD.Print($"[Suite 3+4] Sleep/Wake+Stun/4-Turn Cycle (Unbroken T3 -> +2 Str) OK ({assertions} checks)");

            // ---------------------------------------------------------- Suite 5: T3 Block-Break Cancels ShellMolting!
            {
                var state = BuildLagavulinHatchlingScenario(1, 0, "LAGA_A0_BREAK", out var h);
                var player = state.PlayerCreatures[0];
                await StartLagavulinHatchlingCombatAsync(state, h);

                await DealDamageToHatchlingAsync(player, h.Creature, 8); // wake & stun
                await StepLagavulinEnemyTurnAsync(state, h); // Stun
                await StepLagavulinEnemyTurnAsync(state, h); // T1 DROWSY_PINCH
                await StepLagavulinEnemyTurnAsync(state, h); // T2 TIMID_SNIP
                await StepLagavulinEnemyTurnAsync(state, h); // T3 SHELL_RETREAT (10 Block + ShellMolting 2)

                Check(h.Creature.Block == 10 && h.Creature.GetPowerAmount<ThingsShellMoltingPower>() == 2, "Pre-break T3 setup failed");
                // Player deals 12 dmg (2x Strike) -> breaks 10 Block -> ShellMolting cancelled immediately!
                await DealDamageToHatchlingAsync(player, h.Creature, 12);
                Check(h.Creature.Block == 0, "12 dmg must break 10 Block");
                Check(!h.Creature.HasPower<ThingsShellMoltingPower>(), "Breaking Block must immediately remove ThingsShellMoltingPower");
                Check(!h.IsMolting, "IsMolting must turn false immediately after Block break");

                int pHpBefore = player.CurrentHp;
                await StepLagavulinEnemyTurnAsync(state, h); // T4 FRANTIC_CLAW
                Check(h.Creature.GetPowerAmount<StrengthPower>() == 0, $"Broken T3 Block must grant 0 Strength, got {h.Creature.GetPowerAmount<StrengthPower>()}");
                Check(player.CurrentHp == pHpBefore - 8, $"Broken T3 FRANTIC_CLAW expected 4*2=8 dmg, took {pHpBefore - player.CurrentHp}");
            }
            GD.Print($"[Suite 5] T3 Shell Retreat Block-break interrupt OK ({assertions} checks)");

            // ---------------------------------------------------------- Suite 6: Natural 2-Turn Sleep Wake (NO Stun!)
            {
                var state = BuildLagavulinHatchlingScenario(1, 0, "LAGA_A0_NATWAKE", out var h);
                var player = state.PlayerCreatures[0];
                await StartLagavulinHatchlingCombatAsync(state, h);

                // Round 1 Enemy Turn: sleeps (2 -> 1), vanilla PlatingPower skips R1 decay (stays 6 & refreshes 6 Block), stays SLEEP_MOVE
                await StepLagavulinEnemyTurnAsync(state, h);
                Check(!h.IsAwake, "Must still sleep after Round 1");
                Check(h.Creature.GetPowerAmount<ThingsJuvenileSleepPower>() == 1, $"After R1 Sleep expected 1, got {h.Creature.GetPowerAmount<ThingsJuvenileSleepPower>()}");
                Check(h.Creature.GetPowerAmount<PlatingPower>() == 6, $"After R1 Plating expected 6 (vanilla skips R1 decay), got {h.Creature.GetPowerAmount<PlatingPower>()}");
                Check(h.Creature.Block == 6, $"After R1 Plating Block expected 6, got {h.Creature.Block}");
                Check(h.NextMove.StateId == ThingsLagavulinHatchling.SleepMoveId, "R2 intent must still be SLEEP_MOVE");

                // Round 2 Enemy Turn: BeforeSideTurnEndVeryEarly removes Plating, AfterSideTurnEnd decrements Sleep 1->0 and wakes WITHOUT stun!
                await StepLagavulinEnemyTurnAsync(state, h);
                Check(h.IsAwake, "Must wake naturally after Round 2");
                Check(!h.Creature.HasPower<ThingsJuvenileSleepPower>(), "Natural wake must remove JuvenileSleepPower");
                Check(!h.Creature.HasPower<PlatingPower>(), "Natural wake must strip PlatingPower before Block refresh");
                Check(h.Creature.Block == 0, $"Natural wake must leave 0 Block (Plating stripped early), got {h.Creature.Block}");
                Check(h.NextMove.StateId == ThingsLagavulinHatchling.DrowsyPinchMoveId, $"Natural wake must queue DROWSY_PINCH_MOVE immediately (NO stun), got {h.NextMove.StateId}");

                int pHpBefore = player.CurrentHp;
                await StepLagavulinEnemyTurnAsync(state, h);
                Check(player.CurrentHp == pHpBefore - 8, $"Natural-wake T1 DROWSY_PINCH expected 8 dmg, took {pHpBefore - player.CurrentHp}");
                Check(player.GetPowerAmount<StrengthPower>() == -1 && player.GetPowerAmount<DexterityPower>() == -1, "Natural-wake DROWSY_PINCH must apply -1 temp Str & Dex");
            }
            GD.Print($"[Suite 6] 2-Turn Natural Wake (NO stun, Plating stripped cleanly) OK ({assertions} checks)");

            // ---------------------------------------------------------- Suite 7: Artifact Clean Block & Mid-Turn Cleanse Safety
            {
                var state = BuildLagavulinHatchlingScenario(1, 0, "LAGA_A0_ARTIFACT", out var h);
                var player = state.PlayerCreatures[0];
                await StartLagavulinHatchlingCombatAsync(state, h);
                await DealDamageToHatchlingAsync(player, h.Creature, 8);
                await StepLagavulinEnemyTurnAsync(state, h); // Stun

                // Case A: Player has Artifact(1) -> 1 Artifact blocks entire JuvenileSiphon; zero free stats at turn end!
                await PowerCmd.Apply<ArtifactPower>(new ThrowingPlayerChoiceContext(), player, 1m, player, null);
                await StepLagavulinEnemyTurnAsync(state, h); // T1 DROWSY_PINCH
                Check(!player.HasPower<ArtifactPower>(), "Artifact(1) must be consumed blocking JuvenileSiphon");
                Check(!player.HasPower<ThingsJuvenileSiphonPower>(), "Artifact must block JuvenileSiphonPower");
                Check(player.GetPowerAmount<StrengthPower>() == 0 && player.GetPowerAmount<DexterityPower>() == 0, "Artifact-blocked Siphon must not reduce Str/Dex");
                await StepLagavulinEnemyTurnAsync(state, h); // Player turn ends + T2 TIMID_SNIP
                Check(player.GetPowerAmount<StrengthPower>() == 0 && player.GetPowerAmount<DexterityPower>() == 0, "Artifact-blocked Siphon must NEVER grant free +Str/+Dex at turn end");

                // Case B: Mid-turn debuff cleanse refunds -1/-1 immediately and does not double-restore!
                await PowerCmd.Apply<ThingsJuvenileSiphonPower>(new ThrowingPlayerChoiceContext(), player, 1m, h.Creature, null);
                Check(player.GetPowerAmount<StrengthPower>() == -1 && player.GetPowerAmount<DexterityPower>() == -1, "Direct Siphon apply failed");
                await STS2_Things.Core.Models.ThingsMonsterModel.ClearDebuffsSafelyAsync(player);
                Check(!player.HasPower<ThingsJuvenileSiphonPower>(), "Cleanse must remove JuvenileSiphon");
                Check(player.GetPowerAmount<StrengthPower>() == 0 && player.GetPowerAmount<DexterityPower>() == 0, "Cleanse must immediately refund -1 Str & -1 Dex");
                await StepLagavulinEnemyTurnAsync(state, h);
                Check(player.GetPowerAmount<StrengthPower>() == 0 && player.GetPowerAmount<DexterityPower>() == 0, "Post-cleanse turn end must not double-restore stats");
            }
            GD.Print($"[Suite 7] Artifact clean block & mid-turn cleanse refund safety OK ({assertions} checks)");

            // ---------------------------------------------------------- Suite 8: Ascension A8 (ToughEnemies) & A9 (DeadlyEnemies)
            {
                var state8 = BuildLagavulinHatchlingScenario(1, 8, "LAGA_A8", out var h8);
                await StartLagavulinHatchlingCombatAsync(state8, h8);
                Check(h8.Creature.MaxHp >= 46 && h8.Creature.MaxHp <= 50, $"A8 HP expected [46,50], got {h8.Creature.MaxHp}");
                Check(h8.Creature.GetPowerAmount<PlatingPower>() == 7, $"A8 Plating expected 7, got {h8.Creature.GetPowerAmount<PlatingPower>()}");
                Check(h8.DrowsyPinchDamage == 8 && h8.TimidSnipDamage == 5 && h8.ShellRetreatBlock == 12 && h8.ShellMoltingStrength == 2 && h8.FranticClawDamage == 4, "A8 move numbers mismatch");

                var state9 = BuildLagavulinHatchlingScenario(1, 9, "LAGA_A9", out var h9);
                var p9 = state9.PlayerCreatures[0];
                await StartLagavulinHatchlingCombatAsync(state9, h9);
                Check(h9.Creature.MaxHp >= 46 && h9.Creature.MaxHp <= 50, $"A9 HP expected [46,50], got {h9.Creature.MaxHp}");
                Check(h9.Creature.GetPowerAmount<PlatingPower>() == 7, $"A9 Plating expected 7, got {h9.Creature.GetPowerAmount<PlatingPower>()}");
                Check(h9.DrowsyPinchDamage == 9 && h9.TimidSnipDamage == 6 && h9.ShellRetreatBlock == 12 && h9.ShellMoltingStrength == 3 && h9.FranticClawDamage == 5, "A9 move numbers mismatch");

                await DealDamageToHatchlingAsync(p9, h9.Creature, 9);
                await StepLagavulinEnemyTurnAsync(state9, h9); // Stun
                int hp = p9.CurrentHp;
                await StepLagavulinEnemyTurnAsync(state9, h9); // T1: 9 dmg
                Check(p9.CurrentHp == hp - 9, $"A9 T1 expected 9 dmg, took {hp - p9.CurrentHp}");
                hp = p9.CurrentHp;
                await StepLagavulinEnemyTurnAsync(state9, h9); // T2: 6 dmg
                Check(p9.CurrentHp == hp - 6, $"A9 T2 expected 6 dmg, took {hp - p9.CurrentHp}");
                await StepLagavulinEnemyTurnAsync(state9, h9); // T3: 12 Block + 3 Str
                Check(h9.Creature.Block == 12 && h9.Creature.GetPowerAmount<ThingsShellMoltingPower>() == 3, "A9 T3 Block/ShellMolting mismatch");
                hp = p9.CurrentHp;
                await StepLagavulinEnemyTurnAsync(state9, h9); // T4 unbroken: (5+3)*2 = 16 dmg!
                Check(h9.Creature.GetPowerAmount<StrengthPower>() == 3, $"A9 unbroken T3 Str expected 3, got {h9.Creature.GetPowerAmount<StrengthPower>()}");
                Check(p9.CurrentHp == hp - 16, $"A9 unbroken T4 expected 16 dmg, took {hp - p9.CurrentHp}");
            }
            GD.Print($"[Suite 8] Ascension A8/A9 scaling OK ({assertions} checks)");

            // ---------------------------------------------------------- Suite 9: Multiplayer 2P Scaling
            {
                var state2p = BuildLagavulinHatchlingScenario(2, 0, "LAGA_2P", out var h2p);
                var p1 = state2p.PlayerCreatures[0];
                var p2 = state2p.PlayerCreatures[1];
                await StartLagavulinHatchlingCombatAsync(state2p, h2p);

                Check(h2p.Creature.MaxHp >= 84, $"2P HP must scale up cleanly, got {h2p.Creature.MaxHp}");
                Check(h2p.Creature.GetPowerAmount<PlatingPower>() > 6, $"2P Plating must scale above solo 6, got {h2p.Creature.GetPowerAmount<PlatingPower>()}");
                await DealDamageToHatchlingAsync(p1, h2p.Creature, h2p.Creature.Block + 4);
                await StepLagavulinEnemyTurnAsync(state2p, h2p); // Stun
                await StepLagavulinEnemyTurnAsync(state2p, h2p); // T1 DROWSY_PINCH hits both players!
                Check(p1.GetPowerAmount<StrengthPower>() == -1 && p1.GetPowerAmount<DexterityPower>() == -1, "2P P1 must receive -1/-1");
                Check(p2.GetPowerAmount<StrengthPower>() == -1 && p2.GetPowerAmount<DexterityPower>() == -1, "2P P2 must receive -1/-1");
                await StepLagavulinEnemyTurnAsync(state2p, h2p); // T2 restores both!
                Check(p1.GetPowerAmount<StrengthPower>() == 0 && p2.GetPowerAmount<StrengthPower>() == 0, "2P both players must restore Str at turn end");
                Check(p1.GetPowerAmount<DexterityPower>() == 0 && p2.GetPowerAmount<DexterityPower>() == 0, "2P both players must restore Dex at turn end");
            }
            GD.Print($"[Suite 9] Multiplayer 2P scaling & debuff broadcast OK ({assertions} checks)");

            GD.Print($"ThingsLagavulinHatchling action regression: PASS ({assertions} assertions)");
        }
        finally
        {
            harmony.UnpatchAll("sts2_things.lagavulin_hatchling.probe");
        }
    }
}
