// Headless gameplay & Spine timing regression probe for ThingsGreedyTome (Act 3 Elite).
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
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Models.CardPools;
using MegaCrit.Sts2.Core.Models.Cards;
using MegaCrit.Sts2.Core.Models.Characters;
using MegaCrit.Sts2.Core.Models.Powers;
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

public partial class CaveGodProbeNode
{
    private static string GreedyTomeOutput(string root, string subdir)
    {
        var args = OS.GetCmdlineUserArgs();
        int index = Array.IndexOf(args, "--greedy-tome-output");
        return index >= 0 && index + 1 < args.Length
            ? args[index + 1]
            : Path.Combine(root, "build/greedy-tome-actions", subdir);
    }

    private static readonly List<(string kind, string clip, float time)> GreedyReleases = [];
    private static readonly List<object> GreedyHits = [];
    private static readonly List<float> GreedyHitTimes = [];
    private static readonly List<string> GreedyHitClips = [];
    private static decimal GreedyBlockInput;
    private static int GreedyAttackCommands;

    private static void GreedyMoment(string kind)
    {
        if (ActionSprites.Length == 0) return;
        using var track = new MegaSprite(ActionSprites[0]).GetAnimationState().GetCurrent(0);
        if (track != null) GreedyReleases.Add((kind, track.GetAnimationName(), track.GetTrackTime()));
    }

    private static void RecordGreedyPower(PowerModel __instance)
    {
        if (__instance is StrengthPower or FrailPower or ThingsGreedyTomePower or ThingsGreedyCountPower)
            GreedyMoment(__instance.GetType().Name);
    }

    private static void RecordGreedyBlock(Creature creature, decimal amount)
    {
        if (creature.Monster is not ThingsGreedyTome) return;
        GreedyBlockInput = amount;
        GreedyMoment("block");
    }

    private static void RecordGreedyRemoveFromCombat(IEnumerable<CardModel> cards)
    {
        if (cards.Any()) GreedyMoment("remove_from_combat");
    }

    private static bool SkipGreedyUiNotification() => false;

    private static bool SkipGreedyIntent(ref Task __result)
    {
        __result = Task.CompletedTask;
        return false;
    }

    private static bool GreedyCreatureNode(Creature __instance, ref NCreature? __result)
    {
        if (__instance.Monster is not ThingsGreedyTome) return true;
        __result = ActionRoom?.GetCreatureNode(__instance);
        return false;
    }

    private static void RecordGreedyAttack(AttackCommand __instance)
    {
        if (__instance.Attacker?.Monster is not ThingsGreedyTome) return;
        GreedyAttackCommands++;
        __instance.BeforeDamage(() =>
        {
            var state = new MegaSprite(ActionSprites[0]).GetAnimationState();
            using var track = state.GetCurrent(0);
            float time = track!.GetTrackTime();
            string clip = track.GetAnimationName();
            GreedyHitTimes.Add(time);
            GreedyHitClips.Add(clip);
            GreedyHits.Add(new { clock = ActionClock, time, clip });
            return Task.CompletedTask;
        });
    }

    private static (CombatState state, ThingsGreedyTome boss) GreedyTomeScenario(int count, int ascension = 0)
    {
        var players = Enumerable.Range(1, count)
            .Select(i => Player.CreateForNewRun<Ironclad>(UnlockState.all, (ulong)i))
            .ToArray();
        var run = RunState.CreateForTest(players, seed: "greedy-tome-actions", ascensionLevel: ascension);
        typeof(RunManager).GetProperty("State", BindingFlags.NonPublic | BindingFlags.Instance)!.SetValue(RunManager.Instance, run);
        typeof(RunManager).GetProperty("AscensionManager")!.SetValue(RunManager.Instance, ProbeRuntimeApi.Ascension(ascension));
        ProbeRuntimeApi.PrepareSelectors(run);
        var room = new CombatRoom(ModelDb.Encounter<ThingsGreedyTomeElite>().ToMutable(), run);
        run.PushRoom(room);
        foreach (var player in players)
        {
            player.ResetCombatState();
            room.CombatState.AddPlayer(player);
            player.PopulateCombatState(player.RunState.Rng.Shuffle, room.CombatState);
            player.Creature.SetMaxHpInternal(10000);
            player.Creature.SetCurrentHpInternal(10000);
        }
        var boss = Add<ThingsGreedyTome>(room.CombatState, "greedy-tome");
        ActivateSyntheticCombat(room.CombatState);
        return (room.CombatState, boss);
    }

    private async Task VerifyGreedyTomeActions()
    {
        string root = Path.GetFullPath(Path.Combine(ProjectSettings.GlobalizePath("res://"), "../.."));
        string output = GreedyTomeOutput(root, "actions");
        Directory.CreateDirectory(output);
        MegaCrit.Sts2.Core.Localization.LocManager.Initialize();
        SaveManager.Instance.InitPrefsDataForTest();
        var status = GDExtensionManager.LoadExtension(Path.Combine(root, "addons/spine/spine_godot_extension.gdextension"));
        Assert(status is GDExtensionManager.LoadStatus.Ok or GDExtensionManager.LoadStatus.AlreadyLoaded, "Spine unavailable");

        // 1. Power HUD icons exist and load.
        foreach (var power in new PowerModel[] { ModelDb.Power<ThingsGreedyTomePower>(), ModelDb.Power<ThingsGreedyCountPower>() })
            Assert(ResourceLoader.Exists(power.PackedIconPath) && power.Icon != null,
                $"Greedy Tome power HUD icon missing: {power.Id} ({power.PackedIconPath})");

        var room = new CaveGodProbeRoom();
        AddChild(room);
        ActionRoom = room;
        var nodes = (List<NCreature>)typeof(NCombatRoom).GetField("_creatureNodes", BindingFlags.Instance | BindingFlags.NonPublic)!.GetValue(room)!;
        var harmony = new Harmony("ThingsGreedyTome.ActionProbe");
        harmony.Patch(AccessTools.PropertyGetter(typeof(NCombatRoom), nameof(NCombatRoom.Instance)),
            prefix: new HarmonyMethod(typeof(CaveGodProbeNode), nameof(ActionRoomGetter)));
        harmony.Patch(AccessTools.Method(typeof(Cmd), nameof(Cmd.Wait), [typeof(float), typeof(CancellationToken), typeof(bool)]),
            prefix: new HarmonyMethod(typeof(CaveGodProbeNode), nameof(ActionWait)));
        harmony.Patch(AccessTools.Method(typeof(Cmd), nameof(Cmd.CustomScaledWait)),
            prefix: new HarmonyMethod(typeof(CaveGodProbeNode), nameof(ActionScaledWait)));
        harmony.Patch(AccessTools.Method(typeof(AttackCommand), nameof(AttackCommand.Execute)),
            prefix: new HarmonyMethod(typeof(CaveGodProbeNode), nameof(RecordGreedyAttack)));
        harmony.Patch(AccessTools.Method(CombatManager.Instance.StateTracker.GetType(), "NotifyCombatStateChanged"),
            prefix: new HarmonyMethod(typeof(CaveGodProbeNode), nameof(SkipGreedyUiNotification)));
        harmony.Patch(AccessTools.Method(typeof(Creature), nameof(Creature.GetCreatureNode)),
            prefix: new HarmonyMethod(typeof(CaveGodProbeNode), nameof(GreedyCreatureNode)));
        harmony.Patch(AccessTools.Method(typeof(NCreature), nameof(NCreature.UpdateIntent)),
            prefix: new HarmonyMethod(typeof(CaveGodProbeNode), nameof(SkipGreedyIntent)));
        if (AccessTools.Method(typeof(NCombatRoom), "UpdateCreatureNavigation") is { } updateNav)
        {
            harmony.Patch(updateNav, prefix: new HarmonyMethod(typeof(CaveGodProbeNode), nameof(SkipGreedyUiNotification)));
        }
        harmony.Patch(AccessTools.Method(typeof(PowerModel), nameof(PowerModel.ApplyInternal)),
            prefix: new HarmonyMethod(typeof(CaveGodProbeNode), nameof(RecordGreedyPower)));
        harmony.Patch(AccessTools.Method(typeof(PowerModel), nameof(PowerModel.SetAmount)),
            prefix: new HarmonyMethod(typeof(CaveGodProbeNode), nameof(RecordGreedyPower)));
        harmony.Patch(AccessTools.Method(typeof(CreatureCmd), nameof(CreatureCmd.GainBlock),
            [typeof(Creature), typeof(decimal), typeof(ValueProp), typeof(CardPlay), typeof(bool)]),
            prefix: new HarmonyMethod(typeof(CaveGodProbeNode), nameof(RecordGreedyBlock)));
        harmony.Patch(AccessTools.Method(typeof(CardPileCmd), nameof(CardPileCmd.RemoveFromCombat),
            [typeof(IEnumerable<CardModel>), typeof(bool)]),
            prefix: new HarmonyMethod(typeof(CaveGodProbeNode), nameof(RecordGreedyRemoveFromCombat)));

        var results = new List<object>();
        try
        {
            foreach (int count in new[] { 1, 2, 4 })
            foreach (var mode in new[] { FastModeType.Normal, FastModeType.Fast, FastModeType.Instant })
            {
                var (state, boss) = GreedyTomeScenario(count);
                int expectedHp = (int)Creature.ScaleHpForMultiplayer(280, state.Encounter, count, state.RunState.CurrentActIndex);
                Assert(boss.Creature.MaxHp == expectedHp,
                    $"Initial MaxHp mismatch ({count}P/A0): got {boss.Creature.MaxHp}, expected {expectedHp}");

                // 2. Scene, MouthSocket (SpineBoneNode on mouth_vfx), and animator triggers.
                var node = GD.Load<PackedScene>("res://scenes/combat/creature.tscn").Instantiate<NCreature>();
                typeof(NCreature).GetProperty(nameof(NCreature.Entity))!.SetValue(node, boss.Creature);
                var visuals = GD.Load<PackedScene>("res://scenes/creature_visuals/greedy_tome.tscn").Instantiate<NCreatureVisuals>();
                typeof(NCreature).GetProperty(nameof(NCreature.Visuals))!.SetValue(node, visuals);
                ActionRoom = null;
                nodes.Add(node);
                room.AddChild(node);
                for (int i = 0; i < 3; i++) await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
                ActionRoom = room;

                var sprite = visuals.GetNode<Node2D>("Visuals");
                sprite.Call("set_update_mode", ClassDB.ClassGetIntegerConstant("SpineConstant", "UpdateMode_Manual"));
                ActionSprites = [sprite];

                var mouthSocket = visuals.GetNodeOrNull<Node2D>("Visuals/MouthSocket");
                Assert(mouthSocket != null &&
                       mouthSocket.GetClass() == "SpineBoneNode" &&
                       mouthSocket.Get("bone_name").AsString() == "mouth_vfx",
                    "greedy_tome.tscn missing Visuals/MouthSocket SpineBoneNode bound to mouth_vfx");

                var animator = (CreatureAnimator)typeof(NCreature).GetField("_spineAnimator", BindingFlags.Instance | BindingFlags.NonPublic)!.GetValue(node)!;
                foreach (string trigger in new[] { "DevourSnap", "Slam", "Flurry", "Hungry", "Attack", "Cast", "Hit", "Dead" })
                    Assert(animator.HasTrigger(trigger), $"ThingsGreedyTome animator missing trigger '{trigger}'");

                SaveManager.Instance.PrefsSave.FastMode = mode;

                // Artifact immunity check: apply ArtifactPower to player 1 BEFORE BeforeCombatStart().
                Player p1 = state.Players[0];
                await PowerCmd.Apply<ArtifactPower>(Choice, p1.Creature, 2m, p1.Creature, null, silent: true);
                Assert(p1.Creature.GetPowerAmount<ArtifactPower>() == 2, "Test setup failed to apply ArtifactPower");

                await boss.BeforeCombatStart();
                Assert(boss.Creature.HasPower<ThingsGreedyTomePower>(), "BeforeCombatStart must apply ThingsGreedyTomePower to boss");
                foreach (Player p in state.Players)
                {
                    var counter = p.Creature.GetPower<ThingsGreedyCountPower>();
                    Assert(counter != null && counter.DisplayAmount == 0 && counter.CardsPlayed == 0 && !counter.IsHungryWarning,
                        $"Player {p.NetId} missing clean ThingsGreedyCountPower after BeforeCombatStart");
                }
                Assert(p1.Creature.GetPowerAmount<ArtifactPower>() == 2,
                    "ThingsGreedyCountPower must neither be blocked by nor consume ArtifactPower");

                // Remove test Artifact before move checks so GreedyIndex Frail applies cleanly to every player.
                await PowerCmd.Remove<ArtifactPower>(p1.Creature);

                // 3a. PageBiteMove: attack @ 0.52s, 26 dmg, +1 random Colorless card to EVERY living player.
                {
                    animator.SetTrigger("Idle");
                    AdvanceAction(.3);
                    ActionClock = 0;
                    GreedyHits.Clear(); GreedyHitTimes.Clear(); GreedyHitClips.Clear(); GreedyAttackCommands = 0;
                    var hpBefore = state.PlayerCreatures.Select(c => c.CurrentHp).ToArray();
                    var handBefore = state.Players.Select(p => p.PlayerCombatState!.Hand.Cards.Count).ToArray();

                    await (Task)typeof(ThingsGreedyTome).GetMethod("PageBiteMove", BindingFlags.Instance | BindingFlags.NonPublic)!
                        .Invoke(boss, [state.PlayerCreatures.ToArray()])!;

                    Assert(GreedyAttackCommands == 1, $"PageBiteMove/{mode}: expected 1 attack command, got {GreedyAttackCommands}");
                    Assert(GreedyHitTimes.Count == 1 && GreedyHitClips[0] == "attack" && Math.Abs(GreedyHitTimes[0] - ThingsGreedyTome.PageBiteContact) < 0.025,
                        $"PageBiteMove/{mode}: hit at {GreedyHitClips.FirstOrDefault()}@{GreedyHitTimes.FirstOrDefault():F3}; expected attack@{ThingsGreedyTome.PageBiteContact:F3}");
                    for (int i = 0; i < hpBefore.Length; i++)
                        Assert(hpBefore[i] - state.PlayerCreatures.ElementAt(i).CurrentHp == 26, $"PageBiteMove/{count}P: expected 26 dmg");
                    for (int i = 0; i < state.Players.Count; i++)
                    {
                        var hand = state.Players[i].PlayerCombatState!.Hand.Cards;
                        Assert(hand.Count == handBefore[i] + 1, $"PageBiteMove/{count}P: player {i} expected +1 hand card");
                        Assert(hand[^1].Pool is ColorlessCardPool, $"PageBiteMove/{count}P: added card {hand[^1].Id} is not Colorless");
                    }
                    AssertClipCompleted(sprite, "attack", $"PageBiteMove/{mode}");
                    results.Add(new { count, mode = mode.ToString(), move = "PageBiteMove", hits = GreedyHits.ToArray() });
                }

                // 3b. SpineSlamMove: slam @ 0.56s, 20 dmg, scaled 20 Block, +1 random Colorless card to EVERY living player.
                {
                    animator.SetTrigger("Idle");
                    AdvanceAction(.3);
                    ActionClock = 0;
                    GreedyHits.Clear(); GreedyHitTimes.Clear(); GreedyHitClips.Clear(); GreedyAttackCommands = 0;
                    GreedyReleases.Clear(); GreedyBlockInput = 0;
                    var hpBefore = state.PlayerCreatures.Select(c => c.CurrentHp).ToArray();
                    var handBefore = state.Players.Select(p => p.PlayerCombatState!.Hand.Cards.Count).ToArray();

                    await (Task)typeof(ThingsGreedyTome).GetMethod("SpineSlamMove", BindingFlags.Instance | BindingFlags.NonPublic)!
                        .Invoke(boss, [state.PlayerCreatures.ToArray()])!;

                    Assert(GreedyAttackCommands == 1, $"SpineSlamMove/{mode}: expected 1 attack command");
                    Assert(GreedyHitTimes.Count == 1 && GreedyHitClips[0] == "slam" && Math.Abs(GreedyHitTimes[0] - ThingsGreedyTome.SpineSlamContact) < 0.025,
                        $"SpineSlamMove/{mode}: hit at {GreedyHitClips.FirstOrDefault()}@{GreedyHitTimes.FirstOrDefault():F3}; expected slam@{ThingsGreedyTome.SpineSlamContact:F3}");
                    for (int i = 0; i < hpBefore.Length; i++)
                        Assert(hpBefore[i] - state.PlayerCreatures.ElementAt(i).CurrentHp == 20, $"SpineSlamMove/{count}P: expected 20 dmg");
                    decimal factor = count <= 2 ? count : count * ProbeRuntimeApi.MultiplayerScaling(state.Encounter, state.RunState.CurrentActIndex);
                    Assert(GreedyBlockInput == 20 && boss.Creature.Block == (int)(20 * factor),
                        $"SpineSlamMove/{count}P: expected block input 20 -> {(int)(20 * factor)}, got input {GreedyBlockInput} -> {boss.Creature.Block}");
                    for (int i = 0; i < state.Players.Count; i++)
                    {
                        var hand = state.Players[i].PlayerCombatState!.Hand.Cards;
                        Assert(hand.Count == handBefore[i] + 1, $"SpineSlamMove/{count}P: player {i} expected +1 hand card");
                        Assert(hand[^1].Pool is ColorlessCardPool, $"SpineSlamMove/{count}P: added card {hand[^1].Id} is not Colorless");
                    }
                    AssertClipCompleted(sprite, "slam", $"SpineSlamMove/{mode}");
                    results.Add(new { count, mode = mode.ToString(), move = "SpineSlamMove", hits = GreedyHits.ToArray(), block = boss.Creature.Block });
                }

                // 3c. PaperFlurryMove: 1 native attack command, 3 hits @ [0.42, 0.78, 1.14], 27 total dmg, +1 random Colorless card.
                {
                    animator.SetTrigger("Idle");
                    AdvanceAction(.3);
                    ActionClock = 0;
                    GreedyHits.Clear(); GreedyHitTimes.Clear(); GreedyHitClips.Clear(); GreedyAttackCommands = 0;
                    var hpBefore = state.PlayerCreatures.Select(c => c.CurrentHp).ToArray();
                    var handBefore = state.Players.Select(p => p.PlayerCombatState!.Hand.Cards.Count).ToArray();

                    await (Task)typeof(ThingsGreedyTome).GetMethod("PaperFlurryMove", BindingFlags.Instance | BindingFlags.NonPublic)!
                        .Invoke(boss, [state.PlayerCreatures.ToArray()])!;

                    Assert(GreedyAttackCommands == 1, $"PaperFlurryMove/{mode}: multi-hit must remain 1 native attack command, got {GreedyAttackCommands}");
                    Assert(GreedyHitTimes.Count == ThingsGreedyTome.PaperFlurryContacts.Length,
                        $"PaperFlurryMove/{mode}: expected 3 hits, got {GreedyHitTimes.Count}");
                    for (int i = 0; i < ThingsGreedyTome.PaperFlurryContacts.Length; i++)
                    {
                        Assert(GreedyHitClips[i] == "flurry" && Math.Abs(GreedyHitTimes[i] - ThingsGreedyTome.PaperFlurryContacts[i]) < 0.025,
                            $"PaperFlurryMove/{mode}: hit {i} at {GreedyHitClips[i]}@{GreedyHitTimes[i]:F3}; expected flurry@{ThingsGreedyTome.PaperFlurryContacts[i]:F3}");
                    }
                    for (int i = 0; i < hpBefore.Length; i++)
                        Assert(hpBefore[i] - state.PlayerCreatures.ElementAt(i).CurrentHp == 27, $"PaperFlurryMove/{count}P: expected 27 total dmg");
                    for (int i = 0; i < state.Players.Count; i++)
                    {
                        var hand = state.Players[i].PlayerCombatState!.Hand.Cards;
                        Assert(hand.Count == handBefore[i] + 1, $"PaperFlurryMove/{count}P: player {i} expected +1 hand card");
                        Assert(hand[^1].Pool is ColorlessCardPool, $"PaperFlurryMove/{count}P: added card {hand[^1].Id} is not Colorless");
                    }
                    AssertClipCompleted(sprite, "flurry", $"PaperFlurryMove/{mode}");
                    results.Add(new { count, mode = mode.ToString(), move = "PaperFlurryMove", hits = GreedyHits.ToArray() });
                }

                // 3d. GreedyIndexMove: cast @ 0.68s, +4 Strength, 2 Frail to all players, 0 Colorless cards.
                {
                    animator.SetTrigger("Idle");
                    AdvanceAction(.3);
                    ActionClock = 0;
                    GreedyReleases.Clear();
                    var handBefore = state.Players.Select(p => p.PlayerCombatState!.Hand.Cards.Count).ToArray();

                    await (Task)typeof(ThingsGreedyTome).GetMethod("GreedyIndexMove", BindingFlags.Instance | BindingFlags.NonPublic)!
                        .Invoke(boss, [state.PlayerCreatures.ToArray()])!;

                    var release = GreedyReleases.First(r => r.kind == nameof(StrengthPower));
                    Assert(release.clip == "cast" && Math.Abs(release.time - ThingsGreedyTome.GreedyIndexRelease) < 0.025,
                        $"GreedyIndexMove/{mode}: release at {release.clip}@{release.time:F3}; expected cast@{ThingsGreedyTome.GreedyIndexRelease:F3}");
                    Assert(boss.Creature.GetPowerAmount<StrengthPower>() == 4,
                        $"GreedyIndexMove/{count}P: expected +4 Strength, got {boss.Creature.GetPowerAmount<StrengthPower>()}");
                    foreach (var pc in state.PlayerCreatures)
                        Assert(pc.GetPowerAmount<FrailPower>() == 2, $"GreedyIndexMove/{count}P: expected 2 Frail, got {pc.GetPowerAmount<FrailPower>()}");
                    for (int i = 0; i < state.Players.Count; i++)
                        Assert(state.Players[i].PlayerCombatState!.Hand.Cards.Count == handBefore[i],
                            $"GreedyIndexMove/{count}P: non-attack move must grant 0 Colorless cards");
                    AssertClipCompleted(sprite, "cast", $"GreedyIndexMove/{mode}");
                    results.Add(new { count, mode = mode.ToString(), move = "GreedyIndexMove", release = new { release.clip, release.time } });
                }

                // 3e. Independent 13-card devour test (combat-only removal, permanent Deck untouched, devour_snap @ 0.36s, party-prorated Strength).
                int expectedFirstDevourStr = count <= 1
                    ? ThingsGreedyTome.BaseDevourStrengthGain
                    : (int)Math.Ceiling(1m * ThingsGreedyTome.BaseDevourStrengthGain / count);
                {
                    await PowerCmd.Remove<StrengthPower>(boss.Creature);
                    Assert(boss.Creature.GetPowerAmount<StrengthPower>() == 0, "Expected 0 baseline Strength before devour test");

                    var p1Counter = p1.Creature.GetPower<ThingsGreedyCountPower>()!;
                    int deckCountBefore = p1.Deck.Cards.Count;
                    Assert(deckCountBefore > 0, "Player 1 must have a populated permanent Deck");

                    // Play 12 real cards for Player 1.
                    var playedFirst12 = new List<CardModel>();
                    for (int i = 0; i < ThingsGreedyTome.DevourCardThreshold - 1; i++)
                    {
                        CardModel c = state.CreateCard<DefendIronclad>(p1);
                        playedFirst12.Add(c);
                        await CardCmd.AutoPlay(Choice, c, null, AutoPlayType.Default, skipXCapture: false, skipCardPileVisuals: true);
                    }

                    Assert(p1Counter.DisplayAmount == 12 && p1Counter.CardsPlayed == 12 && p1Counter.IsHungryWarning,
                        $"After 12 cards ({count}P/{mode}): expected DisplayAmount=12 & IsHungryWarning=true, got {p1Counter.DisplayAmount}/{p1Counter.IsHungryWarning}");
                    if (count > 1)
                    {
                        var p2Counter = state.Players[1].Creature.GetPower<ThingsGreedyCountPower>()!;
                        Assert(p2Counter.DisplayAmount == 0 && p2Counter.CardsPlayed == 0 && !p2Counter.IsHungryWarning,
                            $"Multiplayer isolation broken ({count}P/{mode}): P2 counter was {p2Counter.DisplayAmount}");
                    }
                    Assert(boss.Creature.GetPowerAmount<StrengthPower>() == 0,
                        $"First 12 cards must grant 0 Strength, got {boss.Creature.GetPowerAmount<StrengthPower>()}");
                    Assert(playedFirst12.All(c => c.Pile?.Type == PileType.Discard),
                        "First 12 played Defends must go to Discard (0 devoured)");

                    // Pick a real Deck-backed card for the 13th play.
                    CardModel card13 = p1.PlayerCombatState!.DrawPile.Cards.First(c => c is DefendIronclad && c.DeckVersion != null);
                    CardModel deckVersion = card13.DeckVersion!;
                    Assert(p1.Deck.Cards.Contains(deckVersion), "card13.DeckVersion must belong to Player 1's permanent Deck");
                    await CardPileCmd.Add(card13, PileType.Hand, skipVisuals: true);

                    p1.Creature.LoseBlockInternal(p1.Creature.Block);
                    ActionClock = 0;
                    GreedyReleases.Clear();

                    await CardCmd.AutoPlay(Choice, card13, null, AutoPlayType.Default, skipXCapture: false, skipCardPileVisuals: true);

                    var snapRemove = GreedyReleases.FirstOrDefault(r => r.kind == "remove_from_combat");
                    Assert(snapRemove.clip == "devour_snap" && Math.Abs(snapRemove.time - ThingsGreedyTome.DevourSnapContact) < 0.025,
                        $"DevourSnap/{mode}: RemoveFromCombat at {snapRemove.clip}@{snapRemove.time:F3}; expected devour_snap@{ThingsGreedyTome.DevourSnapContact:F3}");
                    var snapStrength = GreedyReleases.FirstOrDefault(r => r.kind == nameof(StrengthPower));
                    Assert(snapStrength.clip == "devour_snap" && Math.Abs(snapStrength.time - ThingsGreedyTome.DevourSnapContact) < 0.025,
                        $"DevourSnap/{mode}: Strength at {snapStrength.clip}@{snapStrength.time:F3}; expected devour_snap@{ThingsGreedyTome.DevourSnapContact:F3}");

                    // Card 13 resolved its own Block effect FIRST before being devoured!
                    Assert(p1.Creature.Block > 0, "13th card must resolve its own effect BEFORE being devoured");
                    // Combat-only removal: not in any combat pile, permanent Deck untouched!
                    Assert(card13.Pile == null && card13.HasBeenRemovedFromState,
                        $"13th card must be removed from combat (Pile={card13.Pile?.Type}, Removed={card13.HasBeenRemovedFromState})");
                    var pcs = p1.PlayerCombatState;
                    Assert(!pcs.Hand.Cards.Contains(card13) && !pcs.DiscardPile.Cards.Contains(card13) &&
                           !pcs.DrawPile.Cards.Contains(card13) && !pcs.ExhaustPile.Cards.Contains(card13) &&
                           !pcs.PlayPile.Cards.Contains(card13),
                        "Devoured 13th card still present in a combat pile");
                    Assert(p1.Deck.Cards.Count == deckCountBefore &&
                           p1.Deck.Cards.Contains(deckVersion) &&
                           deckVersion.Pile?.Type == PileType.Deck,
                        "Combat-only devour must NEVER alter player's permanent Deck");
                    Assert(p1Counter.DisplayAmount == 0 && p1Counter.CardsPlayed == 0 && !p1Counter.IsHungryWarning,
                        $"Counter must reset to 0 after 13th card, got {p1Counter.DisplayAmount}");
                    Assert(boss.Creature.GetPowerAmount<StrengthPower>() == expectedFirstDevourStr,
                        $"Devouring 1st 13th card ({count}P A0) must grant +{expectedFirstDevourStr} Strength, got {boss.Creature.GetPowerAmount<StrengthPower>()}");
                    AssertClipCompleted(sprite, "devour_snap", $"DevourSnap/{mode}");
                    results.Add(new { count, mode = mode.ToString(), move = "DevourSnap", snap = new { snapRemove.clip, snapRemove.time } });
                }

                // 3f. Multi-play card (PlayCount=2) & lethal-13th-card safety (on Normal mode per player count).
                if (mode == FastModeType.Normal)
                {
                    await PowerCmd.Remove<StrengthPower>(boss.Creature);
                    var p1Counter = p1.Creature.GetPower<ThingsGreedyCountPower>()!;
                    for (int i = 0; i < ThingsGreedyTome.DevourCardThreshold - 1; i++)
                    {
                        CardModel c = state.CreateCard<DefendIronclad>(p1);
                        await CardCmd.AutoPlay(Choice, c, null, AutoPlayType.Default, skipXCapture: false, skipCardPileVisuals: true);
                    }
                    Assert(p1Counter.CardsPlayed == 12, "Expected 12 cards played before multi-play devour test");

                    CardModel multiCard = state.CreateCard<DefendIronclad>(p1);
                    await CardPileCmd.Add(multiCard, PileType.Play, skipVisuals: true);
                    var resources = new ResourceInfo { EnergySpent = 0, EnergyValue = 1, StarsSpent = 0, StarValue = 0 };

                    // Repeat 0 of 2: must NOT remove mid-replay or grant Strength yet.
                    var play0 = new CardPlay
                    {
                        Card = multiCard, Player = p1, Target = null, ResultPile = PileType.Discard,
                        Resources = resources, IsAutoPlay = false, PlayIndex = 0, PlayCount = 2
                    };
                    await Hook.AfterCardPlayed(state, Choice, play0);
                    Assert(multiCard.Pile?.Type == PileType.Play && !multiCard.HasBeenRemovedFromState,
                        "Multi-play 13th card must NOT be removed before its final repeat");
                    Assert(boss.Creature.GetPowerAmount<StrengthPower>() == 0,
                        "Multi-play 13th card must NOT grant Strength before its final repeat");

                    // Repeat 1 of 2 (final repeat): now devours & grants cumulative prorated Strength delta for 2nd devour.
                    var play1 = new CardPlay
                    {
                        Card = multiCard, Player = p1, Target = null, ResultPile = PileType.Discard,
                        Resources = resources, IsAutoPlay = false, PlayIndex = 1, PlayCount = 2
                    };
                    await Hook.AfterCardPlayed(state, Choice, play1);
                    Assert(multiCard.Pile == null && multiCard.HasBeenRemovedFromState,
                        "Multi-play 13th card must be removed on its final repeat");
                    int expectedSecondDevourStr = count <= 1
                        ? ThingsGreedyTome.BaseDevourStrengthGain
                        : (int)Math.Ceiling(2m * ThingsGreedyTome.BaseDevourStrengthGain / count) - expectedFirstDevourStr;
                    Assert(boss.Creature.GetPowerAmount<StrengthPower>() == expectedSecondDevourStr,
                        $"Multi-play 2nd devour ({count}P A0) must grant +{expectedSecondDevourStr} Strength once on its final repeat, got {boss.Creature.GetPowerAmount<StrengthPower>()}");
                }

                // 3g. Full 5-step deterministic state-machine cycle check.
                {
                    var cycleBoss = (ThingsGreedyTome)ModelDb.Monster<ThingsGreedyTome>().ToMutable();
                    state.CreateCreature(cycleBoss, CombatSide.Enemy, "greedy-tome-cycle");
                    cycleBoss.SetUpForCombat();
                    string[] expectedCycle =
                    [
                        "PAGE_BITE_MOVE",
                        "SPINE_SLAM_MOVE",
                        "PAPER_FLURRY_MOVE",
                        "GREEDY_INDEX_MOVE",
                        "PAGE_BITE_MOVE",
                    ];
                    var sm = cycleBoss.MoveStateMachine!;
                    for (int step = 0; step < expectedCycle.Length; step++)
                    {
                        cycleBoss.RollMove(state.PlayerCreatures);
                        string actual = cycleBoss.NextMove.Id;
                        Assert(actual == expectedCycle[step], $"Cycle step {step}: expected {expectedCycle[step]}, got {actual}");
                        sm.OnMovePerformed(cycleBoss.NextMove);
                    }
                }

                // 3h. Verify death animation trigger cleanly on Spine, then detach synthetic NCombatRoom (no NetService in headless probe)
                //     and verify killing ThingsGreedyTome removes ThingsGreedyCountPower from all players.
                {
                    animator.SetTrigger("Dead");
                    AdvanceAction(.4);
                    using (var deadTrack = new MegaSprite(sprite).GetAnimationState().GetCurrent(0))
                        Assert(deadTrack != null && deadTrack.GetAnimationName() == "die",
                            $"Dead trigger did not enter die clip ({count}P/{mode})");

                    nodes.Clear();
                    ActionRoom = null;
                    node.QueueFree();
                    ActionSprites = [];
                    await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);

                    await CreatureCmd.Damage(Choice, boss.Creature, 100000m,
                        ValueProp.Unpowered | ValueProp.Unblockable, p1.Creature);
                    Assert(boss.Creature.IsDead, "Greedy Tome should be dead after lethal hit");
                    foreach (var pc in state.PlayerCreatures)
                        Assert(!pc.HasPower<ThingsGreedyCountPower>(),
                            $"Killing ThingsGreedyTome must remove ThingsGreedyCountPower from all players ({count}P/{mode})");
                }

                DeactivateSyntheticCombat();
            }

            // 4. Dedicated check: 13th card kills ThingsGreedyTome -> NOT devoured, 0 Strength gained, counter removed.
            {
                var (state, boss) = GreedyTomeScenario(1);
                SaveManager.Instance.PrefsSave.FastMode = FastModeType.Instant;
                await boss.BeforeCombatStart();
                Player p1 = state.Players[0];
                for (int i = 0; i < ThingsGreedyTome.DevourCardThreshold - 1; i++)
                {
                    CardModel c = state.CreateCard<DefendIronclad>(p1);
                    await CardCmd.AutoPlay(Choice, c, null, AutoPlayType.Default, skipXCapture: false, skipCardPileVisuals: true);
                }
                boss.Creature.SetCurrentHpInternal(1);
                CardModel lethal13 = state.CreateCard<StrikeIronclad>(p1);
                await CardPileCmd.Add(lethal13, PileType.Hand, skipVisuals: true);
                await CardCmd.AutoPlay(Choice, lethal13, boss.Creature, AutoPlayType.Default, skipXCapture: false, skipCardPileVisuals: true);
                Assert(boss.Creature.IsDead, "13th lethal Strike should kill Greedy Tome");
                Assert(lethal13.Pile?.Type is PileType.Discard or PileType.Play && !lethal13.HasBeenRemovedFromState,
                    $"Lethal 13th card must NOT be devoured (Pile={lethal13.Pile?.Type}, Removed={lethal13.HasBeenRemovedFromState})");
                Assert(boss.Creature.GetPowerAmount<StrengthPower>() == 0,
                    "Dead Greedy Tome must NOT gain Strength from a lethal 13th card");
                Assert(!p1.Creature.HasPower<ThingsGreedyCountPower>(),
                    "ThingsGreedyCountPower must be removed when lethal 13th card kills Greedy Tome");
                DeactivateSyntheticCombat();
            }

            // 5. Dedicated check: incremental MP devour Strength has NO retroactive spike when teammates die.
            {
                var (state4, boss4) = GreedyTomeScenario(4, ascension: 0);
                MethodInfo consumeDelta = typeof(ThingsGreedyTome).GetMethod(
                    "ConsumeDevourStrengthDelta", BindingFlags.Instance | BindingFlags.NonPublic)!;
                int[] first4 = Enumerable.Range(0, 4).Select(_ => (int)consumeDelta.Invoke(boss4, null)!).ToArray();
                Assert(first4.SequenceEqual([1, 1, 1, 0]),
                    $"4P A0 first 4 devours expected [1,1,1,0], got [{string.Join(",", first4)}]");
                // Kill 2 of 4 players -> 5th devour at partySize=2 adds 3/2=1.5 (3.0->4.5, ceil 5 => +2, not retroactive +5);
                // 6th devour adds 1.5 (4.5->6.0, ceil 6 => +1), completing a 2P cycle sum of +3.
                state4.Players[2].Creature.SetCurrentHpInternal(0);
                state4.Players[3].Creature.SetCurrentHpInternal(0);
                int fifthAfterDeaths = (int)consumeDelta.Invoke(boss4, null)!;
                Assert(fifthAfterDeaths == 2,
                    $"4P->2P A0 5th devour after 2 deaths expected +2 (no retroactive spike), got +{fifthAfterDeaths}");
                int sixthAfterDeaths = (int)consumeDelta.Invoke(boss4, null)!;
                Assert(sixthAfterDeaths == 1,
                    $"4P->2P A0 6th devour expected +1 (2P cycle total +3), got +{sixthAfterDeaths}");
                DeactivateSyntheticCombat();

                var (state4A9, boss4A9) = GreedyTomeScenario(4, ascension: 9);
                int expectedHpA9 = (int)Creature.ScaleHpForMultiplayer(302, state4A9.Encounter, 4, state4A9.RunState.CurrentActIndex);
                Assert(boss4A9.Creature.MaxHp == expectedHpA9,
                    $"4P A9 MaxHp mismatch: got {boss4A9.Creature.MaxHp}, expected {expectedHpA9}");
                int[] first4A9 = Enumerable.Range(0, 4).Select(_ => (int)consumeDelta.Invoke(boss4A9, null)!).ToArray();
                Assert(first4A9.SequenceEqual([1, 1, 1, 1]),
                    $"4P A9 first 4 devours expected [1,1,1,1], got [{string.Join(",", first4A9)}]");
                DeactivateSyntheticCombat();
            }
        }
        finally
        {
            harmony.UnpatchAll(harmony.Id);
            ActionRoom = null;
            ActionSprites = [];
            room.QueueFree();
        }

        File.WriteAllText(Path.Combine(output, "measurements.json"),
            JsonSerializer.Serialize(results, new JsonSerializerOptions { WriteIndented = true }));
        GD.Print("ThingsGreedyTome action regression: PASS");
    }

    private static void AssertClipCompleted(Node2D sprite, string clip, string label)
    {
        using var finished = new MegaSprite(sprite).GetAnimationState().GetCurrent(0);
        Assert(finished == null ||
               finished.GetAnimationName() == "idle_loop" ||
               (finished.GetAnimationName() == clip && finished.GetTrackTime() >= finished.GetAnimationEnd() - 0.001f),
            $"{label}: animation '{finished?.GetAnimationName()}' stopped early at {finished?.GetTrackTime():F3}/{finished?.GetAnimationEnd():F3}");
    }
}
