// Headless gameplay, revive-purge & Spine timing regression probe for ThingsTetraConstruct
// (Act 3 Weak Encounter: 失败作#C1001 四体 -> 失败作#C1000 六体).
using System.Reflection;
using System.Text.Json;
using Godot;
using HarmonyLib;
using MegaCrit.Sts2.Core.Animation;
using MegaCrit.Sts2.Core.Bindings.MegaSpine;
using MegaCrit.Sts2.Core.Combat;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Commands.Builders;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.Entities.Creatures;
using MegaCrit.Sts2.Core.Entities.Players;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.Hooks;
using MegaCrit.Sts2.Core.Localization;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Models.Acts;
using MegaCrit.Sts2.Core.Models.Cards;
using MegaCrit.Sts2.Core.Models.Characters;
using MegaCrit.Sts2.Core.Models.Powers;
using MegaCrit.Sts2.Core.MonsterMoves.Intents;
using MegaCrit.Sts2.Core.Nodes.Combat;
using MegaCrit.Sts2.Core.Nodes.Rooms;
using MegaCrit.Sts2.Core.Random;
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
    private static string TetraConstructOutput(string root, string subdir)
    {
        var args = OS.GetCmdlineUserArgs();
        int index = Array.IndexOf(args, "--tetra-construct-output");
        return index >= 0 && index + 1 < args.Length
            ? args[index + 1]
            : Path.Combine(root, "build/tetra-construct-actions", subdir);
    }

    private static readonly List<(string kind, string clip, float time)> TetraReleases = [];
    private static readonly List<object> TetraHits = [];
    private static readonly List<float> TetraHitTimes = [];
    private static readonly List<string> TetraHitClips = [];
    private static decimal TetraBlockInput;
    private static int TetraAttackCommands;

    private static void TetraMoment(string kind)
    {
        if (ActionSprites.Length == 0) return;
        using var track = new MegaSprite(ActionSprites[0]).GetAnimationState().GetCurrent(0);
        if (track != null) TetraReleases.Add((kind, track.GetAnimationName(), track.GetTrackTime()));
    }

    private static void RecordTetraPower(PowerModel __instance)
    {
        if (__instance.Owner?.Monster is not ThingsTetraConstruct) return;
        if (__instance is StrengthPower or PlatingPower or ThingsTetraRefoldPower)
            TetraMoment(__instance.GetType().Name);
    }

    private static void RecordTetraBlock(Creature creature, decimal amount)
    {
        if (creature.Monster is not ThingsTetraConstruct) return;
        TetraBlockInput = amount;
        TetraMoment("block");
    }

    private static void RecordTetraHeal(Creature creature, decimal amount)
    {
        if (creature.Monster is not ThingsTetraConstruct) return;
        TetraMoment("heal");
    }

    private static bool TetraCreatureNode(Creature __instance, ref NCreature? __result)
    {
        if (__instance.Monster is not ThingsTetraConstruct) return true;
        __result = ActionRoom?.GetCreatureNode(__instance);
        return false;
    }

    private static bool TetraSingleplayerFallback(ref bool __result)
    {
        __result = true;
        return false;
    }

    private static bool TetraStartDeathAnim(NCreature __instance, ref float __result)
    {
        if (__instance.Entity?.Monster is not ThingsTetraConstruct) return true;
        if (typeof(NCreature).GetField("_stateDisplay", BindingFlags.Instance | BindingFlags.NonPublic)?.GetValue(__instance) != null)
            return true;
        if (typeof(NCreature).GetField("_spineAnimator", BindingFlags.Instance | BindingFlags.NonPublic)?.GetValue(__instance) is CreatureAnimator animator &&
            animator.HasTrigger("Dead"))
        {
            animator.SetTrigger("Dead");
        }
        __result = 0f;
        return false;
    }

    private static bool TetraStartReviveAnim(NCreature __instance)
    {
        if (__instance.Entity?.Monster is not ThingsTetraConstruct) return true;
        if (typeof(NCreature).GetField("_stateDisplay", BindingFlags.Instance | BindingFlags.NonPublic)?.GetValue(__instance) != null)
            return true;
        if (typeof(NCreature).GetField("_spineAnimator", BindingFlags.Instance | BindingFlags.NonPublic)?.GetValue(__instance) is CreatureAnimator animator &&
            animator.HasTrigger("Revive"))
        {
            animator.SetTrigger("Revive");
        }
        return false;
    }

    private static int ExpectedPlatingAmount(CombatState state, Creature owner, int baseAmount)
    {
        if (state.Players.Count <= 1)
            return baseAmount;
        var regen = ModelDb.Power<RegenPower>();
        if (!regen.ShouldScaleInMultiplayer)
            return baseAmount;
        if (typeof(PowerModel).GetMethod("GetScaledAmountForMultiplayer",
                [typeof(ICombatState), typeof(Creature), typeof(decimal), typeof(Creature), typeof(CardModel)]) is { } scaleMethod)
        {
            return Math.Max(baseAmount, (int)Math.Floor((decimal)scaleMethod.Invoke(regen, [state, owner, (decimal)baseAmount, owner, null])!));
        }
        return Math.Max(baseAmount, (int)Math.Floor(baseAmount * state.Players.Count * ProbeRuntimeApi.MultiplayerScaling(state.Encounter, state.RunState.CurrentActIndex)));
    }

    private static void AssertTetraClipCompleted(Node2D sprite, string clip, string expectedIdle, string label)
    {
        using var finished = new MegaSprite(sprite).GetAnimationState().GetCurrent(0);
        Assert(finished == null ||
               finished.GetAnimationName() == expectedIdle ||
               (finished.GetAnimationName() == clip && finished.GetTrackTime() >= finished.GetAnimationEnd() - 0.001f),
            $"{label}: animation '{finished?.GetAnimationName()}' stopped early at {finished?.GetTrackTime():F3}/{finished?.GetAnimationEnd():F3}");
    }

    private static void RecordTetraAttack(AttackCommand __instance)
    {
        if (__instance.Attacker?.Monster is not ThingsTetraConstruct) return;
        TetraAttackCommands++;
        __instance.BeforeDamage(() =>
        {
            if (ActionSprites.Length == 0) return Task.CompletedTask;
            var state = new MegaSprite(ActionSprites[0]).GetAnimationState();
            using var track = state.GetCurrent(0);
            float time = track!.GetTrackTime();
            string clip = track.GetAnimationName();
            TetraHitTimes.Add(time);
            TetraHitClips.Add(clip);
            TetraHits.Add(new { clock = ActionClock, time, clip });
            return Task.CompletedTask;
        });
    }

    private static (CombatState state, ThingsTetraConstruct construct) TetraConstructScenario(int count, int ascension = 0)
    {
        var players = Enumerable.Range(1, count)
            .Select(i => Player.CreateForNewRun<Ironclad>(UnlockState.all, (ulong)i))
            .ToArray();
        var run = RunState.CreateForTest(players, seed: "tetra-construct-actions", ascensionLevel: ascension);
        typeof(RunManager).GetProperty("State", BindingFlags.NonPublic | BindingFlags.Instance)!.SetValue(RunManager.Instance, run);
        typeof(RunManager).GetProperty("AscensionManager")!.SetValue(RunManager.Instance, ProbeRuntimeApi.Ascension(ascension));
        ProbeRuntimeApi.PrepareSelectors(run);
        var room = new CombatRoom(ModelDb.Encounter<ThingsTetraConstructWeak>().ToMutable(), run);
        run.PushRoom(room);
        foreach (var player in players)
        {
            player.ResetCombatState();
            room.CombatState.AddPlayer(player);
            player.PopulateCombatState(player.RunState.Rng.Shuffle, room.CombatState);
            player.Creature.SetMaxHpInternal(10000);
            player.Creature.SetCurrentHpInternal(10000);
        }
        var construct = Add<ThingsTetraConstruct>(room.CombatState, "tetra");
        ActivateSyntheticCombat(room.CombatState);
        return (room.CombatState, construct);
    }

    private async Task VerifyTetraConstructActions()
    {
        string root = Path.GetFullPath(Path.Combine(ProjectSettings.GlobalizePath("res://"), "../.."));
        string output = TetraConstructOutput(root, "actions");
        Directory.CreateDirectory(output);
        LocManager.Initialize();
        SaveManager.Instance.InitPrefsDataForTest();
        var status = GDExtensionManager.LoadExtension(Path.Combine(root, "addons/spine/spine_godot_extension.gdextension"));
        Assert(status is GDExtensionManager.LoadStatus.Ok or GDExtensionManager.LoadStatus.AlreadyLoaded, "Spine unavailable");

        // 1. Encounter contract, isolation from vanilla Glory pool, Power HUD icon, and Journey Corridor background.
        var encounter = ModelDb.Encounter<ThingsTetraConstructWeak>();
        Assert(encounter.IsWeak && encounter.RoomType == RoomType.Monster,
            "ThingsTetraConstructWeak must be a Weak Monster encounter");
        Assert(encounter.AllPossibleMonsters.Count() == 1 && encounter.AllPossibleMonsters.Single() is ThingsTetraConstruct,
            "ThingsTetraConstructWeak.AllPossibleMonsters must contain only ThingsTetraConstruct");
        Assert(!ModelDb.Act<Glory>().AllEncounters.Any(e => e is ThingsTetraConstructWeak),
            "ThingsTetraConstructWeak must remain standalone and NOT pollute vanilla Glory encounter pool");

        var refoldPowerModel = ModelDb.Power<ThingsTetraRefoldPower>();
        Assert(ResourceLoader.Exists(refoldPowerModel.PackedIconPath) && refoldPowerModel.Icon != null,
            $"ThingsTetraRefoldPower HUD icon missing: {refoldPowerModel.PackedIconPath}");
        Assert(ResourceLoader.Exists(refoldPowerModel.ResolvedBigIconPath),
            $"ThingsTetraRefoldPower big icon missing: {refoldPowerModel.ResolvedBigIconPath}");

        const string bgPath = "res://scenes/backgrounds/things_tetra_construct_weak/things_tetra_construct_weak_background.tscn";
        Assert(ResourceLoader.Exists(bgPath), $"ThingsTetraConstructWeak background missing: {bgPath}");
        {
            var packedBg = GD.Load<PackedScene>(bgPath);
            Assert(packedBg != null, $"Failed to load PackedScene {bgPath}");
            var bgInstance = packedBg!.Instantiate();
            Assert(bgInstance is NJourneyCorridorBackground,
                $"things_tetra_construct_weak_background.tscn root must be NJourneyCorridorBackground, got {bgInstance?.GetType().Name}");
            bgInstance!.QueueFree();
        }

        foreach (string layerPath in new[]
        {
            "res://scenes/backgrounds/things_tetra_construct_weak/layers/things_tetra_construct_weak_bg_00_a.tscn",
            "res://scenes/backgrounds/things_tetra_construct_weak/layers/things_tetra_construct_weak_bg_00_b.tscn",
            "res://scenes/backgrounds/things_tetra_construct_weak/layers/things_tetra_construct_weak_bg_00_c.tscn",
            "res://scenes/backgrounds/things_tetra_construct_weak/layers/things_tetra_construct_weak_fg_a.tscn",
        })
        {
            Assert(ResourceLoader.Exists(layerPath), $"ThingsTetraConstructWeak background layer missing: {layerPath}");
            var packedLayer = GD.Load<PackedScene>(layerPath);
            Assert(packedLayer != null, $"Failed to load layer PackedScene {layerPath}");
            var layerInstance = packedLayer!.Instantiate();
            Assert(layerInstance != null, $"Failed to instantiate layer {layerPath}");
            layerInstance!.QueueFree();
        }
        await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);

        {
            var bgAssets = new BackgroundAssets("things_tetra_construct_weak", new Rng(1u));
            Assert(bgAssets.BackgroundScenePath == bgPath &&
                   bgAssets.BgLayers.Count > 0 &&
                   !string.IsNullOrWhiteSpace(bgAssets.FgLayer),
                $"BackgroundAssets('things_tetra_construct_weak') did not resolve expected layers: bg={bgAssets.BgLayers.Count}, fg={bgAssets.FgLayer}");
        }

        var room = new CaveGodProbeRoom();
        AddChild(room);
        ActionRoom = room;
        var nodes = (List<NCreature>)typeof(NCombatRoom).GetField("_creatureNodes", BindingFlags.Instance | BindingFlags.NonPublic)!.GetValue(room)!;
        var harmony = new Harmony("ThingsTetraConstruct.ActionProbe");
        harmony.Patch(AccessTools.PropertyGetter(typeof(NCombatRoom), nameof(NCombatRoom.Instance)),
            prefix: new HarmonyMethod(typeof(CaveGodProbeNode), nameof(ActionRoomGetter)));
        if (AccessTools.PropertyGetter(typeof(RunManager), nameof(RunManager.IsSingleplayerOrFakeMultiplayer)) is { } singleplayerGetter)
        {
            harmony.Patch(singleplayerGetter,
                prefix: new HarmonyMethod(typeof(CaveGodProbeNode), nameof(TetraSingleplayerFallback)));
        }
        harmony.Patch(AccessTools.Method(typeof(Cmd), nameof(Cmd.Wait), [typeof(float), typeof(CancellationToken), typeof(bool)]),
            prefix: new HarmonyMethod(typeof(CaveGodProbeNode), nameof(ActionWait)));
        harmony.Patch(AccessTools.Method(typeof(Cmd), nameof(Cmd.CustomScaledWait)),
            prefix: new HarmonyMethod(typeof(CaveGodProbeNode), nameof(ActionScaledWait)));
        harmony.Patch(AccessTools.Method(typeof(AttackCommand), nameof(AttackCommand.Execute)),
            prefix: new HarmonyMethod(typeof(CaveGodProbeNode), nameof(RecordTetraAttack)));
        harmony.Patch(AccessTools.Method(CombatManager.Instance.StateTracker.GetType(), "NotifyCombatStateChanged"),
            prefix: new HarmonyMethod(typeof(CaveGodProbeNode), nameof(SkipGreedyUiNotification)));
        harmony.Patch(AccessTools.Method(typeof(Creature), nameof(Creature.GetCreatureNode)),
            prefix: new HarmonyMethod(typeof(CaveGodProbeNode), nameof(TetraCreatureNode)));
        harmony.Patch(AccessTools.Method(typeof(NCreature), nameof(NCreature.UpdateIntent)),
            prefix: new HarmonyMethod(typeof(CaveGodProbeNode), nameof(SkipGreedyIntent)));
        if (AccessTools.Method(typeof(NCreature), nameof(NCreature.RefreshIntents)) is { } refreshIntents)
        {
            harmony.Patch(refreshIntents, prefix: new HarmonyMethod(typeof(CaveGodProbeNode), nameof(SkipGreedyIntent)));
        }
        harmony.Patch(AccessTools.Method(typeof(NCreature), nameof(NCreature.StartDeathAnim), [typeof(bool)]),
            prefix: new HarmonyMethod(typeof(CaveGodProbeNode), nameof(TetraStartDeathAnim)));
        harmony.Patch(AccessTools.Method(typeof(NCreature), nameof(NCreature.StartReviveAnim)),
            prefix: new HarmonyMethod(typeof(CaveGodProbeNode), nameof(TetraStartReviveAnim)));
        if (AccessTools.Method(typeof(NCreature), "OnPowerFlashed") is { } onPowerFlashed)
        {
            harmony.Patch(onPowerFlashed, prefix: new HarmonyMethod(typeof(CaveGodProbeNode), nameof(SkipGreedyUiNotification)));
        }
        if (AccessTools.Method(typeof(NCombatRoom), "UpdateCreatureNavigation") is { } updateNav)
        {
            harmony.Patch(updateNav, prefix: new HarmonyMethod(typeof(CaveGodProbeNode), nameof(SkipGreedyUiNotification)));
        }
        harmony.Patch(AccessTools.Method(typeof(PowerModel), nameof(PowerModel.ApplyInternal)),
            prefix: new HarmonyMethod(typeof(CaveGodProbeNode), nameof(RecordTetraPower)));
        harmony.Patch(AccessTools.Method(typeof(PowerModel), nameof(PowerModel.SetAmount)),
            prefix: new HarmonyMethod(typeof(CaveGodProbeNode), nameof(RecordTetraPower)));
        harmony.Patch(AccessTools.Method(typeof(CreatureCmd), nameof(CreatureCmd.GainBlock),
            [typeof(Creature), typeof(decimal), typeof(ValueProp), typeof(CardPlay), typeof(bool)]),
            prefix: new HarmonyMethod(typeof(CaveGodProbeNode), nameof(RecordTetraBlock)));
        harmony.Patch(AccessTools.Method(typeof(CreatureCmd), nameof(CreatureCmd.Heal),
            [typeof(Creature), typeof(decimal), typeof(bool)]),
            prefix: new HarmonyMethod(typeof(CaveGodProbeNode), nameof(RecordTetraHeal)));

        var results = new List<object>();
        try
        {
            foreach (int count in new[] { 1, 2, 4 })
            foreach (var mode in new[] { FastModeType.Normal, FastModeType.Fast, FastModeType.Instant })
            {
                var (state, construct) = TetraConstructScenario(count, ascension: 0);

                // 2. Scene, Spine skeleton clips, and CreatureAnimator trigger contract.
                bool hasVanillaCreatureCs = Godot.FileAccess.FileExists("res://src/Core/Nodes/Combat/NCreature.cs");
                var node = hasVanillaCreatureCs
                    ? GD.Load<PackedScene>("res://scenes/combat/creature.tscn").Instantiate<NCreature>()
                    : new NCreature();
                typeof(NCreature).GetProperty(nameof(NCreature.Entity))!.SetValue(node, construct.Creature);
                var visuals = GD.Load<PackedScene>("res://scenes/creature_visuals/tetra_construct.tscn").Instantiate<NCreatureVisuals>();
                typeof(NCreature).GetProperty(nameof(NCreature.Visuals))!.SetValue(node, visuals);
                ActionRoom = null;
                nodes.Add(node);
                CreatureAnimator animator;
                Node2D sprite;
                if (hasVanillaCreatureCs)
                {
                    room.AddChild(node);
                    for (int i = 0; i < 3; i++) await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
                    animator = (CreatureAnimator)typeof(NCreature).GetField("_spineAnimator", BindingFlags.Instance | BindingFlags.NonPublic)!.GetValue(node)!;
                    sprite = visuals.GetNode<Node2D>("Visuals");
                    sprite.Call("set_update_mode", ClassDB.ClassGetIntegerConstant("SpineConstant", "UpdateMode_Manual"));
                }
                else
                {
                    room.AddChild(visuals);
                    animator = construct.GenerateAnimator(visuals.SpineBody!);
                    visuals.SetUpSkin(construct);
                    typeof(NCreature).GetField("_spineAnimator", BindingFlags.Instance | BindingFlags.NonPublic)!.SetValue(node, animator);
                    sprite = visuals.GetNode<Node2D>("Visuals");
                    sprite.Call("set_update_mode", ClassDB.ClassGetIntegerConstant("SpineConstant", "UpdateMode_Manual"));
                    for (int i = 0; i < 3; i++) await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
                }
                ActionRoom = room;
                ActionSprites = [sprite];

                var skelData = sprite.Get("skeleton_data_res").AsGodotObject();
                Assert(skelData != null, "tetra_construct SpineSprite missing skeleton_data_res");
                foreach (string animName in new[]
                {
                    "idle_loop", "attack", "cast", "power_up", "hurt", "summon",
                    "knockout", "knocked_out_loop", "revive",
                    "idle_loop_hexa", "attack_hexa", "cast_hexa", "hurt_hexa", "die",
                })
                {
                    using Variant foundAnim = skelData!.Call("find_animation", animName);
                    Assert(foundAnim.AsGodotObject() != null,
                        $"tetra_construct Spine skeleton missing animation '{animName}'");
                }

                foreach (string trigger in new[] { "Idle", "Attack", "Cast", "PowerUp", "Hit", "Dead", "Summon", "Knockout", "Refold" })
                    Assert(animator.HasTrigger(trigger), $"ThingsTetraConstruct animator missing trigger '{trigger}'");
                Assert(!animator.HasTrigger("Revive"),
                    "ThingsTetraConstruct animator must omit 'Revive' trigger (using 'Refold' like vanilla TestSubject) so Heal does not restart folding animation");

                SaveManager.Instance.PrefsSave.FastMode = mode;

                await construct.BeforeCombatStart();
                Assert(construct.Creature.HasPower<ThingsTetraRefoldPower>(),
                    "BeforeCombatStart must apply ThingsTetraRefoldPower to Tetra");
                int expectedArtifact = ThingsTetraConstruct.InitialArtifact + count - 1;
                Assert(construct.Creature.GetPowerAmount<ArtifactPower>() == expectedArtifact,
                    $"Phase 1 Tetra ({count}P) must start with {expectedArtifact} Artifact, got {construct.Creature.GetPowerAmount<ArtifactPower>()}");
                Assert(!construct.IsHexaForm && !construct.ShouldDisappearFromDoom,
                    "Phase 1 Tetra must start with IsHexaForm=false and ShouldDisappearFromDoom=false");
                Assert(construct.Title.GetFormattedText() == "Failed Subject #C1001: Tetra",
                    $"Phase 1 Title mismatch: {construct.Title.GetFormattedText()}");

                int expectedP1Hp = (int)Creature.ScaleHpForMultiplayer(74, state.Encounter, count, state.RunState.CurrentActIndex);
                Assert(construct.Creature.MaxHp == expectedP1Hp && construct.Creature.CurrentHp == expectedP1Hp,
                    $"Phase 1 HP ({count}P): expected {expectedP1Hp}, got {construct.Creature.CurrentHp}/{construct.Creature.MaxHp}");

                Player p1 = state.Players[0];

                // 3a. Phase 1 Move 1: TETRA_STRIKE_MOVE (attack @ 0.54s, 22 dmg, +3 Strength, 0 Dazed).
                {
                    animator.SetTrigger("Idle");
                    AdvanceAction(.3);
                    ActionClock = 0;
                    TetraHits.Clear(); TetraHitTimes.Clear(); TetraHitClips.Clear(); TetraAttackCommands = 0;
                    TetraReleases.Clear();
                    var hpBefore = state.PlayerCreatures.Select(c => c.CurrentHp).ToArray();
                    var dazedBefore = state.Players.Select(p => p.PlayerCombatState!.DrawPile.Cards.Count(c => c is Dazed)).ToArray();

                    await (Task)typeof(ThingsTetraConstruct).GetMethod("TetraStrikeMove", BindingFlags.Instance | BindingFlags.NonPublic)!
                        .Invoke(construct, [state.PlayerCreatures.ToArray()])!;

                    Assert(TetraAttackCommands == 1, $"TetraStrikeMove/{mode}: expected 1 attack command, got {TetraAttackCommands}");
                    Assert(TetraHitTimes.Count == 1 && TetraHitClips[0] == "attack" && Math.Abs(TetraHitTimes[0] - ThingsTetraConstruct.TetraStrikeContact) < 0.025,
                        $"TetraStrikeMove/{mode}: hit at {TetraHitClips.FirstOrDefault()}@{TetraHitTimes.FirstOrDefault():F3}; expected attack@{ThingsTetraConstruct.TetraStrikeContact:F3}");
                    for (int i = 0; i < hpBefore.Length; i++)
                        Assert(hpBefore[i] - state.PlayerCreatures.ElementAt(i).CurrentHp == 22,
                            $"TetraStrikeMove/{count}P: expected 22 dmg");
                    Assert(construct.Creature.GetPowerAmount<StrengthPower>() == 3,
                        $"TetraStrikeMove/{count}P: expected +3 Strength, got {construct.Creature.GetPowerAmount<StrengthPower>()}");
                    for (int i = 0; i < state.Players.Count; i++)
                        Assert(state.Players[i].PlayerCombatState!.DrawPile.Cards.Count(c => c is Dazed) == dazedBefore[i],
                            $"TetraStrikeMove/{count}P: Phase 1 must add 0 Dazed");
                    AssertClipCompleted(sprite, "attack", $"TetraStrikeMove/{mode}");
                    results.Add(new { count, mode = mode.ToString(), move = "TetraStrikeMove", hits = TetraHits.ToArray() });
                }

                // 3b. Phase 1 Move 2: TETRA_FORTIFY_MOVE (cast @ 0.58s, scaled 10 Block, +3 calibrated Plating, 0 Dazed).
                {
                    animator.SetTrigger("Idle");
                    AdvanceAction(.3);
                    ActionClock = 0;
                    TetraReleases.Clear();
                    TetraBlockInput = 0;
                    var dazedBefore = state.Players.Select(p => p.PlayerCombatState!.DrawPile.Cards.Count(c => c is Dazed)).ToArray();

                    await (Task)typeof(ThingsTetraConstruct).GetMethod("TetraFortifyMove", BindingFlags.Instance | BindingFlags.NonPublic)!
                        .Invoke(construct, [state.PlayerCreatures.ToArray()])!;

                    var blockRelease = TetraReleases.First(r => r.kind == "block");
                    Assert(blockRelease.clip == "cast" && Math.Abs(blockRelease.time - ThingsTetraConstruct.TetraFortifyRelease) < 0.025,
                        $"TetraFortifyMove/{mode}: block release at {blockRelease.clip}@{blockRelease.time:F3}; expected cast@{ThingsTetraConstruct.TetraFortifyRelease:F3}");
                    decimal factor = count <= 2 ? count : count * ProbeRuntimeApi.MultiplayerScaling(state.Encounter, state.RunState.CurrentActIndex);
                    Assert(TetraBlockInput == 10 && construct.Creature.Block == (int)(10 * factor),
                        $"TetraFortifyMove/{count}P: expected block input 10 -> {(int)(10 * factor)}, got {TetraBlockInput} -> {construct.Creature.Block}");
                    int expectedTetraPlating = ExpectedPlatingAmount(state, construct.Creature, 3);
                    Assert(construct.Creature.GetPowerAmount<PlatingPower>() == expectedTetraPlating,
                        $"TetraFortifyMove/{count}P: expected +{expectedTetraPlating} Plating, got {construct.Creature.GetPowerAmount<PlatingPower>()}");
                    for (int i = 0; i < state.Players.Count; i++)
                        Assert(state.Players[i].PlayerCombatState!.DrawPile.Cards.Count(c => c is Dazed) == dazedBefore[i],
                            $"TetraFortifyMove/{count}P: Phase 1 must add 0 Dazed");
                    AssertClipCompleted(sprite, "cast", $"TetraFortifyMove/{mode}");
                    results.Add(new { count, mode = mode.ToString(), move = "TetraFortifyMove", release = new { blockRelease.clip, blockRelease.time }, block = construct.Creature.Block });
                }

                // 3c. First Defeat (Option A): strip starting Artifact so diverse test debuffs can land alongside buffs + Block, kill Tetra ->
                //     collapse in place, combat does NOT end, NOT removed, NOT hittable, ALL other powers & Block cleared, REFOLD_MOVE queued!
                {
                    await PowerCmd.Remove<ArtifactPower>(construct.Creature);
                    await PowerCmd.Apply<PoisonPower>(Choice, construct.Creature, 8m, p1.Creature, null, silent: true);
                    await PowerCmd.Apply<VulnerablePower>(Choice, construct.Creature, 3m, p1.Creature, null, silent: true);
                    await PowerCmd.Apply<WeakPower>(Choice, construct.Creature, 2m, p1.Creature, null, silent: true);
                    await PowerCmd.Apply<DoomPower>(Choice, construct.Creature, 40m, p1.Creature, null, silent: true);
                    await PowerCmd.Apply<FlexPotionPower>(Choice, construct.Creature, 3m, construct.Creature, null, silent: true);
                    Assert(construct.Creature.Block > 0 && construct.Creature.Powers.Count >= 7,
                        "First-defeat purge test setup missing buffs/debuffs/Block");

                    await CreatureCmd.Damage(Choice, construct.Creature, 100000m,
                        ValueProp.Unpowered | ValueProp.Unblockable, p1.Creature);

                    Assert(construct.Creature.IsDead, "Tetra should reach 0 HP (collapsed) on first lethal hit");
                    Assert(Hook.ShouldStopCombatFromEnding(state), "First defeat must stop combat from ending");
                    Assert(state.Enemies.Contains(construct.Creature), "Collapsed Tetra must remain in combat state");
                    Assert(!Hook.ShouldAllowHitting(state, construct.Creature), "Collapsed Tetra must not be hittable while reviving");

                    var refoldPower = construct.Creature.GetPower<ThingsTetraRefoldPower>();
                    Assert(refoldPower != null && refoldPower.IsReviving && !refoldPower.ShouldOwnerDeathTriggerFatal(),
                        "Collapsed Tetra must retain ThingsTetraRefoldPower with IsReviving=true and non-fatal death");
                    Assert(construct.Creature.Powers.Count == 1 && ReferenceEquals(construct.Creature.Powers[0], refoldPower),
                        $"First defeat must purge ALL buffs/debuffs except ThingsTetraRefoldPower; remaining: [{string.Join(", ", construct.Creature.Powers.Select(p => p.Id))}]");
                    Assert(construct.Creature.Block == 0,
                        $"First defeat must clear remaining Block, got {construct.Creature.Block}");
                    Assert(construct.NextMove.Id == ThingsTetraConstruct.RefoldMoveId &&
                           construct.NextMove.Intents.Any(i => i is HealIntent) &&
                           construct.NextMove.Intents.Any(i => i is BuffIntent),
                        $"First defeat must immediately queue REFOLD_MOVE with Heal+Buff intent, got {construct.NextMove.Id}");

                    using var koTrack = new MegaSprite(sprite).GetAnimationState().GetCurrent(0);
                    Assert(koTrack != null && koTrack.GetAnimationName() is "knockout" or "knocked_out_loop",
                        $"First defeat must play knockout animation, got {koTrack?.GetAnimationName()}");
                }

                // 3d. REFOLD_MOVE: triggers 'Refold' -> 'revive' clip, snaps @ 1.12s -> IsHexaForm=true,
                //     Title becomes 'Failed Subject #C1000: Hexa', heals to scaled 90 HP, removes ThingsTetraRefoldPower,
                //     purges lingering Tetra powers & grants fresh Hexa Artifact (2 + P - 1).
                {
                    ActionClock = 0;
                    TetraReleases.Clear();

                    await (Task)typeof(ThingsTetraConstruct).GetMethod("RefoldMove", BindingFlags.Instance | BindingFlags.NonPublic)!
                        .Invoke(construct, [state.PlayerCreatures.ToArray()])!;

                    var healRelease = TetraReleases.First(r => r.kind == "heal");
                    Assert(healRelease.clip == "revive" && Math.Abs(healRelease.time - ThingsTetraConstruct.RefoldSnapMoment) < 0.025,
                        $"RefoldMove/{mode}: heal/snap at {healRelease.clip}@{healRelease.time:F3}; expected revive@{ThingsTetraConstruct.RefoldSnapMoment:F3}");
                    Assert(construct.IsHexaForm && construct.ShouldDisappearFromDoom,
                        "RefoldMove must set IsHexaForm=true and ShouldDisappearFromDoom=true");
                    Assert(construct.Title.GetFormattedText() == "Failed Subject #C1000: Hexa",
                        $"Phase 2 Title mismatch: {construct.Title.GetFormattedText()}");
                    Assert(construct.Creature.IsAlive && Hook.ShouldAllowHitting(state, construct.Creature),
                        "Hexa must be alive and hittable after RefoldMove");
                    int expectedP2Hp = (int)Creature.ScaleHpForMultiplayer(90, state.Encounter, count, state.RunState.CurrentActIndex);
                    Assert(construct.Creature.MaxHp == expectedP2Hp && construct.Creature.CurrentHp == expectedP2Hp,
                        $"Phase 2 HP ({count}P): expected {expectedP2Hp}, got {construct.Creature.CurrentHp}/{construct.Creature.MaxHp}");
                    Assert(construct.Creature.Powers.Count == 1 &&
                           construct.Creature.GetPowerAmount<ArtifactPower>() == expectedArtifact &&
                           construct.Creature.Block == 0,
                        $"Hexa ({count}P) must enter Phase 2 with ONLY {expectedArtifact} fresh Artifact and 0 Block, got powers=[{string.Join(", ", construct.Creature.Powers.Select(p => $"{p.Id}:{p.Amount}"))}], block={construct.Creature.Block}");
                    AssertTetraClipCompleted(sprite, "revive", "idle_loop_hexa", $"RefoldMove/{mode}");
                    results.Add(new { count, mode = mode.ToString(), move = "RefoldMove", snap = new { healRelease.clip, healRelease.time }, hp = construct.Creature.MaxHp });
                }

                // 3e. Phase 2 Move 1: HEXA_STRIKE_MOVE (attack_hexa @ 0.56s, 26 dmg, +3 Strength, +2 Dazed into every player's Draw Pile).
                {
                    animator.SetTrigger("Idle");
                    AdvanceAction(.3);
                    ActionClock = 0;
                    TetraHits.Clear(); TetraHitTimes.Clear(); TetraHitClips.Clear(); TetraAttackCommands = 0;
                    var hpBefore = state.PlayerCreatures.Select(c => c.CurrentHp).ToArray();
                    var dazedDrawBefore = state.Players.Select(p => p.PlayerCombatState!.DrawPile.Cards.Count(c => c is Dazed)).ToArray();

                    await (Task)typeof(ThingsTetraConstruct).GetMethod("HexaStrikeMove", BindingFlags.Instance | BindingFlags.NonPublic)!
                        .Invoke(construct, [state.PlayerCreatures.ToArray()])!;

                    Assert(TetraAttackCommands == 1, $"HexaStrikeMove/{mode}: expected 1 attack command");
                    Assert(TetraHitTimes.Count == 1 && TetraHitClips[0] == "attack_hexa" && Math.Abs(TetraHitTimes[0] - ThingsTetraConstruct.HexaStrikeContact) < 0.025,
                        $"HexaStrikeMove/{mode}: hit at {TetraHitClips.FirstOrDefault()}@{TetraHitTimes.FirstOrDefault():F3}; expected attack_hexa@{ThingsTetraConstruct.HexaStrikeContact:F3}");
                    for (int i = 0; i < hpBefore.Length; i++)
                        Assert(hpBefore[i] - state.PlayerCreatures.ElementAt(i).CurrentHp == 26,
                            $"HexaStrikeMove/{count}P: expected 26 dmg");
                    Assert(construct.Creature.GetPowerAmount<StrengthPower>() == 3,
                        $"HexaStrikeMove/{count}P: expected +3 Strength, got {construct.Creature.GetPowerAmount<StrengthPower>()}");
                    for (int i = 0; i < state.Players.Count; i++)
                    {
                        int dazedNow = state.Players[i].PlayerCombatState!.DrawPile.Cards.Count(c => c is Dazed);
                        Assert(dazedNow == dazedDrawBefore[i] + 2,
                            $"HexaStrikeMove/{count}P: player {i} expected +2 Dazed in Draw Pile, got +{dazedNow - dazedDrawBefore[i]}");
                    }
                    AssertTetraClipCompleted(sprite, "attack_hexa", "idle_loop_hexa", $"HexaStrikeMove/{mode}");
                    results.Add(new { count, mode = mode.ToString(), move = "HexaStrikeMove", hits = TetraHits.ToArray() });
                }

                // 3f. Phase 2 Move 2: HEXA_FORTIFY_MOVE (cast_hexa @ 0.62s, scaled 12 Block, +3 calibrated Plating, +2 Dazed into every player's Draw Pile).
                {
                    animator.SetTrigger("Idle");
                    AdvanceAction(.3);
                    ActionClock = 0;
                    TetraReleases.Clear();
                    TetraBlockInput = 0;
                    var dazedDrawBefore = state.Players.Select(p => p.PlayerCombatState!.DrawPile.Cards.Count(c => c is Dazed)).ToArray();

                    await (Task)typeof(ThingsTetraConstruct).GetMethod("HexaFortifyMove", BindingFlags.Instance | BindingFlags.NonPublic)!
                        .Invoke(construct, [state.PlayerCreatures.ToArray()])!;

                    var blockRelease = TetraReleases.First(r => r.kind == "block");
                    Assert(blockRelease.clip == "cast_hexa" && Math.Abs(blockRelease.time - ThingsTetraConstruct.HexaFortifyRelease) < 0.025,
                        $"HexaFortifyMove/{mode}: block release at {blockRelease.clip}@{blockRelease.time:F3}; expected cast_hexa@{ThingsTetraConstruct.HexaFortifyRelease:F3}");
                    decimal factor = count <= 2 ? count : count * ProbeRuntimeApi.MultiplayerScaling(state.Encounter, state.RunState.CurrentActIndex);
                    Assert(TetraBlockInput == 12 && construct.Creature.Block == (int)(12 * factor),
                        $"HexaFortifyMove/{count}P: expected block input 12 -> {(int)(12 * factor)}, got {TetraBlockInput} -> {construct.Creature.Block}");
                    int expectedHexaPlating = ExpectedPlatingAmount(state, construct.Creature, 3);
                    Assert(construct.Creature.GetPowerAmount<PlatingPower>() == expectedHexaPlating,
                        $"HexaFortifyMove/{count}P: expected +{expectedHexaPlating} Plating, got {construct.Creature.GetPowerAmount<PlatingPower>()}");
                    for (int i = 0; i < state.Players.Count; i++)
                    {
                        int dazedNow = state.Players[i].PlayerCombatState!.DrawPile.Cards.Count(c => c is Dazed);
                        Assert(dazedNow == dazedDrawBefore[i] + 2,
                            $"HexaFortifyMove/{count}P: player {i} expected +2 Dazed in Draw Pile, got +{dazedNow - dazedDrawBefore[i]}");
                    }
                    AssertTetraClipCompleted(sprite, "cast_hexa", "idle_loop_hexa", $"HexaFortifyMove/{mode}");
                    results.Add(new { count, mode = mode.ToString(), move = "HexaFortifyMove", release = new { blockRelease.clip, blockRelease.time }, block = construct.Creature.Block });
                }

                // 3g. Second Defeat (final): enters 'die' clip, combat CAN end, creature IS removed.
                {
                    Assert(!Hook.ShouldStopCombatFromEnding(state),
                        "Hexa form must NOT stop combat from ending");
                    Assert(Hook.ShouldCreatureBeRemovedFromCombatAfterDeath(state, construct.Creature),
                        "Hexa form must be removed from combat after death");

                    animator.SetTrigger("Dead");
                    AdvanceAction(.4);
                    using (var deadTrack = new MegaSprite(sprite).GetAnimationState().GetCurrent(0))
                        Assert(deadTrack != null && deadTrack.GetAnimationName() == "die",
                            $"Hexa Dead trigger did not enter die clip ({count}P/{mode}), got {deadTrack?.GetAnimationName()}");

                    nodes.Clear();
                    ActionRoom = null;
                    if (hasVanillaCreatureCs)
                    {
                        node.QueueFree();
                    }
                    else
                    {
                        node.Free();
                        visuals.QueueFree();
                    }
                    ActionSprites = [];
                    await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);

                    await CreatureCmd.Damage(Choice, construct.Creature, 100000m,
                        ValueProp.Unpowered | ValueProp.Unblockable, p1.Creature);
                    Assert(construct.Creature.IsDead && !state.Enemies.Contains(construct.Creature),
                        $"Killing Hexa must truly remove it from combat ({count}P/{mode})");
                }

                DeactivateSyntheticCombat();
            }

            // 4. Deterministic State Machine Cycle + Ascension 9 Scaling + Thorns Self-Kill Edge Case.
            {
                var (state, construct) = TetraConstructScenario(count: 1, ascension: 9);
                await construct.BeforeCombatStart();

                Assert(construct.FirstFormHp == 80 && construct.SecondFormHp == 98,
                    $"A9 HP mismatch: P1={construct.FirstFormHp}, P2={construct.SecondFormHp}");
                Assert(construct.TetraStrikeDamage == 26 && construct.StrikeStrengthGain == 4 &&
                       construct.TetraFortifyBlock == 12 && construct.TetraFortifyPlating == 4 &&
                       construct.HexaStrikeDamage == 30 && construct.HexaFortifyBlock == 14 &&
                       construct.HexaFortifyPlating == 4,
                    "A9 move stat scaling mismatch");

                // Phase 1 cycle: TETRA_STRIKE -> TETRA_FORTIFY -> TETRA_STRIKE
                var sm = construct.MoveStateMachine!;
                Assert(construct.NextMove.Id == ThingsTetraConstruct.TetraStrikeMoveId, "Turn 1 must be TETRA_STRIKE_MOVE");
                sm.OnMovePerformed(construct.NextMove);
                construct.RollMove(state.PlayerCreatures);
                Assert(construct.NextMove.Id == ThingsTetraConstruct.TetraFortifyMoveId, "Turn 2 must be TETRA_FORTIFY_MOVE");
                sm.OnMovePerformed(construct.NextMove);
                construct.RollMove(state.PlayerCreatures);
                Assert(construct.NextMove.Id == ThingsTetraConstruct.TetraStrikeMoveId, "Turn 3 must loop to TETRA_STRIKE_MOVE");

                // Thorns self-kill mid-TetraStrikeMove: must collapse, purge ALL buffs/debuffs/Block,
                // NOT apply post-death Strength, and queue REFOLD_MOVE -> HEXA_STRIKE -> HEXA_FORTIFY -> HEXA_STRIKE!
                Player p1 = state.Players[0];
                await PowerCmd.Apply<ThornsPower>(Choice, p1.Creature, 250m, p1.Creature, null, silent: true);
                await PowerCmd.Apply<StrengthPower>(Choice, construct.Creature, 4m, construct.Creature, null, silent: true);
                await PowerCmd.Apply<PlatingPower>(Choice, construct.Creature, 6m, construct.Creature, null, silent: true);
                await PowerCmd.Apply<PoisonPower>(Choice, construct.Creature, 5m, p1.Creature, null, silent: true);
                await CreatureCmd.GainBlock(construct.Creature, 12m, ValueProp.Move, null);

                await construct.PerformMove();
                Assert(construct.Creature.IsDead && Hook.ShouldStopCombatFromEnding(state),
                    "Thorns self-kill during Phase 1 attack must trigger non-fatal collapse");
                Assert(construct.Creature.Powers.Count == 1 && construct.Creature.HasPower<ThingsTetraRefoldPower>() && construct.Creature.Block == 0,
                    $"Thorns self-kill must purge all buffs/debuffs & Block and skip post-death Strength; powers=[{string.Join(", ", construct.Creature.Powers.Select(p => p.Id))}], block={construct.Creature.Block}");
                Assert(construct.NextMove.Id == ThingsTetraConstruct.RefoldMoveId,
                    $"Thorns self-kill must queue REFOLD_MOVE, got {construct.NextMove.Id}");

                // Execute RefoldMove via PerformMove and verify Phase 2 cycle + fresh Hexa Artifact!
                await construct.PerformMove();
                Assert(construct.IsHexaForm && construct.Creature.CurrentHp == 98 && construct.Creature.MaxHp == 98 &&
                       construct.Creature.Powers.Count == 1 && construct.Creature.GetPowerAmount<ArtifactPower>() == ThingsTetraConstruct.InitialArtifact,
                    $"A9 RefoldMove failed to enter 98 HP Hexa form with {ThingsTetraConstruct.InitialArtifact} Artifact: IsHexa={construct.IsHexaForm}, HP={construct.Creature.CurrentHp}/{construct.Creature.MaxHp}, Art={construct.Creature.GetPowerAmount<ArtifactPower>()}");

                string[] expectedP2Cycle =
                [
                    ThingsTetraConstruct.HexaStrikeMoveId,
                    ThingsTetraConstruct.HexaFortifyMoveId,
                    ThingsTetraConstruct.HexaStrikeMoveId,
                    ThingsTetraConstruct.HexaFortifyMoveId,
                ];
                for (int step = 0; step < expectedP2Cycle.Length; step++)
                {
                    construct.RollMove(state.PlayerCreatures);
                    Assert(construct.NextMove.Id == expectedP2Cycle[step],
                        $"Phase 2 cycle step {step}: expected {expectedP2Cycle[step]}, got {construct.NextMove.Id}");
                    sm.OnMovePerformed(construct.NextMove);
                }

                DeactivateSyntheticCombat();
            }

            // 4b. Explicit Act 3 (CurrentActIndex = 2, M = 1.2) 4P fresh & stacked PlatingPower calibration check (floor(base * P * 1.2)).
            {
                var (mpState, mpConstruct) = TetraConstructScenario(count: 4, ascension: 0);
                ((RunState)mpState.RunState).CurrentActIndex = 2;
                await mpConstruct.BeforeCombatStart();

                await (Task)typeof(ThingsTetraConstruct).GetMethod("TetraFortifyMove", BindingFlags.Instance | BindingFlags.NonPublic)!
                    .Invoke(mpConstruct, [mpState.PlayerCreatures.ToArray()])!;
                Assert(mpConstruct.Creature.GetPowerAmount<PlatingPower>() == 14,
                    $"Act 3 4P A0 TetraFortifyMove (fresh): expected calibrated Plating 14 (floor(3*4*1.2)), got {mpConstruct.Creature.GetPowerAmount<PlatingPower>()}");

                // Simulate two 4P enemy turn decays (-4 x 2 => 6 residual Plating), then re-cast TetraFortifyMove:
                // must add calibrated +14 (6 -> 20), NOT unscaled +3 (6 -> 9) and NOT 7x +21 (6 -> 27).
                mpConstruct.Creature.GetPower<PlatingPower>()!.SetAmount(6, silent: true);
                await (Task)typeof(ThingsTetraConstruct).GetMethod("TetraFortifyMove", BindingFlags.Instance | BindingFlags.NonPublic)!
                    .Invoke(mpConstruct, [mpState.PlayerCreatures.ToArray()])!;
                Assert(mpConstruct.Creature.GetPowerAmount<PlatingPower>() == 20,
                    $"Act 3 4P A0 TetraFortifyMove (stacked on 6): expected calibrated Plating 20 (6 + 14), got {mpConstruct.Creature.GetPowerAmount<PlatingPower>()}");

                await PowerCmd.Remove<PlatingPower>(mpConstruct.Creature);
                await (Task)typeof(ThingsTetraConstruct).GetMethod("HexaFortifyMove", BindingFlags.Instance | BindingFlags.NonPublic)!
                    .Invoke(mpConstruct, [mpState.PlayerCreatures.ToArray()])!;
                Assert(mpConstruct.Creature.GetPowerAmount<PlatingPower>() == 14,
                    $"Act 3 4P A0 HexaFortifyMove (fresh): expected calibrated Plating 14 (floor(3*4*1.2)), got {mpConstruct.Creature.GetPowerAmount<PlatingPower>()}");

                await (Task)typeof(ThingsTetraConstruct).GetMethod("HexaFortifyMove", BindingFlags.Instance | BindingFlags.NonPublic)!
                    .Invoke(mpConstruct, [mpState.PlayerCreatures.ToArray()])!;
                Assert(mpConstruct.Creature.GetPowerAmount<PlatingPower>() == 28,
                    $"Act 3 4P A0 HexaFortifyMove (stacked on 14): expected calibrated Plating 28 (14 + 14), got {mpConstruct.Creature.GetPowerAmount<PlatingPower>()}");

                DeactivateSyntheticCombat();
            }

            // 5. Verify bilingual titles resolve cleanly for both Phase 1 (Tetra) and Phase 2 (Hexa).
            {
                string prevLang = SaveManager.Instance.SettingsSave.Language ?? "eng";
                foreach (var (lang, expectedTetra, expectedHexa) in new[]
                {
                    ("eng", "Failed Subject #C1001: Tetra", "Failed Subject #C1000: Hexa"),
                    ("zhs", "失败作 #C1001 四体", "失败作 #C1000 六体"),
                })
                {
                    SaveManager.Instance.SettingsSave.Language = lang;
                    LocManager.Instance.SetLanguage(lang);
                    string tetraTitle = new LocString("monsters", "THINGS_TETRA_CONSTRUCT.name").GetFormattedText();
                    string hexaTitle = new LocString("monsters", "THINGS_TETRA_CONSTRUCT.hexaName").GetFormattedText();
                    Assert(tetraTitle == expectedTetra, $"[{lang}] Tetra title mismatch: '{tetraTitle}' != '{expectedTetra}'");
                    Assert(hexaTitle == expectedHexa, $"[{lang}] Hexa title mismatch: '{hexaTitle}' != '{expectedHexa}'");
                }
                SaveManager.Instance.SettingsSave.Language = prevLang;
                LocManager.Instance.SetLanguage(prevLang);
            }
        }
        finally
        {
            harmony.UnpatchAll(harmony.Id);
            ActionRoom = null;
            ActionSprites = [];
            room.QueueFree();
            await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
            GC.Collect();
            GC.WaitForPendingFinalizers();
            await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
        }

        File.WriteAllText(Path.Combine(output, "measurements.json"),
            JsonSerializer.Serialize(results, new JsonSerializerOptions { WriteIndented = true }));
        GD.Print("ThingsTetraConstruct action regression: PASS");
    }

    private async Task RenderTetraConstructPreview()
    {
        string root = Path.GetFullPath(Path.Combine(ProjectSettings.GlobalizePath("res://"), "../.."));
        string output = TetraConstructOutput(root, "preview");
        Directory.CreateDirectory(output);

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

        var (state, construct) = TetraConstructScenario(count: 1, ascension: 0);
        var room = new CaveGodProbeRoom();
        viewport.AddChild(room);
        ActionRoom = room;

        const string bgPath = "res://scenes/backgrounds/things_tetra_construct_weak/things_tetra_construct_weak_background.tscn";
        var bg = GD.Load<PackedScene>(bgPath).Instantiate<NJourneyCorridorBackground>();
        bg.Position = new Vector2(960f, 540f);
        bg.Scale = Vector2.One * (1080f / 1296f);
        var bgLayer = GD.Load<PackedScene>("res://scenes/backgrounds/things_tetra_construct_weak/layers/things_tetra_construct_weak_bg_00_a.tscn").Instantiate<Control>();
        bgLayer.Visible = true;
        bg.GetNode<Control>("Layer_00").AddChild(bgLayer);
        var fgLayer = GD.Load<PackedScene>("res://scenes/backgrounds/things_tetra_construct_weak/layers/things_tetra_construct_weak_fg_a.tscn").Instantiate<Control>();
        fgLayer.Visible = true;
        bg.GetNode<Control>("Foreground").AddChild(fgLayer);
        room.AddChild(bg);
        typeof(NCombatRoom).GetProperty(nameof(NCombatRoom.Background))!.SetValue(room, bg);

        var nodes = (List<NCreature>)typeof(NCombatRoom).GetField("_creatureNodes", BindingFlags.Instance | BindingFlags.NonPublic)!.GetValue(room)!;
        var node = GD.Load<PackedScene>("res://scenes/combat/creature.tscn").Instantiate<NCreature>();
        typeof(NCreature).GetProperty(nameof(NCreature.Entity))!.SetValue(node, construct.Creature);
        var visuals = GD.Load<PackedScene>("res://scenes/creature_visuals/tetra_construct.tscn").Instantiate<NCreatureVisuals>();
        typeof(NCreature).GetProperty(nameof(NCreature.Visuals))!.SetValue(node, visuals);
        node.Position = new Vector2(1140f, 755f);

        var harmony = new Harmony("ThingsTetraConstruct.PreviewRender");
        harmony.Patch(AccessTools.PropertyGetter(typeof(NCombatRoom), nameof(NCombatRoom.Instance)),
            prefix: new HarmonyMethod(typeof(CaveGodProbeNode), nameof(ActionRoomGetter)));
        harmony.Patch(AccessTools.Method(CombatManager.Instance.StateTracker.GetType(), "NotifyCombatStateChanged"),
            prefix: new HarmonyMethod(typeof(CaveGodProbeNode), nameof(SkipGreedyUiNotification)));
        harmony.Patch(AccessTools.Method(typeof(Creature), nameof(Creature.GetCreatureNode)),
            prefix: new HarmonyMethod(typeof(CaveGodProbeNode), nameof(TetraCreatureNode)));
        if (AccessTools.PropertyGetter(typeof(RunManager), nameof(RunManager.IsSingleplayerOrFakeMultiplayer)) is { } spGetter)
            harmony.Patch(spGetter, prefix: new HarmonyMethod(typeof(CaveGodProbeNode), nameof(TetraSingleplayerFallback)));
        if (AccessTools.Method(typeof(NCreature), "OnPowerFlashed") is { } onFlashed)
            harmony.Patch(onFlashed, prefix: new HarmonyMethod(typeof(CaveGodProbeNode), nameof(SkipGreedyUiNotification)));
        harmony.Patch(AccessTools.Method(typeof(NCreature), nameof(NCreature.UpdateIntent)),
            prefix: new HarmonyMethod(typeof(CaveGodProbeNode), nameof(SkipGreedyIntent)));
        if (AccessTools.Method(typeof(NCreature), nameof(NCreature.RefreshIntents)) is { } refreshIntents)
        {
            harmony.Patch(refreshIntents, prefix: new HarmonyMethod(typeof(CaveGodProbeNode), nameof(SkipGreedyIntent)));
        }
        harmony.Patch(AccessTools.Method(typeof(NCreature), nameof(NCreature.StartDeathAnim), [typeof(bool)]),
            prefix: new HarmonyMethod(typeof(CaveGodProbeNode), nameof(TetraStartDeathAnim)));
        harmony.Patch(AccessTools.Method(typeof(NCreature), nameof(NCreature.StartReviveAnim)),
            prefix: new HarmonyMethod(typeof(CaveGodProbeNode), nameof(TetraStartReviveAnim)));
        if (AccessTools.Method(typeof(NCombatRoom), "UpdateCreatureNavigation") is { } updateNav)
            harmony.Patch(updateNav, prefix: new HarmonyMethod(typeof(CaveGodProbeNode), nameof(SkipGreedyUiNotification)));

        try
        {
            ActionRoom = null;
            nodes.Add(node);
            room.AddChild(node);
            for (int i = 0; i < 6; i++) await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
            ActionRoom = room;

            // Force Daylight mood + bind live per-pixel actor corridor lighting & floor shadow!
            bg.SetMood(JourneySkyMood.Daylight);
            bg.RefreshBindingsAndApply();

            var sprite = visuals.GetNode<Node2D>("Visuals");
            sprite.Call("set_update_mode", ClassDB.ClassGetIntegerConstant("SpineConstant", "UpdateMode_Manual"));
            ActionSprites = [sprite];

            var stateDisplay = (NCreatureStateDisplay?)typeof(NCreature)
                .GetField("_stateDisplay", BindingFlags.Instance | BindingFlags.NonPublic)?.GetValue(node);
            var refreshValues = typeof(NCreatureStateDisplay).GetMethod("RefreshValues", BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic);
            var animateInSimple = typeof(NCreatureStateDisplay).GetMethod("AnimateInSimple", BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic);

            await construct.BeforeCombatStart();
            if (stateDisplay != null)
            {
                stateDisplay.Modulate = Colors.White;
                refreshValues?.Invoke(stateDisplay, null);
            }
            for (int i = 0; i < 4; i++) await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);

            var skeleton = sprite.Call("get_skeleton").AsGodotObject()!;
            var animState = sprite.Call("get_animation_state").AsGodotObject()!;
            var setHexaField = typeof(ThingsTetraConstruct).GetField("_isHexaForm", BindingFlags.Instance | BindingFlags.NonPublic)!;

            const float fps = 20f;
            const float dt = 1f / fps;
            int globalFrame = 0;
            var manifest = new List<object>();
            var cropRect = new Rect2I(540, 235, 1120, 630);

            async Task CaptureSegment(string segId, string label, string animName, float playDuration, bool loop, Func<float, Task>? onTime = null)
            {
                animState.Call("clear_tracks");
                skeleton.Call("set_to_setup_pose");
                using Variant entryVar = animState.Call("set_animation", animName, loop, 0);
                var entry = entryVar.AsGodotObject()!;
                entry.Call("set_mix_duration", 0f);
                float clipEnd = entry.Call("get_animation_end").AsSingle();
                float dur = playDuration > 0f ? playDuration : clipEnd;

                int steps = Math.Max(1, (int)Math.Ceiling(dur * fps));
                float prevT = 0f;
                for (int s = 0; s <= steps; s++)
                {
                    float t = Math.Min(s * dt, dur);
                    if (onTime != null)
                        await onTime(t);
                    float stepDt = s == 0 ? 0.0001f : Math.Max(0.0001f, t - prevT);
                    sprite.Call("update_skeleton", stepDt);
                    bg._Process(dt);
                    prevT = t;
                    await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
                    RenderingServer.ForceDraw(false);

                    using var fullImg = viewport.GetTexture().GetImage();
                    using var cropped = fullImg.GetRegion(cropRect);
                    cropped.Resize(800, 450, Image.Interpolation.Lanczos);
                    string fname = $"frame_{globalFrame:D4}.png";
                    cropped.SavePng(Path.Combine(output, fname));
                    manifest.Add(new { frame = globalFrame, file = fname, segment = segId, label, anim = animName, t = Math.Round(t, 3) });
                    globalFrame++;
                }
            }

            // 1. Tetra Idle
            await CaptureSegment("tetra_idle", "失败作#C1001 四体 · 待机 (115 HP)", "idle_loop", 1.20f, loop: true);

            // 2. Tetra Apex Strike (+3 Strength at 0.54s)
            bool didTetraStr = false;
            await CaptureSegment("tetra_attack", "尖棱撞击 · 14 伤害 + 3 力量", "attack", 1.35f, loop: false, async t =>
            {
                if (!didTetraStr && t >= 0.54f)
                {
                    didTetraStr = true;
                    await PowerCmd.Apply<StrengthPower>(Choice, construct.Creature, 3m, construct.Creature, null, silent: true);
                    refreshValues?.Invoke(stateDisplay, null);
                }
            });

            // 3. Tetra Facet Guard (+16 Block + 5 Plating at 0.58s)
            bool didTetraDef = false;
            await CaptureSegment("tetra_cast", "棱面镀甲 · 16 格挡 + 5 覆甲", "cast", 1.30f, loop: false, async t =>
            {
                if (!didTetraDef && t >= 0.58f)
                {
                    didTetraDef = true;
                    await CreatureCmd.GainBlock(construct.Creature, 16m, ValueProp.Move, null);
                    await PowerCmd.Apply<PlatingPower>(Choice, construct.Creature, 5m, construct.Creature, null, silent: true);
                    refreshValues?.Invoke(stateDisplay, null);
                }
            });

            // 4. First Defeat: Collapse & Purge ALL Buffs/Debuffs/Block (leaving only 几何重构)
            bool didCollapse = false;
            await CaptureSegment("tetra_knockout", "首次击败 · 清空增益与护甲并倒地", "knockout", 1.05f, loop: false, async t =>
            {
                if (!didCollapse)
                {
                    didCollapse = true;
                    construct.Creature.LoseBlockInternal(construct.Creature.Block);
                    foreach (var p in construct.Creature.Powers.Where(p => p is not ThingsTetraRefoldPower).ToList())
                        await PowerCmd.Remove(p);
                    construct.Creature.SetCurrentHpInternal(0);
                    refreshValues?.Invoke(stateDisplay, null);
                }
            });

            // 5. Collapsed Core Glow Loop
            await CaptureSegment("tetra_ko_loop", "几何重构就绪 · 倒地蓄能", "knocked_out_loop", 0.65f, loop: true);

            // 6. Signature Solid Geometric Extrusion Refold -> Hexa @ 1.12s!
            bool didRefoldSnap = false;
            await CaptureSegment("refold", "几何重构 · 实心拔伸重铸「失败作#C1000 六体」", "revive", 1.90f, loop: false, async t =>
            {
                if (!didRefoldSnap && t >= 1.12f)
                {
                    didRefoldSnap = true;
                    setHexaField.SetValue(construct, true);
                    construct.Creature.SetMaxHpInternal(140);
                    construct.Creature.SetCurrentHpInternal(140);
                    if (construct.Creature.GetPower<ThingsTetraRefoldPower>() is { } rp)
                        await PowerCmd.Remove(rp);
                    if (stateDisplay != null)
                    {
                        stateDisplay.Modulate = Colors.White;
                        animateInSimple?.Invoke(stateDisplay, null);
                        refreshValues?.Invoke(stateDisplay, null);
                    }
                }
            });

            // 7. Hexa Idle
            await CaptureSegment("hexa_idle", "失败作#C1000 六体 · 待机 (140 HP)", "idle_loop_hexa", 1.20f, loop: true);

            // 8. Hexa Crush (+3 Strength + 2 Dazed into Draw Pile at 0.56s)
            bool didHexaStr = false;
            await CaptureSegment("hexa_attack", "六棱压击 · 17 伤害 + 3 力量 + 2 眩晕入抽牌堆", "attack_hexa", 1.45f, loop: false, async t =>
            {
                if (!didHexaStr && t >= 0.56f)
                {
                    didHexaStr = true;
                    await PowerCmd.Apply<StrengthPower>(Choice, construct.Creature, 3m, construct.Creature, null, silent: true);
                    refreshValues?.Invoke(stateDisplay, null);
                }
            });

            // 9. Hexa Bastion (+20 Block + 7 Plating + 2 Dazed into Draw Pile at 0.62s)
            bool didHexaDef = false;
            await CaptureSegment("hexa_cast", "六面固垒 · 20 格挡 + 7 覆甲 + 2 眩晕入抽牌堆", "cast_hexa", 1.40f, loop: false, async t =>
            {
                if (!didHexaDef && t >= 0.62f)
                {
                    didHexaDef = true;
                    await CreatureCmd.GainBlock(construct.Creature, 20m, ValueProp.Move, null);
                    await PowerCmd.Apply<PlatingPower>(Choice, construct.Creature, 7m, construct.Creature, null, silent: true);
                    refreshValues?.Invoke(stateDisplay, null);
                }
            });

            // 10. Final Shatter
            bool didFinalDie = false;
            await CaptureSegment("hexa_die", "再次击败 · 终局碎裂", "die", 1.30f, loop: false, t =>
            {
                if (!didFinalDie)
                {
                    didFinalDie = true;
                    construct.Creature.LoseBlockInternal(construct.Creature.Block);
                    construct.Creature.SetCurrentHpInternal(0);
                    refreshValues?.Invoke(stateDisplay, null);
                }
                return Task.CompletedTask;
            });

            File.WriteAllText(Path.Combine(output, "frames.json"),
                JsonSerializer.Serialize(manifest, new JsonSerializerOptions { WriteIndented = true }));
            GD.Print($"ThingsTetraConstruct preview render: PASS ({globalFrame} frames -> {output})");
        }
        finally
        {
            harmony.UnpatchAll(harmony.Id);
            nodes.Clear();
            ActionRoom = null;
            ActionSprites = [];
            room.QueueFree();
            viewport.QueueFree();
            DeactivateSyntheticCombat();
            await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
        }
    }
}
