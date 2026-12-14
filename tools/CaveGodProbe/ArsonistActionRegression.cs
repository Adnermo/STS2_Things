// Headless gameplay & Spine timing regression probe for ThingsArsonist (Act 3 Normal Enemy).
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
using MegaCrit.Sts2.Core.Helpers;
using MegaCrit.Sts2.Core.Hooks;
using MegaCrit.Sts2.Core.HoverTips;
using MegaCrit.Sts2.Core.Localization;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Models.Cards;
using MegaCrit.Sts2.Core.Models.Characters;
using MegaCrit.Sts2.Core.Models.Powers;
using MegaCrit.Sts2.Core.Nodes.Combat;
using MegaCrit.Sts2.Core.Nodes.Rooms;
using MegaCrit.Sts2.Core.Random;
using MegaCrit.Sts2.Core.Rooms;
using MegaCrit.Sts2.Core.Runs;
using MegaCrit.Sts2.Core.Saves;
using MegaCrit.Sts2.Core.Settings;
using MegaCrit.Sts2.Core.Unlocks;
using MegaCrit.Sts2.Core.ValueProps;
using STS2_Things.Afflictions;
using STS2_Things.Encounters;
using STS2_Things.Monsters;
using STS2_Things.Powers;
using STS2_Things.Visuals;

public partial class CaveGodProbeNode
{
    private static string ArsonistOutput(string root, string subdir)
    {
        var args = OS.GetCmdlineUserArgs();
        int index = Array.IndexOf(args, "--arsonist-output");
        return index >= 0 && index + 1 < args.Length
            ? args[index + 1]
            : Path.Combine(root, "build/arsonist-actions", subdir);
    }

    private static readonly List<(string kind, string clip, float time)> ArsonistReleases = [];
    private static readonly List<object> ArsonistHits = [];
    private static readonly List<float> ArsonistHitTimes = [];
    private static readonly List<string> ArsonistHitClips = [];
    private static decimal ArsonistBlockInput;
    private static int ArsonistAttackCommands;

    private static void ArsonistMoment(string kind)
    {
        if (ActionSprites.Length == 0) return;
        using var track = new MegaSprite(ActionSprites[0]).GetAnimationState().GetCurrent(0);
        if (track != null) ArsonistReleases.Add((kind, track.GetAnimationName(), track.GetTrackTime()));
    }

    private static void RecordArsonistPower(PowerModel __instance)
    {
        if (__instance is StrengthPower or ThingsArsonistPyroPower or ThingsArsonistEmberPower)
            ArsonistMoment(__instance.GetType().Name);
    }

    private static void RecordArsonistBlock(Creature creature, decimal amount)
    {
        if (creature.Monster is not ThingsArsonist) return;
        ArsonistBlockInput = amount;
        ArsonistMoment("block");
    }

    private static bool ArsonistCreatureNode(Creature __instance, ref NCreature? __result)
    {
        if (__instance.Monster is not ThingsArsonist) return true;
        __result = ActionRoom?.GetCreatureNode(__instance);
        return false;
    }

    private static void RecordArsonistAttack(AttackCommand __instance)
    {
        if (__instance.Attacker?.Monster is not ThingsArsonist) return;
        ArsonistAttackCommands++;
        __instance.BeforeDamage(() =>
        {
            var state = new MegaSprite(ActionSprites[0]).GetAnimationState();
            using var track = state.GetCurrent(0);
            float time = track!.GetTrackTime();
            string clip = track.GetAnimationName();
            ArsonistHitTimes.Add(time);
            ArsonistHitClips.Add(clip);
            ArsonistHits.Add(new { clock = ActionClock, time, clip });
            return Task.CompletedTask;
        });
    }

    private static (CombatState state, ThingsArsonist arsonist) ArsonistScenario(int count, int ascension = 0)
    {
        var players = Enumerable.Range(1, count)
            .Select(i => Player.CreateForNewRun<Ironclad>(UnlockState.all, (ulong)i))
            .ToArray();
        var run = RunState.CreateForTest(players, seed: "arsonist-actions", ascensionLevel: ascension);
        typeof(RunManager).GetProperty("State", BindingFlags.NonPublic | BindingFlags.Instance)!.SetValue(RunManager.Instance, run);
        typeof(RunManager).GetProperty("AscensionManager")!.SetValue(RunManager.Instance, ProbeRuntimeApi.Ascension(ascension));
        ProbeRuntimeApi.PrepareSelectors(run);
        var room = new CombatRoom(ModelDb.Encounter<ThingsArsonistEncounter>().ToMutable(), run);
        run.PushRoom(room);
        foreach (var player in players)
        {
            player.ResetCombatState();
            room.CombatState.AddPlayer(player);
            player.PopulateCombatState(player.RunState.Rng.Shuffle, room.CombatState);
            player.Creature.SetMaxHpInternal(10000);
            player.Creature.SetCurrentHpInternal(10000);
        }
        var arsonist = Add<ThingsArsonist>(room.CombatState, "arsonist");
        ActivateSyntheticCombat(room.CombatState);
        return (room.CombatState, arsonist);
    }

    private static async Task ClearPlayerHandForArsonistTest(Player player)
    {
        foreach (CardModel card in player.PlayerCombatState!.Hand.Cards.ToArray())
        {
            if (card.Affliction is ThingsAflame)
                CardCmd.ClearAffliction(card);
            await CardPileCmd.Add(card, PileType.Discard, skipVisuals: true);
        }
    }

    private async Task VerifyArsonistActions()
    {
        string root = Path.GetFullPath(Path.Combine(ProjectSettings.GlobalizePath("res://"), "../.."));
        string output = ArsonistOutput(root, "actions");
        Directory.CreateDirectory(output);
        MegaCrit.Sts2.Core.Localization.LocManager.Initialize();
        SaveManager.Instance.InitPrefsDataForTest();
        var status = GDExtensionManager.LoadExtension(Path.Combine(root, "addons/spine/spine_godot_extension.gdextension"));
        Assert(status is GDExtensionManager.LoadStatus.Ok or GDExtensionManager.LoadStatus.AlreadyLoaded, "Spine unavailable");

        // 1. Power HUD icons, ThingsAflame overlay, NAflameCardOverlay effect scene,
        //    and ThingsArsonistEncounter custom Journey Corridor background scene & layers all load cleanly.
        foreach (var power in new PowerModel[] { ModelDb.Power<ThingsArsonistPyroPower>(), ModelDb.Power<ThingsArsonistEmberPower>() })
        {
            Assert(ResourceLoader.Exists(power.PackedIconPath) && power.Icon != null,
                $"Arsonist power HUD icon missing: {power.Id} ({power.PackedIconPath})");
            Assert(ResourceLoader.Exists(power.ResolvedBigIconPath),
                $"Arsonist power big icon missing: {power.Id} ({power.ResolvedBigIconPath})");
        }

        // Verify ZHS & ENG Pyromania text: "下回合，使你所有手牌获得着火（3）。" (no old move name / Embers reference)
        foreach (string lang in new[] { "zhs", "eng" })
        {
            LocManager.Instance.SetLanguage(lang);
            string desc = ModelDb.Power<ThingsArsonistPyroPower>().Description.GetFormattedText();
            Assert(!string.IsNullOrWhiteSpace(desc) && !desc.Contains("THINGS_") && !desc.Contains("{"),
                $"ThingsArsonistPyroPower description malformed ({lang}): {desc}");
            if (lang == "zhs")
            {
                Assert(desc.Contains("下回合，使你所有") && desc.Contains("手牌") && desc.Contains("获得") && desc.Contains("着火") && desc.Contains("3"),
                    $"ZHS Pyromania description mismatch: {desc}");
                Assert(!desc.Contains("烧手牌") && !desc.Contains("余烬"),
                    $"ZHS Pyromania description must not mention 烧手牌/余烬: {desc}");
            }
            else
            {
                Assert(desc.Contains("Next turn") && desc.Contains("Hand") && desc.Contains("Aflame") && desc.Contains("3"),
                    $"ENG Pyromania description mismatch: {desc}");
                Assert(!desc.Contains("Ignite Hand") && !desc.Contains("Embers"),
                    $"ENG Pyromania description must not mention Ignite Hand/Embers: {desc}");
            }
        }
        LocManager.Instance.SetLanguage("zhs");

        string aflameOverlayPath = ModelDb.Affliction<ThingsAflame>().OverlayPath;
        Assert(aflameOverlayPath == "res://scenes/cards/overlays/afflictions/things_aflame.tscn" &&
               ResourceLoader.Exists(aflameOverlayPath),
            $"ThingsAflame overlay scene missing: {aflameOverlayPath}");
        {
            var packedOverlay = GD.Load<PackedScene>(aflameOverlayPath);
            Assert(packedOverlay != null, $"Failed to load PackedScene {aflameOverlayPath}");
            var overlayInstance = packedOverlay!.Instantiate();
            Assert(overlayInstance != null, $"Failed to instantiate {aflameOverlayPath}");
            overlayInstance!.Free();
        }

        Assert(ResourceLoader.Exists(NAflameCardOverlay.EffectScenePath),
            $"NAflameCardOverlay effect scene missing: {NAflameCardOverlay.EffectScenePath}");
        {
            var packedEffect = GD.Load<PackedScene>(NAflameCardOverlay.EffectScenePath);
            Assert(packedEffect != null, $"Failed to load PackedScene {NAflameCardOverlay.EffectScenePath}");
            var effectInstance = packedEffect!.Instantiate();
            Assert(effectInstance != null, $"Failed to instantiate {NAflameCardOverlay.EffectScenePath}");
            effectInstance!.Free();
        }

        const string bgPath = "res://scenes/backgrounds/things_arsonist_encounter/things_arsonist_encounter_background.tscn";
        Assert(ResourceLoader.Exists(bgPath), $"ThingsArsonistEncounter background missing: {bgPath}");
        {
            var packedBg = GD.Load<PackedScene>(bgPath);
            Assert(packedBg != null, $"Failed to load PackedScene {bgPath}");
            var bgInstance = packedBg!.Instantiate();
            Assert(bgInstance is NJourneyCorridorBackground,
                $"things_arsonist_encounter_background.tscn root must be NJourneyCorridorBackground, got {bgInstance?.GetType().Name}");
            bgInstance!.Free();
        }

        foreach (string layerPath in new[]
        {
            "res://scenes/backgrounds/things_arsonist_encounter/layers/things_arsonist_encounter_bg_00_a.tscn",
            "res://scenes/backgrounds/things_arsonist_encounter/layers/things_arsonist_encounter_bg_00_b.tscn",
            "res://scenes/backgrounds/things_arsonist_encounter/layers/things_arsonist_encounter_bg_00_c.tscn",
            "res://scenes/backgrounds/things_arsonist_encounter/layers/things_arsonist_encounter_fg_a.tscn",
        })
        {
            Assert(ResourceLoader.Exists(layerPath), $"ThingsArsonistEncounter background layer missing: {layerPath}");
            var packedLayer = GD.Load<PackedScene>(layerPath);
            Assert(packedLayer != null, $"Failed to load layer PackedScene {layerPath}");
            var layerInstance = packedLayer!.Instantiate();
            Assert(layerInstance != null, $"Failed to instantiate layer {layerPath}");
            layerInstance!.Free();
        }

        {
            var bgAssets = new BackgroundAssets("things_arsonist_encounter", new Rng(1u));
            Assert(bgAssets.BackgroundScenePath == bgPath &&
                   bgAssets.BgLayers.Count > 0 &&
                   !string.IsNullOrWhiteSpace(bgAssets.FgLayer),
                $"BackgroundAssets('things_arsonist_encounter') did not resolve expected layers: bg={bgAssets.BgLayers.Count}, fg={bgAssets.FgLayer}");
        }

        var room = new CaveGodProbeRoom();
        AddChild(room);
        ActionRoom = room;
        var nodes = (List<NCreature>)typeof(NCombatRoom).GetField("_creatureNodes", BindingFlags.Instance | BindingFlags.NonPublic)!.GetValue(room)!;
        var harmony = new Harmony("ThingsArsonist.ActionProbe");
        harmony.Patch(AccessTools.PropertyGetter(typeof(NCombatRoom), nameof(NCombatRoom.Instance)),
            prefix: new HarmonyMethod(typeof(CaveGodProbeNode), nameof(ActionRoomGetter)));
        harmony.Patch(AccessTools.Method(typeof(Cmd), nameof(Cmd.Wait), [typeof(float), typeof(CancellationToken), typeof(bool)]),
            prefix: new HarmonyMethod(typeof(CaveGodProbeNode), nameof(ActionWait)));
        harmony.Patch(AccessTools.Method(typeof(Cmd), nameof(Cmd.CustomScaledWait)),
            prefix: new HarmonyMethod(typeof(CaveGodProbeNode), nameof(ActionScaledWait)));
        harmony.Patch(AccessTools.Method(typeof(AttackCommand), nameof(AttackCommand.Execute)),
            prefix: new HarmonyMethod(typeof(CaveGodProbeNode), nameof(RecordArsonistAttack)));
        harmony.Patch(AccessTools.Method(CombatManager.Instance.StateTracker.GetType(), "NotifyCombatStateChanged"),
            prefix: new HarmonyMethod(typeof(CaveGodProbeNode), nameof(SkipGreedyUiNotification)));
        harmony.Patch(AccessTools.Method(typeof(Creature), nameof(Creature.GetCreatureNode)),
            prefix: new HarmonyMethod(typeof(CaveGodProbeNode), nameof(ArsonistCreatureNode)));
        harmony.Patch(AccessTools.Method(typeof(NCreature), nameof(NCreature.UpdateIntent)),
            prefix: new HarmonyMethod(typeof(CaveGodProbeNode), nameof(SkipGreedyIntent)));
        if (AccessTools.Method(typeof(NCombatRoom), "UpdateCreatureNavigation") is { } updateNav)
        {
            harmony.Patch(updateNav, prefix: new HarmonyMethod(typeof(CaveGodProbeNode), nameof(SkipGreedyUiNotification)));
        }
        harmony.Patch(AccessTools.Method(typeof(PowerModel), nameof(PowerModel.ApplyInternal)),
            prefix: new HarmonyMethod(typeof(CaveGodProbeNode), nameof(RecordArsonistPower)));
        harmony.Patch(AccessTools.Method(typeof(PowerModel), nameof(PowerModel.SetAmount)),
            prefix: new HarmonyMethod(typeof(CaveGodProbeNode), nameof(RecordArsonistPower)));
        harmony.Patch(AccessTools.Method(typeof(CreatureCmd), nameof(CreatureCmd.GainBlock),
            [typeof(Creature), typeof(decimal), typeof(ValueProp), typeof(CardPlay), typeof(bool)]),
            prefix: new HarmonyMethod(typeof(CaveGodProbeNode), nameof(RecordArsonistBlock)));

        var results = new List<object>();
        try
        {
            foreach (int count in new[] { 1, 2, 4 })
            foreach (var mode in new[] { FastModeType.Normal, FastModeType.Fast, FastModeType.Instant })
            {
                var (state, arsonist) = ArsonistScenario(count);

                // 2. Scene, MuzzleSocket (SpineBoneNode on nozzle_muzzle), and all 9 animator triggers.
                var node = new NCreature();
                typeof(NCreature).GetProperty(nameof(NCreature.Entity))!.SetValue(node, arsonist.Creature);
                var visuals = GD.Load<PackedScene>("res://scenes/creature_visuals/arsonist.tscn").Instantiate<NCreatureVisuals>();
                typeof(NCreature).GetProperty(nameof(NCreature.Visuals))!.SetValue(node, visuals);
                ActionRoom = null;
                nodes.Add(node);
                room.AddChild(visuals);
                var animator = arsonist.GenerateAnimator(visuals.SpineBody!);
                visuals.SetUpSkin(arsonist);
                typeof(NCreature).GetField("_spineAnimator", BindingFlags.Instance | BindingFlags.NonPublic)!.SetValue(node, animator);
                var sprite = visuals.GetNode<Node2D>("Visuals");
                sprite.Call("set_update_mode", ClassDB.ClassGetIntegerConstant("SpineConstant", "UpdateMode_Manual"));
                for (int i = 0; i < 3; i++) await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
                ActionRoom = room;
                ActionSprites = [sprite];

                var muzzleSocket = visuals.GetNodeOrNull<Node2D>("Visuals/MuzzleSocket");
                Assert(muzzleSocket != null &&
                       muzzleSocket.GetClass() == "SpineBoneNode" &&
                       muzzleSocket.Get("bone_name").AsString() == "nozzle_muzzle",
                    "arsonist.tscn missing Visuals/MuzzleSocket SpineBoneNode bound to nozzle_muzzle");

                foreach (string trigger in new[] { "Idle", "Attack", "Cast", "Hit", "Dead", "PowerUp", "Revive", "Summon", "FlameBurst" })
                    Assert(animator.HasTrigger(trigger), $"ThingsArsonist animator missing trigger '{trigger}'");

                SaveManager.Instance.PrefsSave.FastMode = mode;

                await arsonist.BeforeCombatStart();
                Assert(arsonist.Creature.HasPower<ThingsArsonistPyroPower>(),
                    "BeforeCombatStart must apply ThingsArsonistPyroPower to Arsonist before Turn 1 Ignite Hand");
                {
                    var pyro = arsonist.Creature.GetPower<ThingsArsonistPyroPower>()!;
                    foreach (string lang in new[] { "zhs", "eng" })
                    {
                        LocManager.Instance.SetLanguage(lang);
                        string liveDesc = pyro.HoverTips.OfType<HoverTip>().First().Description;
                        Assert(!string.IsNullOrWhiteSpace(liveDesc) && !liveDesc.Contains("{"),
                            $"Pyromania live HoverTip malformed ({lang}): {liveDesc}");
                        if (lang == "zhs")
                            Assert(liveDesc.Contains("下回合，使你所有") && liveDesc.Contains("着火") && liveDesc.Contains("3"),
                                $"Pyromania live ZHS HoverTip mismatch: {liveDesc}");
                        else
                            Assert(liveDesc.Contains("Next turn") && liveDesc.Contains("Aflame") && liveDesc.Contains("3"),
                                $"Pyromania live ENG HoverTip mismatch: {liveDesc}");
                    }
                    LocManager.Instance.SetLanguage("zhs");
                }

                Player p1 = state.Players[0];

                // 3a. IgniteHandMove: cast @ 0.64s, 15 dmg, applies ThingsArsonistEmberPower (Pending=true, DisplayAmount=3)
                //     to every living player EVEN WITH ArtifactPower (Artifact charges untouched!).
                {
                    await PowerCmd.Apply<ArtifactPower>(Choice, p1.Creature, 2m, p1.Creature, null, silent: true);
                    Assert(p1.Creature.GetPowerAmount<ArtifactPower>() == 2, "Test setup failed to apply ArtifactPower");

                    animator.SetTrigger("Idle");
                    AdvanceAction(.3);
                    ActionClock = 0;
                    ArsonistHits.Clear(); ArsonistHitTimes.Clear(); ArsonistHitClips.Clear(); ArsonistAttackCommands = 0;
                    ArsonistReleases.Clear();
                    var hpBefore = state.PlayerCreatures.Select(c => c.CurrentHp).ToArray();

                    await (Task)typeof(ThingsArsonist).GetMethod("IgniteHandMove", BindingFlags.Instance | BindingFlags.NonPublic)!
                        .Invoke(arsonist, [state.PlayerCreatures.ToArray()])!;

                    Assert(ArsonistAttackCommands == 1, $"IgniteHandMove/{mode}: expected 1 attack command, got {ArsonistAttackCommands}");
                    Assert(ArsonistHitTimes.Count == 1 && ArsonistHitClips[0] == "cast" && Math.Abs(ArsonistHitTimes[0] - ThingsArsonist.IgniteHandRelease) < 0.025,
                        $"IgniteHandMove/{mode}: hit at {ArsonistHitClips.FirstOrDefault()}@{ArsonistHitTimes.FirstOrDefault():F3}; expected cast@{ThingsArsonist.IgniteHandRelease:F3}");
                    for (int i = 0; i < hpBefore.Length; i++)
                        Assert(hpBefore[i] - state.PlayerCreatures.ElementAt(i).CurrentHp == 15,
                            $"IgniteHandMove/{count}P: expected 15 dmg");
                    foreach (Player p in state.Players)
                    {
                        var ember = p.Creature.GetPower<ThingsArsonistEmberPower>();
                        Assert(ember != null && ember.Pending && !ember.Active && ember.DisplayAmount == ThingsArsonist.EmberTickCount,
                            $"IgniteHandMove/{count}P: player {p.NetId} missing pending ThingsArsonistEmberPower(3)");
                    }
                    Assert(p1.Creature.GetPowerAmount<ArtifactPower>() == 2,
                        "ThingsArsonistEmberPower must neither be blocked by nor consume ArtifactPower");
                    Assert(!arsonist.Creature.HasPower<ThingsArsonistPyroPower>(),
                        $"IgniteHandMove/{count}P/{mode}: ThingsArsonistPyroPower must be removed after Ignite Hand executes");
                    AssertClipCompleted(sprite, "cast", $"IgniteHandMove/{mode}");
                    results.Add(new { count, mode = mode.ToString(), move = "IgniteHandMove", hits = ArsonistHits.ToArray() });

                    await PowerCmd.Remove<ArtifactPower>(p1.Creature);
                }

                // 3b. FlameSweepMove: attack @ 0.56s, 20 dmg, adds 2 Burn cards to every player's Discard.
                {
                    animator.SetTrigger("Idle");
                    AdvanceAction(.3);
                    ActionClock = 0;
                    ArsonistHits.Clear(); ArsonistHitTimes.Clear(); ArsonistHitClips.Clear(); ArsonistAttackCommands = 0;
                    var hpBefore = state.PlayerCreatures.Select(c => c.CurrentHp).ToArray();
                    var burnBefore = state.Players.Select(p => p.PlayerCombatState!.DiscardPile.Cards.Count(c => c is Burn)).ToArray();

                    await (Task)typeof(ThingsArsonist).GetMethod("FlameSweepMove", BindingFlags.Instance | BindingFlags.NonPublic)!
                        .Invoke(arsonist, [state.PlayerCreatures.ToArray()])!;

                    Assert(ArsonistAttackCommands == 1, $"FlameSweepMove/{mode}: expected 1 attack command");
                    Assert(ArsonistHitTimes.Count == 1 && ArsonistHitClips[0] == "attack" && Math.Abs(ArsonistHitTimes[0] - ThingsArsonist.FlameSweepContact) < 0.025,
                        $"FlameSweepMove/{mode}: hit at {ArsonistHitClips.FirstOrDefault()}@{ArsonistHitTimes.FirstOrDefault():F3}; expected attack@{ThingsArsonist.FlameSweepContact:F3}");
                    for (int i = 0; i < hpBefore.Length; i++)
                        Assert(hpBefore[i] - state.PlayerCreatures.ElementAt(i).CurrentHp == 20,
                            $"FlameSweepMove/{count}P: expected 20 dmg");
                    for (int i = 0; i < state.Players.Count; i++)
                    {
                        int burnsNow = state.Players[i].PlayerCombatState!.DiscardPile.Cards.Count(c => c is Burn);
                        Assert(burnsNow == burnBefore[i] + 2,
                            $"FlameSweepMove/{count}P: player {i} expected +2 Burns in Discard, got +{burnsNow - burnBefore[i]}");
                    }
                    AssertClipCompleted(sprite, "attack", $"FlameSweepMove/{mode}");
                    Assert(!arsonist.Creature.HasPower<ThingsArsonistPyroPower>(),
                        $"FlameSweepMove/{count}P/{mode}: ThingsArsonistPyroPower must stay absent during Turn 2");
                    results.Add(new { count, mode = mode.ToString(), move = "FlameSweepMove", hits = ArsonistHits.ToArray() });
                }

                // 3c. PressurizeMove: power_up @ 0.66s, scaled 14 Block, +2 Strength, +1 Burn to every player's Discard.
                {
                    animator.SetTrigger("Idle");
                    AdvanceAction(.3);
                    ActionClock = 0;
                    ArsonistReleases.Clear();
                    ArsonistBlockInput = 0;
                    var burnBefore = state.Players.Select(p => p.PlayerCombatState!.DiscardPile.Cards.Count(c => c is Burn)).ToArray();

                    await (Task)typeof(ThingsArsonist).GetMethod("PressurizeMove", BindingFlags.Instance | BindingFlags.NonPublic)!
                        .Invoke(arsonist, [state.PlayerCreatures.ToArray()])!;

                    var blockRelease = ArsonistReleases.First(r => r.kind == "block");
                    Assert(blockRelease.clip == "power_up" && Math.Abs(blockRelease.time - ThingsArsonist.PressurizeRelease) < 0.025,
                        $"PressurizeMove/{mode}: block release at {blockRelease.clip}@{blockRelease.time:F3}; expected power_up@{ThingsArsonist.PressurizeRelease:F3}");
                    var strRelease = ArsonistReleases.First(r => r.kind == nameof(StrengthPower));
                    Assert(strRelease.clip == "power_up" && strRelease.time >= blockRelease.time - 0.005f && strRelease.time <= 1.40f,
                        $"PressurizeMove/{mode}: Strength release at {strRelease.clip}@{strRelease.time:F3}; expected inside power_up after block ({blockRelease.time:F3})");
                    decimal factor = count <= 2 ? count : count * ProbeRuntimeApi.MultiplayerScaling(state.Encounter, state.RunState.CurrentActIndex);
                    Assert(ArsonistBlockInput == 14 && arsonist.Creature.Block == (int)(14 * factor),
                        $"PressurizeMove/{count}P: expected block input 14 -> {(int)(14 * factor)}, got {ArsonistBlockInput} -> {arsonist.Creature.Block}");
                    Assert(arsonist.Creature.GetPowerAmount<StrengthPower>() == 2,
                        $"PressurizeMove/{count}P: expected +2 Strength, got {arsonist.Creature.GetPowerAmount<StrengthPower>()}");
                    for (int i = 0; i < state.Players.Count; i++)
                    {
                        int burnsNow = state.Players[i].PlayerCombatState!.DiscardPile.Cards.Count(c => c is Burn);
                        Assert(burnsNow == burnBefore[i] + 1,
                            $"PressurizeMove/{count}P: player {i} expected +1 Burn in Discard, got +{burnsNow - burnBefore[i]}");
                    }
                    AssertClipCompleted(sprite, "power_up", $"PressurizeMove/{mode}");
                    Assert(!arsonist.Creature.HasPower<ThingsArsonistPyroPower>(),
                        $"PressurizeMove/{count}P/{mode}: ThingsArsonistPyroPower must stay absent during Turn 3");
                    results.Add(new { count, mode = mode.ToString(), move = "PressurizeMove", release = new { blockRelease.clip, blockRelease.time }, block = arsonist.Creature.Block });
                }

                // 3d. FlameBurstMove: 1 native attack command, 2 hits @ [0.46, 0.94], (10+2)*2 = 24 dmg, +2 Burns to Discard.
                {
                    animator.SetTrigger("Idle");
                    AdvanceAction(.3);
                    ActionClock = 0;
                    ArsonistHits.Clear(); ArsonistHitTimes.Clear(); ArsonistHitClips.Clear(); ArsonistAttackCommands = 0;
                    var hpBefore = state.PlayerCreatures.Select(c => c.CurrentHp).ToArray();
                    var burnBefore = state.Players.Select(p => p.PlayerCombatState!.DiscardPile.Cards.Count(c => c is Burn)).ToArray();

                    await (Task)typeof(ThingsArsonist).GetMethod("FlameBurstMove", BindingFlags.Instance | BindingFlags.NonPublic)!
                        .Invoke(arsonist, [state.PlayerCreatures.ToArray()])!;

                    Assert(ArsonistAttackCommands == 1, $"FlameBurstMove/{mode}: multi-hit must remain 1 native attack command, got {ArsonistAttackCommands}");
                    Assert(ArsonistHitTimes.Count == ThingsArsonist.FlameBurstContacts.Length,
                        $"FlameBurstMove/{mode}: expected 2 hits, got {ArsonistHitTimes.Count}");
                    for (int i = 0; i < ThingsArsonist.FlameBurstContacts.Length; i++)
                    {
                        Assert(ArsonistHitClips[i] == "flame_burst" && Math.Abs(ArsonistHitTimes[i] - ThingsArsonist.FlameBurstContacts[i]) < 0.025,
                            $"FlameBurstMove/{mode}: hit {i} at {ArsonistHitClips[i]}@{ArsonistHitTimes[i]:F3}; expected flame_burst@{ThingsArsonist.FlameBurstContacts[i]:F3}");
                    }
                    for (int i = 0; i < hpBefore.Length; i++)
                        Assert(hpBefore[i] - state.PlayerCreatures.ElementAt(i).CurrentHp == 24,
                            $"FlameBurstMove/{count}P: expected (10+2)*2=24 total dmg, got {hpBefore[i] - state.PlayerCreatures.ElementAt(i).CurrentHp}");
                    for (int i = 0; i < state.Players.Count; i++)
                    {
                        int burnsNow = state.Players[i].PlayerCombatState!.DiscardPile.Cards.Count(c => c is Burn);
                        Assert(burnsNow == burnBefore[i] + 2,
                            $"FlameBurstMove/{count}P: player {i} expected +2 Burns in Discard, got +{burnsNow - burnBefore[i]}");
                    }
                    AssertClipCompleted(sprite, "flame_burst", $"FlameBurstMove/{mode}");
                    Assert(arsonist.Creature.HasPower<ThingsArsonistPyroPower>(),
                        $"FlameBurstMove/{count}P/{mode}: Turn 4 Flame Burst must re-apply ThingsArsonistPyroPower before Turn 5 Ignite Hand");
                    results.Add(new { count, mode = mode.ToString(), move = "FlameBurstMove", hits = ArsonistHits.ToArray() });
                }

                // 3e. 3-Tick Burning Hand Contract (Attack, Skill, Power, Burn, Skill + newly drawn non-aflame 6th card).
                {
                    arsonist.Creature.SetCurrentHpInternal(arsonist.Creature.MaxHp);
                    await ClearPlayerHandForArsonistTest(p1);
                    if (!p1.Creature.HasPower<ThingsArsonistEmberPower>())
                    {
                        await PowerCmd.Apply<ThingsArsonistEmberPower>(Choice, p1.Creature, ThingsArsonist.EmberTickCount, arsonist.Creature, null, silent: true);
                    }
                    var ember = p1.Creature.GetPower<ThingsArsonistEmberPower>()!;
                    Assert(ember.Pending && ember.DisplayAmount == 3, "Ember must start pending with 3 ticks before turn start");

                    CardModel cAttack = state.CreateCard<StrikeIronclad>(p1);
                    CardModel cSkill1 = state.CreateCard<DefendIronclad>(p1);
                    CardModel cPower = state.CreateCard<Inflame>(p1);
                    CardModel cBurn = state.CreateCard<Burn>(p1);
                    CardModel cSkill2 = state.CreateCard<DefendIronclad>(p1);
                    CardModel[] opening5 = [cAttack, cSkill1, cPower, cBurn, cSkill2];
                    foreach (CardModel c in opening5)
                        await CardPileCmd.Add(c, PileType.Hand, skipVisuals: true);

                    await Hook.AfterPlayerTurnStart(state, Choice, p1);
                    Assert(!ember.Pending && ember.Active && ember.DisplayAmount == 3,
                        $"AfterPlayerTurnStartLate ({count}P/{mode}): expected Active with DisplayAmount=3, got Pending={ember.Pending}, Active={ember.Active}, Display={ember.DisplayAmount}");
                    foreach (CardModel c in opening5)
                        Assert(c.Affliction is ThingsAflame { Amount: 3 },
                            $"All 5 opening hand cards (including {c.Id}) must receive ThingsAflame(3), got {c.Affliction?.Amount}");

                    // Play card #1 (Skill) -> tick 3 -> 2; card #1 loses ThingsAflame cleanly; other 4 stay in Hand & aflame(2).
                    await CardCmd.AutoPlay(Choice, cSkill1, null, AutoPlayType.Default, skipXCapture: false, skipCardPileVisuals: true);
                    Assert(ember.DisplayAmount == 2 && p1.Creature.HasPower<ThingsArsonistEmberPower>(),
                        $"After card #1 ({count}P/{mode}): expected DisplayAmount=2, got {ember.DisplayAmount}");
                    Assert(cSkill1.Affliction == null && cSkill1.Pile?.Type == PileType.Discard,
                        "Played card #1 must clear ThingsAflame and enter Discard");
                    foreach (CardModel c in new[] { cAttack, cPower, cBurn, cSkill2 })
                        Assert(c.Pile?.Type == PileType.Hand && c.Affliction is ThingsAflame { Amount: 2 },
                            $"After card #1: {c.Id} must remain in Hand with ThingsAflame(2), got {c.Affliction?.Amount}");

                    // Play card #2 (Attack) -> tick 2 -> 1; urgent red label color; other 3 stay in Hand & aflame(1).
                    await CardCmd.AutoPlay(Choice, cAttack, arsonist.Creature, AutoPlayType.Default, skipXCapture: false, skipCardPileVisuals: true);
                    Assert(ember.DisplayAmount == 1 && ember.AmountLabelColor == StsColors.red,
                        $"After card #2 ({count}P/{mode}): expected DisplayAmount=1 & red warning color, got {ember.DisplayAmount}");
                    Assert(cAttack.Affliction == null && cAttack.Pile?.Type == PileType.Discard,
                        "Played card #2 must clear ThingsAflame and enter Discard");
                    foreach (CardModel c in new[] { cPower, cBurn, cSkill2 })
                        Assert(c.Pile?.Type == PileType.Hand && c.Affliction is ThingsAflame { Amount: 1 },
                            $"After card #2: {c.Id} must remain in Hand with ThingsAflame(1), got {c.Affliction?.Amount}");

                    // Add a newly drawn non-aflame 6th card mid-turn, then play card #3 (tick hits 0!).
                    CardModel freshCard = state.CreateCard<DefendIronclad>(p1);
                    await CardPileCmd.Add(freshCard, PileType.Hand, skipVisuals: true);
                    Assert(freshCard.Affliction == null && freshCard.Pile?.Type == PileType.Hand,
                        "Mid-turn drawn card must start non-aflame in Hand");

                    await CardCmd.AutoPlay(Choice, cSkill2, null, AutoPlayType.Default, skipXCapture: false, skipCardPileVisuals: true);
                    Assert(cSkill2.Affliction == null && cSkill2.Pile?.Type == PileType.Discard,
                        "Played card #3 must clear ThingsAflame and enter Discard (not Exhaust)");
                    foreach (CardModel burned in new[] { cPower, cBurn })
                    {
                        Assert(burned.Pile?.Type == PileType.Exhaust && burned.Affliction == null,
                            $"Unplayed aflame card {burned.Id} must be EXHAUSTED with Affliction cleared (Pile={burned.Pile?.Type}, Affliction={burned.Affliction})");
                    }
                    Assert(freshCard.Pile?.Type == PileType.Hand && freshCard.Affliction == null,
                        $"Newly drawn non-aflame card must stay SAFE in Hand (Pile={freshCard.Pile?.Type})");
                    Assert(!p1.Creature.HasPower<ThingsArsonistEmberPower>(),
                        "ThingsArsonistEmberPower must be removed after exhausting remaining aflame cards at 0 ticks");
                }

                // 3f. Cross-Turn Discard-Cycle Persistence (NO forced Retain) + Independent Per-Card Wave Countdown:
                //     - BeforeFlush must NOT set ShouldRetainThisTurn on Aflame cards.
                //     - Flushing to Discard preserves ThingsAflame & exact Amount across turns; power stays alive (non-red label).
                //     - Playing cards while Aflame cards sit in Discard does NOT decrement their Amount.
                //     - QueueIgnition + second turn start does NOT reset old burning cards' Amount while igniting new cards at 3.
                //     - Moving cards back to Hand resumes their exact independent countdown to Exhaust.
                {
                    await ClearPlayerHandForArsonistTest(p1);
                    await PowerCmd.Apply<ThingsArsonistEmberPower>(Choice, p1.Creature, ThingsArsonist.EmberTickCount, arsonist.Creature, null, silent: true);
                    var ember = p1.Creature.GetPower<ThingsArsonistEmberPower>()!;

                    CardModel[] wave1 = Enumerable.Range(0, 5).Select(_ => (CardModel)state.CreateCard<DefendIronclad>(p1)).ToArray();
                    foreach (CardModel c in wave1)
                        await CardPileCmd.Add(c, PileType.Hand, skipVisuals: true);

                    await Hook.AfterPlayerTurnStart(state, Choice, p1);
                    Assert(ember.DisplayAmount == 3 && wave1.All(c => c.Affliction is ThingsAflame { Amount: 3 }),
                        "Cross-turn cycle setup failed to ignite all 5 cards at Amount=3");

                    CardModel nonAflameCard = state.CreateCard<DefendIronclad>(p1);
                    await CardPileCmd.Add(nonAflameCard, PileType.Hand, skipVisuals: true);

                    await CardCmd.AutoPlay(Choice, wave1[0], null, AutoPlayType.Default, skipXCapture: false, skipCardPileVisuals: true);
                    await CardCmd.AutoPlay(Choice, wave1[1], null, AutoPlayType.Default, skipXCapture: false, skipCardPileVisuals: true);
                    Assert(ember.DisplayAmount == 1 && ember.TicksRemaining == 1 && ember.AmountLabelColor == StsColors.red,
                        $"Expected DisplayAmount=1 (red) before turn flush, got {ember.DisplayAmount}");
                    foreach (CardModel burning in wave1.Skip(2))
                        Assert(burning.Affliction is ThingsAflame { Amount: 1 },
                            $"Expected wave1 burning card Amount=1 before flush, got {burning.Affliction?.Amount}");

                    await Hook.BeforeFlush(state, p1);
                    foreach (CardModel burning in wave1.Skip(2))
                    {
                        Assert(!burning.ShouldRetainThisTurn,
                            $"BeforeFlush must NOT grant forced Retain to Aflame card {burning.Id}");
                    }
                    Assert(!nonAflameCard.ShouldRetainThisTurn,
                        "BeforeFlush must NOT grant Retain to non-Aflame card");

                    foreach (CardModel toFlush in p1.PlayerCombatState!.Hand.Cards.Where(c => !c.ShouldRetainThisTurn).ToArray())
                    {
                        await CardPileCmd.Add(toFlush, PileType.Discard, skipVisuals: true);
                    }
                    p1.PlayerCombatState.EndOfTurnCleanup();

                    Assert(nonAflameCard.Pile?.Type == PileType.Discard,
                        "Non-Aflame card should flush to Discard");
                    foreach (CardModel flushed in wave1.Skip(2))
                    {
                        Assert(flushed.Pile?.Type == PileType.Discard && flushed.Affliction is ThingsAflame { Amount: 1 },
                            $"Aflame card must flush to Discard preserving ThingsAflame(1) (Pile={flushed.Pile?.Type}, Amount={flushed.Affliction?.Amount})");
                    }
                    Assert(p1.Creature.HasPower<ThingsArsonistEmberPower>() && ember.Active && !ember.Pending && ember.TicksRemaining == 1,
                        $"ThingsArsonistEmberPower must stay active while Aflame cards wait in Discard (Active={ember.Active}, Ticks={ember.TicksRemaining})");
                    Assert(ember.AmountLabelColor != StsColors.red,
                        "AmountLabelColor must NOT be red when urgent Aflame cards are only in Discard");

                    // Playing a card while burning cards sit in Discard must NOT decrement or exhaust them!
                    CardModel whileInDiscardPlay = state.CreateCard<DefendIronclad>(p1);
                    await CardPileCmd.Add(whileInDiscardPlay, PileType.Hand, skipVisuals: true);
                    await CardCmd.AutoPlay(Choice, whileInDiscardPlay, null, AutoPlayType.Default, skipXCapture: false, skipCardPileVisuals: true);
                    foreach (CardModel waiting in wave1.Skip(2))
                    {
                        Assert(waiting.Pile?.Type == PileType.Discard && waiting.Affliction is ThingsAflame { Amount: 1 },
                            $"Playing a card while Aflame card is in Discard must NOT decrement Amount (Pile={waiting.Pile?.Type}, Amount={waiting.Affliction?.Amount})");
                    }
                    Assert(p1.Creature.HasPower<ThingsArsonistEmberPower>() && ember.Active && ember.TicksRemaining == 1,
                        "Ember power must remain alive with TicksRemaining=1 after play while cards wait in Discard");

                    // Queue Wave 2 while Wave 1 cards still burn -> MUST NOT reset old cards' Amount!
                    ember.QueueIgnition(0);
                    Assert(ember.Pending && ember.Active && ember.TicksRemaining == 1,
                        $"QueueIgnition must keep Active=true and preserve TicksRemaining=1 (Pending={ember.Pending}, Active={ember.Active}, Ticks={ember.TicksRemaining})");
                    foreach (CardModel waiting in wave1.Skip(2))
                        Assert(waiting.Affliction is ThingsAflame { Amount: 1 },
                            $"QueueIgnition must NOT reset existing burning card's Amount (got {waiting.Affliction?.Amount})");

                    // Draw wave1[2] & wave1[3] back into Hand (leaving wave1[4] in Discard) + fresh wave2Card, start next turn.
                    await CardPileCmd.Add(wave1[2], PileType.Hand, skipVisuals: true);
                    await CardPileCmd.Add(wave1[3], PileType.Hand, skipVisuals: true);
                    CardModel wave2Card = state.CreateCard<DefendIronclad>(p1);
                    await CardPileCmd.Add(wave2Card, PileType.Hand, skipVisuals: true);
                    await Hook.AfterPlayerTurnStart(state, Choice, p1);

                    Assert(!ember.Pending && ember.Active && ember.DisplayAmount == 1 && ember.AmountLabelColor == StsColors.red,
                        $"After Wave 2 ignition: expected active min Hand DisplayAmount=1 (red), got {ember.DisplayAmount}");
                    Assert(wave1[2].Affliction is ThingsAflame { Amount: 1 } &&
                           wave1[3].Affliction is ThingsAflame { Amount: 1 } &&
                           wave1[4].Affliction is ThingsAflame { Amount: 1 },
                        "Wave 2 AfterPlayerTurnStart must NOT reset existing Wave 1 cards' Amount");
                    Assert(wave2Card.Affliction is ThingsAflame { Amount: 3 },
                        $"Newly ignited Wave 2 card must start at Amount=3, got {wave2Card.Affliction?.Amount}");

                    // Play wave1[2]: wave1[2] extinguishes to Discard, wave1[3] (1->0) exhausts,
                    // wave2Card (3->2) stays in Hand, wave1[4] (in Discard) stays at Amount=1!
                    await CardCmd.AutoPlay(Choice, wave1[2], null, AutoPlayType.Default, skipXCapture: false, skipCardPileVisuals: true);
                    Assert(wave1[2].Affliction == null && wave1[2].Pile?.Type == PileType.Discard,
                        "Played Wave 1 Aflame card must clear ThingsAflame and enter Discard");
                    Assert(wave1[3].Pile?.Type == PileType.Exhaust && wave1[3].Affliction == null,
                        $"Redrawn Wave 1 card at Amount=1 must exhaust on 1->0 (Pile={wave1[3].Pile?.Type}, Affliction={wave1[3].Affliction})");
                    Assert(wave2Card.Pile?.Type == PileType.Hand && wave2Card.Affliction is ThingsAflame { Amount: 2 },
                        $"Wave 2 card must independently decrement 3->2 (Pile={wave2Card.Pile?.Type}, Amount={wave2Card.Affliction?.Amount})");
                    Assert(wave1[4].Pile?.Type == PileType.Discard && wave1[4].Affliction is ThingsAflame { Amount: 1 },
                        $"Wave 1 card still in Discard must stay untouched at Amount=1 (Pile={wave1[4].Pile?.Type}, Amount={wave1[4].Affliction?.Amount})");
                    Assert(ember.DisplayAmount == 2 && ember.AmountLabelColor != StsColors.red,
                        $"DisplayAmount must reflect min in Hand (2, non-red) while Amount=1 sits in Discard, got {ember.DisplayAmount}");

                    // Move wave1[4] back to Hand -> resumes countdown, label flips red & DisplayAmount=1; playing wave2Card exhausts wave1[4] & cleans up power.
                    await CardPileCmd.Add(wave1[4], PileType.Hand, skipVisuals: true);
                    Assert(ember.DisplayAmount == 1 && ember.AmountLabelColor == StsColors.red,
                        $"Redrawing Amount=1 card to Hand must update DisplayAmount=1 & red color, got {ember.DisplayAmount}");
                    await CardCmd.AutoPlay(Choice, wave2Card, null, AutoPlayType.Default, skipXCapture: false, skipCardPileVisuals: true);
                    Assert(wave2Card.Affliction == null && wave2Card.Pile?.Type == PileType.Discard,
                        "Playing Wave 2 Aflame card must extinguish it into Discard");
                    Assert(wave1[4].Pile?.Type == PileType.Exhaust && wave1[4].Affliction == null,
                        $"Redrawn Wave 1 card must exhaust when played back into Hand (Pile={wave1[4].Pile?.Type}, Affliction={wave1[4].Affliction})");
                    Assert(!p1.Creature.HasPower<ThingsArsonistEmberPower>(),
                        "ThingsArsonistEmberPower must be removed once all Aflame cards in cycle are extinguished or exhausted");
                }

                // 3g. Multi-Play (PlayCount = 2) Contract on tick 1: consumes 1 tick and only exhausts unplayed aflame cards on PlayIndex = 1.
                {
                    await ClearPlayerHandForArsonistTest(p1);
                    await PowerCmd.Apply<ThingsArsonistEmberPower>(Choice, p1.Creature, ThingsArsonist.EmberTickCount, arsonist.Creature, null, silent: true);
                    var ember = p1.Creature.GetPower<ThingsArsonistEmberPower>()!;

                    CardModel mp1 = state.CreateCard<DefendIronclad>(p1);
                    CardModel mp2 = state.CreateCard<DefendIronclad>(p1);
                    CardModel multiCard = state.CreateCard<DefendIronclad>(p1);
                    CardModel unplayedAflame = state.CreateCard<Burn>(p1);
                    foreach (CardModel c in new[] { mp1, mp2, multiCard, unplayedAflame })
                        await CardPileCmd.Add(c, PileType.Hand, skipVisuals: true);

                    await Hook.AfterPlayerTurnStart(state, Choice, p1);
                    await CardCmd.AutoPlay(Choice, mp1, null, AutoPlayType.Default, skipXCapture: false, skipCardPileVisuals: true);
                    await CardCmd.AutoPlay(Choice, mp2, null, AutoPlayType.Default, skipXCapture: false, skipCardPileVisuals: true);
                    Assert(ember.DisplayAmount == 1 && multiCard.Affliction is ThingsAflame { Amount: 1 } && unplayedAflame.Affliction is ThingsAflame { Amount: 1 },
                        "Multi-play test setup failed to reach tick 1");

                    await CardPileCmd.Add(multiCard, PileType.Play, skipVisuals: true);
                    var resources = new ResourceInfo { EnergySpent = 0, EnergyValue = 1, StarsSpent = 0, StarValue = 0 };

                    // Repeat 0 of 2: queues exhaust for final repeat while holding Amount=1 & keeping power active!
                    var play0 = new CardPlay
                    {
                        Card = multiCard, Player = p1, Target = null, ResultPile = PileType.Discard,
                        Resources = resources, IsAutoPlay = false, PlayIndex = 0, PlayCount = 2
                    };
                    await Hook.AfterCardPlayed(state, Choice, play0);
                    Assert(ember.DisplayAmount == 1 && p1.Creature.HasPower<ThingsArsonistEmberPower>(),
                        $"Multi-play repeat 0 must hold DisplayAmount=1 while keeping power active until final repeat, got {ember.DisplayAmount}");
                    Assert(unplayedAflame.Pile?.Type == PileType.Hand && unplayedAflame.Affliction is ThingsAflame { Amount: 1 },
                        "Multi-play repeat 0 must NOT exhaust unplayed aflame cards before final repeat");

                    // Repeat 1 of 2 (final repeat): now clears played card's aflame, exhausts unplayed aflame cards, and removes power!
                    var play1 = new CardPlay
                    {
                        Card = multiCard, Player = p1, Target = null, ResultPile = PileType.Discard,
                        Resources = resources, IsAutoPlay = false, PlayIndex = 1, PlayCount = 2
                    };
                    await Hook.AfterCardPlayed(state, Choice, play1);
                    Assert(multiCard.Affliction == null, "Multi-play final repeat must clear ThingsAflame on played card");
                    Assert(unplayedAflame.Pile?.Type == PileType.Exhaust && unplayedAflame.Affliction == null,
                        $"Multi-play final repeat must exhaust unplayed aflame card (Pile={unplayedAflame.Pile?.Type})");
                    Assert(!p1.Creature.HasPower<ThingsArsonistEmberPower>(),
                        "Multi-play final repeat must remove ThingsArsonistEmberPower");
                }

                // 3h. Full 5-step deterministic state-machine cycle check.
                {
                    var cycleArsonist = (ThingsArsonist)ModelDb.Monster<ThingsArsonist>().ToMutable();
                    state.CreateCreature(cycleArsonist, CombatSide.Enemy, "arsonist-cycle");
                    cycleArsonist.SetUpForCombat();
                    string[] expectedCycle =
                    [
                        "IGNITE_HAND_MOVE",
                        "FLAME_SWEEP_MOVE",
                        "PRESSURIZE_MOVE",
                        "FLAME_BURST_MOVE",
                        "IGNITE_HAND_MOVE",
                    ];
                    var sm = cycleArsonist.MoveStateMachine!;
                    for (int step = 0; step < expectedCycle.Length; step++)
                    {
                        cycleArsonist.RollMove(state.PlayerCreatures);
                        string actual = cycleArsonist.NextMove.Id;
                        Assert(actual == expectedCycle[step],
                            $"Cycle step {step}: expected {expectedCycle[step]}, got {actual}");
                        sm.OnMovePerformed(cycleArsonist.NextMove);
                    }
                }

                // 3i. Death animation trigger + clean synthetic NCombatRoom detach + pending ember removal on death.
                {
                    foreach (Player p in state.Players)
                    {
                        if (!p.Creature.HasPower<ThingsArsonistEmberPower>())
                            await PowerCmd.Apply<ThingsArsonistEmberPower>(Choice, p.Creature, ThingsArsonist.EmberTickCount, arsonist.Creature, null, silent: true);
                    }

                    animator.SetTrigger("Dead");
                    AdvanceAction(.4);
                    using (var deadTrack = new MegaSprite(sprite).GetAnimationState().GetCurrent(0))
                        Assert(deadTrack != null && deadTrack.GetAnimationName() == "die",
                            $"Dead trigger did not enter die clip ({count}P/{mode})");

                    nodes.Clear();
                    ActionRoom = null;
                    node.Free();
                    visuals.QueueFree();
                    ActionSprites = [];
                    await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);

                    await CreatureCmd.Damage(Choice, arsonist.Creature, 100000m,
                        ValueProp.Unpowered | ValueProp.Unblockable, p1.Creature);
                    Assert(arsonist.Creature.IsDead, "Arsonist should be dead after lethal hit");
                    foreach (var pc in state.PlayerCreatures)
                        Assert(!pc.HasPower<ThingsArsonistEmberPower>(),
                            $"Killing ThingsArsonist must remove pending ThingsArsonistEmberPower from all players ({count}P/{mode})");
                }

                DeactivateSyntheticCombat();
            }
        }
        finally
        {
            harmony.UnpatchAll(harmony.Id);
            ActionRoom = null;
            ActionSprites = [];
            room.QueueFree();
            await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
        }

        File.WriteAllText(Path.Combine(output, "measurements.json"),
            JsonSerializer.Serialize(results, new JsonSerializerOptions { WriteIndented = true }));
        GD.Print("ThingsArsonist action regression: PASS");
    }
}
