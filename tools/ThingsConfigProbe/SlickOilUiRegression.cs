using System.Collections;
using System.Reflection;
using System.Text.RegularExpressions;
using Godot;
using HarmonyLib;
using MegaCrit.Sts2.Core.Assets;
using MegaCrit.Sts2.Core.Combat;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Context;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.Entities.Creatures;
using MegaCrit.Sts2.Core.Entities.Players;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.Helpers;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Models.Cards;
using MegaCrit.Sts2.Core.Models.Characters;
using MegaCrit.Sts2.Core.Models.Encounters;
using MegaCrit.Sts2.Core.Models.Monsters;
using MegaCrit.Sts2.Core.Multiplayer;
using MegaCrit.Sts2.Core.Multiplayer.Game;
using MegaCrit.Sts2.Core.Nodes;
using MegaCrit.Sts2.Core.Nodes.Audio;
using MegaCrit.Sts2.Core.Nodes.Cards;
using MegaCrit.Sts2.Core.Nodes.Cards.Holders;
using MegaCrit.Sts2.Core.Nodes.Combat;
using MegaCrit.Sts2.Core.Nodes.CommonUi;
using MegaCrit.Sts2.Core.Nodes.GodotExtensions;
using MegaCrit.Sts2.Core.Nodes.Pooling;
using MegaCrit.Sts2.Core.Nodes.Rooms;
using MegaCrit.Sts2.Core.Nodes.Screens.ScreenContext;
using MegaCrit.Sts2.Core.Rooms;
using MegaCrit.Sts2.Core.Runs;
using MegaCrit.Sts2.Core.Saves;
using MegaCrit.Sts2.Core.TestSupport;
using MegaCrit.Sts2.Core.Unlocks;
using STS2_Things.Potions;

internal static class SlickOilUiRegression
{
    private static NCombatRoom? _syntheticRoom;
    private static NGame? _syntheticGame;
    private static NControllerManager? _syntheticControllerManager;

    private static bool SupplySyntheticCombatRoom(ref NCombatRoom? __result)
    {
        __result = _syntheticRoom;
        return false;
    }

    private static bool SupplySyntheticGame(ref NGame? __result)
    {
        __result = _syntheticGame;
        return false;
    }

    private static bool SupplyNullInputManager(ref NInputManager? __result)
    {
        __result = null;
        return false;
    }

    private static bool SupplyNullRun(ref NRun? __result)
    {
        __result = null;
        return false;
    }

    private static bool SupplyNullHotkeyManager(ref NHotkeyManager? __result)
    {
        __result = null;
        return false;
    }

    private static bool SupplySyntheticControllerManager(ref NControllerManager? __result)
    {
        __result = _syntheticControllerManager;
        return false;
    }

    private static bool SkipWhenSyntheticRoom(NCombatRoom __instance)
    {
        return !ReferenceEquals(__instance, _syntheticRoom);
    }

    private static bool SkipWhenSyntheticGame(NGame __instance)
    {
        return !ReferenceEquals(__instance, _syntheticGame);
    }

    private static bool SkipButtonHotkeyWhenNoManager()
    {
        return NHotkeyManager.Instance != null;
    }

    private static bool SkipControllerButtonWhenNoInputManager()
    {
        return NInputManager.Instance != null;
    }

    private static bool SkipPlayQueueWhenNoActionQueue()
    {
        return RunManager.Instance.ActionQueueSet != null;
    }

    private static bool SkipActiveScreenUpdate()
    {
        return false;
    }

    private static bool SkipSfxWhenNoAudioManager()
    {
        return NAudioManager.Instance != null;
    }

    public static async System.Threading.Tasks.Task RunAsync(
        Node host,
        Action<CombatState, Player> activateCombat,
        Action deactivateCombat)
    {
        try { Godot.Bridge.ScriptManagerBridge.LookupScriptsInAssembly(typeof(ModelDb).Assembly); } catch (ArgumentException) { }
        EnsureCardPoolInitialized();
        if (!SaveManager.Instance.IsProfileInitialized)
            SaveManager.Instance.InitProfileId(1);
        SaveManager.Instance.InitProgressData();

        Player actor = Player.CreateForNewRun<Silent>(UnlockState.all, 1UL);
        RunState runState = RunState.CreateForTest([actor], seed: "SLICK_OIL_UI_PROBE");
        var room = new CombatRoom(ModelDb.Encounter<CultistsNormal>().ToMutable(), runState);
        runState.PushRoom(room);
        actor.ResetCombatState();
        room.CombatState.AddPlayer(actor);
        Creature enemy = room.CombatState.CreateCreature(
            ModelDb.Monster<DampCultist>().ToMutable(), CombatSide.Enemy, "slick_ui_enemy");
        room.CombatState.AddCreature(enemy);

        RunManager runManager = RunManager.Instance;
        PropertyInfo? stateProp = typeof(RunManager).GetProperty("State", BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic);
        PropertyInfo? netProp = typeof(RunManager).GetProperty(nameof(RunManager.NetService), BindingFlags.Instance | BindingFlags.Public);
        PropertyInfo? syncProp = typeof(RunManager).GetProperty(nameof(RunManager.PlayerChoiceSynchronizer), BindingFlags.Instance | BindingFlags.Public);
        PropertyInfo? stackProp = typeof(RunManager).GetProperty("CardSelectorStack", BindingFlags.Instance | BindingFlags.Public);
        object? prevState = stateProp?.GetValue(runManager);
        object? prevNet = netProp?.GetValue(runManager);
        object? prevSync = syncProp?.GetValue(runManager);
        object? prevStack = stackProp?.GetValue(runManager);
        var netService = new NetSingleplayerGameService();
        var choiceSync = new PlayerChoiceSynchronizer(netService, runState);

        bool prevTestMode = TestMode.IsOn;
        TestMode.IsOn = false;

        var viewport = new SubViewport
        {
            Size = new Vector2I(1920, 1080),
            Disable3D = true,
            RenderTargetUpdateMode = SubViewport.UpdateMode.Disabled,
        };
        NGame? syntheticGame = null;
        NCombatRoom? syntheticRoom = null;
        Control? sceneContainer = null;
        NCombatUi? combatUi = null;
        var harmony = new Harmony("ThingsConfigProbe.SlickOilUiRegression");

        try
        {
            stateProp?.SetValue(runManager, runState);
            netProp?.SetValue(runManager, netService);
            syncProp?.SetValue(runManager, choiceSync);
            if (stackProp != null)
            {
                stackProp.SetValue(runManager, Activator.CreateInstance(stackProp.PropertyType, [runState])!);
            }

            PreRegisterSceneTreeUids("res://scenes", "res://materials");

            host.AddChild(viewport);
            combatUi = InstantiateCombatUiFromRoom();

            syntheticGame = new NGame { Size = new Vector2(1920, 1080) };
            syntheticRoom = new NCombatRoom { Size = new Vector2(1920, 1080) };
            sceneContainer = new Control { Name = "CombatSceneContainer" };
            var combatVfxContainer = new Control { Name = "CombatVfxContainer" };
            var backVfxContainer = new Control { Name = "BackCombatVfxContainer" };
            syntheticRoom.AddChild(backVfxContainer);
            syntheticRoom.AddChild(sceneContainer);
            syntheticRoom.AddChild(combatVfxContainer);
            syntheticRoom.AddChild(combatUi);
            syntheticGame.AddChild(syntheticRoom);
            typeof(NCombatRoom).GetProperty(nameof(NCombatRoom.SceneContainer))!.SetValue(syntheticRoom, sceneContainer);
            typeof(NCombatRoom).GetProperty(nameof(NCombatRoom.CombatVfxContainer))!.SetValue(syntheticRoom, combatVfxContainer);
            typeof(NCombatRoom).GetProperty(nameof(NCombatRoom.BackCombatVfxContainer))!.SetValue(syntheticRoom, backVfxContainer);
            typeof(NCombatRoom).GetProperty(nameof(NCombatRoom.Ui))!.SetValue(syntheticRoom, combatUi);
            _syntheticGame = syntheticGame;
            _syntheticRoom = syntheticRoom;
            _syntheticControllerManager = new NControllerManager();

            harmony.Patch(
                AccessTools.PropertyGetter(typeof(NGame), nameof(NGame.Instance)),
                prefix: new HarmonyMethod(typeof(SlickOilUiRegression), nameof(SupplySyntheticGame)));
            harmony.Patch(
                AccessTools.PropertyGetter(typeof(NRun), nameof(NRun.Instance)),
                prefix: new HarmonyMethod(typeof(SlickOilUiRegression), nameof(SupplyNullRun)));
            harmony.Patch(
                AccessTools.Method(typeof(NGame), nameof(NGame._EnterTree)),
                prefix: new HarmonyMethod(typeof(SlickOilUiRegression), nameof(SkipWhenSyntheticGame)));
            harmony.Patch(
                AccessTools.PropertyGetter(typeof(NInputManager), nameof(NInputManager.Instance)),
                prefix: new HarmonyMethod(typeof(SlickOilUiRegression), nameof(SupplyNullInputManager)));
            harmony.Patch(
                AccessTools.PropertyGetter(typeof(NHotkeyManager), nameof(NHotkeyManager.Instance)),
                prefix: new HarmonyMethod(typeof(SlickOilUiRegression), nameof(SupplyNullHotkeyManager)));
            harmony.Patch(
                AccessTools.PropertyGetter(typeof(NControllerManager), nameof(NControllerManager.Instance)),
                prefix: new HarmonyMethod(typeof(SlickOilUiRegression), nameof(SupplySyntheticControllerManager)));
            harmony.Patch(
                AccessTools.Method(typeof(NGame), nameof(NGame._Ready)),
                prefix: new HarmonyMethod(typeof(SlickOilUiRegression), nameof(SkipWhenSyntheticGame)));
            harmony.Patch(
                AccessTools.Method(typeof(NGame), nameof(NGame._ExitTree)),
                prefix: new HarmonyMethod(typeof(SlickOilUiRegression), nameof(SkipWhenSyntheticGame)));
            var skipSyntheticGame = new HarmonyMethod(typeof(SlickOilUiRegression), nameof(SkipWhenSyntheticGame));
            foreach (MethodInfo nGameUiMethod in typeof(NGame).GetMethods(BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic))
            {
                if (nGameUiMethod.Name is "ScreenShake" or "DoHitStop" or "DoHitStopForNode")
                {
                    harmony.Patch(nGameUiMethod, prefix: skipSyntheticGame);
                }
            }
            harmony.Patch(
                AccessTools.PropertyGetter(typeof(NCombatRoom), nameof(NCombatRoom.Instance)),
                prefix: new HarmonyMethod(typeof(SlickOilUiRegression), nameof(SupplySyntheticCombatRoom)));
            harmony.Patch(
                AccessTools.Method(typeof(NCombatRoom), nameof(NCombatRoom._Ready)),
                prefix: new HarmonyMethod(typeof(SlickOilUiRegression), nameof(SkipWhenSyntheticRoom)));
            harmony.Patch(
                AccessTools.Method(typeof(NCombatRoom), nameof(NCombatRoom._ExitTree)),
                prefix: new HarmonyMethod(typeof(SlickOilUiRegression), nameof(SkipWhenSyntheticRoom)));
            var skipHotkeys = new HarmonyMethod(typeof(SlickOilUiRegression), nameof(SkipButtonHotkeyWhenNoManager));
            foreach (MethodInfo hotkeyMethod in typeof(NButton).GetMethods(BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic))
            {
                if (hotkeyMethod.Name is "RegisterHotkeys" or "UnregisterHotkeys")
                {
                    harmony.Patch(hotkeyMethod, prefix: skipHotkeys);
                }
            }
            harmony.Patch(
                AccessTools.Method(typeof(NButton), "UpdateControllerButton"),
                prefix: new HarmonyMethod(typeof(SlickOilUiRegression), nameof(SkipControllerButtonWhenNoInputManager)));
            harmony.Patch(
                AccessTools.Method(typeof(NCardPlayQueue), nameof(NCardPlayQueue._Ready)),
                prefix: new HarmonyMethod(typeof(SlickOilUiRegression), nameof(SkipPlayQueueWhenNoActionQueue)));
            harmony.Patch(
                AccessTools.Method(typeof(NCardPlayQueue), nameof(NCardPlayQueue._ExitTree)),
                prefix: new HarmonyMethod(typeof(SlickOilUiRegression), nameof(SkipPlayQueueWhenNoActionQueue)));
            harmony.Patch(
                AccessTools.Method(typeof(ActiveScreenContext), nameof(ActiveScreenContext.Update)),
                prefix: new HarmonyMethod(typeof(SlickOilUiRegression), nameof(SkipActiveScreenUpdate)));
            var skipSfx = new HarmonyMethod(typeof(SlickOilUiRegression), nameof(SkipSfxWhenNoAudioManager));
            foreach (MethodInfo sfxMethod in typeof(SfxCmd).GetMethods(BindingFlags.Public | BindingFlags.Static))
            {
                harmony.Patch(sfxMethod, prefix: skipSfx);
            }

            viewport.AddChild(syntheticGame);
            activateCombat(room.CombatState, actor);
            NetCombatCardDb.Instance.StartCombat(room.CombatState.Players);
            combatUi.Activate(room.CombatState);
            await WaitFramesAsync(host, 2);

            NPlayerHand hand = combatUi.Hand;
            FieldInfo selectedContainerField = typeof(NPlayerHand).GetField(
                "_selectedHandCardContainer", BindingFlags.Instance | BindingFlags.NonPublic)!;
            FieldInfo selectedCardsField = typeof(NPlayerHand).GetField(
                "_selectedCards", BindingFlags.Instance | BindingFlags.NonPublic)!;
            FieldInfo completionSourceField = typeof(NPlayerHand).GetField(
                "_selectionCompletionSource", BindingFlags.Instance | BindingFlags.NonPublic)!;
            MethodInfo selectCardMethod = typeof(NPlayerHand).GetMethod(
                "SelectCardInSimpleMode", BindingFlags.Instance | BindingFlags.NonPublic)!;
            MethodInfo confirmMethod = typeof(NPlayerHand).GetMethod(
                "OnSelectModeConfirmButtonPressed", BindingFlags.Instance | BindingFlags.NonPublic)!;
            NSelectedHandCardContainer selectedContainer = (NSelectedHandCardContainer)selectedContainerField.GetValue(hand)!;
            List<CardModel> selectedCards = (List<CardModel>)selectedCardsField.GetValue(hand)!;

            // Populate hand [s1, d1, keepCard] + Draw [drawA, drawB, drawC].
            CardModel s1 = room.CombatState.CreateCard<StrikeSilent>(actor);
            CardModel d1 = room.CombatState.CreateCard<DefendSilent>(actor);
            CardModel keepCard = room.CombatState.CreateCard<StrikeSilent>(actor);
            CardModel drawA = room.CombatState.CreateCard<DefendSilent>(actor);
            CardModel drawB = room.CombatState.CreateCard<StrikeSilent>(actor);
            CardModel drawC = room.CombatState.CreateCard<DefendSilent>(actor);
            await CardPileCmd.Add(s1, PileType.Hand, skipVisuals: false);
            await CardPileCmd.Add(d1, PileType.Hand, skipVisuals: false);
            await CardPileCmd.Add(keepCard, PileType.Hand, skipVisuals: false);
            await CardPileCmd.Add(drawA, PileType.Draw, skipVisuals: true);
            await CardPileCmd.Add(drawB, PileType.Draw, skipVisuals: true);
            await CardPileCmd.Add(drawC, PileType.Draw, skipVisuals: true);
            await WaitFramesAsync(host, 2);
            AssertHandIntegrity(hand, selectedContainer, actor, "initial setup");

            // Case 1: Select s1 + d1 for Sly (Step 1), then verify both return to hand for Step 2 and discard BOTH via Sly.
            int enemyHpBefore = enemy.CurrentHp;
            PotionModel oil1 = ModelDb.Potion<ThingsSlickOil>().ToMutable();
            await PotionCmd.TryToProcure(oil1, actor);
            Task useTask1 = oil1.OnUseWrapper(new BlockingPlayerChoiceContext(), actor.Creature);

            await WaitUntilAsync(host,
                () => hand.CurrentMode == NPlayerHand.Mode.SimpleSelect && completionSourceField.GetValue(hand) != null,
                "Step 1 (Sly selection) did not open.", useTask1);

            SelectInHand(hand, selectCardMethod, s1);
            SelectInHand(hand, selectCardMethod, d1);
            AssertCondition(selectedCards.Count == 2, $"Step 1 selected_count expected 2, got {selectedCards.Count}.");
            ConfirmSelection(hand, confirmMethod);

            await WaitUntilAsync(host,
                () => hand.CurrentMode == NPlayerHand.Mode.SimpleSelect && completionSourceField.GetValue(hand) != null,
                "Step 2 (discard selection) did not open after Step 1 confirm.", useTask1);
            await WaitFramesAsync(host, 2);

            AssertCondition(selectedContainer.Holders.All(h => h.IsQueuedForDeletion()),
                $"Step 1 cards remained trapped in SelectedHandCardContainer when Step 2 opened (count={selectedContainer.Holders.Count(h => !h.IsQueuedForDeletion())}).");
            AssertCondition(selectedCards.Count == 0,
                $"Expected empty _selectedCards at start of Step 2, got {selectedCards.Count}.");
            AssertCondition(s1.IsSlyThisTurn && d1.IsSlyThisTurn,
                "Step 1 cards must both have IsSlyThisTurn before Step 2 opens.");
            AssertHandIntegrity(hand, selectedContainer, actor, "Step 2 open after Step 1 Sly");

            SelectInHand(hand, selectCardMethod, s1);
            SelectInHand(hand, selectCardMethod, d1);
            AssertCondition(selectedCards.Count == 2, $"Step 2 selected_count expected 2, got {selectedCards.Count}.");
            ConfirmSelection(hand, confirmMethod);

            await AwaitTaskWithFramesAsync(host, useTask1);
            await WaitFramesAsync(host, 3);

            AssertCondition(actor.Creature.Block == 5,
                $"Expected Sly-discarded DefendSilent to grant 5 Block, got {actor.Creature.Block}.");
            AssertCondition(enemy.CurrentHp < enemyHpBefore,
                $"Expected Sly-discarded StrikeSilent to damage enemy ({enemyHpBefore} -> {enemy.CurrentHp}).");
            AssertCondition(PileType.Hand.GetPile(actor).Cards.Count == 3,
                $"Expected 3 cards in hand after discarding 2 and drawing 2, got {PileType.Hand.GetPile(actor).Cards.Count}.");
            AssertCondition(PileType.Discard.GetPile(actor).Cards.Contains(s1) &&
                            PileType.Discard.GetPile(actor).Cards.Contains(d1),
                "Discarded Sly cards should end in DiscardPile.");
            AssertHandIntegrity(hand, selectedContainer, actor, "after Case 1 completion");

            // Case 2: Step 1 selects keepCard, Step 2 selects a DIFFERENT card (non-Sly), verifying no holder duplication.
            List<CardModel> handBeforeCase2 = PileType.Hand.GetPile(actor).Cards.ToList();
            CardModel slyKeep = handBeforeCase2.First(c => !c.IsSlyThisTurn && !c.Keywords.Contains(CardKeyword.Unplayable));
            CardModel otherDiscard = handBeforeCase2.First(c => c != slyKeep);

            PotionModel oil2 = ModelDb.Potion<ThingsSlickOil>().ToMutable();
            await PotionCmd.TryToProcure(oil2, actor);
            Task useTask2 = oil2.OnUseWrapper(new BlockingPlayerChoiceContext(), actor.Creature);

            await WaitUntilAsync(host, () => hand.CurrentMode == NPlayerHand.Mode.SimpleSelect,
                "Case 2 Step 1 did not open.", useTask2);
            SelectInHand(hand, selectCardMethod, slyKeep);
            ConfirmSelection(hand, confirmMethod);

            await WaitUntilAsync(host, () => hand.CurrentMode == NPlayerHand.Mode.SimpleSelect,
                "Case 2 Step 2 did not open.", useTask2);
            await WaitFramesAsync(host, 2);
            AssertCondition(selectedContainer.Holders.All(h => h.IsQueuedForDeletion()),
                "Case 2 Step 1 card stayed trapped in SelectedHandCardContainer during Step 2.");
            AssertHandIntegrity(hand, selectedContainer, actor, "Case 2 Step 2 open");

            SelectInHand(hand, selectCardMethod, otherDiscard);
            ConfirmSelection(hand, confirmMethod);
            await AwaitTaskWithFramesAsync(host, useTask2);
            await WaitFramesAsync(host, 3);
            AssertCondition(PileType.Discard.GetPile(actor).Cards.Contains(otherDiscard),
                "Case 2 otherDiscard should be in DiscardPile.");
            AssertHandIntegrity(hand, selectedContainer, actor, "after Case 2 non-Sly discard");

            // Case 3: Step 1 selects a card, Step 2 confirms 0 cards selected -> clean return without duplicate holders.
            CardModel slyOnly = PileType.Hand.GetPile(actor).Cards
                .First(c => !c.IsSlyThisTurn && !c.Keywords.Contains(CardKeyword.Unplayable));
            PotionModel oil3 = ModelDb.Potion<ThingsSlickOil>().ToMutable();
            await PotionCmd.TryToProcure(oil3, actor);
            Task useTask3 = oil3.OnUseWrapper(new BlockingPlayerChoiceContext(), actor.Creature);

            await WaitUntilAsync(host, () => hand.CurrentMode == NPlayerHand.Mode.SimpleSelect,
                "Case 3 Step 1 did not open.", useTask3);
            SelectInHand(hand, selectCardMethod, slyOnly);
            ConfirmSelection(hand, confirmMethod);

            await WaitUntilAsync(host, () => hand.CurrentMode == NPlayerHand.Mode.SimpleSelect,
                "Case 3 Step 2 did not open.", useTask3);
            await WaitFramesAsync(host, 2);
            ConfirmSelection(hand, confirmMethod); // 0 cards selected to discard
            await AwaitTaskWithFramesAsync(host, useTask3);
            await WaitFramesAsync(host, 3);
            AssertHandIntegrity(hand, selectedContainer, actor, "after Case 3 zero-discard confirm");
        }
        finally
        {
            typeof(NetCombatCardDb).GetMethod("OnCombatEnded", BindingFlags.Instance | BindingFlags.NonPublic)
                ?.Invoke(NetCombatCardDb.Instance, [room]);
            deactivateCombat();
            stateProp?.SetValue(runManager, prevState);
            netProp?.SetValue(runManager, prevNet);
            syncProp?.SetValue(runManager, prevSync);
            stackProp?.SetValue(runManager, prevStack);
            choiceSync.Dispose();
            TestMode.IsOn = prevTestMode;
            if (combatUi != null && GodotObject.IsInstanceValid(combatUi) && combatUi.GetParent() == null)
                combatUi.Free();
            combatUi = null;
            sceneContainer = null;
            syntheticRoom = null;
            syntheticGame = null;
            if (GodotObject.IsInstanceValid(viewport))
            {
                viewport.GetParent()?.RemoveChild(viewport);
                viewport.Free();
            }
            _syntheticRoom = null;
            _syntheticGame = null;
            _syntheticControllerManager?.Free();
            _syntheticControllerManager = null;
            harmony.UnpatchAll("ThingsConfigProbe.SlickOilUiRegression");
            await CleanupPoolsAndAssetsAsync(host);
        }
    }

    private static NCombatUi InstantiateCombatUiFromRoom()
    {
        PackedScene combatRoomScene = ResourceLoader.Load<PackedScene>("res://scenes/rooms/combat_room.tscn")
            ?? throw new InvalidOperationException("Failed to load res://scenes/rooms/combat_room.tscn.");
        NCombatRoom roomTemplate = combatRoomScene.Instantiate<NCombatRoom>(PackedScene.GenEditState.Disabled);
        NCombatUi combatUi = roomTemplate.GetNode<NCombatUi>("%CombatUi");
        roomTemplate.RemoveChild(combatUi);
        roomTemplate.Free();
        return combatUi;
    }

    private static void PreRegisterSceneTreeUids(params string[] roots)
    {
        var extRegex = new Regex(@"\[ext_resource[^\]]*\]", RegexOptions.Singleline);
        var uidRegex = new Regex(@"uid=""(uid://[^""]+)""");
        var pathRegex = new Regex(@"path=""(res://[^""]+)""");

        var visited = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        var queue = new Queue<string>();

        void EnqueueResource(string path)
        {
            if ((path.EndsWith(".tscn", StringComparison.OrdinalIgnoreCase) ||
                 path.EndsWith(".tres", StringComparison.OrdinalIgnoreCase) ||
                 path.EndsWith(".material", StringComparison.OrdinalIgnoreCase)) &&
                visited.Add(path))
            {
                queue.Enqueue(path);
            }
        }

        void EnqueueDirectory(string dirPath)
        {
            using Godot.DirAccess? dir = Godot.DirAccess.Open(dirPath);
            if (dir == null)
                return;
            dir.ListDirBegin();
            while (true)
            {
                string entry = dir.GetNext();
                if (string.IsNullOrEmpty(entry))
                    break;
                if (entry.StartsWith('.'))
                    continue;
                string full = $"{dirPath.TrimEnd('/')}/{entry}";
                if (dir.CurrentIsDir())
                    EnqueueDirectory(full);
                else
                    EnqueueResource(full);
            }
            dir.ListDirEnd();
        }

        foreach (string root in roots)
        {
            if (root.Contains('.'))
                EnqueueResource(root);
            else
                EnqueueDirectory(root);
        }

        while (queue.Count > 0)
        {
            string scenePath = queue.Dequeue();
            if (!Godot.FileAccess.FileExists(scenePath))
                continue;

            using Godot.FileAccess? file = Godot.FileAccess.Open(scenePath, Godot.FileAccess.ModeFlags.Read);
            if (file == null)
                continue;

            string text = file.GetAsText();
            foreach (Match extMatch in extRegex.Matches(text))
            {
                string tag = extMatch.Value;
                Match uidMatch = uidRegex.Match(tag);
                Match pathMatch = pathRegex.Match(tag);
                if (!uidMatch.Success || !pathMatch.Success)
                    continue;

                string uidStr = uidMatch.Groups[1].Value;
                string resPath = pathMatch.Groups[1].Value;
                long uidId = ResourceUid.TextToId(uidStr);
                if (uidId != ResourceUid.InvalidId && !ResourceUid.HasId(uidId))
                {
                    ResourceUid.AddId(uidId, resPath);
                }

                EnqueueResource(resPath);
            }
        }
    }

    private static async Task CleanupPoolsAndAssetsAsync(Node host)
    {
        await WaitFramesAsync(host, 2);

        FieldInfo? poolsField = typeof(NodePool).GetField("_pools", BindingFlags.Static | BindingFlags.NonPublic);
        if (poolsField?.GetValue(null) is IDictionary pools)
        {
            foreach (object poolObj in pools.Values)
            {
                Type poolType = poolObj.GetType();
                if (poolType.GetField("_freeObjects", BindingFlags.Instance | BindingFlags.NonPublic)?.GetValue(poolObj) is IList freeList)
                {
                    foreach (object item in freeList)
                    {
                        if (item is Node n && GodotObject.IsInstanceValid(n))
                        {
                            n.GetParent()?.RemoveChild(n);
                            n.Free();
                        }
                    }
                    freeList.Clear();
                }
                if (poolType.GetField("_usedObjects", BindingFlags.Instance | BindingFlags.NonPublic)?.GetValue(poolObj) is IEnumerable usedSet)
                {
                    foreach (object item in usedSet.Cast<object>().ToArray())
                    {
                        if (item is Node n && GodotObject.IsInstanceValid(n))
                        {
                            n.GetParent()?.RemoveChild(n);
                            n.Free();
                        }
                    }
                    poolType.GetField("_usedObjects", BindingFlags.Instance | BindingFlags.NonPublic)?
                        .PropertyTypeOrClear(usedSet);
                }
            }
            pools.Clear();
        }

        PreloadManager.Cache.UnloadMissedCacheAssets();
        await WaitFramesAsync(host, 2);

        FieldInfo? cacheField = typeof(AssetCache).GetField("_cache", BindingFlags.Instance | BindingFlags.NonPublic);
        if (cacheField?.GetValue(PreloadManager.Cache) is IDictionary cacheDict)
        {
            foreach (object? val in cacheDict.Values.Cast<object?>().ToArray())
            {
                if (val is Resource res && val is not AtlasTexture && GodotObject.IsInstanceValid(res))
                {
                    res.Dispose();
                }
            }
            cacheDict.Clear();
        }

        await WaitFramesAsync(host, 2);
        GC.Collect();
        GC.WaitForPendingFinalizers();
        GC.Collect();
        await WaitFramesAsync(host, 1);
    }

    private static void PropertyTypeOrClear(this FieldInfo field, object target)
    {
        field.FieldType.GetMethod("Clear")?.Invoke(target, null);
    }

    private static void EnsureCardPoolInitialized()
    {
        FieldInfo? poolsField = typeof(NodePool).GetField("_pools", BindingFlags.Static | BindingFlags.NonPublic);
        if (poolsField?.GetValue(null) is IDictionary pools && !pools.Contains(typeof(NCard)))
        {
            NodePool.Init<NCard>("res://scenes/cards/card.tscn", 0);
        }
    }

    private static void SelectInHand(NPlayerHand hand, MethodInfo selectCardMethod, CardModel card)
    {
        NHandCardHolder? holder = hand.CardHolderContainer.GetChildren()
            .OfType<NHandCardHolder>()
            .FirstOrDefault(h => !h.IsQueuedForDeletion() && h.CardNode?.Model == card);
        AssertCondition(holder != null,
            $"Card {card.Id.Entry} was missing from CardHolderContainer and could not be selected in hand.");
        selectCardMethod.Invoke(hand, [holder!]);
    }

    private static void ConfirmSelection(NPlayerHand hand, MethodInfo confirmMethod)
    {
        confirmMethod.Invoke(hand, [null!]);
    }

    private static void AssertHandIntegrity(
        NPlayerHand hand,
        NSelectedHandCardContainer selectedContainer,
        Player actor,
        string stage)
    {
        List<CardModel> modelCards = PileType.Hand.GetPile(actor).Cards.ToList();
        List<NHandCardHolder> holders = hand.CardHolderContainer.GetChildren()
            .OfType<NHandCardHolder>()
            .Where(h => !h.IsQueuedForDeletion())
            .ToList();
        List<NSelectedHandCardHolder> straySelected = selectedContainer.Holders
            .Where(h => !h.IsQueuedForDeletion())
            .ToList();

        AssertCondition(straySelected.Count == 0,
            $"[{stage}] Expected 0 live holders in SelectedHandCardContainer, got {straySelected.Count}.");
        AssertCondition(holders.Count == modelCards.Count,
            $"[{stage}] Hand UI/model count mismatch: holder_count={holders.Count}, model_count={modelCards.Count}.");
        foreach (NHandCardHolder holder in holders)
        {
            AssertCondition(holder.CardNode != null && holder.CardNode.GetParent() == holder,
                $"[{stage}] Found empty/orphan NHandCardHolder '{holder.Name}' in CardHolderContainer.");
        }
        HashSet<CardModel> uiModels = holders.Select(h => h.CardNode!.Model!).ToHashSet();
        AssertCondition(uiModels.Count == modelCards.Count && modelCards.All(uiModels.Contains),
            $"[{stage}] Hand holder models do not form a 1:1 bijection with PileType.Hand.");
    }

    private static async Task WaitUntilAsync(Node host, Func<bool> condition, string failureMessage, Task? watchedTask = null)
    {
        for (int i = 0; i < 600; i++)
        {
            if (watchedTask != null && watchedTask.IsCompleted)
            {
                await watchedTask;
                if (condition())
                    return;
                throw new InvalidOperationException($"{failureMessage} (watched task completed early without entering state)");
            }
            if (condition())
                return;
            await WaitFramesAsync(host, 1);
        }
        throw new InvalidOperationException(failureMessage);
    }

    private static async Task AwaitTaskWithFramesAsync(Node host, Task task)
    {
        for (int i = 0; i < 600; i++)
        {
            if (task.IsCompleted)
            {
                await task;
                return;
            }
            await WaitFramesAsync(host, 1);
        }
        throw new TimeoutException("Timed out waiting for Slick Oil OnUseWrapper task to finish.");
    }

    private static async Task WaitFramesAsync(Node host, int count)
    {
        for (int i = 0; i < count; i++)
        {
            await host.ToSignal(host.GetTree(), SceneTree.SignalName.ProcessFrame);
        }
    }

    private static void AssertCondition(bool condition, string message)
    {
        if (!condition)
            throw new InvalidOperationException("SlickOilUiRegression: " + message);
    }
}
