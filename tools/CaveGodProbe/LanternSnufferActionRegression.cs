// Headless gameplay, permanent corridor wall-lantern extinguishing, escalating Gloom,
// Sunrise Dazzle Stun & Spine timing regression probe for 巡夜熄灯吏 (ThingsLanternSnuffer).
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
    private static string LanternSnufferOutput(string root, string subdir)
    {
        var args = OS.GetCmdlineUserArgs();
        int index = Array.IndexOf(args, "--lantern-snuffer-output");
        return index >= 0 && index + 1 < args.Length
            ? args[index + 1]
            : Path.Combine(root, "build/lantern-snuffer-actions", subdir);
    }

    private static readonly List<object> SnufferHits = [];
    private static readonly List<float> SnufferHitTimes = [];
    private static readonly List<string> SnufferHitClips = [];
    private static int SnufferAttackCommands;

    private static bool SnufferCreatureNode(Creature __instance, ref NCreature? __result)
    {
        if (__instance.Monster is not ThingsLanternSnuffer)
            return true;
        __result = ActionRoom?.GetCreatureNode(__instance);
        return false;
    }

    private static void RecordSnufferAttack(AttackCommand __instance)
    {
        if (__instance.Attacker?.Monster is not ThingsLanternSnuffer)
            return;
        SnufferAttackCommands++;
        __instance.BeforeDamage(() =>
        {
            if (ActionSprites.Length == 0)
                return Task.CompletedTask;
            var state = new MegaSprite(ActionSprites[0]).GetAnimationState();
            using var track = state.GetCurrent(0);
            if (track == null)
                return Task.CompletedTask;
            float time = track.GetTrackTime();
            string clip = track.GetAnimationName();
            SnufferHitTimes.Add(time);
            SnufferHitClips.Add(clip);
            SnufferHits.Add(new { clock = ActionClock, time, clip });
            return Task.CompletedTask;
        });
    }

    private static (CombatState state, ThingsLanternSnuffer snuffer) SnufferScenario(
        int count,
        int ascension = 0,
        string seed = "lantern-snuffer-actions")
    {
        var players = Enumerable.Range(1, count)
            .Select(i => Player.CreateForNewRun<Ironclad>(UnlockState.all, (ulong)i))
            .ToArray();
        var run = RunState.CreateForTest(players, seed: seed, ascensionLevel: ascension);
        typeof(RunManager).GetProperty("State", BindingFlags.NonPublic | BindingFlags.Instance)!.SetValue(RunManager.Instance, run);
        typeof(RunManager).GetProperty("AscensionManager")!.SetValue(RunManager.Instance, ProbeRuntimeApi.Ascension(ascension));
        ProbeRuntimeApi.PrepareSelectors(run);
        var room = new CombatRoom(ModelDb.Encounter<ThingsLanternSnufferEncounter>().ToMutable(), run);
        run.PushRoom(room);
        foreach (var player in players)
        {
            player.ResetCombatState();
            room.CombatState.AddPlayer(player);
            player.PopulateCombatState(player.RunState.Rng.Shuffle, room.CombatState);
            player.Creature.SetMaxHpInternal(10000);
            player.Creature.SetCurrentHpInternal(10000);
        }

        var snuffer = Add<ThingsLanternSnuffer>(room.CombatState, "snuffer");
        ActivateSyntheticCombat(room.CombatState);
        return (room.CombatState, snuffer);
    }

    private static async Task<(CardModel[] playable, CardModel xCost, CardModel unplayable, int[] baseCosts)> PrepareSnufferHandAsync(
        CombatState state,
        Player player)
    {
        foreach (CardModel existing in player.PlayerCombatState!.Hand.Cards.ToArray())
        {
            await CardPileCmd.Add(existing, PileType.Discard, skipVisuals: true);
        }
        player.PlayerCombatState.EndOfTurnCleanup();

        CardModel c1 = state.CreateCard<StrikeIronclad>(player);
        CardModel c2 = state.CreateCard<DefendIronclad>(player);
        CardModel c3 = state.CreateCard<Bash>(player);
        CardModel c4 = state.CreateCard<Inflame>(player);
        CardModel cX = state.CreateCard<Whirlwind>(player);
        CardModel cUnplayable = state.CreateCard<Wound>(player);

        CardModel[] playable = [c1, c2, c3, c4];
        int[] baseCosts = playable.Select(static c => c.EnergyCost.GetAmountToSpend()).ToArray();

        foreach (CardModel card in new[] { c1, c2, c3, c4, cX, cUnplayable })
        {
            await CardPileCmd.Add(card, PileType.Hand, skipVisuals: true);
        }

        return (playable, cX, cUnplayable, baseCosts);
    }

    private static void AssertCorridorLanternState(NJourneyCorridorBackground bg, int expectedLitGroups, string context)
    {
        Assert(bg.LitLanternGroupCount == expectedLitGroups,
            $"{context}: expected bg.LitLanternGroupCount=={expectedLitGroups}, got {bg.LitLanternGroupCount}");

        for (int idx = 0; idx < 6; idx++)
        {
            var lantern = bg.FindChild($"LanternGlow_{idx}", recursive: true, owned: false) as CanvasItem;
            Assert(lantern != null, $"{context}: missing LanternGlow_{idx} node in corridor background");
            int group = (idx / 2) + 1;
            bool expectedVisible = group <= expectedLitGroups;
            Assert(lantern!.Visible == expectedVisible,
                $"{context}: LanternGlow_{idx} (group {group}) Visible={lantern.Visible}, expected {expectedVisible}");
        }

        var interior = bg.FindChild("CorridorInterior", recursive: true, owned: false) as TextureRect;
        Assert(interior?.Material is ShaderMaterial, $"{context}: missing CorridorInterior ShaderMaterial");
        var mat = (ShaderMaterial)interior!.Material;
        Vector4 xsA = mat.GetShaderParameter("sconce_xs_a").AsVector4();
        Vector4 xsB = mat.GetShaderParameter("sconce_xs_b").AsVector4();

        Assert((expectedLitGroups >= 1 ? xsA.X > 0f && xsA.Y > 0f : xsA.X < -0.5f && xsA.Y < -0.5f),
            $"{context}: group 1 sconce_xs_a.xy mismatch ({xsA.X:F3}, {xsA.Y:F3}) for litGroups={expectedLitGroups}");
        Assert((expectedLitGroups >= 2 ? xsA.Z > 0f && xsA.W > 0f : xsA.Z < -0.5f && xsA.W < -0.5f),
            $"{context}: group 2 sconce_xs_a.zw mismatch ({xsA.Z:F3}, {xsA.W:F3}) for litGroups={expectedLitGroups}");
        Assert((expectedLitGroups >= 3 ? xsB.X > 0f && xsB.Y > 0f : xsB.X < -0.5f && xsB.Y < -0.5f),
            $"{context}: group 3 sconce_xs_b.xy mismatch ({xsB.X:F3}, {xsB.Y:F3}) for litGroups={expectedLitGroups}");
    }

    private static NJourneyCorridorBackground MountLanternSnufferCorridor(NCombatRoom room, string bgPath, BackgroundAssets bgAssets)
    {
        var bg = GD.Load<PackedScene>(bgPath).Instantiate<NJourneyCorridorBackground>();
        var layer00 = bg.GetNode<Control>("Layer_00");
        var bayControl = GD.Load<PackedScene>(bgAssets.BgLayers[0]).Instantiate<Control>();
        bayControl.Visible = true;
        layer00.AddChild(bayControl);
        if (!string.IsNullOrWhiteSpace(bgAssets.FgLayer) && bg.GetNodeOrNull<Control>("Foreground") is { } fgNode)
        {
            var fgControl = GD.Load<PackedScene>(bgAssets.FgLayer).Instantiate<Control>();
            fgControl.Visible = true;
            fgNode.AddChild(fgControl);
        }

        room.AddChild(bg);
        typeof(NCombatRoom).GetProperty(nameof(NCombatRoom.Background))!.SetValue(room, bg);
        bg.RefreshBindingsAndApply();
        return bg;
    }

    private static async Task RunSnufferEnemyTurnAsync(CombatState state, ThingsLanternSnuffer snuffer)
    {
        state.CurrentSide = CombatSide.Enemy;
        snuffer.Creature.LoseBlockInternal(snuffer.Creature.Block);
        await Hook.BeforeSideTurnStart(state, CombatSide.Enemy, state.Enemies.ToArray());
        if (snuffer.Creature.IsAlive)
        {
            await snuffer.PerformMove();
        }
        await Hook.AfterSideTurnEnd(state, CombatSide.Enemy, state.Enemies.ToArray());
    }

    private static async Task AdvanceToPlayerTurnAndVerifyGloomAsync(
        CombatState state,
        ThingsLanternSnuffer snuffer,
        int expectedTaxedCards,
        string context)
    {
        state.CurrentSide = CombatSide.Player;
        await Hook.BeforeSideTurnStart(state, CombatSide.Player, state.PlayerCreatures);
        if (snuffer.Creature.IsAlive)
        {
            snuffer.RollMove(state.PlayerCreatures);
        }

        var hands = new List<(Player player, CardModel[] playable, CardModel xCost, CardModel unplayable, int[] baseCosts)>();
        foreach (Player p in state.Players)
        {
            var prepared = await PrepareSnufferHandAsync(state, p);
            hands.Add((p, prepared.playable, prepared.xCost, prepared.unplayable, prepared.baseCosts));
        }

        await Hook.AfterSideTurnStart(state, CombatSide.Player, state.PlayerCreatures);
        foreach (var (player, playable, xCost, unplayable, baseCosts) in hands)
        {
            await Hook.AfterPlayerTurnStart(state, Choice, player);

            int taxedCount = 0;
            for (int i = 0; i < playable.Length; i++)
            {
                int now = playable[i].EnergyCost.GetAmountToSpend();
                if (now == baseCosts[i] + 1)
                {
                    taxedCount++;
                }
                else
                {
                    Assert(now == baseCosts[i],
                        $"{context} (P{player.NetId}): card {playable[i].Id} cost drifted to {now} (base={baseCosts[i]})");
                }
            }

            Assert(taxedCount == expectedTaxedCards,
                $"{context} (P{player.NetId}): expected exact {expectedTaxedCards} Hand cards taxed +1 Energy, got {taxedCount}");
            Assert(xCost.EnergyCost.CostsX, $"{context}: X-cost card must remain CostsX");
            Assert(unplayable.EnergyCost.Canonical < 0, $"{context}: unplayable card must remain negative canonical cost");
            Assert(!player.Creature.HasPower<ThingsGloomPower>(),
                $"{context} (P{player.NetId}): ThingsGloomPower must remove itself cleanly after taxing Hand");

            // End-of-turn cleanup must restore all 1-turn Gloom cost increases back to base cost.
            player.PlayerCombatState!.EndOfTurnCleanup();
            for (int i = 0; i < playable.Length; i++)
            {
                Assert(playable[i].EnergyCost.GetAmountToSpend() == baseCosts[i],
                    $"{context} (P{player.NetId}): card {playable[i].Id} failed to restore cost after EndOfTurnCleanup");
            }
        }
    }

    private async Task VerifyLanternSnufferActions()
    {
        string root = Path.GetFullPath(Path.Combine(ProjectSettings.GlobalizePath("res://"), "../.."));
        string output = LanternSnufferOutput(root, "actions");
        Directory.CreateDirectory(output);
        MegaCrit.Sts2.Core.Localization.LocManager.Initialize();
        SaveManager.Instance.InitPrefsDataForTest();
        var status = GDExtensionManager.LoadExtension(Path.Combine(root, "addons/spine/spine_godot_extension.gdextension"));
        Assert(status is GDExtensionManager.LoadStatus.Ok or GDExtensionManager.LoadStatus.AlreadyLoaded, "Spine unavailable");

        const string bgPath = "res://scenes/backgrounds/things_lantern_snuffer_encounter/things_lantern_snuffer_encounter_background.tscn";
        const string visualsPath = "res://scenes/creature_visuals/lantern_snuffer.tscn";

        // 1. ModelDb registration, power HUD icons, encounter configuration, and corridor background assets.
        BackgroundAssets bgAssets;
        {
            var encounter = ModelDb.Encounter<ThingsLanternSnufferEncounter>();
            Assert(encounter.RoomType == RoomType.Monster && !encounter.IsWeak && !encounter.HasScene,
                "ThingsLanternSnufferEncounter metadata mismatch (expected Monster, IsWeak=false, HasScene=false)");
            Assert(encounter.AllPossibleMonsters.Any(static m => m is ThingsLanternSnuffer),
                "ThingsLanternSnufferEncounter missing ThingsLanternSnuffer in AllPossibleMonsters");

            var snufferProto = ModelDb.Monster<ThingsLanternSnuffer>();
            Assert(snufferProto != null, "ThingsLanternSnuffer missing from ModelDb");

            foreach (var power in new PowerModel[]
            {
                ModelDb.Power<ThingsNightwatchPower>(),
                ModelDb.Power<ThingsGloomPower>(),
            })
            {
                Assert(ResourceLoader.Exists(power.PackedIconPath) && power.Icon != null,
                    $"Lantern Snuffer power HUD icon missing: {power.Id} ({power.PackedIconPath})");
                Assert(ResourceLoader.Exists(power.ResolvedBigIconPath),
                    $"Lantern Snuffer power big icon missing: {power.Id} ({power.ResolvedBigIconPath})");
            }

            Assert(ResourceLoader.Exists(bgPath), $"Lantern Snuffer background missing: {bgPath}");
            bgAssets = new BackgroundAssets("things_lantern_snuffer_encounter", new Rng(1u));
            Assert(bgAssets.BackgroundScenePath == bgPath &&
                   bgAssets.BgLayers.Count > 0 &&
                   !string.IsNullOrWhiteSpace(bgAssets.FgLayer),
                $"BackgroundAssets('things_lantern_snuffer_encounter') did not resolve expected layers: bg={bgAssets.BgLayers.Count}, fg={bgAssets.FgLayer}");

            // Standalone NJourneyCorridorBackground.SetLitLanternGroupCount(3/2/1/0) unit check!
            var standaloneBg = GD.Load<PackedScene>(bgPath).Instantiate<NJourneyCorridorBackground>();
            var bay0 = GD.Load<PackedScene>(bgAssets.BgLayers[0]).Instantiate<Control>();
            bay0.Visible = true;
            standaloneBg.GetNode<Control>("Layer_00").AddChild(bay0);
            AddChild(standaloneBg);
            await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
            standaloneBg.RefreshBindingsAndApply();
            AssertCorridorLanternState(standaloneBg, 3, "Standalone/Default3");
            standaloneBg.SetLitLanternGroupCount(2);
            AssertCorridorLanternState(standaloneBg, 2, "Standalone/Set2");
            standaloneBg.SetLitLanternGroupCount(1);
            AssertCorridorLanternState(standaloneBg, 1, "Standalone/Set1");
            standaloneBg.SetLitLanternGroupCount(0);
            AssertCorridorLanternState(standaloneBg, 0, "Standalone/Set0");
            // Re-refreshing bindings at 0 and restoring to 3 must preserve original sconce coords cleanly.
            standaloneBg.RefreshBindingsAndApply();
            AssertCorridorLanternState(standaloneBg, 0, "Standalone/RefreshAt0");
            standaloneBg.SetLitLanternGroupCount(3);
            AssertCorridorLanternState(standaloneBg, 3, "Standalone/Restore3");
            standaloneBg.QueueFree();
            await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
        }

        var room = new CaveGodProbeRoom();
        AddChild(room);
        ActionRoom = room;
        var nodes = (List<NCreature>)typeof(NCombatRoom).GetField("_creatureNodes", BindingFlags.Instance | BindingFlags.NonPublic)!.GetValue(room)!;
        var harmony = new Harmony("ThingsLanternSnuffer.ActionProbe");
        harmony.Patch(AccessTools.PropertyGetter(typeof(NCombatRoom), nameof(NCombatRoom.Instance)),
            prefix: new HarmonyMethod(typeof(CaveGodProbeNode), nameof(ActionRoomGetter)));
        harmony.Patch(AccessTools.Method(typeof(Cmd), nameof(Cmd.Wait), [typeof(float), typeof(CancellationToken), typeof(bool)]),
            prefix: new HarmonyMethod(typeof(CaveGodProbeNode), nameof(ActionWait)));
        harmony.Patch(AccessTools.Method(typeof(Cmd), nameof(Cmd.CustomScaledWait)),
            prefix: new HarmonyMethod(typeof(CaveGodProbeNode), nameof(ActionScaledWait)));
        harmony.Patch(AccessTools.Method(typeof(AttackCommand), nameof(AttackCommand.Execute)),
            prefix: new HarmonyMethod(typeof(CaveGodProbeNode), nameof(RecordSnufferAttack)));
        harmony.Patch(AccessTools.Method(CombatManager.Instance.StateTracker.GetType(), "NotifyCombatStateChanged"),
            prefix: new HarmonyMethod(typeof(CaveGodProbeNode), nameof(SkipGreedyUiNotification)));
        harmony.Patch(AccessTools.Method(typeof(Creature), nameof(Creature.GetCreatureNode)),
            prefix: new HarmonyMethod(typeof(CaveGodProbeNode), nameof(SnufferCreatureNode)));
        harmony.Patch(AccessTools.Method(typeof(NCreature), nameof(NCreature.UpdateIntent)),
            prefix: new HarmonyMethod(typeof(CaveGodProbeNode), nameof(SkipGreedyIntent)));
        if (AccessTools.Method(typeof(NCombatRoom), "UpdateCreatureNavigation") is { } updateNav)
        {
            harmony.Patch(updateNav, prefix: new HarmonyMethod(typeof(CaveGodProbeNode), nameof(SkipGreedyUiNotification)));
        }

        var results = new List<object>();
        try
        {
            string[] expectedTriggers =
                ["Idle", "Cast", "Attack", "DarkSwipe", "Stun", "Defend", "Hit", "Dead", "Summon", "Revive"];
            string[] expectedClips =
                ["idle_loop", "cast", "attack", "dark_swipe", "stun", "defend", "hurt", "die", "summon", "revive"];

            foreach (int count in new[] { 1, 2, 4 })
            foreach (var mode in new[] { FastModeType.Normal, FastModeType.Fast, FastModeType.Instant })
            {
                var (state, snuffer) = SnufferScenario(count, ascension: 0, seed: $"lantern-snuffer-{count}-{mode}");
                decimal blockFactor = count <= 2 ? count : count * ProbeRuntimeApi.MultiplayerScaling(state.Encounter, state.RunState.CurrentActIndex);
                int expectedHp = (int)Creature.ScaleHpForMultiplayer(205, state.Encounter, count, state.RunState.CurrentActIndex);
                Assert(snuffer.Creature.MaxHp == expectedHp,
                    $"Initial MaxHp mismatch ({count}P/A0): got {snuffer.Creature.MaxHp}, expected {expectedHp}");

                // Mount live NJourneyCorridorBackground and Spine visuals into synthetic NCombatRoom.
                NJourneyCorridorBackground bg = MountLanternSnufferCorridor(room, bgPath, bgAssets);

                var node = GD.Load<PackedScene>("res://scenes/combat/creature.tscn").Instantiate<NCreature>();
                typeof(NCreature).GetProperty(nameof(NCreature.Entity))!.SetValue(node, snuffer.Creature);
                Assert(ResourceLoader.Exists(visualsPath), $"Lantern Snuffer visuals missing: {visualsPath}");
                var visuals = GD.Load<PackedScene>(visualsPath).Instantiate<NCreatureVisuals>();
                typeof(NCreature).GetProperty(nameof(NCreature.Visuals))!.SetValue(node, visuals);

                ActionRoom = null;
                nodes.Add(node);
                room.AddChild(node);
                for (int i = 0; i < 3; i++) await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
                ActionRoom = room;
                bg.RefreshBindingsAndApply();

                var sprite = visuals.GetNode<Node2D>("Visuals");
                long manualMode = ClassDB.ClassGetIntegerConstant("SpineConstant", "UpdateMode_Manual");
                sprite.Call("set_update_mode", manualMode);
                ActionSprites = [sprite];

                var animator = (CreatureAnimator)typeof(NCreature).GetField("_spineAnimator", BindingFlags.Instance | BindingFlags.NonPublic)!.GetValue(node)!;
                foreach (string trigger in expectedTriggers)
                {
                    Assert(animator.HasTrigger(trigger), $"ThingsLanternSnuffer animator missing trigger '{trigger}'");
                }

                GodotObject skelData = sprite.Call("get_skeleton").AsGodotObject().Call("get_data").AsGodotObject();
                foreach (string clip in expectedClips)
                {
                    Assert(skelData.Call("find_animation", clip).AsGodotObject() != null,
                        $"lantern_snuffer.tscn missing Spine clip '{clip}'");
                }

                SaveManager.Instance.PrefsSave.FastMode = mode;

                // --- T1 Initial State ---
                await snuffer.AfterAddedToRoom();
                await snuffer.BeforeCombatStart();

                var nightwatch = snuffer.Creature.GetPower<ThingsNightwatchPower>();
                Assert(nightwatch != null, "AfterAddedToRoom must apply ThingsNightwatchPower");
                Assert(nightwatch!.LitLanterns == 3 && nightwatch.NightBonusStrength == 0 && !nightwatch.IsDaylight,
                    $"Initial Nightwatch state mismatch: lit={nightwatch.LitLanterns}, str={nightwatch.NightBonusStrength}, day={nightwatch.IsDaylight}");
                Assert(bg.ActiveMood == JourneySkyMood.Dusk, $"Initial corridor mood must be Dusk, got {bg.ActiveMood}");
                AssertCorridorLanternState(bg, 3, $"T1_Init/{count}P/{mode}");
                Assert(snuffer.NextMove.Id == ThingsLanternSnuffer.SnuffFirstMoveId,
                    $"T1 intent must be SNUFF_FIRST_MOVE, got {snuffer.NextMove.Id}");

                // --- T1 -> T2: SNUFF_FIRST_MOVE (3 -> 2 lanterns, Dusk, 12 dmg, +2 Str, Gloom 1 -> 1 card taxed) ---
                {
                    animator.SetTrigger("Idle");
                    AdvanceAction(.3);
                    ActionClock = 0;
                    SnufferHits.Clear(); SnufferHitTimes.Clear(); SnufferHitClips.Clear(); SnufferAttackCommands = 0;
                    var hpBefore = state.PlayerCreatures.Select(c => c.CurrentHp).ToArray();

                    await RunSnufferEnemyTurnAsync(state, snuffer);

                    Assert(SnufferAttackCommands == 1 && SnufferHitTimes.Count == 1 &&
                           SnufferHitClips[0] == "cast" && Math.Abs(SnufferHitTimes[0] - ThingsLanternSnuffer.CastRelease) < 0.025,
                        $"T1 SnuffFirst/{mode}: hit at {SnufferHitClips.FirstOrDefault()}@{SnufferHitTimes.FirstOrDefault():F3}, expected cast@{ThingsLanternSnuffer.CastRelease:F3}");
                    AssertClipCompleted(sprite, "cast", $"T1_SnuffFirst/{mode}");
                    for (int i = 0; i < hpBefore.Length; i++)
                        Assert(hpBefore[i] - state.PlayerCreatures.ElementAt(i).CurrentHp == 12,
                            $"T1 SnuffFirst/{count}P: expected 12 dmg, got {hpBefore[i] - state.PlayerCreatures.ElementAt(i).CurrentHp}");
                    Assert(nightwatch.LitLanterns == 2 && bg.ActiveMood == JourneySkyMood.Dusk,
                        $"T1 SnuffFirst: expected LitLanterns=2 & Dusk, got lit={nightwatch.LitLanterns}, mood={bg.ActiveMood}");
                    AssertCorridorLanternState(bg, 2, $"T1_After/{count}P/{mode}");
                    Assert(snuffer.Creature.GetPowerAmount<StrengthPower>() == 2 && nightwatch.NightBonusStrength == 2,
                        $"T1 SnuffFirst: expected Str=2 & NightBonus=2, got Str={snuffer.Creature.GetPowerAmount<StrengthPower>()}, Night={nightwatch.NightBonusStrength}");
                    foreach (Player p in state.Players)
                        Assert(p.Creature.GetPowerAmount<ThingsGloomPower>() == 1,
                            $"T1 SnuffFirst: P{p.NetId} expected Gloom(1), got {p.Creature.GetPowerAmount<ThingsGloomPower>()}");

                    await AdvanceToPlayerTurnAndVerifyGloomAsync(state, snuffer, expectedTaxedCards: 1, $"T2_Start/{count}P/{mode}");
                    Assert(snuffer.NextMove.Id == ThingsLanternSnuffer.SnuffSecondMoveId,
                        $"T2 intent must be SNUFF_SECOND_MOVE, got {snuffer.NextMove.Id}");
                    results.Add(new { count, mode = mode.ToString(), turn = 1, move = "SNUFF_FIRST_MOVE", hits = SnufferHits.ToArray() });
                }

                // --- T2 -> T3: SNUFF_SECOND_MOVE (2 -> 1 lanterns, Dusk -> StarryNight, 14+2=16 dmg, +2 Str -> 4, Gloom 2 -> 2 cards taxed) ---
                {
                    animator.SetTrigger("Idle");
                    AdvanceAction(.3);
                    ActionClock = 0;
                    SnufferHits.Clear(); SnufferHitTimes.Clear(); SnufferHitClips.Clear(); SnufferAttackCommands = 0;
                    var hpBefore = state.PlayerCreatures.Select(c => c.CurrentHp).ToArray();

                    await RunSnufferEnemyTurnAsync(state, snuffer);

                    Assert(SnufferAttackCommands == 1 && SnufferHitTimes.Count == 1 &&
                           SnufferHitClips[0] == "cast" && Math.Abs(SnufferHitTimes[0] - ThingsLanternSnuffer.CastRelease) < 0.025,
                        $"T2 SnuffSecond/{mode}: hit at {SnufferHitClips.FirstOrDefault()}@{SnufferHitTimes.FirstOrDefault():F3}");
                    AssertClipCompleted(sprite, "cast", $"T2_SnuffSecond/{mode}");
                    for (int i = 0; i < hpBefore.Length; i++)
                        Assert(hpBefore[i] - state.PlayerCreatures.ElementAt(i).CurrentHp == 16,
                            $"T2 SnuffSecond/{count}P: expected 14+2=16 dmg, got {hpBefore[i] - state.PlayerCreatures.ElementAt(i).CurrentHp}");
                    Assert(nightwatch.LitLanterns == 1 && bg.ActiveMood == JourneySkyMood.StarryNight,
                        $"T2 SnuffSecond: expected LitLanterns=1 & StarryNight, got lit={nightwatch.LitLanterns}, mood={bg.ActiveMood}");
                    AssertCorridorLanternState(bg, 1, $"T2_After/{count}P/{mode}");
                    Assert(snuffer.Creature.GetPowerAmount<StrengthPower>() == 4 && nightwatch.NightBonusStrength == 4,
                        $"T2 SnuffSecond: expected Str=4 & NightBonus=4, got Str={snuffer.Creature.GetPowerAmount<StrengthPower>()}, Night={nightwatch.NightBonusStrength}");
                    foreach (Player p in state.Players)
                        Assert(p.Creature.GetPowerAmount<ThingsGloomPower>() == 2,
                            $"T2 SnuffSecond: P{p.NetId} expected Gloom(2), got {p.Creature.GetPowerAmount<ThingsGloomPower>()}");

                    await AdvanceToPlayerTurnAndVerifyGloomAsync(state, snuffer, expectedTaxedCards: 2, $"T3_Start/{count}P/{mode}");
                    Assert(snuffer.NextMove.Id == ThingsLanternSnuffer.SnuffFinalMoveId,
                        $"T3 intent must be SNUFF_FINAL_MOVE, got {snuffer.NextMove.Id}");
                    results.Add(new { count, mode = mode.ToString(), turn = 2, move = "SNUFF_SECOND_MOVE", hits = SnufferHits.ToArray() });
                }

                // --- T3 -> T4: SNUFF_FINAL_MOVE (1 -> 0 lanterns, Blackout, 10+4=14 dmg, 12 Block, +3 Str -> 7, Gloom 3 -> 3 cards taxed) ---
                {
                    animator.SetTrigger("Idle");
                    AdvanceAction(.3);
                    ActionClock = 0;
                    SnufferHits.Clear(); SnufferHitTimes.Clear(); SnufferHitClips.Clear(); SnufferAttackCommands = 0;
                    var hpBefore = state.PlayerCreatures.Select(c => c.CurrentHp).ToArray();

                    await RunSnufferEnemyTurnAsync(state, snuffer);

                    Assert(SnufferAttackCommands == 1 && SnufferHitTimes.Count == 1 &&
                           SnufferHitClips[0] == "cast" && Math.Abs(SnufferHitTimes[0] - ThingsLanternSnuffer.CastRelease) < 0.025,
                        $"T3 SnuffFinal/{mode}: hit at {SnufferHitClips.FirstOrDefault()}@{SnufferHitTimes.FirstOrDefault():F3}");
                    AssertClipCompleted(sprite, "cast", $"T3_SnuffFinal/{mode}");
                    for (int i = 0; i < hpBefore.Length; i++)
                        Assert(hpBefore[i] - state.PlayerCreatures.ElementAt(i).CurrentHp == 14,
                            $"T3 SnuffFinal/{count}P: expected 10+4=14 dmg, got {hpBefore[i] - state.PlayerCreatures.ElementAt(i).CurrentHp}");
                    Assert(nightwatch.LitLanterns == 0 && bg.ActiveMood == JourneySkyMood.StarryNight,
                        $"T3 SnuffFinal: expected LitLanterns=0 & StarryNight, got lit={nightwatch.LitLanterns}, mood={bg.ActiveMood}");
                    AssertCorridorLanternState(bg, 0, $"T3_After/{count}P/{mode}");
                    Assert(snuffer.Creature.Block == (int)(12 * blockFactor),
                        $"T3 SnuffFinal/{count}P: expected Block {(int)(12 * blockFactor)}, got {snuffer.Creature.Block}");
                    Assert(snuffer.Creature.GetPowerAmount<StrengthPower>() == 7 && nightwatch.NightBonusStrength == 7,
                        $"T3 SnuffFinal: expected Str=7 & NightBonus=7, got Str={snuffer.Creature.GetPowerAmount<StrengthPower>()}, Night={nightwatch.NightBonusStrength}");
                    foreach (Player p in state.Players)
                        Assert(p.Creature.GetPowerAmount<ThingsGloomPower>() == 3,
                            $"T3 SnuffFinal: P{p.NetId} expected Gloom(3), got {p.Creature.GetPowerAmount<ThingsGloomPower>()}");

                    await AdvanceToPlayerTurnAndVerifyGloomAsync(state, snuffer, expectedTaxedCards: 3, $"T4_Start/{count}P/{mode}");
                    Assert(snuffer.NextMove.Id == ThingsLanternSnuffer.BlackoutThrashMoveId,
                        $"T4 intent must be BLACKOUT_THRASH_MOVE, got {snuffer.NextMove.Id}");
                    results.Add(new { count, mode = mode.ToString(), turn = 3, move = "SNUFF_FINAL_MOVE", hits = SnufferHits.ToArray() });
                }

                // --- T4 -> T5: BLACKOUT_THRASH_MOVE (2 x (6+7) = 26 dmg) -> FIRST SUNRISE STUN! ---
                {
                    animator.SetTrigger("Idle");
                    AdvanceAction(.3);
                    ActionClock = 0;
                    SnufferHits.Clear(); SnufferHitTimes.Clear(); SnufferHitClips.Clear(); SnufferAttackCommands = 0;
                    var hpBefore = state.PlayerCreatures.Select(c => c.CurrentHp).ToArray();

                    await RunSnufferEnemyTurnAsync(state, snuffer);

                    Assert(SnufferAttackCommands == 1, $"T4 BlackoutThrash/{mode}: expected 1 native AttackCommand, got {SnufferAttackCommands}");
                    Assert(SnufferHitTimes.Count == 2, $"T4 BlackoutThrash/{mode}: expected 2 hits, got {SnufferHitTimes.Count}");
                    for (int h = 0; h < 2; h++)
                    {
                        Assert(SnufferHitClips[h] == "dark_swipe" &&
                               Math.Abs(SnufferHitTimes[h] - ThingsLanternSnuffer.DarkSwipeContacts[h]) < 0.025,
                            $"T4 BlackoutThrash/{mode}: hit {h} at {SnufferHitClips[h]}@{SnufferHitTimes[h]:F3}, expected dark_swipe@{ThingsLanternSnuffer.DarkSwipeContacts[h]:F3}");
                    }
                    AssertClipCompleted(sprite, "dark_swipe", $"T4_BlackoutThrash/{mode}");
                    for (int i = 0; i < hpBefore.Length; i++)
                        Assert(hpBefore[i] - state.PlayerCreatures.ElementAt(i).CurrentHp == 26,
                            $"T4 BlackoutThrash/{count}P: expected 2*(6+7)=26 dmg, got {hpBefore[i] - state.PlayerCreatures.ElementAt(i).CurrentHp}");
                    Assert(nightwatch.PendingSunrise, "T4 BlackoutThrash must queue PendingSunrise");

                    // Player Turn 5 start: SUNRISE BREAKS!
                    await AdvanceToPlayerTurnAndVerifyGloomAsync(state, snuffer, expectedTaxedCards: 0, $"T5_Sunrise/{count}P/{mode}");
                    Assert(bg.ActiveMood == JourneySkyMood.Daylight && nightwatch.IsDaylight,
                        $"T5 Sunrise: expected Daylight, got bg={bg.ActiveMood}, IsDaylight={nightwatch.IsDaylight}");
                    Assert(nightwatch.LitLanterns == 0, "T5 Sunrise: LitLanterns must stay permanently 0 (NEVER relit!)");
                    AssertCorridorLanternState(bg, 0, $"T5_Sunrise/{count}P/{mode}");
                    Assert(snuffer.Creature.GetPowerAmount<StrengthPower>() == 0 && nightwatch.NightBonusStrength == 0,
                        $"T5 Sunrise: all Night Strength must be stripped (Str={snuffer.Creature.GetPowerAmount<StrengthPower>()}, Night={nightwatch.NightBonusStrength})");
                    Assert(snuffer.Creature.GetPowerAmount<VulnerablePower>() == 2 && snuffer.Creature.GetPowerAmount<WeakPower>() == 2,
                        $"T5 Sunrise: expected Vuln=2 & Weak=2, got Vuln={snuffer.Creature.GetPowerAmount<VulnerablePower>()}, Weak={snuffer.Creature.GetPowerAmount<WeakPower>()}");
                    Assert(snuffer.NextMove.Id == ThingsLanternSnuffer.DawnStunMoveId &&
                           snuffer.NextMove.Intents.Any(static i => i is StunIntent),
                        $"T5 Sunrise: intent must be DAWN_STUN_MOVE with StunIntent, got {snuffer.NextMove.Id}");
                    results.Add(new { count, mode = mode.ToString(), turn = 4, move = "BLACKOUT_THRASH_MOVE", hits = SnufferHits.ToArray() });
                }

                // --- T5 -> T6: DAWN_STUN_MOVE (0 dmg, 0 block, Vuln/Weak tick 2 -> 1) ---
                {
                    animator.SetTrigger("Idle");
                    AdvanceAction(.3);
                    var hpBefore = state.PlayerCreatures.Select(c => c.CurrentHp).ToArray();

                    await RunSnufferEnemyTurnAsync(state, snuffer);

                    AssertClipCompleted(sprite, "stun", $"T5_DawnStun/{mode}");
                    for (int i = 0; i < hpBefore.Length; i++)
                        Assert(state.PlayerCreatures.ElementAt(i).CurrentHp == hpBefore[i],
                            $"T5 DawnStun/{count}P: must deal ZERO damage");
                    Assert(snuffer.Creature.Block == 0, "T5 DawnStun must gain ZERO block");
                    Assert(snuffer.Creature.GetPowerAmount<VulnerablePower>() == 1 && snuffer.Creature.GetPowerAmount<WeakPower>() == 1,
                        $"After T5 enemy turn end: expected Vuln=1 & Weak=1, got Vuln={snuffer.Creature.GetPowerAmount<VulnerablePower>()}, Weak={snuffer.Creature.GetPowerAmount<WeakPower>()}");

                    await AdvanceToPlayerTurnAndVerifyGloomAsync(state, snuffer, expectedTaxedCards: 0, $"T6_Start/{count}P/{mode}");
                    Assert(snuffer.NextMove.Id == ThingsLanternSnuffer.DaylightDefendMoveId,
                        $"T6 intent must be DAYLIGHT_DEFEND_MOVE, got {snuffer.NextMove.Id}");
                }

                // --- T6 -> T7: DAYLIGHT_DEFEND_MOVE (Daylight, 12 Block, Weak-reduced floor(12*0.75)=9 dmg) ---
                {
                    animator.SetTrigger("Idle");
                    AdvanceAction(.3);
                    ActionClock = 0;
                    SnufferHits.Clear(); SnufferHitTimes.Clear(); SnufferHitClips.Clear(); SnufferAttackCommands = 0;
                    var hpBefore = state.PlayerCreatures.Select(c => c.CurrentHp).ToArray();

                    await RunSnufferEnemyTurnAsync(state, snuffer);

                    Assert(bg.ActiveMood == JourneySkyMood.Daylight && nightwatch.IsDaylight,
                        "T6 DaylightDefend must stay in Daylight");
                    Assert(snuffer.Creature.Block == (int)(12 * blockFactor),
                        $"T6 DaylightDefend/{count}P: expected Block {(int)(12 * blockFactor)}, got {snuffer.Creature.Block}");
                    Assert(SnufferAttackCommands == 1 && SnufferHitTimes.Count == 1 &&
                           SnufferHitClips[0] == "attack" && Math.Abs(SnufferHitTimes[0] - ThingsLanternSnuffer.AttackContact) < 0.025,
                        $"T6 DaylightDefend/{mode}: hit at {SnufferHitClips.FirstOrDefault()}@{SnufferHitTimes.FirstOrDefault():F3}, expected attack@{ThingsLanternSnuffer.AttackContact:F3}");
                    AssertClipCompleted(sprite, "attack", $"T6_DaylightDefend/{mode}");
                    for (int i = 0; i < hpBefore.Length; i++)
                        Assert(hpBefore[i] - state.PlayerCreatures.ElementAt(i).CurrentHp == 9,
                            $"T6 DaylightDefend/{count}P: expected Weak-reduced floor(12*0.75)=9 dmg, got {hpBefore[i] - state.PlayerCreatures.ElementAt(i).CurrentHp}");
                    Assert(snuffer.Creature.GetPowerAmount<VulnerablePower>() == 0 && snuffer.Creature.GetPowerAmount<WeakPower>() == 0,
                        "After T6 enemy turn end, 2-turn Vuln/Weak must expire cleanly");

                    await AdvanceToPlayerTurnAndVerifyGloomAsync(state, snuffer, expectedTaxedCards: 0, $"T7_Start/{count}P/{mode}");
                    Assert(snuffer.NextMove.Id == ThingsLanternSnuffer.NightFallDarkMoveId,
                        $"T7 intent must be NIGHT_FALL_DARK_MOVE, got {snuffer.NextMove.Id}");
                    results.Add(new { count, mode = mode.ToString(), turn = 6, move = "DAYLIGHT_DEFEND_MOVE", hits = SnufferHits.ToArray() });
                }

                // --- T7 -> T8: NIGHT_FALL_DARK_MOVE (No-Lantern Night returns: StarryNight, LitLanterns STILL 0, 12 dmg, +5 Str, Gloom 3 -> 3 cards taxed) ---
                {
                    animator.SetTrigger("Idle");
                    AdvanceAction(.3);
                    ActionClock = 0;
                    SnufferHits.Clear(); SnufferHitTimes.Clear(); SnufferHitClips.Clear(); SnufferAttackCommands = 0;
                    var hpBefore = state.PlayerCreatures.Select(c => c.CurrentHp).ToArray();

                    await RunSnufferEnemyTurnAsync(state, snuffer);

                    Assert(SnufferAttackCommands == 1 && SnufferHitTimes.Count == 1 &&
                           SnufferHitClips[0] == "cast" && Math.Abs(SnufferHitTimes[0] - ThingsLanternSnuffer.CastRelease) < 0.025,
                        $"T7 NightFallDark/{mode}: hit at {SnufferHitClips.FirstOrDefault()}@{SnufferHitTimes.FirstOrDefault():F3}");
                    AssertClipCompleted(sprite, "cast", $"T7_NightFallDark/{mode}");
                    Assert(bg.ActiveMood == JourneySkyMood.StarryNight && !nightwatch.IsDaylight,
                        $"T7 NightFallDark: expected StarryNight, got {bg.ActiveMood}");
                    Assert(nightwatch.LitLanterns == 0, "T7 NightFallDark: LitLanterns must remain permanently 0");
                    AssertCorridorLanternState(bg, 0, $"T7_After/{count}P/{mode}");
                    for (int i = 0; i < hpBefore.Length; i++)
                        Assert(hpBefore[i] - state.PlayerCreatures.ElementAt(i).CurrentHp == 12,
                            $"T7 NightFallDark/{count}P: expected 12 dmg, got {hpBefore[i] - state.PlayerCreatures.ElementAt(i).CurrentHp}");
                    Assert(snuffer.Creature.GetPowerAmount<StrengthPower>() == 5 && nightwatch.NightBonusStrength == 5,
                        $"T7 NightFallDark: expected Str=5 & NightBonus=5, got Str={snuffer.Creature.GetPowerAmount<StrengthPower>()}, Night={nightwatch.NightBonusStrength}");
                    foreach (Player p in state.Players)
                        Assert(p.Creature.GetPowerAmount<ThingsGloomPower>() == 3,
                            $"T7 NightFallDark: P{p.NetId} expected Gloom(3), got {p.Creature.GetPowerAmount<ThingsGloomPower>()}");

                    await AdvanceToPlayerTurnAndVerifyGloomAsync(state, snuffer, expectedTaxedCards: 3, $"T8_Start/{count}P/{mode}");
                    Assert(snuffer.NextMove.Id == ThingsLanternSnuffer.BlackoutThrashMoveId,
                        $"T8 intent must loop back to BLACKOUT_THRASH_MOVE, got {snuffer.NextMove.Id}");
                    results.Add(new { count, mode = mode.ToString(), turn = 7, move = "NIGHT_FALL_DARK_MOVE", hits = SnufferHits.ToArray() });
                }

                // --- T8 -> T9: BLACKOUT_THRASH_MOVE (2 x (6+5) = 22 dmg) -> SECOND SUNRISE STUN (also verifies purging active Gloom!) ---
                {
                    animator.SetTrigger("Idle");
                    AdvanceAction(.3);
                    ActionClock = 0;
                    SnufferHits.Clear(); SnufferHitTimes.Clear(); SnufferHitClips.Clear(); SnufferAttackCommands = 0;
                    var hpBefore = state.PlayerCreatures.Select(c => c.CurrentHp).ToArray();

                    await RunSnufferEnemyTurnAsync(state, snuffer);

                    AssertClipCompleted(sprite, "dark_swipe", $"T8_BlackoutThrash/{mode}");
                    for (int i = 0; i < hpBefore.Length; i++)
                        Assert(hpBefore[i] - state.PlayerCreatures.ElementAt(i).CurrentHp == 22,
                            $"T8 BlackoutThrash/{count}P: expected 2*(6+5)=22 dmg, got {hpBefore[i] - state.PlayerCreatures.ElementAt(i).CurrentHp}");

                    // Inject active ThingsGloomPower(2) on Player 0 before Sunrise to prove Sunrise purges Gloom BEFORE draw!
                    await PowerCmd.Apply<ThingsGloomPower>(Choice, state.Players[0].Creature, 2m, snuffer.Creature, null, silent: true);
                    Assert(state.Players[0].Creature.GetPowerAmount<ThingsGloomPower>() == 2, "Test setup failed to inject Gloom before T9 Sunrise");

                    await AdvanceToPlayerTurnAndVerifyGloomAsync(state, snuffer, expectedTaxedCards: 0, $"T9_SecondSunrise/{count}P/{mode}");
                    Assert(bg.ActiveMood == JourneySkyMood.Daylight && nightwatch.IsDaylight,
                        $"T9 SecondSunrise: expected Daylight, got {bg.ActiveMood}");
                    Assert(nightwatch.LitLanterns == 0, "T9 SecondSunrise: LitLanterns must stay permanently 0");
                    AssertCorridorLanternState(bg, 0, $"T9_SecondSunrise/{count}P/{mode}");
                    Assert(snuffer.Creature.GetPowerAmount<StrengthPower>() == 0 && nightwatch.NightBonusStrength == 0,
                        $"T9 SecondSunrise: expected Str=0, got {snuffer.Creature.GetPowerAmount<StrengthPower>()}");
                    Assert(snuffer.Creature.GetPowerAmount<VulnerablePower>() == 2 && snuffer.Creature.GetPowerAmount<WeakPower>() == 2,
                        $"T9 SecondSunrise: expected Vuln=2 & Weak=2, got Vuln={snuffer.Creature.GetPowerAmount<VulnerablePower>()}, Weak={snuffer.Creature.GetPowerAmount<WeakPower>()}");
                    Assert(snuffer.NextMove.Id == ThingsLanternSnuffer.DawnStunMoveId &&
                           snuffer.NextMove.Intents.Any(static i => i is StunIntent),
                        $"T9 SecondSunrise: intent must be DAWN_STUN_MOVE with StunIntent, got {snuffer.NextMove.Id}");
                    results.Add(new { count, mode = mode.ToString(), turn = 8, move = "BLACKOUT_THRASH_LOOP", hits = SnufferHits.ToArray() });
                }

                // --- Death clip & clean Gloom teardown on Snuffer death ---
                {
                    foreach (Player p in state.Players)
                    {
                        await PowerCmd.Apply<ThingsGloomPower>(Choice, p.Creature, 3m, snuffer.Creature, null, silent: true);
                        Assert(p.Creature.HasPower<ThingsGloomPower>(), "Test setup failed to apply Gloom before death check");
                    }

                    animator.SetTrigger("Dead");
                    AdvanceAction(.4);
                    using (var deadTrack = new MegaSprite(sprite).GetAnimationState().GetCurrent(0))
                        Assert(deadTrack != null && deadTrack.GetAnimationName() == "die",
                            $"Dead trigger did not enter die clip ({count}P/{mode})");

                    nodes.Clear();
                    ActionRoom = null;
                    node.QueueFree();
                    typeof(NCombatRoom).GetProperty(nameof(NCombatRoom.Background))!.SetValue(room, null);
                    bg.QueueFree();
                    ActionSprites = [];
                    await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);

                    await CreatureCmd.Damage(Choice, snuffer.Creature, 100000m,
                        ValueProp.Unpowered | ValueProp.Unblockable, state.Players[0].Creature);
                    Assert(snuffer.Creature.IsDead, "Lantern Snuffer should be dead after lethal hit");
                    foreach (Player p in state.Players)
                        Assert(!p.Creature.HasPower<ThingsGloomPower>(),
                            $"Killing Lantern Snuffer must purge ThingsGloomPower from all players ({count}P/{mode})");
                }

                DeactivateSyntheticCombat();
            }

            // 2. Ascension 9 (DeadlyEnemies + ToughEnemies) scaling & external Strength preservation check!
            {
                var (stateA9, snufferA9) = SnufferScenario(1, ascension: 9, seed: "lantern-snuffer-a9");
                await snufferA9.AfterAddedToRoom();
                await snufferA9.BeforeCombatStart();
                var nwA9 = snufferA9.Creature.GetPower<ThingsNightwatchPower>()!;
                Assert(snufferA9.Creature.MaxHp == 220, $"A9 MaxHp expected 220, got {snufferA9.Creature.MaxHp}");

                // Grant +3 external Strength NOT tracked by Nightwatch -> Sunrise must preserve it while stripping exact Night Strength!
                await PowerCmd.Apply<StrengthPower>(Choice, snufferA9.Creature, 3m, stateA9.Players[0].Creature, null, silent: true);

                // T1: 14 + 3(ext) = 17 dmg, +3 Night Str -> total 6 (Night=3)
                int hp = stateA9.Players[0].Creature.CurrentHp;
                await RunSnufferEnemyTurnAsync(stateA9, snufferA9);
                Assert(hp - stateA9.Players[0].Creature.CurrentHp == 17, $"A9 T1 dmg expected 17, got {hp - stateA9.Players[0].Creature.CurrentHp}");
                Assert(snufferA9.Creature.GetPowerAmount<StrengthPower>() == 6 && nwA9.NightBonusStrength == 3, "A9 T1 Str mismatch");
                await AdvanceToPlayerTurnAndVerifyGloomAsync(stateA9, snufferA9, 1, "A9_T2");

                // T2: 16 + 6 = 22 dmg, +3 Night Str -> total 9 (Night=6)
                hp = stateA9.Players[0].Creature.CurrentHp;
                await RunSnufferEnemyTurnAsync(stateA9, snufferA9);
                Assert(hp - stateA9.Players[0].Creature.CurrentHp == 22, $"A9 T2 dmg expected 22, got {hp - stateA9.Players[0].Creature.CurrentHp}");
                Assert(snufferA9.Creature.GetPowerAmount<StrengthPower>() == 9 && nwA9.NightBonusStrength == 6, "A9 T2 Str mismatch");
                await AdvanceToPlayerTurnAndVerifyGloomAsync(stateA9, snufferA9, 2, "A9_T3");

                // T3: 12 + 9 = 21 dmg, 15 Block, +4 Night Str -> total 13 (Night=10)
                hp = stateA9.Players[0].Creature.CurrentHp;
                await RunSnufferEnemyTurnAsync(stateA9, snufferA9);
                Assert(hp - stateA9.Players[0].Creature.CurrentHp == 21, $"A9 T3 dmg expected 21, got {hp - stateA9.Players[0].Creature.CurrentHp}");
                Assert(snufferA9.Creature.Block == 15, $"A9 T3 Block expected 15, got {snufferA9.Creature.Block}");
                Assert(snufferA9.Creature.GetPowerAmount<StrengthPower>() == 13 && nwA9.NightBonusStrength == 10, "A9 T3 Str mismatch");
                await AdvanceToPlayerTurnAndVerifyGloomAsync(stateA9, snufferA9, 3, "A9_T4");

                // T4: (7 + 13) * 2 = 40 dmg -> Sunrise strips exact 10 Night Str, preserving +3 external Strength!
                hp = stateA9.Players[0].Creature.CurrentHp;
                await RunSnufferEnemyTurnAsync(stateA9, snufferA9);
                Assert(hp - stateA9.Players[0].Creature.CurrentHp == 40, $"A9 T4 dmg expected 40, got {hp - stateA9.Players[0].Creature.CurrentHp}");
                await AdvanceToPlayerTurnAndVerifyGloomAsync(stateA9, snufferA9, 0, "A9_T5_Sunrise");
                Assert(snufferA9.Creature.GetPowerAmount<StrengthPower>() == 3 && nwA9.NightBonusStrength == 0,
                    $"A9 Sunrise must strip exact 10 Night Str and preserve +3 external Str (got Str={snufferA9.Creature.GetPowerAmount<StrengthPower>()}, Night={nwA9.NightBonusStrength})");

                // T5: Dawn Stun -> 0 dmg
                hp = stateA9.Players[0].Creature.CurrentHp;
                await RunSnufferEnemyTurnAsync(stateA9, snufferA9);
                Assert(stateA9.Players[0].Creature.CurrentHp == hp, "A9 T5 DawnStun must deal 0 dmg");
                await AdvanceToPlayerTurnAndVerifyGloomAsync(stateA9, snufferA9, 0, "A9_T6");

                // T6: 15 Block, Weak-reduced floor((14 + 3) * 0.75) = floor(12.75) = 12 dmg
                hp = stateA9.Players[0].Creature.CurrentHp;
                await RunSnufferEnemyTurnAsync(stateA9, snufferA9);
                Assert(snufferA9.Creature.Block == 15, $"A9 T6 Block expected 15, got {snufferA9.Creature.Block}");
                Assert(hp - stateA9.Players[0].Creature.CurrentHp == 12, $"A9 T6 Weak dmg expected 12, got {hp - stateA9.Players[0].Creature.CurrentHp}");
                await AdvanceToPlayerTurnAndVerifyGloomAsync(stateA9, snufferA9, 0, "A9_T7");

                // T7: 14 + 3 = 17 dmg, +7 Night Str -> total 10 (Night=7)
                hp = stateA9.Players[0].Creature.CurrentHp;
                await RunSnufferEnemyTurnAsync(stateA9, snufferA9);
                Assert(hp - stateA9.Players[0].Creature.CurrentHp == 17, $"A9 T7 dmg expected 17, got {hp - stateA9.Players[0].Creature.CurrentHp}");
                Assert(snufferA9.Creature.GetPowerAmount<StrengthPower>() == 10 && nwA9.NightBonusStrength == 7, "A9 T7 Str mismatch");
                await AdvanceToPlayerTurnAndVerifyGloomAsync(stateA9, snufferA9, 3, "A9_T8");

                // T8: (7 + 10) * 2 = 34 dmg -> Second Sunrise strips exact 7 Night Str -> Str back to 3!
                hp = stateA9.Players[0].Creature.CurrentHp;
                await RunSnufferEnemyTurnAsync(stateA9, snufferA9);
                Assert(hp - stateA9.Players[0].Creature.CurrentHp == 34, $"A9 T8 dmg expected 34, got {hp - stateA9.Players[0].Creature.CurrentHp}");
                await AdvanceToPlayerTurnAndVerifyGloomAsync(stateA9, snufferA9, 0, "A9_T9_Sunrise");
                Assert(snufferA9.Creature.GetPowerAmount<StrengthPower>() == 3 && nwA9.NightBonusStrength == 0,
                    $"A9 T9 Sunrise Str mismatch: Str={snufferA9.Creature.GetPowerAmount<StrengthPower>()}, Night={nwA9.NightBonusStrength}");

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
        GD.Print("ThingsLanternSnuffer action regression: PASS");
    }
}
