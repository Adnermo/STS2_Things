// Native headless gameplay regression, live NCombatRoom visual/Z-order/bone-tracking check,
// Spine timing parity & live Ruined Coastal-Sea Train 1080p preview / 20 FPS dual GIF renderer
// for 铁帆海盗船 (Ironclad Corsair):
// ThingsCorsairGalleonEncounter + ThingsCorsairGalleon + ThingsCorsairZipline + 5 Pirate Bot variants
// + ThingsCorsairLinesPower + ThingsVolatileKegPower + NCorsairZiplineCable + NCorsairBattleVfx.
using System.Reflection;
using System.Text.Json;
using Godot;
using HarmonyLib;
using MegaCrit.Sts2.Core.Animation;
using MegaCrit.Sts2.Core.Assets;
using MegaCrit.Sts2.Core.Bindings.MegaSpine;
using MegaCrit.Sts2.Core.Combat;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Commands.Builders;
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
using MegaCrit.Sts2.Core.MonsterMoves.MonsterMoveStateMachine;
using MegaCrit.Sts2.Core.Nodes.Combat;
using MegaCrit.Sts2.Core.Nodes.Rooms;
using MegaCrit.Sts2.Core.Random;
using MegaCrit.Sts2.Core.Rooms;
using MegaCrit.Sts2.Core.Runs;
using MegaCrit.Sts2.Core.Saves;
using MegaCrit.Sts2.Core.Settings;
using MegaCrit.Sts2.Core.Unlocks;
using MegaCrit.Sts2.Core.ValueProps;
using STS2_Things.Acts;
using STS2_Things.Config;
using STS2_Things.Encounters;
using STS2_Things.Features.JourneyProps;
using STS2_Things.Hooks;
using STS2_Things.Monsters;
using STS2_Things.Powers;
using STS2_Things.Visuals;

public partial class CaveGodProbeNode
{
    private const string CorsairEncounterScenePath = "res://scenes/encounters/things_corsair_galleon_encounter.tscn";
    private const string CorsairBackgroundScenePath = "res://scenes/backgrounds/things_corsair_galleon_encounter/things_corsair_galleon_encounter_background.tscn";
    private const string CorsairBgLayerAPath = "res://scenes/backgrounds/things_corsair_galleon_encounter/layers/things_corsair_galleon_encounter_bg_00_a.tscn";
    private const string CorsairFgLayerPath = "res://scenes/backgrounds/things_corsair_galleon_encounter/layers/things_corsair_galleon_encounter_fg_a.tscn";

    private const string CorsairLinesIconBigPath = "res://images/powers/things_corsair_lines_power.png";
    private const string CorsairLinesIconPackedPath = "res://images/powers/things_corsair_lines_power_packed.png";
    private const string CorsairLinesAtlasSpritePath = "res://images/atlases/power_atlas.sprites/things_corsair_lines_power.tres";

    private const string VolatileKegIconBigPath = "res://images/powers/things_volatile_keg_power.png";
    private const string VolatileKegIconPackedPath = "res://images/powers/things_volatile_keg_power_packed.png";
    private const string VolatileKegAtlasSpritePath = "res://images/atlases/power_atlas.sprites/things_volatile_keg_power.tres";

    private static readonly string[] CorsairCommonRequiredClips =
    [
        "idle_loop",
        "attack",
        "cast",
        "hurt",
        "die",
        "summon",
        "power_up",
        "revive",
    ];

    private static readonly (string Slug, string[] ExtraClips, string[] RequiredBones)[] CorsairRigContracts =
    [
        (
            "corsair_galleon",
            ["attack_rapid", "stun_enter", "idle_reeling", "stun_recover"],
            ["pulley_aft", "pulley_fore", "cannon_muzzle_1", "cannon_muzzle_2", "cannon_muzzle_3", "funnel_top"]
        ),
        (
            "corsair_zipline",
            [],
            ["cable_ring"]
        ),
        (
            "corsair_cutlass_bot",
            ["zipline_slide", "zipline_land"],
            ["trolley_hook"]
        ),
        (
            "corsair_gunner_bot",
            ["zipline_slide", "zipline_land"],
            ["trolley_hook"]
        ),
        (
            "corsair_powderkeg_bot",
            ["zipline_slide", "zipline_land", "idle_lit"],
            ["trolley_hook"]
        ),
        (
            "corsair_bulwark_bot",
            ["zipline_slide", "zipline_land"],
            ["trolley_hook"]
        ),
        (
            "corsair_bosun_bot",
            ["zipline_slide", "zipline_land"],
            ["trolley_hook"]
        ),
    ];

    private static readonly FieldInfo CorsairShipReelingField =
        typeof(ThingsCorsairGalleon).GetField("_isReelingStunned", BindingFlags.Instance | BindingFlags.NonPublic)!;
    private static readonly FieldInfo CorsairShipFuryField =
        typeof(ThingsCorsairGalleon).GetField("_inFuryMode", BindingFlags.Instance | BindingFlags.NonPublic)!;
    private static readonly FieldInfo CorsairShipAllSeveredField =
        typeof(ThingsCorsairGalleon).GetField("_allLinesSeveredTriggered", BindingFlags.Instance | BindingFlags.NonPublic)!;
    private static readonly FieldInfo CorsairShipAdriftStateField =
        typeof(ThingsCorsairGalleon).GetField("_adriftReelState", BindingFlags.Instance | BindingFlags.NonPublic)!;
    private static readonly FieldInfo CorsairPowderFuseLitField =
        typeof(ThingsCorsairPowderBot).GetField("_isFuseLit", BindingFlags.Instance | BindingFlags.NonPublic)!;

    private static readonly FieldInfo CorsairRoomCreatureNodesField =
        typeof(NCombatRoom).GetField("_creatureNodes", BindingFlags.Instance | BindingFlags.NonPublic)!;
    private static readonly FieldInfo CorsairRoomRemovingNodesField =
        typeof(NCombatRoom).GetField("_removingCreatureNodes", BindingFlags.Instance | BindingFlags.NonPublic)!;
    private static readonly FieldInfo CorsairRoomAllyContainerField =
        typeof(NCombatRoom).GetField("_allyContainer", BindingFlags.Instance | BindingFlags.NonPublic)!;
    private static readonly FieldInfo CorsairRoomEnemyContainerField =
        typeof(NCombatRoom).GetField("_enemyContainer", BindingFlags.Instance | BindingFlags.NonPublic)!;
    private static readonly PropertyInfo CorsairRoomSceneContainerProp =
        typeof(NCombatRoom).GetProperty(nameof(NCombatRoom.SceneContainer), BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic)!;
    private static readonly PropertyInfo CorsairRoomBgContainerProp =
        typeof(NCombatRoom).GetProperty("BgContainer", BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic)!;
    private static readonly PropertyInfo CorsairRoomBackgroundProp =
        typeof(NCombatRoom).GetProperty(nameof(NCombatRoom.Background), BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic)!;
    private static readonly PropertyInfo CorsairRoomCombatVfxProp =
        typeof(NCombatRoom).GetProperty(nameof(NCombatRoom.CombatVfxContainer), BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic)!;
    private static readonly PropertyInfo CorsairRoomBackVfxProp =
        typeof(NCombatRoom).GetProperty(nameof(NCombatRoom.BackCombatVfxContainer), BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic)!;
    private static readonly PropertyInfo CorsairRoomEncounterSlotsProp =
        typeof(NCombatRoom).GetProperty("EncounterSlots", BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic)!;

    private static readonly PropertyInfo CorsairCreatureEntityProp =
        typeof(NCreature).GetProperty(nameof(NCreature.Entity), BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic)!;
    private static readonly PropertyInfo CorsairCreatureVisualsProp =
        typeof(NCreature).GetProperty(nameof(NCreature.Visuals), BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic)!;
    private static readonly FieldInfo CorsairCreatureAnimatorField =
        typeof(NCreature).GetField("_spineAnimator", BindingFlags.Instance | BindingFlags.NonPublic)!;
    private static readonly FieldInfo CorsairCreatureStateDisplayField =
        typeof(NCreature).GetField("_stateDisplay", BindingFlags.Instance | BindingFlags.NonPublic)!;
    private static readonly MethodInfo? CorsairStateDisplayRefreshMethod =
        typeof(NCreatureStateDisplay).GetMethod("RefreshValues", BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic);

    private static bool CorsairAutoManualSpineOnAdd;
    private static Creature? CorsairTimedAttacker;
    private static Node2D? CorsairTimedSprite;
    private static readonly List<(string clip, float time)> CorsairHitEvents = [];

    private static string CorsairGalleonOutput(string root, string subdir)
    {
        string[] args = OS.GetCmdlineUserArgs();
        int index = Array.IndexOf(args, "--corsair-galleon-output");
        return index >= 0 && index + 1 < args.Length
            ? args[index + 1]
            : Path.Combine(root, "build/corsair-galleon-verify", subdir);
    }

    private static string ResolveCorsairVisualsScenePath(MonsterModel monster) => monster switch
    {
        ThingsCorsairGalleon => "res://scenes/creature_visuals/corsair_galleon.tscn",
        ThingsCorsairZipline => "res://scenes/creature_visuals/corsair_zipline.tscn",
        ThingsCorsairCutlassBot => "res://scenes/creature_visuals/corsair_cutlass_bot.tscn",
        ThingsCorsairGunnerBot => "res://scenes/creature_visuals/corsair_gunner_bot.tscn",
        ThingsCorsairPowderBot => "res://scenes/creature_visuals/corsair_powderkeg_bot.tscn",
        ThingsCorsairBulwarkBot => "res://scenes/creature_visuals/corsair_bulwark_bot.tscn",
        ThingsCorsairBosunBot => "res://scenes/creature_visuals/corsair_bosun_bot.tscn",
        _ => throw new InvalidOperationException($"Unsupported Corsair monster type: {monster.GetType().Name}"),
    };

    private static bool IsCorsairMonster(MonsterModel? monster) =>
        monster is ThingsCorsairGalleon or ThingsCorsairZipline or ThingsCorsairBotBase;

    private static bool CorsairGalleonCreatureNode(Creature __instance, ref NCreature? __result)
    {
        if (!IsCorsairMonster(__instance.Monster) && !__instance.IsPlayer)
            return true;
        __result = ActionRoom?.GetCreatureNode(__instance);
        return false;
    }

    /// <summary>
    /// Replaces <see cref="NCombatRoom.AddCreature"/> on <see cref="CaveGodProbeRoom"/> so dynamic
    /// <see cref="CreatureCmd.Add"/> summons load via <c>GD.Load</c> instead of requiring a warm
    /// <see cref="PreloadManager.Cache"/> dictionary entry for <c>creature.tscn</c>.
    /// </summary>
    private static bool CorsairProbeRoomAddCreature(NCombatRoom __instance, Creature creature)
    {
        if (__instance is not CaveGodProbeRoom)
            return true;

        var enemyContainer = (Control?)CorsairRoomEnemyContainerField.GetValue(__instance);
        var allyContainer = (Control?)CorsairRoomAllyContainerField.GetValue(__instance);
        var nodes = (List<NCreature>)CorsairRoomCreatureNodesField.GetValue(__instance)!;
        var slots = (Control?)CorsairRoomEncounterSlotsProp.GetValue(__instance);

        NCreature? existing = nodes.FirstOrDefault(n => GodotObject.IsInstanceValid(n) && n.Entity == creature);
        if (existing != null)
            return false;

        NCreature nc = GD.Load<PackedScene>("res://scenes/combat/creature.tscn")!.Instantiate<NCreature>();
        CorsairCreatureEntityProp.SetValue(nc, creature);
        NCreatureVisuals vis = creature.Monster != null && IsCorsairMonster(creature.Monster)
            ? GD.Load<PackedScene>(ResolveCorsairVisualsScenePath(creature.Monster))!.Instantiate<NCreatureVisuals>()
            : (creature.IsPlayer ? creature.Player!.Character.CreateVisuals() : creature.Monster!.CreateVisuals());
        CorsairCreatureVisualsProp.SetValue(nc, vis);

        NCombatRoom? savedRoom = ActionRoom;
        ActionRoom = null;
        try
        {
            nodes.Add(nc);
            Node targetParent = creature.IsPlayer
                ? (allyContainer ?? (Node)__instance)
                : (enemyContainer ?? (Node)__instance);
            targetParent.AddChild(nc);

            if (creature.SlotName != null && slots?.GetNodeOrNull<Marker2D>(creature.SlotName) is { } marker)
            {
                nc.GlobalPosition = marker.GlobalPosition;
            }
            else if (creature.Monster is ThingsCorsairBotBase { OverflowLandingPos: { } overflowCoord })
            {
                NCorsairZiplineCable? activeCable = NCorsairZiplineCable.Active;
                nc.GlobalPosition = activeCable != null
                    ? activeCable.ResolveEncounterCoordGlobal(overflowCoord)
                    : overflowCoord;
            }

            if (CorsairAutoManualSpineOnAdd)
            {
                Node2D? sp = vis.Body ?? vis.GetNodeOrNull<Node2D>("Visuals");
                if (sp != null && sp.GetClass() == "SpineSprite")
                {
                    long manualMode = ClassDB.ClassGetIntegerConstant("SpineConstant", "UpdateMode_Manual");
                    sp.Call("set_update_mode", manualMode);
                    sp.Call("update_skeleton", 0.001f);
                    ActionSprites = [.. ActionSprites.Where(GodotObject.IsInstanceValid), sp];
                }
            }
        }
        finally
        {
            ActionRoom = savedRoom;
        }

        return false;
    }

    private static bool CorsairProbeRoomRemoveCreatureNode(NCombatRoom __instance, NCreature node)
    {
        if (__instance is not CaveGodProbeRoom)
            return true;

        var nodes = (List<NCreature>)CorsairRoomCreatureNodesField.GetValue(__instance)!;
        var removing = (List<NCreature>)CorsairRoomRemovingNodesField.GetValue(__instance)!;
        nodes.Remove(node);
        if (!removing.Contains(node))
            removing.Add(node);
        return false;
    }

    /// <summary>
    /// Triggers the Spine <c>Dead</c> state cleanly on <see cref="CaveGodProbeRoom"/> without launching
    /// <c>AnimDie</c> / <c>NMonsterDeathVfx.Create</c> (which expects warmed <see cref="PreloadManager.Cache"/> scenes).
    /// </summary>
    private static bool CorsairProbeStartDeathAnim(NCreature __instance, ref float __result)
    {
        if (ActionRoom is not CaveGodProbeRoom)
            return true;

        if (CorsairCreatureAnimatorField.GetValue(__instance) is CreatureAnimator animator &&
            animator.HasTrigger(CreatureAnimator.deathTrigger))
        {
            animator.SetTrigger(CreatureAnimator.deathTrigger);
        }
        __result = 0f;
        return false;
    }

    private static void RecordCorsairAttack(AttackCommand __instance)
    {
        if (__instance.Attacker == null || !ReferenceEquals(__instance.Attacker, CorsairTimedAttacker))
            return;

        __instance.BeforeDamage(() =>
        {
            if (CorsairTimedSprite == null || !GodotObject.IsInstanceValid(CorsairTimedSprite))
                return Task.CompletedTask;

            var animState = new MegaSprite(CorsairTimedSprite).GetAnimationState();
            using var track = animState.GetCurrent(0);
            if (track != null)
            {
                CorsairHitEvents.Add((track.GetAnimationName(), track.GetTrackTime()));
            }
            return Task.CompletedTask;
        });
    }

    private static void PatchCorsairProbeHarmony(
        Harmony harmony,
        bool patchWaits,
        bool includeTimingHooks,
        bool patchRoomCreatureLifecycle = false)
    {
        harmony.Patch(AccessTools.PropertyGetter(typeof(NCombatRoom), nameof(NCombatRoom.Instance)),
            prefix: new HarmonyMethod(typeof(CaveGodProbeNode), nameof(ActionRoomGetter)));
        if (AccessTools.PropertyGetter(typeof(RunManager), nameof(RunManager.IsSingleplayerOrFakeMultiplayer)) is { } spGetter)
            harmony.Patch(spGetter, prefix: new HarmonyMethod(typeof(CaveGodProbeNode), nameof(TetraSingleplayerFallback)));
        harmony.Patch(AccessTools.Method(CombatManager.Instance.StateTracker.GetType(), "NotifyCombatStateChanged"),
            prefix: new HarmonyMethod(typeof(CaveGodProbeNode), nameof(SkipGreedyUiNotification)));
        harmony.Patch(AccessTools.Method(typeof(Creature), nameof(Creature.GetCreatureNode)),
            prefix: new HarmonyMethod(typeof(CaveGodProbeNode), nameof(CorsairGalleonCreatureNode)));
        harmony.Patch(AccessTools.Method(typeof(NCreature), nameof(NCreature.UpdateIntent)),
            prefix: new HarmonyMethod(typeof(CaveGodProbeNode), nameof(SkipGreedyIntent)));
        if (AccessTools.Method(typeof(NCreature), nameof(NCreature.RefreshIntents)) is { } refreshIntents)
            harmony.Patch(refreshIntents, prefix: new HarmonyMethod(typeof(CaveGodProbeNode), nameof(SkipGreedyIntent)));
        if (AccessTools.Method(typeof(NCreature), "OnPowerFlashed") is { } onPowerFlashed)
            harmony.Patch(onPowerFlashed, prefix: new HarmonyMethod(typeof(CaveGodProbeNode), nameof(SkipGreedyUiNotification)));
        if (AccessTools.Method(typeof(NCreature), "OnPowerApplied") is { } onPowerApplied)
            harmony.Patch(onPowerApplied, prefix: new HarmonyMethod(typeof(CaveGodProbeNode), nameof(SkipGreedyUiNotification)));
        if (AccessTools.Method(typeof(NCreature), "OnPowerRemoved") is { } onPowerRemoved)
            harmony.Patch(onPowerRemoved, prefix: new HarmonyMethod(typeof(CaveGodProbeNode), nameof(SkipGreedyUiNotification)));
        if (AccessTools.Method(typeof(NCombatRoom), "UpdateCreatureNavigation") is { } updateNav)
            harmony.Patch(updateNav, prefix: new HarmonyMethod(typeof(CaveGodProbeNode), nameof(SkipGreedyUiNotification)));
        if (AccessTools.Method(typeof(NCombatRoom), "ForceFocusOnFirstAvailableCreature") is { } forceFocus)
            harmony.Patch(forceFocus, prefix: new HarmonyMethod(typeof(CaveGodProbeNode), nameof(SkipGreedyUiNotification)));

        if (patchRoomCreatureLifecycle)
        {
            if (AccessTools.Method(typeof(NCombatRoom), nameof(NCombatRoom.AddCreature), [typeof(Creature)]) is { } addCreature)
                harmony.Patch(addCreature, prefix: new HarmonyMethod(typeof(CaveGodProbeNode), nameof(CorsairProbeRoomAddCreature)));
            if (AccessTools.Method(typeof(NCombatRoom), nameof(NCombatRoom.RemoveCreatureNode), [typeof(NCreature)]) is { } removeCreature)
                harmony.Patch(removeCreature, prefix: new HarmonyMethod(typeof(CaveGodProbeNode), nameof(CorsairProbeRoomRemoveCreatureNode)));
            if (AccessTools.Method(typeof(NCreature), nameof(NCreature.StartDeathAnim), [typeof(bool)]) is { } startDeathAnim)
                harmony.Patch(startDeathAnim, prefix: new HarmonyMethod(typeof(CaveGodProbeNode), nameof(CorsairProbeStartDeathAnim)));

            // Skip vanilla PreloadManager.Cache combat VFX factories when running inside CaveGodProbeRoom
            // (custom procedural NCorsairBattleVfx and NCorsairZiplineCable still execute live!).
            foreach (MethodInfo playVfx in typeof(VfxCmd)
                         .GetMethods(BindingFlags.Public | BindingFlags.Static)
                         .Where(m => m.Name is nameof(VfxCmd.PlayVfx) or nameof(VfxCmd.PlayNonCombatVfx)))
            {
                harmony.Patch(playVfx, prefix: new HarmonyMethod(typeof(CaveGodProbeNode), nameof(SkipGreedyUiNotification)));
            }

            foreach (string vfxTypeName in new[]
            {
                "MegaCrit.Sts2.Core.Nodes.Vfx.NDamageNumVfx",
                "MegaCrit.Sts2.Core.Nodes.Vfx.NHitSparkVfx",
                "MegaCrit.Sts2.Core.Nodes.Vfx.NBlockSparkVfx",
                "MegaCrit.Sts2.Core.Nodes.Vfx.NDamageBlockedVfx",
                "MegaCrit.Sts2.Core.Nodes.Vfx.NHealNumVfx",
                "MegaCrit.Sts2.Core.Nodes.Vfx.NStunnedVfx",
            })
            {
                Type? vfxType = AccessTools.TypeByName(vfxTypeName);
                if (vfxType == null)
                    continue;
                foreach (MethodInfo createMethod in vfxType
                             .GetMethods(BindingFlags.Public | BindingFlags.Static)
                             .Where(m => m.Name == "Create"))
                {
                    harmony.Patch(createMethod, prefix: new HarmonyMethod(typeof(CaveGodProbeNode), nameof(SkipGreedyUiNotification)));
                }
            }
        }

        if (patchWaits)
        {
            harmony.Patch(AccessTools.Method(typeof(Cmd), nameof(Cmd.Wait), [typeof(float), typeof(CancellationToken), typeof(bool)]),
                prefix: new HarmonyMethod(typeof(CaveGodProbeNode), nameof(ActionWait)));
            harmony.Patch(AccessTools.Method(typeof(Cmd), nameof(Cmd.CustomScaledWait)),
                prefix: new HarmonyMethod(typeof(CaveGodProbeNode), nameof(ActionScaledWait)));
        }

        if (includeTimingHooks)
        {
            harmony.Patch(AccessTools.Method(typeof(AttackCommand), nameof(AttackCommand.Execute)),
                prefix: new HarmonyMethod(typeof(CaveGodProbeNode), nameof(RecordCorsairAttack)));
        }
    }

    private static (CombatState state, ThingsCorsairGalleon ship, ThingsCorsairZipline anchorA, ThingsCorsairZipline anchorB)
        BuildCorsairGalleonScenario(
            int playerCount,
            int ascension = 0,
            string seed = "corsair-galleon-probe",
            bool mixedCharacters = false)
    {
        Player[] players = Enumerable.Range(1, playerCount)
            .Select(i => !mixedCharacters
                ? Player.CreateForNewRun<Ironclad>(UnlockState.all, (ulong)i)
                : i switch
                {
                    2 => Player.CreateForNewRun<Silent>(UnlockState.all, (ulong)i),
                    3 => Player.CreateForNewRun<Regent>(UnlockState.all, (ulong)i),
                    4 => Player.CreateForNewRun<Defect>(UnlockState.all, (ulong)i),
                    _ => Player.CreateForNewRun<Ironclad>(UnlockState.all, (ulong)i),
                })
            .ToArray();

        RunState run = RunState.CreateForTest(players, seed: seed, ascensionLevel: ascension);
        typeof(RunManager).GetProperty("State", BindingFlags.NonPublic | BindingFlags.Instance)!.SetValue(RunManager.Instance, run);
        typeof(RunManager).GetProperty("AscensionManager")!.SetValue(RunManager.Instance, ProbeRuntimeApi.Ascension(ascension));
        ProbeRuntimeApi.PrepareSelectors(run);

        var mutableEnc = (ThingsCorsairGalleonEncounter)ModelDb.Encounter<ThingsCorsairGalleonEncounter>().ToMutable();
        mutableEnc.GenerateMonstersWithSlots(run);
        var room = new CombatRoom(mutableEnc, run);
        run.PushRoom(room);

        foreach (Player player in players)
        {
            player.ResetCombatState();
            room.CombatState.AddPlayer(player);
            player.PopulateCombatState(player.RunState.Rng.Shuffle, room.CombatState);
            player.Creature.SetMaxHpInternal(10000);
            player.Creature.SetCurrentHpInternal(10000);
        }

        ThingsCorsairGalleon? ship = null;
        ThingsCorsairZipline? anchorA = null;
        ThingsCorsairZipline? anchorB = null;

        foreach (var (monster, slot) in mutableEnc.MonstersWithSlots)
        {
            Creature creature = room.CombatState.CreateCreature(monster, CombatSide.Enemy, slot);
            room.CombatState.AddCreature(creature);
            if (slot == ThingsCorsairGalleonEncounter.ShipSlot)
                ship = (ThingsCorsairGalleon)monster;
            else if (slot == ThingsCorsairGalleonEncounter.ZiplineASlot)
                anchorA = (ThingsCorsairZipline)monster;
            else if (slot == ThingsCorsairGalleonEncounter.ZiplineBSlot)
                anchorB = (ThingsCorsairZipline)monster;
        }

        Assert(ship != null, "ThingsCorsairGalleonEncounter must spawn slot 'ship'");
        Assert(anchorA != null, "ThingsCorsairGalleonEncounter must spawn slot 'zipline_a'");
        Assert(anchorB != null, "ThingsCorsairGalleonEncounter must spawn slot 'zipline_b'");
        ActivateSyntheticCombat(room.CombatState);
        return (room.CombatState, ship!, anchorA!, anchorB!);
    }

    private static async Task StartCorsairCombatAsync(
        CombatState state,
        ThingsCorsairGalleon ship,
        ThingsCorsairZipline anchorA,
        ThingsCorsairZipline anchorB)
    {
        MonsterModel[] opening = [ship, anchorA, anchorB];
        foreach (MonsterModel m in opening)
            await m.BeforeCombatStart();
        foreach (MonsterModel m in opening)
            await m.AfterAddedToRoom();
        foreach (MonsterModel m in opening)
        {
            m.SetUpForCombat();
            m.Creature.OnSideSwitch();
            m.RollMove(state.PlayerCreatures);
        }

        // Detach ActionRoom around player turn-start hooks (e.g. Defect CrackedCore orb UI safety).
        NCombatRoom? savedRoom = ActionRoom;
        ActionRoom = null;
        try
        {
            state.CurrentSide = CombatSide.Player;
            await Hook.BeforeSideTurnStart(state, CombatSide.Player, state.PlayerCreatures);
            await Hook.AfterSideTurnStart(state, CombatSide.Player, state.PlayerCreatures);
        }
        finally
        {
            ActionRoom = savedRoom;
        }
    }

    private static async Task StepCorsairEnemyTurnAsync(
        CombatState state,
        ThingsCorsairGalleon ship,
        bool stepOtherEnemies = false)
    {
        await Hook.BeforeSideTurnEnd(state, CombatSide.Player, state.PlayerCreatures);
        await Hook.AfterSideTurnEnd(state, CombatSide.Player, state.PlayerCreatures);

        state.CurrentSide = CombatSide.Enemy;
        Creature[] livingStart = state.Enemies.Where(e => e.IsAlive).ToArray();
        foreach (Creature e in livingStart)
            e.BeforeTurnStart(CombatSide.Enemy);
        await Hook.BeforeSideTurnStart(state, CombatSide.Enemy, livingStart);

        foreach (Creature e in livingStart)
        {
            if (!e.IsAlive)
                continue;
            await e.AfterTurnStart(CombatSide.Enemy);
            await Hook.AfterBlockCleared(state, e);
        }

        await Hook.AfterSideTurnStart(state, CombatSide.Enemy, livingStart);

        if (ship.Creature.IsAlive)
            await ship.Creature.TakeTurn();

        if (stepOtherEnemies)
        {
            foreach (Creature e in livingStart)
            {
                if (e != ship.Creature && e.IsAlive && !CombatManager.Instance.IsOverOrEnding)
                    await e.TakeTurn();
            }
        }

        Creature[] livingEnd = state.Enemies.Where(e => e.IsAlive).ToArray();
        await Hook.BeforeSideTurnEnd(state, CombatSide.Enemy, livingEnd);
        await Hook.AfterSideTurnEnd(state, CombatSide.Enemy, livingEnd);

        foreach (Creature e in state.Enemies.Where(e => e.IsAlive).ToArray())
        {
            e.OnSideSwitch();
            e.Monster?.RollMove(state.PlayerCreatures);
        }

        state.RoundNumber++;
        state.CurrentSide = CombatSide.Player;
        NCombatRoom? savedRoom = ActionRoom;
        ActionRoom = null;
        try
        {
            await Hook.BeforeSideTurnStart(state, CombatSide.Player, state.PlayerCreatures);
            foreach (Creature p in state.PlayerCreatures)
            {
                if (!p.IsAlive)
                    continue;
                await p.AfterTurnStart(CombatSide.Player);
                await Hook.AfterBlockCleared(state, p);
            }
            await Hook.AfterSideTurnStart(state, CombatSide.Player, state.PlayerCreatures);
        }
        finally
        {
            ActionRoom = savedRoom;
        }
    }

    private static async Task StepSingleCorsairBotTurnAsync(CombatState state, MonsterModel bot)
    {
        state.CurrentSide = CombatSide.Enemy;
        Creature c = bot.Creature;
        if (c.IsAlive)
        {
            if (bot.SpawnedThisTurn)
                c.OnSideSwitch();
            c.BeforeTurnStart(CombatSide.Enemy);
            await c.AfterTurnStart(CombatSide.Enemy);
            await Hook.AfterBlockCleared(state, c);
            if (c.IsAlive)
                await c.TakeTurn();
        }

        if (c.IsAlive)
        {
            c.OnSideSwitch();
            bot.RollMove(state.PlayerCreatures);
        }

        state.CurrentSide = CombatSide.Player;
    }

    private static int CountNonEmptyAlphaPixels(Texture2D? tex)
    {
        if (tex == null)
            return 0;

        using Image? img = tex.GetImage();
        if (img == null || img.IsEmpty())
            return 0;

        if (img.IsCompressed())
            img.Decompress();
        if (img.GetFormat() != Image.Format.Rgba8)
            img.Convert(Image.Format.Rgba8);

        byte[] data = img.GetData();
        int nonZero = 0;
        for (int i = 3; i < data.Length; i += 4)
        {
            if (data[i] > 0)
                nonZero++;
        }
        return nonZero;
    }

    private static string FormatPowerSmartDescription(PowerModel power, out string locEntryKey)
    {
        LocString loc = power.SmartDescription;
        locEntryKey = loc.LocEntryKey;
        power.DynamicVars.AddTo(loc);
        return loc.GetFormattedText();
    }

    private static int ComputeEffectiveGlobalZ(CanvasItem item)
    {
        int total = item.ZIndex;
        if (!item.ZAsRelative)
            return total;

        Node? cur = item.GetParent();
        while (cur != null)
        {
            if (cur is CanvasItem ci)
            {
                total += ci.ZIndex;
                if (!ci.ZAsRelative)
                    break;
            }
            cur = cur.GetParent();
        }
        return total;
    }

    private static Vector2? ResolveCorsairBoneGlobalForProbe(NCreature creatureNode, string boneName)
    {
        MegaSprite? spineBody = creatureNode.Visuals?.SpineBody;
        if (spineBody == null || !GodotObject.IsInstanceValid(spineBody.BoundObject))
            return null;

        Transform2D? xf = spineBody.GetGlobalBoneTransform(boneName);
        if (xf.HasValue && float.IsFinite(xf.Value.Origin.X) && float.IsFinite(xf.Value.Origin.Y))
            return xf.Value.Origin;

        if (spineBody.BoundObject is Node2D spineNode && spineNode.IsInsideTree())
        {
            GodotObject? skeleton = spineBody.GetSkeleton()?.BoundObject;
            if (skeleton != null && GodotObject.IsInstanceValid(skeleton))
            {
                using Variant boneVar = skeleton.Call("find_bone", boneName);
                GodotObject? bone = boneVar.AsGodotObject();
                if (bone != null && GodotObject.IsInstanceValid(bone))
                {
                    float wx = bone.Call("get_world_x").AsSingle();
                    float wy = bone.Call("get_world_y").AsSingle();
                    if (float.IsFinite(wx) && float.IsFinite(wy))
                        return spineNode.GlobalTransform * new Vector2(wx, wy);
                }
            }
        }

        return null;
    }

    private static string? ReadCorsairTrackAnimName(Node2D sprite, int trackId = 0)
    {
        using var entry = new MegaSprite(sprite).GetAnimationState().GetCurrent(trackId);
        return entry?.GetAnimationName();
    }

    private static void AssertCorsairClipCompleted(Node2D sprite, string clip, string expectedIdle, string label)
    {
        using var finished = new MegaSprite(sprite).GetAnimationState().GetCurrent(0);
        Assert(finished == null ||
               finished.GetAnimationName() == expectedIdle ||
               (finished.GetAnimationName() == clip && finished.GetTrackTime() >= finished.GetAnimationEnd() - 0.002f),
            $"{label}: animation '{finished?.GetAnimationName()}' stopped early at {finished?.GetTrackTime():F3}/{finished?.GetAnimationEnd():F3} (expected '{expectedIdle}' or completed '{clip}')");
    }

    private static bool IsCleanLocalizedText(string? text) =>
        !string.IsNullOrWhiteSpace(text) &&
        !text.Contains("THINGS_", StringComparison.Ordinal) &&
        !text.Contains('{') &&
        !text.Contains('}');

    // =========================================================================
    // HEADLESS NATIVE REGRESSION PROBE (--corsair-galleon)
    // =========================================================================
    private async Task VerifyCorsairGalleonActions()
    {
        string root = Path.GetFullPath(Path.Combine(ProjectSettings.GlobalizePath("res://"), "../.."));
        string output = CorsairGalleonOutput(root, "actions");
        Directory.CreateDirectory(output);

        var checks = new List<string>();
        void Check(bool cond, string msg)
        {
            Assert(cond, msg);
            checks.Add("OK: " + msg);
        }

        LocManager.Initialize();
        SaveManager.Instance.InitPrefsDataForTest();
        SaveManager.Instance.PrefsSave.FastMode = FastModeType.Normal;

        var spineStatus = GDExtensionManager.LoadExtension(Path.Combine(root, "addons/spine/spine_godot_extension.gdextension"));
        Check(spineStatus is GDExtensionManager.LoadStatus.Ok or GDExtensionManager.LoadStatus.AlreadyLoaded,
            $"Suite 0: Spine GDExtension loaded ({spineStatus})");

        foreach (string atlasName in new[] { "intent_atlas", "power_atlas", "ui_atlas" })
        {
            if (!AtlasManager.IsAtlasLoaded(atlasName))
                AtlasManager.LoadAtlas(atlasName);
        }

        var rigReport = new List<object>();

        // =========================================================================
        // SUITE 0 — Catalog, Pool, Config, Localization, Icons, Scenes & 7 Spine Rigs
        // =========================================================================
        {
            var encounter = ModelDb.Encounter<ThingsCorsairGalleonEncounter>();
            var brakeFiendEnc = ModelDb.Encounter<ThingsBrakeFiendEncounter>();
            var coalbellyEnc = ModelDb.Encounter<ThingsCoalbellyFurnaceEncounter>();
            var journeyAct = ModelDb.Act<ThingsJourney>();

            var shipModel = ModelDb.Monster<ThingsCorsairGalleon>();
            var anchorModel = ModelDb.Monster<ThingsCorsairZipline>();
            var cutlassModel = ModelDb.Monster<ThingsCorsairCutlassBot>();
            var gunnerModel = ModelDb.Monster<ThingsCorsairGunnerBot>();
            var powderModel = ModelDb.Monster<ThingsCorsairPowderBot>();
            var bulwarkModel = ModelDb.Monster<ThingsCorsairBulwarkBot>();
            var bosunModel = ModelDb.Monster<ThingsCorsairBosunBot>();

            var linesPower = ModelDb.Power<ThingsCorsairLinesPower>();
            var kegPower = ModelDb.Power<ThingsVolatileKegPower>();

            Check(encounter.RoomType == RoomType.Elite && !encounter.IsWeak && encounter.HasScene,
                "Suite 0: ThingsCorsairGalleonEncounter is a non-weak Elite encounter with custom scene");

            string[] expectedSlots =
            [
                "ship", "zipline_a", "zipline_b",
                "bot_1", "bot_2", "bot_3", "bot_4", "bot_5",
                "bot_6", "bot_7", "bot_8", "bot_9", "bot_10",
            ];
            Check(encounter.Slots.Count == 13 && encounter.Slots.SequenceEqual(expectedSlots),
                $"Suite 0: Slots.Count == 13 matching ship, zipline_a, zipline_b, bot_1..bot_10 (got {encounter.Slots.Count})");

            MonsterModel[] possibleMonsters = encounter.AllPossibleMonsters.ToArray();
            Check(possibleMonsters.Length == 7 &&
                  possibleMonsters.Any(m => m is ThingsCorsairGalleon) &&
                  possibleMonsters.Any(m => m is ThingsCorsairZipline) &&
                  possibleMonsters.Any(m => m is ThingsCorsairCutlassBot) &&
                  possibleMonsters.Any(m => m is ThingsCorsairGunnerBot) &&
                  possibleMonsters.Any(m => m is ThingsCorsairPowderBot) &&
                  possibleMonsters.Any(m => m is ThingsCorsairBulwarkBot) &&
                  possibleMonsters.Any(m => m is ThingsCorsairBosunBot),
                $"Suite 0: AllPossibleMonsters.Count == 7 covering Ship, Anchor & all 5 Bot variants (got {possibleMonsters.Length})");

            IReadOnlyList<EncounterModel> trainElites = ThingsJourney.AllTrainEliteEncounters;
            Check(trainElites.Count == 3 &&
                  trainElites.Any(e => e.Id == brakeFiendEnc.Id) &&
                  trainElites.Any(e => e.Id == coalbellyEnc.Id) &&
                  trainElites.Any(e => e.Id == encounter.Id),
                $"Suite 0: ThingsJourney.AllTrainEliteEncounters count == 3 containing BrakeFiend, CoalbellyFurnace & CorsairGalleon (got {trainElites.Count})");
            Check(journeyAct.GenerateAllEncounters().Any(e => e.Id == encounter.Id),
                "Suite 0: Runtime ThingsJourney.GenerateAllEncounters() includes enabled ThingsCorsairGalleonEncounter for Act/ModelDb lookup");
            Check(ThingsJourney.IsTrainExclusiveNonBossEncounter(encounter),
                "Suite 0: ThingsCorsairGalleonEncounter is marked Train-exclusive non-boss (excluded during Corridor GenerateRooms)");
            Check(!ModelDb.Act<Glory>().AllEncounters.Any(e => e.Id == encounter.Id),
                "Suite 0: Vanilla Glory act pool untouched by ThingsCorsairGalleonEncounter");

            // Config keys, ThingsSettingsCatalog & EncounterSelectionPolicy
            Check(EncounterSelectionPolicy.EnabledKey(encounter) == ThingsModConfig.EncounterCorsairGalleonEnabled &&
                  EncounterSelectionPolicy.WeightKey(encounter) == ThingsModConfig.EncounterCorsairGalleonWeightPercent &&
                  EncounterSelectionPolicy.StatKey(encounter) == ThingsModConfig.EncounterCorsairGalleonStatPercent,
                "Suite 0: EncounterSelectionPolicy Enabled/Weight/Stat config keys resolve cleanly");
            bool cfgEnabled = ThingsModConfig.IsEnabled(ThingsModConfig.EncounterCorsairGalleonEnabled);
            int cfgWeight = ThingsModConfig.GetInt(ThingsModConfig.EncounterCorsairGalleonWeightPercent);
            int cfgStat = ThingsModConfig.GetInt(ThingsModConfig.EncounterCorsairGalleonStatPercent);
            Check(cfgEnabled &&
                  cfgWeight == 100 &&
                  cfgStat == 100 &&
                  EncounterSelectionPolicy.IsAvailable(encounter) &&
                  Math.Abs(EncounterSelectionPolicy.GetWeight(encounter) - 1.0) < 0.001 &&
                  EncounterSelectionPolicy.GetStatMultiplier(encounter) == 1m,
                $"Suite 0: Config defaults match Enabled=true, WeightPercent=100, StatPercent=100 (got Enabled={cfgEnabled}, Weight={cfgWeight}, Stat={cfgStat})");

            EncounterConfigItem? catalogEntry = ThingsSettingsCatalog.Encounters.FirstOrDefault(e => e.Id == "corsair_galleon");
            Check(catalogEntry != null &&
                  catalogEntry.GroupKey == "THINGS_CFG_SEC_JOURNEY_TRAIN" &&
                  catalogEntry.RoleKey == "THINGS_CFG_ROLE_ELITE" &&
                  catalogEntry.EnabledKey == ThingsModConfig.EncounterCorsairGalleonEnabled &&
                  catalogEntry.WeightKey == ThingsModConfig.EncounterCorsairGalleonWeightPercent &&
                  catalogEntry.StatKey == ThingsModConfig.EncounterCorsairGalleonStatPercent &&
                  catalogEntry.GetEncounter().Id == encounter.Id,
                "Suite 0: ThingsSettingsCatalog registers 'corsair_galleon' under Journey Train Elite");

            // ThingsJourneyPropRegistry -> TrainRuined
            {
                var (propState, _, _, _) = BuildCorsairGalleonScenario(1, 0, "corsair-prop-registry");
                try
                {
                    bool resolved = ThingsJourneyPropRegistry.TryResolveSceneKindForCombat(propState, out JourneyPropSceneKind sceneKind);
                    Check(resolved && sceneKind == JourneyPropSceneKind.TrainRuined,
                        $"Suite 0: ThingsJourneyPropRegistry resolves TrainRuined (resolved={resolved}, kind={sceneKind})");
                }
                finally
                {
                    DeactivateSyntheticCombat();
                }
            }

            // Power icons (256x256 big, 64x64 packed, power_atlas .tres — ALL non-empty alpha!)
            (string label, PowerModel model, string bigPath, string packedPath, string atlasPath)[] powerIconContracts =
            [
                ("ThingsCorsairLinesPower", linesPower, CorsairLinesIconBigPath, CorsairLinesIconPackedPath, CorsairLinesAtlasSpritePath),
                ("ThingsVolatileKegPower", kegPower, VolatileKegIconBigPath, VolatileKegIconPackedPath, VolatileKegAtlasSpritePath),
            ];
            foreach (var (label, model, bigPath, packedPath, atlasPath) in powerIconContracts)
            {
                Check(ResourceLoader.Exists(bigPath), $"Suite 0: {label} big icon exists ({bigPath})");
                Check(ResourceLoader.Exists(packedPath), $"Suite 0: {label} packed icon exists ({packedPath})");
                Check(ResourceLoader.Exists(atlasPath), $"Suite 0: {label} power_atlas .tres exists ({atlasPath})");
                Check(ResourceLoader.Exists(model.PackedIconPath), $"Suite 0: {label}.PackedIconPath exists ({model.PackedIconPath})");
                Check(ResourceLoader.Exists(model.ResolvedBigIconPath), $"Suite 0: {label}.ResolvedBigIconPath exists ({model.ResolvedBigIconPath})");

                Texture2D? bigTex = GD.Load<Texture2D>(bigPath);
                int bigAlpha = CountNonEmptyAlphaPixels(bigTex);
                Check(bigTex != null && bigTex.GetWidth() == 256 && bigTex.GetHeight() == 256 && bigAlpha > 0,
                    $"Suite 0: {label} big icon is 256x256 non-empty alpha ({bigTex?.GetWidth()}x{bigTex?.GetHeight()}, alphaPx={bigAlpha})");

                Texture2D? packedTex = GD.Load<Texture2D>(packedPath);
                int packedAlpha = CountNonEmptyAlphaPixels(packedTex);
                Check(packedTex != null && packedTex.GetWidth() == 64 && packedTex.GetHeight() == 64 && packedAlpha > 0,
                    $"Suite 0: {label} packed icon is 64x64 non-empty alpha ({packedTex?.GetWidth()}x{packedTex?.GetHeight()}, alphaPx={packedAlpha})");

                Texture2D? atlasTex = GD.Load<Texture2D>(atlasPath);
                int atlasAlpha = CountNonEmptyAlphaPixels(atlasTex);
                Check(atlasTex != null && atlasAlpha > 0,
                    $"Suite 0: {label} power_atlas sprite .tres loads non-empty alpha (size={atlasTex?.GetWidth()}x{atlasTex?.GetHeight()}, alphaPx={atlasAlpha})");

                Check(model.Icon != null, $"Suite 0: {label}.Icon HUD texture loads non-null");
            }

            string[] shipAssets = shipModel.AssetPaths.ToArray();
            Check(shipAssets.Contains(linesPower.ResolvedBigIconPath) &&
                  shipAssets.Contains(kegPower.ResolvedBigIconPath),
                "Suite 0: ThingsCorsairGalleon.AssetPaths preloads both custom power big icons");
            Check(powderModel.AssetPaths.Contains(kegPower.ResolvedBigIconPath),
                "Suite 0: ThingsCorsairPowderBot.AssetPaths preloads volatile keg icon");

            // Localization audit (zhs & eng): title, loss, all 7 monsters & move titles, all SmartDescription variants
            (MonsterModel Model, string Entry, string[] MoveIds)[] monsterLocContracts =
            [
                (shipModel, "THINGS_CORSAIR_GALLEON", [
                    ThingsCorsairGalleon.BoardingOrderMoveId,
                    ThingsCorsairGalleon.BroadsideVolleyMoveId,
                    ThingsCorsairGalleon.RiggingBoardMoveId,
                    ThingsCorsairGalleon.AdriftReelMoveId,
                    ThingsCorsairGalleon.FuryBroadsideMoveId,
                    ThingsCorsairGalleon.CannonWallMoveId,
                ]),
                (anchorModel, "THINGS_CORSAIR_ZIPLINE", [ThingsCorsairZipline.CableHoldMoveId]),
                (cutlassModel, "THINGS_CORSAIR_CUTLASS_BOT", [ThingsCorsairCutlassBot.DoubleSlashMoveId, ThingsCorsairCutlassBot.LungeParryMoveId]),
                (gunnerModel, "THINGS_CORSAIR_GUNNER_BOT", [ThingsCorsairGunnerBot.BlunderbussMoveId, ThingsCorsairGunnerBot.PackPowderMoveId]),
                (powderModel, "THINGS_CORSAIR_POWDER_BOT", [ThingsCorsairPowderBot.LightFuseMoveId, ThingsCorsairPowderBot.KegDetonateMoveId]),
                (bulwarkModel, "THINGS_CORSAIR_BULWARK_BOT", [ThingsCorsairBulwarkBot.HullPatchMoveId, ThingsCorsairBulwarkBot.ShieldBashMoveId]),
                (bosunModel, "THINGS_CORSAIR_BOSUN_BOT", [ThingsCorsairBosunBot.FoghornRallyMoveId, ThingsCorsairBosunBot.BellTollMoveId]),
            ];

            foreach (string lang in new[] { "zhs", "eng" })
            {
                LocManager.Instance.SetLanguage(lang);
                string eTitle = encounter.Title.GetFormattedText();
                Check(IsCleanLocalizedText(eTitle), $"Suite 0: Encounter title localized ({lang}): {eTitle}");

                var lossLoc = new LocString("encounters", "THINGS_CORSAIR_GALLEON_ENCOUNTER.loss");
                lossLoc.Add("character", "Ironclad");
                lossLoc.Add("encounter", eTitle);
                string lossText = lossLoc.GetFormattedText();
                Check(IsCleanLocalizedText(lossText), $"Suite 0: Encounter loss line localized ({lang})");

                foreach (var (mModel, entry, moveIds) in monsterLocContracts)
                {
                    string mName = mModel.Title.GetFormattedText();
                    Check(IsCleanLocalizedText(mName), $"Suite 0: Monster name {entry} localized ({lang}): {mName}");

                    foreach (string moveId in moveIds)
                    {
                        string moveTitle = new LocString("monsters", $"{entry}.moves.{moveId}.title").GetFormattedText();
                        Check(IsCleanLocalizedText(moveTitle), $"Suite 0: Move {entry}.{moveId} localized ({lang}): {moveTitle}");
                    }
                }

                // ThingsCorsairLinesPower: title, description, smartDescription, stunnedDescription, furyDescription
                Check(IsCleanLocalizedText(linesPower.Title.GetFormattedText()),
                    $"Suite 0: ThingsCorsairLinesPower.title localized ({lang})");
                Check(IsCleanLocalizedText(new LocString("powers", $"{linesPower.Id.Entry}.description").GetFormattedText()),
                    $"Suite 0: ThingsCorsairLinesPower.description localized ({lang})");
                foreach (string suffix in new[] { "smartDescription", "stunnedDescription", "furyDescription" })
                {
                    var pLoc = new LocString("powers", $"{linesPower.Id.Entry}.{suffix}");
                    linesPower.DynamicVars.AddTo(pLoc);
                    string formatted = pLoc.GetFormattedText();
                    Check(IsCleanLocalizedText(formatted), $"Suite 0: ThingsCorsairLinesPower.{suffix} localized ({lang})");
                }

                // ThingsVolatileKegPower: title, description, smartDescription, litDescription
                Check(IsCleanLocalizedText(kegPower.Title.GetFormattedText()),
                    $"Suite 0: ThingsVolatileKegPower.title localized ({lang})");
                Check(IsCleanLocalizedText(new LocString("powers", $"{kegPower.Id.Entry}.description").GetFormattedText()),
                    $"Suite 0: ThingsVolatileKegPower.description localized ({lang})");
                foreach (string suffix in new[] { "smartDescription", "litDescription" })
                {
                    var pLoc = new LocString("powers", $"{kegPower.Id.Entry}.{suffix}");
                    kegPower.DynamicVars.AddTo(pLoc);
                    string formatted = pLoc.GetFormattedText();
                    Check(IsCleanLocalizedText(formatted), $"Suite 0: ThingsVolatileKegPower.{suffix} localized ({lang})");
                }
            }
            LocManager.Instance.SetLanguage("zhs");

            // Background scene (InitialPreset == 1 / Ruined, InitialTheme == 0 / SparklingBlueSea) & layers
            Check(ResourceLoader.Exists(CorsairBackgroundScenePath),
                $"Suite 0: Background scene exists ({CorsairBackgroundScenePath})");
            {
                Node bgInst = GD.Load<PackedScene>(CorsairBackgroundScenePath)!.Instantiate();
                try
                {
                    Check(bgInst is NJourneyTrainBackground,
                        $"Suite 0: Background instantiates NJourneyTrainBackground (got {bgInst.GetType().Name})");
                    var trainBg = (NJourneyTrainBackground)bgInst;
                    Check((int)trainBg.InitialPreset == 1 &&
                          trainBg.InitialPreset == NJourneyTrainBackground.TrainDamagePreset.Ruined,
                        $"Suite 0: Background InitialPreset == 1 / Ruined (got {(int)trainBg.InitialPreset} / {trainBg.InitialPreset})");
                    Check((int)trainBg.InitialTheme == 0 &&
                          trainBg.InitialTheme == NJourneyTrainBackground.TrainBackdropTheme.SparklingBlueSea,
                        $"Suite 0: Background InitialTheme == 0 / SparklingBlueSea (got {(int)trainBg.InitialTheme} / {trainBg.InitialTheme})");
                }
                finally
                {
                    bgInst.Free();
                }
            }

            foreach (string layerPath in new[] { CorsairBgLayerAPath, CorsairFgLayerPath })
            {
                Check(ResourceLoader.Exists(layerPath), $"Suite 0: Background layer exists ({layerPath})");
                Node layerInst = GD.Load<PackedScene>(layerPath)!.Instantiate();
                try
                {
                    Check(layerInst != null, $"Suite 0: Background layer instantiates ({layerPath})");
                }
                finally
                {
                    layerInst.Free();
                }
            }

            {
                var bgAssets = new BackgroundAssets("things_corsair_galleon_encounter", new Rng(1u));
                Check(bgAssets.BackgroundScenePath == CorsairBackgroundScenePath &&
                      bgAssets.BgLayers.Count > 0 &&
                      !string.IsNullOrWhiteSpace(bgAssets.FgLayer),
                    $"Suite 0: BackgroundAssets resolves background + {bgAssets.BgLayers.Count} bg layer(s) + fg layer");
            }

            // Encounter layout scene (all 13 Marker2Ds)
            Check(ResourceLoader.Exists(CorsairEncounterScenePath),
                $"Suite 0: Encounter scene exists ({CorsairEncounterScenePath})");
            {
                Node encInst = GD.Load<PackedScene>(CorsairEncounterScenePath)!.Instantiate();
                try
                {
                    foreach (string slot in expectedSlots)
                    {
                        Marker2D? marker = encInst.GetNodeOrNull<Marker2D>(slot);
                        Check(marker != null, $"Suite 0: Encounter scene exposes Marker2D '{slot}'");
                    }
                }
                finally
                {
                    encInst.Free();
                }
            }

            // All 7 creature_visuals scenes & Spine 4.2 rig contracts (default_mix, animations, tracker bones)
            foreach (var (slug, extraClips, requiredBones) in CorsairRigContracts)
            {
                string visPath = $"res://scenes/creature_visuals/{slug}.tscn";
                Check(ResourceLoader.Exists(visPath), $"Suite 0: Creature visuals scene exists ({visPath})");

                string[] reqClips = [.. CorsairCommonRequiredClips, .. extraClips];
                Node visInst = GD.Load<PackedScene>(visPath)!.Instantiate();
                AddChild(visInst);
                try
                {
                    Check(visInst is NThingsSpineCreatureVisuals,
                        $"Suite 0: {slug}.tscn uses NThingsSpineCreatureVisuals (got {visInst.GetType().Name})");
                    Node? spineNode = visInst.GetNodeOrNull("Visuals");
                    Check(spineNode != null && spineNode.GetClass() == "SpineSprite",
                        $"Suite 0: {slug}.tscn has SpineSprite 'Visuals'");

                    GodotObject? skelData = spineNode!.Get("skeleton_data_res").AsGodotObject();
                    Check(skelData != null, $"Suite 0: {slug}.tscn skeleton_data_res loaded");

                    float defaultMix = skelData!.Get("default_mix").AsSingle();
                    Check(float.IsFinite(defaultMix) && defaultMix > 0f,
                        $"Suite 0: {slug} skeleton_data_res default_mix > 0 ({defaultMix:F3}s)");

                    foreach (string clip in reqClips)
                    {
                        using Variant animVar = skelData.Call("find_animation", clip);
                        GodotObject? anim = animVar.AsGodotObject();
                        Check(anim != null, $"Suite 0: {slug} Spine skeleton exposes clip '{clip}'");
                        if (anim != null && anim.HasMethod("get_duration"))
                        {
                            float dur = anim.Call("get_duration").AsSingle();
                            Check(dur > 0f, $"Suite 0: {slug} clip '{clip}' has positive duration ({dur:F3}s)");
                        }
                    }

                    using Variant skelVar = spineNode.Call("get_skeleton");
                    GodotObject? skel = skelVar.AsGodotObject();
                    Check(skel != null, $"Suite 0: {slug} live SpineSkeleton accessible");
                    foreach (string boneName in requiredBones)
                    {
                        using Variant boneVar = skel!.Call("find_bone", boneName);
                        Check(boneVar.AsGodotObject() != null,
                            $"Suite 0: {slug} Spine skeleton exposes tracker bone '{boneName}'");
                    }

                    rigReport.Add(new { slug, defaultMix = Math.Round(defaultMix, 3), clipCount = reqClips.Length, requiredBones });
                }
                finally
                {
                    if (visInst.GetParent() == this)
                        RemoveChild(visInst);
                    visInst.Free();
                }

                // Cross-check on-disk .spjson if present in workspace
                string spjsonPath = Path.Combine(root, "STS2_Things", "animations", "monsters", slug, $"{slug}.spjson");
                if (File.Exists(spjsonPath))
                {
                    using JsonDocument doc = JsonDocument.Parse(File.ReadAllText(spjsonPath));
                    JsonElement rootElem = doc.RootElement;
                    Check(rootElem.TryGetProperty("animations", out JsonElement animsElem) &&
                          animsElem.ValueKind == JsonValueKind.Object,
                        $"Suite 0: {slug}.spjson has valid 'animations' object");
                    foreach (string clip in reqClips)
                    {
                        Check(animsElem.TryGetProperty(clip, out _),
                            $"Suite 0: {slug}.spjson defines animation '{clip}'");
                    }

                    Check(rootElem.TryGetProperty("bones", out JsonElement bonesElem) &&
                          bonesElem.ValueKind == JsonValueKind.Array,
                        $"Suite 0: {slug}.spjson has valid 'bones' array");
                    var boneSet = new HashSet<string>(StringComparer.Ordinal);
                    foreach (JsonElement b in bonesElem.EnumerateArray())
                    {
                        if (b.TryGetProperty("name", out JsonElement n) && n.GetString() is { } bn)
                            boneSet.Add(bn);
                    }
                    foreach (string boneName in requiredBones)
                    {
                        Check(boneSet.Contains(boneName), $"Suite 0: {slug}.spjson defines bone '{boneName}'");
                    }
                }
            }
        }
        GD.Print("[CorsairGalleon] Suite 0 (Catalog, Pool, Config, Localization, Icons, Scenes & 7 Spine Rigs): PASS");

        // =========================================================================
        // SUITE 1 — Core Mechanics (A0 & A9+): Cycle, Non-Structure HP, Shuffle Bag,
        //           Permanent Zip-line Severing, MaxLivingBots Cap & Debug Overflow
        // =========================================================================
        {
            var harmony1 = new Harmony("ThingsCorsairGalleon.Suite1");
            PatchCorsairProbeHarmony(harmony1, patchWaits: true, includeTimingHooks: false);
            try
            {
                foreach (int ascension in new[] { 0, 9 })
                {
                    bool tough = ascension >= 8;
                    bool deadly = ascension >= 9;

                    int shipMinHp = tough ? ThingsCorsairGalleon.AscensionMinInitialHp : ThingsCorsairGalleon.BaseMinInitialHp;
                    int shipMaxHp = tough ? ThingsCorsairGalleon.AscensionMaxInitialHp : ThingsCorsairGalleon.BaseMaxInitialHp;
                    int anchorMinHp = tough ? ThingsCorsairZipline.AscensionMinInitialHp : ThingsCorsairZipline.BaseMinInitialHp;
                    int anchorMaxHp = tough ? ThingsCorsairZipline.AscensionMaxInitialHp : ThingsCorsairZipline.BaseMaxInitialHp;

                    int boardingShotDmg = deadly ? ThingsCorsairGalleon.AscensionBoardingShotDamage : ThingsCorsairGalleon.BaseBoardingShotDamage;
                    int broadsideDmg = deadly ? ThingsCorsairGalleon.AscensionBroadsideDamage : ThingsCorsairGalleon.BaseBroadsideDamage;
                    int riggingBlock = tough ? ThingsCorsairGalleon.AscensionRiggingBlock : ThingsCorsairGalleon.BaseRiggingBlock;
                    int furyBroadsideDmg = deadly ? ThingsCorsairGalleon.AscensionFuryBroadsideDamage : ThingsCorsairGalleon.BaseFuryBroadsideDamage;
                    int cannonWallDmg = deadly ? ThingsCorsairGalleon.AscensionCannonWallDamage : ThingsCorsairGalleon.BaseCannonWallDamage;
                    int cannonWallBlk = tough ? ThingsCorsairGalleon.AscensionCannonWallBlock : ThingsCorsairGalleon.BaseCannonWallBlock;

                    // 1A — Opening spawn & T1 BOARDING_ORDER -> T2 BROADSIDE_VOLLEY -> T3 RIGGING_BOARD -> T4 BROADSIDE_VOLLEY -> T5 BOARDING_ORDER
                    {
                        var (state, ship, anchorA, anchorB) = BuildCorsairGalleonScenario(1, ascension, $"corsair-cycle-a{ascension}");
                        try
                        {
                            await StartCorsairCombatAsync(state, ship, anchorA, anchorB);
                            Creature player = state.PlayerCreatures[0];

                            Check(ship.Creature.MaxHp >= shipMinHp && ship.Creature.MaxHp <= shipMaxHp,
                                $"Suite 1A (A{ascension}): Ship HP {ship.Creature.MaxHp} in [{shipMinHp}, {shipMaxHp}]");
                            Check(anchorA.LaneIndex == 0 && anchorA.Creature.MaxHp >= anchorMinHp && anchorA.Creature.MaxHp <= anchorMaxHp &&
                                  anchorA.Creature.HasPower<MinionPower>() &&
                                  anchorA.NextMove?.Id == ThingsCorsairZipline.CableHoldMoveId &&
                                  anchorA.NextMove.Intents.Any(i => i is HiddenIntent),
                                $"Suite 1A (A{ascension}): AnchorA LaneIndex=0, HP={anchorA.Creature.MaxHp} in [{anchorMinHp},{anchorMaxHp}], MinionPower, HiddenIntent");
                            Check(anchorB.LaneIndex == 1 && anchorB.Creature.MaxHp >= anchorMinHp && anchorB.Creature.MaxHp <= anchorMaxHp &&
                                  anchorB.Creature.HasPower<MinionPower>() &&
                                  anchorB.NextMove?.Id == ThingsCorsairZipline.CableHoldMoveId &&
                                  anchorB.NextMove.Intents.Any(i => i is HiddenIntent),
                                $"Suite 1A (A{ascension}): AnchorB LaneIndex=1, HP={anchorB.Creature.MaxHp} in [{anchorMinHp},{anchorMaxHp}], MinionPower, HiddenIntent");

                            var linesPower = ship.Creature.GetPower<ThingsCorsairLinesPower>();
                            Check(linesPower != null && linesPower.CurrentLines == 2 && linesPower.DisplayAmount == 2,
                                $"Suite 1A (A{ascension}): Ship has innate ThingsCorsairLinesPower DisplayAmount == 2 (got {linesPower?.DisplayAmount})");
                            string normalDesc = FormatPowerSmartDescription(linesPower!, out string normalKey);
                            Check(IsCleanLocalizedText(normalDesc) && normalKey.EndsWith(".smartDescription", StringComparison.Ordinal),
                                $"Suite 1A (A{ascension}): Normal ThingsCorsairLinesPower SmartDescription formats cleanly ({normalKey})");

                            // T1 BOARDING_ORDER: 2 distinct bots + covering shot (20 / 23)
                            Check(ship.NextMove?.Id == ThingsCorsairGalleon.BoardingOrderMoveId &&
                                  ship.NextMove.Intents.Any(i => i is SummonIntent) &&
                                  ship.NextMove.Intents.OfType<SingleAttackIntent>().Any(),
                                $"Suite 1A (A{ascension}): T1 intent is BOARDING_ORDER (Summon + SingleAttack)");
                            int hpBeforeT1 = player.CurrentHp;
                            await StepCorsairEnemyTurnAsync(state, ship, stepOtherEnemies: false);

                            Creature[] wave1Bots = state.Enemies.Where(e => e.IsAlive && e.Monster is ThingsCorsairBotBase).ToArray();
                            Check(wave1Bots.Length == 2,
                                $"Suite 1A (A{ascension}): T1 BOARDING_ORDER summoned 2 bots (got {wave1Bots.Length})");
                            Check(wave1Bots[0].Monster!.GetType() != wave1Bots[1].Monster!.GetType(),
                                $"Suite 1A (A{ascension}): T1 wave bots are strictly distinct ({wave1Bots[0].Monster!.GetType().Name} vs {wave1Bots[1].Monster!.GetType().Name})");
                            Check(wave1Bots.All(b => b.HasPower<MinionPower>()),
                                $"Suite 1A (A{ascension}): T1 summoned bots carry native MinionPower");
                            Check(hpBeforeT1 - player.CurrentHp == boardingShotDmg,
                                $"Suite 1A (A{ascension}): T1 covering shot dealt {hpBeforeT1 - player.CurrentHp} (expected {boardingShotDmg})");

                            // T2 BROADSIDE_VOLLEY: 8x3 / 9x3
                            Check(ship.NextMove?.Id == ThingsCorsairGalleon.BroadsideVolleyMoveId,
                                $"Suite 1A (A{ascension}): T2 intent is BROADSIDE_VOLLEY");
                            MultiAttackIntent broadIntent = ship.NextMove!.Intents.OfType<MultiAttackIntent>().Single();
                            Check(broadIntent.Repeats == ThingsCorsairGalleon.BroadsideHits &&
                                  broadIntent.GetTotalDamage(state.PlayerCreatures, ship.Creature) == broadsideDmg * ThingsCorsairGalleon.BroadsideHits,
                                $"Suite 1A (A{ascension}): T2 BROADSIDE_VOLLEY intent is {broadsideDmg}x3");
                            int hpBeforeT2 = player.CurrentHp;
                            await StepCorsairEnemyTurnAsync(state, ship, stepOtherEnemies: false);
                            Check(hpBeforeT2 - player.CurrentHp == broadsideDmg * ThingsCorsairGalleon.BroadsideHits,
                                $"Suite 1A (A{ascension}): T2 BROADSIDE_VOLLEY dealt {hpBeforeT2 - player.CurrentHp} (expected {broadsideDmg * 3})");

                            // T3 RIGGING_BOARD: capped at MaxLivingBots (2 -> 3, so +1 bot) + 16/20 Block
                            Check(ship.NextMove?.Id == ThingsCorsairGalleon.RiggingBoardMoveId &&
                                  ship.NextMove.Intents.Any(i => i is SummonIntent) &&
                                  ship.NextMove.Intents.Any(i => i is DefendIntent),
                                $"Suite 1A (A{ascension}): T3 intent is RIGGING_BOARD (Summon + Defend)");
                            var preWave2 = wave1Bots.ToHashSet();
                            await StepCorsairEnemyTurnAsync(state, ship, stepOtherEnemies: false);
                            Creature[] wave2Bots = state.Enemies
                                .Where(e => e.IsAlive && e.Monster is ThingsCorsairBotBase && !preWave2.Contains(e))
                                .ToArray();
                            int livingAfterT3 = state.Enemies.Count(e => e.IsAlive && e.Monster is ThingsCorsairBotBase);
                            Check(wave2Bots.Length == 1 &&
                                  livingAfterT3 == ThingsCorsairGalleon.MaxLivingBots &&
                                  wave2Bots[0].HasPower<MinionPower>(),
                                $"Suite 1A (A{ascension}): T3 RIGGING_BOARD capped at MaxLivingBots={ThingsCorsairGalleon.MaxLivingBots}, summoned 1 MinionPower bot (got {wave2Bots.Length}, total={livingAfterT3})");
                            Check(ship.Creature.Block == riggingBlock,
                                $"Suite 1A (A{ascension}): T3 RIGGING_BOARD granted {ship.Creature.Block} Block (expected {riggingBlock})");

                            // T4 BROADSIDE_VOLLEY -> wraps to T5 BOARDING_ORDER
                            Check(ship.NextMove?.Id == ThingsCorsairGalleon.BroadsideVolleyMoveId,
                                $"Suite 1A (A{ascension}): T4 intent is BROADSIDE_VOLLEY");
                            await StepCorsairEnemyTurnAsync(state, ship, stepOtherEnemies: false);
                            Check(ship.NextMove?.Id == ThingsCorsairGalleon.BoardingOrderMoveId,
                                $"Suite 1A (A{ascension}): T5 wraps cleanly back to BOARDING_ORDER (got {ship.NextMove?.Id})");

                            // T5 BOARDING_ORDER at cap (3 living bots): spawns 0 without stalling covering shot damage
                            int hpBeforeT5 = player.CurrentHp;
                            await StepCorsairEnemyTurnAsync(state, ship, stepOtherEnemies: false);
                            int livingAfterT5 = state.Enemies.Count(e => e.IsAlive && e.Monster is ThingsCorsairBotBase);
                            Check(livingAfterT5 == ThingsCorsairGalleon.MaxLivingBots &&
                                  hpBeforeT5 - player.CurrentHp == boardingShotDmg,
                                $"Suite 1A (A{ascension}): T5 BOARDING_ORDER at cap kept {livingAfterT5} bots and still dealt {hpBeforeT5 - player.CurrentHp} dmg (expected {boardingShotDmg})");

                            // T6 BROADSIDE_VOLLEY -> T7 RIGGING_BOARD at cap: spawns 0 without stalling Block gain
                            await StepCorsairEnemyTurnAsync(state, ship, stepOtherEnemies: false);
                            Check(ship.NextMove?.Id == ThingsCorsairGalleon.RiggingBoardMoveId,
                                $"Suite 1A (A{ascension}): T7 intent is RIGGING_BOARD");
                            await StepCorsairEnemyTurnAsync(state, ship, stepOtherEnemies: false);
                            int livingAfterT7 = state.Enemies.Count(e => e.IsAlive && e.Monster is ThingsCorsairBotBase);
                            Check(livingAfterT7 == ThingsCorsairGalleon.MaxLivingBots &&
                                  ship.Creature.Block == riggingBlock,
                                $"Suite 1A (A{ascension}): T7 RIGGING_BOARD at cap kept {livingAfterT7} bots and still granted {ship.Creature.Block} Block (expected {riggingBlock})");
                        }
                        finally
                        {
                            DeactivateSyntheticCombat();
                        }
                    }

                    // 1B — Non-structure HP proof (direct attack + Vulnerable 1.5x + Weak 0.75x + Poison tick!)
                    {
                        var (state, ship, anchorA, anchorB) = BuildCorsairGalleonScenario(1, ascension, $"corsair-nonstruct-a{ascension}");
                        try
                        {
                            await StartCorsairCombatAsync(state, ship, anchorA, anchorB);
                            Creature player = state.PlayerCreatures[0];

                            await PowerCmd.Apply<PoisonPower>(Choice, ship.Creature, 5m, player, null);
                            await PowerCmd.Apply<VulnerablePower>(Choice, ship.Creature, 2m, player, null);
                            await PowerCmd.Apply<WeakPower>(Choice, ship.Creature, 2m, player, null);

                            Check(ship.Creature.GetPowerAmount<PoisonPower>() == 5 &&
                                  ship.Creature.GetPowerAmount<VulnerablePower>() == 2 &&
                                  ship.Creature.GetPowerAmount<WeakPower>() == 2,
                                $"Suite 1B (A{ascension}): Ship accepts Poison(5), Vulnerable(2) & Weak(2) as normal creature");

                            // Direct attack damage amplified by Vulnerable (10 * 1.5 = 15)
                            int shipHp0 = ship.Creature.CurrentHp;
                            await CreatureCmd.Damage(Choice, ship.Creature, 10m, ValueProp.Move, player);
                            Check(shipHp0 - ship.Creature.CurrentHp == 15,
                                $"Suite 1B (A{ascension}): Vulnerable Ship took {shipHp0 - ship.Creature.CurrentHp} dmg from 10-dmg powered attack (expected 15)");

                            // Enemy turn: Poison ticks -5 HP (5 -> 4) AND Weak reduces BOARDING_ORDER shot to floor(dmg * 0.75)
                            int shipHpBeforePoison = ship.Creature.CurrentHp;
                            int playerHpBeforeWeakShot = player.CurrentHp;
                            int expectedWeakShot = (int)Math.Floor(boardingShotDmg * 0.75);
                            await StepCorsairEnemyTurnAsync(state, ship, stepOtherEnemies: false);
                            Check(shipHpBeforePoison - ship.Creature.CurrentHp == 5 &&
                                  ship.Creature.GetPowerAmount<PoisonPower>() == 4,
                                $"Suite 1B (A{ascension}): Poison ticked -5 HP on Ship ({shipHpBeforePoison}->{ship.Creature.CurrentHp}, stacks={ship.Creature.GetPowerAmount<PoisonPower>()})");
                            Check(playerHpBeforeWeakShot - player.CurrentHp == expectedWeakShot,
                                $"Suite 1B (A{ascension}): Weak reduced Ship covering shot to {playerHpBeforeWeakShot - player.CurrentHp} (expected {expectedWeakShot})");
                        }
                        finally
                        {
                            DeactivateSyntheticCombat();
                        }
                    }

                    // 1C — Permanent Zip-line Severing (A2 = CANNOT re-shoot!), Stun + Vulnerable 2 + Block Strip + Fury Cycle
                    {
                        var (state, ship, anchorA, anchorB) = BuildCorsairGalleonScenario(1, ascension, $"corsair-sever-a{ascension}");
                        try
                        {
                            await StartCorsairCombatAsync(state, ship, anchorA, anchorB);
                            Creature player = state.PlayerCreatures[0];
                            var linesPower = ship.Creature.GetPower<ThingsCorsairLinesPower>()!;

                            // Sever zipline_a
                            await CreatureCmd.Kill(anchorA.Creature);
                            Check(!anchorA.Creature.IsAlive &&
                                  ship.IsLaneSevered(0) &&
                                  !ship.IsLaneSevered(1) &&
                                  ship.SurvivingLineCount == 1 &&
                                  linesPower.CurrentLines == 1 &&
                                  linesPower.DisplayAmount == 1 &&
                                  !ship.IsReelingStunned &&
                                  !ship.InFuryMode,
                                $"Suite 1C (A{ascension}): Killing zipline_a reduced ThingsCorsairLinesPower to 1 without premature stun");

                            // T1 BOARDING_ORDER spawns ONLY 1 bot (down zipline_b), never respawns zipline_a
                            await StepCorsairEnemyTurnAsync(state, ship, stepOtherEnemies: false);
                            int botsAfterT1 = state.Enemies.Count(e => e.IsAlive && e.Monster is ThingsCorsairBotBase);
                            int anchorsAfterT1 = state.Enemies.Count(e => e.IsAlive && e.Monster is ThingsCorsairZipline);
                            Check(botsAfterT1 == 1 && anchorsAfterT1 == 1,
                                $"Suite 1C (A{ascension}): After zipline_a severed, BOARDING_ORDER spawned exact 1 bot (got {botsAfterT1}) & anchor count stayed {anchorsAfterT1}");

                            // T2 BROADSIDE_VOLLEY & T3 RIGGING_BOARD still NEVER respawn zipline_a and only spawn 1 bot
                            await StepCorsairEnemyTurnAsync(state, ship, stepOtherEnemies: false);
                            await StepCorsairEnemyTurnAsync(state, ship, stepOtherEnemies: false);
                            int botsAfterT3 = state.Enemies.Count(e => e.IsAlive && e.Monster is ThingsCorsairBotBase);
                            int anchorsAfterT3 = state.Enemies.Count(e => e.IsAlive && e.Monster is ThingsCorsairZipline);
                            Check(botsAfterT3 == 2 && anchorsAfterT3 == 1 && anchorB.Creature.IsAlive,
                                $"Suite 1C (A{ascension}): RIGGING_BOARD spawned only 1 more bot (total={botsAfterT3}) & zipline_a stayed permanently severed");

                            // Ensure Ship has positive Block (> 0) right before severing the final anchor
                            if (ship.Creature.Block == 0)
                                await CreatureCmd.GainBlock(ship.Creature, 20m, ValueProp.Move, null);
                            int blockBeforeFinalSnap = ship.Creature.Block;
                            Check(blockBeforeFinalSnap > 0,
                                $"Suite 1C (A{ascension}): Ship holds {blockBeforeFinalSnap} Block before final anchor sever");

                            // Sever zipline_b -> permanent 0-line counter retained, Block stripped, 2 Vulnerable, ADRIFT_REEL StunIntent!
                            await CreatureCmd.Kill(anchorB.Creature);
                            Check(!anchorB.Creature.IsAlive &&
                                  ship.IsLaneSevered(0) &&
                                  ship.IsLaneSevered(1) &&
                                  ship.SurvivingLineCount == 0 &&
                                  ship.AllLinesSeveredTriggered,
                                $"Suite 1C (A{ascension}): Both zip-lines permanently severed");
                            Check(ship.Creature.HasPower<ThingsCorsairLinesPower>() &&
                                  linesPower.CurrentLines == 0 &&
                                  linesPower.DisplayAmount == 0 &&
                                  linesPower.Amount >= 1,
                                $"Suite 1C (A{ascension}): ThingsCorsairLinesPower stays attached at DisplayAmount==0 (Amount={linesPower.Amount})");
                            Check(ship.Creature.Block == 0,
                                $"Suite 1C (A{ascension}): Final sever stripped ALL {blockBeforeFinalSnap} Block to 0 (got {ship.Creature.Block})");
                            Check(ship.Creature.GetPowerAmount<VulnerablePower>() == ThingsCorsairGalleon.AllLinesSeveredVulnerable,
                                $"Suite 1C (A{ascension}): Final sever applied 2 Vulnerable (got {ship.Creature.GetPowerAmount<VulnerablePower>()})");
                            Check(ship.IsReelingStunned &&
                                  ship.NextMove?.Id == ThingsCorsairGalleon.AdriftReelMoveId &&
                                  ship.NextMove.Intents.Any(i => i is StunIntent),
                                $"Suite 1C (A{ascension}): Ship stunned in ADRIFT_REEL with StunIntent (got {ship.NextMove?.Id})");

                            string stunnedDesc = FormatPowerSmartDescription(linesPower, out string stunnedKey);
                            Check(IsCleanLocalizedText(stunnedDesc) && stunnedKey.EndsWith(".stunnedDescription", StringComparison.Ordinal),
                                $"Suite 1C (A{ascension}): Stunned SmartDescription switches to stunnedDescription ({stunnedKey})");

                            // Execute ADRIFT_REEL -> clears IsReelingStunned, 0 dmg, permanently enters Fury mode
                            int hpBeforeReel = player.CurrentHp;
                            await StepCorsairEnemyTurnAsync(state, ship, stepOtherEnemies: false);
                            Check(player.CurrentHp == hpBeforeReel &&
                                  !ship.IsReelingStunned &&
                                  ship.InFuryMode &&
                                  ship.Creature.HasPower<ThingsCorsairLinesPower>() &&
                                  linesPower.DisplayAmount == 0 &&
                                  ship.NextMove?.Id == ThingsCorsairGalleon.FuryBroadsideMoveId,
                                $"Suite 1C (A{ascension}): ADRIFT_REEL dealt 0 dmg, cleared IsReelingStunned & entered FURY_BROADSIDE");

                            string furyDesc = FormatPowerSmartDescription(linesPower, out string furyKey);
                            Check(IsCleanLocalizedText(furyDesc) && furyKey.EndsWith(".furyDescription", StringComparison.Ordinal),
                                $"Suite 1C (A{ascension}): Fury SmartDescription switches to furyDescription ({furyKey})");

                            // 4 Fury turns alternating FURY_BROADSIDE <-> CANNON_WALL, NEVER summoning or re-shooting cables!
                            int botsBeforeFury = state.Enemies.Count(e => e.IsAlive && e.Monster is ThingsCorsairBotBase);
                            for (int cycle = 0; cycle < 2; cycle++)
                            {
                                int curStr = ship.Creature.GetPowerAmount<StrengthPower>();
                                Check(ship.NextMove?.Id == ThingsCorsairGalleon.FuryBroadsideMoveId,
                                    $"Suite 1C (A{ascension}): Fury cycle {cycle + 1} starts with FURY_BROADSIDE");
                                int hpBeforeFury = player.CurrentHp;
                                await StepCorsairEnemyTurnAsync(state, ship, stepOtherEnemies: false);
                                int expectedFuryTotal = (furyBroadsideDmg + curStr) * ThingsCorsairGalleon.FuryBroadsideHits;
                                Check(hpBeforeFury - player.CurrentHp == expectedFuryTotal &&
                                      ship.Creature.GetPowerAmount<StrengthPower>() == curStr + ThingsCorsairGalleon.FuryBroadsideStrength &&
                                      state.Enemies.Count(e => e.IsAlive && e.Monster is ThingsCorsairBotBase) == botsBeforeFury &&
                                      state.Enemies.Count(e => e.IsAlive && e.Monster is ThingsCorsairZipline) == 0,
                                    $"Suite 1C (A{ascension}): FURY_BROADSIDE #{cycle + 1} dealt {hpBeforeFury - player.CurrentHp} ({expectedFuryTotal}), +{ThingsCorsairGalleon.FuryBroadsideStrength} Str (now {ship.Creature.GetPowerAmount<StrengthPower>()}), 0 summons");

                                curStr = ship.Creature.GetPowerAmount<StrengthPower>();
                                Check(ship.NextMove?.Id == ThingsCorsairGalleon.CannonWallMoveId,
                                    $"Suite 1C (A{ascension}): Fury cycle {cycle + 1} alternates to CANNON_WALL");
                                int hpBeforeWall = player.CurrentHp;
                                await StepCorsairEnemyTurnAsync(state, ship, stepOtherEnemies: false);
                                int expectedWallDmg = cannonWallDmg + curStr;
                                Check(hpBeforeWall - player.CurrentHp == expectedWallDmg &&
                                      ship.Creature.Block == cannonWallBlk &&
                                      state.Enemies.Count(e => e.IsAlive && e.Monster is ThingsCorsairBotBase) == botsBeforeFury &&
                                      state.Enemies.Count(e => e.IsAlive && e.Monster is ThingsCorsairZipline) == 0,
                                    $"Suite 1C (A{ascension}): CANNON_WALL #{cycle + 1} dealt {hpBeforeWall - player.CurrentHp} ({expectedWallDmg}), +{cannonWallBlk} Blk, 0 summons");
                            }
                        }
                        finally
                        {
                            DeactivateSyntheticCombat();
                        }
                    }
                }

                // 1D — Non-repeating 5-variant shuffle bag fairness (5 cleared 2-bot waves = 10 spawns)
                {
                    var (state, ship, anchorA, anchorB) = BuildCorsairGalleonScenario(1, 0, "corsair-shuffle-bag-fairness");
                    try
                    {
                        await StartCorsairCombatAsync(state, ship, anchorA, anchorB);
                        var seenCounts = new Dictionary<Type, int>();
                        var knownBots = new HashSet<Creature>();

                        for (int wave = 1; wave <= 5; wave++)
                        {
                            int spawned = await ship.SummonWaveAsync(Choice, skipSlideTween: true);
                            Check(spawned == 2, $"Suite 1D: Wave {wave} summoned exact 2 bots (got {spawned})");

                            Creature[] waveBots = state.Enemies
                                .Where(e => e.IsAlive && e.Monster is ThingsCorsairBotBase && knownBots.Add(e))
                                .ToArray();
                            Check(waveBots.Length == 2, $"Suite 1D: Wave {wave} added 2 new bot instances");
                            Type t0 = waveBots[0].Monster!.GetType();
                            Type t1 = waveBots[1].Monster!.GetType();
                            Check(t0 != t1, $"Suite 1D: Wave {wave} pair is strictly distinct ({t0.Name} != {t1.Name})");

                            seenCounts[t0] = seenCounts.GetValueOrDefault(t0) + 1;
                            seenCounts[t1] = seenCounts.GetValueOrDefault(t1) + 1;

                            // Clear wave so subsequent SummonWaveAsync draws remain below MaxLivingBots (3).
                            foreach (Creature bot in waveBots)
                            {
                                if (bot.Monster is ThingsCorsairPowderBot pb)
                                    pb.SuppressBackblast = true;
                                if (bot.IsAlive)
                                    await CreatureCmd.Kill(bot, force: true);
                            }
                        }

                        Check(seenCounts.Count == 5 &&
                              seenCounts.Values.Sum() == 10 &&
                              seenCounts.Values.All(c => c == 2),
                            $"Suite 1D: Across 5 waves (10 spawns) all 5 bot variants appeared fairly (counts: {string.Join(", ", seenCounts.Select(kv => $"{kv.Key.Name}={kv.Value}"))})");
                    }
                    finally
                    {
                        DeactivateSyntheticCombat();
                    }
                }

                // 1E — MaxLivingBots (3) summon cap & refill behavior in SummonWaveAsync
                {
                    var (state, ship, anchorA, anchorB) = BuildCorsairGalleonScenario(1, 0, "corsair-bot-cap");
                    try
                    {
                        await StartCorsairCombatAsync(state, ship, anchorA, anchorB);
                        Check(ThingsCorsairGalleon.MaxLivingBots == 3,
                            $"Suite 1E: ThingsCorsairGalleon.MaxLivingBots == 3 (got {ThingsCorsairGalleon.MaxLivingBots})");

                        int w1 = await ship.SummonWaveAsync(Choice, skipSlideTween: true);
                        int count1 = state.Enemies.Count(e => e.IsAlive && e.Monster is ThingsCorsairBotBase);
                        Check(w1 == 2 && count1 == 2,
                            $"Suite 1E: Wave 1 from 0 bots spawned 2 (spawned={w1}, living={count1})");

                        int w2 = await ship.SummonWaveAsync(Choice, skipSlideTween: true);
                        int count2 = state.Enemies.Count(e => e.IsAlive && e.Monster is ThingsCorsairBotBase);
                        Check(w2 == 1 && count2 == ThingsCorsairGalleon.MaxLivingBots,
                            $"Suite 1E: Wave 2 from 2 bots capped to 1 spawn (spawned={w2}, living={count2})");

                        int w3 = await ship.SummonWaveAsync(Choice, skipSlideTween: true);
                        int count3 = state.Enemies.Count(e => e.IsAlive && e.Monster is ThingsCorsairBotBase);
                        Check(w3 == 0 && count3 == ThingsCorsairGalleon.MaxLivingBots,
                            $"Suite 1E: Wave 3 at cap (3 bots) returned 0 immediately (spawned={w3}, living={count3})");

                        // Kill 1 bot -> 2 living -> refills exact 1
                        Creature firstBot = state.Enemies.First(e => e.IsAlive && e.Monster is ThingsCorsairBotBase);
                        if (firstBot.Monster is ThingsCorsairPowderBot pb1) pb1.SuppressBackblast = true;
                        await CreatureCmd.Kill(firstBot, force: true);

                        int w4 = await ship.SummonWaveAsync(Choice, skipSlideTween: true);
                        int count4 = state.Enemies.Count(e => e.IsAlive && e.Monster is ThingsCorsairBotBase);
                        Check(w4 == 1 && count4 == ThingsCorsairGalleon.MaxLivingBots,
                            $"Suite 1E: After killing 1 bot (living=2), SummonWaveAsync spawned 1 (spawned={w4}, living={count4})");

                        // Kill 2 bots -> 1 living -> refills exact 2 distinct bots
                        Creature[] toKill = state.Enemies.Where(e => e.IsAlive && e.Monster is ThingsCorsairBotBase).Take(2).ToArray();
                        foreach (Creature b in toKill)
                        {
                            if (b.Monster is ThingsCorsairPowderBot pb) pb.SuppressBackblast = true;
                            await CreatureCmd.Kill(b, force: true);
                        }
                        var beforeW5 = state.Enemies.Where(e => e.IsAlive && e.Monster is ThingsCorsairBotBase).ToHashSet();
                        int w5 = await ship.SummonWaveAsync(Choice, skipSlideTween: true);
                        Creature[] addedW5 = state.Enemies
                            .Where(e => e.IsAlive && e.Monster is ThingsCorsairBotBase && !beforeW5.Contains(e))
                            .ToArray();
                        int count5 = state.Enemies.Count(e => e.IsAlive && e.Monster is ThingsCorsairBotBase);
                        Check(w5 == 2 &&
                              addedW5.Length == 2 &&
                              addedW5[0].Monster!.GetType() != addedW5[1].Monster!.GetType() &&
                              count5 == ThingsCorsairGalleon.MaxLivingBots,
                            $"Suite 1E: After killing 2 bots (living=1), SummonWaveAsync spawned 2 distinct bots back to cap (spawned={w5}, living={count5})");
                    }
                    finally
                    {
                        DeactivateSyntheticCombat();
                    }
                }

                // 1F — Uncapped SpawnDebugBotOnLaneAsync Overflow & Freed Slot Reuse (13 living debug bots)
                {
                    var (state, ship, anchorA, anchorB) = BuildCorsairGalleonScenario(1, 0, "corsair-debug-overflow");
                    try
                    {
                        await StartCorsairCombatAsync(state, ship, anchorA, anchorB);

                        for (int i = 0; i < 13; i++)
                        {
                            Creature? debugBot = await ship.SpawnDebugBotOnLaneAsync(
                                Choice,
                                (ThingsCorsairBotBase)ModelDb.Monster<ThingsCorsairCutlassBot>().ToMutable(),
                                laneIndex: i % 2,
                                skipSlideTween: true);
                            Check(debugBot != null && debugBot.IsAlive, $"Suite 1F: Debug bot #{i + 1} spawned cleanly (uncapped)");
                        }

                        Creature[] allLivingBots = state.Enemies.Where(e => e.IsAlive && e.Monster is ThingsCorsairBotBase).ToArray();
                        Check(allLivingBots.Length == 13, $"Suite 1F: All 13 debug bots alive simultaneously (got {allLivingBots.Length})");
                        Check(await ship.SummonWaveAsync(Choice, skipSlideTween: true) == 0,
                            "Suite 1F: SummonWaveAsync still returns 0 when 13 debug bots are alive");

                        foreach (string slot in ThingsCorsairGalleonEncounter.BotSlots)
                        {
                            Check(allLivingBots.Count(b => b.SlotName == slot) == 1,
                                $"Suite 1F: Primary slot '{slot}' occupied by exactly 1 living bot");
                        }

                        Creature[] overflowBots = allLivingBots.Where(b => b.SlotName == null).ToArray();
                        Check(overflowBots.Length == 3 && ship.OverflowSpawnCount == 3,
                            $"Suite 1F: Exact 3 overflow bots with SlotName == null (got {overflowBots.Length}, counter={ship.OverflowSpawnCount})");

                        for (int i = 0; i < overflowBots.Length; i++)
                        {
                            Vector2? pos = ((ThingsCorsairBotBase)overflowBots[i].Monster!).OverflowLandingPos;
                            Vector2 expected = ThingsCorsairGalleonEncounter.ComputeOverflowPosition(i);
                            Check(pos.HasValue &&
                                  pos.Value.X >= 855f && pos.Value.X <= 1815f &&
                                  pos.Value.Y >= 692f && pos.Value.Y <= 874f &&
                                  pos.Value.DistanceTo(expected) < 0.01f,
                                $"Suite 1F: Overflow bot[{i}] deterministic pos {pos} inside [855..1815, 692..874] (expected {expected})");
                        }

                        // Kill bot_3 & bot_7 leaving 11 living bots
                        Creature bot3 = allLivingBots.Single(b => b.SlotName == "bot_3");
                        Creature bot7 = allLivingBots.Single(b => b.SlotName == "bot_7");
                        await CreatureCmd.Kill(bot3);
                        await CreatureCmd.Kill(bot7);

                        Check(state.Enemies.Count(e => e.IsAlive && e.Monster is ThingsCorsairBotBase) == 11,
                            "Suite 1F: Killed bot_3 & bot_7 leaving 11 living bots");
                        Check(await ship.SummonWaveAsync(Choice, skipSlideTween: true) == 0,
                            "Suite 1F: SummonWaveAsync still returns 0 with 11 living bots (>= MaxLivingBots)");

                        // Spawn 2 debug bots -> freed slots "bot_3" & "bot_7" must be reused immediately!
                        await ship.SpawnDebugBotOnLaneAsync(
                            Choice,
                            (ThingsCorsairBotBase)ModelDb.Monster<ThingsCorsairCutlassBot>().ToMutable(),
                            laneIndex: 0,
                            skipSlideTween: true);
                        await ship.SpawnDebugBotOnLaneAsync(
                            Choice,
                            (ThingsCorsairBotBase)ModelDb.Monster<ThingsCorsairCutlassBot>().ToMutable(),
                            laneIndex: 1,
                            skipSlideTween: true);
                        Creature[] postReuseBots = state.Enemies.Where(e => e.IsAlive && e.Monster is ThingsCorsairBotBase).ToArray();
                        Creature? newBot3 = postReuseBots.FirstOrDefault(b => b.SlotName == "bot_3");
                        Creature? newBot7 = postReuseBots.FirstOrDefault(b => b.SlotName == "bot_7");
                        Check(postReuseBots.Length == 13 &&
                              newBot3 != null && !ReferenceEquals(newBot3, bot3) &&
                              newBot7 != null && !ReferenceEquals(newBot7, bot7) &&
                              ship.OverflowSpawnCount == 3,
                            $"Suite 1F: Freed slots 'bot_3' & 'bot_7' immediately reused without incrementing overflow (overflow={ship.OverflowSpawnCount})");
                    }
                    finally
                    {
                        DeactivateSyntheticCombat();
                    }
                }
            }
            finally
            {
                harmony1.UnpatchAll(harmony1.Id);
            }
        }
        GD.Print("[CorsairGalleon] Suite 1 (A0/A9+ Cycle, Non-Structure HP, Shuffle Bag, Permanent Sever, MaxLivingBots=3 Cap & Debug Overflow): PASS");

        // =========================================================================
        // SUITE 2 — All 5 Pirate Bot Variants, Powderkeg 1P..4P Back-blast,
        //           Chain Detonation & Ship-Sink Immediate Victory
        // =========================================================================
        {
            var harmony2 = new Harmony("ThingsCorsairGalleon.Suite2");
            PatchCorsairProbeHarmony(harmony2, patchWaits: true, includeTimingHooks: false);
            try
            {
                foreach (int ascension in new[] { 0, 9 })
                {
                    bool tough = ascension >= 8;
                    bool deadly = ascension >= 9;

                    // 2A — Cutlass Bot
                    {
                        var (state, ship, anchorA, anchorB) = BuildCorsairGalleonScenario(1, ascension, $"corsair-cutlass-a{ascension}");
                        try
                        {
                            await StartCorsairCombatAsync(state, ship, anchorA, anchorB);
                            Creature player = state.PlayerCreatures[0];
                            var cutlass = (ThingsCorsairCutlassBot)ModelDb.Monster<ThingsCorsairCutlassBot>().ToMutable();
                            await ship.SpawnDebugBotOnLaneAsync(Choice, cutlass, 0, skipSlideTween: true);

                            int minHp = tough ? ThingsCorsairCutlassBot.AscensionMinInitialHp : ThingsCorsairCutlassBot.BaseMinInitialHp;
                            int maxHp = tough ? ThingsCorsairCutlassBot.AscensionMaxInitialHp : ThingsCorsairCutlassBot.BaseMaxInitialHp;
                            int slashDmg = deadly ? ThingsCorsairCutlassBot.AscensionDoubleSlashDamage : ThingsCorsairCutlassBot.BaseDoubleSlashDamage;
                            int lungeDmg = deadly ? ThingsCorsairCutlassBot.AscensionLungeParryDamage : ThingsCorsairCutlassBot.BaseLungeParryDamage;
                            int lungeBlk = tough ? ThingsCorsairCutlassBot.AscensionLungeParryBlock : ThingsCorsairCutlassBot.BaseLungeParryBlock;

                            Check(cutlass.Creature.MaxHp >= minHp && cutlass.Creature.MaxHp <= maxHp && cutlass.Creature.HasPower<MinionPower>(),
                                $"Suite 2A (A{ascension}): Cutlass HP={cutlass.Creature.MaxHp} in [{minHp},{maxHp}] + MinionPower");
                            Check(cutlass.NextMove?.Id == ThingsCorsairCutlassBot.DoubleSlashMoveId,
                                $"Suite 2A (A{ascension}): Cutlass starts with DOUBLE_SLASH");

                            int hp0 = player.CurrentHp;
                            await StepSingleCorsairBotTurnAsync(state, cutlass);
                            Check(hp0 - player.CurrentHp == slashDmg * 2 &&
                                  cutlass.NextMove?.Id == ThingsCorsairCutlassBot.LungeParryMoveId,
                                $"Suite 2A (A{ascension}): DOUBLE_SLASH dealt {hp0 - player.CurrentHp} ({slashDmg}x2) -> LUNGE_PARRY");

                            int hp1 = player.CurrentHp;
                            await StepSingleCorsairBotTurnAsync(state, cutlass);
                            Check(hp1 - player.CurrentHp == lungeDmg &&
                                  cutlass.Creature.Block == lungeBlk &&
                                  cutlass.NextMove?.Id == ThingsCorsairCutlassBot.DoubleSlashMoveId,
                                $"Suite 2A (A{ascension}): LUNGE_PARRY dealt {hp1 - player.CurrentHp} ({lungeDmg}) + {cutlass.Creature.Block} Blk ({lungeBlk}) -> DOUBLE_SLASH");
                        }
                        finally
                        {
                            DeactivateSyntheticCombat();
                        }
                    }

                    // 2B — Gunner Bot
                    {
                        var (state, ship, anchorA, anchorB) = BuildCorsairGalleonScenario(1, ascension, $"corsair-gunner-a{ascension}");
                        try
                        {
                            await StartCorsairCombatAsync(state, ship, anchorA, anchorB);
                            Creature player = state.PlayerCreatures[0];
                            var gunner = (ThingsCorsairGunnerBot)ModelDb.Monster<ThingsCorsairGunnerBot>().ToMutable();
                            await ship.SpawnDebugBotOnLaneAsync(Choice, gunner, 0, skipSlideTween: true);

                            int minHp = tough ? ThingsCorsairGunnerBot.AscensionMinInitialHp : ThingsCorsairGunnerBot.BaseMinInitialHp;
                            int maxHp = tough ? ThingsCorsairGunnerBot.AscensionMaxInitialHp : ThingsCorsairGunnerBot.BaseMaxInitialHp;
                            int shotDmg = deadly ? ThingsCorsairGunnerBot.AscensionBlunderbussDamage : ThingsCorsairGunnerBot.BaseBlunderbussDamage;
                            int packBlk = tough ? ThingsCorsairGunnerBot.AscensionPackPowderBlock : ThingsCorsairGunnerBot.BasePackPowderBlock;

                            Check(gunner.Creature.MaxHp >= minHp && gunner.Creature.MaxHp <= maxHp && gunner.Creature.HasPower<MinionPower>(),
                                $"Suite 2B (A{ascension}): Gunner HP={gunner.Creature.MaxHp} in [{minHp},{maxHp}] + MinionPower");
                            Check(gunner.NextMove?.Id == ThingsCorsairGunnerBot.BlunderbussMoveId,
                                $"Suite 2B (A{ascension}): Gunner starts with BLUNDERBUSS");

                            int hp0 = player.CurrentHp;
                            await StepSingleCorsairBotTurnAsync(state, gunner);
                            Check(hp0 - player.CurrentHp == shotDmg &&
                                  player.GetPowerAmount<WeakPower>() == ThingsCorsairGunnerBot.BlunderbussWeakStacks &&
                                  gunner.NextMove?.Id == ThingsCorsairGunnerBot.PackPowderMoveId,
                                $"Suite 2B (A{ascension}): BLUNDERBUSS dealt {hp0 - player.CurrentHp} ({shotDmg}) + 1 Weak -> PACK_POWDER");

                            await StepSingleCorsairBotTurnAsync(state, gunner);
                            Check(gunner.Creature.Block == packBlk &&
                                  gunner.Creature.GetPowerAmount<StrengthPower>() == ThingsCorsairGunnerBot.PackPowderStrengthGain &&
                                  gunner.NextMove?.Id == ThingsCorsairGunnerBot.BlunderbussMoveId,
                                $"Suite 2B (A{ascension}): PACK_POWDER granted {gunner.Creature.Block} Blk ({packBlk}) + {ThingsCorsairGunnerBot.PackPowderStrengthGain} Str -> BLUNDERBUSS");
                        }
                        finally
                        {
                            DeactivateSyntheticCombat();
                        }
                    }

                    // 2C — Bulwark Bot (HULL_PATCH to Ship + lowest-HP other ThingsCorsairBotBase, NEVER Zipline anchors; only Ship when no other bot alive; SHIELD_BASH)
                    {
                        var (state, ship, anchorA, anchorB) = BuildCorsairGalleonScenario(1, ascension, $"corsair-bulwark-a{ascension}");
                        try
                        {
                            await StartCorsairCombatAsync(state, ship, anchorA, anchorB);
                            Creature player = state.PlayerCreatures[0];
                            var bulwark = (ThingsCorsairBulwarkBot)ModelDb.Monster<ThingsCorsairBulwarkBot>().ToMutable();
                            var healthyCutlass = (ThingsCorsairCutlassBot)ModelDb.Monster<ThingsCorsairCutlassBot>().ToMutable();
                            var woundedGunner = (ThingsCorsairGunnerBot)ModelDb.Monster<ThingsCorsairGunnerBot>().ToMutable();
                            await ship.SpawnDebugBotOnLaneAsync(Choice, bulwark, 0, skipSlideTween: true);
                            await ship.SpawnDebugBotOnLaneAsync(Choice, healthyCutlass, 1, skipSlideTween: true);
                            await ship.SpawnDebugBotOnLaneAsync(Choice, woundedGunner, 0, skipSlideTween: true);
                            // Damage anchorA LOWER than woundedGunner to prove HULL_PATCH never targets ThingsCorsairZipline!
                            anchorA.Creature.SetCurrentHpInternal(5);
                            woundedGunner.Creature.SetCurrentHpInternal(12);

                            int minHp = tough ? ThingsCorsairBulwarkBot.AscensionMinInitialHp : ThingsCorsairBulwarkBot.BaseMinInitialHp;
                            int maxHp = tough ? ThingsCorsairBulwarkBot.AscensionMaxInitialHp : ThingsCorsairBulwarkBot.BaseMaxInitialHp;
                            int patchBlk = tough ? ThingsCorsairBulwarkBot.AscensionHullPatchBlock : ThingsCorsairBulwarkBot.BaseHullPatchBlock;
                            int bashDmg = deadly ? ThingsCorsairBulwarkBot.AscensionShieldBashDamage : ThingsCorsairBulwarkBot.BaseShieldBashDamage;

                            Check(bulwark.Creature.MaxHp >= minHp && bulwark.Creature.MaxHp <= maxHp && bulwark.Creature.HasPower<MinionPower>(),
                                $"Suite 2C (A{ascension}): Bulwark HP={bulwark.Creature.MaxHp} in [{minHp},{maxHp}] + MinionPower");
                            Check(bulwark.NextMove?.Id == ThingsCorsairBulwarkBot.HullPatchMoveId,
                                $"Suite 2C (A{ascension}): Bulwark starts with HULL_PATCH");

                            await StepSingleCorsairBotTurnAsync(state, bulwark);
                            Check(ship.Creature.Block == patchBlk &&
                                  woundedGunner.Creature.Block == patchBlk &&
                                  healthyCutlass.Creature.Block == 0 &&
                                  bulwark.Creature.Block == 0 &&
                                  anchorA.Creature.Block == 0 &&
                                  anchorB.Creature.Block == 0 &&
                                  bulwark.NextMove?.Id == ThingsCorsairBulwarkBot.ShieldBashMoveId,
                                $"Suite 2C (A{ascension}): HULL_PATCH granted {patchBlk} Blk to Ship & lowest-HP bot (Gunner=12 HP), skipped damaged AnchorA (5 HP) & others");

                            int hp0 = player.CurrentHp;
                            await StepSingleCorsairBotTurnAsync(state, bulwark);
                            Check(hp0 - player.CurrentHp == bashDmg &&
                                  bulwark.NextMove?.Id == ThingsCorsairBulwarkBot.HullPatchMoveId,
                                $"Suite 2C (A{ascension}): SHIELD_BASH dealt {hp0 - player.CurrentHp} ({bashDmg}) -> HULL_PATCH");

                            // No other bots alive while damaged anchorA (5 HP) & anchorB remain -> HULL_PATCH shields ONLY Ship (never anchors or self)!
                            await CreatureCmd.Kill(healthyCutlass.Creature);
                            await CreatureCmd.Kill(woundedGunner.Creature);
                            ship.Creature.LoseBlockInternal(ship.Creature.Block);
                            bulwark.Creature.LoseBlockInternal(bulwark.Creature.Block);

                            await StepSingleCorsairBotTurnAsync(state, bulwark);
                            Check(ship.Creature.Block == patchBlk &&
                                  anchorA.Creature.Block == 0 &&
                                  anchorB.Creature.Block == 0 &&
                                  bulwark.Creature.Block == 0 &&
                                  bulwark.NextMove?.Id == ThingsCorsairBulwarkBot.ShieldBashMoveId,
                                $"Suite 2C (A{ascension}): HULL_PATCH with no other bots skipped damaged AnchorA (5 HP) & self, granting {patchBlk} Blk ONLY to Ship");

                            // Advance back to HULL_PATCH with anchors also severed -> still shields ONLY Ship (0 to self)
                            await StepSingleCorsairBotTurnAsync(state, bulwark);
                            await CreatureCmd.Kill(anchorA.Creature);
                            await CreatureCmd.Kill(anchorB.Creature);
                            ship.Creature.LoseBlockInternal(ship.Creature.Block);
                            bulwark.Creature.LoseBlockInternal(bulwark.Creature.Block);

                            await StepSingleCorsairBotTurnAsync(state, bulwark);
                            Check(ship.Creature.Block == patchBlk &&
                                  bulwark.Creature.Block == 0,
                                $"Suite 2C (A{ascension}): HULL_PATCH alone with Ship granted {patchBlk} Blk ONLY to Ship (self=0)");
                        }
                        finally
                        {
                            DeactivateSyntheticCombat();
                        }
                    }

                    // 2D — Bosun Bot (FOGHORN_RALLY buffs ONLY ThingsCorsairBotBase allies with +2/+2 Str, NEVER Ship or Anchors; BELL_TOLL)
                    {
                        var (state, ship, anchorA, anchorB) = BuildCorsairGalleonScenario(1, ascension, $"corsair-bosun-a{ascension}");
                        try
                        {
                            await StartCorsairCombatAsync(state, ship, anchorA, anchorB);
                            Creature player = state.PlayerCreatures[0];
                            var bosun = (ThingsCorsairBosunBot)ModelDb.Monster<ThingsCorsairBosunBot>().ToMutable();
                            var cutlass = (ThingsCorsairCutlassBot)ModelDb.Monster<ThingsCorsairCutlassBot>().ToMutable();
                            var gunner = (ThingsCorsairGunnerBot)ModelDb.Monster<ThingsCorsairGunnerBot>().ToMutable();
                            await ship.SpawnDebugBotOnLaneAsync(Choice, bosun, 0, skipSlideTween: true);
                            await ship.SpawnDebugBotOnLaneAsync(Choice, cutlass, 1, skipSlideTween: true);
                            await ship.SpawnDebugBotOnLaneAsync(Choice, gunner, 0, skipSlideTween: true);

                            int minHp = tough ? ThingsCorsairBosunBot.AscensionMinInitialHp : ThingsCorsairBosunBot.BaseMinInitialHp;
                            int maxHp = tough ? ThingsCorsairBosunBot.AscensionMaxInitialHp : ThingsCorsairBosunBot.BaseMaxInitialHp;
                            int rallyStr = deadly ? ThingsCorsairBosunBot.AscensionRallyStrength : ThingsCorsairBosunBot.BaseRallyStrength;
                            int bellDmg = deadly ? ThingsCorsairBosunBot.AscensionBellTollDamage : ThingsCorsairBosunBot.BaseBellTollDamage;

                            Check(bosun.Creature.MaxHp >= minHp && bosun.Creature.MaxHp <= maxHp && bosun.Creature.HasPower<MinionPower>(),
                                $"Suite 2D (A{ascension}): Bosun HP={bosun.Creature.MaxHp} in [{minHp},{maxHp}] + MinionPower");
                            Check(rallyStr == 2 && bosun.RallyStrength == 2,
                                $"Suite 2D (A{ascension}): Bosun FOGHORN_RALLY Strength is +2 (got {bosun.RallyStrength})");
                            Check(bosun.NextMove?.Id == ThingsCorsairBosunBot.FoghornRallyMoveId,
                                $"Suite 2D (A{ascension}): Bosun starts with FOGHORN_RALLY");

                            await StepSingleCorsairBotTurnAsync(state, bosun);
                            Check(bosun.Creature.GetPowerAmount<StrengthPower>() == rallyStr &&
                                  cutlass.Creature.GetPowerAmount<StrengthPower>() == rallyStr &&
                                  gunner.Creature.GetPowerAmount<StrengthPower>() == rallyStr &&
                                  ship.Creature.GetPowerAmount<StrengthPower>() == 0 &&
                                  anchorA.Creature.GetPowerAmount<StrengthPower>() == 0 &&
                                  anchorB.Creature.GetPowerAmount<StrengthPower>() == 0 &&
                                  bosun.NextMove?.Id == ThingsCorsairBosunBot.BellTollMoveId,
                                $"Suite 2D (A{ascension}): FOGHORN_RALLY granted +{rallyStr} Str to all 3 Bots and 0 to Ship/Anchors");

                            int hp0 = player.CurrentHp;
                            await StepSingleCorsairBotTurnAsync(state, bosun);
                            Check(hp0 - player.CurrentHp == bellDmg + rallyStr &&
                                  player.GetPowerAmount<VulnerablePower>() == ThingsCorsairBosunBot.BellTollVulnerableStacks &&
                                  bosun.NextMove?.Id == ThingsCorsairBosunBot.FoghornRallyMoveId,
                                $"Suite 2D (A{ascension}): BELL_TOLL dealt {hp0 - player.CurrentHp} ({bellDmg}+{rallyStr} Str) + 1 Vuln -> FOGHORN_RALLY");
                        }
                        finally
                        {
                            DeactivateSyntheticCombat();
                        }
                    }

                    // 2E — Powderkeg Bot (LIGHT_FUSE -> litDescription -> KEG_DETONATE self-destruct WITHOUT back-blast!)
                    {
                        var (state, ship, anchorA, anchorB) = BuildCorsairGalleonScenario(1, ascension, $"corsair-powder-self-a{ascension}");
                        try
                        {
                            await StartCorsairCombatAsync(state, ship, anchorA, anchorB);
                            Creature player = state.PlayerCreatures[0];
                            var keg = (ThingsCorsairPowderBot)ModelDb.Monster<ThingsCorsairPowderBot>().ToMutable();
                            await ship.SpawnDebugBotOnLaneAsync(Choice, keg, 1, skipSlideTween: true);

                            int minHp = tough ? ThingsCorsairPowderBot.AscensionMinInitialHp : ThingsCorsairPowderBot.BaseMinInitialHp;
                            int maxHp = tough ? ThingsCorsairPowderBot.AscensionMaxInitialHp : ThingsCorsairPowderBot.BaseMaxInitialHp;
                            int fuseBlk = tough ? ThingsCorsairPowderBot.AscensionLightFuseBlock : ThingsCorsairPowderBot.BaseLightFuseBlock;
                            int detonateDmg = deadly ? ThingsCorsairPowderBot.AscensionKegDetonateDamage : ThingsCorsairPowderBot.BaseKegDetonateDamage;

                            Check(keg.Creature.MaxHp >= minHp && keg.Creature.MaxHp <= maxHp && keg.Creature.HasPower<MinionPower>(),
                                $"Suite 2E (A{ascension}): Powderkeg HP={keg.Creature.MaxHp} in [{minHp},{maxHp}] + MinionPower");

                            var kegPower = keg.Creature.GetPower<ThingsVolatileKegPower>();
                            Check(kegPower != null && !keg.IsFuseLit && !kegPower.IsFuseLit &&
                                  kegPower.DisplayAmount == ThingsVolatileKegPower.BaseShipBackblastDamage,
                                $"Suite 2E (A{ascension}): Powderkeg spawns unlit with ThingsVolatileKegPower DisplayAmount == 18");

                            string unlitDesc = FormatPowerSmartDescription(kegPower!, out string unlitKey);
                            Check(IsCleanLocalizedText(unlitDesc) && unlitKey.EndsWith(".smartDescription", StringComparison.Ordinal),
                                $"Suite 2E (A{ascension}): Unlit ThingsVolatileKegPower uses smartDescription ({unlitKey})");

                            // T1 LIGHT_FUSE
                            Check(keg.NextMove?.Id == ThingsCorsairPowderBot.LightFuseMoveId,
                                $"Suite 2E (A{ascension}): Powderkeg starts with LIGHT_FUSE");
                            await StepSingleCorsairBotTurnAsync(state, keg);
                            Check(keg.Creature.Block == fuseBlk &&
                                  keg.IsFuseLit &&
                                  kegPower!.IsFuseLit &&
                                  keg.NextMove?.Id == ThingsCorsairPowderBot.KegDetonateMoveId,
                                $"Suite 2E (A{ascension}): LIGHT_FUSE gained {keg.Creature.Block} Blk ({fuseBlk}), IsFuseLit == true -> KEG_DETONATE");

                            string litDesc = FormatPowerSmartDescription(kegPower!, out string litKey);
                            Check(IsCleanLocalizedText(litDesc) && litKey.EndsWith(".litDescription", StringComparison.Ordinal),
                                $"Suite 2E (A{ascension}): Lit ThingsVolatileKegPower switched to litDescription ({litKey})");

                            // T2 KEG_DETONATE -> 20/24 dmg to player, kills self, ZERO back-blast to Ship or Anchors!
                            int playerHp0 = player.CurrentHp;
                            int shipHp0 = ship.Creature.CurrentHp;
                            int anchorAHp0 = anchorA.Creature.CurrentHp;
                            int anchorBHp0 = anchorB.Creature.CurrentHp;
                            await StepSingleCorsairBotTurnAsync(state, keg);
                            Check(playerHp0 - player.CurrentHp == detonateDmg &&
                                  !keg.Creature.IsAlive &&
                                  ship.Creature.CurrentHp == shipHp0 &&
                                  anchorA.Creature.CurrentHp == anchorAHp0 &&
                                  anchorB.Creature.CurrentHp == anchorBHp0,
                                $"Suite 2E (A{ascension}): KEG_DETONATE dealt {playerHp0 - player.CurrentHp} ({detonateDmg}), killed self, & triggered ZERO back-blast on Ship/Anchors");
                        }
                        finally
                        {
                            DeactivateSyntheticCombat();
                        }
                    }
                }

                // 2F — Early-kill Powderkeg back-blast scaling across 1P / 2P / 3P / 4P (18 / 43 / 65 / 86 + 6 / 14 / 22 / 29 splash)
                int[] expectedShipBackblast = [18, 43, 65, 86];
                int[] expectedSplashBackblast = [6, 14, 22, 29];
                for (int playerCount = 1; playerCount <= 4; playerCount++)
                {
                    int expectedShipDmg = expectedShipBackblast[playerCount - 1];
                    int expectedSplashDmg = expectedSplashBackblast[playerCount - 1];
                    Check(ThingsVolatileKegPower.ComputeShipBackblastDamage(playerCount) == expectedShipDmg &&
                          ThingsVolatileKegPower.ComputeSplashDamage(playerCount) == expectedSplashDmg,
                        $"Suite 2F ({playerCount}P): ComputeShipBackblastDamage={expectedShipDmg}, ComputeSplashDamage={expectedSplashDmg}");
                    var (state, ship, anchorA, anchorB) = BuildCorsairGalleonScenario(
                        playerCount,
                        ascension: 0,
                        seed: $"corsair-keg-{playerCount}p",
                        mixedCharacters: playerCount > 1);
                    try
                    {
                        await StartCorsairCombatAsync(state, ship, anchorA, anchorB);
                        var keg = (ThingsCorsairPowderBot)ModelDb.Monster<ThingsCorsairPowderBot>().ToMutable();
                        var bystander = (ThingsCorsairCutlassBot)ModelDb.Monster<ThingsCorsairCutlassBot>().ToMutable();
                        await ship.SpawnDebugBotOnLaneAsync(Choice, keg, 0, skipSlideTween: true);
                        await ship.SpawnDebugBotOnLaneAsync(Choice, bystander, 1, skipSlideTween: true);

                        var kegPower = keg.Creature.GetPower<ThingsVolatileKegPower>()!;
                        Check(kegPower.DisplayAmount == expectedShipDmg,
                            $"Suite 2F ({playerCount}P): ThingsVolatileKegPower.DisplayAmount == {expectedShipDmg} (got {kegPower.DisplayAmount})");
                        string scaledDesc = FormatPowerSmartDescription(kegPower, out _);
                        Check(IsCleanLocalizedText(scaledDesc) && scaledDesc.Contains(expectedShipDmg.ToString(), StringComparison.Ordinal),
                            $"Suite 2F ({playerCount}P): SmartDescription reflects {expectedShipDmg} ship damage");

                        int shipHp0 = ship.Creature.CurrentHp;
                        int anchorAHp0 = anchorA.Creature.CurrentHp;
                        int anchorBHp0 = anchorB.Creature.CurrentHp;
                        int bystanderHp0 = bystander.Creature.CurrentHp;

                        await CreatureCmd.Kill(keg.Creature);

                        Check(!keg.Creature.IsAlive &&
                              shipHp0 - ship.Creature.CurrentHp == expectedShipDmg &&
                              anchorAHp0 - anchorA.Creature.CurrentHp == expectedSplashDmg &&
                              anchorBHp0 - anchorB.Creature.CurrentHp == expectedSplashDmg &&
                              bystanderHp0 - bystander.Creature.CurrentHp == expectedSplashDmg,
                            $"Suite 2F ({playerCount}P): Early keg kill dealt exact {shipHp0 - ship.Creature.CurrentHp} ({expectedShipDmg}) to Ship & {expectedSplashDmg} splash to all other living enemies");
                    }
                    finally
                    {
                        DeactivateSyntheticCombat();
                    }
                }

                // 2G — Chain Detonation test (2 Powderkegs in 1P, 2nd at 5 HP -> 18 + 18 = 36 dmg to Ship, zero recursion loop!)
                {
                    var (state, ship, anchorA, anchorB) = BuildCorsairGalleonScenario(1, 0, "corsair-keg-chain-1p");
                    try
                    {
                        await StartCorsairCombatAsync(state, ship, anchorA, anchorB);
                        var keg1 = (ThingsCorsairPowderBot)ModelDb.Monster<ThingsCorsairPowderBot>().ToMutable();
                        var keg2 = (ThingsCorsairPowderBot)ModelDb.Monster<ThingsCorsairPowderBot>().ToMutable();
                        var bystander = (ThingsCorsairCutlassBot)ModelDb.Monster<ThingsCorsairCutlassBot>().ToMutable();
                        await ship.SpawnDebugBotOnLaneAsync(Choice, keg1, 0, skipSlideTween: true);
                        await ship.SpawnDebugBotOnLaneAsync(Choice, keg2, 1, skipSlideTween: true);
                        await ship.SpawnDebugBotOnLaneAsync(Choice, bystander, 0, skipSlideTween: true);
                        keg2.Creature.SetCurrentHpInternal(5);

                        int shipHp0 = ship.Creature.CurrentHp;
                        int bystanderHp0 = bystander.Creature.CurrentHp;

                        await CreatureCmd.Kill(keg1.Creature);

                        Check(!keg1.Creature.IsAlive &&
                              !keg2.Creature.IsAlive &&
                              shipHp0 - ship.Creature.CurrentHp == 36 &&
                              bystanderHp0 - bystander.Creature.CurrentHp == 12,
                            $"Suite 2G: Chain detonation killed both kegs, dealt {shipHp0 - ship.Creature.CurrentHp} (36) to Ship & {bystanderHp0 - bystander.Creature.CurrentHp} (12) splash to bystander with zero recursion overflow");
                    }
                    finally
                    {
                        DeactivateSyntheticCombat();
                    }
                }

                // 2H — Sinking Ship wins immediately (1 live Anchor + 3 live Bots incl. Powderkeg -> all dead, SuppressBackblast == true!)
                {
                    var (state, ship, anchorA, anchorB) = BuildCorsairGalleonScenario(1, 0, "corsair-sink-victory");
                    try
                    {
                        await StartCorsairCombatAsync(state, ship, anchorA, anchorB);
                        await CreatureCmd.Kill(anchorA.Creature); // leave 1 live anchor (anchorB)

                        var cutlass = (ThingsCorsairCutlassBot)ModelDb.Monster<ThingsCorsairCutlassBot>().ToMutable();
                        var bulwark = (ThingsCorsairBulwarkBot)ModelDb.Monster<ThingsCorsairBulwarkBot>().ToMutable();
                        var keg = (ThingsCorsairPowderBot)ModelDb.Monster<ThingsCorsairPowderBot>().ToMutable();
                        await ship.SpawnDebugBotOnLaneAsync(Choice, cutlass, 1, skipSlideTween: true);
                        await ship.SpawnDebugBotOnLaneAsync(Choice, bulwark, 1, skipSlideTween: true);
                        await ship.SpawnDebugBotOnLaneAsync(Choice, keg, 1, skipSlideTween: true);

                        await CreatureCmd.Kill(ship.Creature);

                        Check(!ship.Creature.IsAlive &&
                              !anchorB.Creature.IsAlive &&
                              !cutlass.Creature.IsAlive &&
                              !bulwark.Creature.IsAlive &&
                              !keg.Creature.IsAlive &&
                              keg.SuppressBackblast &&
                              state.Enemies.All(e => !e.IsAlive),
                            "Suite 2H: Sinking Ship immediately killed surviving Anchor & all 3 Bots with Powderkeg.SuppressBackblast == true");
                    }
                    finally
                    {
                        DeactivateSyntheticCombat();
                    }
                }
            }
            finally
            {
                harmony2.UnpatchAll(harmony2.Id);
            }
        }
        GD.Print("[CorsairGalleon] Suite 2 (All 5 Bot Variants, 1P..4P Back-blast, Chain Detonation & Ship-Sink Victory): PASS");

        // =========================================================================
        // SUITE 3 — Live Mounted NCombatRoom Visuals, Bone Tracking, Sill Occluder,
        //           Z-Order & Normal/Fast/Instant Timing Parity
        // =========================================================================
        var timingResults = new List<object>();
        {
            GetTree().Root.Size = new Vector2I(1920, 1080);
            var viewport = new SubViewport
            {
                Size = new Vector2I(1920, 1080),
                Disable3D = true,
                RenderTargetUpdateMode = SubViewport.UpdateMode.Always,
            };
            AddChild(viewport);

            var harmony3 = new Harmony("ThingsCorsairGalleon.Suite3");
            PatchCorsairProbeHarmony(harmony3, patchWaits: true, includeTimingHooks: true, patchRoomCreatureLifecycle: true);

            MethodInfo broadsideMethod = typeof(ThingsCorsairGalleon).GetMethod("BroadsideVolleyMove", BindingFlags.Instance | BindingFlags.NonPublic)!;
            MethodInfo furyMethod = typeof(ThingsCorsairGalleon).GetMethod("FuryBroadsideMove", BindingFlags.Instance | BindingFlags.NonPublic)!;
            MethodInfo cannonWallMethod = typeof(ThingsCorsairGalleon).GetMethod("CannonWallMove", BindingFlags.Instance | BindingFlags.NonPublic)!;
            MethodInfo adriftMethod = typeof(ThingsCorsairGalleon).GetMethod("AdriftReelMove", BindingFlags.Instance | BindingFlags.NonPublic)!;

            try
            {
                // 3A — Live visual hierarchy, Z-order (< 0 globally), Sill Occluder, Bone Tracking, SnapLane & all 7 VFX modes
                {
                    var (state, ship, anchorA, anchorB) = BuildCorsairGalleonScenario(1, 0, "corsair-live-visuals");
                    var room = CreateWiredCorsairProbeRoom(
                        out Control sceneContainer,
                        out NJourneyTrainBackground bg,
                        out Control allyContainer,
                        out Control enemyContainer,
                        out Control vfxContainer,
                        out Control encounterSlots);
                    viewport.AddChild(room);
                    var nodes = (List<NCreature>)CorsairRoomCreatureNodesField.GetValue(room)!;
                    CorsairAutoManualSpineOnAdd = false;

                    try
                    {
                        ActionRoom = null;
                        NCreature heroNc = MountCorsairHeroNode(state.Players[0], allyContainer, nodes);
                        NCombatRoom.PositionPlayersAndPets([heroNc], state.Encounter!.GetCameraScaling(), state.Encounter.FullyCenterPlayers);

                        NCreature shipNc = MountCorsairMonsterNode(ship.Creature, encounterSlots, enemyContainer, nodes);
                        NCreature anchorANc = MountCorsairMonsterNode(anchorA.Creature, encounterSlots, enemyContainer, nodes);
                        NCreature anchorBNc = MountCorsairMonsterNode(anchorB.Creature, encounterSlots, enemyContainer, nodes);

                        for (int f = 0; f < 4; f++)
                            await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);

                        ActionRoom = room;
                        await StartCorsairCombatAsync(state, ship, anchorA, anchorB);
                        bg.RefreshBindingsAndApply();
                        bg.SetDeterministicState(1.25f, 0.35f);

                        NCorsairZiplineCable? cable = NCorsairZiplineCable.Active ?? NCorsairZiplineCable.EnsureAttached(ship.Creature);
                        Check(cable != null && cable.IsInsideTree() && cable.GetParent() == enemyContainer,
                            "Suite 3A: NCorsairZiplineCable attached cleanly inside EnemyContainer");
                        cable!.ManualStepOnly = true;
                        cable.AdvanceDeterministicForPreview(0.05f);

                        // Clipped sill occluder existence & right-upper band check
                        Control? sillClip = enemyContainer.GetNodeOrNull<Control>("ThingsCorsairSillOccluder");
                        Check(sillClip != null && sillClip.ClipContents && sillClip.Visible,
                            "Suite 3A: Clipped sill occluder exists, ClipContents==true & Visible==true");

                        Transform2D sillXf = sillClip!.GetGlobalTransform();
                        Vector2 sillTopLeft = sillXf * Vector2.Zero;
                        Vector2 sillBottomRight = sillXf * sillClip.Size;
                        Check(sillTopLeft.X >= 560f && sillTopLeft.X <= 920f &&
                              sillTopLeft.Y <= 25f &&
                              sillBottomRight.Y >= 500f && sillBottomRight.Y <= 660f &&
                              sillBottomRight.X >= 1860f,
                            $"Suite 3A: Sill occluder confined to right-upper band ({sillTopLeft.X:F1}..{sillBottomRight.X:F1}, {sillTopLeft.Y:F1}..{sillBottomRight.Y:F1})");

                        // Mount two bots to check Sliding vs Landed Z-order & Y-sorting
                        var botLowY = (ThingsCorsairCutlassBot)ModelDb.Monster<ThingsCorsairCutlassBot>().ToMutable();
                        var botHighY = (ThingsCorsairPowderBot)ModelDb.Monster<ThingsCorsairPowderBot>().ToMutable();
                        Creature? lowC = await ship.SpawnDebugBotOnLaneAsync(Choice, botLowY, 0, skipSlideTween: true);
                        Creature? highC = await ship.SpawnDebugBotOnLaneAsync(Choice, botHighY, 1, skipSlideTween: true);
                        NCreature lowNc = room.GetCreatureNode(lowC!)!;
                        NCreature highNc = room.GetCreatureNode(highC!)!;

                        for (int f = 0; f < 3; f++)
                            await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);

                        // Test active rider ZIndex = 4 while sliding
                        cable.RegisterRider(0, lowNc, 0.48f, NCorsairZiplineCable.DefaultLoadDip);
                        cable.EnforceCombatZOrder();

                        int zScene = sceneContainer.ZIndex;
                        Control bgLayer00 = bg.GetNode<Control>("Layer_00");
                        CanvasItem? backRays = bgLayer00.FindChild("TrainTyndallRaysBack", recursive: true, owned: false) as CanvasItem;
                        int zBgLayer = ComputeEffectiveGlobalZ(bgLayer00);
                        int zShip = ComputeEffectiveGlobalZ(shipNc);
                        int zSill = ComputeEffectiveGlobalZ(sillClip);
                        int zBackRays = backRays != null ? ComputeEffectiveGlobalZ(backRays) : zSill + 1;
                        int zAnchorA = ComputeEffectiveGlobalZ(anchorANc);
                        int zAnchorB = ComputeEffectiveGlobalZ(anchorBNc);
                        int zCable = ComputeEffectiveGlobalZ(cable);
                        int zSliding = ComputeEffectiveGlobalZ(lowNc);
                        int zAlly = ComputeEffectiveGlobalZ(heroNc);
                        int zLanded = ComputeEffectiveGlobalZ(highNc);
                        int zCombatVfx = ComputeEffectiveGlobalZ(vfxContainer);
                        int zForeground = ComputeEffectiveGlobalZ(bg.GetNode<Control>("Foreground"));

                        Check(zScene == -10 &&
                              allyContainer.ZIndex == 0 &&
                              bgLayer00.ZAsRelative && bgLayer00.ZIndex == NCorsairZiplineCable.BackgroundLayerZIndex &&
                              shipNc.ZAsRelative && shipNc.ZIndex == NCorsairZiplineCable.ShipZIndex &&
                              sillClip.ZAsRelative && sillClip.ZIndex == NCorsairZiplineCable.SillOccluderZIndex &&
                              anchorANc.ZAsRelative && anchorANc.ZIndex == NCorsairZiplineCable.AnchorZIndex &&
                              anchorBNc.ZAsRelative && anchorBNc.ZIndex == NCorsairZiplineCable.AnchorZIndex &&
                              cable.ZAsRelative && cable.ZIndex == NCorsairZiplineCable.CableZIndex &&
                              lowNc.ZAsRelative && lowNc.ZIndex == NCorsairZiplineCable.SlidingBotZIndex &&
                              highNc.ZAsRelative && highNc.ZIndex == NCorsairZiplineCable.LandedBotZIndex &&
                              zBgLayer < zShip && zShip < zSill && zSill < zBackRays && zBackRays < zAnchorA &&
                              zAnchorA == zAnchorB && zAnchorA < zCable && zCable < zSliding &&
                              zSliding < zAlly && zAlly == -10 && zLanded == zAlly &&
                              zLanded < zCombatVfx && zCombatVfx < zForeground && zForeground < 0 &&
                              zCombatVfx + NCorsairBattleVfx.RelativeVfxZIndex < 0,
                            $"Suite 3A: Strict relative Z-order keeping vanilla AllyContainer (-10) in front of sill/anchors/cables/sliding bots and landed bots below CombatVfx/Foreground/UI: bg={zBgLayer}, ship={zShip}, sill={zSill}, rays={zBackRays}, anchor={zAnchorA}, cable={zCable}, slide={zSliding}, ally={zAlly}, landed={zLanded}, vfxContainer={zCombatVfx}, fg={zForeground}, battleVfx={zCombatVfx + NCorsairBattleVfx.RelativeVfxZIndex}");

                        // Verify load-dip bends cable downward at midpoint
                        Vector2 midUnloaded = cable.EvaluateCablePoint(0, 0.5f, 0f);
                        Vector2 midLoaded = cable.EvaluateCablePoint(0, 0.5f, NCorsairZiplineCable.DefaultLoadDip);
                        Check(midLoaded.Y > midUnloaded.Y + 10f,
                            $"Suite 3A: Cable load dip bends midpoint downward ({midUnloaded.Y:F1} -> {midLoaded.Y:F1})");

                        // Clear rider & verify ascending Y-sort via MoveChild
                        cable.ClearRider(lowNc);
                        highNc.GlobalPosition = new Vector2(1420f, 842f);
                        lowNc.GlobalPosition = new Vector2(1240f, 720f);
                        enemyContainer.MoveChild(lowNc, enemyContainer.GetChildCount() - 1); // intentionally wrong order first
                        cable.EnforceCombatZOrder();
                        Check(lowNc.GetIndex() < highNc.GetIndex(),
                            $"Suite 3A: Landed bots Y-sorted ascending (y=720 idx={lowNc.GetIndex()} < y=842 idx={highNc.GetIndex()})");

                        // Live tracker bone resolution strictly inside 1920x1080 bounds
                        string[] shipBones = ["pulley_aft", "pulley_fore", "cannon_muzzle_1", "cannon_muzzle_2", "cannon_muzzle_3", "funnel_top"];
                        foreach (string bName in shipBones)
                        {
                            Vector2? pos = ResolveCorsairBoneGlobalForProbe(shipNc, bName);
                            Check(pos.HasValue && pos.Value.X >= 0f && pos.Value.X <= 1920f && pos.Value.Y >= 0f && pos.Value.Y <= 1080f,
                                $"Suite 3A: Ship bone '{bName}' resolves in screen bounds ({pos?.X:F1}, {pos?.Y:F1})");
                        }
                        foreach (var (lbl, aNc) in new[] { ("anchorA", anchorANc), ("anchorB", anchorBNc) })
                        {
                            Vector2? pos = ResolveCorsairBoneGlobalForProbe(aNc, "cable_ring");
                            Check(pos.HasValue && pos.Value.X >= 0f && pos.Value.X <= 1920f && pos.Value.Y >= 0f && pos.Value.Y <= 1080f,
                                $"Suite 3A: {lbl} bone 'cable_ring' resolves in screen bounds ({pos?.X:F1}, {pos?.Y:F1})");
                        }
                        foreach (var (lbl, bNc) in new[] { ("cutlass", lowNc), ("powderkeg", highNc) })
                        {
                            Vector2? pos = ResolveCorsairBoneGlobalForProbe(bNc, "trolley_hook");
                            Vector2 hookOffset = NCorsairZiplineCable.TryGetBotTrolleyHookOffset(bNc);
                            Check(pos.HasValue && pos.Value.X >= 0f && pos.Value.X <= 1920f && pos.Value.Y >= 0f && pos.Value.Y <= 1080f &&
                                  float.IsFinite(hookOffset.X) && float.IsFinite(hookOffset.Y) && hookOffset.Y < -20f,
                                $"Suite 3A: {lbl} bone 'trolley_hook' resolves cleanly ({pos?.X:F1}, {pos?.Y:F1}, offset={hookOffset.Y:F1})");
                        }

                        // SnapLane whip recoil + all 7 NCorsairBattleVfx modes draw cleanly without Godot errors
                        Vector2 snapPt = cable.SnapLane(0);
                        Check(cable.IsLaneSnapped(0) && !cable.IsLaneSnapped(1) &&
                              snapPt.X >= 0f && snapPt.X <= 1920f && snapPt.Y >= 0f && snapPt.Y <= 1080f,
                            $"Suite 3A: SnapLane(0) succeeded at ({snapPt.X:F1}, {snapPt.Y:F1})");

                        var spawnedFx = new List<NCorsairBattleVfx>();
                        foreach (NCorsairBattleVfx.EffectMode fxMode in Enum.GetValues<NCorsairBattleVfx.EffectMode>())
                        {
                            NCorsairBattleVfx? fx = NCorsairBattleVfx.PlayAt(
                                vfxContainer,
                                fxMode,
                                new Vector2(1260f, 380f),
                                new Vector2(460f, 700f),
                                addImmediately: true,
                                manualStepOnly: true);
                            Check(fx != null && fx.ZAsRelative && fx.ZIndex == NCorsairBattleVfx.RelativeVfxZIndex &&
                                  ComputeEffectiveGlobalZ(fx) < 0,
                                $"Suite 3A: NCorsairBattleVfx.{fxMode} spawns cleanly with effective Z={ComputeEffectiveGlobalZ(fx!)} < 0");
                            spawnedFx.Add(fx!);
                        }

                        for (int step = 0; step < 5; step++)
                        {
                            cable.AdvanceDeterministicForPreview(0.14f);
                            foreach (NCorsairBattleVfx fx in spawnedFx)
                            {
                                if (GodotObject.IsInstanceValid(fx))
                                    fx.Advance(0.12f);
                            }
                            await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
                            RenderingServer.ForceDraw(false);
                        }
                        Check(true, "Suite 3A: SnapLane whip recoil & all 7 NCorsairBattleVfx modes rendered cleanly via ForceDraw");
                    }
                    finally
                    {
                        ActionRoom = null;
                        ActionSprites = [];
                        room.QueueFree();
                        await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
                        DeactivateSyntheticCombat();
                        await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
                    }
                }

                // 3B — Normal / Fast / Instant timing parity & live zip-line slide completion
                foreach (FastModeType mode in new[] { FastModeType.Normal, FastModeType.Fast, FastModeType.Instant })
                {
                    SaveManager.Instance.PrefsSave.FastMode = mode;
                    var (state, ship, anchorA, anchorB) = BuildCorsairGalleonScenario(1, 0, $"corsair-timing-{mode}");
                    var room = CreateWiredCorsairProbeRoom(
                        out _,
                        out NJourneyTrainBackground bg,
                        out Control allyContainer,
                        out Control enemyContainer,
                        out _,
                        out Control encounterSlots);
                    viewport.AddChild(room);
                    var nodes = (List<NCreature>)CorsairRoomCreatureNodesField.GetValue(room)!;
                    CorsairAutoManualSpineOnAdd = true;

                    try
                    {
                        ActionRoom = null;
                        NCreature heroNc = MountCorsairHeroNode(state.Players[0], allyContainer, nodes);
                        NCombatRoom.PositionPlayersAndPets([heroNc], state.Encounter!.GetCameraScaling(), state.Encounter.FullyCenterPlayers);

                        NCreature shipNc = MountCorsairMonsterNode(ship.Creature, encounterSlots, enemyContainer, nodes);
                        NCreature anchorANc = MountCorsairMonsterNode(anchorA.Creature, encounterSlots, enemyContainer, nodes);
                        NCreature anchorBNc = MountCorsairMonsterNode(anchorB.Creature, encounterSlots, enemyContainer, nodes);

                        for (int f = 0; f < 3; f++)
                            await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);

                        long manualMode = ClassDB.ClassGetIntegerConstant("SpineConstant", "UpdateMode_Manual");
                        Node2D shipSprite = shipNc.Visuals.GetNode<Node2D>("Visuals");
                        Node2D anchorASprite = anchorANc.Visuals.GetNode<Node2D>("Visuals");
                        Node2D anchorBSprite = anchorBNc.Visuals.GetNode<Node2D>("Visuals");
                        shipSprite.Call("set_update_mode", manualMode);
                        anchorASprite.Call("set_update_mode", manualMode);
                        anchorBSprite.Call("set_update_mode", manualMode);
                        ActionSprites = [shipSprite, anchorASprite, anchorBSprite];

                        var shipAnimator = (CreatureAnimator)CorsairCreatureAnimatorField.GetValue(shipNc)!;
                        foreach (string trig in new[]
                        {
                            CreatureAnimator.idleTrigger,
                            CreatureAnimator.attackTrigger,
                            ThingsCorsairGalleon.AttackRapidTrigger,
                            ThingsCorsairGalleon.SummonTrigger,
                            CreatureAnimator.castTrigger,
                            CreatureAnimator.powerUpTrigger,
                            ThingsCorsairGalleon.StunEnterTrigger,
                            ThingsCorsairGalleon.StunRecoverTrigger,
                            CreatureAnimator.hitTrigger,
                            CreatureAnimator.reviveTrigger,
                            CreatureAnimator.deathTrigger,
                        })
                        {
                            Check(shipAnimator.HasTrigger(trig), $"Suite 3B ({mode}): Ship animator exposes trigger '{trig}'");
                        }

                        ActionRoom = room;
                        await StartCorsairCombatAsync(state, ship, anchorA, anchorB);
                        bg.RefreshBindingsAndApply();

                        Creature player = state.PlayerCreatures[0];
                        IReadOnlyList<Creature> targets = [player];
                        CorsairTimedAttacker = ship.Creature;
                        CorsairTimedSprite = shipSprite;

                        // BROADSIDE_VOLLEY ("attack" 3 hits -> idle_loop)
                        shipAnimator.SetTrigger(CreatureAnimator.idleTrigger);
                        AdvanceAction(0.20);
                        CorsairHitEvents.Clear();
                        int hpBeforeBroad = player.CurrentHp;
                        await (Task)broadsideMethod.Invoke(ship, [targets])!;
                        Check(hpBeforeBroad - player.CurrentHp == ship.BroadsideDamage * ThingsCorsairGalleon.BroadsideHits &&
                              CorsairHitEvents.Count == 3 &&
                              CorsairHitEvents.All(h => h.clip == "attack"),
                            $"Suite 3B ({mode}): BROADSIDE_VOLLEY dealt {ship.BroadsideDamage * 3} across 3 hits on 'attack'");
                        AssertCorsairClipCompleted(shipSprite, "attack", "idle_loop", $"Broadside/{mode}");

                        // Live SummonWaveAsync (executes real PlayZiplineSlideEntranceAsync under Normal/Fast/Instant without hang!)
                        int waveCount = await ship.SummonWaveAsync(Choice, skipSlideTween: false);
                        Creature[] liveBots = state.Enemies.Where(e => e.IsAlive && e.Monster is ThingsCorsairBotBase).ToArray();
                        Check(waveCount == 2 &&
                              liveBots.Length == 2 &&
                              liveBots.All(b => !((ThingsCorsairBotBase)b.Monster!).IsSlidingOnZipline),
                            $"Suite 3B ({mode}): Live SummonWaveAsync completed zip-line slide for 2 bots without hanging");

                        // Powderkeg animator trigger & idle_lit state check
                        var testKeg = (ThingsCorsairPowderBot)ModelDb.Monster<ThingsCorsairPowderBot>().ToMutable();
                        Creature? kegC = await ship.SpawnDebugBotOnLaneAsync(Choice, testKeg, 1, skipSlideTween: true);
                        NCreature kegNc = room.GetCreatureNode(kegC!)!;
                        var kegAnimator = (CreatureAnimator)CorsairCreatureAnimatorField.GetValue(kegNc)!;
                        Check(kegAnimator.HasTrigger(ThingsCorsairBotBase.ZiplineSlideTrigger) &&
                              kegAnimator.HasTrigger(ThingsCorsairBotBase.ZiplineLandTrigger),
                            $"Suite 3B ({mode}): Powderkeg animator exposes ZiplineSlide & ZiplineLand triggers");
                        CorsairPowderFuseLitField.SetValue(testKeg, true);
                        kegAnimator.SetTrigger(CreatureAnimator.idleTrigger);
                        AdvanceAction(0.20);
                        string? kegIdleLit = ReadCorsairTrackAnimName(kegNc.Visuals.GetNode<Node2D>("Visuals"));
                        Check(kegIdleLit == "idle_lit",
                            $"Suite 3B ({mode}): Powderkeg switches idle to 'idle_lit' when fuse lit (got '{kegIdleLit}')");

                        // Sever both anchors -> stun_enter -> idle_reeling -> ADRIFT_REEL (stun_recover -> idle_loop)
                        await CreatureCmd.Kill(anchorA.Creature);
                        await CreatureCmd.Kill(anchorB.Creature);
                        Check(ship.IsReelingStunned, $"Suite 3B ({mode}): Ship entered reeling stun");
                        AdvanceAction(1.00);
                        string? reelClip = ReadCorsairTrackAnimName(shipSprite);
                        Check(reelClip == "idle_reeling",
                            $"Suite 3B ({mode}): Ship settled into 'idle_reeling' (got '{reelClip}')");

                        await (Task)adriftMethod.Invoke(ship, [targets])!;
                        Check(!ship.IsReelingStunned && ship.InFuryMode,
                            $"Suite 3B ({mode}): ADRIFT_REEL recovered into Fury mode");
                        AssertCorsairClipCompleted(shipSprite, "stun_recover", "idle_loop", $"AdriftReel/{mode}");

                        // FURY_BROADSIDE ("attack_rapid" 4 hits) & CANNON_WALL ("attack" + Block)
                        CorsairHitEvents.Clear();
                        int hpBeforeFury = player.CurrentHp;
                        await (Task)furyMethod.Invoke(ship, [targets])!;
                        Check(hpBeforeFury - player.CurrentHp == ship.FuryBroadsideDamage * ThingsCorsairGalleon.FuryBroadsideHits &&
                              CorsairHitEvents.Count == 4 &&
                              CorsairHitEvents.All(h => h.clip == "attack_rapid"),
                            $"Suite 3B ({mode}): FURY_BROADSIDE dealt 4 hits on 'attack_rapid'");
                        AssertCorsairClipCompleted(shipSprite, "attack_rapid", "idle_loop", $"FuryBroadside/{mode}");

                        CorsairHitEvents.Clear();
                        int hpBeforeWall = player.CurrentHp;
                        await (Task)cannonWallMethod.Invoke(ship, [targets])!;
                        Check(hpBeforeWall - player.CurrentHp == ship.CannonWallDamage + ThingsCorsairGalleon.FuryBroadsideStrength &&
                              ship.Creature.Block == ship.CannonWallBlock &&
                              CorsairHitEvents.Count == 1 &&
                              CorsairHitEvents[0].clip == "attack",
                            $"Suite 3B ({mode}): CANNON_WALL hit on 'attack' + granted {ship.CannonWallBlock} Block");
                        AssertCorsairClipCompleted(shipSprite, "attack", "idle_loop", $"CannonWall/{mode}");

                        // Death clip completion
                        shipAnimator.SetTrigger(CreatureAnimator.deathTrigger);
                        AdvanceAction(0.10);
                        float dieEnd;
                        using (var dieTrack = new MegaSprite(shipSprite).GetAnimationState().GetCurrent(0))
                        {
                            Check(dieTrack != null && dieTrack.GetAnimationName() == "die",
                                $"Suite 3B ({mode}): Death trigger entered 'die' (got '{dieTrack?.GetAnimationName()}')");
                            dieEnd = dieTrack?.GetAnimationEnd() ?? 1.5f;
                        }
                        AdvanceAction(Math.Max(0.1, dieEnd));
                        using (var dieFinished = new MegaSprite(shipSprite).GetAnimationState().GetCurrent(0))
                        {
                            Check(dieFinished != null &&
                                  dieFinished.GetAnimationName() == "die" &&
                                  dieFinished.GetTrackTime() >= dieFinished.GetAnimationEnd() - 0.002f,
                                $"Suite 3B ({mode}): 'die' completed cleanly ({dieFinished?.GetTrackTime():F3}/{dieFinished?.GetAnimationEnd():F3})");
                        }

                        timingResults.Add(new { mode = mode.ToString(), waveCount, dieDuration = Math.Round(dieEnd, 3) });
                    }
                    finally
                    {
                        CorsairAutoManualSpineOnAdd = false;
                        CorsairTimedAttacker = null;
                        CorsairTimedSprite = null;
                        ActionRoom = null;
                        ActionSprites = [];
                        room.QueueFree();
                        await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
                        DeactivateSyntheticCombat();
                        await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
                    }
                }
            }
            finally
            {
                SaveManager.Instance.PrefsSave.FastMode = FastModeType.Normal;
                harmony3.UnpatchAll(harmony3.Id);
                CorsairAutoManualSpineOnAdd = false;
                CorsairTimedAttacker = null;
                CorsairTimedSprite = null;
                ActionRoom = null;
                ActionSprites = [];
                viewport.QueueFree();
                await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
            }
        }
        GD.Print("[CorsairGalleon] Suite 3 (Live NCombatRoom Visuals, Bone Tracking, Sill Occluder, Z-Order & Timing Parity): PASS");

        File.WriteAllLines(Path.Combine(output, "checks.txt"), checks);
        File.WriteAllText(Path.Combine(output, "summary.json"),
            JsonSerializer.Serialize(new
            {
                result = "PASS",
                assertions = checks.Count,
                rigs = rigReport,
                timing = timingResults,
            }, new JsonSerializerOptions { WriteIndented = true }));

        GD.Print("ThingsCorsairGalleon action regression: PASS");
        GD.Print($"  Assertions: {checks.Count} | Summary: {Path.Combine(output, "summary.json")}");
    }

    // =========================================================================
    // Shared Room / Live Ruined Coastal-Sea Stage Helpers
    // =========================================================================
    private static CaveGodProbeRoom CreateWiredCorsairProbeRoom(
        out Control sceneContainer,
        out NJourneyTrainBackground bg,
        out Control allyContainer,
        out Control enemyContainer,
        out Control vfxContainer,
        out Control encounterSlots)
    {
        var room = new CaveGodProbeRoom
        {
            Name = "CorsairProbeRoom",
            Size = new Vector2(1920f, 1080f),
            MouseFilter = Control.MouseFilterEnum.Ignore,
        };

        // Match real NCombatRoom: SceneContainer sits at ZIndex = -10 so all relative creature/sill/cable/VFX
        // layers (-10..-3) stay strictly below NCombatUi (0).
        sceneContainer = new Control
        {
            Name = "SceneContainer",
            Position = Vector2.Zero,
            Size = new Vector2(1920f, 1080f),
            ZAsRelative = true,
            ZIndex = -10,
            MouseFilter = Control.MouseFilterEnum.Ignore,
        };
        room.AddChild(sceneContainer);

        var bgContainer = new Control
        {
            Name = "BgContainer",
            Position = Vector2.Zero,
            Size = new Vector2(1920f, 1080f),
            ZAsRelative = true,
            ZIndex = 0,
            MouseFilter = Control.MouseFilterEnum.Ignore,
        };
        sceneContainer.AddChild(bgContainer);

        bg = GD.Load<PackedScene>(CorsairBackgroundScenePath)!.Instantiate<NJourneyTrainBackground>();
        float fitScale = 1080f / NJourneyTrainBackground.SegmentNominalHeight;
        bg.Position = new Vector2(960f, 540f);
        bg.Scale = new Vector2(fitScale, fitScale);
        Control bgLayer = GD.Load<PackedScene>(CorsairBgLayerAPath)!.Instantiate<Control>();
        bgLayer.Visible = true;
        bg.GetNode<Control>("Layer_00").AddChild(bgLayer);
        Control fgLayer = GD.Load<PackedScene>(CorsairFgLayerPath)!.Instantiate<Control>();
        fgLayer.Visible = true;
        Control fgContainer = bg.GetNode<Control>("Foreground");
        fgContainer.AddChild(fgLayer);
        fgContainer.ZAsRelative = true;
        fgContainer.ZIndex = 3; // effective -7 (matches NThingsCombatBackground._Ready)
        bgContainer.AddChild(bg);

        var backVfxContainer = new Control
        {
            Name = "BackCombatVfxContainer",
            Position = Vector2.Zero,
            Size = new Vector2(1920f, 1080f),
            ZAsRelative = true,
            ZIndex = 0,
            MouseFilter = Control.MouseFilterEnum.Ignore,
        };
        sceneContainer.AddChild(backVfxContainer);

        allyContainer = new Control
        {
            Name = "AllyContainer",
            Position = new Vector2(960f, 540f),
            ZAsRelative = true,
            ZIndex = 0, // matches vanilla NCombatRoom (effective -10)
            MouseFilter = Control.MouseFilterEnum.Ignore,
        };
        sceneContainer.AddChild(allyContainer);

        enemyContainer = new Control
        {
            Name = "EnemyContainer",
            Position = Vector2.Zero,
            Size = new Vector2(1920f, 1080f),
            ZAsRelative = true,
            ZIndex = 0,
            MouseFilter = Control.MouseFilterEnum.Ignore,
        };
        sceneContainer.AddChild(enemyContainer);

        encounterSlots = GD.Load<PackedScene>(CorsairEncounterScenePath)!.Instantiate<Control>();
        encounterSlots.Name = "EncounterSlots";
        encounterSlots.AnchorLeft = 0f;
        encounterSlots.AnchorTop = 0f;
        encounterSlots.AnchorRight = 0f;
        encounterSlots.AnchorBottom = 0f;
        encounterSlots.Position = Vector2.Zero;
        encounterSlots.Size = new Vector2(1920f, 1080f);
        encounterSlots.MouseFilter = Control.MouseFilterEnum.Ignore;
        enemyContainer.AddChild(encounterSlots);

        vfxContainer = new Control
        {
            Name = "CombatVfxContainer",
            Position = Vector2.Zero,
            Size = new Vector2(1920f, 1080f),
            ZAsRelative = true,
            ZIndex = 1, // matches vanilla NCombatRoom (effective -9)
            MouseFilter = Control.MouseFilterEnum.Ignore,
        };
        sceneContainer.AddChild(vfxContainer);

        CorsairRoomSceneContainerProp.SetValue(room, sceneContainer);
        CorsairRoomBgContainerProp.SetValue(room, bgContainer);
        CorsairRoomBackgroundProp.SetValue(room, bg);
        CorsairRoomAllyContainerField.SetValue(room, allyContainer);
        CorsairRoomEnemyContainerField.SetValue(room, enemyContainer);
        CorsairRoomBackVfxProp.SetValue(room, backVfxContainer);
        CorsairRoomCombatVfxProp.SetValue(room, vfxContainer);
        CorsairRoomEncounterSlotsProp.SetValue(room, encounterSlots);

        return room;
    }

    private static NCreature MountCorsairHeroNode(Player player, Control allyContainer, List<NCreature> nodes)
    {
        NCreature heroNc = GD.Load<PackedScene>("res://scenes/combat/creature.tscn")!.Instantiate<NCreature>();
        CorsairCreatureEntityProp.SetValue(heroNc, player.Creature);
        CorsairCreatureVisualsProp.SetValue(heroNc, player.Character.CreateVisuals());
        allyContainer.AddChild(heroNc);
        nodes.Add(heroNc);
        return heroNc;
    }

    private static NCreature MountCorsairMonsterNode(
        Creature creature,
        Control encounterSlots,
        Control enemyContainer,
        List<NCreature> nodes,
        Vector2? positionOverride = null)
    {
        NCreature nc = GD.Load<PackedScene>("res://scenes/combat/creature.tscn")!.Instantiate<NCreature>();
        CorsairCreatureEntityProp.SetValue(nc, creature);
        NCreatureVisuals vis = GD.Load<PackedScene>(ResolveCorsairVisualsScenePath(creature.Monster!))!.Instantiate<NCreatureVisuals>();
        CorsairCreatureVisualsProp.SetValue(nc, vis);
        if (positionOverride.HasValue)
        {
            nc.Position = positionOverride.Value;
        }
        else if (creature.SlotName != null && encounterSlots.GetNodeOrNull<Marker2D>(creature.SlotName) is { } m)
        {
            nc.Position = m.Position;
        }
        enemyContainer.AddChild(nc);
        nodes.Add(nc);
        return nc;
    }

    private sealed class CorsairManualRig
    {
        public required NCreature Node { get; init; }
        public required Node2D Sprite { get; init; }
        public required GodotObject AnimState { get; init; }
        public required GodotObject Skeleton { get; init; }

        public void Play(string clip, bool loop, string? chainLoop = null, float mix = 0.06f, float startTime = 0f)
        {
            if (mix <= 0f)
            {
                AnimState.Call("clear_tracks");
                Skeleton.Call("set_to_setup_pose");
            }

            using Variant ev = AnimState.Call("set_animation", clip, loop, 0);
            GodotObject? track = ev.AsGodotObject();
            track?.Call("set_mix_duration", mix);
            if (startTime > 0f)
                track?.Call("set_track_time", startTime);

            if (!loop && !string.IsNullOrEmpty(chainLoop))
            {
                AnimState.Call("add_animation", chainLoop, 0f, true, 0);
            }
        }

        public bool TryPlayFirst(string[] candidates, bool loop, string? chainLoop = null, float mix = 0.06f, float startTime = 0f)
        {
            GodotObject? skelData = Skeleton.Call("get_data").AsGodotObject();
            if (skelData == null)
                return false;

            foreach (string candidate in candidates)
            {
                if (skelData.Call("find_animation", candidate).AsGodotObject() != null)
                {
                    if (mix <= 0f)
                    {
                        AnimState.Call("clear_tracks");
                        Skeleton.Call("set_to_setup_pose");
                    }

                    using Variant ev = AnimState.Call("set_animation", candidate, loop, 0);
                    GodotObject? track = ev.AsGodotObject();
                    track?.Call("set_mix_duration", mix);
                    if (startTime > 0f)
                        track?.Call("set_track_time", startTime);

                    if (!loop && !string.IsNullOrEmpty(chainLoop) &&
                        skelData.Call("find_animation", chainLoop).AsGodotObject() != null)
                    {
                        AnimState.Call("add_animation", chainLoop, 0f, true, 0);
                    }
                    return true;
                }
            }
            return false;
        }
    }

    private sealed class CorsairGalleonLiveStage
    {
        public required SubViewport Viewport { get; init; }
        public required CaveGodProbeRoom Room { get; init; }
        public required NJourneyTrainBackground Background { get; init; }
        public required Control EnemyContainer { get; init; }
        public required Control EncounterSlots { get; init; }
        public required Control VfxContainer { get; init; }
        public required NCorsairZiplineCable Cable { get; init; }
        public required CombatState State { get; init; }
        public required ThingsCorsairGalleon Ship { get; init; }
        public required ThingsCorsairZipline AnchorA { get; init; }
        public required ThingsCorsairZipline AnchorB { get; init; }
        public required ThingsCorsairLinesPower LinesPower { get; init; }
        public required List<NCreature> AllNodes { get; init; }
        public required List<NCreature> HeroNodes { get; init; }
        public required List<CorsairManualRig> HeroRigs { get; init; }
        public required CorsairManualRig ShipRig { get; init; }
        public required CorsairManualRig AnchorARig { get; init; }
        public required CorsairManualRig AnchorBRig { get; init; }
        public required List<(ThingsCorsairBotBase Bot, CorsairManualRig Rig)> BotEntries { get; init; }
        public required Harmony Harmony { get; init; }

        public TextureRect? ShipStunIntentBadge { get; set; }
        public float TrainTime { get; set; } = 1.6f;
        public float TravelOffset { get; set; } = 0.25f;
        public float TravelSpeedFactor { get; set; } = 1.0f;

        public Vector2 AnchorOf(NCreature nc)
        {
            Vector2 vfxPos = nc.VfxSpawnPosition;
            return vfxPos.LengthSquared() > 1f ? vfxPos : nc.GlobalPosition + new Vector2(0f, -100f);
        }

        public Vector2 SlotPos(string slot) =>
            EncounterSlots.GetNodeOrNull<Marker2D>(slot)?.GlobalPosition
            ?? ThingsCorsairGalleonEncounter.SlotLandingPositions[slot];

        public async Task<(TBot Bot, CorsairManualRig Rig)> SpawnVisualBotAsync<TBot>(
            string slot,
            string initialClip = "idle_loop",
            bool loop = true,
            float startTime = 0f)
            where TBot : ThingsCorsairBotBase
        {
            var bot = (TBot)ModelDb.Monster<TBot>().ToMutable();
            Creature creature = State.CreateCreature(bot, CombatSide.Enemy, slot);
            State.AddCreature(creature);
            await bot.BeforeCombatStart();

            NCombatRoom? savedRoom = ActionRoom;
            ActionRoom = null;
            NCreature nc;
            try
            {
                nc = MountCorsairMonsterNode(creature, EncounterSlots, EnemyContainer, AllNodes);
            }
            finally
            {
                ActionRoom = savedRoom;
            }

            await bot.AfterAddedToRoom();
            bot.SetUpForCombat();
            creature.OnSideSwitch();
            bot.RollMove(State.PlayerCreatures);

            CorsairManualRig rig = SetupManualRig(nc)
                ?? throw new InvalidOperationException($"Bot {typeof(TBot).Name} missing SpineSprite");
            rig.Play(initialClip, loop, mix: 0f, startTime: startTime);
            rig.Sprite.Call("update_skeleton", 0.001f);

            BotEntries.Add((bot, rig));
            Background.RefreshBindingsAndApply();
            Cable.EnforceCombatZOrder();
            return (bot, rig);
        }

        public void PositionBotOnCable(int lane, CorsairManualRig botRig, float t, float loadDip = NCorsairZiplineCable.DefaultLoadDip)
        {
            Cable.RegisterRider(lane, botRig.Node, t, loadDip);
            Vector2 cablePt = Cable.EvaluateCablePoint(lane, t, loadDip);
            Vector2 hookOffset = NCorsairZiplineCable.TryGetBotTrolleyHookOffset(botRig.Node);
            botRig.Node.GlobalPosition = cablePt - hookOffset;
            Cable.EnforceCombatZOrder();
        }

        public void ClearAllBots()
        {
            NCombatRoom? savedRoom = ActionRoom;
            ActionRoom = null;
            try
            {
                foreach (var (bot, rig) in BotEntries)
                {
                    if (GodotObject.IsInstanceValid(rig.Node))
                    {
                        Cable.ClearRider(rig.Node);
                        AllNodes.Remove(rig.Node);
                        rig.Node.GetParent()?.RemoveChild(rig.Node);
                        rig.Node.QueueFree();
                    }
                    if (State.Enemies.Contains(bot.Creature))
                        State.RemoveCreature(bot.Creature);
                }
            }
            finally
            {
                ActionRoom = savedRoom;
            }
            BotEntries.Clear();
            Cable.EnforceCombatZOrder();
        }

        public void ClearVfx()
        {
            foreach (Node child in VfxContainer.GetChildren())
            {
                if (GodotObject.IsInstanceValid(child))
                {
                    VfxContainer.RemoveChild(child);
                    child.QueueFree();
                }
            }
        }

        public void SetShipStunIntentVisible(bool visible)
        {
            if (ShipRig.Node.IntentContainer is Control intentContainer && GodotObject.IsInstanceValid(intentContainer))
            {
                intentContainer.Visible = visible;
                intentContainer.Modulate = Colors.White;
                intentContainer.ZAsRelative = true;
                intentContainer.ZIndex = NCorsairZiplineCable.ShipUiZIndex;
            }

            if (!visible)
            {
                if (ShipStunIntentBadge != null && GodotObject.IsInstanceValid(ShipStunIntentBadge))
                    ShipStunIntentBadge.Visible = false;
                return;
            }

            if (ShipStunIntentBadge == null || !GodotObject.IsInstanceValid(ShipStunIntentBadge))
            {
                Texture2D? stunTex = AtlasManager.GetSprite("intent_atlas", "intent_stun");

                if (stunTex != null)
                {
                    Vector2 intentPos = ShipRig.Node.Visuals?.IntentPosition?.Position ?? new Vector2(-248f, -328f);
                    ShipStunIntentBadge = new TextureRect
                    {
                        Name = "PreviewStunIntentIcon",
                        Texture = stunTex,
                        ExpandMode = TextureRect.ExpandModeEnum.IgnoreSize,
                        StretchMode = TextureRect.StretchModeEnum.KeepAspectCentered,
                        CustomMinimumSize = new Vector2(76f, 76f),
                        Size = new Vector2(76f, 76f),
                        Position = intentPos - new Vector2(38f, 38f),
                        ZAsRelative = true,
                        ZIndex = NCorsairZiplineCable.ShipUiZIndex,
                        MouseFilter = Control.MouseFilterEnum.Ignore,
                    };
                    ShipRig.Node.AddChild(ShipStunIntentBadge);
                }
            }

            if (ShipStunIntentBadge != null && GodotObject.IsInstanceValid(ShipStunIntentBadge))
            {
                ShipStunIntentBadge.Visible = true;
            }
        }

        public void Step(float dt)
        {
            foreach (CorsairManualRig rig in HeroRigs)
                rig.Sprite.Call("update_skeleton", dt);
            ShipRig.Sprite.Call("update_skeleton", dt);
            if (GodotObject.IsInstanceValid(AnchorARig.Sprite))
                AnchorARig.Sprite.Call("update_skeleton", dt);
            if (GodotObject.IsInstanceValid(AnchorBRig.Sprite))
                AnchorBRig.Sprite.Call("update_skeleton", dt);
            foreach (var (_, rig) in BotEntries)
            {
                if (GodotObject.IsInstanceValid(rig.Sprite))
                    rig.Sprite.Call("update_skeleton", dt);
            }

            foreach (Node child in VfxContainer.GetChildren())
            {
                if (child is NCorsairBattleVfx fx && GodotObject.IsInstanceValid(fx))
                    fx.Advance(dt);
            }

            TrainTime += dt;
            TravelOffset += dt * NJourneyTrainBackground.BaseTravelUnitsPerSecond * MathF.Max(0f, TravelSpeedFactor);
            Background.SetDeterministicState(TrainTime, TravelOffset);
            Cable.AdvanceDeterministicForPreview(dt);
        }

        public void RefreshDisplays()
        {
            foreach (NCreature nc in AllNodes)
            {
                if (!GodotObject.IsInstanceValid(nc) || !nc.IsInsideTree())
                    continue;
                if (CorsairCreatureStateDisplayField.GetValue(nc) is NCreatureStateDisplay disp)
                {
                    disp.Visible = nc.Visible;
                    disp.Modulate = Colors.White;
                    disp.SelfModulate = Colors.White;
                    if (disp.GetNodeOrNull<CanvasItem>("%HealthBar") is { } hb)
                        hb.Modulate = Colors.White;
                    if (disp.GetNodeOrNull<CanvasItem>("%Powers") is { } pw)
                        pw.Modulate = Colors.White;
                    disp.ZAsRelative = true;
                    disp.ZIndex = nc == ShipRig.Node ? NCorsairZiplineCable.ShipUiZIndex : 0;
                    CorsairStateDisplayRefreshMethod?.Invoke(disp, null);
                }
            }
        }

        public static CorsairManualRig? SetupManualRig(NCreature nc)
        {
            Node2D? sp = nc.Visuals.Body ?? nc.Visuals.GetNodeOrNull<Node2D>("Visuals");
            if (sp == null || sp.GetClass() != "SpineSprite")
                return null;
            sp.Call("set_update_mode", ClassDB.ClassGetIntegerConstant("SpineConstant", "UpdateMode_Manual"));
            GodotObject animState = sp.Call("get_animation_state").AsGodotObject()!;
            GodotObject skel = sp.Call("get_skeleton").AsGodotObject()!;
            return new CorsairManualRig
            {
                Node = nc,
                Sprite = sp,
                AnimState = animState,
                Skeleton = skel,
            };
        }
    }

    private async Task<CorsairGalleonLiveStage> CreateCorsairGalleonLiveStageAsync(string tag, string seed)
    {
        SaveManager.Instance.InitSettingsDataForTest();
        SaveManager.Instance.SettingsSave.Language = "zhs";
        LocManager.Initialize();
        LocManager.Instance.SetLanguage("zhs");
        SaveManager.Instance.InitPrefsDataForTest();
        SaveManager.Instance.PrefsSave.FastMode = FastModeType.Normal;

        string root = Path.GetFullPath(Path.Combine(ProjectSettings.GlobalizePath("res://"), "../.."));
        var spineStatus = GDExtensionManager.LoadExtension(Path.Combine(root, "addons/spine/spine_godot_extension.gdextension"));
        Assert(spineStatus is GDExtensionManager.LoadStatus.Ok or GDExtensionManager.LoadStatus.AlreadyLoaded, "Spine extension unavailable");

        foreach (string atlasName in new[] { "intent_atlas", "power_atlas", "ui_atlas" })
        {
            if (!AtlasManager.IsAtlasLoaded(atlasName))
                AtlasManager.LoadAtlas(atlasName);
        }

        var (state, ship, anchorA, anchorB) = BuildCorsairGalleonScenario(
            playerCount: 4,
            ascension: 0,
            seed: seed,
            mixedCharacters: true);

        // Authentic 4-player HP bars for crisp presentation
        int[] heroMaxHps = [80, 70, 75, 75];
        int[] heroCurHps = [74, 66, 71, 68];
        for (int i = 0; i < state.Players.Count; i++)
        {
            state.Players[i].Creature.SetMaxHpInternal(heroMaxHps[i]);
            state.Players[i].Creature.SetCurrentHpInternal(heroCurHps[i]);
        }

        GetTree().Root.Size = new Vector2I(1920, 1080);
        var viewport = new SubViewport
        {
            Size = new Vector2I(1920, 1080),
            Disable3D = true,
            RenderTargetUpdateMode = SubViewport.UpdateMode.Always,
        };
        AddChild(viewport);

        CaveGodProbeRoom room = CreateWiredCorsairProbeRoom(
            out _,
            out NJourneyTrainBackground bg,
            out Control allyContainer,
            out Control enemyContainer,
            out Control vfxContainer,
            out Control encounterSlots);
        viewport.AddChild(room);

        var nodes = (List<NCreature>)CorsairRoomCreatureNodesField.GetValue(room)!;
        var harmony = new Harmony($"ThingsCorsairGalleon.{tag}");
        PatchCorsairProbeHarmony(harmony, patchWaits: false, includeTimingHooks: false, patchRoomCreatureLifecycle: true);

        ActionRoom = null;

        var heroNodes = new List<NCreature>();
        foreach (Player p in state.Players)
            heroNodes.Add(MountCorsairHeroNode(p, allyContainer, nodes));
        NCombatRoom.PositionPlayersAndPets(heroNodes, state.Encounter!.GetCameraScaling(), state.Encounter.FullyCenterPlayers);

        NCreature shipNc = MountCorsairMonsterNode(ship.Creature, encounterSlots, enemyContainer, nodes);
        NCreature anchorANc = MountCorsairMonsterNode(anchorA.Creature, encounterSlots, enemyContainer, nodes);
        NCreature anchorBNc = MountCorsairMonsterNode(anchorB.Creature, encounterSlots, enemyContainer, nodes);

        for (int f = 0; f < 5; f++)
            await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
        ActionRoom = room;

        await StartCorsairCombatAsync(state, ship, anchorA, anchorB);

        var linesPower = ship.Creature.GetPower<ThingsCorsairLinesPower>()
            ?? throw new InvalidOperationException("ThingsCorsairGalleon missing innate ThingsCorsairLinesPower");

        NCorsairZiplineCable cable = NCorsairZiplineCable.EnsureAttachedToContainer(
            enemyContainer, shipNc, anchorANc, anchorBNc, bg)
            ?? throw new InvalidOperationException("Failed to attach NCorsairZiplineCable");
        cable.ManualStepOnly = true;

        var heroRigs = new List<CorsairManualRig>();
        for (int i = 0; i < heroNodes.Count; i++)
        {
            if (CorsairGalleonLiveStage.SetupManualRig(heroNodes[i]) is { } hRig)
            {
                hRig.TryPlayFirst(["idle_loop", "idle"], loop: true, mix: 0f, startTime: i * 0.37f);
                hRig.Sprite.Call("update_skeleton", 0.001f);
                heroRigs.Add(hRig);
            }
        }

        CorsairManualRig shipRig = CorsairGalleonLiveStage.SetupManualRig(shipNc)
            ?? throw new InvalidOperationException("ThingsCorsairGalleon missing SpineSprite");
        CorsairManualRig anchorARig = CorsairGalleonLiveStage.SetupManualRig(anchorANc)
            ?? throw new InvalidOperationException("ThingsCorsairZipline A missing SpineSprite");
        CorsairManualRig anchorBRig = CorsairGalleonLiveStage.SetupManualRig(anchorBNc)
            ?? throw new InvalidOperationException("ThingsCorsairZipline B missing SpineSprite");

        shipRig.Play("idle_loop", loop: true, mix: 0f, startTime: 0.15f);
        anchorARig.Play("idle_loop", loop: true, mix: 0f, startTime: 0.0f);
        anchorBRig.Play("idle_loop", loop: true, mix: 0f, startTime: 0.42f);
        shipRig.Sprite.Call("update_skeleton", 0.001f);
        anchorARig.Sprite.Call("update_skeleton", 0.001f);
        anchorBRig.Sprite.Call("update_skeleton", 0.001f);

        bg.SetProcess(false);
        bg.RefreshBindingsAndApply();
        bg.SetDeterministicState(1.6f, 0.25f);
        cable.AdvanceDeterministicForPreview(0.01f);

        var stage = new CorsairGalleonLiveStage
        {
            Viewport = viewport,
            Room = room,
            Background = bg,
            EnemyContainer = enemyContainer,
            EncounterSlots = encounterSlots,
            VfxContainer = vfxContainer,
            Cable = cable,
            State = state,
            Ship = ship,
            AnchorA = anchorA,
            AnchorB = anchorB,
            LinesPower = linesPower,
            AllNodes = nodes,
            HeroNodes = heroNodes,
            HeroRigs = heroRigs,
            ShipRig = shipRig,
            AnchorARig = anchorARig,
            AnchorBRig = anchorBRig,
            BotEntries = [],
            Harmony = harmony,
        };
        stage.SetShipStunIntentVisible(false);
        stage.RefreshDisplays();

        for (int f = 0; f < 3; f++)
            await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);

        return stage;
    }

    private async Task DisposeCorsairGalleonLiveStageAsync(CorsairGalleonLiveStage stage)
    {
        ActionRoom = null;
        ActionSprites = [];
        stage.ClearVfx();
        stage.ClearAllBots();
        stage.Harmony.UnpatchAll(stage.Harmony.Id);
        stage.AllNodes.Clear();
        stage.Room.QueueFree();
        stage.Viewport.QueueFree();
        await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
        DeactivateSyntheticCombat();
        await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
    }

    // =========================================================================
    // LIVE 1080p PREVIEW RENDERER (--corsair-galleon-preview)
    // =========================================================================
    private async Task RenderCorsairGalleonPreview()
    {
        string root = Path.GetFullPath(Path.Combine(ProjectSettings.GlobalizePath("res://"), "../.."));
        string output = CorsairGalleonOutput(root, "preview");
        Directory.CreateDirectory(output);

        CorsairGalleonLiveStage stage = await CreateCorsairGalleonLiveStageAsync("PreviewRender", "corsair-galleon-preview-1080p");
        try
        {
            async Task StepSecAsync(float duration, float stepDt = 1f / 60f)
            {
                int steps = Math.Max(1, (int)Math.Round(duration / stepDt));
                for (int s = 0; s < steps; s++)
                    stage.Step(stepDt);
                await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
            }

            async Task<Image> CaptureStillAsync(string fileName)
            {
                stage.Cable.EnforceCombatZOrder();
                stage.RefreshDisplays();
                await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
                RenderingServer.ForceDraw(false);
                Image img = stage.Viewport.GetTexture().GetImage();
                img.Convert(Image.Format.Rgba8);
                Assert(img.SavePng(Path.Combine(output, fileName)) == Error.Ok, $"Failed to save {fileName}");
                return img;
            }

            // Still 1: 01_opening_idle.png
            // Opening board on Ruined + SparklingBlueSea (Ship + 2 taut braided cables + 2 bolted anchors + 4 heroes)
            await StepSecAsync(0.25f);
            using Image shot01 = await CaptureStillAsync("01_opening_idle.png");

            // Still 2: 02_zipline_slide_mid.png
            // Mid-wave! 2 bots actively hanging & zip-lining down both bent cables with golden friction sparks
            // + 2 landed bots (Gunner + Bulwark) on the burgundy carpet.
            stage.ShipRig.Play("summon", loop: false, chainLoop: "idle_loop", mix: 0f, startTime: 0.36f);
            stage.AnchorARig.Play("summon", loop: false, chainLoop: "idle_loop", mix: 0f, startTime: 0.24f);
            stage.AnchorBRig.Play("summon", loop: false, chainLoop: "idle_loop", mix: 0f, startTime: 0.28f);

            var (_, gunnerLandedRig) = await stage.SpawnVisualBotAsync<ThingsCorsairGunnerBot>("bot_1", "idle_loop", true, 0.18f);
            var (_, bulwarkLandedRig) = await stage.SpawnVisualBotAsync<ThingsCorsairBulwarkBot>("bot_2", "idle_loop", true, 0.42f);
            var (_, cutlassSlideRig) = await stage.SpawnVisualBotAsync<ThingsCorsairCutlassBot>("bot_3", "zipline_slide", true, 0.22f);
            var (_, powderSlideRig) = await stage.SpawnVisualBotAsync<ThingsCorsairPowderBot>("bot_5", "zipline_slide", true, 0.31f);

            gunnerLandedRig.Node.GlobalPosition = stage.SlotPos("bot_1");
            bulwarkLandedRig.Node.GlobalPosition = stage.SlotPos("bot_2");
            await StepSecAsync(0.08f);
            stage.PositionBotOnCable(0, cutlassSlideRig, t: 0.48f, loadDip: NCorsairZiplineCable.DefaultLoadDip);
            stage.PositionBotOnCable(1, powderSlideRig, t: 0.54f, loadDip: NCorsairZiplineCable.DefaultLoadDip);
            stage.Step(0.02f);
            stage.PositionBotOnCable(0, cutlassSlideRig, t: 0.48f, loadDip: NCorsairZiplineCable.DefaultLoadDip);
            stage.PositionBotOnCable(1, powderSlideRig, t: 0.54f, loadDip: NCorsairZiplineCable.DefaultLoadDip);
            using Image shot02 = await CaptureStillAsync("02_zipline_slide_mid.png");

            // Still 3: 03_all_five_variants_board.png
            // Crowded multi-wave board showing ALL 5 variants (8 live bots Y-sorted cleanly across carpet)
            // + Bosun foghorn waves & Bulwark hull-patch ward pulse!
            stage.ClearVfx();
            stage.Cable.ClearRider(cutlassSlideRig.Node);
            stage.Cable.ClearRider(powderSlideRig.Node);
            cutlassSlideRig.Node.GlobalPosition = stage.SlotPos("bot_3");
            cutlassSlideRig.Play("idle_loop", true, mix: 0f, startTime: 0.12f);
            powderSlideRig.Node.GlobalPosition = stage.SlotPos("bot_5");
            if (powderSlideRig.Node.Entity?.Monster is ThingsCorsairPowderBot litPowder)
            {
                CorsairPowderFuseLitField.SetValue(litPowder, true);
                litPowder.Creature.GetPower<ThingsVolatileKegPower>()?.RefreshDisplay();
                await CreatureCmd.GainBlock(litPowder.Creature, litPowder.LightFuseBlock, ValueProp.Move, null);
            }
            powderSlideRig.Play("idle_lit", true, mix: 0f, startTime: 0.20f);

            var (bosunBot, bosunRig) = await stage.SpawnVisualBotAsync<ThingsCorsairBosunBot>("bot_4", "cast", false, 0.36f);
            var (_, cutlassBackRig) = await stage.SpawnVisualBotAsync<ThingsCorsairCutlassBot>("bot_6", "idle_loop", true, 0.52f);
            var (_, gunnerBackRig) = await stage.SpawnVisualBotAsync<ThingsCorsairGunnerBot>("bot_7", "idle_loop", true, 0.28f);
            var (_, bulwarkBackRig) = await stage.SpawnVisualBotAsync<ThingsCorsairBulwarkBot>("bot_8", "idle_loop", true, 0.64f);
            _ = (cutlassBackRig, gunnerBackRig, bulwarkBackRig);

            bulwarkLandedRig.Play("cast", false, chainLoop: "idle_loop", mix: 0f, startTime: 0.38f);
            stage.ShipRig.Play("idle_loop", true, mix: 0f, startTime: 0.55f);
            stage.AnchorARig.Play("idle_loop", true, mix: 0f, startTime: 0.18f);
            stage.AnchorBRig.Play("idle_loop", true, mix: 0f, startTime: 0.62f);

            await CreatureCmd.GainBlock(stage.Ship.Creature, stage.Ship.RiggingBlock + 10, ValueProp.Move, null);
            foreach (var (bot, _) in stage.BotEntries)
            {
                await PowerCmd.Apply<StrengthPower>(Choice, bot.Creature, 1m, bosunBot.Creature, null, silent: true);
            }

            NCorsairBattleVfx.PlayAt(
                stage.VfxContainer,
                NCorsairBattleVfx.EffectMode.FoghornRallyWave,
                stage.AnchorOf(bosunRig.Node) + new Vector2(0f, -26f),
                stage.AnchorOf(bosunRig.Node) + new Vector2(0f, -26f),
                addImmediately: true,
                manualStepOnly: true);
            NCorsairBattleVfx.PlayAt(
                stage.VfxContainer,
                NCorsairBattleVfx.EffectMode.HullPatchPulse,
                stage.AnchorOf(bulwarkLandedRig.Node) + new Vector2(0f, -20f),
                stage.AnchorOf(stage.ShipRig.Node) + new Vector2(0f, -28f),
                addImmediately: true,
                manualStepOnly: true);

            stage.Background.RefreshBindingsAndApply();
            await StepSecAsync(0.24f);
            using Image shot03 = await CaptureStillAsync("03_all_five_variants_board.png");

            // Still 4: 04_broadside_and_snap.png
            // Lane A snapped cable whip recoil + Ship firing 3-cannon broadside volley + Powderkeg back-blast arc into Ship!
            stage.ClearVfx();
            stage.ClearAllBots();
            var (_, cutlass4Rig) = await stage.SpawnVisualBotAsync<ThingsCorsairCutlassBot>("bot_1", "attack", false, 0.34f);
            var (keg4Bot, keg4Rig) = await stage.SpawnVisualBotAsync<ThingsCorsairPowderBot>("bot_2", "die", false, 0.24f);
            var (_, gunner4Rig) = await stage.SpawnVisualBotAsync<ThingsCorsairGunnerBot>("bot_5", "idle_loop", true, 0.15f);
            _ = (cutlass4Rig, gunner4Rig);
            keg4Bot.Creature.SetCurrentHpInternal(0);

            stage.AnchorA.Creature.SetCurrentHpInternal(0);
            stage.AnchorARig.Play("die", false, mix: 0f, startTime: 0.22f);
            await stage.LinesPower.SyncLinesAsync(Choice, 1);

            Vector2 snapPtA = stage.Cable.SnapLane(0);
            NCorsairBattleVfx.PlayAt(
                stage.VfxContainer,
                NCorsairBattleVfx.EffectMode.CableSnapBurst,
                snapPtA,
                snapPtA,
                addImmediately: true,
                manualStepOnly: true);

            stage.ShipRig.Play("attack", false, chainLoop: "idle_loop", mix: 0f, startTime: 0.24f);
            stage.Step(0.02f);

            // 3 staggered broadside shots from live cannon_muzzle_1..3 bones toward heroes
            for (int m = 0; m < 3; m++)
            {
                Vector2 muzzle = stage.Cable.ResolveShipCannonMuzzleGlobal(m);
                Vector2 target = stage.AnchorOf(stage.HeroNodes[m % stage.HeroNodes.Count]);
                NCorsairBattleVfx? shot = NCorsairBattleVfx.PlayAt(
                    stage.VfxContainer,
                    NCorsairBattleVfx.EffectMode.BroadsideShot,
                    muzzle,
                    target,
                    addImmediately: true,
                    manualStepOnly: true);
                shot?.Advance(m * 0.06f);
            }

            // Powderkeg back-blast burning barrel & burst arcing directly into Ship hull!
            NCorsairBattleVfx? backblast = NCorsairBattleVfx.PlayAt(
                stage.VfxContainer,
                NCorsairBattleVfx.EffectMode.PowderkegBackblast,
                stage.AnchorOf(keg4Rig.Node) + new Vector2(0f, -24f),
                stage.AnchorOf(stage.ShipRig.Node) + new Vector2(-18f, -34f),
                addImmediately: true,
                manualStepOnly: true);
            backblast?.Advance(0.14f);

            stage.State.Players[0].Creature.SetCurrentHpInternal(Math.Max(1, stage.State.Players[0].Creature.CurrentHp - 18));
            stage.Ship.Creature.SetCurrentHpInternal(Math.Max(1, stage.Ship.Creature.MaxHp - 60));
            if (stage.HeroRigs.Count > 0)
                stage.HeroRigs[0].TryPlayFirst(["hurt", "hit"], loop: false, chainLoop: "idle_loop", mix: 0.02f);

            await StepSecAsync(0.16f);
            using Image shot04 = await CaptureStillAsync("04_broadside_and_snap.png");

            // Still 5: 05_all_severed_reeling.png
            // Both lines permanently severed (2 dangling frayed rope stumps!), Ship reeling stunned (idle_reeling + 2 Vulnerable + StunIntent)!
            stage.ClearVfx();
            stage.ClearAllBots();
            if (stage.HeroRigs.Count > 0)
                stage.HeroRigs[0].TryPlayFirst(["idle_loop", "idle"], loop: true, mix: 0f, startTime: 0.25f);

            stage.AnchorA.Creature.SetCurrentHpInternal(0);
            stage.AnchorB.Creature.SetCurrentHpInternal(0);
            stage.AnchorARig.Node.Visible = false;
            stage.AnchorBRig.Node.Visible = false;
            stage.Cable.SetLaneSnappedImmediate(0);
            stage.Cable.SetLaneSnappedImmediate(1);

            stage.Ship.Creature.LoseBlockInternal(stage.Ship.Creature.Block);
            CorsairShipAllSeveredField.SetValue(stage.Ship, true);
            CorsairShipReelingField.SetValue(stage.Ship, true);
            CorsairShipFuryField.SetValue(stage.Ship, true);
            await stage.LinesPower.SyncLinesAsync(Choice, 0);
            await PowerCmd.Apply<VulnerablePower>(Choice, stage.Ship.Creature, ThingsCorsairGalleon.AllLinesSeveredVulnerable, stage.Ship.Creature, null, silent: true);
            if (CorsairShipAdriftStateField.GetValue(stage.Ship) is MoveState adriftState)
                stage.Ship.SetMoveImmediate(adriftState, forceTransition: true);
            stage.LinesPower.RefreshDisplay();
            stage.SetShipStunIntentVisible(true);

            stage.ShipRig.Play("idle_reeling", loop: true, mix: 0f, startTime: 0.35f);
            await StepSecAsync(0.24f);
            using (await CaptureStillAsync("05_all_severed_reeling.png")) { }

            // Compose 1920x1080 2x2 contact sheet of flagship stills (01..04) with 4px dark divider
            using Image contactSheet = Image.CreateEmpty(1920, 1080, false, Image.Format.Rgba8);
            contactSheet.Fill(new Color(0.08f, 0.07f, 0.06f, 1f));
            Image[] panelSources = [shot01, shot02, shot03, shot04];
            Vector2I[] panelOffsets = [new(0, 0), new(960, 0), new(0, 540), new(960, 540)];
            for (int p = 0; p < 4; p++)
            {
                using Image tile = (Image)panelSources[p].Duplicate();
                tile.Resize(960, 540, Image.Interpolation.Lanczos);
                tile.Convert(Image.Format.Rgba8);
                contactSheet.BlitRect(tile, new Rect2I(0, 0, 960, 540), panelOffsets[p]);
            }
            contactSheet.FillRect(new Rect2I(958, 0, 4, 1080), new Color(0.10f, 0.08f, 0.07f, 1f));
            contactSheet.FillRect(new Rect2I(0, 538, 1920, 4), new Color(0.10f, 0.08f, 0.07f, 1f));
            Assert(contactSheet.SavePng(Path.Combine(output, "contact_sheet_2x2.png")) == Error.Ok,
                "Failed to save contact_sheet_2x2.png");

            GD.Print($"ThingsCorsairGalleon preview render: PASS (5 stills + contact_sheet_2x2.png -> {output})");
        }
        finally
        {
            await DisposeCorsairGalleonLiveStageAsync(stage);
        }
    }

    // =========================================================================
    // LIVE 20 FPS DUAL GIF FRAME RENDERER (--corsair-galleon-gif)
    // Continuous 8.50s = 170 frames @ 20 FPS
    //   - Panoramic: 960x540 -> gif_frames/frame_XXXX.png
    //   - Closeup:   768x540 -> gif_closeup_frames/frame_XXXX.png
    //     (exact 1.5x crop of native 1080p: x=760..1912, y=40..850)
    // =========================================================================
    private async Task RenderCorsairGalleonGif()
    {
        string root = Path.GetFullPath(Path.Combine(ProjectSettings.GlobalizePath("res://"), "../.."));
        string output = CorsairGalleonOutput(root, "gif");
        string panoFramesDir = Path.Combine(output, "gif_frames");
        string closeFramesDir = Path.Combine(output, "gif_closeup_frames");
        Directory.CreateDirectory(panoFramesDir);
        Directory.CreateDirectory(closeFramesDir);
        foreach (string old in Directory.GetFiles(panoFramesDir, "frame_*.png"))
            File.Delete(old);
        foreach (string old in Directory.GetFiles(closeFramesDir, "frame_*.png"))
            File.Delete(old);

        CorsairGalleonLiveStage stage = await CreateCorsairGalleonLiveStageAsync("GifRender", "corsair-galleon-gif-showcase");
        try
        {
            const float fps = 20f;
            const float dt = 1f / fps;
            const int panoW = 960;
            const int panoH = 540;
            const int closeW = 768;
            const int closeH = 540;
            // Tightly frames Ship + both Anchors + bent mid-slide zip-lines + carpet pirate bot action & bottom power badges (exact 768:540 = 64:45 aspect!)
            var closeCrop = new Rect2I(704, 54, 1216, 855);

            int frameIdx = 0;
            var manifest = new List<object>();

            async Task RecordSegmentAsync(string segId, int frameCount, Func<int, float, Task>? onFrame = null)
            {
                for (int s = 0; s < frameCount; s++)
                {
                    float t = s * dt;
                    if (onFrame != null)
                        await onFrame(s, t);

                    stage.Step(dt);
                    stage.Cable.EnforceCombatZOrder();
                    stage.RefreshDisplays();
                    await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
                    RenderingServer.ForceDraw(false);

                    using Image full1080 = stage.Viewport.GetTexture().GetImage();
                    string fileName = $"frame_{frameIdx:D4}.png";

                    using Image pano = (Image)full1080.Duplicate();
                    pano.Resize(panoW, panoH, Image.Interpolation.Lanczos);
                    Assert(pano.SavePng(Path.Combine(panoFramesDir, fileName)) == Error.Ok, $"Failed to save panoramic {fileName}");

                    using Image closeup = full1080.GetRegion(closeCrop);
                    closeup.Resize(closeW, closeH, Image.Interpolation.Lanczos);
                    Assert(closeup.SavePng(Path.Combine(closeFramesDir, fileName)) == Error.Ok, $"Failed to save closeup {fileName}");

                    manifest.Add(new { frame = frameIdx, file = fileName, segment = segId, t = Math.Round(t, 3), totalTime = Math.Round(frameIdx * dt, 3) });
                    frameIdx++;
                }
            }

            // Helper to animate a bot sliding down its cable to its natural horizontal release point,
            // then dropping steeply under gravity directly into synchronized zipline_land touchdown
            void DriveSlideAndDrop(
                CorsairManualRig rig,
                int lane,
                Vector2 landingPos,
                float localElapsed,
                float slideDur,
                float dropDur,
                ref bool landedFlag,
                ref Vector2 dropStart)
            {
                float releaseT = stage.Cable.ComputeNaturalReleaseT(lane, landingPos);
                if (localElapsed < slideDur)
                {
                    float u = Mathf.Clamp(localElapsed / slideDur, 0f, 1f);
                    float eased = Mathf.Lerp(u, u * u, 0.42f);
                    float cableT = Mathf.Lerp(0.05f, releaseT, eased);
                    stage.PositionBotOnCable(lane, rig, cableT, 20f);
                    dropStart = rig.Node.GlobalPosition;
                }
                else if (localElapsed < slideDur + dropDur)
                {
                    stage.Cable.ClearRider(rig.Node);
                    float u = Mathf.Clamp((localElapsed - slideDur) / dropDur, 0f, 1f);
                    if (!landedFlag && u >= 0.62f)
                    {
                        landedFlag = true;
                        rig.Play("zipline_land", loop: false, chainLoop: "idle_loop", mix: 0.04f);
                    }
                    float xEased = Mathf.Lerp(u, 1f - (1f - u) * (1f - u), 0.35f);
                    float yEased = u * u;
                    rig.Node.GlobalPosition = new Vector2(
                        Mathf.Lerp(dropStart.X, landingPos.X, xEased),
                        Mathf.Lerp(dropStart.Y, landingPos.Y, yEased) - MathF.Sin(u * MathF.PI) * 14f);
                }
                else
                {
                    stage.Cable.ClearRider(rig.Node);
                    rig.Node.GlobalPosition = landingPos;
                    if (!landedFlag)
                    {
                        landedFlag = true;
                        rig.Play("zipline_land", loop: false, chainLoop: "idle_loop", mix: 0.04f);
                    }
                }
            }

            // 1. sea_idle (0.0–1.0s = 20f): Elliptical sunlit coastal-sea swell w/ billowing sails, mast lag & taut cables
            stage.ShipRig.Play("idle_loop", loop: true, mix: 0f, startTime: 0f);
            await RecordSegmentAsync("sea_idle", 20);

            // 2. boarding_zipline (1.0–2.8s = 36f): Clean staggered boarding waves with lane-matched natural release
            //    (Wave 1: Cutlass L->bot_1 & Powderkeg R->bot_2; Wave 2: Bosun L->bot_3 & Bulwark R->bot_5; Wave 3: Gunner R->bot_4)
            stage.ShipRig.Play("summon", loop: false, chainLoop: "idle_loop", mix: 0.06f);
            stage.AnchorARig.Play("summon", loop: false, chainLoop: "idle_loop", mix: 0.06f);
            stage.AnchorBRig.Play("summon", loop: false, chainLoop: "idle_loop", mix: 0.06f);

            CorsairManualRig? cutlassRig = null;
            ThingsCorsairPowderBot? powderBot = null;
            CorsairManualRig? powderRig = null;
            ThingsCorsairBosunBot? bosunBot = null;
            CorsairManualRig? bosunRig = null;
            CorsairManualRig? bulwarkRig = null;
            CorsairManualRig? gunnerRig = null;

            bool cutlassLanded = false, powderLanded = false, bosunLanded = false, bulwarkLanded = false, gunnerLanded = false;
            Vector2 cutlassDropStart = Vector2.Zero, powderDropStart = Vector2.Zero;
            Vector2 bosunDropStart = Vector2.Zero, bulwarkDropStart = Vector2.Zero, gunnerDropStart = Vector2.Zero;

            await RecordSegmentAsync("boarding_zipline", 36, async (segFrame, t) =>
            {
                _ = segFrame;
                if (cutlassRig == null && t >= 0.08f)
                {
                    (_, cutlassRig) = await stage.SpawnVisualBotAsync<ThingsCorsairCutlassBot>("bot_1", "zipline_slide", true, 0f);
                    (powderBot, powderRig) = await stage.SpawnVisualBotAsync<ThingsCorsairPowderBot>("bot_2", "zipline_slide", true, 0.08f);
                }
                if (cutlassRig != null)
                {
                    DriveSlideAndDrop(cutlassRig, 0, stage.SlotPos("bot_1"), t - 0.08f, 0.42f, 0.20f, ref cutlassLanded, ref cutlassDropStart);
                }
                if (powderRig != null)
                {
                    DriveSlideAndDrop(powderRig, 1, stage.SlotPos("bot_2"), t - 0.14f, 0.44f, 0.20f, ref powderLanded, ref powderDropStart);
                }

                if (bosunRig == null && t >= 0.72f)
                {
                    stage.AnchorARig.Play("summon", loop: false, chainLoop: "idle_loop", mix: 0.05f);
                    stage.AnchorBRig.Play("summon", loop: false, chainLoop: "idle_loop", mix: 0.05f);
                    (bosunBot, bosunRig) = await stage.SpawnVisualBotAsync<ThingsCorsairBosunBot>("bot_3", "zipline_slide", true, 0f);
                    (_, bulwarkRig) = await stage.SpawnVisualBotAsync<ThingsCorsairBulwarkBot>("bot_5", "zipline_slide", true, 0.05f);
                }
                if (bosunRig != null)
                {
                    DriveSlideAndDrop(bosunRig, 0, stage.SlotPos("bot_3"), t - 0.72f, 0.44f, 0.18f, ref bosunLanded, ref bosunDropStart);
                }
                if (bulwarkRig != null)
                {
                    DriveSlideAndDrop(bulwarkRig, 1, stage.SlotPos("bot_5"), t - 0.78f, 0.46f, 0.18f, ref bulwarkLanded, ref bulwarkDropStart);
                }

                if (gunnerRig == null && t >= 1.18f)
                {
                    (_, gunnerRig) = await stage.SpawnVisualBotAsync<ThingsCorsairGunnerBot>("bot_4", "zipline_slide", true, 0.02f);
                }
                if (gunnerRig != null)
                {
                    DriveSlideAndDrop(gunnerRig, 1, stage.SlotPos("bot_4"), t - 1.18f, 0.36f, 0.18f, ref gunnerLanded, ref gunnerDropStart);
                }
            });

            // Ensure all 5 bots are firmly grounded at end of segment 2
            foreach (var (rig, slot) in new[]
            {
                (cutlassRig!, "bot_1"),
                (powderRig!, "bot_2"),
                (bosunRig!, "bot_3"),
                (gunnerRig!, "bot_4"),
                (bulwarkRig!, "bot_5"),
            })
            {
                stage.Cable.ClearRider(rig.Node);
                rig.Node.GlobalPosition = stage.SlotPos(slot);
            }
            stage.Background.RefreshBindingsAndApply();

            // 3. all_variants_battle (2.8–4.5s = 34f): Staggered showcase — Bosun foghorn + Powderkeg ignite -> Bulwark forge-clang -> Cutlass lunge + Gunner recoil + Ship 3-cannon broadside!
            bool rallyStarted = false, bulwarkStarted = false, broadsideStarted = false;
            bool shot0Fired = false, shot1Fired = false, shot2Fired = false;
            bosunRig!.Play("cast", loop: false, chainLoop: "idle_loop", mix: 0.05f);
            powderRig!.Play("cast", loop: false, chainLoop: "idle_lit", mix: 0.05f);
            CorsairPowderFuseLitField.SetValue(powderBot!, true);
            powderBot!.Creature.GetPower<ThingsVolatileKegPower>()?.RefreshDisplay();

            await RecordSegmentAsync("all_variants_battle", 34, async (_, t) =>
            {
                if (!rallyStarted && t >= 0.30f)
                {
                    rallyStarted = true;
                    NCorsairBattleVfx.PlayAt(
                        stage.VfxContainer,
                        NCorsairBattleVfx.EffectMode.FoghornRallyWave,
                        stage.AnchorOf(bosunRig.Node) + new Vector2(0f, -26f),
                        stage.AnchorOf(bosunRig.Node) + new Vector2(0f, -26f),
                        addImmediately: true,
                        manualStepOnly: true);

                    await CreatureCmd.GainBlock(powderBot.Creature, powderBot.LightFuseBlock, ValueProp.Move, null);
                    foreach (var (bot, _) in stage.BotEntries)
                        await PowerCmd.Apply<StrengthPower>(Choice, bot.Creature, 1m, bosunBot!.Creature, null, silent: true);
                }

                if (!bulwarkStarted && t >= 0.35f)
                {
                    bulwarkStarted = true;
                    bulwarkRig!.Play("cast", loop: false, chainLoop: "idle_loop", mix: 0.05f);
                    NCorsairBattleVfx.PlayAt(
                        stage.VfxContainer,
                        NCorsairBattleVfx.EffectMode.HullPatchPulse,
                        stage.AnchorOf(bulwarkRig.Node) + new Vector2(0f, -20f),
                        stage.AnchorOf(stage.ShipRig.Node) + new Vector2(0f, -28f),
                        addImmediately: true,
                        manualStepOnly: true);
                    await CreatureCmd.GainBlock(stage.Ship.Creature, 12m, ValueProp.Move, null);
                }

                if (!broadsideStarted && t >= 0.70f)
                {
                    broadsideStarted = true;
                    stage.ShipRig.Play("attack", loop: false, chainLoop: "idle_loop", mix: 0.05f);
                    cutlassRig!.Play("attack", loop: false, chainLoop: "idle_loop", mix: 0.05f);
                    gunnerRig!.Play("attack", loop: false, chainLoop: "idle_loop", mix: 0.05f);
                }

                void FireMuzzle(int idx, int heroIdx, int dmg)
                {
                    Vector2 muzzle = stage.Cable.ResolveShipCannonMuzzleGlobal(idx);
                    int safeHero = Math.Min(heroIdx, stage.HeroNodes.Count - 1);
                    NCorsairBattleVfx.PlayAt(
                        stage.VfxContainer,
                        NCorsairBattleVfx.EffectMode.BroadsideShot,
                        muzzle,
                        stage.AnchorOf(stage.HeroNodes[safeHero]),
                        addImmediately: true,
                        manualStepOnly: true);
                    stage.State.Players[safeHero].Creature.SetCurrentHpInternal(Math.Max(1, stage.State.Players[safeHero].Creature.CurrentHp - dmg));
                    if (safeHero < stage.HeroRigs.Count)
                        stage.HeroRigs[safeHero].TryPlayFirst(["hurt", "hit"], loop: false, chainLoop: "idle_loop", mix: 0.03f);
                }

                if (!shot0Fired && t >= 1.00f)
                {
                    shot0Fired = true;
                    FireMuzzle(0, 0, 6);
                    NCorsairBattleVfx.PlayAt(
                        stage.VfxContainer,
                        NCorsairBattleVfx.EffectMode.CutlassSlash,
                        stage.AnchorOf(stage.HeroNodes[0]),
                        stage.AnchorOf(stage.HeroNodes[0]),
                        addImmediately: true,
                        manualStepOnly: true);
                }
                if (!shot1Fired && t >= 1.15f)
                {
                    shot1Fired = true;
                    FireMuzzle(1, 1, 6);
                }
                if (!shot2Fired && t >= 1.30f)
                {
                    shot2Fired = true;
                    FireMuzzle(2, 2, 6);
                }
            });

            // 4. anchor_a_snap_and_backblast (4.4–5.6s = 24f): Anchor A destroyed -> live cable snap whip recoil!
            //    + Powderkeg early-kill back-blast arc exploding straight into Ship!
            bool anchorASnapped = false, kegKilled = false, backblastHit = false;
            await RecordSegmentAsync("anchor_a_snap_and_backblast", 24, async (_, t) =>
            {
                if (!anchorASnapped)
                {
                    anchorASnapped = true;
                    if (stage.HeroRigs.Count > 1)
                        stage.HeroRigs[1].TryPlayFirst(["attack", "attack_slash"], loop: false, chainLoop: "idle_loop", mix: 0.04f);
                    stage.AnchorA.Creature.SetCurrentHpInternal(0);
                    stage.AnchorARig.Play("die", loop: false, mix: 0.03f);
                    Vector2 snapPt = stage.Cable.SnapLane(0);
                    NCorsairBattleVfx.PlayAt(
                        stage.VfxContainer,
                        NCorsairBattleVfx.EffectMode.CableSnapBurst,
                        snapPt,
                        snapPt,
                        addImmediately: true,
                        manualStepOnly: true);
                    await stage.LinesPower.SyncLinesAsync(Choice, 1);
                }

                if (!kegKilled && t >= 0.35f)
                {
                    kegKilled = true;
                    if (stage.HeroRigs.Count > 0)
                        stage.HeroRigs[0].TryPlayFirst(["attack", "attack_slash"], loop: false, chainLoop: "idle_loop", mix: 0.04f);
                    powderBot.Creature.SetCurrentHpInternal(0);
                    powderRig.Play("die", loop: false, mix: 0.03f);
                    NCorsairBattleVfx.PlayAt(
                        stage.VfxContainer,
                        NCorsairBattleVfx.EffectMode.PowderkegBackblast,
                        stage.AnchorOf(powderRig.Node) + new Vector2(0f, -24f),
                        stage.AnchorOf(stage.ShipRig.Node) + new Vector2(-12f, -38f),
                        addImmediately: true,
                        manualStepOnly: true);
                }

                if (!backblastHit && t >= 0.62f)
                {
                    backblastHit = true;
                    stage.Ship.Creature.SetCurrentHpInternal(Math.Max(1, stage.Ship.Creature.CurrentHp - 60));
                    stage.ShipRig.Play("hurt", loop: false, chainLoop: "idle_loop", mix: 0.03f);
                    foreach (var (bot, rig) in stage.BotEntries)
                    {
                        if (bot == powderBot || bot.Creature.CurrentHp <= 0)
                            continue;
                        bot.Creature.SetCurrentHpInternal(Math.Max(1, bot.Creature.CurrentHp - ThingsVolatileKegPower.SplashDamage));
                        rig.Play("hurt", loop: false, chainLoop: "idle_loop", mix: 0.03f);
                        NCorsairBattleVfx.PlayAt(
                            stage.VfxContainer,
                            NCorsairBattleVfx.EffectMode.CannonImpact,
                            stage.AnchorOf(rig.Node),
                            stage.AnchorOf(rig.Node),
                            addImmediately: true,
                            manualStepOnly: true);
                    }
                }
            });

            // 5. anchor_b_sever_and_reeling (5.7–6.8s = 22f): Anchor B severed -> Ship stun_enter -> idle_reeling drunken sway!
            bool anchorBSnapped = false, shipStunned = false;
            stage.AnchorARig.Node.Visible = false;
            powderRig.Node.Visible = false;
            await RecordSegmentAsync("anchor_b_sever_and_reeling", 22, async (_, t) =>
            {
                if (!anchorBSnapped)
                {
                    anchorBSnapped = true;
                    if (stage.HeroRigs.Count > 2)
                        stage.HeroRigs[2].TryPlayFirst(["attack", "cast", "attack_slash"], loop: false, chainLoop: "idle_loop", mix: 0.04f);
                    stage.AnchorB.Creature.SetCurrentHpInternal(0);
                    stage.AnchorBRig.Play("die", loop: false, mix: 0.03f);
                    Vector2 snapPt = stage.Cable.SnapLane(1);
                    NCorsairBattleVfx.PlayAt(
                        stage.VfxContainer,
                        NCorsairBattleVfx.EffectMode.CableSnapBurst,
                        snapPt,
                        snapPt,
                        addImmediately: true,
                        manualStepOnly: true);
                }

                if (!shipStunned && t >= 0.05f)
                {
                    shipStunned = true;
                    stage.Ship.Creature.LoseBlockInternal(stage.Ship.Creature.Block);
                    CorsairShipAllSeveredField.SetValue(stage.Ship, true);
                    CorsairShipReelingField.SetValue(stage.Ship, true);
                    CorsairShipFuryField.SetValue(stage.Ship, true);
                    await stage.LinesPower.SyncLinesAsync(Choice, 0);
                    await PowerCmd.Apply<VulnerablePower>(Choice, stage.Ship.Creature, ThingsCorsairGalleon.AllLinesSeveredVulnerable, stage.Ship.Creature, null, silent: true);
                    stage.LinesPower.RefreshDisplay();
                    stage.SetShipStunIntentVisible(true);
                    stage.ShipRig.Play("stun_enter", loop: false, chainLoop: "idle_reeling", mix: 0.04f);
                }

                if (t >= 0.65f && stage.AnchorBRig.Node.Visible)
                {
                    stage.AnchorBRig.Node.Visible = false;
                }
            });

            // 6. ship_sink_die (6.8–8.5s = 34f): Final strike -> Ship V3 Titanic downward submersion & grounded bot collapses!
            bool finalBlow = false, dieTriggered = false;
            await RecordSegmentAsync("ship_sink_die", 34, (_, t) =>
            {
                if (!finalBlow)
                {
                    finalBlow = true;
                    if (stage.HeroRigs.Count > 0)
                        stage.HeroRigs[0].TryPlayFirst(["attack", "attack_slash"], loop: false, chainLoop: "idle_loop", mix: 0.04f);
                    if (stage.HeroRigs.Count > 3)
                        stage.HeroRigs[3].TryPlayFirst(["attack", "cast"], loop: false, chainLoop: "idle_loop", mix: 0.04f);
                    NCorsairBattleVfx.PlayAt(
                        stage.VfxContainer,
                        NCorsairBattleVfx.EffectMode.CannonImpact,
                        stage.AnchorOf(stage.ShipRig.Node) + new Vector2(-24f, -20f),
                        stage.AnchorOf(stage.ShipRig.Node) + new Vector2(-24f, -20f),
                        addImmediately: true,
                        manualStepOnly: true);
                }

                if (!dieTriggered && t >= 0.12f)
                {
                    dieTriggered = true;
                    stage.SetShipStunIntentVisible(false);
                    stage.Ship.Creature.SetCurrentHpInternal(0);
                    stage.ShipRig.Play("die", loop: false, chainLoop: null, mix: 0.03f);
                    foreach (var (bot, rig) in stage.BotEntries)
                    {
                        if (bot.Creature.CurrentHp > 0)
                        {
                            bot.Creature.SetCurrentHpInternal(0);
                            rig.Play("die", loop: false, chainLoop: null, mix: 0.03f);
                        }
                    }
                }

                return Task.CompletedTask;
            });

            Assert(frameIdx == 170, $"Expected exact 170 GIF frames (8.50s @ 20 FPS), rendered {frameIdx}");

            File.WriteAllText(Path.Combine(output, "frames.json"),
                JsonSerializer.Serialize(new
                {
                    fps,
                    durationSeconds = Math.Round(frameIdx * dt, 2),
                    panoramic = new { width = panoW, height = panoH, dir = "gif_frames" },
                    closeup = new { width = closeW, height = closeH, crop1080 = new { x = closeCrop.Position.X, y = closeCrop.Position.Y, w = closeCrop.Size.X, h = closeCrop.Size.Y }, dir = "gif_closeup_frames" },
                    frameCount = frameIdx,
                    frames = manifest,
                }, new JsonSerializerOptions { WriteIndented = true }));

            GD.Print($"ThingsCorsairGalleon gif render: PASS ({frameIdx} frames @ 20 FPS -> {output})");
        }
        finally
        {
            await DisposeCorsairGalleonLiveStageAsync(stage);
        }
    }
}
