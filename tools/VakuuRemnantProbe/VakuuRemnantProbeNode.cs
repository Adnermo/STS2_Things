using System.Reflection;
using System.Runtime.Loader;
using Godot;
using HarmonyLib;
using MegaCrit.Sts2.Core.Bindings.MegaSpine;
using MegaCrit.Sts2.Core.Combat;
using MegaCrit.Sts2.Core.Combat.History.Entries;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Context;
using MegaCrit.Sts2.Core.Entities.Ascension;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.Entities.Creatures;
using MegaCrit.Sts2.Core.Entities.Multiplayer;
using MegaCrit.Sts2.Core.Entities.Players;
using MegaCrit.Sts2.Core.Entities.Relics;
using MegaCrit.Sts2.Core.GameActions;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.Helpers.Models;
using MegaCrit.Sts2.Core.Hooks;
using MegaCrit.Sts2.Core.HoverTips;
using MegaCrit.Sts2.Core.Localization;
using MegaCrit.Sts2.Core.Map;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Models.Acts;
using MegaCrit.Sts2.Core.Models.CardPools;
using MegaCrit.Sts2.Core.Models.Cards;
using MegaCrit.Sts2.Core.Models.Characters;
using MegaCrit.Sts2.Core.Models.Powers;
using MegaCrit.Sts2.Core.Models.Relics;
using MegaCrit.Sts2.Core.MonsterMoves.Intents;
using MegaCrit.Sts2.Core.Multiplayer;
using MegaCrit.Sts2.Core.Nodes.Cards;
using MegaCrit.Sts2.Core.Rooms;
using MegaCrit.Sts2.Core.Runs;
using MegaCrit.Sts2.Core.Saves;
using MegaCrit.Sts2.Core.TestSupport;
using MegaCrit.Sts2.Core.Unlocks;
using MegaCrit.Sts2.Core.ValueProps;
using STS2_Things.Acts;
using STS2_Things.Cards;
using STS2_Things.Config;
using STS2_Things.Encounters;
using STS2_Things.Events;
using STS2_Things.Monsters;
using STS2_Things.Platform;
using STS2_Things.Powers;

public partial class VakuuRemnantProbeNode : Node
{
    private static readonly ThrowingPlayerChoiceContext Choice = new();
    private static int _checks;
    private string _root = null!;

    private sealed record Fixture(
        RunState Run,
        CombatRoom Room,
        List<Player> Players,
        ThingsVakuuRemnantElite Encounter,
        List<ThingsVakuuRemnant> Hands)
    {
        public CombatState State => Room.CombatState!;
        public Player Player => Players[0];
        public ThingsVakuuRemnant Hand => Hands[0];
    }

    public override void _Ready()
    {
        AssemblyLoadContext.Default.Resolving += ResolveRuntimeDependency;
        _ = RunProbe();
    }

    private async Task RunProbe()
    {
        try
        {
            _root = Path.GetFullPath(Path.Combine(ProjectSettings.GlobalizePath("res://"), "../.."));
            TestMode.TurnOnInternal();

            string? gamePck = System.Environment.GetEnvironmentVariable("THINGS_PROBE_GAME_PCK")
                ?? "D:/Steam/steamapps/common/Slay the Spire 2/SlayTheSpire2.pck";
            if (File.Exists(gamePck))
            {
                Assert(ProjectSettings.LoadResourcePack(gamePck), "Vanilla SlayTheSpire2.pck mounts.");
            }

#if STS2_V111_1
            const string defaultTarget = "v111.1";
#else
            const string defaultTarget = "v115.0";
#endif
            string pack = System.Environment.GetEnvironmentVariable("THINGS_PROBE_PCK")
                ?? new[]
                {
                    Path.Combine(_root, $"build/{defaultTarget}/STS2_Things.pck"),
                    Path.Combine(_root, "build/v115.0/STS2_Things.pck"),
                    Path.Combine(_root, "build/v111.1/STS2_Things.pck"),
                    Path.Combine(_root, "build/unified/STS2_Things.pck"),
                }.FirstOrDefault(File.Exists)
                ?? Path.Combine(_root, $"build/{defaultTarget}/STS2_Things.pck");
            Assert(File.Exists(pack), $"Mod PCK exists at {pack}");
            Assert(ProjectSettings.LoadResourcePack(pack), "Shipping mod PCK mounts.");

            SaveManager.Instance.InitSettingsDataForTest();
            SaveManager.Instance.InitPrefsDataForTest();
            SaveManager.Instance.SettingsSave.Language = "eng";
            LocManager.Initialize();
            InitializeModelDb();
            LocManager.Initialize();

            CheckCatalogAssetsAndLocalization();

            if (System.Environment.GetEnvironmentVariable("THINGS_VAKUU_RENDER_SHEET") == "1")
            {
                await RenderAllCardsPreviewPngs();
                DeactivateSyntheticCombat();
                GD.Print("VakuuRemnant card sheet render: PASS");
                GetTree().Quit(0);
                return;
            }

            await CheckSoloAndMultiplayerScalingAndStances();
            await CheckNameOverrideAndTeardown();
            await CheckVakuuTurnFlowEndTurnLockAndComposedIntents();
            await CheckAllTwelveCommandCardsAndFumble();
            await CheckEightNewMonsterIntentCards();
            await CheckSevenNewDefenseAndTradeoffCards();
            await CheckMultiplayerStanceBonusesDeadHandFallbackAndFeedVakuu();
            await CheckMultiplayerInverseCardScaling();
            await CheckRelicAndPowerCompatibility();
            await CheckAscensionNineCommandScaling();
            await CheckInstinctiveBacklashAndLivePreview();
            await CheckInstinctiveBacklashOstyInterceptionAndIntangible();
            await CheckAbruptDeckEvent();
            await CheckSurrenderAndStunSkipMonsterPhase();
            await CheckOrbitPowerIsolation();
            await CheckCostAndShouldPlayIsolation();
            await CheckPhase2EnergyGainRedirectionAndCommandScope();
            await CheckShuffleHandEmptyDiscardAndResultLocationIsolation();
            await CheckCombatHistoryIsolation();
            await CheckDebuffApplierIsolation();
            await CheckMultiplayerPhase1IsolationDuringTeammatePhase2();
            await CheckScheme1ABacklashQuotaAndNoJumpscare();
            await CheckWhisperingEarringRunsBeforePhase1();
            await CheckGhostHandDeathMidPhase1ExitsCleanly();
            await CheckPaelsEyeExtraTurnRoundNumberGating();
            await CheckPhase2VulnerableDurationAndTurnEndSafetyNet();
            await CheckHarmonyPrefixPriorityAndPairedStateModCompatibility();
            await CheckPhase1EndTurnAndAutoPlayDefensiveGuards();

            DeactivateSyntheticCombat();
            GD.Print($"VakuuRemnant probe: PASS ({_checks} assertions)");
            GetTree().Quit(0);
        }
        catch (Exception ex)
        {
            GD.PushError(ex.ToString());
            GetTree().Quit(1);
        }
    }

    private static void Assert([System.Diagnostics.CodeAnalysis.DoesNotReturnIf(false)] bool condition, string message)
    {
        if (!condition)
            throw new InvalidOperationException("ASSERT FAILED: " + message);
        _checks++;
    }

    private static Task<Fixture> CreateScenario(int players = 1, int ascension = 0, string seed = "vakuu-probe") =>
        CreateScenario<Ironclad>(players, ascension, seed);

    private static async Task<Fixture> CreateScenario<TCharacter>(int players = 1, int ascension = 0, string seed = "vakuu-probe")
        where TCharacter : CharacterModel
    {
        DeactivateSyntheticCombat();
        var party = Enumerable.Range(1, players)
            .Select(i => Player.CreateForNewRun<TCharacter>(UnlockState.all, (ulong)i))
            .ToList();
        var run = ProbeRuntimeApi.CreateForNewRun(
            party,
            ActModel.GetDefaultList().Select(a => a.ToMutable()).ToList(),
            [],
            GameMode.Standard,
            ascension,
            seed);
        run.CurrentActIndex = 2; // Act 3 (Glory)

        typeof(RunManager).GetProperty("State", BindingFlags.NonPublic | BindingFlags.Instance)!
            .SetValue(RunManager.Instance, run);
        typeof(RunManager).GetProperty("AscensionManager")!
            .SetValue(RunManager.Instance, ProbeRuntimeApi.Ascension(ascension));
        typeof(RunManager).GetProperty("NetService")!
            .SetValue(RunManager.Instance, new NetSingleplayerGameService());
        var actionQueueSet = new ActionQueueSet(party);
        typeof(RunManager).GetProperty("ActionQueueSet")!
            .SetValue(RunManager.Instance, actionQueueSet);
        typeof(RunManager).GetProperty("ActionExecutor")!
            .SetValue(RunManager.Instance, new ActionExecutor(actionQueueSet));
        CombatManager.Instance.History.Clear();

        var encounter = (ThingsVakuuRemnantElite)ModelDb.Encounter<ThingsVakuuRemnantElite>().ToMutable();
        run.AppendToMapPointHistory(MapPointType.Elite, RoomType.Elite, encounter.Id);
        var room = new CombatRoom(encounter, run);
        run.PushRoom(room);

        foreach (Player p in party)
        {
            p.ResetCombatState();
            room.CombatState.AddPlayer(p);
            p.PopulateCombatState(run.Rng.Shuffle, room.CombatState);
        }

        NetCombatCardDb.Instance.StartCombat(party);

        encounter.GenerateMonstersWithSlots(run);
        var hands = new List<ThingsVakuuRemnant>();
        foreach (var (m, slot) in encounter.MonstersWithSlots)
        {
            Creature enemy = room.CombatState.CreateCreature(m, CombatSide.Enemy, slot);
            room.CombatState.AddCreature(enemy);
            m.SetUpForCombat();
            m.RollMove(party.Select(p => p.Creature));
            hands.Add((ThingsVakuuRemnant)m);
        }

        room.CombatState.CurrentSide = CombatSide.Player;
        ActivateSyntheticCombat(room.CombatState);
        await Hook.BeforeCombatStart(run, room.CombatState);

        return new Fixture(run, room, party, encounter, hands);
    }

    private void CheckCatalogAssetsAndLocalization()
    {
        var encounter = ModelDb.Encounter<ThingsVakuuRemnantElite>();
        var monster = ModelDb.Monster<ThingsVakuuRemnant>();
        var proxyPower = ModelDb.Power<ThingsVakuuProxyPower>();
        var stancePower = ModelDb.Power<ThingsVakuuHandStancePower>();
        var tokenPool = ModelDb.CardPool<TokenCardPool>();

        Assert(encounter.RoomType == RoomType.Elite, "Encounter is Elite.");
        Assert(encounter.HasScene, "Encounter has custom Godot scene.");
        Assert(encounter.Slots.SequenceEqual(["hand_0", "hand_1", "hand_2", "hand_3"]), "Encounter declares 4 hand slots.");

        // Per user decision A1: NOT injected into vanilla Act 3 Glory pool.
        var glory = ModelDb.Act<Glory>();
        Assert(!glory.AllEncounters.Any(e => e is ThingsVakuuRemnantElite),
            "ThingsVakuuRemnantElite is NOT injected into vanilla Glory pool yet.");

        Type[] expectedCardTypes =
        [
            typeof(ThingsVakuuCasualSwipe),
            typeof(ThingsVakuuCardFlurry),
            typeof(ThingsVakuuGuardedStrike),
            typeof(ThingsVakuuDeckSlam),
            typeof(ThingsVakuuStackedWall),
            typeof(ThingsVakuuDrawPower),
            typeof(ThingsVakuuDemonWhisper),
            typeof(ThingsVakuuSlipBurns),
            typeof(ThingsVakuuCardStorm),
            typeof(ThingsVakuuSiphonVitality),
            typeof(ThingsVakuuThornedDeck),
            typeof(ThingsVakuuSealedWard),
            typeof(ThingsVakuuGildedBinding),
            typeof(ThingsVakuuForbiddenRitual),
            typeof(ThingsVakuuInkMire),
            typeof(ThingsVakuuDazeCascade),
            typeof(ThingsVakuuThrottleFlow),
            typeof(ThingsVakuuSlackGrip),
            typeof(ThingsVakuuExposeFlaw),
            typeof(ThingsVakuuFeedVakuu),
            typeof(ThingsVakuuFoldedBulwark),
            typeof(ThingsVakuuIronboundStack),
            typeof(ThingsVakuuScorchedSurge),
            typeof(ThingsVakuuBrittleBastion),
            typeof(ThingsVakuuOverdrawSurge),
            typeof(ThingsVakuuCoiledRestraint),
            typeof(ThingsVakuuShatteredPact),
            typeof(ThingsVakuuLendEnergy),
        ];

        var tokenCardTypes = tokenPool.AllCards.Select(c => c.GetType()).ToHashSet();
        foreach (Type cardType in expectedCardTypes)
        {
            Assert(tokenCardTypes.Contains(cardType), $"{cardType.Name} is registered in TokenCardPool.");
            CardModel card = tokenPool.AllCards.First(c => c.GetType() == cardType);
            Assert(card.MaxUpgradeLevel == 0, $"{cardType.Name} cannot upgrade.");
            Assert(!card.CanBeGeneratedInCombat, $"{cardType.Name} cannot be randomly generated.");
            Assert(ResourceLoader.Exists(card.PortraitPath), $"{cardType.Name} portrait exists: {card.PortraitPath}");
            Texture2D? tex = ResourceLoader.Load<Texture2D>(card.PortraitPath);
            Assert(tex != null && tex.GetWidth() == 1000 && tex.GetHeight() == 760,
                $"{cardType.Name} portrait loads at 1000x760 (got {tex?.GetWidth()}x{tex?.GetHeight()}).");
        }

        // Power icons
        foreach (PowerModel p in new PowerModel[] { proxyPower, stancePower })
        {
            Assert(ResourceLoader.Exists(p.ResolvedBigIconPath), $"{p.Id.Entry} big icon exists: {p.ResolvedBigIconPath}");
            Texture2D? big = ResourceLoader.Load<Texture2D>(p.ResolvedBigIconPath);
            Assert(big != null && big.GetWidth() == 256 && big.GetHeight() == 256,
                $"{p.Id.Entry} big icon is 256x256.");
            string atlasTres = $"res://images/atlases/power_atlas.sprites/{p.Id.Entry.ToLowerInvariant()}.tres";
            Assert(ResourceLoader.Exists(atlasTres), $"{p.Id.Entry} atlas .tres exists: {atlasTres}");
            Texture2D? packed = ResourceLoader.Load<Texture2D>(atlasTres);
            Assert(packed != null && packed.GetWidth() == 64 && packed.GetHeight() == 64,
                $"{p.Id.Entry} atlas .tres loads at 64x64.");
        }

        // Monster creature visuals scene & all 9 Spine animations (validate scene text + PCK Spine JSON/Atlas/PNG
        // without triggering stock Godot's missing SpineSkeletonDataResource GDExtension stderr error)
        const string visualsPath = "res://scenes/creature_visuals/vakuu_remnant.tscn";
        Assert(Godot.FileAccess.FileExists(visualsPath), "vakuu_remnant.tscn exists in PCK.");
        string visualsText = Godot.FileAccess.GetFileAsString(visualsPath);
        Assert(visualsText.Contains("NThingsSpineCreatureVisuals.cs", StringComparison.Ordinal),
            "vakuu_remnant.tscn binds NThingsSpineCreatureVisuals.cs.");
        Assert(visualsText.Contains("vakuu_remnant_skel_data.tres", StringComparison.Ordinal),
            "vakuu_remnant.tscn references vakuu_remnant_skel_data.tres.");
        Assert(visualsText.Contains("[node name=\"Visuals\" type=\"SpineSprite\"", StringComparison.Ordinal),
            "vakuu_remnant.tscn has SpineSprite 'Visuals'.");
        Assert(visualsText.Contains("[node name=\"Bounds\" type=\"Control\"", StringComparison.Ordinal),
            "vakuu_remnant.tscn has Control 'Bounds'.");
        Assert(visualsText.Contains("[node name=\"CenterPos\" type=\"Marker2D\"", StringComparison.Ordinal),
            "vakuu_remnant.tscn has Marker2D 'CenterPos'.");
        Assert(visualsText.Contains("[node name=\"IntentPos\" type=\"Marker2D\"", StringComparison.Ordinal),
            "vakuu_remnant.tscn has Marker2D 'IntentPos'.");

        const string spjsonPath = "res://STS2_Things/animations/monsters/vakuu_remnant/vakuu_remnant.spjson";
        const string spatlasPath = "res://STS2_Things/animations/monsters/vakuu_remnant/vakuu_remnant.spatlas";
        const string spPngPath = "res://STS2_Things/animations/monsters/vakuu_remnant/vakuu_remnant.png";
        const string skelTresPath = "res://STS2_Things/animations/monsters/vakuu_remnant/vakuu_remnant_skel_data.tres";
        Assert(Godot.FileAccess.FileExists(spjsonPath), "vakuu_remnant.spjson exists in PCK.");
        Assert(Godot.FileAccess.FileExists(spatlasPath), "vakuu_remnant.spatlas exists in PCK.");
        Assert(ResourceLoader.Exists(spPngPath), "vakuu_remnant.png exists in PCK.");
        Assert(Godot.FileAccess.FileExists(skelTresPath), "vakuu_remnant_skel_data.tres exists in PCK.");
        Texture2D? atlasTex = ResourceLoader.Load<Texture2D>(spPngPath);
        Assert(atlasTex != null && atlasTex.GetWidth() == 2048 && atlasTex.GetHeight() == 1024,
            $"vakuu_remnant.png V2 atlas loads at 2048x1024 ({atlasTex?.GetWidth()}x{atlasTex?.GetHeight()}).");
        using var spDoc = System.Text.Json.JsonDocument.Parse(Godot.FileAccess.GetFileAsString(spjsonPath));
        string spineVer = spDoc.RootElement.GetProperty("skeleton").GetProperty("spine").GetString() ?? "";
        Assert(spineVer.StartsWith("4.2", StringComparison.Ordinal), $"Spine skeleton version is 4.2.x (got {spineVer}).");
        int boneCount = spDoc.RootElement.GetProperty("bones").GetArrayLength();
        int slotCount = spDoc.RootElement.GetProperty("slots").GetArrayLength();
        Assert(boneCount == 53, $"V5 Spine skeleton has 53 bones (52 base + 1 arrow anchor, got {boneCount}).");
        Assert(slotCount == 29, $"V5 Spine skeleton has 29 slots (27 base + 2 arrow piercing slots, got {slotCount}).");
        var slotNames = spDoc.RootElement.GetProperty("slots").EnumerateArray()
            .Select(s => s.GetProperty("name").GetString() ?? "").ToHashSet(StringComparer.Ordinal);
        foreach (string requiredSlot in new[] { "eye_sclera", "eye_pupil", "eye_lid_upper", "eye_lid_lower", "eye_glow", "card_red", "card_red_glow", "card_blue", "card_blue_glow", "card_purple", "card_purple_glow", "deck_front_card", "thumb_claw_front", "pinky_claw_front" })
        {
            Assert(slotNames.Contains(requiredSlot), $"V5 Spine skeleton has required slot '{requiredSlot}'.");
        }
        var skinAttachments = spDoc.RootElement.GetProperty("skins")[0].GetProperty("attachments");
        foreach (string cardSlot in new[] { "card_red", "card_blue", "card_purple" })
        {
            Assert(skinAttachments.TryGetProperty(cardSlot, out var cardSkin) && cardSkin.TryGetProperty($"{cardSlot}_back", out _),
                $"V5 Spine skeleton has 3D flip back-face attachment '{cardSlot}_back'.");
        }
        var animsObj = spDoc.RootElement.GetProperty("animations");
        string[] requiredAnims = ["idle_loop", "attack", "cast", "power_up", "fumble", "plan_card", "hurt", "summon", "revive", "die"];
        foreach (string anim in requiredAnims)
        {
            Assert(animsObj.TryGetProperty(anim, out var animEl), $"Spine skeleton JSON has required animation '{anim}'.");
            bool hasShear = animEl.TryGetProperty("bones", out var bonesEl) &&
                bonesEl.EnumerateObject().Any(b => b.Value.TryGetProperty("shear", out _));
            Assert(hasShear, $"V5 animation '{anim}' exports 2.5D shear timelines.");
        }

        // Encounter scene Marker2D slot matching & Act 3 Infinite Library custom background binding
        const string encounterScenePath = "res://scenes/encounters/things_vakuu_remnant_elite.tscn";
        Assert(ResourceLoader.Exists(encounterScenePath), "things_vakuu_remnant_elite.tscn exists in PCK.");
        PackedScene? encScene = ResourceLoader.Load<PackedScene>(encounterScenePath);
        Assert(encScene != null, "things_vakuu_remnant_elite.tscn loads.");
        Node encRoot = encScene!.Instantiate();
        string[] markers = encRoot.GetChildren().OfType<Marker2D>().Select(m => m.Name.ToString()).ToArray();
        Assert(markers.SequenceEqual(["hand_0", "hand_1", "hand_2", "hand_3"]),
            $"Encounter scene markers match Slots exactly (got: {string.Join(",", markers)}).");
        encRoot.Free();

        bool hasCustomBg = (bool)typeof(EncounterModel)
            .GetProperty("HasCustomBackground", BindingFlags.NonPublic | BindingFlags.Instance)!
            .GetValue(encounter)!;
        Assert(hasCustomBg, "ThingsVakuuRemnantElite enables HasCustomBackground for Act 3 Infinite Library.");

        const string bgScenePath = "res://scenes/backgrounds/things_vakuu_remnant_elite/things_vakuu_remnant_elite_background.tscn";
        const string bgLayerPath = "res://scenes/backgrounds/things_vakuu_remnant_elite/layers/things_vakuu_remnant_elite_bg_00_a.tscn";
        const string fgLayerPath = "res://scenes/backgrounds/things_vakuu_remnant_elite/layers/things_vakuu_remnant_elite_fg_a.tscn";
        Assert(Godot.FileAccess.FileExists(bgScenePath), $"Library background scene exists in PCK: {bgScenePath}");
        Assert(Godot.FileAccess.FileExists(bgLayerPath), $"Library bg_00 layer scene exists in PCK: {bgLayerPath}");
        Assert(Godot.FileAccess.FileExists(fgLayerPath), $"Library fg layer scene exists in PCK: {fgLayerPath}");
        string bgSceneText = Godot.FileAccess.GetFileAsString(bgScenePath);
        Assert(bgSceneText.Contains("NJourneyLibraryBackground.cs", StringComparison.Ordinal),
            "things_vakuu_remnant_elite_background.tscn binds NJourneyLibraryBackground.cs.");
        Assert(Godot.FileAccess.GetFileAsString(bgLayerPath).Contains("journey_infinite_library_bg_00_a.tscn", StringComparison.Ordinal),
            "things_vakuu_remnant_elite_bg_00_a.tscn wraps journey_infinite_library_bg_00_a.tscn.");
        Assert(Godot.FileAccess.GetFileAsString(fgLayerPath).Contains("journey_infinite_library_fg_a.tscn", StringComparison.Ordinal),
            "things_vakuu_remnant_elite_fg_a.tscn wraps journey_infinite_library_fg_a.tscn.");

        var bgAssets = new BackgroundAssets("things_vakuu_remnant_elite", new MegaCrit.Sts2.Core.Random.Rng(42UL));
        Assert(bgAssets.BackgroundScenePath == bgScenePath, $"BackgroundAssets resolved {bgAssets.BackgroundScenePath}");
        Assert(bgAssets.BgLayers.Count == 1 && bgAssets.FgLayer != null,
            $"BackgroundAssets discovered 1 bg layer + fg layer (bg={bgAssets.BgLayers.Count}, fg={bgAssets.FgLayer != null}).");
        var bgNode = MegaCrit.Sts2.Core.Nodes.Rooms.NCombatBackground.Create(bgAssets);
        Assert(bgNode is STS2_Things.Visuals.NJourneyLibraryBackground,
            $"NCombatBackground.Create instantiated NJourneyLibraryBackground (got {bgNode?.GetType().Name ?? "null"}).");
        bgNode!.QueueFree();

        // Check both eng & zhs localization resolution
        foreach (string lang in new[] { "eng", "zhs" })
        {
            SaveManager.Instance.SettingsSave.Language = lang;
            LocManager.Initialize();
            string name = new LocString("monsters", "THINGS_VAKUU_REMNANT.name").GetFormattedText();
            Assert(!string.IsNullOrWhiteSpace(name) && !name.Contains("THINGS_VAKUU"), $"[{lang}] monster name resolves: {name}");
            string loss = new LocString("encounters", "THINGS_VAKUU_REMNANT_ELITE.loss").GetRawText();
            Assert(loss.Contains("{character}") && loss.Contains("{encounter}"), $"[{lang}] encounter loss has placeholders.");
            string hint = new LocString("powers", "THINGS_VAKUU_PROXY_POWER.endTurnLockedHint").GetFormattedText();
            Assert(!string.IsNullOrWhiteSpace(hint) && !hint.Contains('{') && !hint.Contains('}'),
                $"[{lang}] endTurnLockedHint resolves: {hint}");

            string exitBtn = new LocString("powers", "THINGS_VAKUU_PROXY_POWER.exitMonsterPhaseBtn").GetFormattedText();
            Assert(!string.IsNullOrWhiteSpace(exitBtn) && !exitBtn.Contains("THINGS_VAKUU") && !exitBtn.Contains('{') && !exitBtn.Contains('}'),
                $"[{lang}] exitMonsterPhaseBtn resolves: {exitBtn}");

            string exitHint = new LocString("powers", "THINGS_VAKUU_PROXY_POWER.exitMonsterPhaseHint").GetFormattedText();
            Assert(!string.IsNullOrWhiteSpace(exitHint) && !exitHint.Contains("THINGS_VAKUU") && !exitHint.Contains('{') && !exitHint.Contains('}'),
                $"[{lang}] exitMonsterPhaseHint resolves: {exitHint}");

            foreach (string hotkey in new[] { "E", "None" })
            {
                LocString exitTipTitle = new("powers", "THINGS_VAKUU_PROXY_POWER.exitMonsterPhaseTipTitle");
                exitTipTitle.Add("Hotkey", hotkey);
                string formattedTipTitle = exitTipTitle.GetFormattedText();
                Assert(!string.IsNullOrWhiteSpace(formattedTipTitle) && !formattedTipTitle.Contains('{') && !formattedTipTitle.Contains('}'),
                    $"[{lang}] exitMonsterPhaseTipTitle (Hotkey={hotkey}) resolves: {formattedTipTitle}");
            }

            foreach (string descKey in new[] { "THINGS_VAKUU_PROXY_POWER.smartDescription", "THINGS_VAKUU_PROXY_POWER.monsterPhaseDescription" })
            {
                LocString powerDesc = new("powers", descKey);
                powerDesc.Add("BacklashQuota", ThingsVakuuProxyPower.BacklashAttackQuota);
                powerDesc.Add("UnplayedAttackBacklash", ThingsVakuuProxyPower.BaseUnplayedAttackBacklash);
                powerDesc.Add("UnspentEnergyBacklash", ThingsVakuuProxyPower.BaseUnspentEnergyBacklash);
                powerDesc.Add("MonsterEnergy", ThingsVakuuProxyPower.BaseMonsterEnergy);
                powerDesc.Add("VakuuBonusEnergy", 0);
                string formattedPowerDesc = powerDesc.GetFormattedText();
                Assert(!string.IsNullOrWhiteSpace(formattedPowerDesc) && !formattedPowerDesc.Contains('{') && !formattedPowerDesc.Contains('}'),
                    $"[{lang}] {descKey} resolves without raw placeholders: {formattedPowerDesc}");
            }

            // Verify all 6 new intents.json keys for InstinctiveBacklashIntent (pending & committed)
            string pendingTitle = new LocString("intents", "THINGS_VAKUU_BACKLASH_PENDING.title").GetFormattedText();
            Assert(!string.IsNullOrWhiteSpace(pendingTitle) && !pendingTitle.Contains("THINGS_VAKUU") && !pendingTitle.Contains('{') && !pendingTitle.Contains('}'),
                $"[{lang}] THINGS_VAKUU_BACKLASH_PENDING.title resolves: {pendingTitle}");

            LocString pendingLabelLoc = new("intents", "THINGS_VAKUU_BACKLASH_PENDING.label");
            pendingLabelLoc.Add("Damage", 20);
            string pendingLabel = pendingLabelLoc.GetFormattedText();
            Assert(pendingLabel.Contains("20", StringComparison.Ordinal) &&
                   pendingLabel.Contains("#D9A6FF", StringComparison.OrdinalIgnoreCase) &&
                   !pendingLabel.Contains('{') && !pendingLabel.Contains('}'),
                $"[{lang}] THINGS_VAKUU_BACKLASH_PENDING.label resolves: {pendingLabel}");

            foreach (var sample in new (bool Mp, int Dmg, int Atk, int Eng, int Quota)[]
            {
                (false, 20, 2, 0, 2),
                (true, 16, 1, 1, 1),
                (false, 6, 0, 1, 0),
            })
            {
                LocString pendingDescLoc = new("intents", "THINGS_VAKUU_BACKLASH_PENDING.description");
                pendingDescLoc.Add("IsMultiplayer", sample.Mp);
                pendingDescLoc.Add("Damage", sample.Dmg);
                pendingDescLoc.Add("UnplayedAttacks", sample.Atk);
                pendingDescLoc.Add("UnspentEnergy", sample.Eng);
                pendingDescLoc.Add("RemainingQuota", sample.Quota);
                string pendingDesc = pendingDescLoc.GetFormattedText();
                Assert(!string.IsNullOrWhiteSpace(pendingDesc) &&
                       pendingDesc.Contains(sample.Dmg.ToString(), StringComparison.Ordinal) &&
                       !pendingDesc.Contains('{') && !pendingDesc.Contains('}'),
                    $"[{lang}] THINGS_VAKUU_BACKLASH_PENDING.description (mp={sample.Mp}, atk={sample.Atk}, eng={sample.Eng}, q={sample.Quota}) resolves: {pendingDesc}");
            }

            string committedTitle = new LocString("intents", "THINGS_VAKUU_BACKLASH.title").GetFormattedText();
            Assert(!string.IsNullOrWhiteSpace(committedTitle) && !committedTitle.Contains("THINGS_VAKUU") && !committedTitle.Contains('{') && !committedTitle.Contains('}'),
                $"[{lang}] THINGS_VAKUU_BACKLASH.title resolves: {committedTitle}");

            LocString committedLabelLoc = new("intents", "THINGS_VAKUU_BACKLASH.label");
            committedLabelLoc.Add("Damage", 20);
            string committedLabel = committedLabelLoc.GetFormattedText();
            Assert(committedLabel.Contains("20", StringComparison.Ordinal) &&
                   committedLabel.Contains("#FF78B8", StringComparison.OrdinalIgnoreCase) &&
                   !committedLabel.Contains('{') && !committedLabel.Contains('}'),
                $"[{lang}] THINGS_VAKUU_BACKLASH.label resolves: {committedLabel}");

            foreach (bool isMp in new[] { false, true })
            {
                LocString committedDescLoc = new("intents", "THINGS_VAKUU_BACKLASH.description");
                committedDescLoc.Add("IsMultiplayer", isMp);
                committedDescLoc.Add("Damage", isMp ? 10 : 20);
                string committedDesc = committedDescLoc.GetFormattedText();
                Assert(!string.IsNullOrWhiteSpace(committedDesc) &&
                       committedDesc.Contains(isMp ? "10" : "20", StringComparison.Ordinal) &&
                       !committedDesc.Contains('{') && !committedDesc.Contains('}'),
                    $"[{lang}] THINGS_VAKUU_BACKLASH.description (mp={isMp}) resolves: {committedDesc}");
            }

            foreach (Type cardType in expectedCardTypes)
            {
                CardModel card = tokenPool.AllCards.First(c => c.GetType() == cardType);
                string title = card.Title;
                string desc = card.GetDescriptionForPile(PileType.None);
                Assert(!string.IsNullOrWhiteSpace(title) && !title.Contains("THINGS_VAKUU"), $"[{lang}] {cardType.Name} title ok.");
                Assert(!string.IsNullOrWhiteSpace(desc) && !desc.Contains('{') && !desc.Contains('}'),
                    $"[{lang}] {cardType.Name} description resolved without raw placeholders: {desc}");
            }
        }
        SaveManager.Instance.SettingsSave.Language = "eng";
        LocManager.Initialize();
    }

    private static async Task CheckSoloAndMultiplayerScalingAndStances()
    {
        // 1P A0 & A8
        Fixture s1A0 = await CreateScenario(players: 1, ascension: 0);
        Assert(s1A0.Hands.Count == 1, "1P spawns 1 Ghost Hand.");
        Assert(s1A0.Hand.Creature.MaxHp == 260, $"1P A0 MaxHp is 260 (got {s1A0.Hand.Creature.MaxHp}).");
        Assert(s1A0.Hand.Stance == VakuuHandStance.None, "1P Hand has no multiplayer stance.");
        Assert(!s1A0.Hand.Creature.HasPower<ThingsVakuuHandStancePower>(), "1P Hand does not have ThingsVakuuHandStancePower.");
        Assert(s1A0.Hand.BoundPlayerNetId == s1A0.Players[0].NetId, "1P Hand binds to P0.");

        Fixture s1A8 = await CreateScenario(players: 1, ascension: 8);
        Assert(s1A8.Hand.Creature.MaxHp == 280, $"1P A8 MaxHp is 280 (got {s1A8.Hand.Creature.MaxHp}).");

        // 2P A0 & A8
        Fixture s2A0 = await CreateScenario(players: 2, ascension: 0);
        Assert(s2A0.Hands.Count == 2, "2P spawns 2 Ghost Hands.");
        int total2A0 = s2A0.Hands.Sum(h => h.Creature.MaxHp);
        Assert(total2A0 == 624, $"2P A0 total MaxHp is 624 (got {total2A0}: {string.Join(",", s2A0.Hands.Select(h => h.Creature.MaxHp))}).");
        Assert(s2A0.Hands[0].Stance != VakuuHandStance.None && s2A0.Hands[1].Stance != VakuuHandStance.None, "2P hands have stances.");
        Assert(s2A0.Hands[0].Stance != s2A0.Hands[1].Stance, "2P hands have distinct stances.");
        Assert(s2A0.Hands.All(h => h.Creature.HasPower<ThingsVakuuHandStancePower>()), "2P hands all have Stance power.");
        Assert(s2A0.Hands[0].BoundPlayerNetId == s2A0.Players[0].NetId && s2A0.Hands[1].BoundPlayerNetId == s2A0.Players[1].NetId,
            "2P hands bind 1-to-1 to players.");

        Fixture s2A8 = await CreateScenario(players: 2, ascension: 8);
        int total2A8 = s2A8.Hands.Sum(h => h.Creature.MaxHp);
        Assert(total2A8 == 672, $"2P A8 total MaxHp is 672 (got {total2A8}).");

        // 3P A0 & A8
        Fixture s3A0 = await CreateScenario(players: 3, ascension: 0);
        Assert(s3A0.Hands.Count == 3, "3P spawns 3 Ghost Hands.");
        int total3A0 = s3A0.Hands.Sum(h => h.Creature.MaxHp);
        Assert(total3A0 == 939, $"3P A0 total MaxHp is 939 (87*3*1.2=313.2 -> 313x3, got {total3A0}).");
        var stances3 = s3A0.Hands.Select(h => h.Stance).ToHashSet();
        Assert(stances3.Count == 3 && stances3.SetEquals([VakuuHandStance.Claw, VakuuHandStance.Bastion, VakuuHandStance.Hex]),
            "3P covers all 3 distinct stances.");

        Fixture s3A8 = await CreateScenario(players: 3, ascension: 8);
        int total3A8 = s3A8.Hands.Sum(h => h.Creature.MaxHp);
        Assert(total3A8 == 1002, $"3P A8 total MaxHp is 1002 (93*3*1.2=334.8 -> 334x3, got {total3A8}).");

        // 4P A0 & A8
        Fixture s4A0 = await CreateScenario(players: 4, ascension: 0);
        Assert(s4A0.Hands.Count == 4, "4P spawns 4 Ghost Hands.");
        int total4A0 = s4A0.Hands.Sum(h => h.Creature.MaxHp);
        Assert(total4A0 == 1248, $"4P A0 total MaxHp is 1248 (312x4, got {total4A0}).");
        Assert(s4A0.Hands.Take(3).Select(h => h.Stance).Distinct().Count() == 3, "4P hands 0..2 cover all 3 stances.");
        for (int i = 0; i < 4; i++)
        {
            Assert(s4A0.Hands[i].BoundPlayerNetId == s4A0.Players[i].NetId, $"4P Hand {i} binds to P{i}.");
        }

        Fixture s4A8 = await CreateScenario(players: 4, ascension: 8);
        int total4A8 = s4A8.Hands.Sum(h => h.Creature.MaxHp);
        Assert(total4A8 == 1344, $"4P A8 total MaxHp is 1344 (336x4, got {total4A8}).");
    }

    private static async Task EnterMonsterPhaseViaAutoPrePlayAsync(CombatState state, Player p)
    {
        var hookChoice = new HookPlayerChoiceContext(
            p,
            LocalContext.NetId ?? p.NetId,
            GameActionType.Combat);
        await Hook.AfterAutoPrePlayPhaseEntered(hookChoice, state, p);
    }

    private static async Task ExecuteEndPlayerTurnActionAsync(Player p)
    {
        var action = new EndPlayerTurnAction(p, p.PlayerCombatState!.TurnNumber);
        MethodInfo execMethod = typeof(EndPlayerTurnAction).GetMethod("ExecuteAction", BindingFlags.Instance | BindingFlags.NonPublic)!;
        await (Task)execMethod.Invoke(action, null)!;
    }

    private static Task ExitMonsterPhaseViaEndTurnActionAsync(Player p) =>
        ExecuteEndPlayerTurnActionAsync(p);

    private static bool ShouldTakeExtraTurn(ICombatState combatState, Player player)
    {
#if STS2_V111_1
        return Hook.ShouldTakeExtraTurn(combatState, player);
#else
        return Hook.ShouldTakeExtraTurn(combatState, player, out _);
#endif
    }

    private static void UndoReadyToEndTurn(Player player)
    {
#if STS2_V111_1
        CombatManager.Instance.UndoReadyToEndTurn(player);
#else
        CombatManager.Instance.TryUndoReadyToEndTurn(player);
#endif
    }

    private static bool IsInstinctiveBacklashIntent(AbstractIntent intent) =>
        intent.GetType().Name == "InstinctiveBacklashIntent";

    private static SingleAttackIntent? FindBacklashIntent(IEnumerable<AbstractIntent> intents) =>
        intents.OfType<SingleAttackIntent>().SingleOrDefault(IsInstinctiveBacklashIntent);

    private static bool GetBacklashIsPendingPreview(SingleAttackIntent intent) =>
        (bool)intent.GetType().GetProperty("IsPendingPreview", BindingFlags.Public | BindingFlags.Instance)!.GetValue(intent)!;

    private static int GetBacklashCountedAttacks(SingleAttackIntent intent) =>
        (int)intent.GetType().GetProperty("CountedAttacks", BindingFlags.Public | BindingFlags.Instance)!.GetValue(intent)!;

    private static int GetBacklashCountedEnergy(SingleAttackIntent intent) =>
        (int)intent.GetType().GetProperty("CountedEnergy", BindingFlags.Public | BindingFlags.Instance)!.GetValue(intent)!;

    private static int GetBacklashRemainingQuota(SingleAttackIntent intent) =>
        (int)intent.GetType().GetProperty("RemainingQuota", BindingFlags.Public | BindingFlags.Instance)!.GetValue(intent)!;

    private static async Task PlayManualCardAsync(CardModel card, Player player, Creature? target)
    {
        Assert(card.CanPlay(), $"Manual card {card.Id.Entry} is playable (Energy={player.PlayerCombatState!.Energy}, Cost={card.EnergyCost.GetWithModifiers(CostModifiers.All)}).");
        var (energySpent, starsSpent) = await card.SpendResources();
        var resources = new ResourceInfo
        {
            EnergySpent = energySpent,
            EnergyValue = energySpent,
            StarsSpent = starsSpent,
            StarValue = starsSpent,
        };
        await card.OnPlayWrapper(Choice, target, isAutoPlay: false, resources, skipCardPileVisuals: true);
    }

    private static async Task CheckNameOverrideAndTeardown()
    {
        Fixture s = await CreateScenario(players: 2, ascension: 0);
        string vakuuName = new LocString("ancients", "VAKUU.title").GetFormattedText();

        foreach (Player p in s.Players)
        {
            Assert(p.Creature.Name != vakuuName, $"During combat, player {p.NetId} keeps their own name instead of '{vakuuName}' (got '{p.Creature.Name}').");
        }

        // End combat & reset cleanly
        await Hook.AfterCombatEnd(s.Run, s.State, s.Room);
        DeactivateSyntheticCombat();
    }

    private static async Task CheckVakuuTurnFlowEndTurnLockAndComposedIntents()
    {
        Fixture s = await CreateScenario(players: 1, ascension: 0);
        Player p = s.Player;
        PlayerCombatState pcs = p.PlayerCombatState!;
        ThingsVakuuProxyPower proxy = p.Creature.GetPower<ThingsVakuuProxyPower>()!;
        Assert(proxy != null, "Player receives ThingsVakuuProxyPower in BeforeCombatStart.");

        int initialRealDeckCount = pcs.AllCards.Count();
        Assert(initialRealDeckCount == 10, $"Ironclad starter real deck remains untouched at 10 cards (got {initialRealDeckCount}).");

        // Place a real Burn into player's opening hand alongside Strikes/Defends so we verify untouched Burn preservation!
        CardModel realBurn = s.State.CreateCard<Burn>(p);
        await CardPileCmd.AddGeneratedCardToCombat(realBurn, PileType.Hand, null);

        // Simulate Turn 1 real draw + energy reset before AutoPrePlay
        pcs.Energy = 3;
        await CardPileCmd.Draw(Choice, 5, p, fromHandDraw: true);
        int handHpBeforeTurn = s.Hand.Creature.CurrentHp;

        // Ghost Hand starts with UnknownIntent (???)
        Assert(s.Hand.NextMove.Id == ThingsVakuuRemnant.WaitingMoveId, "Hand starts on WAITING_MOVE.");
        Assert(s.Hand.NextMove.Intents.Single() is UnknownIntent, "Hand starts with UnknownIntent (???).");
        Assert(!proxy.IsInMonsterPhase, "Before AutoPrePlay, player has not entered Phase 1 Command Hand yet.");
        Assert(ThingsVakuuProxyPower.NeedsMonsterPhaseTransition(p), "Turn start signals NeedsMonsterPhaseTransition == true.");

        // Scheme 1A: Hook.AfterAutoPrePlayPhaseEntered automatically enters Phase 1 (Monster Command Hand)
        // WITHOUT auto-playing any real player cards!
        await EnterMonsterPhaseViaAutoPrePlayAsync(s.State, p);

        Assert(s.Hand.Creature.CurrentHp == handHpBeforeTurn && p.Creature.Block == 0,
            $"No Vakuu auto-play occurred on real deck (hand HP={s.Hand.Creature.CurrentHp}/{handHpBeforeTurn}, block={p.Creature.Block}).");
        Assert(proxy.IsInMonsterPhase, "Hook.AfterAutoPrePlayPhaseEntered automatically enters Phase 1 (Command Hand).");
        Assert(!ThingsVakuuProxyPower.NeedsMonsterPhaseTransition(p), "After entering Phase 1, NeedsMonsterPhaseTransition == false.");
        Assert(!CombatManager.Instance.IsPlayerReadyToEndTurn(p), "Entering Phase 1 does NOT mark player ready to end turn.");
        Assert(pcs.Energy == 3, $"Phase 1 starts with 3 Monster Energy (got {pcs.Energy}).");
        Assert(pcs.Hand.Cards.Count == 5, $"Phase 1 draws 5 Monster Command cards (got {pcs.Hand.Cards.Count}).");
        Assert(pcs.Hand.Cards.All(c => c is ThingsVakuuCommandCard), "Every card in Phase 1 hand is a ThingsVakuuCommandCard.");
        int monsterDeckCount = pcs.AllCards.Count();
        Assert(monsterDeckCount == 36, $"Monster deck has all 36 command cards across piles (14 Attacks + 22 unique Skills, got {monsterDeckCount}).");

        // Verify NetCombatCardDb has IDs for every single Monster Command card!
        foreach (CardModel cmdCard in pcs.AllCards)
        {
            Assert(NetCombatCardDb.Instance.TryGetCardId(cmdCard, out _), $"Monster card {cmdCard.Id.Entry} has NetCombatCardDb ID.");
        }

        // Play Hand / End Turn button MUST be locked while Energy > 0 and playable command cards exist!
        Assert(ThingsVakuuProxyPower.IsMonsterPhaseBlockingEndTurn(p), "Play Hand button is locked with 3 Monster Energy and playable cards.");

        // Verify EndPlayerTurnAction.ExecuteAction Harmony guard blocks premature exit while locked!
        await ExitMonsterPhaseViaEndTurnActionAsync(p);
        Assert(proxy.IsInMonsterPhase && !CombatManager.Instance.IsPlayerReadyToEndTurn(p), "EndPlayerTurnAction guard prevented exiting Phase 1 while locked.");

        // Force exact deterministic hand: CasualSwipe (1E, 10 dmg) + GuardedStrike (2E, 14 dmg + 10 Block) to verify live intent composition!
        await MoveAllMonsterHandToDiscard(pcs);
        var swipe = pcs.AllCards.OfType<ThingsVakuuCasualSwipe>().First();
        var guarded = pcs.AllCards.OfType<ThingsVakuuGuardedStrike>().First();
        MoveToHandSilent(pcs, swipe);
        MoveToHandSilent(pcs, guarded);
        proxy.RefreshBoundOrFallbackHandIntent();

        // While blocked at 3E with 2 Attacks in hand, unspent energy is excluded -> pending backlash = 2 * 8 = 16.
        Assert(proxy.ComputePendingBacklashDamage() == 16,
            $"Blocked hand with 2 Attacks shows 2*8=16 pending backlash (got {proxy.ComputePendingBacklashDamage()}).");

        // Play CasualSwipe (cost 1 -> 2 Energy left, 1 Attack played -> RemainingQuota=1, 1 Attack left -> live backlash preview = 1*8 = 8; energy excluded while blocked!)
        await PlayCommandCardAsync(swipe, p, null);
        Assert(pcs.Energy == 2, $"After 1-cost CasualSwipe, Energy is 2 (got {pcs.Energy}).");
        Assert(ThingsVakuuProxyPower.IsMonsterPhaseBlockingEndTurn(p), "Still blocked at 2 Energy with playable 2-cost GuardedStrike.");
        Assert(s.Hand.NextMove.Id == ThingsVakuuRemnant.ComposedMoveId, "Hand moved to COMPOSED_MOVE immediately.");
        int[] afterSwipeDmgs = s.Hand.NextMove.Intents.OfType<SingleAttackIntent>()
            .Select(i => i.GetTotalDamage(s.Players.Select(pl => pl.Creature), s.Hand.Creature))
            .OrderBy(d => d)
            .ToArray();
        Assert(afterSwipeDmgs.SequenceEqual([8, 10]),
            $"Live intent shows pending backlash(8) + CasualSwipe(10) (got [{string.Join(",", afterSwipeDmgs)}]).");
        SingleAttackIntent? pendingAfterSwipe = FindBacklashIntent(s.Hand.NextMove.Intents);
        Assert(pendingAfterSwipe != null && GetBacklashIsPendingPreview(pendingAfterSwipe) && GetBacklashRemainingQuota(pendingAfterSwipe) == 1,
            "Pending backlash intent marks IsPendingPreview=true and RemainingQuota=1 after 1 Attack played.");

        // Play GuardedStrike (cost 2 -> 0 Energy left, 2 Attacks played -> RemainingQuota=0 -> pending backlash drops to 0)
        await PlayCommandCardAsync(guarded, p, null);
        Assert(pcs.Energy == 0, $"After 2-cost GuardedStrike, Energy is 0 (got {pcs.Energy}).");
        Assert(!ThingsVakuuProxyPower.IsMonsterPhaseBlockingEndTurn(p), "Play Hand button UNLOCKS immediately at 0 Energy.");
        Assert(FindBacklashIntent(s.Hand.NextMove.Intents) == null, "No backlash intent remains once 2 Attacks played and 0 Energy left.");
        int[] afterGuardedDmgs = s.Hand.NextMove.Intents.OfType<SingleAttackIntent>()
            .Select(i => i.GetTotalDamage(s.Players.Select(pl => pl.Creature), s.Hand.Creature))
            .OrderBy(d => d)
            .ToArray();
        Assert(afterGuardedDmgs.SequenceEqual([10, 14]),
            $"Live intent shows both distinct attack brackets (10 and 14) with 0 backlash (got [{string.Join(",", afterGuardedDmgs)}]).");
        Assert(s.Hand.NextMove.Intents.OfType<DefendIntent>().Any(), "Live intent shows DefendIntent after GuardedStrike.");

        // Also test softlock release: 1 Energy left with ONLY a 2-cost DeckSlam in hand -> UNLOCKED!
        pcs.Energy = 1;
        var slam = pcs.AllCards.OfType<ThingsVakuuDeckSlam>().First();
        MoveToHandSilent(pcs, slam);
        Assert(!ThingsVakuuProxyPower.IsMonsterPhaseBlockingEndTurn(p),
            "Softlock safety: 1 Energy left with only 2-cost card in hand unlocks Play Hand button!");
        pcs.Energy = 0;
        await MoveAllMonsterHandToDiscard(pcs);
        proxy.RefreshBoundOrFallbackHandIntent();

        // 1st EndPlayerTurnAction (when unlocked in Phase 1): exits Phase 1 -> Phase 2 (Real Player Turn) WITHOUT ending turn!
        await ExitMonsterPhaseViaEndTurnActionAsync(p);
        Assert(!proxy.IsInMonsterPhase, "1st EndPlayerTurnAction exits Phase 1 cleanly into Phase 2.");
        Assert(!CombatManager.Instance.IsPlayerReadyToEndTurn(p), "Exiting Phase 1 into Phase 2 does NOT mark player ready to end turn.");
        Assert(pcs.AllCards.All(c => c is not ThingsVakuuCommandCard), "No Monster Command cards remain in PlayerCombatState.");
        Assert(pcs.Hand.Cards.Contains(realBurn), "Player's real Burn remained intact in Hand upon entering Phase 2.");
        Assert(pcs.Energy == 3, $"Player's stashed real energy 3 is restored for Phase 2 (got {pcs.Energy}).");

        // Phase 2: Player manually plays one of their own real cards (Strike) seeing the finalized Ghost Hand intent!
        CardModel? realStrike = pcs.Hand.Cards.FirstOrDefault(c => c.Type == CardType.Attack && c.CanPlay());
        if (realStrike != null)
        {
            await PlayCommandCardAsync(realStrike, p, s.Hand.Creature);
            Assert(s.Hand.Creature.CurrentHp < handHpBeforeTurn, "Player manually damaged Ghost Hand during Phase 2.");
        }

        // 2nd EndPlayerTurnAction (in Phase 2): marks player ready to end turn normally!
        await ExecuteEndPlayerTurnActionAsync(p);
        Assert(CombatManager.Instance.IsPlayerReadyToEndTurn(p), "2nd EndPlayerTurnAction in Phase 2 marks player ready to end turn.");
        UndoReadyToEndTurn(p);

        // Enemy turn: Ghost Hand executes composed move (10 dmg + 14 dmg + 10 Block)!
        await CreatureCmd.LoseBlock(Choice, p.Creature, p.Creature.Block, null);
        int playerHpBefore = p.Creature.CurrentHp;
        int handBlockBefore = s.Hand.Creature.Block;
        await s.Hand.PerformMove();
        Assert(playerHpBefore - p.Creature.CurrentHp == 24,
            $"Ghost Hand dealt exact composed damage 10+14=24 (took {playerHpBefore - p.Creature.CurrentHp}).");
        Assert(s.Hand.Creature.Block - handBlockBefore == 10,
            $"Ghost Hand gained exact composed Block 10 (gained {s.Hand.Creature.Block - handBlockBefore}).");

        // After Enemy Turn ends -> resets back to WAITING_MOVE (UnknownIntent)
        await Hook.AfterSideTurnEnd(s.State, CombatSide.Enemy, s.State.Enemies.ToArray());
        Assert(s.Hand.NextMove.Id == ThingsVakuuRemnant.WaitingMoveId && s.Hand.NextMove.Intents.Single() is UnknownIntent,
            "After enemy turn ends, Ghost Hand resets back to UnknownIntent (???).");
    }

    private static async Task CheckAllTwelveCommandCardsAndFumble()
    {
        Fixture s = await CreateScenario(players: 1, ascension: 0);
        Player p = s.Player;
        PlayerCombatState pcs = p.PlayerCombatState!;
        ThingsVakuuProxyPower proxy = p.Creature.GetPower<ThingsVakuuProxyPower>()!;

        // 1) Test Sabotage-Only -> ThrottleFlow (-1 energy next turn) + SlackGrip (-4 temp Str, Exhaust) + ExposeFlaw (-1 perm Str + 1 Vuln, Exhaust) + FeedVakuu (+1 player energy next turn, Exhaust)!
        pcs.Energy = 3;
        await EnterMonsterPhaseViaAutoPrePlayAsync(s.State, p);
        Assert(proxy.IsInMonsterPhase, "Entered Phase 1 Command Hand for sabotage test.");

        await MoveAllMonsterHandToDiscard(pcs);
        var throttle = pcs.AllCards.OfType<ThingsVakuuThrottleFlow>().Single();
        var slack = pcs.AllCards.OfType<ThingsVakuuSlackGrip>().Single();
        var expose = pcs.AllCards.OfType<ThingsVakuuExposeFlaw>().Single();
        var feed = pcs.AllCards.OfType<ThingsVakuuFeedVakuu>().Single();
        MoveToHandSilent(pcs, throttle);
        MoveToHandSilent(pcs, slack);
        MoveToHandSilent(pcs, expose);
        MoveToHandSilent(pcs, feed);

        Assert(pcs.Energy == 3, $"Phase 1 starts with 3 Monster Energy before sabotage tests (got {pcs.Energy}).");

        await PlayCommandCardAsync(throttle, p, null);
        Assert(throttle.Pile?.Type == PileType.Exhaust, "ThrottleFlow exhausts on play.");
        Assert(pcs.Energy == 4, $"0-cost ThrottleFlow grants +1 immediate Monster Energy (3 -> 4, got {pcs.Energy}).");
        Assert(proxy.NextTurnMonsterEnergy == 2, $"ThrottleFlow reduces next turn Monster Energy 3->2 (got {proxy.NextTurnMonsterEnergy}).");
        // While playable command skills remain in hand, End Turn is blocked and unspent-energy backlash is hidden in live preview!
        Assert(ThingsVakuuProxyPower.IsMonsterPhaseBlockingEndTurn(p) &&
               proxy.ComputePendingBacklashDamage() == 0 &&
               s.Hand.NextMove.Id == ThingsVakuuRemnant.FumbleMoveId,
            $"While blocked with 0 Attacks in hand, ThrottleFlow hides unspent-energy backlash (pending={proxy.ComputePendingBacklashDamage()}, move={s.Hand.NextMove.Id}).");

        await PlayCommandCardAsync(slack, p, null);
        Assert(slack.Pile?.Type == PileType.Exhaust, "SlackGrip now exhausts on play.");
        Assert(pcs.Energy == 4, $"1-cost SlackGrip refunds +1 immediate Monster Energy (4 - 1 + 1 = 4, got {pcs.Energy}).");
        Assert(s.Hand.Creature.GetPower<ShacklingPotionPower>()?.Amount == 4, "SlackGrip applies 4 temporary Strength loss.");
        Assert(s.Hand.Creature.GetPower<StrengthPower>()?.Amount == -4, "Hand currently has -4 Strength from SlackGrip.");

        await PlayCommandCardAsync(expose, p, null);
        Assert(expose.Pile?.Type == PileType.Exhaust, "ExposeFlaw exhausts on play.");
        Assert(pcs.Energy == 4, $"1-cost ExposeFlaw refunds +1 immediate Monster Energy (4 - 1 + 1 = 4, got {pcs.Energy}).");
        Assert(s.Hand.Creature.GetPower<StrengthPower>()?.Amount == -5, "ExposeFlaw adds permanent -1 Strength (total -5).");
        Assert(s.Hand.Creature.GetPower<VulnerablePower>()?.Amount == 1, "ExposeFlaw applies 1 Vulnerable to Hand.");
        Assert(s.Hand.Creature.GetPower<VulnerablePower>()?.SkipNextDurationTick == false,
            "Scheme 1A: ExposeFlaw 1 Vulnerable keeps SkipNextDurationTick=false (covers Phase 2 immediately this turn).");

        await PlayCommandCardAsync(feed, p, null);
        Assert(feed.Pile?.Type == PileType.Exhaust, "FeedVakuu now exhausts on play.");
        Assert(pcs.Energy == 4, $"1-cost FeedVakuu refunds +1 immediate Monster Energy (4 - 1 + 1 = 4, got {pcs.Energy}).");
        Assert(proxy.PendingVakuuBonusEnergy == 1, "FeedVakuu queues fixed +1 bonus Energy for Vakuu next turn.");
        Assert(!ThingsVakuuProxyPower.IsMonsterPhaseBlockingEndTurn(p),
            "Even with 4 Energy remaining, empty hand unlocks Play Hand button cleanly (zero softlock).");
        // Now that hand is empty (unlocked), 4 unspent Monster Energy immediately shows 4*5=20 backlash preview!
        Assert(proxy.ComputePendingBacklashDamage() == 20 &&
               FindBacklashIntent(s.Hand.NextMove.Intents) is { } energyBacklash &&
               energyBacklash.GetTotalDamage(s.Players.Select(pl => pl.Creature), s.Hand.Creature) == 20 &&
               GetBacklashCountedEnergy(energyBacklash) == 4,
            $"Unlocked empty hand with 4E exposes 4*5=20 pending energy backlash (got {proxy.ComputePendingBacklashDamage()}).");

        // Zeroing unspent energy confirms pure sabotage turn (0 queued actions, 0 backlash) settles on FUMBLE_MOVE (StunIntent).
        pcs.Energy = 0;
        proxy.RefreshBoundOrFallbackHandIntent();
        Assert(s.Hand.NextMove.Id == ThingsVakuuRemnant.FumbleMoveId && s.Hand.NextMove.Intents.Single() is StunIntent,
            "All-sabotage turn with 0 unspent energy settles on FUMBLE_MOVE (StunIntent).");

        await ExitMonsterPhaseViaEndTurnActionAsync(p);
        int hpBeforeFumble = p.Creature.CurrentHp;
        int blkBeforeFumble = s.Hand.Creature.Block;
        s.State.CurrentSide = CombatSide.Enemy;
        await s.Hand.PerformMove();
        Assert(p.Creature.CurrentHp == hpBeforeFumble && s.Hand.Creature.Block == blkBeforeFumble,
            "FUMBLE_MOVE deals 0 damage and gains 0 block.");
        await Hook.AfterSideTurnEnd(s.State, CombatSide.Enemy, s.State.Enemies.ToArray());

        // Turn 2: Verify FeedVakuu grants +1 Energy on AfterEnergyReset AND ThrottleFlow reduced Monster Energy to 2!
        s.State.RoundNumber++;
        s.State.CurrentSide = CombatSide.Player;
        pcs.Energy = 3;
        await proxy.AfterEnergyReset(p);
        Assert(pcs.Energy == 4, $"Vakuu received +1 bonus Energy from FeedVakuu (3->4, got {pcs.Energy}).");
        Assert(proxy.PendingVakuuBonusEnergy == 0, "PendingVakuuBonusEnergy cleared after grant.");

        // 2) Test remaining offensive/buff/debuff/burn cards: CardFlurry (6x2), DeckSlam (20), StackedWall (10), DrawPower (+2 Str), DemonWhisper (2 Weak + 1 Vuln), SlipBurns (2 Burns into real DiscardPile)!
        await EnterMonsterPhaseViaAutoPrePlayAsync(s.State, p);
        Assert(pcs.Energy == 2, $"Turn 2 Monster Energy reduced to 2 by ThrottleFlow (got {pcs.Energy}).");
        Assert(proxy.NextTurnMonsterEnergy == 3, "ThrottleFlow penalty resets after being consumed.");

        // Give exact Monster Energy (1+2+1+1+1+1 = 7) to test the remaining 6 cards with 0 unspent-energy backlash.
        pcs.Energy = 7;
        await MoveAllMonsterHandToDiscard(pcs);
        // Reset Hand's Strength to 0 so damage math is exact
        if (s.Hand.Creature.GetPower<StrengthPower>() is { } str)
            await PowerCmd.Remove(str);

        var flurry = pcs.AllCards.OfType<ThingsVakuuCardFlurry>().First();
        var slam = pcs.AllCards.OfType<ThingsVakuuDeckSlam>().First();
        var wall = pcs.AllCards.OfType<ThingsVakuuStackedWall>().Single();
        var drawPow = pcs.AllCards.OfType<ThingsVakuuDrawPower>().Single();
        var whisper = pcs.AllCards.OfType<ThingsVakuuDemonWhisper>().Single();
        var slipBurns = pcs.AllCards.OfType<ThingsVakuuSlipBurns>().Single();

        foreach (CardModel c in new CardModel[] { flurry, slam, wall, drawPow, whisper, slipBurns })
            MoveToHandSilent(pcs, c);

        await PlayCommandCardAsync(flurry, p, null);
        await PlayCommandCardAsync(slam, p, null);
        await PlayCommandCardAsync(wall, p, null);
        await PlayCommandCardAsync(drawPow, p, null);
        await PlayCommandCardAsync(whisper, p, null);
        await PlayCommandCardAsync(slipBurns, p, null);

        var intents = s.Hand.NextMove.Intents;
        Assert(intents.OfType<MultiAttackIntent>().Any(i => i.Repeats == 2), "CardFlurry adds 2-hit MultiAttackIntent.");
        Assert(intents.OfType<SingleAttackIntent>().Any(), "DeckSlam adds SingleAttackIntent.");
        Assert(intents.OfType<DefendIntent>().Any(), "StackedWall adds DefendIntent.");
        Assert(intents.OfType<BuffIntent>().Any(), "DrawPower adds BuffIntent.");
        Assert(intents.OfType<DebuffIntent>().Any(), "DemonWhisper adds DebuffIntent.");
        Assert(intents.OfType<StatusIntent>().Any(), "SlipBurns adds StatusIntent.");

        await ExitMonsterPhaseViaEndTurnActionAsync(p);
        await CreatureCmd.LoseBlock(Choice, p.Creature, p.Creature.Block, null);
        int realBurnsBefore = pcs.DiscardPile.Cards.Count(c => c is Burn);
        int hpBeforeExec = p.Creature.CurrentHp;

        s.State.CurrentSide = CombatSide.Enemy;
        await s.Hand.PerformMove();
        Assert(hpBeforeExec - p.Creature.CurrentHp == (6 * 2) + 20,
            $"Flurry(6x2) + DeckSlam(20) dealt 32 damage (got {hpBeforeExec - p.Creature.CurrentHp}).");
        Assert(s.Hand.Creature.Block == 10, $"StackedWall granted 10 Block (got {s.Hand.Creature.Block}).");
        Assert(s.Hand.Creature.GetPower<StrengthPower>()?.Amount == 2, "DrawPower granted +2 Strength.");
        Assert(p.Creature.GetPower<WeakPower>()?.Amount == 2, "DemonWhisper applied 2 Weak to player.");
        Assert(p.Creature.GetPower<VulnerablePower>()?.Amount == 1, "DemonWhisper applied 1 Vulnerable to player.");
        int realBurnsAfter = pcs.DiscardPile.Cards.Count(c => c is Burn);
        Assert(realBurnsAfter - realBurnsBefore == 2,
            $"SlipBurns added 2 Burns directly into Vakuu's REAL DiscardPile (delta={realBurnsAfter - realBurnsBefore}).");
    }

    private static async Task CheckEightNewMonsterIntentCards()
    {
        Fixture s = await CreateScenario(players: 1, ascension: 0);
        Player p = s.Player;
        PlayerCombatState pcs = p.PlayerCombatState!;
        ThingsVakuuProxyPower proxy = p.Creature.GetPower<ThingsVakuuProxyPower>()!;

        // Damage Ghost Hand first so SiphonVitality's +18 HP heal is cleanly observable.
        await CreatureCmd.Damage(Choice, s.Hand.Creature, 60m, MegaCrit.Sts2.Core.ValueProps.ValueProp.Unblockable | MegaCrit.Sts2.Core.ValueProps.ValueProp.Unpowered, null, null);
        Assert(s.Hand.Creature.CurrentHp == s.Hand.Creature.MaxHp - 60,
            $"Hand took 60 setup damage ({s.Hand.Creature.CurrentHp}/{s.Hand.Creature.MaxHp}).");

        pcs.Energy = 3;
        await EnterMonsterPhaseViaAutoPrePlayAsync(s.State, p);
        Assert(proxy.IsInMonsterPhase, "Entered Phase 1 Command Hand for 8 new Monster Intent cards.");

        // Verify fixed 36-card deck composition: 14 Attacks (3+3+3+2+2+1) + 22 unique Skills (x1 each, incl. x1 ThrottleFlow).
        Assert(pcs.AllCards.Count() == 36, $"Fixed 36-card deck count is 36 (got {pcs.AllCards.Count()}).");
        Assert(pcs.AllCards.Count(c => c.Type == CardType.Attack) == 14,
            $"Deck has 14 Attack cards (got {pcs.AllCards.Count(c => c.Type == CardType.Attack)}).");
        Assert(pcs.AllCards.Count(c => c.Type == CardType.Skill) == 22,
            $"Deck has 22 unique Skill cards (got {pcs.AllCards.Count(c => c.Type == CardType.Skill)}).");
        Assert(pcs.AllCards.OfType<ThingsVakuuCasualSwipe>().Count() == 3, "Deck has x3 CasualSwipe.");
        Assert(pcs.AllCards.OfType<ThingsVakuuCardFlurry>().Count() == 3, "Deck has x3 CardFlurry.");
        Assert(pcs.AllCards.OfType<ThingsVakuuDazeCascade>().Count() == 3, "Deck has x3 DazeCascade (Scheme 1A).");
        Assert(pcs.AllCards.OfType<ThingsVakuuGuardedStrike>().Count() == 2, "Deck has x2 GuardedStrike.");
        Assert(pcs.AllCards.OfType<ThingsVakuuDeckSlam>().Count() == 2, "Deck has x2 DeckSlam.");
        Assert(pcs.AllCards.OfType<ThingsVakuuCardStorm>().Count() == 1, "Deck has x1 CardStorm (Scheme 1A).");
        Assert(pcs.AllCards.OfType<ThingsVakuuThrottleFlow>().Count() == 1, "Deck has x1 ThrottleFlow (2nd copy removed).");
        Assert(pcs.AllCards.OfType<ThingsVakuuLendEnergy>().Count() == 1, "Deck has x1 LendEnergy.");

        // Exact cost sum: Storm(2)+Siphon(2)+Thorned(1)+SealedWard(1)+Gilded(2)+Ritual(2)+InkMire(1)+DazeCascade(1) = 12.
        pcs.Energy = 12;
        await MoveAllMonsterHandToDiscard(pcs);

        var cardStorm = pcs.AllCards.OfType<ThingsVakuuCardStorm>().First();
        var siphon = pcs.AllCards.OfType<ThingsVakuuSiphonVitality>().Single();
        var thorned = pcs.AllCards.OfType<ThingsVakuuThornedDeck>().Single();
        var sealedWard = pcs.AllCards.OfType<ThingsVakuuSealedWard>().Single();
        var gilded = pcs.AllCards.OfType<ThingsVakuuGildedBinding>().Single();
        var ritual = pcs.AllCards.OfType<ThingsVakuuForbiddenRitual>().Single();
        var inkMire = pcs.AllCards.OfType<ThingsVakuuInkMire>().Single();
        var dazeCascade = pcs.AllCards.OfType<ThingsVakuuDazeCascade>().First();

        foreach (CardModel c in new CardModel[] { cardStorm, siphon, thorned, sealedWard, gilded, ritual, inkMire, dazeCascade })
            MoveToHandSilent(pcs, c);

        // Play SiphonVitality first and verify HealIntent appears immediately and card exhausts.
        await PlayCommandCardAsync(siphon, p, null);
        Assert(siphon.Pile?.Type == PileType.Exhaust, "SiphonVitality exhausts on play.");
        Assert(s.Hand.NextMove.Intents.OfType<HealIntent>().Any(), "SiphonVitality adds HealIntent immediately.");

        await PlayCommandCardAsync(cardStorm, p, null);
        Assert(cardStorm.Pile?.Type == PileType.Discard, "CardStorm does not exhaust.");
        Assert(s.Hand.NextMove.Intents.OfType<MultiAttackIntent>().Any(i => i.Repeats == 3),
            "CardStorm adds 3-hit MultiAttackIntent.");

        await PlayCommandCardAsync(thorned, p, null);
        Assert(thorned.Pile?.Type == PileType.Exhaust, "ThornedDeck exhausts on play.");

        await PlayCommandCardAsync(sealedWard, p, null);
        Assert(sealedWard.Pile?.Type == PileType.Discard, "Scheme 1A: SealedWard no longer exhausts (recycles to Discard).");

        await PlayCommandCardAsync(gilded, p, null);
        Assert(gilded.Pile?.Type == PileType.Exhaust, "GildedBinding exhausts on play.");

        await PlayCommandCardAsync(ritual, p, null);
        Assert(ritual.Pile?.Type == PileType.Exhaust, "ForbiddenRitual exhausts on play.");

        await PlayCommandCardAsync(inkMire, p, null);
        Assert(inkMire.Pile?.Type == PileType.Discard, "InkMire does not exhaust.");

        await PlayCommandCardAsync(dazeCascade, p, null);
        Assert(dazeCascade.Pile?.Type == PileType.Discard, "DazeCascade does not exhaust.");

        var intents = s.Hand.NextMove.Intents;
        Assert(intents.OfType<MultiAttackIntent>().Any(i => i.Repeats == 3), "Composed intents include 3-hit MultiAttackIntent (CardStorm).");
        Assert(intents.OfType<SingleAttackIntent>().Any(), "Composed intents include SingleAttackIntent (DazeCascade).");
        Assert(intents.OfType<DefendIntent>().Any(), "Composed intents include DefendIntent (SealedWard).");
        Assert(intents.OfType<HealIntent>().Any(), "Composed intents include HealIntent (SiphonVitality).");
        Assert(intents.OfType<BuffIntent>().Any(), "Composed intents include BuffIntent (Thorns/Artifact/Plating/Ritual).");
        Assert(intents.OfType<DebuffIntent>().Any(), "Composed intents include DebuffIntent (InkMire Frail).");
        Assert(intents.OfType<StatusIntent>().SingleOrDefault()?.CardCount == 3,
            $"Composed intents sum Slimed(2) + Dazed(1) into StatusIntent(3) (got {intents.OfType<StatusIntent>().SingleOrDefault()?.CardCount}).");

        // Exit Phase 1 -> real piles restored before Phase 2 & Enemy Turn execution!
        await ExitMonsterPhaseViaEndTurnActionAsync(p);
        await CreatureCmd.LoseBlock(Choice, p.Creature, p.Creature.Block, null);
        int playerHpBefore = p.Creature.CurrentHp;
        int handHpBefore = s.Hand.Creature.CurrentHp;
        int slimedBefore = pcs.DiscardPile.Cards.Count(c => c is Slimed);
        int dazedBefore = pcs.DrawPile.Cards.Count(c => c is Dazed);

        s.State.CurrentSide = CombatSide.Enemy;
        await s.Hand.PerformMove();

        Assert(playerHpBefore - p.Creature.CurrentHp == (7 * 3) + 9,
            $"CardStorm(7x3) + DazeCascade(9) dealt 30 total damage (got {playerHpBefore - p.Creature.CurrentHp}).");
        Assert(s.Hand.Creature.CurrentHp - handHpBefore == 18,
            $"SiphonVitality healed Hand for 18 HP (delta={s.Hand.Creature.CurrentHp - handHpBefore}).");
        Assert(s.Hand.Creature.Block == 7,
            $"SealedWard granted 7 Block (got {s.Hand.Creature.Block}).");
        Assert(s.Hand.Creature.GetPower<ThornsPower>()?.Amount == 3,
            $"ThornedDeck applied 3 Thorns (got {s.Hand.Creature.GetPower<ThornsPower>()?.Amount}).");
        Assert(s.Hand.Creature.GetPower<ArtifactPower>()?.Amount == 1,
            $"SealedWard applied 1 Artifact (got {s.Hand.Creature.GetPower<ArtifactPower>()?.Amount}).");
        Assert(s.Hand.Creature.GetPower<PlatingPower>()?.Amount == 6,
            $"GildedBinding applied 6 Plating (got {s.Hand.Creature.GetPower<PlatingPower>()?.Amount}).");
        Assert(s.Hand.Creature.GetPower<RitualPower>()?.Amount == 1,
            $"ForbiddenRitual applied 1 Ritual (got {s.Hand.Creature.GetPower<RitualPower>()?.Amount}).");
        Assert(p.Creature.GetPower<FrailPower>()?.Amount == 2,
            $"InkMire applied 2 Frail to player (got {p.Creature.GetPower<FrailPower>()?.Amount}).");
        Assert(pcs.DiscardPile.Cards.Count(c => c is Slimed) - slimedBefore == 2,
            $"InkMire added 2 Slimed into Vakuu's REAL DiscardPile (delta={pcs.DiscardPile.Cards.Count(c => c is Slimed) - slimedBefore}).");
        Assert(pcs.DrawPile.Cards.Count(c => c is Dazed) - dazedBefore == 1,
            $"DazeCascade shuffled 1 Dazed into Vakuu's REAL DrawPile (delta={pcs.DrawPile.Cards.Count(c => c is Dazed) - dazedBefore}).");

        // Verify vanilla RitualPower enemy-side cadence: skips end of application turn, then grants +1 Strength on next enemy turn end!
        await Hook.AfterSideTurnEnd(s.State, CombatSide.Enemy, s.State.Enemies.ToArray());
        Assert((s.Hand.Creature.GetPower<StrengthPower>()?.Amount ?? 0) == 0,
            $"RitualPower skips granting Strength on the enemy turn it was applied (got {s.Hand.Creature.GetPower<StrengthPower>()?.Amount ?? 0}).");
        await Hook.AfterSideTurnEnd(s.State, CombatSide.Enemy, s.State.Enemies.ToArray());
        Assert(s.Hand.Creature.GetPower<StrengthPower>()?.Amount == 1,
            $"RitualPower grants +1 Strength on subsequent enemy turn end (got {s.Hand.Creature.GetPower<StrengthPower>()?.Amount}).");
        s.State.CurrentSide = CombatSide.Player;
    }

    private static async Task CheckSevenNewDefenseAndTradeoffCards()
    {
        Fixture s = await CreateScenario(players: 1, ascension: 0);
        Player p = s.Player;
        PlayerCombatState pcs = p.PlayerCombatState!;
        ThingsVakuuProxyPower proxy = p.Creature.GetPower<ThingsVakuuProxyPower>()!;

        pcs.Energy = 3;
        await EnterMonsterPhaseViaAutoPrePlayAsync(s.State, p);
        Assert(proxy.IsInMonsterPhase, "Entered Phase 1 Command Hand for 7 new Defense & Trade-off cards.");

        // 1) Turn 1: Defense pair + ScorchedSurge + BrittleBastion (keep Artifact off Hand so ScorchedSurge's -2 Strength applies cleanly!)
        // Exact cost sum: Swipe(1) + Scorched(1) + Brittle(2) + Bulwark(1) + Ironbound(2) = 7.
        pcs.Energy = 7;
        await MoveAllMonsterHandToDiscard(pcs);

        var bulwark = pcs.AllCards.OfType<ThingsVakuuFoldedBulwark>().Single();
        var ironbound = pcs.AllCards.OfType<ThingsVakuuIronboundStack>().Single();
        var scorched = pcs.AllCards.OfType<ThingsVakuuScorchedSurge>().Single();
        var brittle = pcs.AllCards.OfType<ThingsVakuuBrittleBastion>().Single();
        var swipe = pcs.AllCards.OfType<ThingsVakuuCasualSwipe>().First();

        foreach (CardModel c in new CardModel[] { bulwark, ironbound, scorched, brittle, swipe })
            MoveToHandSilent(pcs, c);

        // Play ScorchedSurge + CasualSwipe first: verify immediate +4 Temp Str boosts CasualSwipe (10 -> 14)
        // and after enemy turn end (with >=1 card attack queued), net permanent Strength is -2!
        await PlayCommandCardAsync(swipe, p, null);
        await PlayCommandCardAsync(scorched, p, null);
        Assert(scorched.Pile?.Type == PileType.Exhaust, "ScorchedSurge exhausts on play.");
        Assert(s.Hand.Creature.GetPower<FlexPotionPower>()?.Amount == 4, "ScorchedSurge applies 4 temporary Strength.");
        Assert(s.Hand.Creature.GetPower<StrengthPower>()?.Amount == 4, "Hand immediately has +4 Strength during this turn.");
        Assert(s.Hand.NextMove.Intents.OfType<SingleAttackIntent>()
                .Any(i => i.GetTotalDamage(s.Players.Select(pl => pl.Creature), s.Hand.Creature) == 14),
            "ScorchedSurge +4 temp Str immediately raises CasualSwipe intent 10 -> 14.");

        // Play BrittleBastion (17 Block + 1 Vulnerable; non-Exhaust and SkipNextDurationTick=false under Scheme 1A!)
        await PlayCommandCardAsync(brittle, p, null);
        Assert(brittle.Pile?.Type == PileType.Discard, "Scheme 1A: BrittleBastion no longer exhausts (recycles to Discard).");
        Assert(!s.Hand.Creature.HasPower<SlowPower>(), "BrittleBastion no longer applies permanent SlowPower to Hand.");
        Assert(s.Hand.Creature.GetPower<VulnerablePower>()?.Amount == 1, "BrittleBastion applies 1 Vulnerable to Hand.");
        Assert(s.Hand.Creature.GetPower<VulnerablePower>()?.SkipNextDurationTick == false,
            "Scheme 1A: BrittleBastion 1 Vulnerable keeps SkipNextDurationTick=false.");

        // Play FoldedBulwark (9 Block + 1 Blur) & IronboundStack (18 Block)
        await PlayCommandCardAsync(bulwark, p, null);
        Assert(bulwark.Pile?.Type == PileType.Discard, "FoldedBulwark does not exhaust.");
        await PlayCommandCardAsync(ironbound, p, null);
        Assert(ironbound.Pile?.Type == PileType.Discard, "IronboundStack does not exhaust.");

        // Exit Phase 1 and execute Enemy Turn 1!
        await ExitMonsterPhaseViaEndTurnActionAsync(p);
        await CreatureCmd.LoseBlock(Choice, p.Creature, p.Creature.Block, null);
        int playerHpBefore = p.Creature.CurrentHp;
        s.State.CurrentSide = CombatSide.Enemy;
        await s.Hand.PerformMove();

        Assert(playerHpBefore - p.Creature.CurrentHp == 14,
            $"CasualSwipe(10) + ScorchedSurge(+4 temp Str) dealt 14 damage (got {playerHpBefore - p.Creature.CurrentHp}).");
        Assert(s.Hand.Creature.Block == 17 + 9 + 18,
            $"BrittleBastion(17) + FoldedBulwark(9) + IronboundStack(18) granted 44 Block (got {s.Hand.Creature.Block}).");
        Assert(s.Hand.Creature.GetPower<BlurPower>()?.Amount == 1,
            $"FoldedBulwark applied 1 Blur (got {s.Hand.Creature.GetPower<BlurPower>()?.Amount}).");
        Assert(s.Hand.Creature.GetPower<StrengthPower>()?.Amount == 2,
            $"After attacks, ScorchedSurge applied -2 permanent Strength (4 temp - 2 perm = 2 before turn end, got {s.Hand.Creature.GetPower<StrengthPower>()?.Amount}).");

        await Hook.AfterSideTurnEnd(s.State, CombatSide.Enemy, s.State.Enemies.ToArray());
        Assert(s.Hand.Creature.GetPower<StrengthPower>()?.Amount == -2,
            $"After Enemy Turn ends and FlexPotionPower wears off, Hand retains exact -2 permanent Strength (got {s.Hand.Creature.GetPower<StrengthPower>()?.Amount}).");
        Assert(s.Hand.Creature.GetPower<VulnerablePower>() == null,
            "BrittleBastion 1 Vulnerable expires cleanly at Enemy Turn End after covering Phase 2.");
        Assert(s.Hand.Creature.GetPower<BlurPower>()?.ShouldClearBlock(s.Hand.Creature) == false,
            "BlurPower prevents Hand's Block from clearing at next Enemy Turn start.");

        // 2) Turn 2: Test OverdrawSurge + CoiledRestraint + ShatteredPact + LendEnergy (0E)!
        s.State.RoundNumber++;
        s.State.CurrentSide = CombatSide.Player;
        pcs.Energy = 3;
        await EnterMonsterPhaseViaAutoPrePlayAsync(s.State, p);
        Assert(pcs.Energy == 3, $"Turn 2 starts with default 3 Monster Energy before OverdrawSurge (got {pcs.Energy}).");

        // Strip Strength/Vuln so Turn 2 assertions are clean
        if (s.Hand.Creature.GetPower<StrengthPower>() is { } str) await PowerCmd.Remove(str);
        if (s.Hand.Creature.GetPower<VulnerablePower>() is { } vuln) await PowerCmd.Remove(vuln);

        pcs.Energy = 10;
        await MoveAllMonsterHandToDiscard(pcs);
        var overdraw = pcs.AllCards.OfType<ThingsVakuuOverdrawSurge>().Single();
        var coiled = pcs.AllCards.OfType<ThingsVakuuCoiledRestraint>().Single();
        var pact = pcs.AllCards.OfType<ThingsVakuuShatteredPact>().Single();
        var lend = pcs.AllCards.OfType<ThingsVakuuLendEnergy>().Single();
        MoveToHandSilent(pcs, overdraw);
        MoveToHandSilent(pcs, coiled);
        MoveToHandSilent(pcs, pact);
        MoveToHandSilent(pcs, lend);

        // Play OverdrawSurge (cost 1 -> +2 Energy net +1, draw 2, +1 Artifact, queues +1 Str, 1-turn -1 Monster Energy: base stays 3, next=2)
        int energyBeforeOverdraw = pcs.Energy;
        int handBeforeOverdraw = pcs.Hand.Cards.Count;
        await PlayCommandCardAsync(overdraw, p, null);
        Assert(overdraw.Pile?.Type == PileType.Exhaust, "OverdrawSurge exhausts on play.");
        Assert(pcs.Energy == energyBeforeOverdraw - 1 + 2,
            $"OverdrawSurge spends 1 and gains +2 Energy (expected {energyBeforeOverdraw + 1}, got {pcs.Energy}).");
        Assert(pcs.Hand.Cards.Count == handBeforeOverdraw + 1,
            $"OverdrawSurge (-1 played, +2 drawn) increases hand count by 1 ({handBeforeOverdraw} -> {pcs.Hand.Cards.Count}).");
        Assert(s.Hand.Creature.GetPower<ArtifactPower>()?.Amount == 1, "OverdrawSurge applies 1 Artifact to Hand.");
        Assert(proxy.EffectiveBaseMonsterEnergy == 3 && proxy.NextTurnMonsterEnergy == 2,
            $"OverdrawSurge applies 1-turn -1 Monster Energy penalty without permanently lowering base 3 (got base={proxy.EffectiveBaseMonsterEnergy}, next={proxy.NextTurnMonsterEnergy}).");

        // Play LendEnergy (cost 0, Exhaust -> Monster gains +1 Energy now, Vakuu gains fixed +1 Energy next turn, queues +1 Str!)
        int energyBeforeLend = pcs.Energy;
        await PlayCommandCardAsync(lend, p, null);
        Assert(lend.Pile?.Type == PileType.Exhaust, "LendEnergy now exhausts on play.");
        Assert(pcs.Energy == energyBeforeLend + 1,
            $"0-cost LendEnergy grants +1 immediate Monster Energy ({energyBeforeLend} -> {pcs.Energy}).");
        Assert(proxy.PendingVakuuBonusEnergy == 1,
            $"LendEnergy queues fixed +1 bonus Energy for Vakuu next turn (got {proxy.PendingVakuuBonusEnergy}).");

        // Strip Artifact so CoiledRestraint & ShatteredPact debuffs land cleanly
        if (s.Hand.Creature.GetPower<ArtifactPower>() is { } art) await PowerCmd.Remove(art);

        await PlayCommandCardAsync(coiled, p, null);
        Assert(coiled.Pile?.Type == PileType.Discard, "CoiledRestraint does not exhaust.");
        Assert(s.Hand.Creature.GetPower<ShacklingPotionPower>()?.Amount == 4,
            $"CoiledRestraint applies 4 temporary Strength loss (got {s.Hand.Creature.GetPower<ShacklingPotionPower>()?.Amount}).");
        Assert(s.Hand.Creature.GetPower<WeakPower>()?.Amount == 1,
            $"CoiledRestraint applies 1 Weak to Hand (got {s.Hand.Creature.GetPower<WeakPower>()?.Amount}).");

        int handHpBeforePact = s.Hand.Creature.CurrentHp;
        await PlayCommandCardAsync(pact, p, null);
        Assert(pact.Pile?.Type == PileType.Exhaust, "ShatteredPact now exhausts on play.");
        Assert(handHpBeforePact - s.Hand.Creature.CurrentHp == 10,
            $"ShatteredPact causes 10 non-lethal HP loss to Hand (delta={handHpBeforePact - s.Hand.Creature.CurrentHp}).");
        Assert(s.Hand.Creature.GetPower<VulnerablePower>()?.Amount == 1 &&
               s.Hand.Creature.GetPower<VulnerablePower>()?.SkipNextDurationTick == false,
            $"ShatteredPact applies 1 Vulnerable with SkipNextDurationTick=false (got amt={s.Hand.Creature.GetPower<VulnerablePower>()?.Amount}).");
        Assert(proxy.NextTurnMonsterEnergy == 3,
            $"ShatteredPact adds +1 next-turn Monster Energy offsetting Overdraw's -1 (3 - 1 + 1 = 3, got {proxy.NextTurnMonsterEnergy}).");

        // Verify ShatteredPact is strictly non-lethal even at 5 HP (drops to 1 HP, never kills)!
        int dropTo5 = s.Hand.Creature.CurrentHp - 5;
        if (dropTo5 > 0)
            await CreatureCmd.Damage(Choice, s.Hand.Creature, dropTo5, MegaCrit.Sts2.Core.ValueProps.ValueProp.Unblockable | MegaCrit.Sts2.Core.ValueProps.ValueProp.Unpowered, null, null);
        MoveToHandSilent(pcs, pact);
        await PlayCommandCardAsync(pact, p, null);
        Assert(s.Hand.Creature.IsAlive && s.Hand.Creature.CurrentHp == 1,
            $"ShatteredPact is non-lethal and leaves Hand at 1 HP (got alive={s.Hand.Creature.IsAlive}, hp={s.Hand.Creature.CurrentHp}).");

        // Clear extra drawn cards & leftover energy so Turn 2 executes without unintended backlash lethality.
        await MoveAllMonsterHandToDiscard(pcs);
        pcs.Energy = 0;

        // Execute Enemy Turn 2: Overdraw(+1) + LendEnergy(+1) + CoiledRestraint(+1) + ShatteredPact(+1 x2) = +5 permanent Strength after turn end!
        await ExitMonsterPhaseViaEndTurnActionAsync(p);
        s.State.CurrentSide = CombatSide.Enemy;
        await s.Hand.PerformMove();
        await Hook.AfterSideTurnEnd(s.State, CombatSide.Enemy, s.State.Enemies.ToArray());
        Assert(s.Hand.Creature.GetPower<StrengthPower>()?.Amount == 5,
            $"After Enemy Turn end, Overdraw(+1)+LendEnergy(+1)+Coiled(+1)+ShatteredPact(+1 x2) grant +5 net permanent Strength (got {s.Hand.Creature.GetPower<StrengthPower>()?.Amount}).");

        // 3) Turn 3 & Turn 4: Verify LendEnergy grants +1 Energy on Turn 3, and Overdraw's -1 penalty expires after Turn 3!
        s.State.RoundNumber++;
        s.State.CurrentSide = CombatSide.Player;
        pcs.Energy = 3;
        await proxy.AfterEnergyReset(p);
        Assert(pcs.Energy == 4, $"Turn 3 player received +1 bonus Energy from LendEnergy (3 -> 4, got {pcs.Energy}).");
        await EnterMonsterPhaseViaAutoPrePlayAsync(s.State, p);
        Assert(pcs.Energy == 4,
            $"Turn 3 starts with base 3 - Overdraw(1) + ShatteredPact(+1 x2) = 4 Monster Energy (got {pcs.Energy}).");
        await MoveAllMonsterHandToDiscard(pcs);
        pcs.Energy = 0;
        await ExitMonsterPhaseViaEndTurnActionAsync(p);
        Assert(pcs.Energy == 4, $"Exiting Turn 3 Phase 1 restores player's 4 real energy (incl. LendEnergy bonus, got {pcs.Energy}).");
        await Hook.AfterSideTurnEnd(s.State, CombatSide.Enemy, s.State.Enemies.ToArray());
        s.State.RoundNumber++;
        s.State.CurrentSide = CombatSide.Player;
        pcs.Energy = 3;
        await EnterMonsterPhaseViaAutoPrePlayAsync(s.State, p);
        Assert(pcs.Energy == 3,
            $"Turn 4 returns to full base 3 Monster Energy after OverdrawSurge's 1-turn penalty expires (got {pcs.Energy}).");
        await MoveAllMonsterHandToDiscard(pcs);
        pcs.Energy = 0;
        await ExitMonsterPhaseViaEndTurnActionAsync(p);

        // 4) ScorchedSurge with 0 card attacks queued grants +1 permanent Strength instead of -2 (even if Instinctive Backlash fires)!
        {
            Fixture sb = await CreateScenario(players: 1, ascension: 0, seed: "vakuu-scorched-no-atk");
            Player pb = sb.Player;
            PlayerCombatState pcsB = pb.PlayerCombatState!;
            pcsB.Energy = 3;
            await EnterMonsterPhaseViaAutoPrePlayAsync(sb.State, pb);
            await MoveAllMonsterHandToDiscard(pcsB);
            pcsB.Energy = 2; // 1 spent on ScorchedSurge, 1 left unspent -> 5 backlash dmg (NOT a card attack!)
            var scorchedB = pcsB.AllCards.OfType<ThingsVakuuScorchedSurge>().Single();
            MoveToHandSilent(pcsB, scorchedB);
            await PlayCommandCardAsync(scorchedB, pb, null);
            Assert(sb.Hand.NextMove.Intents.OfType<BuffIntent>().Any(),
                "ScorchedSurge with 0 queued card attacks previews BuffIntent (+1 permanent Strength).");
            await ExitMonsterPhaseViaEndTurnActionAsync(pb);
            sb.State.CurrentSide = CombatSide.Enemy;
            await sb.Hand.PerformMove();
            Assert(sb.Hand.Creature.GetPower<StrengthPower>()?.Amount == 5,
                $"With 0 card attacks (backlash only), ScorchedSurge adds +1 perm Str (4 temp + 1 perm = 5, got {sb.Hand.Creature.GetPower<StrengthPower>()?.Amount}).");
            await Hook.AfterSideTurnEnd(sb.State, CombatSide.Enemy, sb.State.Enemies.ToArray());
            Assert(sb.Hand.Creature.GetPower<StrengthPower>()?.Amount == 1,
                $"After FlexPotion expires, 0-attack ScorchedSurge leaves exact +1 permanent Strength (got {sb.Hand.Creature.GetPower<StrengthPower>()?.Amount}).");
        }
    }

    private static async Task CheckMultiplayerInverseCardScaling()
    {
        // Verify party-wide effects scale inversely (1/N, rounded away from zero, floor 1), while
        // Unpowered Block, Heal, and un-multiplied Plating stay unscaled (1x per card) across 2P, 3P, 4P!
        foreach (int partySize in new[] { 2, 3, 4 })
        {
            Fixture s = await CreateScenario(players: partySize, ascension: 0);
            Player p0 = s.Players[0];
            PlayerCombatState pcs = p0.PlayerCombatState!;
            pcs.Energy = 3;
            await EnterMonsterPhaseViaAutoPrePlayAsync(s.State, p0);

            int exp(int solo) => ThingsVakuuCommandCard.ScaleInverseForPlayers(solo, partySize);

            Assert(pcs.AllCards.OfType<ThingsVakuuDeckSlam>().First().DynamicVars["PrepareDamage"].IntValue == exp(20),
                $"{partySize}P DeckSlam scales inversely: expected {exp(20)}.");
            Assert(pcs.AllCards.OfType<ThingsVakuuCasualSwipe>().First().DynamicVars["PrepareDamage"].IntValue == exp(10),
                $"{partySize}P CasualSwipe scales inversely: expected {exp(10)}.");
            Assert(pcs.AllCards.OfType<ThingsVakuuCardFlurry>().First().DynamicVars["PrepareDamage"].IntValue == exp(6),
                $"{partySize}P CardFlurry scales inversely: expected {exp(6)}.");
            Assert(pcs.AllCards.OfType<ThingsVakuuCardStorm>().First().DynamicVars["PrepareDamage"].IntValue == exp(7) &&
                   pcs.AllCards.OfType<ThingsVakuuCardStorm>().First().DynamicVars["Hits"].IntValue == 3,
                $"{partySize}P CardStorm scales inversely with 3 hits: expected {exp(7)}x3.");
            Assert(pcs.AllCards.OfType<ThingsVakuuDazeCascade>().First().DynamicVars["PrepareDamage"].IntValue == exp(9),
                $"{partySize}P DazeCascade scales inversely: expected {exp(9)}.");
            Assert(pcs.AllCards.OfType<ThingsVakuuDazeCascade>().First().DynamicVars["DazedCount"].IntValue == 1,
                $"{partySize}P DazeCascade DazedCount stays 1.");
            Assert(pcs.AllCards.OfType<ThingsVakuuGuardedStrike>().First().DynamicVars["PrepareDamage"].IntValue == exp(14),
                $"{partySize}P GuardedStrike Damage scales inversely: expected {exp(14)}.");
            Assert(pcs.AllCards.OfType<ThingsVakuuGuardedStrike>().First().DynamicVars["PrepareBlock"].IntValue == 10,
                $"{partySize}P GuardedStrike Unpowered Block stays unscaled at 10.");
            Assert(pcs.AllCards.OfType<ThingsVakuuSealedWard>().Single().DynamicVars["PrepareBlock"].IntValue == 7,
                $"{partySize}P SealedWard Unpowered Block stays unscaled at 7.");
            Assert(pcs.AllCards.OfType<ThingsVakuuGildedBinding>().Single().DynamicVars["PlatingAmount"].IntValue == 6,
                $"{partySize}P GildedBinding Plating stays unscaled at 6.");
            Assert(pcs.AllCards.OfType<ThingsVakuuIronboundStack>().Single().DynamicVars["PrepareBlock"].IntValue == 18,
                $"{partySize}P IronboundStack Unpowered Block stays unscaled at 18.");
            Assert(pcs.AllCards.OfType<ThingsVakuuFoldedBulwark>().Single().DynamicVars["PrepareBlock"].IntValue == 9,
                $"{partySize}P FoldedBulwark Unpowered Block stays unscaled at 9.");
            Assert(pcs.AllCards.OfType<ThingsVakuuFoldedBulwark>().Single().DynamicVars["BlurAmount"].IntValue == 1,
                $"{partySize}P FoldedBulwark Blur stays 1.");
            Assert(pcs.AllCards.OfType<ThingsVakuuStackedWall>().Single().DynamicVars["PrepareBlock"].IntValue == 10,
                $"{partySize}P StackedWall Unpowered Block stays unscaled at 10.");
            Assert(pcs.AllCards.OfType<ThingsVakuuSiphonVitality>().Single().DynamicVars["PrepareHeal"].IntValue == 18,
                $"{partySize}P SiphonVitality Heal stays unscaled at 18.");
            Assert(pcs.AllCards.OfType<ThingsVakuuThornedDeck>().Single().DynamicVars["ThornsAmount"].IntValue == exp(3),
                $"{partySize}P ThornedDeck scales inversely: expected {exp(3)}.");
            Assert(pcs.AllCards.OfType<ThingsVakuuScorchedSurge>().Single().DynamicVars["TempStrengthGain"].IntValue == exp(4),
                $"{partySize}P ScorchedSurge TempStrength scales inversely: expected {exp(4)}.");
            Assert(pcs.AllCards.OfType<ThingsVakuuScorchedSurge>().Single().DynamicVars["StrengthLoss"].IntValue == exp(2),
                $"{partySize}P ScorchedSurge StrengthLoss scales inversely: expected {exp(2)}.");
            Assert(pcs.AllCards.OfType<ThingsVakuuScorchedSurge>().Single().DynamicVars["IdleStrengthGain"].IntValue == 1,
                $"{partySize}P ScorchedSurge IdleStrengthGain stays 1.");
            Assert(pcs.AllCards.OfType<ThingsVakuuBrittleBastion>().Single().DynamicVars["PrepareBlock"].IntValue == 17,
                $"{partySize}P BrittleBastion Unpowered Block stays unscaled at 17.");
            Assert(pcs.AllCards.OfType<ThingsVakuuBrittleBastion>().Single().DynamicVars["VulnerableAmount"].IntValue == 1,
                $"{partySize}P BrittleBastion Vuln stays 1.");
            Assert(pcs.AllCards.OfType<ThingsVakuuCoiledRestraint>().Single().DynamicVars["TempStrengthLoss"].IntValue == exp(4),
                $"{partySize}P CoiledRestraint TempStrengthLoss scales inversely: expected {exp(4)}.");
            Assert(pcs.AllCards.OfType<ThingsVakuuCoiledRestraint>().Single().DynamicVars["WeakAmount"].IntValue == 1,
                $"{partySize}P CoiledRestraint Weak stays 1.");
            Assert(pcs.AllCards.OfType<ThingsVakuuShatteredPact>().Single().DynamicVars["HpLoss"].IntValue == exp(10),
                $"{partySize}P ShatteredPact HpLoss scales inversely: expected {exp(10)}.");
            Assert(pcs.AllCards.OfType<ThingsVakuuShatteredPact>().Single().DynamicVars["VulnerableAmount"].IntValue == 1,
                $"{partySize}P ShatteredPact Vuln stays 1.");
            Assert(pcs.AllCards.OfType<ThingsVakuuSlackGrip>().Single().DynamicVars["TempStrengthLoss"].IntValue == exp(4),
                $"{partySize}P SlackGrip scales inversely: expected {exp(4)}.");
            Assert(pcs.AllCards.OfType<ThingsVakuuExposeFlaw>().Single().DynamicVars["StrengthLoss"].IntValue == 1 &&
                   pcs.AllCards.OfType<ThingsVakuuExposeFlaw>().Single().DynamicVars["VulnerableAmount"].IntValue == 1,
                $"{partySize}P ExposeFlaw keeps -1 perm Str and 1 Vuln.");
            Assert(pcs.AllCards.OfType<ThingsVakuuFeedVakuu>().Single().DynamicVars["EnergyGain"].IntValue == 1,
                $"{partySize}P FeedVakuu EnergyGain stays fixed at 1.");
            Assert(pcs.AllCards.OfType<ThingsVakuuLendEnergy>().Single().DynamicVars["EnergyGain"].IntValue == 1 &&
                   pcs.AllCards.OfType<ThingsVakuuLendEnergy>().Single().DynamicVars["StrengthGain"].IntValue == 1,
                $"{partySize}P LendEnergy stays fixed +1 EnergyGain and +1 StrengthGain.");
            Assert(pcs.AllCards.OfType<ThingsVakuuLendEnergy>().Single().DynamicVars.Energy.IntValue == 1,
                $"{partySize}P LendEnergy immediate Monster Energy stays 1.");
            Assert(pcs.AllCards.OfType<ThingsVakuuOverdrawSurge>().Single().DynamicVars.Energy.IntValue == 2 &&
                   pcs.AllCards.OfType<ThingsVakuuOverdrawSurge>().Single().DynamicVars["DrawCount"].IntValue == 2 &&
                   pcs.AllCards.OfType<ThingsVakuuOverdrawSurge>().Single().DynamicVars["StrengthGain"].IntValue == 1 &&
                   pcs.AllCards.OfType<ThingsVakuuOverdrawSurge>().Single().DynamicVars["EnergyLoss"].IntValue == 1,
                $"{partySize}P OverdrawSurge has 2E, Draw 2, +1 Str, 1-turn -1E.");

            if (partySize == 2)
            {
                // Scheme 1A: Phase 2 (real player hand) happens immediately THIS turn before Enemy Turn End,
                // so 1-stack Vulnerable applied by ExposeFlaw, BrittleBastion & ShatteredPact keeps
                // SkipNextDurationTick=false and expires cleanly at Enemy Turn End after covering Phase 2!
                ThingsVakuuRemnant boundHand = s.Hands.First(h => h.BoundPlayerNetId == p0.NetId);
                pcs.Energy = 10;
                CardModel[] vulnCards =
                [
                    pcs.AllCards.OfType<ThingsVakuuExposeFlaw>().Single(),
                    pcs.AllCards.OfType<ThingsVakuuBrittleBastion>().Single(),
                    pcs.AllCards.OfType<ThingsVakuuShatteredPact>().Single(),
                ];
                foreach (CardModel card in vulnCards)
                {
                    if (boundHand.Creature.GetPower<VulnerablePower>() is { } oldVuln)
                        await PowerCmd.Remove(oldVuln);
                    MoveToHandSilent(pcs, card);
                    await PlayCommandCardAsync(card, p0, null);
                    VulnerablePower? appliedVuln = boundHand.Creature.GetPower<VulnerablePower>();
                    Assert(appliedVuln != null && appliedVuln.Amount == 1 && !appliedVuln.SkipNextDurationTick,
                        $"2P {card.GetType().Name} applied 1 Vulnerable with SkipNextDurationTick=false (amt={appliedVuln?.Amount}, skip={appliedVuln?.SkipNextDurationTick}).");
                    await Hook.AfterSideTurnEnd(s.State, CombatSide.Enemy, s.State.Enemies.ToArray());
                    Assert(boundHand.Creature.GetPower<VulnerablePower>() == null,
                        $"2P {card.GetType().Name} 1 Vulnerable expired cleanly at Enemy Turn End after covering Phase 2.");
                }
            }
        }
    }

    private static async Task CheckMultiplayerStanceBonusesDeadHandFallbackAndFeedVakuu()
    {
        Fixture s = await CreateScenario(players: 3, ascension: 0);
        ThingsVakuuRemnant clawHand = s.Hands.First(h => h.Stance == VakuuHandStance.Claw);
        ThingsVakuuRemnant bastionHand = s.Hands.First(h => h.Stance == VakuuHandStance.Bastion);
        ThingsVakuuRemnant hexHand = s.Hands.First(h => h.Stance == VakuuHandStance.Hex);

        // Verify Stance dynamic bonus effects!
        clawHand.QueueAttack(5, 1);
        Assert(clawHand.NextMove.Intents.OfType<SingleAttackIntent>().Single().GetTotalDamage(s.Players.Select(p => p.Creature), clawHand.Creature) == 6,
            "Claw stance adds +1 damage to queued attack (5 -> 6).");
        // Verify Claw stance does NOT buff Instinctive Backlash.
        clawHand.QueueInstinctBacklash(10);
        Assert(clawHand.QueuedInstinctBacklash == 10, "Claw stance does not buff Instinctive Backlash (stays 10).");

        // Bastion stance: +3 Block, +3 Heal, +3 Plating; Blur and Artifact do NOT scale with Stance.
        await CreatureCmd.Damage(Choice, bastionHand.Creature, 40m, MegaCrit.Sts2.Core.ValueProps.ValueProp.Unblockable | MegaCrit.Sts2.Core.ValueProps.ValueProp.Unpowered, null, null);
        int bastionHpBefore = bastionHand.Creature.CurrentHp;
        bastionHand.QueueBlock(14);
        bastionHand.QueueBlur(1);
        bastionHand.QueueHeal(22);
        bastionHand.QueuePlating(6);
        bastionHand.QueueArtifact(1);
        await bastionHand.PerformMove();
        Assert(bastionHand.Creature.Block == 17, $"Bastion stance adds +3 Block (14 -> 17, got {bastionHand.Creature.Block}).");
        Assert(bastionHand.Creature.GetPower<BlurPower>()?.Amount == 1, "Blur is exempted from Bastion stance bonus (stays 1).");
        Assert(bastionHand.Creature.CurrentHp - bastionHpBefore == 25,
            $"Bastion stance adds +3 Heal (22 -> 25, got {bastionHand.Creature.CurrentHp - bastionHpBefore}).");
        int expected3PPlating = 6 + ThingsVakuuHandStancePower.BastionBlockBonus;
        PlatingPower? bastionPlating = bastionHand.Creature.GetPower<PlatingPower>();
        Assert(bastionPlating?.Amount == expected3PPlating,
            $"Bastion stance adds +3 Plating (6 -> 9, exact un-multiplied in 3P -> {expected3PPlating}, got {bastionPlating?.Amount}).");
        Assert(!bastionPlating!.DynamicVars.TryGetValue("Decrement", out var platingDec) || platingDec.BaseValue == 1m,
            $"3P un-multiplied Plating normalizes per-turn decay Decrement to 1 (got {platingDec?.BaseValue}).");
        const int expected3PArtifact = 1;
        Assert(bastionHand.Creature.GetPower<ArtifactPower>()?.Amount == expected3PArtifact,
            $"Artifact does not receive Bastion stance bonus and stays exact un-multiplied in 3P ({expected3PArtifact}, got {bastionHand.Creature.GetPower<ArtifactPower>()?.Amount}).");

        // Hex stance: +1 Thorns, +1 Weak/Vuln/Frail, +1 Burn/Slimed/Dazed; Strength, Ritual, and Artifact are EXEMPTED!
        hexHand.QueueStrength(3);
        hexHand.QueueThorns(3);
        hexHand.QueueRitual(2);
        hexHand.QueueDebuffPlayers(2, 1, 2);
        hexHand.QueueBurnsToVakuu(2);
        hexHand.QueueSlimedToVakuu(2);
        hexHand.QueueDazedToVakuu(2);
        int p0BurnsBefore = s.Players[0].PlayerCombatState!.DiscardPile.Cards.Count(c => c is Burn);
        int p0SlimedBefore = s.Players[0].PlayerCombatState!.DiscardPile.Cards.Count(c => c is Slimed);
        int p0DazedBefore = s.Players[0].PlayerCombatState!.DrawPile.Cards.Count(c => c is Dazed);
        await hexHand.PerformMove();
        Assert(hexHand.Creature.GetPower<StrengthPower>()?.Amount == 3,
            $"Hex stance does NOT buff Strength (stays 3, got {hexHand.Creature.GetPower<StrengthPower>()?.Amount}).");
        Assert(hexHand.Creature.GetPower<ThornsPower>()?.Amount == 4, "Hex stance adds +1 Thorns (3 -> 4).");
        Assert(hexHand.Creature.GetPower<RitualPower>()?.Amount == 2,
            $"Hex stance does NOT buff Ritual (stays 2, got {hexHand.Creature.GetPower<RitualPower>()?.Amount}).");
        Assert(s.Players[0].Creature.GetPower<WeakPower>()?.Amount == 3, "Hex stance adds +1 Weak (2 -> 3).");
        Assert(s.Players[0].Creature.GetPower<VulnerablePower>()?.Amount == 2, "Hex stance adds +1 Vulnerable (1 -> 2).");
        Assert(s.Players[0].Creature.GetPower<FrailPower>()?.Amount == 3, "Hex stance adds +1 Frail (2 -> 3).");
        int p0BurnsAfter = s.Players[0].PlayerCombatState!.DiscardPile.Cards.Count(c => c is Burn);
        int p0SlimedAfter = s.Players[0].PlayerCombatState!.DiscardPile.Cards.Count(c => c is Slimed);
        int p0DazedAfter = s.Players[0].PlayerCombatState!.DrawPile.Cards.Count(c => c is Dazed);
        Assert(p0BurnsAfter - p0BurnsBefore == 3, $"Hex stance adds +1 Burn (2 -> 3, got {p0BurnsAfter - p0BurnsBefore}).");
        Assert(p0SlimedAfter - p0SlimedBefore == 3, $"Hex stance adds +1 Slimed (2 -> 3, got {p0SlimedAfter - p0SlimedBefore}).");
        Assert(p0DazedAfter - p0DazedBefore == 3, $"Hex stance adds +1 Dazed (2 -> 3, got {p0DazedAfter - p0DazedBefore}).");

        // Verify MP dynamic TargetType:
        // While P0's bound hand is alive -> CasualSwipe has TargetType.None.
        Player p0 = s.Players[0];
        Player p1 = s.Players[1];
        ThingsVakuuProxyPower proxy0 = p0.Creature.GetPower<ThingsVakuuProxyPower>()!;
        ThingsVakuuProxyPower proxy1 = p1.Creature.GetPower<ThingsVakuuProxyPower>()!;
        p0.PlayerCombatState!.Energy = 3;
        await EnterMonsterPhaseViaAutoPrePlayAsync(s.State, p0);

        ThingsVakuuCasualSwipe swipe = p0.PlayerCombatState.AllCards.OfType<ThingsVakuuCasualSwipe>().First();
        ThingsVakuuFeedVakuu feed = p0.PlayerCombatState.AllCards.OfType<ThingsVakuuFeedVakuu>().First();

        Assert(swipe.TargetType == TargetType.None, "While P0's bound hand is alive, CasualSwipe uses TargetType.None.");
        Assert(feed.TargetType == TargetType.AnyAlly, "In MP, FeedVakuu uses TargetType.AnyAlly.");
        Assert(feed.IsValidTarget(p0.Creature), "In MP, FeedVakuu allows targeting self.");
        Assert(feed.IsValidTarget(p1.Creature), "In MP, FeedVakuu allows targeting teammate P1.");

        // Play FeedVakuu targeting teammate P1 (fixed +1 bonus energy, Exhaust)
        MoveToHandSilent(p0.PlayerCombatState, feed);
        await PlayCommandCardAsync(feed, p0, p1.Creature);
        Assert(feed.Pile?.Type == PileType.Exhaust, "FeedVakuu exhausts in multiplayer.");
        Assert(proxy1.PendingVakuuBonusEnergy == 1 && proxy0.PendingVakuuBonusEnergy == 0,
            $"FeedVakuu targeting teammate P1 grants fixed +1 bonus energy to P1 (got P1={proxy1.PendingVakuuBonusEnergy}, P0={proxy0.PendingVakuuBonusEnergy}).");

        // Kill P0's bound hand -> swipe.TargetType MUST switch dynamically to TargetType.AnyEnemy!
        ThingsVakuuRemnant p0Hand = s.Hands.First(h => h.BoundPlayerNetId == p0.NetId);
        ThingsVakuuRemnant p1Hand = s.Hands.First(h => h.BoundPlayerNetId == p1.NetId);
        await CreatureCmd.Kill(p0Hand.Creature);
        Assert(p0Hand.Creature.IsDead && p1Hand.Creature.IsAlive, "P0's bound hand is dead while P1's hand survives.");
        Assert(swipe.TargetType == TargetType.AnyEnemy, "When bound hand dies, command card dynamically switches to TargetType.AnyEnemy.");

        // Play swipe explicitly targeting surviving p1Hand!
        p1Hand.ResetForPlayerTurn();
        MoveToHandSilent(p0.PlayerCombatState, swipe);
        await PlayCommandCardAsync(swipe, p0, p1Hand.Creature);
        Assert(p1Hand.NextMove.Id == ThingsVakuuRemnant.ComposedMoveId && p1Hand.NextMove.Intents.OfType<AttackIntent>().Any(),
            "P0 successfully commanded surviving P1 hand after P0's own hand died.");
    }

    private static async Task CheckRelicAndPowerCompatibility()
    {
        Fixture s = await CreateScenario(players: 1, ascension: 0);
        Player p = s.Player;
        PlayerCombatState pcs = p.PlayerCombatState!;
        ThingsVakuuProxyPower proxy = p.Creature.GetPower<ThingsVakuuProxyPower>()!;

        // Attach VelvetChoker, ConfusedPower, CorruptionPower BEFORE entering Phase 1 Command Hand!
        var choker = ModelDb.Relic<VelvetChoker>().ToMutable();
        await RelicCmd.Obtain(choker, p);
        await PowerCmd.Apply<ConfusedPower>(Choice, p.Creature, 1, p.Creature, null);
        await PowerCmd.Apply<CorruptionPower>(Choice, p.Creature, 1, p.Creature, null);

        pcs.Energy = 3;
        await EnterMonsterPhaseViaAutoPrePlayAsync(s.State, p);
        Assert(proxy.IsInMonsterPhase && !CombatManager.Instance.IsPlayerReadyToEndTurn(p),
            "Entered Phase 1 Command Hand cleanly with VelvetChoker/ConfusedPower/CorruptionPower active.");

        // Verify ConfusedPower & CorruptionPower did NOT alter Monster Command Card costs or make skills Exhaust!
        foreach (CardModel card in pcs.Hand.Cards)
        {
            Assert(card.EnergyCost.GetWithModifiers(CostModifiers.All) == card.EnergyCost.Canonical,
                $"Confused/Corruption did NOT corrupt cost of {card.Id.Entry} (expected {card.EnergyCost.Canonical}, got {card.EnergyCost.GetWithModifiers(CostModifiers.All)}).");
            Assert(choker.ShouldPlay(card, AutoPlayType.None),
                $"VelvetChoker allows playing Monster Command card {card.Id.Entry}.");
        }

        // Attach universal Phase 1 Hook isolation test powers: Afterimage, FeelNoPain, DarkEmbrace, Burst!
        await PowerCmd.Apply<AfterimagePower>(Choice, p.Creature, 2, p.Creature, null);
        await PowerCmd.Apply<FeelNoPainPower>(Choice, p.Creature, 4, p.Creature, null);
        await PowerCmd.Apply<DarkEmbracePower>(Choice, p.Creature, 1, p.Creature, null);
        await PowerCmd.Apply<BurstPower>(Choice, p.Creature, 1, p.Creature, null);
        await CreatureCmd.LoseBlock(Choice, p.Creature, p.Creature.Block, null);
        pcs.Energy = 6;

        // Verify Corruption does NOT exhaust non-exhaust Monster Skills like StackedWall or InkMire,
        // and Afterimage / Burst do NOT trigger on Monster Command cards!
        var wall = pcs.AllCards.OfType<ThingsVakuuStackedWall>().Single();
        MoveToHandSilent(pcs, wall);
        await PlayCommandCardAsync(wall, p, null);
        Assert(wall.Pile?.Type == PileType.Discard,
            $"CorruptionPower did NOT exhaust non-exhaust Monster Skill StackedWall (pile={wall.Pile?.Type}).");
        Assert(p.Creature.Block == 0,
            $"AfterimagePower did NOT grant Block when playing StackedWall (block={p.Creature.Block}).");
        Assert(p.Creature.GetPowerAmount<BurstPower>() == 1,
            $"BurstPower did NOT trigger or decrement on Monster Skill StackedWall (amt={p.Creature.GetPowerAmount<BurstPower>()}).");

        var inkMire = pcs.AllCards.OfType<ThingsVakuuInkMire>().Single();
        MoveToHandSilent(pcs, inkMire);
        await PlayCommandCardAsync(inkMire, p, null);
        Assert(inkMire.Pile?.Type == PileType.Discard,
            $"CorruptionPower did NOT exhaust non-exhaust Monster Skill InkMire (pile={inkMire.Pile?.Type}).");

        // Verify Exhaust Monster Skill (ThornedDeck) does NOT trigger FeelNoPain, DarkEmbrace, Afterimage, or Burst!
        var thorned = pcs.AllCards.OfType<ThingsVakuuThornedDeck>().Single();
        MoveToHandSilent(pcs, thorned);
        int handBeforeExhaust = pcs.Hand.Cards.Count;
        await PlayCommandCardAsync(thorned, p, null);
        Assert(thorned.Pile?.Type == PileType.Exhaust, "ThornedDeck exhausts normally.");
        Assert(p.Creature.Block == 0,
            $"FeelNoPainPower/AfterimagePower did NOT grant Block on Monster Command exhaust (block={p.Creature.Block}).");
        Assert(pcs.Hand.Cards.Count == handBeforeExhaust - 1,
            $"DarkEmbracePower did NOT draw on Monster Command exhaust ({handBeforeExhaust} -> {pcs.Hand.Cards.Count}).");
        Assert(p.Creature.GetPowerAmount<BurstPower>() == 1,
            $"BurstPower still untouched after exhausting Monster Skill (amt={p.Creature.GetPowerAmount<BurstPower>()}).");

        // Verify Hook.AfterCardDrawn isolation on mid-phase OverdrawSurge (+2 draws keep canonical cost despite ConfusedPower).
        var overdraw = pcs.AllCards.OfType<ThingsVakuuOverdrawSurge>().Single();
        MoveToHandSilent(pcs, overdraw);
        await PlayCommandCardAsync(overdraw, p, null);
        foreach (CardModel drawn in pcs.Hand.Cards)
        {
            Assert(drawn.EnergyCost.GetWithModifiers(CostModifiers.All) == drawn.EnergyCost.Canonical,
                $"ConfusedPower did NOT alter cost of mid-phase drawn {drawn.Id.Entry}.");
        }

        // Exit Phase 1 -> Phase 2 (Real Player Turn)
        await MoveAllMonsterHandToDiscard(pcs);
        pcs.Energy = 0;
        await ExitMonsterPhaseViaEndTurnActionAsync(p);
        Assert(!proxy.IsInMonsterPhase && !CombatManager.Instance.IsPlayerReadyToEndTurn(p),
            "Exited Phase 1 cleanly into Phase 2 (Real Player Turn).");

        // Verify real player Skill cards STILL benefit from BurstPower in Phase 2!
        CardModel realSkill = pcs.AllCards.First(c => c.Type == CardType.Skill);
        int realPlayCount = Hook.ModifyCardPlayCount(s.State, realSkill, 1, null, out List<AbstractModel> realMods);
        Assert(realPlayCount == 2 && realMods.Count == 1,
            $"Real player Skill still receives BurstPower ModifyCardPlayCount in Phase 2 (got count={realPlayCount}, mods={realMods.Count}).");

        // Scheme 1A: Playing VoidForm in Phase 2 ends the player's turn directly!
        pcs.Energy = 3;
        CardModel voidForm = s.State.CreateCard<VoidForm>(p);
        await CardPileCmd.AddGeneratedCardToCombat(voidForm, PileType.Hand, null);
        await PlayCommandCardAsync(voidForm, p, null);
        Assert(p.Creature.HasPower<VoidFormPower>(), "VoidForm applied VoidFormPower in Phase 2.");
        Assert(!proxy.IsInMonsterPhase && CombatManager.Instance.IsPlayerReadyToEndTurn(p),
            "Scheme 1A: VoidForm played in Phase 2 ends turn directly.");

        // Verify StackedWall was NOT double-played by BurstPower (Block == 10, NOT 20; Thorns == 3, NOT 6).
        s.State.CurrentSide = CombatSide.Enemy;
        await s.Hand.PerformMove();
        Assert(s.Hand.Creature.Block == 10,
            $"BurstPower did NOT double-play StackedWall (expected 10 Block, got {s.Hand.Creature.Block}).");
        Assert(s.Hand.Creature.GetPowerAmount<ThornsPower>() == 3,
            $"BurstPower did NOT double-play ThornedDeck (expected 3 Thorns, got {s.Hand.Creature.GetPowerAmount<ThornsPower>()}).");
    }

    private static async Task CheckAscensionNineCommandScaling()
    {
        // A8 (ToughEnemies only): Heal, Plating, Block, and self-HP-loss cards scale; DeadlyEnemies cards stay at base!
        Fixture sA8 = await CreateScenario(players: 1, ascension: 8);
        Player pA8 = sA8.Player;
        PlayerCombatState pcsA8 = pA8.PlayerCombatState!;
        ThingsVakuuProxyPower proxyA8 = pA8.Creature.GetPower<ThingsVakuuProxyPower>()!;
        pcsA8.Energy = 3;
        await EnterMonsterPhaseViaAutoPrePlayAsync(sA8.State, pA8);
        Assert(pcsA8.AllCards.OfType<ThingsVakuuGuardedStrike>().First().DynamicVars["PrepareBlock"].IntValue == 12, "A8 ToughEnemies GuardedStrike Block = 12.");
        Assert(pcsA8.AllCards.OfType<ThingsVakuuGuardedStrike>().First().DynamicVars["PrepareDamage"].IntValue == 14, "A8 GuardedStrike Damage stays 14 until A9.");
        Assert(pcsA8.AllCards.OfType<ThingsVakuuStackedWall>().Single().DynamicVars["PrepareBlock"].IntValue == 12, "A8 ToughEnemies StackedWall Block = 12.");
        Assert(pcsA8.AllCards.OfType<ThingsVakuuSealedWard>().Single().DynamicVars["PrepareBlock"].IntValue == 9, "A8 ToughEnemies SealedWard Block = 9.");
        Assert(pcsA8.AllCards.OfType<ThingsVakuuSiphonVitality>().Single().DynamicVars["PrepareHeal"].IntValue == 22, "A8 ToughEnemies SiphonVitality = 22.");
        Assert(pcsA8.AllCards.OfType<ThingsVakuuGildedBinding>().Single().DynamicVars["PlatingAmount"].IntValue == 8, "A8 ToughEnemies GildedBinding = 8.");
        Assert(pcsA8.AllCards.OfType<ThingsVakuuFoldedBulwark>().Single().DynamicVars["PrepareBlock"].IntValue == 11, "A8 ToughEnemies FoldedBulwark Block = 11.");
        Assert(pcsA8.AllCards.OfType<ThingsVakuuIronboundStack>().Single().DynamicVars["PrepareBlock"].IntValue == 22, "A8 ToughEnemies IronboundStack Block = 22.");
        Assert(pcsA8.AllCards.OfType<ThingsVakuuBrittleBastion>().Single().DynamicVars["PrepareBlock"].IntValue == 20, "A8 ToughEnemies BrittleBastion Block = 20.");
        Assert(pcsA8.AllCards.OfType<ThingsVakuuShatteredPact>().Single().DynamicVars["HpLoss"].IntValue == 8, "A8 ToughEnemies ShatteredPact HpLoss = 8.");
        Assert(pcsA8.AllCards.OfType<ThingsVakuuShatteredPact>().Single().DynamicVars["StrengthGain"].IntValue == 1, "A8 ShatteredPact StrengthGain stays 1 until A9.");
        Assert(pcsA8.AllCards.OfType<ThingsVakuuCasualSwipe>().First().DynamicVars["PrepareDamage"].IntValue == 10, "A8 CasualSwipe stays 10 until A9.");
        Assert(pcsA8.AllCards.OfType<ThingsVakuuDeckSlam>().First().DynamicVars["PrepareDamage"].IntValue == 20, "A8 DeckSlam stays 20 until A9.");
        Assert(pcsA8.AllCards.OfType<ThingsVakuuDrawPower>().Single().DynamicVars["StrengthGain"].IntValue == 2, "A8 DrawPower stays 2 until A9.");
        Assert(proxyA8.DynamicVars["BacklashQuota"].IntValue == 2 &&
               proxyA8.DynamicVars["UnplayedAttackBacklash"].IntValue == 8 &&
               proxyA8.DynamicVars["UnspentEnergyBacklash"].IntValue == 5,
            $"A8 backlash DynamicVars stay at quota=2, base 8/5 until A9 (got {proxyA8.DynamicVars["UnplayedAttackBacklash"].IntValue}/{proxyA8.DynamicVars["UnspentEnergyBacklash"].IntValue}).");

        Fixture s = await CreateScenario(players: 1, ascension: 9);
        Player p = s.Player;
        PlayerCombatState pcs = p.PlayerCombatState!;
        ThingsVakuuProxyPower proxy = p.Creature.GetPower<ThingsVakuuProxyPower>()!;

        pcs.Energy = 3;
        await EnterMonsterPhaseViaAutoPrePlayAsync(s.State, p);
        Assert(pcs.AllCards.OfType<ThingsVakuuCasualSwipe>().First().DynamicVars["PrepareDamage"].IntValue == 12, "A9 CasualSwipe = 12.");
        Assert(pcs.AllCards.OfType<ThingsVakuuCardFlurry>().First().DynamicVars["PrepareDamage"].IntValue == 7, "A9 CardFlurry = 7x2.");
        Assert(pcs.AllCards.OfType<ThingsVakuuGuardedStrike>().First().DynamicVars["PrepareDamage"].IntValue == 16, "A9 GuardedStrike = 16.");
        Assert(pcs.AllCards.OfType<ThingsVakuuGuardedStrike>().First().DynamicVars["PrepareBlock"].IntValue == 12, "A9 GuardedStrike Block = 12.");
        Assert(pcs.AllCards.OfType<ThingsVakuuDeckSlam>().First().DynamicVars["PrepareDamage"].IntValue == 24, "A9 DeckSlam = 24.");
        Assert(pcs.AllCards.OfType<ThingsVakuuCardStorm>().First().DynamicVars["PrepareDamage"].IntValue == 8 &&
               pcs.AllCards.OfType<ThingsVakuuCardStorm>().First().DynamicVars["Hits"].IntValue == 3, "A9 CardStorm = 8x3.");
        Assert(pcs.AllCards.OfType<ThingsVakuuStackedWall>().Single().DynamicVars["PrepareBlock"].IntValue == 12, "A9 StackedWall Block = 12.");
        Assert(pcs.AllCards.OfType<ThingsVakuuDrawPower>().Single().DynamicVars["StrengthGain"].IntValue == 3, "A9 DrawPower Str = 3.");
        Assert(pcs.AllCards.OfType<ThingsVakuuSiphonVitality>().Single().DynamicVars["PrepareHeal"].IntValue == 22, "A9 SiphonVitality = 22.");
        Assert(pcs.AllCards.OfType<ThingsVakuuThornedDeck>().Single().DynamicVars["ThornsAmount"].IntValue == 4, "A9 ThornedDeck = 4.");
        Assert(pcs.AllCards.OfType<ThingsVakuuSealedWard>().Single().DynamicVars["PrepareBlock"].IntValue == 9, "A9 SealedWard Block = 9.");
        Assert(pcs.AllCards.OfType<ThingsVakuuSealedWard>().Single().DynamicVars["ArtifactAmount"].IntValue == 1, "A9 SealedWard Artifact = 1.");
        Assert(pcs.AllCards.OfType<ThingsVakuuGildedBinding>().Single().DynamicVars["PlatingAmount"].IntValue == 8, "A9 GildedBinding = 8.");
        Assert(pcs.AllCards.OfType<ThingsVakuuForbiddenRitual>().Single().DynamicVars["RitualAmount"].IntValue == 2, "A9 ForbiddenRitual = 2.");
        Assert(pcs.AllCards.OfType<ThingsVakuuInkMire>().Single().DynamicVars["FrailAmount"].IntValue == 2, "A9 InkMire Frail = 2.");
        Assert(pcs.AllCards.OfType<ThingsVakuuInkMire>().Single().DynamicVars["SlimedCount"].IntValue == 2, "A9 InkMire Slimed = 2.");
        Assert(pcs.AllCards.OfType<ThingsVakuuDazeCascade>().First().DynamicVars["PrepareDamage"].IntValue == 11, "A9 DazeCascade = 11.");
        Assert(pcs.AllCards.OfType<ThingsVakuuDazeCascade>().First().DynamicVars["DazedCount"].IntValue == 1, "A9 DazeCascade Dazed = 1.");
        Assert(pcs.AllCards.OfType<ThingsVakuuFoldedBulwark>().Single().DynamicVars["PrepareBlock"].IntValue == 11, "A9 FoldedBulwark Block = 11.");
        Assert(pcs.AllCards.OfType<ThingsVakuuIronboundStack>().Single().DynamicVars["PrepareBlock"].IntValue == 22, "A9 IronboundStack Block = 22.");
        Assert(pcs.AllCards.OfType<ThingsVakuuScorchedSurge>().Single().DynamicVars["TempStrengthGain"].IntValue == 5, "A9 ScorchedSurge TempStr = 5.");
        Assert(pcs.AllCards.OfType<ThingsVakuuBrittleBastion>().Single().DynamicVars["PrepareBlock"].IntValue == 20, "A9 BrittleBastion Block = 20.");
        Assert(pcs.AllCards.OfType<ThingsVakuuCoiledRestraint>().Single().DynamicVars["TempStrengthLoss"].IntValue == 3, "A9 CoiledRestraint TempStrLoss = 3.");
        Assert(pcs.AllCards.OfType<ThingsVakuuCoiledRestraint>().Single().DynamicVars["WeakAmount"].IntValue == 1, "A9 CoiledRestraint Weak = 1.");
        Assert(pcs.AllCards.OfType<ThingsVakuuCoiledRestraint>().Single().DynamicVars["StrengthGain"].IntValue == 2, "A9 CoiledRestraint StrGain = 2.");
        Assert(pcs.AllCards.OfType<ThingsVakuuShatteredPact>().Single().DynamicVars["HpLoss"].IntValue == 8, "A9 ShatteredPact HpLoss = 8.");
        Assert(pcs.AllCards.OfType<ThingsVakuuShatteredPact>().Single().DynamicVars["StrengthGain"].IntValue == 2, "A9 ShatteredPact StrGain = 2.");
        Assert(pcs.AllCards.OfType<ThingsVakuuFeedVakuu>().Single().DynamicVars["EnergyGain"].IntValue == 1, "A9 FeedVakuu VakuuGain = 1.");
        Assert(pcs.AllCards.OfType<ThingsVakuuLendEnergy>().Single().DynamicVars["EnergyGain"].IntValue == 1 &&
               pcs.AllCards.OfType<ThingsVakuuLendEnergy>().Single().DynamicVars["StrengthGain"].IntValue == 1, "A9 LendEnergy = +1E / +1 Str.");
        Assert(proxy.DynamicVars["BacklashQuota"].IntValue == 2 &&
               proxy.DynamicVars["UnplayedAttackBacklash"].IntValue == 10 &&
               proxy.DynamicVars["UnspentEnergyBacklash"].IntValue == 6,
            $"A9 backlash DynamicVars scale to 10/6 (got {proxy.DynamicVars["UnplayedAttackBacklash"].IntValue}/{proxy.DynamicVars["UnspentEnergyBacklash"].IntValue}).");
    }

    private static async Task CheckInstinctiveBacklashAndLivePreview()
    {
        // 1) Verify multiplayer backlash scaling helper (1P solo, 2P-4P 1/N rounded away from zero, 5P+ integer floor min 1).
        int[] expectedAtkA0 = [8, 4, 3, 2, 1, 1, 1, 1];
        int[] expectedAtkA9 = [10, 5, 3, 3, 2, 1, 1, 1];
        int[] expectedEngA0 = [5, 3, 2, 1, 1, 1, 1, 1];
        int[] expectedEngA9 = [6, 3, 2, 2, 1, 1, 1, 1];
        for (int n = 1; n <= 8; n++)
        {
            Assert(ThingsVakuuProxyPower.ScaleBacklashForPlayers(8, n) == expectedAtkA0[n - 1],
                $"{n}P A0 Atk backlash = {expectedAtkA0[n - 1]}.");
            Assert(ThingsVakuuProxyPower.ScaleBacklashForPlayers(10, n) == expectedAtkA9[n - 1],
                $"{n}P A9 Atk backlash = {expectedAtkA9[n - 1]}.");
            Assert(ThingsVakuuProxyPower.ScaleBacklashForPlayers(5, n) == expectedEngA0[n - 1],
                $"{n}P A0 Energy backlash = {expectedEngA0[n - 1]}.");
            Assert(ThingsVakuuProxyPower.ScaleBacklashForPlayers(6, n) == expectedEngA9[n - 1],
                $"{n}P A9 Energy backlash = {expectedEngA9[n - 1]}.");
        }

        // 2) Live preview on Phase 1 entry matches 2-Attack quota (hiding unspent Energy while blocked),
        //    ignores Strength/Weak/Vulnerable, never double-counts on exit, and executes as ONE blockable unpowered hit!
        Fixture s = await CreateScenario(players: 1, ascension: 0, seed: "vakuu-backlash-live");
        Player p = s.Player;
        PlayerCombatState pcs = p.PlayerCombatState!;
        ThingsVakuuProxyPower proxy = p.Creature.GetPower<ThingsVakuuProxyPower>()!;

        pcs.Energy = 3;
        await EnterMonsterPhaseViaAutoPrePlayAsync(s.State, p);
        int drawnAttacks = pcs.Hand.Cards.Count(c => c is ThingsVakuuCommandCard && c.Type == CardType.Attack);
        int expectedInitial = Math.Min(drawnAttacks, ThingsVakuuProxyPower.BacklashAttackQuota) * 8;
        Assert(proxy.ComputePendingBacklashDamage() == expectedInitial,
            $"Initial live pending backlash (blocked, energy hidden) = min({drawnAttacks},2)*8 = {expectedInitial} (got {proxy.ComputePendingBacklashDamage()}).");
        Assert(proxy.ComputePendingBacklashDamage(includeEnergyWhileBlocked: true) == expectedInitial + 3 * 5,
            $"Commit breakdown includes 3*5 unspent energy = {expectedInitial + 15} (got {proxy.ComputePendingBacklashDamage(includeEnergyWhileBlocked: true)}).");
        if (expectedInitial > 0)
        {
            SingleAttackIntent? initIntent = FindBacklashIntent(s.Hand.NextMove.Intents);
            Assert(s.Hand.NextMove.Id == ThingsVakuuRemnant.ComposedMoveId &&
                   initIntent != null &&
                   GetBacklashIsPendingPreview(initIntent) &&
                   GetBacklashCountedEnergy(initIntent) == 0 &&
                   initIntent.GetTotalDamage(s.Players.Select(pl => pl.Creature), s.Hand.Creature) == expectedInitial,
                "Phase 1 entry immediately populates live pending InstinctiveBacklashIntent without energy inflation.");
        }

        // Force exact hand: 2x DeckSlam (Attack, 2E each) + StackedWall (Skill, 1E), 2E remaining.
        await MoveAllMonsterHandToDiscard(pcs);
        var slams = pcs.AllCards.OfType<ThingsVakuuDeckSlam>().ToList();
        var wall = pcs.AllCards.OfType<ThingsVakuuStackedWall>().Single();
        MoveToHandSilent(pcs, slams[0]);
        MoveToHandSilent(pcs, slams[1]);
        MoveToHandSilent(pcs, wall);
        pcs.Energy = 2;

        // Stack +6 Strength + 2 Weak on Hand and 2 Vulnerable on Player to prove backlash ignores powered modifiers!
        await PowerCmd.Apply<StrengthPower>(Choice, s.Hand.Creature, 6, s.Hand.Creature, null);
        await PowerCmd.Apply<WeakPower>(Choice, s.Hand.Creature, 2, p.Creature, null);
        await PowerCmd.Apply<VulnerablePower>(Choice, p.Creature, 2, s.Hand.Creature, null);
        proxy.RefreshBoundOrFallbackHandIntent();

        // Still blocked at 2E (can play DeckSlam or StackedWall) -> unspent energy excluded -> 2*8 = 16!
        Assert(FindBacklashIntent(s.Hand.NextMove.Intents) is { } blockedIntent &&
               blockedIntent.GetTotalDamage(s.Players.Select(pl => pl.Creature), s.Hand.Creature) == 16 &&
               GetBacklashIsPendingPreview(blockedIntent) &&
               GetBacklashCountedEnergy(blockedIntent) == 0,
            "Unpowered live backlash preview stays exact 16 despite +6 Str, 2 Weak, and 2 Vulnerable (energy hidden while blocked).");

        // Play StackedWall (1E Skill) -> 1E left with ONLY two 2-cost DeckSlams in hand -> UNLOCKED!
        // Now energy-bricked unlock exposes 1*5 energy backlash -> 2*8 + 1*5 = 21!
        await PlayCommandCardAsync(wall, p, null);
        Assert(pcs.Energy == 1 && !ThingsVakuuProxyPower.IsMonsterPhaseBlockingEndTurn(p),
            "After 1E Skill with only 2E cards left, Play Hand button unlocks.");
        Assert(proxy.ComputePendingBacklashDamage() == 21,
            $"Unlocked hand with 2 unplayed Attacks + 1 unspent Energy shows 2*8 + 1*5 = 21 (got {proxy.ComputePendingBacklashDamage()}).");
        Assert(FindBacklashIntent(s.Hand.NextMove.Intents) is { } unlockedIntent &&
               unlockedIntent.GetTotalDamage(s.Players.Select(pl => pl.Creature), s.Hand.Creature) == 21 &&
               GetBacklashIsPendingPreview(unlockedIntent) &&
               GetBacklashCountedAttacks(unlockedIntent) == 2 &&
               GetBacklashCountedEnergy(unlockedIntent) == 1,
            "Live intent immediately exposes 21 backlash (2 Attacks + 1 Energy) once unlocked.");

        // Exit Phase 1 -> commits 21 ONCE with ZERO double-counting and flips IsPendingPreview -> false!
        await ExitMonsterPhaseViaEndTurnActionAsync(p);
        Assert(!proxy.IsInMonsterPhase && proxy.ComputePendingBacklashDamage() == 0,
            "After Phase 1 exit, pending backlash drops to 0.");
        Assert(s.Hand.QueuedInstinctBacklash == 21,
            $"Committed QueuedInstinctBacklash is exact 21 (got {s.Hand.QueuedInstinctBacklash}).");
        SingleAttackIntent? committedIntent = FindBacklashIntent(s.Hand.NextMove.Intents);
        Assert(committedIntent != null &&
               !GetBacklashIsPendingPreview(committedIntent) &&
               committedIntent.GetTotalDamage(s.Players.Select(pl => pl.Creature), s.Hand.Creature) == 21,
            "Zero double-counting: committed InstinctiveBacklashIntent displays exact 21 with IsPendingPreview=false.");

        // Give player 10 Block and execute: exact 21 - 10 = 11 HP lost (ONE single blockable unpowered hit!).
        await CreatureCmd.LoseBlock(Choice, p.Creature, p.Creature.Block, null);
        await CreatureCmd.GainBlock(p.Creature, 10, MegaCrit.Sts2.Core.ValueProps.ValueProp.Unpowered, null);
        int hpBefore = p.Creature.CurrentHp;
        s.State.CurrentSide = CombatSide.Enemy;
        await s.Hand.PerformMove();
        Assert(hpBefore - p.Creature.CurrentHp == 11 && p.Creature.Block == 0,
            $"Backlash executed as 1 blockable unpowered hit: 21 - 10 Block = 11 HP lost (lost {hpBefore - p.Creature.CurrentHp}, blk={p.Creature.Block}).");
        Assert(s.Hand.QueuedInstinctBacklash == 0, "QueuedInstinctBacklash resets to 0 after execution.");
    }

    private static async Task CheckInstinctiveBacklashOstyInterceptionAndIntangible()
    {
        Fixture s = await CreateScenario<Necrobinder>(players: 1, ascension: 0, seed: "vakuu-backlash-osty");
        Player p = s.Player;

        // Necrobinder's BoundPhylactery summons a 1 HP Osty in BeforeCombatStart; top up to 25 HP.
        if (!p.IsOstyAlive)
        {
            await OstyCmd.Summon(Choice, p, 25, null);
        }
        else if (p.Osty!.CurrentHp < 25)
        {
            await OstyCmd.Summon(Choice, p, 25 - p.Osty.CurrentHp, null);
        }

        Assert(p.IsOstyAlive && p.Osty != null && p.Osty.CurrentHp == 25 && p.Osty.HasPower<DieForYouPower>(),
            $"Necrobinder starts with a living 25 HP Osty carrying DieForYouPower (alive={p.IsOstyAlive}, hp={p.Osty?.CurrentHp}).");
        Creature osty = p.Osty!;

        // Stack +6 Strength + 2 Weak on Hand and 2 Vulnerable on Necrobinder:
        // Backlash must STILL ignore Strength/Weak/Vulnerable while allowing Osty interception.
        await PowerCmd.Apply<StrengthPower>(Choice, s.Hand.Creature, 6, s.Hand.Creature, null);
        await PowerCmd.Apply<WeakPower>(Choice, s.Hand.Creature, 2, p.Creature, null);
        await PowerCmd.Apply<VulnerablePower>(Choice, p.Creature, 2, s.Hand.Creature, null);

        // (a1) Unblocked Backlash <= Osty HP (15 <= 25): Osty absorbs all 15; Necrobinder loses 0 HP.
        s.Hand.QueueInstinctBacklash(15);
        int preview1 = s.Hand.NextMove.Intents.OfType<SingleAttackIntent>().Single()
            .GetTotalDamage(s.Players.Select(pl => pl.Creature), s.Hand.Creature);
        Assert(preview1 == 15,
            $"Backlash intent preview ignores +6 Str / 2 Weak / 2 Vuln and stays exact 15 (got {preview1}).");

        int necroHpBefore = p.Creature.CurrentHp;
        int ostyHpBefore = osty.CurrentHp;
        s.State.CurrentSide = CombatSide.Enemy;
        await s.Hand.PerformMove();
        Assert(p.Creature.CurrentHp == necroHpBefore,
            $"Living Osty intercepts full 15 Backlash so Necrobinder loses 0 HP (lost {necroHpBefore - p.Creature.CurrentHp}).");
        Assert(p.IsOstyAlive && ostyHpBefore - osty.CurrentHp == 15 && osty.CurrentHp == 10,
            $"Osty absorbs exact 15 unscaled Backlash damage (25 -> {osty.CurrentHp}).");

        // (a2) Unblocked Backlash > remaining Osty HP (18 > 10): Osty takes 10 and dies; ONLY 8 excess spills to Necrobinder.
        s.Hand.QueueInstinctBacklash(18);
        int preview2 = s.Hand.NextMove.Intents.OfType<SingleAttackIntent>().Single()
            .GetTotalDamage(s.Players.Select(pl => pl.Creature), s.Hand.Creature);
        Assert(preview2 == 18,
            $"Backlash intent preview stays exact 18 despite +6 Str / 2 Weak / 2 Vuln (got {preview2}).");

        necroHpBefore = p.Creature.CurrentHp;
        s.State.CurrentSide = CombatSide.Enemy;
        await s.Hand.PerformMove();
        Assert(!p.IsOstyAlive && osty.IsDead && osty.CurrentHp == 0,
            $"Osty intercepts remaining 10 Backlash damage and dies (alive={p.IsOstyAlive}, hp={osty.CurrentHp}).");
        Assert(necroHpBefore - p.Creature.CurrentHp == 8,
            $"Only exact 18 - 10 = 8 excess Backlash spills to Necrobinder (lost {necroHpBefore - p.Creature.CurrentHp}).");

        // Verify unscaled backlash scope does NOT leak onto normal powered attacks:
        // Base 10 + 6 Str = 16; * 0.75 Weak = 12; * 1.5 Vuln = 18.
        s.Hand.QueueAttack(10, 1);
        int normalPreview = s.Hand.NextMove.Intents.OfType<SingleAttackIntent>().Single()
            .GetTotalDamage(s.Players.Select(pl => pl.Creature), s.Hand.Creature);
        Assert(normalPreview == 18,
            $"Normal powered attack preview still scales with +6 Str / 2 Weak / 2 Vuln to 18 (got {normalPreview}).");
        necroHpBefore = p.Creature.CurrentHp;
        s.State.CurrentSide = CombatSide.Enemy;
        await s.Hand.PerformMove();
        Assert(necroHpBefore - p.Creature.CurrentHp == 18,
            $"Normal powered attack execution still scales to 18 after Backlash scope exit (lost {necroHpBefore - p.Creature.CurrentHp}).");

        // (c) Intangible caps Instinctive Backlash via ModifyDamageCap -> 1 in BOTH intent preview and live execution.
        await PowerCmd.Apply<IntangiblePower>(Choice, p.Creature, 1, p.Creature, null);
        s.Hand.QueueInstinctBacklash(28);
        int intangiblePreview = s.Hand.NextMove.Intents.OfType<SingleAttackIntent>().Single()
            .GetTotalDamage(s.Players.Select(pl => pl.Creature), s.Hand.Creature);
        Assert(intangiblePreview == 1,
            $"Intangible caps Backlash intent preview to 1 (got {intangiblePreview}).");

        necroHpBefore = p.Creature.CurrentHp;
        s.State.CurrentSide = CombatSide.Enemy;
        await s.Hand.PerformMove();
        Assert(necroHpBefore - p.Creature.CurrentHp == 1,
            $"Intangible caps Backlash live execution to 1 matching preview (lost {necroHpBefore - p.Creature.CurrentHp}).");
    }

    private sealed class FirstCardSelector : MegaCrit.Sts2.Core.TestSupport.ICardSelector
    {
        public List<CardModel> LastOffered { get; } = [];
        public List<int> RewardPickSizes { get; } = [];

        public Task<IEnumerable<CardModel>> GetSelectedCards(IEnumerable<CardModel> options, int minSelect, int maxSelect)
        {
            LastOffered.Clear();
            LastOffered.AddRange(options);
            return Task.FromResult<IEnumerable<CardModel>>(LastOffered.Take(Math.Max(1, minSelect)).ToList());
        }

        public MegaCrit.Sts2.Core.TestSupport.CardRewardSelection GetSelectedCardReward(
            IReadOnlyList<MegaCrit.Sts2.Core.Entities.Cards.CardCreationResult> options,
            IReadOnlyList<MegaCrit.Sts2.Core.Entities.CardRewardAlternatives.CardRewardAlternative> alternatives)
        {
            RewardPickSizes.Add(options.Count);
            return new MegaCrit.Sts2.Core.TestSupport.CardRewardSelection { card = options.FirstOrDefault()?.Card };
        }
    }

    private static async Task CheckAbruptDeckEvent()
    {
        var abruptDeck = ModelDb.Event<ThingsAbruptDeck>();
        var vakuuElite = ModelDb.Encounter<ThingsVakuuRemnantElite>();

        // 1) Pool placement: Vakuu elite is NOT in any default Act elite pool; Abrupt Deck is ONLY in Glory!
        var glory = ModelDb.Act<Glory>();
        var overgrowth = ModelDb.Act<Overgrowth>();
        var underdocks = ModelDb.Act<Underdocks>();
        var hive = ModelDb.Act<Hive>();
        var depths = ModelDb.Act<ThingsDepths>();

        Assert(!glory.AllEliteEncounters.Contains(vakuuElite), "ThingsVakuuRemnantElite is NOT in default Glory elite pool.");
        Assert(!overgrowth.AllEliteEncounters.Contains(vakuuElite)
            && !underdocks.AllEliteEncounters.Contains(vakuuElite)
            && !hive.AllEliteEncounters.Contains(vakuuElite)
            && !depths.AllEliteEncounters.Contains(vakuuElite),
            "ThingsVakuuRemnantElite is NOT in any Act default elite pool.");

        Assert(glory.AllEvents.Contains(abruptDeck), "Glory.AllEvents includes ThingsAbruptDeck.");
        Assert(!overgrowth.AllEvents.Contains(abruptDeck)
            && !underdocks.AllEvents.Contains(abruptDeck)
            && !hive.AllEvents.Contains(abruptDeck)
            && !depths.AllEvents.Contains(abruptDeck),
            "ThingsAbruptDeck is exclusive to Act 3 Glory.");
        Assert(abruptDeck.IsShared, "ThingsAbruptDeck is a multiplayer shared voting event (IsShared == true).");

        // Verify portrait & zhs/eng localization resolve cleanly from mounted PCK
        var portraitTex = GD.Load<Texture2D>("res://images/events/things_abrupt_deck.png");
        Assert(portraitTex != null && portraitTex.GetWidth() == 3440 && portraitTex.GetHeight() == 1616,
            $"ThingsAbruptDeck portrait loads at 3440x1616 (got {portraitTex?.GetWidth()}x{portraitTex?.GetHeight()}).");

        foreach (string lang in new[] { "eng", "zhs" })
        {
            LocManager.Instance.SetLanguage(lang);
            string title = abruptDeck.Title.GetFormattedText();
            Assert(!string.IsNullOrWhiteSpace(title) && !title.Contains("THINGS_ABRUPT_DECK"),
                $"ThingsAbruptDeck title localized in {lang}: {title}");
            string initDesc = new LocString("events", "THINGS_ABRUPT_DECK.pages.INITIAL.description").GetFormattedText();
            Assert(!string.IsNullOrWhiteSpace(initDesc) && !initDesc.Contains("THINGS_ABRUPT_DECK"),
                $"ThingsAbruptDeck INITIAL description localized in {lang}.");
            string opt1 = new LocString("events", "THINGS_ABRUPT_DECK.pages.INITIAL.options.PICK_UNCOMMON.description").GetFormattedText();
            string opt2 = new LocString("events", "THINGS_ABRUPT_DECK.pages.INITIAL.options.TWO_REWARDS.description").GetFormattedText();
            Assert(!string.IsNullOrWhiteSpace(opt1) && !string.IsNullOrWhiteSpace(opt2),
                $"ThingsAbruptDeck option descriptions localized in {lang}.");
            Assert(opt2.Contains("[blue]1[/blue]", StringComparison.Ordinal) &&
                   !opt2.Contains("[blue]2[/blue]", StringComparison.Ordinal) &&
                   !opt2.Contains("Card Rewards", StringComparison.Ordinal),
                $"ThingsAbruptDeck TWO_REWARDS.description reflects 1 Card Reward in {lang}: {opt2}");
        }
        LocManager.Instance.SetLanguage("eng");

        // 2) Verify IsAllowed map reachability gate (Glory + reachable upcoming Elite!)
        DeactivateSyntheticCombat();
        typeof(RunManager).GetProperty("State", BindingFlags.NonPublic | BindingFlags.Instance)!
            .SetValue(RunManager.Instance, null);
        List<Player> party =
        [
            Player.CreateForNewRun<Ironclad>(UnlockState.all, 1UL),
            Player.CreateForNewRun<Silent>(UnlockState.all, 2UL),
        ];
        RunState run = ProbeRuntimeApi.CreateForNewRun(
            party,
            ActModel.GetDefaultList().Select(a => a.ToMutable()).ToList(),
            [],
            GameMode.Standard,
            0,
            "abrupt-deck-probe");
        run.CurrentActIndex = 2; // Act 3 Glory
        RunManager.Instance.SetUpTest(run, new NetSingleplayerGameService(), shouldSave: false);
        MegaCrit.Sts2.Core.Context.LocalContext.NetId = run.Players[0].NetId;
        // Generate Glory rooms so Act.PullNextEncounter(RoomType.Elite) has a real RoomSet!
        ActModel gloryAct = run.Act;
        Assert(gloryAct is Glory, "Scenario runs in Act 3 Glory.");
        gloryAct.GenerateRooms(run.Rng.UpFront, UnlockState.all, isMultiplayer: true);
        EncounterModel originalNextElite = gloryAct.PullNextEncounter(RoomType.Elite);
        Assert(originalNextElite is not ThingsVakuuRemnantElite, "Before event, next Glory Elite is vanilla.");

        // Build a synthetic StandardActMap for Glory and test both a point BEFORE an Elite and a point AFTER all Elites!
        run.Map = new StandardActMap(run.Rng.UpFront, gloryAct, isMultiplayer: true, shouldReplaceTreasureWithElites: false);
        var visitedCoords = (List<MapCoord>)HarmonyLib.AccessTools.Field(typeof(RunState), "_visitedMapCoords").GetValue(run)!;
        MapPoint? pointWithUpcomingElite = run.Map.GetAllMapPoints()
            .FirstOrDefault(mp => mp.Children.Any(c => c.PointType == MapPointType.Elite));
        Assert(pointWithUpcomingElite != null, "Glory map has a node with an upcoming Elite.");
        visitedCoords.Clear();
        visitedCoords.Add(pointWithUpcomingElite!.coord);
        Assert(abruptDeck.IsAllowed(run), "ThingsAbruptDeck.IsAllowed is TRUE when an upcoming Elite is reachable.");

        MapPoint bossParent = run.Map.BossMapPoint.parents.First();
        visitedCoords.Clear();
        visitedCoords.Add(bossParent.coord);
        Assert(!abruptDeck.IsAllowed(run), "ThingsAbruptDeck.IsAllowed is FALSE when no upcoming Elite is reachable (pre-Boss row).");

        // Restore valid position
        visitedCoords.Clear();
        visitedCoords.Add(pointWithUpcomingElite.coord);

        // 3) Test Option 1 (PICK_UNCOMMON) in 2P: both players pick an upgraded Uncommon from FULL class pool + next Elite becomes Vakuu!
        var selector = new FirstCardSelector();
#if STS2_V111_1
        using (CardSelectCmd.UseSelector(selector))
#else
        using (MegaCrit.Sts2.Core.CardSelection.CardSelectorStack.SetTestSelector(selector))
#endif
        {
            foreach (Player pl in run.Players)
            {
                var ev = (ThingsAbruptDeck)abruptDeck.ToMutable();
                await ev.BeginEvent(pl, null, isPreFinished: false);
                Assert(ev.CurrentOptions.Count == 2, "ThingsAbruptDeck presents exactly 2 options.");
                int deckBefore = pl.Deck.Cards.Count;
                await ev.CurrentOptions[0].Chosen();

                Assert(ev.IsFinished, "Option 1 finishes event cleanly.");
                Assert(selector.LastOffered.Count >= 20,
                    $"Option 1 offers full unlocked class Uncommon pool (offered {selector.LastOffered.Count} cards).");
                Assert(selector.LastOffered.All(c => c.Rarity == CardRarity.Uncommon && c.IsUpgraded),
                    "Every card offered by Option 1 is an Upgraded Uncommon.");
                Assert(pl.Deck.Cards.Count == deckBefore + 1, "Option 1 adds 1 chosen card to player Deck.");
                CardModel added = pl.Deck.Cards[^1];
                Assert(added.Rarity == CardRarity.Uncommon && added.IsUpgraded,
                    $"Added card {added.Id.Entry} is Upgraded Uncommon.");
            }
        }

        // Verify next Elite is ThingsVakuuRemnantElite, survives native RoomSet Save/Load, AND only replaces ONE elite!
        Assert(gloryAct.PullNextEncounter(RoomType.Elite) is ThingsVakuuRemnantElite,
            "After Option 1 (2P idempotent), next Glory Elite is ThingsVakuuRemnantElite.");

        var roomsField = HarmonyLib.AccessTools.Field(typeof(ActModel), "_rooms");
        var rooms = (RoomSet)roomsField.GetValue(gloryAct)!;
        var savedRooms = rooms.ToSave();
        RoomSet reloadedRooms = RoomSet.FromSave(savedRooms);
        Assert(reloadedRooms.NextEliteEncounter is ThingsVakuuRemnantElite,
            "Forced ThingsVakuuRemnantElite persists cleanly through native RoomSet.ToSave()/FromSave()!");

        gloryAct.MarkRoomVisited(RoomType.Elite);
        Assert(gloryAct.PullNextEncounter(RoomType.Elite) is not ThingsVakuuRemnantElite,
            "After defeating Vakuu once, the subsequent Elite returns to normal Glory pool (no duplicate Vakuu).");

        // 4) Test Option 2 (TWO_REWARDS): offers exact 1 CardReward of 3 cards AND does NOT touch next Elite encounter!
        run.AppendToMapPointHistory(MapPointType.Unknown, RoomType.Event, abruptDeck.Id);
        EncounterModel eliteBeforeOpt2 = gloryAct.PullNextEncounter(RoomType.Elite);
        int deckBeforeOpt2 = run.Players[0].Deck.Cards.Count;
        selector.RewardPickSizes.Clear();
#if STS2_V111_1
        using (CardSelectCmd.UseSelector(selector))
#else
        using (MegaCrit.Sts2.Core.CardSelection.CardSelectorStack.SetTestSelector(selector))
#endif
        {
            var ev2 = (ThingsAbruptDeck)abruptDeck.ToMutable();
            await ev2.BeginEvent(run.Players[0], null, isPreFinished: false);
            await ev2.CurrentOptions[1].Chosen();
            Assert(ev2.IsFinished, "Option 2 finishes event cleanly.");
        }
        Assert(selector.RewardPickSizes.SequenceEqual([3]),
            $"Option 2 genuinely offered 1 CardReward of 3 cards (got [{string.Join(",", selector.RewardPickSizes)}]).");
        Assert(run.Players[0].Deck.Cards.Count == deckBeforeOpt2 + 1,
            $"Option 2 added 1 rewarded card to player Deck ({deckBeforeOpt2} -> {run.Players[0].Deck.Cards.Count}).");
        Assert(gloryAct.PullNextEncounter(RoomType.Elite) == eliteBeforeOpt2,
            "Option 2 does NOT modify the next Elite encounter.");

        // 5) Test Config Toggle disables ThingsAbruptDeck cleanly from Glory.AllEvents
        ThingsModConfig.SetValue(ThingsModConfig.EventAbruptDeckEnabled, false);
        try
        {
            Assert(!glory.AllEvents.Contains(abruptDeck), "Disabling EventAbruptDeckEnabled removes ThingsAbruptDeck from Glory.AllEvents.");
        }
        finally
        {
            ThingsModConfig.SetValue(ThingsModConfig.EventAbruptDeckEnabled, true);
        }
        Assert(glory.AllEvents.Contains(abruptDeck), "Re-enabling EventAbruptDeckEnabled restores ThingsAbruptDeck to Glory.AllEvents.");
    }

    private static async Task CheckSurrenderAndStunSkipMonsterPhase()
    {
        MethodInfo enterMonsterPhaseMethod = typeof(ThingsVakuuProxyPower).GetMethod(
            "EnterMonsterPhaseAsync",
            BindingFlags.Instance | BindingFlags.NonPublic)!;
        MethodInfo? onTransientOverrideAppliedMethod = typeof(ThingsVakuuRemnant).GetMethod(
            "OnTransientOverrideApplied",
            BindingFlags.Instance | BindingFlags.NonPublic);
        Assert(onTransientOverrideAppliedMethod != null,
            "ThingsVakuuRemnant exposes internal void OnTransientOverrideApplied().");
        bool canEndAllPlayersTurn =
            typeof(RunManager).GetProperty("ActionExecutor")?.GetValue(RunManager.Instance) != null;

        // 1) 1P ThingsSurrender in Player Phase skips Monster Phase, survives extra player turn,
        //    blocks all Queue*/MarkSabotageTouched/RebuildLiveIntent calls, applies 1 Weak, and resets to WAITING_MOVE.
        {
            Fixture s = await CreateScenario(players: 1, ascension: 0, seed: "vakuu-surrender-1p-p1");
            Player p = s.Player;
            PlayerCombatState pcs = p.PlayerCombatState!;
            ThingsVakuuProxyPower proxy = p.Creature.GetPower<ThingsVakuuProxyPower>()!;
            pcs.Energy = 3;

            Assert(ThingsVakuuProxyPower.HasControllableHandForPlayer(p), "1P starts with a controllable Ghost Hand.");
            Assert(ThingsVakuuProxyPower.NeedsMonsterPhaseTransition(p), "1P starts needing Monster Phase transition.");

            CardModel surrender = s.State.CreateCard<ThingsSurrender>(p);
            await CardPileCmd.AddGeneratedCardToCombat(surrender, PileType.Hand, null);
            await PlayCommandCardAsync(surrender, p, s.Hand.Creature);

            Assert(s.Hand.NextMove.Id == ThingsSurrender.SurrenderMoveId,
                $"1P ThingsSurrender sets NextMove to DEBUFF_WEAK (got {s.Hand.NextMove.Id}).");
            Assert(s.Hand.NextMove.FollowUpStateId == ThingsVakuuRemnant.WaitingMoveId,
                $"1P ThingsSurrender sets FollowUpStateId to WAITING_MOVE (got {s.Hand.NextMove.FollowUpStateId}).");
            Assert(!s.Hand.NextMove.CanTransitionAway && s.Hand.IsControlSkippedThisTurn,
                "Unperformed DEBUFF_WEAK marks IsControlSkippedThisTurn == true.");
            Assert(!ThingsVakuuProxyPower.HasControllableHandForPlayer(p),
                "1P HasControllableHandForPlayer becomes false after ThingsSurrender.");
            Assert(!ThingsVakuuProxyPower.NeedsMonsterPhaseTransition(p),
                "1P NeedsMonsterPhaseTransition becomes false (Monster Phase skipped).");

            // AutoPrePlay and direct EnterMonsterPhaseAsync call are strict no-ops while control is skipped.
            await EnterMonsterPhaseViaAutoPrePlayAsync(s.State, p);
            Assert(!proxy.IsInMonsterPhase, "AfterAutoPrePlayPhaseEntered does not enter Phase 1 when surrendered.");
            await (Task)enterMonsterPhaseMethod.Invoke(proxy, [Choice, p])!;
            Assert(!proxy.IsInMonsterPhase, "EnterMonsterPhaseAsync does not enter Monster Phase when surrendered.");

            // Extra player turn while DEBUFF_WEAK is still unperformed MUST preserve DEBUFF_WEAK and keep skipping control.
            await Hook.BeforeSideTurnStart(s.State, CombatSide.Player, [p.Creature]);
            Assert(s.Hand.NextMove.Id == ThingsSurrender.SurrenderMoveId && s.Hand.IsControlSkippedThisTurn,
                "Extra player turn preserves unperformed DEBUFF_WEAK without wiping back to WAITING_MOVE.");
            Assert(!ThingsVakuuProxyPower.NeedsMonsterPhaseTransition(p),
                "Extra player turn continues skipping Monster Phase while DEBUFF_WEAK is pending.");

            // Every Queue*(), MarkSabotageTouched(), and RebuildLiveIntent() must be a strict no-op while skipped.
            s.Hand.QueueAttack(15, 2);
            s.Hand.QueueBlock(12);
            s.Hand.QueueBlur(1);
            s.Hand.QueueHeal(10);
            s.Hand.QueueStrength(3);
            s.Hand.QueueStrengthLoss(2);
            s.Hand.QueueBurnout(2, 1);
            s.Hand.QueueInstinctBacklash(18);
            s.Hand.QueueThorns(2);
            s.Hand.QueueArtifact(1);
            s.Hand.QueuePlating(4);
            s.Hand.QueueRitual(1);
            s.Hand.QueueDebuffPlayers(2, 2, 2);
            s.Hand.QueueBurnsToVakuu(2);
            s.Hand.QueueSlimedToVakuu(2);
            s.Hand.QueueDazedToVakuu(2);
            s.Hand.MarkSabotageTouched();
            s.Hand.RebuildLiveIntent();
            Assert(s.Hand.NextMove.Id == ThingsSurrender.SurrenderMoveId,
                "Queue*/MarkSabotageTouched/RebuildLiveIntent never overwrite pending DEBUFF_WEAK.");

            // EndPlayerTurnAction marks player ready to end turn directly without entering Phase 1.
            if (canEndAllPlayersTurn)
            {
                await ExecuteEndPlayerTurnActionAsync(p);
                Assert(!proxy.IsInMonsterPhase && CombatManager.Instance.IsPlayerReadyToEndTurn(p),
                    "1P EndPlayerTurnAction marks player ready to end turn directly after ThingsSurrender.");
                UndoReadyToEndTurn(p);
            }

            // Enemy turn performs DEBUFF_WEAK: 0 attack damage, 0 queued self-buffs, applies 1 Weak.
            s.State.CurrentSide = CombatSide.Enemy;
            int hpBefore = p.Creature.CurrentHp;
            await s.Hand.PerformMove();
            Assert(p.Creature.CurrentHp == hpBefore,
                $"Surrendered Ghost Hand deals 0 attack damage (took {hpBefore - p.Creature.CurrentHp}).");
            Assert(p.Creature.GetPowerAmount<WeakPower>() == 1,
                $"Surrendered Ghost Hand applies 1 Weak (got {p.Creature.GetPowerAmount<WeakPower>()}).");
            Assert(s.Hand.Creature.Block == 0 && s.Hand.Creature.GetPowerAmount<StrengthPower>() == 0,
                "Surrendered Ghost Hand gains 0 queued Block/Strength.");
            Assert(s.Hand.NextMove.CanTransitionAway && !s.Hand.IsControlSkippedThisTurn,
                "After DEBUFF_WEAK performs, CanTransitionAway is true and IsControlSkippedThisTurn resets to false.");

            // AfterSideTurnEnd resets cleanly to WAITING_MOVE (UnknownIntent), NOT the 6-intent COMPOSED_MOVE template.
            await Hook.AfterSideTurnEnd(s.State, CombatSide.Enemy, s.State.Enemies.ToArray());
            Assert(s.Hand.NextMove.Id == ThingsVakuuRemnant.WaitingMoveId &&
                   s.Hand.NextMove.Intents.Count == 1 &&
                   s.Hand.NextMove.Intents[0] is UnknownIntent,
                $"After DEBUFF_WEAK enemy turn ends, Hand resets cleanly to WAITING_MOVE (got {s.Hand.NextMove.Id} with {s.Hand.NextMove.Intents.Count} intents).");

            s.Hand.RollMove(s.Players.Select(pl => pl.Creature));
            Assert(s.Hand.NextMove.Id == ThingsVakuuRemnant.WaitingMoveId,
                $"RollMove after DEBUFF_WEAK stays on WAITING_MOVE (got {s.Hand.NextMove.Id}).");

            s.State.RoundNumber++;
            s.State.CurrentSide = CombatSide.Player;
            await Hook.BeforeSideTurnStart(s.State, CombatSide.Player, [p.Creature]);
            Assert(ThingsVakuuProxyPower.NeedsMonsterPhaseTransition(p),
                "Next player turn resumes normal Phase 1 Command Hand transition.");
        }

        // 2) 1P VoidForm after ThingsSurrender ends turn directly without entering Monster Phase.
        if (canEndAllPlayersTurn)
        {
            Fixture s = await CreateScenario(players: 1, ascension: 0, seed: "vakuu-surrender-1p-voidform");
            Player p = s.Player;
            PlayerCombatState pcs = p.PlayerCombatState!;
            ThingsVakuuProxyPower proxy = p.Creature.GetPower<ThingsVakuuProxyPower>()!;
            pcs.Energy = 4;

            CardModel surrender = s.State.CreateCard<ThingsSurrender>(p);
            await CardPileCmd.AddGeneratedCardToCombat(surrender, PileType.Hand, null);
            await PlayCommandCardAsync(surrender, p, s.Hand.Creature);

            CardModel voidForm = s.State.CreateCard<VoidForm>(p);
            await CardPileCmd.AddGeneratedCardToCombat(voidForm, PileType.Hand, null);
            await PlayCommandCardAsync(voidForm, p, null);
            Assert(p.Creature.HasPower<VoidFormPower>(), "VoidForm applies VoidFormPower after ThingsSurrender.");
            Assert(!proxy.IsInMonsterPhase && CombatManager.Instance.IsPlayerReadyToEndTurn(p),
                "VoidForm played after ThingsSurrender ends turn cleanly without entering Monster Phase.");
        }

        // 3) 1P ThingsSurrender mid-Phase-1 clears queued attacks, exits Phase 1 restoring real piles & energy,
        //    and a 1-cost non-command ThingsSurrender never traps End Turn when no command card is playable.
        {
            Fixture s = await CreateScenario(players: 1, ascension: 0, seed: "vakuu-surrender-1p-mid");
            Player p = s.Player;
            PlayerCombatState pcs = p.PlayerCombatState!;
            ThingsVakuuProxyPower proxy = p.Creature.GetPower<ThingsVakuuProxyPower>()!;

            CardModel realMarker = s.State.CreateCard<Burn>(p);
            await CardPileCmd.AddGeneratedCardToCombat(realMarker, PileType.Hand, null);
            pcs.Energy = 2; // Stashed real player energy

            await EnterMonsterPhaseViaAutoPrePlayAsync(s.State, p);
            Assert(proxy.IsInMonsterPhase && !pcs.Hand.Cards.Contains(realMarker),
                "Entered Monster Phase with real marker card stashed.");

            await MoveAllMonsterHandToDiscard(pcs);
            var slam = pcs.AllCards.OfType<ThingsVakuuDeckSlam>().First();
            MoveToHandSilent(pcs, slam);
            CardModel surrender = s.State.CreateCard<ThingsSurrender>(p);
            await CardPileCmd.AddGeneratedCardToCombat(surrender, PileType.Hand, null);

            pcs.Energy = 1;
            Assert(surrender.CanPlay(), "Potion-generated 1-cost ThingsSurrender is playable during Monster Phase.");
            Assert(!ThingsVakuuProxyPower.IsMonsterPhaseBlockingEndTurn(p),
                "Playable non-command ThingsSurrender does NOT trap End Turn when only unplayable 2-cost command card remains.");

            // Queue an attack on Ghost Hand, then play ThingsSurrender mid-Monster Phase!
            pcs.Energy = 3;
            var swipe = pcs.AllCards.OfType<ThingsVakuuCasualSwipe>().First();
            MoveToHandSilent(pcs, swipe);
            await PlayCommandCardAsync(swipe, p, null);
            Assert(s.Hand.NextMove.Id == ThingsVakuuRemnant.ComposedMoveId,
                "CasualSwipe queued attack onto Hand (COMPOSED_MOVE) before mid-phase surrender.");

            await PlayCommandCardAsync(surrender, p, s.Hand.Creature);

            Assert(!proxy.IsInMonsterPhase,
                "Mid-Monster-Phase ThingsSurrender immediately exits Monster Phase via OnTransientOverrideApplied.");
            Assert(s.Hand.QueuedInstinctBacklash == 0,
                "Mid-Monster-Phase ThingsSurrender exits without committing Instinctive Backlash.");
            Assert(pcs.AllCards.All(c => c is not ThingsVakuuCommandCard),
                "Mid-Monster-Phase ThingsSurrender restores real piles with zero leaked Monster Command cards.");
            Assert(pcs.Hand.Cards.Contains(realMarker),
                "Mid-Monster-Phase ThingsSurrender restores stashed real hand card.");
            Assert(pcs.Energy == 2,
                $"Mid-Monster-Phase ThingsSurrender restores stashed real player energy 2 (got {pcs.Energy}).");
            Assert(surrender.Pile?.Type == PileType.Exhaust,
                $"Mid-Monster-Phase ThingsSurrender exhausts into player's real ExhaustPile (got {surrender.Pile?.Type}).");
            Assert(s.Hand.NextMove.Id == ThingsSurrender.SurrenderMoveId &&
                   s.Hand.NextMove.FollowUpStateId == ThingsVakuuRemnant.WaitingMoveId,
                "Mid-Monster-Phase ThingsSurrender transitions Hand to DEBUFF_WEAK -> WAITING_MOVE.");
            Assert(!ThingsVakuuProxyPower.NeedsMonsterPhaseTransition(p) &&
                   !ThingsVakuuProxyPower.IsMonsterPhaseBlockingEndTurn(p),
                "After mid-phase surrender exit, player cannot re-enter Monster Phase and End Turn is unlocked.");

            // Verify OnTransientOverrideApplied() is idempotent.
            onTransientOverrideAppliedMethod!.Invoke(s.Hand, null);
            Assert(!proxy.IsInMonsterPhase && pcs.Energy == 2 && pcs.Hand.Cards.Contains(realMarker),
                "Repeated OnTransientOverrideApplied() invocation is idempotent.");

            s.State.CurrentSide = CombatSide.Enemy;
            int hpBefore = p.Creature.CurrentHp;
            await s.Hand.PerformMove();
            Assert(p.Creature.CurrentHp == hpBefore,
                $"Previously queued attack is cleared: Hand deals 0 damage (took {hpBefore - p.Creature.CurrentHp}).");
            Assert(p.Creature.GetPowerAmount<WeakPower>() == 1,
                $"Mid-phase surrendered Hand applies 1 Weak (got {p.Creature.GetPowerAmount<WeakPower>()}).");

            await Hook.AfterSideTurnEnd(s.State, CombatSide.Enemy, s.State.Enemies.ToArray());
            Assert(s.Hand.NextMove.Id == ThingsVakuuRemnant.WaitingMoveId,
                "After mid-phase surrender enemy turn ends, Hand resets cleanly to WAITING_MOVE.");
        }

        // 4) 1P CreatureCmd.Stun (Whistle) skips/exits Monster Phase, clears queue, preserves STUNNED across extra turn,
        //    and avoids rolling back into the 6-intent COMPOSED_MOVE template.
        {
            Fixture s = await CreateScenario(players: 1, ascension: 0, seed: "vakuu-stun-1p");
            Player p = s.Player;
            PlayerCombatState pcs = p.PlayerCombatState!;
            ThingsVakuuProxyPower proxy = p.Creature.GetPower<ThingsVakuuProxyPower>()!;

            CardModel realMarker = s.State.CreateCard<Burn>(p);
            await CardPileCmd.AddGeneratedCardToCombat(realMarker, PileType.Hand, null);
            pcs.Energy = 1;

            await EnterMonsterPhaseViaAutoPrePlayAsync(s.State, p);
            var swipe = pcs.AllCards.OfType<ThingsVakuuCasualSwipe>().First();
            MoveToHandSilent(pcs, swipe);
            await PlayCommandCardAsync(swipe, p, null);
            Assert(s.Hand.NextMove.Id == ThingsVakuuRemnant.ComposedMoveId,
                "Queued CasualSwipe before CreatureCmd.Stun.");

            await CreatureCmd.Stun(s.Hand.Creature);
            Assert(s.Hand.NextMove.Id == MonsterModel.stunnedMoveId && s.Hand.IsControlSkippedThisTurn,
                $"CreatureCmd.Stun transitions Hand to STUNNED with IsControlSkippedThisTurn (got {s.Hand.NextMove.Id}).");
            Assert(!proxy.IsInMonsterPhase && pcs.Energy == 1 && pcs.Hand.Cards.Contains(realMarker),
                "Mid-Monster-Phase CreatureCmd.Stun exits Monster Phase and restores real piles & energy.");
            Assert(!ThingsVakuuProxyPower.NeedsMonsterPhaseTransition(p),
                "CreatureCmd.Stun sets NeedsMonsterPhaseTransition == false.");

            // Extra player turn preserves unperformed STUNNED.
            await Hook.BeforeSideTurnStart(s.State, CombatSide.Player, [p.Creature]);
            Assert(s.Hand.NextMove.Id == MonsterModel.stunnedMoveId && s.Hand.IsControlSkippedThisTurn,
                "Extra player turn preserves unperformed STUNNED.");

            s.State.CurrentSide = CombatSide.Enemy;
            int hpBefore = p.Creature.CurrentHp;
            await s.Hand.PerformMove();
            Assert(p.Creature.CurrentHp == hpBefore, "Stunned Hand deals 0 attack damage (queue cleared).");
            Assert(!s.Hand.IsControlSkippedThisTurn, "Performed STUNNED sets IsControlSkippedThisTurn == false.");

            // Even RollMove BEFORE AfterSideTurnEnd must return WAITING_MOVE (never 6-intent COMPOSED_MOVE)!
            s.Hand.RollMove(s.Players.Select(pl => pl.Creature));
            Assert(s.Hand.NextMove.Id == ThingsVakuuRemnant.WaitingMoveId,
                $"RollMove after mid-phase STUNNED lands on WAITING_MOVE (got {s.Hand.NextMove.Id}).");

            // Also verify AfterSideTurnEnd resets performed STUNNED even while Creature.IsStunned is still true.
            await CreatureCmd.Stun(s.Hand.Creature);
            await s.Hand.PerformMove();
            Assert(s.Hand.Creature.IsStunned && !s.Hand.IsControlSkippedThisTurn,
                "Immediately after performing STUNNED, Creature.IsStunned is true while IsControlSkippedThisTurn is false.");
            await Hook.AfterSideTurnEnd(s.State, CombatSide.Enemy, s.State.Enemies.ToArray());
            Assert(s.Hand.NextMove.Id == ThingsVakuuRemnant.WaitingMoveId,
                $"AfterSideTurnEnd(Enemy) resets performed STUNNED back to WAITING_MOVE (got {s.Hand.NextMove.Id}).");
        }

        // 5) 2P multiplayer: surrendering hand_B skips Player B's Monster Phase while Player A still enters Monster Phase,
        //    and Player A's command/sabotage cards never wipe or resurrect hand_B's DEBUFF_WEAK.
        {
            Fixture s = await CreateScenario(players: 2, ascension: 0, seed: "vakuu-surrender-2p-split");
            Player pA = s.Players[0];
            Player pB = s.Players[1];
            ThingsVakuuProxyPower proxyA = pA.Creature.GetPower<ThingsVakuuProxyPower>()!;
            ThingsVakuuProxyPower proxyB = pB.Creature.GetPower<ThingsVakuuProxyPower>()!;
            ThingsVakuuRemnant handA = s.Hands.First(h => h.BoundPlayerNetId == pA.NetId);
            ThingsVakuuRemnant handB = s.Hands.First(h => h.BoundPlayerNetId == pB.NetId);

            // Pre-queue an attack on handB before surrender to verify queue clearing.
            handB.QueueAttack(10, 1);
            Assert(handB.NextMove.Id == ThingsVakuuRemnant.ComposedMoveId, "handB starts with pre-queued attack.");

            pA.PlayerCombatState!.Energy = 1;
            CardModel surrender = s.State.CreateCard<ThingsSurrender>(pA);
            await CardPileCmd.AddGeneratedCardToCombat(surrender, PileType.Hand, null);
            await PlayCommandCardAsync(surrender, pA, handB.Creature);

            Assert(handB.NextMove.Id == ThingsSurrender.SurrenderMoveId && handB.IsControlSkippedThisTurn,
                "2P: handB enters DEBUFF_WEAK.");
            Assert(!ThingsVakuuProxyPower.HasControllableHandForPlayer(pB) &&
                   !ThingsVakuuProxyPower.NeedsMonsterPhaseTransition(pB),
                "2P: surrendering handB skips Player B's Monster Phase.");
            Assert(ThingsVakuuProxyPower.HasControllableHandForPlayer(pA) &&
                   ThingsVakuuProxyPower.NeedsMonsterPhaseTransition(pA),
                "2P: Player A still has controllable handA and enters Monster Phase.");

            // Player B's AutoPrePlay skips Phase 1 and EndPlayerTurnAction ends turn directly (safe: Player A is not ready yet).
            await EnterMonsterPhaseViaAutoPrePlayAsync(s.State, pB);
            Assert(!proxyB.IsInMonsterPhase, "2P: Player B skips Phase 1 when handB is surrendered.");
            await ExecuteEndPlayerTurnActionAsync(pB);
            Assert(!proxyB.IsInMonsterPhase && CombatManager.Instance.IsPlayerReadyToEndTurn(pB),
                "2P: Player B ends turn directly without entering Phase 1.");

            // Player A enters Phase 1 and attempts command + sabotage cards targeting handB explicitly.
            await EnterMonsterPhaseViaAutoPrePlayAsync(s.State, pA);
            Assert(proxyA.IsInMonsterPhase, "2P: Player A enters Phase 1 normally.");

            PlayerCombatState pcsA = pA.PlayerCombatState!;
            pcsA.Energy = 10;
            var swipeA = pcsA.AllCards.OfType<ThingsVakuuCasualSwipe>().First();
            var slackA = pcsA.AllCards.OfType<ThingsVakuuSlackGrip>().First();
            var throttleA = pcsA.AllCards.OfType<ThingsVakuuThrottleFlow>().First();
            var feedA = pcsA.AllCards.OfType<ThingsVakuuFeedVakuu>().First();
            var lendA = pcsA.AllCards.OfType<ThingsVakuuLendEnergy>().First();
            foreach (CardModel c in new CardModel[] { throttleA, slackA, feedA, lendA, swipeA })
                MoveToHandSilent(pcsA, c);

            await PlayCommandCardAsync(throttleA, pA, handB.Creature);
            await PlayCommandCardAsync(slackA, pA, handB.Creature);
            await PlayCommandCardAsync(feedA, pA, pB.Creature);
            await PlayCommandCardAsync(lendA, pA, pB.Creature);
            await PlayCommandCardAsync(swipeA, pA, handB.Creature);

            Assert(handB.NextMove.Id == ThingsSurrender.SurrenderMoveId && handB.IsControlSkippedThisTurn,
                "2P: Player A's command & sabotage cards never wipe or resurrect handB's DEBUFF_WEAK.");
            Assert(handB.Creature.GetPowerAmount<ShacklingPotionPower>() == 0,
                "2P: SlackGrip targeting surrendered handB redirects away from handB.");
            Assert(handA.Creature.GetPowerAmount<ShacklingPotionPower>() > 0 &&
                   handA.NextMove.Id == ThingsVakuuRemnant.ComposedMoveId,
                "2P: Player A's command & sabotage cards resolve onto controllable handA.");

            await proxyA.AfterAutoPostPlayPhaseEntered(Choice, pA);
            s.State.CurrentSide = CombatSide.Enemy;
            int hpABefore = pA.Creature.CurrentHp;
            int hpBBefore = pB.Creature.CurrentHp;
            await handB.PerformMove();
            Assert(pA.Creature.CurrentHp == hpABefore && pB.Creature.CurrentHp == hpBBefore,
                "2P: surrendered handB deals 0 attack damage (pre-queued attack cleared).");
            Assert(pA.Creature.GetPowerAmount<WeakPower>() == 1 && pB.Creature.GetPowerAmount<WeakPower>() == 1,
                "2P: surrendered handB applies 1 Weak to all living players.");
        }

        // 6) 2P multiplayer: surrendering hand_B while Player B is already inside Monster Phase
        //    immediately exits Player B and restores real piles & energy while Player A stays in Monster Phase.
        {
            Fixture s = await CreateScenario(players: 2, ascension: 0, seed: "vakuu-surrender-2p-mid");
            Player pA = s.Players[0];
            Player pB = s.Players[1];
            PlayerCombatState pcsB = pB.PlayerCombatState!;
            ThingsVakuuProxyPower proxyA = pA.Creature.GetPower<ThingsVakuuProxyPower>()!;
            ThingsVakuuProxyPower proxyB = pB.Creature.GetPower<ThingsVakuuProxyPower>()!;
            ThingsVakuuRemnant handB = s.Hands.First(h => h.BoundPlayerNetId == pB.NetId);

            CardModel realBurnB = s.State.CreateCard<Burn>(pB);
            await CardPileCmd.AddGeneratedCardToCombat(realBurnB, PileType.Hand, null);
            pcsB.Energy = 2;

            await EnterMonsterPhaseViaAutoPrePlayAsync(s.State, pA);
            await EnterMonsterPhaseViaAutoPrePlayAsync(s.State, pB);
            Assert(proxyA.IsInMonsterPhase && proxyB.IsInMonsterPhase, "2P: both players entered Phase 1.");

            var swipeB = pcsB.AllCards.OfType<ThingsVakuuCasualSwipe>().First();
            MoveToHandSilent(pcsB, swipeB);
            await PlayCommandCardAsync(swipeB, pB, null);
            Assert(handB.NextMove.Id == ThingsVakuuRemnant.ComposedMoveId, "2P: Player B queued attack on handB.");

            CardModel surrender = s.State.CreateCard<ThingsSurrender>(pA);
            await CardPileCmd.AddGeneratedCardToCombat(surrender, PileType.Hand, null);
            await PlayCommandCardAsync(surrender, pA, handB.Creature);

            Assert(!proxyB.IsInMonsterPhase,
                "2P: surrendering handB while Player B is in Monster Phase immediately exits Player B.");
            Assert(pcsB.AllCards.All(c => c is not ThingsVakuuCommandCard) && pcsB.Hand.Cards.Contains(realBurnB),
                "2P: Player B's real combat piles are restored cleanly.");
            Assert(pcsB.Energy == 2,
                $"2P: Player B's stashed real energy 2 is restored (got {pcsB.Energy}).");
            Assert(proxyA.IsInMonsterPhase,
                "2P: Player A remains inside Monster Phase because handA is still controllable.");

            await proxyA.AfterAutoPostPlayPhaseEntered(Choice, pA);
            s.State.CurrentSide = CombatSide.Enemy;
            int hpBBefore = pB.Creature.CurrentHp;
            await handB.PerformMove();
            Assert(pB.Creature.CurrentHp == hpBBefore && pB.Creature.GetPowerAmount<WeakPower>() == 1,
                "2P: mid-phase surrendered handB deals 0 damage and applies 1 Weak.");
        }

        // 7) 2P multiplayer: when hand_A is dead and hand_B is surrendered, Player A skips/exits Monster Phase.
        {
            Fixture s = await CreateScenario(players: 2, ascension: 0, seed: "vakuu-surrender-2p-dead-a");
            Player pA = s.Players[0];
            Player pB = s.Players[1];
            PlayerCombatState pcsA = pA.PlayerCombatState!;
            ThingsVakuuProxyPower proxyA = pA.Creature.GetPower<ThingsVakuuProxyPower>()!;
            ThingsVakuuRemnant handA = s.Hands.First(h => h.BoundPlayerNetId == pA.NetId);
            ThingsVakuuRemnant handB = s.Hands.First(h => h.BoundPlayerNetId == pB.NetId);

            await CreatureCmd.Kill(handA.Creature);
            Assert(ThingsVakuuProxyPower.HasControllableHandForPlayer(pA) &&
                   ThingsVakuuProxyPower.NeedsMonsterPhaseTransition(pA),
                "2P dead-hand fallback: with handA dead and handB active, Player A still helps pilot handB.");

            CardModel realMarkerA = s.State.CreateCard<Burn>(pA);
            await CardPileCmd.AddGeneratedCardToCombat(realMarkerA, PileType.Hand, null);
            pcsA.Energy = 1;
            await EnterMonsterPhaseViaAutoPrePlayAsync(s.State, pA);
            var swipeA = pcsA.AllCards.OfType<ThingsVakuuCasualSwipe>().First();
            Assert(swipeA.TargetType == TargetType.AnyEnemy,
                "2P dead-hand fallback: swipeA uses TargetType.AnyEnemy while handB is controllable.");

            pB.PlayerCombatState!.Energy = 1;
            CardModel surrender = s.State.CreateCard<ThingsSurrender>(pB);
            await CardPileCmd.AddGeneratedCardToCombat(surrender, PileType.Hand, null);
            await PlayCommandCardAsync(surrender, pB, handB.Creature);

            Assert(!ThingsVakuuProxyPower.HasControllableHandForPlayer(pA) &&
                   !ThingsVakuuProxyPower.NeedsMonsterPhaseTransition(pA),
                "2P dead-hand fallback: when handA is dead and handB is surrendered, NeedsMonsterPhaseTransition(pA) == false.");
            Assert(!proxyA.IsInMonsterPhase && pcsA.Energy == 1 && pcsA.Hand.Cards.Contains(realMarkerA),
                "2P dead-hand fallback: Player A exits Monster Phase and restores real piles/energy once last living hand is surrendered.");
            Assert(swipeA.TargetType == TargetType.None,
                "2P dead-hand fallback: swipeA TargetType drops to TargetType.None when no controllable hand remains.");
        }

        // 8) 3P multiplayer: with hand_A dead and hand_B surrendered, Player A still pilots hand_C and redirects past hand_B.
        {
            Fixture s = await CreateScenario(players: 3, ascension: 0, seed: "vakuu-surrender-3p-redirect");
            Player pA = s.Players[0];
            Player pB = s.Players[1];
            Player pC = s.Players[2];
            PlayerCombatState pcsA = pA.PlayerCombatState!;
            ThingsVakuuRemnant handA = s.Hands.First(h => h.BoundPlayerNetId == pA.NetId);
            ThingsVakuuRemnant handB = s.Hands.First(h => h.BoundPlayerNetId == pB.NetId);
            ThingsVakuuRemnant handC = s.Hands.First(h => h.BoundPlayerNetId == pC.NetId);

            await CreatureCmd.Kill(handA.Creature);
            pB.PlayerCombatState!.Energy = 1;
            CardModel surrender = s.State.CreateCard<ThingsSurrender>(pB);
            await CardPileCmd.AddGeneratedCardToCombat(surrender, PileType.Hand, null);
            await PlayCommandCardAsync(surrender, pB, handB.Creature);

            Assert(ThingsVakuuProxyPower.NeedsMonsterPhaseTransition(pA) &&
                   !ThingsVakuuProxyPower.NeedsMonsterPhaseTransition(pB) &&
                   ThingsVakuuProxyPower.NeedsMonsterPhaseTransition(pC),
                "3P: Player A (dead hand) and Player C remain in control pool while Player B skips.");

            await EnterMonsterPhaseViaAutoPrePlayAsync(s.State, pA);
            var throttleA = pcsA.AllCards.OfType<ThingsVakuuThrottleFlow>().First();
            var swipeA = pcsA.AllCards.OfType<ThingsVakuuCasualSwipe>().First();
            Assert(swipeA.TargetType == TargetType.AnyEnemy,
                "3P: swipeA uses TargetType.AnyEnemy while handC is controllable.");

            await MoveAllMonsterHandToDiscard(pcsA);
            pcsA.Energy = 0;
            MoveToHandSilent(pcsA, throttleA);
            await PlayCommandCardAsync(throttleA, pA, null);
            pcsA.Energy = 0;
            pA.Creature.GetPower<ThingsVakuuProxyPower>()!.RefreshBoundOrFallbackHandIntent();
            Assert(handB.NextMove.Id == ThingsSurrender.SurrenderMoveId &&
                   handC.NextMove.Id == ThingsVakuuRemnant.FumbleMoveId,
                "3P: ThrottleFlow redirects MarkSabotageTouched past surrendered handB onto controllable handC.");

            pcsA.Energy = 1;
            MoveToHandSilent(pcsA, swipeA);
            await PlayCommandCardAsync(swipeA, pA, handB.Creature);
            Assert(handB.NextMove.Id == ThingsSurrender.SurrenderMoveId &&
                   handC.NextMove.Id == ThingsVakuuRemnant.ComposedMoveId,
                "3P: CasualSwipe explicitly targeting surrendered handB redirects onto controllable handC.");
        }
    }

    private static int ReadOrbitInternalField(OrbitPower orbit, string fieldName)
    {
        object data = typeof(PowerModel)
            .GetField("_internalData", BindingFlags.NonPublic | BindingFlags.Instance)!
            .GetValue(orbit)!;
        return (int)data.GetType().GetField(fieldName, BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance)!
            .GetValue(data)!;
    }

    private static bool InvokeTryModifyEnergyCostWithHooks(CardModel card, ICombatState state, out decimal hookModifiedCost)
    {
        MethodInfo method = typeof(CardCostHelper).GetMethod(
            "TryModifyEnergyCostWithHooks",
            BindingFlags.NonPublic | BindingFlags.Static)!;
        object?[] args = [card, state, 0m];
        bool modified = (bool)method.Invoke(null, args)!;
        hookModifiedCost = (decimal)args[2]!;
        return modified;
    }

    private static async Task CheckOrbitPowerIsolation()
    {
        Fixture s = await CreateScenario(players: 1, ascension: 0, seed: "vakuu-orbit");
        Player p = s.Player;
        PlayerCombatState pcs = p.PlayerCombatState!;
        ThingsVakuuProxyPower proxy = p.Creature.GetPower<ThingsVakuuProxyPower>()!;

        OrbitPower orbit = (await PowerCmd.Apply<OrbitPower>(Choice, p.Creature, 1, p.Creature, null))!;
        Assert(orbit.DisplayAmount == 4 && ReadOrbitInternalField(orbit, "energySpent") == 0,
            "OrbitPower starts at DisplayAmount=4, energySpent=0.");

        await EnterMonsterPhaseViaAutoPrePlayAsync(s.State, p);
        await MoveAllMonsterHandToDiscard(pcs);
        pcs.Energy = 6;

        // Spend 4 Monster Energy on command cards + 1 on a simulated potion-generated real card in Phase 1 (Command Hand).
        var guarded = pcs.AllCards.OfType<ThingsVakuuGuardedStrike>().First();
        var slam = pcs.AllCards.OfType<ThingsVakuuDeckSlam>().First();
        CardModel generatedDefend = s.State.CreateCard<DefendIronclad>(p);
        MoveToHandSilent(pcs, guarded);
        MoveToHandSilent(pcs, slam);
        pcs.Hand.AddInternal(generatedDefend, -1, silent: true);

        await PlayCommandCardAsync(guarded, p, null);
        await PlayCommandCardAsync(slam, p, null);
        await PlayCommandCardAsync(generatedDefend, p, null);

        Assert(pcs.Energy == 1,
            $"OrbitPower granted 0 extra Monster Energy across 5 energy spent in Phase 1 Command Hand (expected 1, got {pcs.Energy}).");
        Assert(orbit.DisplayAmount == 4 &&
               ReadOrbitInternalField(orbit, "energySpent") == 0 &&
               ReadOrbitInternalField(orbit, "triggerCount") == 0,
            $"OrbitPower counter stayed untouched in Phase 1 Command Hand (display={orbit.DisplayAmount}, spent={ReadOrbitInternalField(orbit, "energySpent")}).");

        // Exit Phase 1 and verify spending 4 energy on real cards in Phase 2 (Real Hand) STILL triggers OrbitPower normally!
        await MoveAllMonsterHandToDiscard(pcs);
        pcs.Energy = 0;
        await ExitMonsterPhaseViaEndTurnActionAsync(p);
        Assert(!proxy.IsInMonsterPhase, "Exited Phase 1 before testing real Phase 2 OrbitPower.");

        pcs.Energy = 5;
        List<CardModel> realDefends = [];
        for (int i = 0; i < 4; i++)
        {
            CardModel d = s.State.CreateCard<DefendIronclad>(p);
            pcs.Hand.AddInternal(d, -1, silent: true);
            realDefends.Add(d);
        }

        foreach (CardModel d in realDefends)
        {
            await PlayCommandCardAsync(d, p, null);
        }

        Assert(ReadOrbitInternalField(orbit, "energySpent") == 4 &&
               ReadOrbitInternalField(orbit, "triggerCount") == 1 &&
               orbit.DisplayAmount == 4,
            $"OrbitPower triggered normally on 4 energy spent in Phase 2 Real Hand (spent={ReadOrbitInternalField(orbit, "energySpent")}, triggers={ReadOrbitInternalField(orbit, "triggerCount")}).");
        Assert(pcs.Energy == 2,
            $"OrbitPower granted +1 real Energy in Phase 2 Real Hand (5 - 4 + 1 = 2, got {pcs.Energy}).");
    }

    private static async Task CheckCostAndShouldPlayIsolation()
    {
        CombatManager.Instance.History.Clear();
        Fixture s = await CreateScenario(players: 1, ascension: 0, seed: "vakuu-cost");
        Player p = s.Player;
        PlayerCombatState pcs = p.PlayerCombatState!;
        ThingsVakuuProxyPower proxy = p.Creature.GetPower<ThingsVakuuProxyPower>()!;

        var choker = ModelDb.Relic<VelvetChoker>().ToMutable();
        await RelicCmd.Obtain(choker, p);
        SlothPower sloth = (await PowerCmd.Apply<SlothPower>(Choice, p.Creature, 3, p.Creature, null))!;

        // Play 3 real 1-cost cards before Phase 1 entry (e.g. pre-play / setup) so SlothPower(3) and Normality(3) actively block real plays.
        pcs.Energy = 6;
        for (int i = 0; i < 3; i++)
        {
            CardModel realDefend = s.State.CreateCard<DefendIronclad>(p);
            pcs.Hand.AddInternal(realDefend, -1, silent: true);
            await PlayCommandCardAsync(realDefend, p, null);
        }

        CardModel normality = s.State.CreateCard<Normality>(p);
        pcs.Hand.AddInternal(normality, -1, silent: true);
        CardModel probeRealCard = s.State.CreateCard<DefendIronclad>(p);
        pcs.Hand.AddInternal(probeRealCard, -1, silent: true);
        Assert(!Hook.ShouldPlay(s.State, probeRealCard, out AbstractModel? prePreventer, AutoPlayType.None) && prePreventer != null,
            $"Sanity check: Sloth/Normality blocks real cards after 3 plays (sloth={sloth.DisplayAmount}).");

        // Apply BorrowedTimePower(+2), FreeAttackPower(1), and VoidFormPower(1).
        await PowerCmd.Apply<BorrowedTimePower>(Choice, p.Creature, 2, p.Creature, null);
        PowerModel freeAttack = (await PowerCmd.Apply<FreeAttackPower>(Choice, p.Creature, 1, p.Creature, null))!;
        PowerModel voidForm = (await PowerCmd.Apply<VoidFormPower>(Choice, p.Creature, 1, p.Creature, null))!;

        await EnterMonsterPhaseViaAutoPrePlayAsync(s.State, p);
        await MoveAllMonsterHandToDiscard(pcs);
        pcs.Energy = 5;

        // Also keep a Normality inside Phase 1 hand to confirm Hook.ShouldPlay isolates command cards against Normality too.
        CardModel phase1Normality = s.State.CreateCard<Normality>(p);
        pcs.Hand.AddInternal(phase1Normality, -1, silent: true);

        var swipe = pcs.AllCards.OfType<ThingsVakuuCasualSwipe>().First();
        var guarded = pcs.AllCards.OfType<ThingsVakuuGuardedStrike>().First();
        var wall = pcs.AllCards.OfType<ThingsVakuuStackedWall>().Single();
        MoveToHandSilent(pcs, swipe);
        MoveToHandSilent(pcs, guarded);
        MoveToHandSilent(pcs, wall);

        foreach (CardModel cmd in new CardModel[] { swipe, guarded, wall })
        {
            int actualCost = cmd.EnergyCost.GetWithModifiers(CostModifiers.All);
            Assert(actualCost == cmd.EnergyCost.Canonical,
                $"With BorrowedTime+FreeAttack+VoidForm, {cmd.Id.Entry} keeps canonical cost {cmd.EnergyCost.Canonical} (got {actualCost}).");
            Assert(!InvokeTryModifyEnergyCostWithHooks(cmd, s.State, out decimal hookCost) &&
                   hookCost == cmd.EnergyCost.Canonical,
                $"CardCostHelper.TryModifyEnergyCostWithHooks returns false/canonical for {cmd.Id.Entry} (got {hookCost}).");
            Assert(CardCostHelper.GetEnergyCostColor(cmd, s.State) == CardCostColor.Unmodified,
                $"CardCostHelper.GetEnergyCostColor stays Unmodified for {cmd.Id.Entry} (got {CardCostHelper.GetEnergyCostColor(cmd, s.State)}).");
            Assert(Hook.ShouldPlay(s.State, cmd, out AbstractModel? cmdPreventer, AutoPlayType.None) && cmdPreventer == null,
                $"Hook.ShouldPlay allows {cmd.Id.Entry} despite VelvetChoker/SlothPower/Normality (preventer={cmdPreventer?.Id.Entry}).");
        }

        // Remove FreeAttack & VoidForm so BorrowedTimePower(+2) is tested in isolation (no literal +2 cost increase).
        await PowerCmd.Remove(freeAttack);
        await PowerCmd.Remove(voidForm);
        foreach (CardModel cmd in new CardModel[] { swipe, guarded, wall })
        {
            int actualCost = cmd.EnergyCost.GetWithModifiers(CostModifiers.All);
            Assert(actualCost == cmd.EnergyCost.Canonical,
                $"With BorrowedTime(+2) alone, {cmd.Id.Entry} keeps canonical cost {cmd.EnergyCost.Canonical} (got {actualCost}).");
            Assert(CardCostHelper.GetEnergyCostColor(cmd, s.State) == CardCostColor.Unmodified,
                $"With BorrowedTime(+2) alone, {cmd.Id.Entry} UI cost color stays Unmodified.");
        }

        // Exit Phase 1 and verify BorrowedTime(+2) and SlothPower STILL affect real player cards in Phase 2!
        pcs.Hand.RemoveInternal(phase1Normality, silent: true);
        await MoveAllMonsterHandToDiscard(pcs);
        pcs.Energy = 0;
        await ExitMonsterPhaseViaEndTurnActionAsync(p);
        pcs.Energy = 5;
        Assert(probeRealCard.EnergyCost.GetWithModifiers(CostModifiers.All) == probeRealCard.EnergyCost.Canonical + 2,
            $"Real player card still receives BorrowedTime(+2) in Phase 2 (got {probeRealCard.EnergyCost.GetWithModifiers(CostModifiers.All)}).");
        Assert(!Hook.ShouldPlay(s.State, probeRealCard, out _, AutoPlayType.None),
            "Real player card is still blocked by SlothPower/Normality in Phase 2 after exiting Phase 1.");
    }

    private static async Task CheckPhase2EnergyGainRedirectionAndCommandScope()
    {
        Fixture s = await CreateScenario(players: 1, ascension: 0, seed: "vakuu-energy-redirect");
        Player p = s.Player;
        PlayerCombatState pcs = p.PlayerCombatState!;

        // Enter Phase 1 Command Hand with 1 stashed real player energy.
        pcs.Energy = 1;
        await EnterMonsterPhaseViaAutoPrePlayAsync(s.State, p);
        await MoveAllMonsterHandToDiscard(pcs);
        pcs.Energy = 2;

        // External energy gain during Phase 1 (e.g. MP BelieveInYou / EnergyPotion / PlasmaOrb) redirects to stash.
        await PlayerCmd.GainEnergy(2, p);
        Assert(pcs.Energy == 2,
            $"External PlayerCmd.GainEnergy(2) during Phase 1 does NOT inflate Monster Energy (expected 2, got {pcs.Energy}).");

        // Apply NoEnergyGainPower: external gain is blocked by Hook.ModifyEnergyGain,
        // while all 6 legitimate command-card Monster Energy gains bypass NoEnergyGainPower immediately!
        await PowerCmd.Apply<NoEnergyGainPower>(Choice, p.Creature, 1, p.Creature, null);
        await PlayerCmd.GainEnergy(2, p);
        Assert(pcs.Energy == 2,
            "External PlayerCmd.GainEnergy(2) under NoEnergyGainPower leaves Monster Energy at 2.");

        var throttle = pcs.AllCards.OfType<ThingsVakuuThrottleFlow>().Single(); // cost 0, +1
        var overdraw = pcs.AllCards.OfType<ThingsVakuuOverdrawSurge>().Single(); // cost 1, +2
        var slack = pcs.AllCards.OfType<ThingsVakuuSlackGrip>().Single(); // cost 1, +1
        var expose = pcs.AllCards.OfType<ThingsVakuuExposeFlaw>().Single(); // cost 1, +1
        var feed = pcs.AllCards.OfType<ThingsVakuuFeedVakuu>().Single(); // cost 1, +1
        var lend = pcs.AllCards.OfType<ThingsVakuuLendEnergy>().Single(); // cost 0, +1

        MoveToHandSilent(pcs, throttle);
        await PlayCommandCardAsync(throttle, p, null);
        Assert(pcs.Energy == 3, $"ThrottleFlow (+1) succeeds under NoEnergyGainPower (2 -> 3, got {pcs.Energy}).");

        MoveToHandSilent(pcs, overdraw);
        await PlayCommandCardAsync(overdraw, p, null);
        Assert(pcs.Energy == 4, $"OverdrawSurge (-1 +2) succeeds under NoEnergyGainPower (3 -> 4, got {pcs.Energy}).");

        MoveToHandSilent(pcs, slack);
        await PlayCommandCardAsync(slack, p, null);
        Assert(pcs.Energy == 4, $"SlackGrip (-1 +1) succeeds under NoEnergyGainPower (got {pcs.Energy}).");

        MoveToHandSilent(pcs, expose);
        await PlayCommandCardAsync(expose, p, null);
        Assert(pcs.Energy == 4, $"ExposeFlaw (-1 +1) succeeds under NoEnergyGainPower (got {pcs.Energy}).");

        MoveToHandSilent(pcs, feed);
        await PlayCommandCardAsync(feed, p, null);
        Assert(pcs.Energy == 4, $"FeedVakuu (-1 +1) succeeds under NoEnergyGainPower (got {pcs.Energy}).");

        MoveToHandSilent(pcs, lend);
        await PlayCommandCardAsync(lend, p, null);
        Assert(pcs.Energy == 5, $"LendEnergy (+1) succeeds under NoEnergyGainPower (4 -> 5, got {pcs.Energy}).");

        MethodInfo isInScopeMethod = typeof(ThingsVakuuProxyPower).GetMethod(
            "IsInCommandEnergyGainScope",
            BindingFlags.NonPublic | BindingFlags.Static)!;
        Assert(!(bool)isInScopeMethod.Invoke(null, [p])!,
            "Command energy-gain scope refcount returns cleanly to 0 after command card plays.");

        // Exiting Phase 1 restores original 1 + redirected 2 (external gain under NoEnergyGainPower stayed 0) = 3!
        await MoveAllMonsterHandToDiscard(pcs);
        pcs.Energy = 0;
        await ExitMonsterPhaseViaEndTurnActionAsync(p);
        Assert(pcs.Energy == 3,
            $"Exiting Phase 1 restores stashed player energy 1 + redirected 2 = 3 (got {pcs.Energy}).");
    }

    private static async Task CheckShuffleHandEmptyDiscardAndResultLocationIsolation()
    {
        Fixture s = await CreateScenario(players: 1, ascension: 0, seed: "vakuu-pile-hooks");
        Player p = s.Player;
        PlayerCombatState pcs = p.PlayerCombatState!;

        await RelicCmd.Obtain(ModelDb.Relic<TheAbacus>().ToMutable(), p);
        await RelicCmd.Obtain(ModelDb.Relic<UnceasingTop>().ToMutable(), p);
        await RelicCmd.Obtain(ModelDb.Relic<ToughBandages>().ToMutable(), p);
        await RelicCmd.Obtain(ModelDb.Relic<Tingsha>().ToMutable(), p);
        var gremlinHorn = (GremlinHorn)ModelDb.Relic<GremlinHorn>().ToMutable();
        await RelicCmd.Obtain(gremlinHorn, p);
        await PowerCmd.Apply<ReboundPower>(Choice, p.Creature, 1, p.Creature, null);
        await PowerCmd.Apply<CorruptionPower>(Choice, p.Creature, 1, p.Creature, null);

        await EnterMonsterPhaseViaAutoPrePlayAsync(s.State, p);
        pcs.Phase = PlayerTurnPhase.Play;
        await CreatureCmd.LoseBlock(Choice, p.Creature, p.Creature.Block, null);
        int handHpBefore = s.Hand.Creature.CurrentHp;

        // 1) AfterShuffle (TheAbacus) does NOT fire during Phase 1 shuffle.
        foreach (CardModel c in pcs.DrawPile.Cards.ToList())
        {
            pcs.DrawPile.RemoveInternal(c, silent: true);
            pcs.DiscardPile.AddInternal(c, -1, silent: true);
        }
        await CardPileCmd.ShuffleIfNecessary(Choice, p);
        Assert(p.Creature.Block == 0 && pcs.DrawPile.Cards.Count > 0,
            $"TheAbacus did NOT grant Block on Phase 1 shuffle (block={p.Creature.Block}, draw={pcs.DrawPile.Cards.Count}).");

        // 2) AfterHandEmptied (UnceasingTop) does NOT draw an extra command card in Phase 1.
        await MoveAllMonsterHandToDiscard(pcs);
        Assert(pcs.Hand.Cards.Count == 0 && pcs.DrawPile.Cards.Count > 0, "Hand empty with cards in draw pile.");
        await Hook.AfterHandEmptied(s.State, Choice, p);
        Assert(pcs.Hand.Cards.Count == 0,
            $"UnceasingTop did NOT draw an extra command card in Phase 1 (hand={pcs.Hand.Cards.Count}).");

        // 3) AfterCardDiscarded (ToughBandages & Tingsha) does NOT fire on discarded command card.
        var swipe = pcs.AllCards.OfType<ThingsVakuuCasualSwipe>().First();
        MoveToHandSilent(pcs, swipe);
        await CardCmd.Discard(Choice, swipe);
        Assert(p.Creature.Block == 0,
            $"ToughBandages did NOT grant Block on discarded command card (block={p.Creature.Block}).");
        Assert(s.Hand.Creature.CurrentHp == handHpBefore,
            $"Tingsha did NOT deal damage on discarded command card (hp={s.Hand.Creature.CurrentHp}/{handHpBefore}).");

        // 4) ModifyCardPlayResultLocation (ReboundPower & CorruptionPower) does NOT hijack command card destination.
        var wall = pcs.AllCards.OfType<ThingsVakuuStackedWall>().Single();
        MoveToHandSilent(pcs, wall);
        pcs.Energy = 3;
        await PlayCommandCardAsync(wall, p, null);
        Assert(wall.Pile?.Type == PileType.Discard,
            $"ReboundPower/CorruptionPower did NOT hijack StackedWall destination (pile={wall.Pile?.Type}).");
        Assert(p.Creature.GetPowerAmount<ReboundPower>() == 1,
            $"ReboundPower was NOT consumed by StackedWall (amt={p.Creature.GetPowerAmount<ReboundPower>()}).");

        // 5) GremlinHorn.AfterDeath does NOT draw a Monster Command card or grant Monster Energy during Phase 1.
        int handBeforeKill = pcs.Hand.Cards.Count;
        int energyBeforeKill = pcs.Energy;
        MethodInfo afterDeath = typeof(GremlinHorn).GetMethod(nameof(GremlinHorn.AfterDeath))!;
        object?[] deathArgs = afterDeath.GetParameters().Length == 5
            ? [Choice, s.Hand.Creature, null, false, 0f]
            : [Choice, s.Hand.Creature, false, 0f];
        await (Task)afterDeath.Invoke(gremlinHorn, deathArgs)!;
        Assert(pcs.Hand.Cards.Count == handBeforeKill && pcs.Energy == energyBeforeKill,
            $"GremlinHorn did NOT draw or grant energy during Phase 1 (hand={pcs.Hand.Cards.Count}/{handBeforeKill}, energy={pcs.Energy}/{energyBeforeKill}).");

        pcs.Energy = 0;
        await MoveAllMonsterHandToDiscard(pcs);
        await ExitMonsterPhaseViaEndTurnActionAsync(p);
    }

    private static async Task CheckCombatHistoryIsolation()
    {
        Fixture s = await CreateScenario(players: 1, ascension: 0, seed: "vakuu-history");
        Player p = s.Player;
        PlayerCombatState pcs = p.PlayerCombatState!;
        var history = CombatManager.Instance.History;
        history.Clear();

        // Enter Phase 1 (draws 5 command cards), play normal + exhaust command cards, discard 1, log generated 1.
        await EnterMonsterPhaseViaAutoPrePlayAsync(s.State, p);
        await MoveAllMonsterHandToDiscard(pcs);
        pcs.Energy = 5;

        var swipe = pcs.AllCards.OfType<ThingsVakuuCasualSwipe>().First();
        var thorned = pcs.AllCards.OfType<ThingsVakuuThornedDeck>().Single();
        var wall = pcs.AllCards.OfType<ThingsVakuuStackedWall>().Single();
        MoveToHandSilent(pcs, swipe);
        MoveToHandSilent(pcs, thorned);
        MoveToHandSilent(pcs, wall);

        await PlayCommandCardAsync(swipe, p, null);
        await PlayCommandCardAsync(thorned, p, null);
        await CardCmd.Discard(Choice, wall);
        history.CardGenerated(s.State, swipe, p);

        Assert(!history.CardPlaysStarted.Any(),
            $"CombatHistory.CardPlaysStarted recorded 0 Phase 1 command entries (got {history.CardPlaysStarted.Count()}).");
        Assert(!history.CardPlaysFinished.Any(),
            $"CombatHistory.CardPlaysFinished recorded 0 Phase 1 command entries (got {history.CardPlaysFinished.Count()}).");
        Assert(!history.Entries.OfType<CardDrawnEntry>().Any(),
            $"CombatHistory recorded 0 Phase 1 CardDrawnEntry items (got {history.Entries.OfType<CardDrawnEntry>().Count()}).");
        Assert(!history.Entries.OfType<CardDiscardedEntry>().Any(),
            $"CombatHistory recorded 0 Phase 1 CardDiscardedEntry items (got {history.Entries.OfType<CardDiscardedEntry>().Count()}).");
        Assert(!history.Entries.OfType<CardExhaustedEntry>().Any(),
            $"CombatHistory recorded 0 Phase 1 CardExhaustedEntry items (got {history.Entries.OfType<CardExhaustedEntry>().Count()}).");
        Assert(!history.Entries.OfType<CardGeneratedEntry>().Any(),
            $"CombatHistory recorded 0 Phase 1 CardGeneratedEntry items (got {history.Entries.OfType<CardGeneratedEntry>().Count()}).");
        Assert(!history.Entries.OfType<EnergySpentEntry>().Any(),
            $"CombatHistory recorded 0 Phase 1 EnergySpentEntry items (got {history.Entries.OfType<EnergySpentEntry>().Count()}).");

        // Exit Phase 1 and verify real Phase 2 history recording still works normally.
        pcs.Energy = 0;
        await MoveAllMonsterHandToDiscard(pcs);
        await ExitMonsterPhaseViaEndTurnActionAsync(p);
        pcs.Energy = 3;
        await CardPileCmd.Draw(Choice, 1, p, fromHandDraw: true);
        CardModel realDefend = s.State.CreateCard<DefendIronclad>(p);
        pcs.Hand.AddInternal(realDefend, -1, silent: true);
        await PlayCommandCardAsync(realDefend, p, null);

        Assert(history.Entries.OfType<CardDrawnEntry>().Count() == 1, "Phase 2 real CardDrawnEntry still records.");
        Assert(history.CardPlaysStarted.Count() == 1 && history.CardPlaysFinished.Count() == 1,
            "Phase 2 real CardPlayStarted/Finished still record.");
        Assert(history.Entries.OfType<EnergySpentEntry>().Sum(e => e.Amount) == 1,
            "Phase 2 real EnergySpentEntry still records.");
    }

    private static async Task CheckDebuffApplierIsolation()
    {
        Fixture s = await CreateScenario(players: 1, ascension: 0, seed: "vakuu-applier");
        Player p = s.Player;
        PlayerCombatState pcs = p.PlayerCombatState!;

        await PowerCmd.Apply<ViciousPower>(Choice, p.Creature, 2, p.Creature, null);
        var lamp = (UnsettlingLamp)ModelDb.Relic<UnsettlingLamp>().ToMutable();
        await RelicCmd.Obtain(lamp, p);
        await lamp.BeforeCombatStart();

        FieldInfo lampTriggerField = typeof(UnsettlingLamp).GetField(
            "_triggeringCard",
            BindingFlags.NonPublic | BindingFlags.Instance)!;
        Assert(lampTriggerField.GetValue(lamp) == null, "UnsettlingLamp starts unlatched.");

        await EnterMonsterPhaseViaAutoPrePlayAsync(s.State, p);
        await MoveAllMonsterHandToDiscard(pcs);
        pcs.Energy = 6;

        var expose = pcs.AllCards.OfType<ThingsVakuuExposeFlaw>().Single();
        var slack = pcs.AllCards.OfType<ThingsVakuuSlackGrip>().Single();
        var coiled = pcs.AllCards.OfType<ThingsVakuuCoiledRestraint>().Single();
        MoveToHandSilent(pcs, expose);
        MoveToHandSilent(pcs, slack);
        MoveToHandSilent(pcs, coiled);

        await PlayCommandCardAsync(expose, p, null);
        Assert(pcs.Hand.Cards.Count == 2,
            $"ViciousPower drew 0 command cards on ExposeFlaw (hand={pcs.Hand.Cards.Count}).");
        Assert(s.Hand.Creature.GetPower<VulnerablePower>() is { Amount: 1, SkipNextDurationTick: false },
            $"Scheme 1A: ExposeFlaw applied exact 1 Vulnerable with SkipNextDurationTick=false (got amt={s.Hand.Creature.GetPowerAmount<VulnerablePower>()}, skip={s.Hand.Creature.GetPower<VulnerablePower>()?.SkipNextDurationTick}).");
        Assert(s.Hand.Creature.GetPowerAmount<StrengthPower>() == -1,
            $"ExposeFlaw applied exact -1 Strength (not doubled, got {s.Hand.Creature.GetPowerAmount<StrengthPower>()}).");
        Assert(lampTriggerField.GetValue(lamp) == null,
            "UnsettlingLamp did NOT latch onto ExposeFlaw.");

        await PlayCommandCardAsync(slack, p, null);
        Assert(s.Hand.Creature.GetPowerAmount<ShacklingPotionPower>() == 4,
            $"SlackGrip applied exact 4 ShacklingPotionPower (not doubled, got {s.Hand.Creature.GetPowerAmount<ShacklingPotionPower>()}).");
        Assert(lampTriggerField.GetValue(lamp) == null,
            "UnsettlingLamp did NOT latch onto SlackGrip.");

        await PlayCommandCardAsync(coiled, p, null);
        Assert(s.Hand.Creature.GetPowerAmount<ShacklingPotionPower>() == 8,
            $"CoiledRestraint added exact 4 ShacklingPotionPower (total 8, got {s.Hand.Creature.GetPowerAmount<ShacklingPotionPower>()}).");
        Assert(s.Hand.Creature.GetPowerAmount<WeakPower>() == 1,
            $"CoiledRestraint applied exact 1 WeakPower (not doubled, got {s.Hand.Creature.GetPowerAmount<WeakPower>()}).");
        Assert(lampTriggerField.GetValue(lamp) == null,
            "UnsettlingLamp did NOT latch onto CoiledRestraint.");

        pcs.Energy = 0;
        await MoveAllMonsterHandToDiscard(pcs);
        await ExitMonsterPhaseViaEndTurnActionAsync(p);
    }

    private static async Task CheckMultiplayerPhase1IsolationDuringTeammatePhase2()
    {
        Fixture s = await CreateScenario(players: 2, ascension: 0, seed: "vakuu-mp-isolation");
        Player p1 = s.Players[0];
        Player p2 = s.Players[1];
        PlayerCombatState pcs1 = p1.PlayerCombatState!;
        PlayerCombatState pcs2 = p2.PlayerCombatState!;

        OrbitPower orbit1 = (await PowerCmd.Apply<OrbitPower>(Choice, p1.Creature, 1, p1.Creature, null))!;
        OrbitPower orbit2 = (await PowerCmd.Apply<OrbitPower>(Choice, p2.Creature, 1, p2.Creature, null))!;
        await RelicCmd.Obtain(ModelDb.Relic<TheAbacus>().ToMutable(), p1);
        await RelicCmd.Obtain(ModelDb.Relic<TheAbacus>().ToMutable(), p2);

        // Scheme 1A MP: both players enter Phase 1 (Command Hand); P2 finishes and switches to Phase 2 (Real Hand)
        // with 3 real energy while P1 stays in Phase 1 (Command Hand) with 1 stashed real energy.
        pcs1.Energy = 1;
        pcs2.Energy = 3;
        await EnterMonsterPhaseViaAutoPrePlayAsync(s.State, p1);
        await EnterMonsterPhaseViaAutoPrePlayAsync(s.State, p2);
        await MoveAllMonsterHandToDiscard(pcs2);
        pcs2.Energy = 0;
        await ExitMonsterPhaseViaEndTurnActionAsync(p2);
        Assert(ThingsVakuuProxyPower.IsPlayerInMonsterPhase(p1) && !ThingsVakuuProxyPower.IsPlayerInMonsterPhase(p2),
            "MP setup: P1 stays in Phase 1 (Command Hand) while P2 has moved to Phase 2 (Real Hand).");

        // P2 external energy gain works immediately in Phase 2 while P1 is in Phase 1.
        await PlayerCmd.GainEnergy(2, p2);
        Assert(pcs2.Energy == 5,
            $"MP Phase 2 P2 PlayerCmd.GainEnergy(2) applied immediately (3 -> 5, got {pcs2.Energy}).");

        // P2 spending 4 energy on real cards triggers P2's OrbitPower normally.
        for (int i = 0; i < 4; i++)
        {
            CardModel d = s.State.CreateCard<DefendIronclad>(p2);
            pcs2.Hand.AddInternal(d, -1, silent: true);
            await PlayCommandCardAsync(d, p2, null);
        }
        Assert(pcs2.Energy == 2 && ReadOrbitInternalField(orbit2, "triggerCount") == 1,
            $"MP Phase 2 P2 OrbitPower triggered normally (energy={pcs2.Energy}, triggers={ReadOrbitInternalField(orbit2, "triggerCount")}).");

        // P2 shuffling triggers P2's TheAbacus (+6 Block), while P1 shuffling in Phase 1 grants 0 Block.
        await CreatureCmd.LoseBlock(Choice, p1.Creature, p1.Creature.Block, null);
        await CreatureCmd.LoseBlock(Choice, p2.Creature, p2.Creature.Block, null);
        foreach (CardModel c in pcs2.DrawPile.Cards.ToList())
        {
            pcs2.DrawPile.RemoveInternal(c, silent: true);
            pcs2.DiscardPile.AddInternal(c, -1, silent: true);
        }
        await CardPileCmd.ShuffleIfNecessary(Choice, p2);
        Assert(p2.Creature.Block == 6,
            $"MP Phase 2 P2 TheAbacus granted +6 Block while P1 is in Phase 1 (got {p2.Creature.Block}).");

        foreach (CardModel c in pcs1.DrawPile.Cards.ToList())
        {
            pcs1.DrawPile.RemoveInternal(c, silent: true);
            pcs1.DiscardPile.AddInternal(c, -1, silent: true);
        }
        await CardPileCmd.ShuffleIfNecessary(Choice, p1);
        Assert(p1.Creature.Block == 0,
            $"MP Phase 1 P1 TheAbacus remained blocked (got {p1.Creature.Block}).");

        // P1 spending 4 Monster Energy does NOT trigger P1's OrbitPower; P2 gifting energy to P1 redirects to P1 stash.
        await MoveAllMonsterHandToDiscard(pcs1);
        pcs1.Energy = 4;
        var guarded1 = pcs1.AllCards.OfType<ThingsVakuuGuardedStrike>().First();
        var slam1 = pcs1.AllCards.OfType<ThingsVakuuDeckSlam>().First();
        MoveToHandSilent(pcs1, guarded1);
        MoveToHandSilent(pcs1, slam1);
        await PlayCommandCardAsync(guarded1, p1, null);
        await PlayCommandCardAsync(slam1, p1, null);
        Assert(pcs1.Energy == 0 && orbit1.DisplayAmount == 4 && ReadOrbitInternalField(orbit1, "energySpent") == 0,
            $"MP Phase 1 P1 OrbitPower stayed untouched (energy={pcs1.Energy}, display={orbit1.DisplayAmount}).");

        await PlayerCmd.GainEnergy(2, p1);
        Assert(pcs1.Energy == 0, "Teammate PlayerCmd.GainEnergy(2, p1) does not leak into P1 Monster Energy.");
        await ExitMonsterPhaseViaEndTurnActionAsync(p1);
        Assert(pcs1.Energy == 3,
            $"When P1 exits Phase 1, stashed 1 + teammate-gifted 2 = 3 real energy restored (got {pcs1.Energy}).");
    }

    private static async Task CheckScheme1ABacklashQuotaAndNoJumpscare()
    {
        // 1) A0: 4-Attack and 5-Attack opening hands cap live backlash preview at 16 (NEVER 50+/60+!),
        //    playing 1 Attack drops to 8 (quota=1), playing 2nd Attack drops to 0 even with 2-3 Attacks left,
        //    energy-bricked unlock (1E + only 2E cards) exposes +5 energy backlash and commits once on Phase 2 entry!
        {
            Fixture s = await CreateScenario(players: 1, ascension: 0, seed: "vakuu-s1a-quota-a0");
            Player p = s.Player;
            PlayerCombatState pcs = p.PlayerCombatState!;
            ThingsVakuuProxyPower proxy = p.Creature.GetPower<ThingsVakuuProxyPower>()!;
            Creature[] targets = [p.Creature];

            pcs.Energy = 3;
            await EnterMonsterPhaseViaAutoPrePlayAsync(s.State, p);
            await MoveAllMonsterHandToDiscard(pcs);

            var swipes = pcs.AllCards.OfType<ThingsVakuuCasualSwipe>().ToList();
            var flurries = pcs.AllCards.OfType<ThingsVakuuCardFlurry>().ToList();
            var dazes = pcs.AllCards.OfType<ThingsVakuuDazeCascade>().ToList();

            // 4-Attack hand with 3E (blocked): CountedAttacks=2, CountedEnergy=0, Damage=16 (NEVER 47+!)
            foreach (CardModel atk in new CardModel[] { swipes[0], swipes[1], swipes[2], flurries[0] })
                MoveToHandSilent(pcs, atk);
            pcs.Energy = 3;
            proxy.RefreshBoundOrFallbackHandIntent();

            Assert(ThingsVakuuProxyPower.IsMonsterPhaseBlockingEndTurn(p), "A0 4-Attack hand with 3E blocks Play Hand button.");
            var b4 = proxy.ComputePendingBacklashBreakdown();
            Assert(b4 is { CountedAttacks: 2, CountedEnergy: 0, RemainingQuota: 2, Damage: 16 },
                $"A0 4-Attack hand caps pending backlash at 16 (got atk={b4.CountedAttacks}, eng={b4.CountedEnergy}, q={b4.RemainingQuota}, dmg={b4.Damage}).");

            SingleAttackIntent? intent4 = FindBacklashIntent(s.Hand.NextMove.Intents);
            Assert(intent4 != null &&
                   GetBacklashIsPendingPreview(intent4) &&
                   GetBacklashCountedAttacks(intent4) == 2 &&
                   GetBacklashCountedEnergy(intent4) == 0 &&
                   GetBacklashRemainingQuota(intent4) == 2 &&
                   intent4.GetTotalDamage(targets, s.Hand.Creature) == 16,
                "A0 4-Attack hand displays pending InstinctiveBacklashIntent for exact 16 (CountedEnergy=0).");
            string anim4 = intent4!.GetAnimation(targets, s.Hand.Creature);
            Assert(anim4.StartsWith("attack_", StringComparison.Ordinal),
                $"InstinctiveBacklashIntent.GetAnimation starts with 'attack_' (got '{anim4}').");

            // Verify label, IntentTitle & GetIntentDescription format cleanly in both eng and zhs!
            var intentTitleProp = typeof(AbstractIntent).GetProperty("IntentTitle", BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public)!;
            var intentDescMethod = typeof(AbstractIntent).GetMethod("GetIntentDescription", BindingFlags.Instance | BindingFlags.NonPublic)!;
            foreach (string lang in new[] { "eng", "zhs" })
            {
                LocManager.Instance.SetLanguage(lang);
                string labelText = intent4.GetIntentLabel(targets, s.Hand.Creature).GetFormattedText();
                Assert(labelText.Contains("16", StringComparison.Ordinal) &&
                       labelText.Contains("#D9A6FF", StringComparison.OrdinalIgnoreCase) &&
                       !labelText.Contains('{') && !labelText.Contains('}'),
                    $"[{lang}] Pending backlash label formats cleanly: {labelText}");
                string tipTitle = ((LocString)intentTitleProp.GetValue(intent4)!).GetFormattedText();
                string tipDesc = ((LocString)intentDescMethod.Invoke(intent4, [targets, s.Hand.Creature])!).GetFormattedText();
                Assert(!string.IsNullOrWhiteSpace(tipTitle) &&
                       !string.IsNullOrWhiteSpace(tipDesc) &&
                       tipDesc.Contains("16", StringComparison.Ordinal) &&
                       !tipTitle.Contains("THINGS_VAKUU", StringComparison.Ordinal) &&
                       !tipDesc.Contains('{') && !tipDesc.Contains('}'),
                    $"[{lang}] Pending backlash HoverTip formats cleanly: {tipTitle} | {tipDesc}");
            }
            LocManager.Instance.SetLanguage("eng");

            // 5-Attack hand with 3E: STILL capped at 16 (NEVER 55+!)
            MoveToHandSilent(pcs, dazes[0]);
            proxy.RefreshBoundOrFallbackHandIntent();
            var b5 = proxy.ComputePendingBacklashBreakdown();
            Assert(b5 is { CountedAttacks: 2, CountedEnergy: 0, RemainingQuota: 2, Damage: 16 },
                $"A0 5-Attack hand still caps pending backlash at 16 (got dmg={b5.Damage}).");

            // Play 1st Attack -> drops to 8 (RemainingQuota == 1) with 4 Attacks still in hand!
            await PlayCommandCardAsync(swipes[0], p, null);
            var bAfter1 = proxy.ComputePendingBacklashBreakdown();
            Assert(proxy.CommandAttacksPlayedThisTurn == 1 &&
                   bAfter1 is { CountedAttacks: 1, CountedEnergy: 0, RemainingQuota: 1, Damage: 8 },
                $"Playing 1st Attack drops pending backlash to 8 with RemainingQuota=1 (got dmg={bAfter1.Damage}, q={bAfter1.RemainingQuota}).");

            // Play 2nd Attack -> drops attack backlash to 0 EVEN WITH 3 Attacks still in hand!
            await PlayCommandCardAsync(flurries[0], p, null);
            var bAfter2 = proxy.ComputePendingBacklashBreakdown();
            Assert(proxy.CommandAttacksPlayedThisTurn == 2 &&
                   pcs.Hand.Cards.Count(c => c is ThingsVakuuCommandCard && c.Type == CardType.Attack) == 3 &&
                   bAfter2 is { CountedAttacks: 0, CountedEnergy: 0, RemainingQuota: 0, Damage: 0 },
                $"Playing 2nd Attack drops backlash to 0 even with 3 Attacks left in hand (got dmg={bAfter2.Damage}, q={bAfter2.RemainingQuota}).");
            Assert(FindBacklashIntent(s.Hand.NextMove.Intents) == null,
                "InstinctiveBacklashIntent disappears completely once 2-Attack quota is met while blocked.");

            // Energy-bricked unlock: 1E left + ONLY 2E cards in hand -> unlocks and exposes CountedEnergy=1 (+5 A0)!
            await MoveAllMonsterHandToDiscard(pcs);
            var slam = pcs.AllCards.OfType<ThingsVakuuDeckSlam>().First();
            var ironbound = pcs.AllCards.OfType<ThingsVakuuIronboundStack>().Single();
            MoveToHandSilent(pcs, slam);
            MoveToHandSilent(pcs, ironbound);
            pcs.Energy = 1;
            proxy.RefreshBoundOrFallbackHandIntent();

            Assert(!ThingsVakuuProxyPower.IsMonsterPhaseBlockingEndTurn(p),
                "Energy-bricked hand (1E + only 2E cards) unlocks Play Hand button.");
            var bBricked = proxy.ComputePendingBacklashBreakdown();
            Assert(bBricked is { CountedAttacks: 0, CountedEnergy: 1, RemainingQuota: 0, Damage: 5 },
                $"Energy-bricked unlock exposes exact +5 energy backlash (got atk={bBricked.CountedAttacks}, eng={bBricked.CountedEnergy}, dmg={bBricked.Damage}).");
            SingleAttackIntent? brickedIntent = FindBacklashIntent(s.Hand.NextMove.Intents);
            Assert(brickedIntent != null &&
                   GetBacklashIsPendingPreview(brickedIntent) &&
                   GetBacklashCountedEnergy(brickedIntent) == 1 &&
                   brickedIntent.GetTotalDamage(targets, s.Hand.Creature) == 5,
                "Energy-bricked live intent shows pending +5 energy backlash.");
            string brickedDesc = ((LocString)intentDescMethod.Invoke(brickedIntent!, [targets, s.Hand.Creature])!).GetFormattedText();
            Assert(!string.IsNullOrWhiteSpace(brickedDesc) &&
                   brickedDesc.Contains("5", StringComparison.Ordinal) &&
                   !brickedDesc.Contains('{') && !brickedDesc.Contains('}'),
                $"Energy-only pending backlash HoverTip formats cleanly: {brickedDesc}");

            // Exit Phase 1 -> commits ONCE as IsPendingPreview == false on Phase 2 entry!
            await ExitMonsterPhaseViaEndTurnActionAsync(p);
            Assert(!proxy.IsInMonsterPhase && s.Hand.QueuedInstinctBacklash == 5,
                $"Exiting Phase 1 commits exact 5 backlash once (got {s.Hand.QueuedInstinctBacklash}).");
            SingleAttackIntent? committedIntent = FindBacklashIntent(s.Hand.NextMove.Intents);
            Assert(committedIntent != null &&
                   !GetBacklashIsPendingPreview(committedIntent) &&
                   GetBacklashCountedAttacks(committedIntent) == 0 &&
                   GetBacklashCountedEnergy(committedIntent) == 1 &&
                   committedIntent.GetTotalDamage(targets, s.Hand.Creature) == 5,
                "Committed Phase 2 InstinctiveBacklashIntent flips IsPendingPreview=false with exact 5 damage (no double-count).");
            string committedLabel = committedIntent!.GetIntentLabel(targets, s.Hand.Creature).GetFormattedText();
            Assert(committedLabel.Contains("5", StringComparison.Ordinal) &&
                   committedLabel.Contains("#FF78B8", StringComparison.OrdinalIgnoreCase),
                $"Committed backlash label uses #FF78B8 tint: {committedLabel}");
        }

        // 2) A9: 5-Attack opening hand caps at 20 MAX (NEVER 68+!), and energy-bricked unlock exposes +6 and commits once!
        {
            Fixture s = await CreateScenario(players: 1, ascension: 9, seed: "vakuu-s1a-quota-a9");
            Player p = s.Player;
            PlayerCombatState pcs = p.PlayerCombatState!;
            ThingsVakuuProxyPower proxy = p.Creature.GetPower<ThingsVakuuProxyPower>()!;
            Creature[] targets = [p.Creature];

            pcs.Energy = 3;
            await EnterMonsterPhaseViaAutoPrePlayAsync(s.State, p);
            await MoveAllMonsterHandToDiscard(pcs);

            var swipes = pcs.AllCards.OfType<ThingsVakuuCasualSwipe>().ToList();
            var flurries = pcs.AllCards.OfType<ThingsVakuuCardFlurry>().ToList();
            foreach (CardModel atk in new CardModel[] { swipes[0], swipes[1], swipes[2], flurries[0], flurries[1] })
                MoveToHandSilent(pcs, atk);
            pcs.Energy = 3;
            proxy.RefreshBoundOrFallbackHandIntent();

            var bA9 = proxy.ComputePendingBacklashBreakdown();
            Assert(bA9 is { CountedAttacks: 2, CountedEnergy: 0, RemainingQuota: 2, Damage: 20 },
                $"A9 5-Attack opening hand caps pending backlash at 20 MAX (NEVER 68+; got dmg={bA9.Damage}).");

            await PlayCommandCardAsync(swipes[0], p, null);
            Assert(proxy.ComputePendingBacklashDamage() == 10,
                $"A9 after 1st Attack, pending backlash drops to 10 (got {proxy.ComputePendingBacklashDamage()}).");
            await PlayCommandCardAsync(flurries[0], p, null);
            Assert(proxy.ComputePendingBacklashDamage() == 0,
                $"A9 after 2nd Attack, pending backlash drops to 0 with 3 Attacks left (got {proxy.ComputePendingBacklashDamage()}).");

            // Energy-bricked unlock at A9 -> +6 energy backlash!
            await MoveAllMonsterHandToDiscard(pcs);
            var slamA9 = pcs.AllCards.OfType<ThingsVakuuDeckSlam>().First();
            MoveToHandSilent(pcs, slamA9);
            pcs.Energy = 1;
            proxy.RefreshBoundOrFallbackHandIntent();

            Assert(!ThingsVakuuProxyPower.IsMonsterPhaseBlockingEndTurn(p) &&
                   proxy.ComputePendingBacklashDamage() == 6,
                $"A9 energy-bricked unlock exposes exact +6 energy backlash (got {proxy.ComputePendingBacklashDamage()}).");

            await ExitMonsterPhaseViaEndTurnActionAsync(p);
            SingleAttackIntent? committedA9 = FindBacklashIntent(s.Hand.NextMove.Intents);
            Assert(s.Hand.QueuedInstinctBacklash == 6 &&
                   committedA9 != null &&
                   !GetBacklashIsPendingPreview(committedA9) &&
                   committedA9.GetTotalDamage(targets, s.Hand.Creature) == 6,
                $"A9 committed backlash intent shows exact 6 with IsPendingPreview=false (queued={s.Hand.QueuedInstinctBacklash}).");
        }
    }

    private static async Task CheckWhisperingEarringRunsBeforePhase1()
    {
        Fixture s = await CreateScenario(players: 1, ascension: 0, seed: "vakuu-whispering-earring");
        Player p = s.Player;
        PlayerCombatState pcs = p.PlayerCombatState!;
        ThingsVakuuProxyPower proxy = p.Creature.GetPower<ThingsVakuuProxyPower>()!;

        var earring = ModelDb.Relic<WhisperingEarring>().ToMutable();
        await RelicCmd.Obtain(earring, p);

        // Set up Turn 1 real player hand & energy (3 base + 1 WhisperingEarring = 4 Energy, 5 real starter cards)
        pcs.Energy = 4;
        await CardPileCmd.Draw(Choice, 5, p, fromHandDraw: true);
        int handHpBefore = s.Hand.Creature.CurrentHp;
        CombatManager.Instance.History.Clear();
        Assert(!proxy.IsInMonsterPhase && pcs.Hand.Cards.Count == 5 && pcs.Hand.Cards.All(c => c is not ThingsVakuuCommandCard),
            "Before Hook.AfterAutoPrePlayPhaseEntered, player holds 5 real starter cards.");

        // Hook.AfterAutoPrePlayPhaseEntered runs WhisperingEarring FIRST on the real deck,
        // THEN enters Phase 1 Command Hand via the Harmony Postfix!
        await EnterMonsterPhaseViaAutoPrePlayAsync(s.State, p);

        var playedEntries = CombatManager.Instance.History.CardPlaysFinished.ToList();
        Assert(playedEntries.Count >= 2,
            $"WhisperingEarring auto-played real player cards on Turn 1 before Phase 1 (played={playedEntries.Count}).");
        Assert(playedEntries.All(e => e.CardPlay.Card is not ThingsVakuuCommandCard),
            "WhisperingEarring auto-played ZERO ThingsVakuuCommandCard items.");
        Assert(s.Hand.Creature.CurrentHp < handHpBefore || p.Creature.Block > 0,
            $"WhisperingEarring's real card plays took real combat effect (handHp={s.Hand.Creature.CurrentHp}/{handHpBefore}, block={p.Creature.Block}).");

        // Phase 1 Command Hand entered cleanly right after WhisperingEarring finished!
        Assert(proxy.IsInMonsterPhase, "After WhisperingEarring completes, Phase 1 Command Hand enters automatically.");
        Assert(pcs.Energy == 3, $"Phase 1 starts with fresh 3 Monster Energy after WhisperingEarring (got {pcs.Energy}).");
        Assert(pcs.Hand.Cards.Count == 5 && pcs.Hand.Cards.All(c => c is ThingsVakuuCommandCard),
            $"Phase 1 hand holds 5 ThingsVakuuCommandCard items (count={pcs.Hand.Cards.Count}).");

        // Exit Phase 1 cleanly and verify real piles & remaining stashed energy (0 after Earring spent 4E) restore cleanly.
        await MoveAllMonsterHandToDiscard(pcs);
        pcs.Energy = 0;
        await ExitMonsterPhaseViaEndTurnActionAsync(p);
        Assert(!proxy.IsInMonsterPhase && pcs.AllCards.All(c => c is not ThingsVakuuCommandCard),
            "Exiting Phase 1 after WhisperingEarring leaves zero leaked command cards.");
    }

    private static async Task CheckGhostHandDeathMidPhase1ExitsCleanly()
    {
        // 1) 1P: Killing the sole Ghost Hand mid-Phase-1 via lethal damage immediately exits Phase 1 with 0 backlash
        //    and restores player's real hand & stashed energy.
        {
            Fixture s = await CreateScenario(players: 1, ascension: 0, seed: "vakuu-death-mid-p1-1p");
            Player p = s.Player;
            PlayerCombatState pcs = p.PlayerCombatState!;
            ThingsVakuuProxyPower proxy = p.Creature.GetPower<ThingsVakuuProxyPower>()!;

            CardModel realMarker = s.State.CreateCard<Burn>(p);
            await CardPileCmd.AddGeneratedCardToCombat(realMarker, PileType.Hand, null);
            pcs.Energy = 2;

            await EnterMonsterPhaseViaAutoPrePlayAsync(s.State, p);
            Assert(proxy.IsInMonsterPhase && !pcs.Hand.Cards.Contains(realMarker) && pcs.Energy == 3,
                "1P setup: entered Phase 1 with real marker and 2 energy stashed.");

            // Put 2 Attacks in hand so pending backlash would be >0 if erroneously committed!
            var swipes = pcs.AllCards.OfType<ThingsVakuuCasualSwipe>().Take(2).ToList();
            foreach (var sw in swipes)
                MoveToHandSilent(pcs, sw);
            proxy.RefreshBoundOrFallbackHandIntent();
            Assert(proxy.ComputePendingBacklashDamage() > 0, "1P setup: pending backlash > 0 before Ghost Hand dies.");

            await CreatureCmd.Damage(Choice, s.Hand.Creature, s.Hand.Creature.CurrentHp + 50,
                ValueProp.Unblockable | ValueProp.Unpowered, null, null);

            Assert(s.Hand.Creature.IsDead, "1P Ghost Hand died from lethal damage.");
            Assert(!proxy.IsInMonsterPhase, "1P Phase 1 exited immediately when sole Ghost Hand died.");
            Assert(s.Hand.QueuedInstinctBacklash == 0,
                $"1P mid-Phase-1 death commits 0 backlash (got {s.Hand.QueuedInstinctBacklash}).");
            Assert(pcs.AllCards.All(c => c is not ThingsVakuuCommandCard),
                "1P mid-Phase-1 death restores real piles with zero leaked command cards.");
            Assert(pcs.Hand.Cards.Contains(realMarker), "1P mid-Phase-1 death restores stashed real hand card.");
            Assert(pcs.Energy == 2, $"1P mid-Phase-1 death restores stashed real energy 2 (got {pcs.Energy}).");
        }

        // 2) 2P: Killing hand1 leaves hand2 alive so BOTH players remain in Phase 1;
        //    killing the LAST controllable Ghost Hand (hand2) exits BOTH players with 0 backlash & restores real hands/energy!
        {
            Fixture s = await CreateScenario(players: 2, ascension: 0, seed: "vakuu-death-mid-p1-2p");
            Player p1 = s.Players[0];
            Player p2 = s.Players[1];
            PlayerCombatState pcs1 = p1.PlayerCombatState!;
            PlayerCombatState pcs2 = p2.PlayerCombatState!;
            ThingsVakuuProxyPower proxy1 = p1.Creature.GetPower<ThingsVakuuProxyPower>()!;
            ThingsVakuuProxyPower proxy2 = p2.Creature.GetPower<ThingsVakuuProxyPower>()!;
            ThingsVakuuRemnant hand1 = s.Hands.First(h => h.BoundPlayerNetId == p1.NetId);
            ThingsVakuuRemnant hand2 = s.Hands.First(h => h.BoundPlayerNetId == p2.NetId);

            CardModel marker1 = s.State.CreateCard<Burn>(p1);
            CardModel marker2 = s.State.CreateCard<Burn>(p2);
            await CardPileCmd.AddGeneratedCardToCombat(marker1, PileType.Hand, null);
            await CardPileCmd.AddGeneratedCardToCombat(marker2, PileType.Hand, null);
            pcs1.Energy = 2;
            pcs2.Energy = 1;

            await EnterMonsterPhaseViaAutoPrePlayAsync(s.State, p1);
            await EnterMonsterPhaseViaAutoPrePlayAsync(s.State, p2);
            Assert(proxy1.IsInMonsterPhase && proxy2.IsInMonsterPhase, "2P setup: both players entered Phase 1.");

            // Kill hand1 -> hand2 is still controllable, so both players stay in Phase 1!
            await CreatureCmd.Kill(hand1.Creature);
            Assert(hand1.Creature.IsDead && hand2.Creature.IsAlive, "2P: hand1 died while hand2 lives.");
            Assert(proxy1.IsInMonsterPhase && proxy2.IsInMonsterPhase,
                "2P: both players remain in Phase 1 while hand2 is still controllable.");

            // Kill last controllable Ghost Hand (hand2) -> both players exit Phase 1 immediately with 0 backlash!
            await CreatureCmd.Kill(hand2.Creature);
            Assert(!proxy1.IsInMonsterPhase && !proxy2.IsInMonsterPhase,
                "2P: killing the last controllable Ghost Hand exits Phase 1 immediately for both players.");
            Assert(hand1.QueuedInstinctBacklash == 0 && hand2.QueuedInstinctBacklash == 0,
                "2P: mid-Phase-1 death commits 0 backlash on all hands.");
            Assert(pcs1.AllCards.All(c => c is not ThingsVakuuCommandCard) &&
                   pcs2.AllCards.All(c => c is not ThingsVakuuCommandCard),
                "2P: zero leaked command cards for both players.");
            Assert(pcs1.Hand.Cards.Contains(marker1) && pcs2.Hand.Cards.Contains(marker2),
                "2P: both players' real hand markers restored.");
            Assert(pcs1.Energy == 2 && pcs2.Energy == 1,
                $"2P: stashed real energies restored (P1={pcs1.Energy}/2, P2={pcs2.Energy}/1).");
        }
    }

    private static async Task CheckPaelsEyeExtraTurnRoundNumberGating()
    {
        foreach (int playerCount in new[] { 1, 2 })
        {
            Fixture s = await CreateScenario(players: playerCount, ascension: 0, seed: $"vakuu-paels-eye-{playerCount}p");
            Player p1 = s.Players[0];
            PlayerCombatState pcs1 = p1.PlayerCombatState!;
            ThingsVakuuProxyPower proxy1 = p1.Creature.GetPower<ThingsVakuuProxyPower>()!;
            ThingsVakuuRemnant hand1 = s.Hands.First(h => h.BoundPlayerNetId == p1.NetId);
            Creature[] allPlayerCreatures = s.Players.Select(pl => pl.Creature).ToArray();

            var paelsEye = (PaelsEye)ModelDb.Relic<PaelsEye>().ToMutable();
            await RelicCmd.Obtain(paelsEye, p1);

            CardModel realMarker1 = s.State.CreateCard<Burn>(p1);
            await CardPileCmd.AddGeneratedCardToCombat(realMarker1, PileType.Hand, null);
            pcs1.Energy = 3;

            // Round 1 start
            Assert(s.State.RoundNumber == 1, $"{playerCount}P starts at RoundNumber == 1.");
            await Hook.BeforeSideTurnStart(s.State, CombatSide.Player, allPlayerCreatures);
            await Hook.AfterSideTurnStart(s.State, CombatSide.Player, allPlayerCreatures);
            Assert(paelsEye.Status == RelicStatus.Active, $"{playerCount}P PaelsEye activates at Round 1 turn start.");

            // Round 1 enters Phase 1 Command Hand for P1 (and P2 in 2P)
            await EnterMonsterPhaseViaAutoPrePlayAsync(s.State, p1);
            Assert(proxy1.IsInMonsterPhase, $"{playerCount}P Round 1 enters Phase 1 Command Hand for P1.");

            // P1 manually plays CasualSwipe (isAutoPlay: false!) on Hand 1
            await MoveAllMonsterHandToDiscard(pcs1);
            var swipe1 = pcs1.AllCards.OfType<ThingsVakuuCasualSwipe>().First();
            MoveToHandSilent(pcs1, swipe1);
            pcs1.Energy = 1;
            int expectedHand1Dmg = swipe1.DynamicVars["PrepareDamage"].IntValue +
                (hand1.Stance == VakuuHandStance.Claw ? ThingsVakuuHandStancePower.ClawDamageBonus : 0);
            await PlayManualCardAsync(swipe1, p1, null);
            await ExitMonsterPhaseViaEndTurnActionAsync(p1);
            Assert(!proxy1.IsInMonsterPhase && pcs1.Hand.Cards.Contains(realMarker1) && pcs1.Energy == 3,
                $"{playerCount}P P1 exited Phase 1 to Phase 2 with real hand and 3 energy restored.");

            ThingsVakuuRemnant? hand2 = null;
            int expectedHand2Block = 0;
            if (playerCount == 2)
            {
                Player p2 = s.Players[1];
                PlayerCombatState pcs2 = p2.PlayerCombatState!;
                ThingsVakuuProxyPower proxy2 = p2.Creature.GetPower<ThingsVakuuProxyPower>()!;
                hand2 = s.Hands.First(h => h.BoundPlayerNetId == p2.NetId);
                pcs2.Energy = 3;

                await EnterMonsterPhaseViaAutoPrePlayAsync(s.State, p2);
                Assert(proxy2.IsInMonsterPhase, "2P Round 1 enters Phase 1 Command Hand for P2.");
                await MoveAllMonsterHandToDiscard(pcs2);
                var wall2 = pcs2.AllCards.OfType<ThingsVakuuStackedWall>().Single();
                MoveToHandSilent(pcs2, wall2);
                pcs2.Energy = 1;
                expectedHand2Block = wall2.DynamicVars["PrepareBlock"].IntValue +
                    (hand2.Stance == VakuuHandStance.Bastion ? ThingsVakuuHandStancePower.BastionBlockBonus : 0);
                await PlayManualCardAsync(wall2, p2, null);
                await ExitMonsterPhaseViaEndTurnActionAsync(p2);
                Assert(!proxy2.IsInMonsterPhase, "2P P2 exited Phase 1 cleanly.");
            }

            // Phase 2: P1 plays 0 real cards -> PaelsEye MUST remain Active and grant an Extra Turn!
            Assert(paelsEye.Status == RelicStatus.Active,
                $"{playerCount}P manual Phase 1 command card play did NOT deactivate PaelsEye (status={paelsEye.Status}).");
            Assert(ShouldTakeExtraTurn(s.State, p1),
                $"{playerCount}P Hook.ShouldTakeExtraTurn(combatState, p1) is true when P1 played 0 real cards in Phase 2.");

            // Simulate Extra Turn start on the SAME RoundNumber == 1 (NO Enemy Turn!)
            await paelsEye.AfterTakingExtraTurn(p1);
            await Hook.BeforeSideTurnStart(s.State, CombatSide.Player, [p1.Creature]);
            await Hook.AfterSideTurnStart(s.State, CombatSide.Player, [p1.Creature]);
            Assert(!ThingsVakuuProxyPower.NeedsMonsterPhaseTransition(p1),
                $"{playerCount}P Extra Turn on same RoundNumber==1 keeps NeedsMonsterPhaseTransition == false.");

            await EnterMonsterPhaseViaAutoPrePlayAsync(s.State, p1);
            Assert(!proxy1.IsInMonsterPhase,
                $"{playerCount}P Extra Turn SKIPS Phase 1 Command Hand cleanly.");
            Assert(pcs1.Hand.Cards.Contains(realMarker1) && pcs1.AllCards.All(c => c is not ThingsVakuuCommandCard),
                $"{playerCount}P Extra Turn keeps P1 on their real hand with zero command cards.");

            // Verify Hand 1's CasualSwipe (and in 2P, Hand 2's StackedWall) intents are 100% preserved across Extra Turn!
            Assert(hand1.NextMove.Id == ThingsVakuuRemnant.ComposedMoveId &&
                   hand1.NextMove.Intents.OfType<SingleAttackIntent>().Single()
                       .GetTotalDamage(allPlayerCreatures, hand1.Creature) == expectedHand1Dmg,
                $"{playerCount}P Extra Turn preserves Hand 1's CasualSwipe ({expectedHand1Dmg}) intent 100%.");
            if (hand2 != null)
            {
                Assert(hand2.NextMove.Id == ThingsVakuuRemnant.ComposedMoveId &&
                       hand2.NextMove.Intents.OfType<DefendIntent>().Any(),
                    "2P Extra Turn preserves Hand 2's StackedWall (DefendIntent) 100%.");
            }

            // Execute Enemy Turn -> verify preserved intents actually fire, then AfterSideTurnEnd(Enemy) -> Round 2!
            await CreatureCmd.LoseBlock(Choice, p1.Creature, p1.Creature.Block, null);
            int p1HpBefore = p1.Creature.CurrentHp;
            s.State.CurrentSide = CombatSide.Enemy;
            await hand1.PerformMove();
            Assert(p1HpBefore - p1.Creature.CurrentHp == expectedHand1Dmg,
                $"{playerCount}P Enemy Turn executes preserved Hand 1 CasualSwipe ({expectedHand1Dmg} dmg, took {p1HpBefore - p1.Creature.CurrentHp}).");
            if (hand2 != null)
            {
                await hand2.PerformMove();
                Assert(hand2.Creature.Block == expectedHand2Block,
                    $"2P Enemy Turn executes preserved Hand 2 StackedWall ({expectedHand2Block} Block, got {hand2.Creature.Block}).");
            }

            await Hook.AfterSideTurnEnd(s.State, CombatSide.Enemy, s.State.Enemies.ToArray());

            // Advance to Round 2 -> verify Round 2 cleanly re-enters Phase 1 Command Hand!
            s.State.RoundNumber = 2;
            s.State.CurrentSide = CombatSide.Player;
            await Hook.BeforeSideTurnStart(s.State, CombatSide.Player, allPlayerCreatures);
            Assert(ThingsVakuuProxyPower.NeedsMonsterPhaseTransition(p1),
                $"{playerCount}P Round 2 restores NeedsMonsterPhaseTransition == true.");
            await EnterMonsterPhaseViaAutoPrePlayAsync(s.State, p1);
            Assert(proxy1.IsInMonsterPhase && pcs1.Hand.Cards.All(c => c is ThingsVakuuCommandCard),
                $"{playerCount}P Round 2 cleanly re-enters Phase 1 Command Hand.");
        }
    }

    private static async Task CheckPhase2VulnerableDurationAndTurnEndSafetyNet()
    {
        // 1) Verify Scheme 1A Vulnerable from Phase 1 boosts player's real Phase 2 attack by 1.5x,
        //    then expires cleanly at Enemy Turn End (does not linger into Round 2).
        Fixture s = await CreateScenario(players: 1, ascension: 0, seed: "vakuu-p2-vuln-safety");
        Player p = s.Player;
        PlayerCombatState pcs = p.PlayerCombatState!;
        ThingsVakuuProxyPower proxy = p.Creature.GetPower<ThingsVakuuProxyPower>()!;

        CardModel realStrike = s.State.CreateCard<StrikeIronclad>(p);
        await CardPileCmd.AddGeneratedCardToCombat(realStrike, PileType.Hand, null);
        pcs.Energy = 3;

        await EnterMonsterPhaseViaAutoPrePlayAsync(s.State, p);
        await MoveAllMonsterHandToDiscard(pcs);
        var expose = pcs.AllCards.OfType<ThingsVakuuExposeFlaw>().Single();
        MoveToHandSilent(pcs, expose);
        pcs.Energy = 1;
        await PlayCommandCardAsync(expose, p, null);
        Assert(s.Hand.Creature.GetPower<VulnerablePower>() is { Amount: 1, SkipNextDurationTick: false },
            "ExposeFlaw applies 1 Vulnerable with SkipNextDurationTick=false in Phase 1.");

        pcs.Energy = 0;
        await ExitMonsterPhaseViaEndTurnActionAsync(p);
        Assert(!proxy.IsInMonsterPhase && s.Hand.Creature.GetPowerAmount<VulnerablePower>() == 1,
            "Hand enters Phase 2 with 1 Vulnerable active.");

        int handHpBeforeStrike = s.Hand.Creature.CurrentHp;
        await PlayCommandCardAsync(realStrike, p, s.Hand.Creature);
        Assert(handHpBeforeStrike - s.Hand.Creature.CurrentHp == 9,
            $"Phase 2 StrikeIronclad deals 6 * 1.5 = 9 damage into Hand's 1 Vulnerable (dealt {handHpBeforeStrike - s.Hand.Creature.CurrentHp}).");

        await Hook.AfterSideTurnEnd(s.State, CombatSide.Enemy, s.State.Enemies.ToArray());
        Assert(s.Hand.Creature.GetPower<VulnerablePower>() == null,
            "1 Vulnerable expires cleanly at Enemy Turn End without lingering into Round 2.");

        // 2) Verify BeforeSideTurnEndVeryEarly safety net restores real piles/energy and commits backlash once
        //    if turn end somehow fires while still inside Phase 1.
        s.State.RoundNumber = 2;
        s.State.CurrentSide = CombatSide.Player;
        CardModel realBurn = s.State.CreateCard<Burn>(p);
        await CardPileCmd.AddGeneratedCardToCombat(realBurn, PileType.Hand, null);
        pcs.Energy = 2;

        await EnterMonsterPhaseViaAutoPrePlayAsync(s.State, p);
        await MoveAllMonsterHandToDiscard(pcs);
        var slams = pcs.AllCards.OfType<ThingsVakuuDeckSlam>().Take(2).ToList();
        MoveToHandSilent(pcs, slams[0]);
        MoveToHandSilent(pcs, slams[1]);
        pcs.Energy = 1; // 2 Attacks + 1 Energy = 21 backlash
        proxy.RefreshBoundOrFallbackHandIntent();

        await proxy.BeforeSideTurnEndVeryEarly(Choice, CombatSide.Player, [p.Creature]);
        Assert(!proxy.IsInMonsterPhase && pcs.AllCards.All(c => c is not ThingsVakuuCommandCard),
            "BeforeSideTurnEndVeryEarly exits Phase 1 cleanly with zero leaked command cards.");
        Assert(pcs.Hand.Cards.Contains(realBurn) && pcs.Energy == 2,
            $"BeforeSideTurnEndVeryEarly restores real hand and stashed energy 2 (got {pcs.Energy}).");
        Assert(s.Hand.QueuedInstinctBacklash == 21,
            $"BeforeSideTurnEndVeryEarly commits exact 21 backlash once (got {s.Hand.QueuedInstinctBacklash}).");
    }

    private sealed class SimulatedPairedDrainScope
    {
        public SimulatedPairedDrainScope(CardModel card)
        {
            Card = card;
        }

        public CardModel Card { get; }
        public bool PostfixRan { get; private set; }
        public bool FinalizerRan { get; private set; }

        public void MarkPostfix() => PostfixRan = true;
        public void MarkFinalizer() => FinalizerRan = true;
    }

    private static class SimulatedPairedStateAfterCardChangedPilesPatch
    {
        public static int PrefixCalls;
        public static int PostfixCalls;
        public static int FinalizerCalls;
        public static bool SawNullStateInPostfix;
        public static bool SawNullStateInFinalizer;
        public static bool SawNullResultInPostfix;
        public static bool SawFinalizerWithoutPostfix;
        public static bool LastRunOriginalInPostfix;
        public static Exception? ObservedFinalizerException;

        public static void Reset()
        {
            PrefixCalls = 0;
            PostfixCalls = 0;
            FinalizerCalls = 0;
            SawNullStateInPostfix = false;
            SawNullStateInFinalizer = false;
            SawNullResultInPostfix = false;
            SawFinalizerWithoutPostfix = false;
            LastRunOriginalInPostfix = false;
            ObservedFinalizerException = null;
        }

        // Mirrors third-party paired-state patches (e.g. YUICore HookPendingRelicTriggerDrainPatch)
        // at default Priority.Normal (400) taking a reference-type parameter + out __state:
        // Harmony's AffectsOriginal() returns true, so an earlier Priority.Normal bool Prefix returning false
        // would skip this Prefix while still running Postfix/Finalizer with uninitialized __state -> NRE.
        public static void Prefix(CardModel card, out object __state)
        {
            PrefixCalls++;
            __state = new SimulatedPairedDrainScope(card);
        }

        public static void Postfix(object? __state, bool __runOriginal, ref Task? __result)
        {
            PostfixCalls++;
            LastRunOriginalInPostfix = __runOriginal;
            if (__state is not SimulatedPairedDrainScope scope || scope.Card == null)
            {
                SawNullStateInPostfix = true;
                throw new NullReferenceException("Simulated paired-state Postfix received uninitialized __state.");
            }

            if (__result == null)
            {
                SawNullResultInPostfix = true;
            }

            scope.MarkPostfix();
        }

        public static Exception? Finalizer(Exception? __exception, object? __state)
        {
            FinalizerCalls++;
            ObservedFinalizerException = __exception;
            if (__state is not SimulatedPairedDrainScope scope || scope.Card == null)
            {
                SawNullStateInFinalizer = true;
                throw new NullReferenceException("Simulated paired-state Finalizer received uninitialized __state.");
            }

            if (__exception == null && !scope.PostfixRan)
            {
                SawFinalizerWithoutPostfix = true;
            }

            scope.MarkFinalizer();
            return __exception;
        }
    }

    private static class SimulatedEarlierShortCircuitAfterCardChangedPilesPatch
    {
        public static Task? SentinelTask;
        public static int Calls;

        public static void Reset(Task sentinel)
        {
            SentinelTask = sentinel;
            Calls = 0;
        }

        public static bool Prefix(CardModel card, ref Task __result)
        {
            Calls++;
            if (card is ThingsVakuuCommandCard && SentinelTask != null)
            {
                __result = SentinelTask;
                return false;
            }

            return true;
        }
    }

    private static async Task CheckHarmonyPrefixPriorityAndPairedStateModCompatibility()
    {
        // 1) Audit EVERY short-circuiting bool Prefix in VakuuRemnantPatches:
        //    all must carry [HarmonyPriority(Priority.Last)] (< Priority.Normal = 400) and accept bool __runOriginal,
        //    while UnscaledBacklashDamageHookPatch and RestoreVakuuPilesBeforeAutoPostPlayPatch stay void at Priority.First.
        Type vakuuPatchesType = typeof(ThingsVakuuRemnant).Assembly.GetType(
            "STS2_Things.Hooks.VakuuRemnantPatches", throwOnError: true)!;
        Type[] nestedPatchTypes = vakuuPatchesType.GetNestedTypes(BindingFlags.Public | BindingFlags.NonPublic);
        int auditedBoolPrefixes = 0;
        MethodInfo? unscaledBacklashPrefix = null;
        MethodInfo? restoreBeforeAutoPostPlayPrefix = null;

        foreach (Type patchType in nestedPatchTypes)
        {
            MethodInfo? prefix = patchType.GetMethod("Prefix", BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic);
            if (prefix == null)
                continue;

            if (patchType.Name == "UnscaledBacklashDamageHookPatch")
            {
                unscaledBacklashPrefix = prefix;
                HarmonyPriority? firstAttr = prefix.GetCustomAttribute<HarmonyPriority>()
                    ?? patchType.GetCustomAttribute<HarmonyPriority>();
                Assert(prefix.ReturnType == typeof(void) && firstAttr != null && firstAttr.info.priority == Priority.First,
                    $"UnscaledBacklashDamageHookPatch.Prefix stays void with Priority.First (got return={prefix.ReturnType.Name}, priority={firstAttr?.info.priority}).");
                continue;
            }

            if (patchType.Name == "RestoreVakuuPilesBeforeAutoPostPlayPatch")
            {
                restoreBeforeAutoPostPlayPrefix = prefix;
                HarmonyPriority? firstAttr = prefix.GetCustomAttribute<HarmonyPriority>()
                    ?? patchType.GetCustomAttribute<HarmonyPriority>();
                Assert(prefix.ReturnType == typeof(void) && firstAttr != null && firstAttr.info.priority == Priority.First,
                    $"RestoreVakuuPilesBeforeAutoPostPlayPatch.Prefix stays void with Priority.First (got return={prefix.ReturnType.Name}, priority={firstAttr?.info.priority}).");
                continue;
            }

            if (prefix.ReturnType != typeof(bool))
                continue;

            auditedBoolPrefixes++;
            HarmonyPriority? prioAttr = prefix.GetCustomAttribute<HarmonyPriority>()
                ?? patchType.GetCustomAttribute<HarmonyPriority>();
            Assert(prioAttr != null && prioAttr.info.priority == Priority.Last && prioAttr.info.priority < Priority.Normal,
                $"{patchType.Name}.Prefix must carry [HarmonyPriority(Priority.Last)] (< 400; got {prioAttr?.info.priority.ToString() ?? "default/400"}).");

            ParameterInfo? runOriginalParam = prefix.GetParameters()
                .FirstOrDefault(param => param.Name == "__runOriginal");
            Assert(runOriginalParam != null && runOriginalParam.ParameterType == typeof(bool),
                $"{patchType.Name}.Prefix must accept bool __runOriginal.");
        }

        Assert(auditedBoolPrefixes == 46,
            $"Audited all 46 active short-circuiting bool Prefixes in VakuuRemnantPatches (got {auditedBoolPrefixes}).");
        Assert(unscaledBacklashPrefix != null,
            "Verified UnscaledBacklashDamageHookPatch.Prefix is present and preserved at Priority.First.");
        Assert(restoreBeforeAutoPostPlayPrefix != null,
            "Verified RestoreVakuuPilesBeforeAutoPostPlayPatch.Prefix is present and hardened at Priority.First.");

        // Verify live Harmony patch registry reflects Priority.Last (< Priority.Normal = 400) for all 46 prefixes.
        int liveVakuuBoolPrefixes = 0;
        foreach (MethodBase patchedMethod in Harmony.GetAllPatchedMethods())
        {
            Patches? info = Harmony.GetPatchInfo(patchedMethod);
            if (info == null)
                continue;

            foreach (Patch patch in info.Prefixes)
            {
                if (patch.PatchMethod?.DeclaringType?.DeclaringType != vakuuPatchesType)
                    continue;
                if (patch.PatchMethod.ReturnType != typeof(bool))
                    continue;

                liveVakuuBoolPrefixes++;
                Assert(patch.priority == Priority.Last && patch.priority < Priority.Normal,
                    $"Live Harmony Prefix {patch.PatchMethod.DeclaringType.Name}.{patch.PatchMethod.Name} on {patchedMethod.DeclaringType?.Name}.{patchedMethod.Name} has Priority.Last (got {patch.priority}).");
            }
        }

        Assert(liveVakuuBoolPrefixes == auditedBoolPrefixes,
            $"All {auditedBoolPrefixes} VakuuRemnantPatches bool Prefixes are registered live in Harmony at Priority.Last (found {liveVakuuBoolPrefixes}).");

        // 2) Live regression for F2 #89806466: install a simulated default-priority (400) paired
        //    Prefix(out object __state) + Postfix(object __state) + Finalizer(object __state) mod patch on
        //    Hook.AfterCardChangedPiles AFTER STS2_Things patches, and verify zero NRE and zero Turn-1 draw softlock.
        MethodInfo? afterCardChangedPiles = AccessTools.DeclaredMethod(
            typeof(Hook),
            nameof(Hook.AfterCardChangedPiles));
        Assert(afterCardChangedPiles != null, "Resolved Hook.AfterCardChangedPiles target method.");

        var pairedStateHarmony = new Harmony("Probe.SimulatedPairedStateAfterCardChangedPiles");
        try
        {
            SimulatedPairedStateAfterCardChangedPilesPatch.Reset();
            pairedStateHarmony.Patch(
                afterCardChangedPiles,
                prefix: new HarmonyMethod(AccessTools.DeclaredMethod(typeof(SimulatedPairedStateAfterCardChangedPilesPatch), nameof(SimulatedPairedStateAfterCardChangedPilesPatch.Prefix))!),
                postfix: new HarmonyMethod(AccessTools.DeclaredMethod(typeof(SimulatedPairedStateAfterCardChangedPilesPatch), nameof(SimulatedPairedStateAfterCardChangedPilesPatch.Postfix))!),
                finalizer: new HarmonyMethod(AccessTools.DeclaredMethod(typeof(SimulatedPairedStateAfterCardChangedPilesPatch), nameof(SimulatedPairedStateAfterCardChangedPilesPatch.Finalizer))!));

            Patches? afterPilesInfo = Harmony.GetPatchInfo(afterCardChangedPiles);
            Assert(afterPilesInfo != null, "Hook.AfterCardChangedPiles Harmony patch info is available.");
            Patch? simPrefix = afterPilesInfo.Prefixes.SingleOrDefault(patch => patch.owner == pairedStateHarmony.Id);
            Patch? vakuuPrefix = afterPilesInfo.Prefixes.SingleOrDefault(patch => patch.PatchMethod?.DeclaringType?.Name == "IsolateCommandCardsAfterCardChangedPilesPatch");
            Assert(simPrefix != null && vakuuPrefix != null &&
                   simPrefix.priority == Priority.Normal &&
                   vakuuPrefix.priority == Priority.Last &&
                   vakuuPrefix.priority < simPrefix.priority,
                $"Hook.AfterCardChangedPiles orders simulated mod Prefix ({simPrefix?.priority}) ahead of VakuuRemnantPatches ({vakuuPrefix?.priority}).");

            Fixture s = await CreateScenario(players: 1, ascension: 0, seed: "vakuu-f2-89806466-paired-state");
            Player p = s.Player;
            PlayerCombatState pcs = p.PlayerCombatState!;
            pcs.Energy = 3;

            // Direct invocation with ThingsVakuuDemonWhisper (the exact command card in F2 #89806466).
            CardModel demonWhisper = s.State.CreateCard<ThingsVakuuDemonWhisper>(p);
            await Hook.AfterCardChangedPiles(s.Run, s.State, demonWhisper, PileType.Draw, null);

            Assert(SimulatedPairedStateAfterCardChangedPilesPatch.PrefixCalls == 1 &&
                   SimulatedPairedStateAfterCardChangedPilesPatch.PostfixCalls == 1 &&
                   SimulatedPairedStateAfterCardChangedPilesPatch.FinalizerCalls == 1 &&
                   !SimulatedPairedStateAfterCardChangedPilesPatch.LastRunOriginalInPostfix &&
                   !SimulatedPairedStateAfterCardChangedPilesPatch.SawNullStateInPostfix &&
                   !SimulatedPairedStateAfterCardChangedPilesPatch.SawNullStateInFinalizer &&
                   !SimulatedPairedStateAfterCardChangedPilesPatch.SawNullResultInPostfix &&
                   !SimulatedPairedStateAfterCardChangedPilesPatch.SawFinalizerWithoutPostfix &&
                   SimulatedPairedStateAfterCardChangedPilesPatch.ObservedFinalizerException == null,
                $"Hook.AfterCardChangedPiles(ThingsVakuuDemonWhisper) runs paired Prefix/Postfix/Finalizer safely while skipping vanilla body (pre={SimulatedPairedStateAfterCardChangedPilesPatch.PrefixCalls}, post={SimulatedPairedStateAfterCardChangedPilesPatch.PostfixCalls}, fin={SimulatedPairedStateAfterCardChangedPilesPatch.FinalizerCalls}, runOrig={SimulatedPairedStateAfterCardChangedPilesPatch.LastRunOriginalInPostfix}, ex={SimulatedPairedStateAfterCardChangedPilesPatch.ObservedFinalizerException?.GetType().Name ?? "none"}).");

            // Control check: a non-command real player card still runs vanilla Hook.AfterCardChangedPiles.
            SimulatedPairedStateAfterCardChangedPilesPatch.Reset();
            CardModel realCard = pcs.DrawPile.Cards.First();
            await Hook.AfterCardChangedPiles(s.Run, s.State, realCard, PileType.Discard, null);
            Assert(SimulatedPairedStateAfterCardChangedPilesPatch.PrefixCalls == 1 &&
                   SimulatedPairedStateAfterCardChangedPilesPatch.PostfixCalls == 1 &&
                   SimulatedPairedStateAfterCardChangedPilesPatch.FinalizerCalls == 1 &&
                   SimulatedPairedStateAfterCardChangedPilesPatch.LastRunOriginalInPostfix &&
                   SimulatedPairedStateAfterCardChangedPilesPatch.ObservedFinalizerException == null,
                $"Hook.AfterCardChangedPiles({realCard.Id.Entry}) still runs vanilla body cleanly (runOrig={SimulatedPairedStateAfterCardChangedPilesPatch.LastRunOriginalInPostfix}).");

            // Full Turn 1 Monster Phase entry drawing all 5 command cards alongside the paired-state mod.
            SimulatedPairedStateAfterCardChangedPilesPatch.Reset();
            await EnterMonsterPhaseViaAutoPrePlayAsync(s.State, p);
            Assert(pcs.Hand.Cards.Count == 5 && pcs.Hand.Cards.All(c => c is ThingsVakuuCommandCard),
                $"Turn 1 Monster Phase draws all 5 command cards without softlocking alongside paired-state mod (got {pcs.Hand.Cards.Count}).");
            Assert(SimulatedPairedStateAfterCardChangedPilesPatch.PrefixCalls >= 5 &&
                   SimulatedPairedStateAfterCardChangedPilesPatch.PrefixCalls == SimulatedPairedStateAfterCardChangedPilesPatch.PostfixCalls &&
                   SimulatedPairedStateAfterCardChangedPilesPatch.PrefixCalls == SimulatedPairedStateAfterCardChangedPilesPatch.FinalizerCalls &&
                   !SimulatedPairedStateAfterCardChangedPilesPatch.SawNullStateInPostfix &&
                   !SimulatedPairedStateAfterCardChangedPilesPatch.SawNullStateInFinalizer &&
                   !SimulatedPairedStateAfterCardChangedPilesPatch.SawNullResultInPostfix &&
                   !SimulatedPairedStateAfterCardChangedPilesPatch.SawFinalizerWithoutPostfix &&
                   SimulatedPairedStateAfterCardChangedPilesPatch.ObservedFinalizerException == null,
                $"Turn 1 Monster Phase draw ran paired Prefix/Postfix/Finalizer symmetrically without NRE (pre={SimulatedPairedStateAfterCardChangedPilesPatch.PrefixCalls}, post={SimulatedPairedStateAfterCardChangedPilesPatch.PostfixCalls}, fin={SimulatedPairedStateAfterCardChangedPilesPatch.FinalizerCalls}).");
        }
        finally
        {
            pairedStateHarmony.UnpatchAll(pairedStateHarmony.Id);
        }

        // 3) Verify an earlier default-priority bool Prefix returning false preserves its own __result
        //    without VakuuRemnantPatches clobbering it (guarded by __runOriginal).
        var earlierSkipHarmony = new Harmony("Probe.SimulatedEarlierShortCircuitAfterCardChangedPiles");
        try
        {
            var sentinelTcs = new TaskCompletionSource();
            sentinelTcs.SetResult();
            Assert(!ReferenceEquals(sentinelTcs.Task, Task.CompletedTask),
                "Sentinel Task instance is distinct from Task.CompletedTask.");

            SimulatedEarlierShortCircuitAfterCardChangedPilesPatch.Reset(sentinelTcs.Task);
            earlierSkipHarmony.Patch(
                afterCardChangedPiles,
                prefix: new HarmonyMethod(AccessTools.DeclaredMethod(typeof(SimulatedEarlierShortCircuitAfterCardChangedPilesPatch), nameof(SimulatedEarlierShortCircuitAfterCardChangedPilesPatch.Prefix))!));

            Fixture s2 = await CreateScenario(players: 1, ascension: 0, seed: "vakuu-f2-89806466-earlier-skip");
            CardModel whisper2 = s2.State.CreateCard<ThingsVakuuDemonWhisper>(s2.Player);
            Task returnedTask = Hook.AfterCardChangedPiles(s2.Run, s2.State, whisper2, PileType.Draw, null);
            await returnedTask;
            Assert(SimulatedEarlierShortCircuitAfterCardChangedPilesPatch.Calls == 1 &&
                   ReferenceEquals(returnedTask, sentinelTcs.Task),
                "Earlier default-priority Prefix short-circuiting Hook.AfterCardChangedPiles preserves its own __result without VakuuRemnantPatches clobbering it.");
        }
        finally
        {
            earlierSkipHarmony.UnpatchAll(earlierSkipHarmony.Id);
        }
    }

    private static async Task CheckPhase1EndTurnAndAutoPlayDefensiveGuards()
    {
        // a) Verify RestoreVakuuPilesBeforeAutoPostPlayPatch is live at Priority.First on Hook.AfterAutoPostPlayPhaseEntered
        //    and restores real piles BEFORE StampedePower runs if AfterAutoPostPlayPhaseEntered ever fires mid-Phase-1.
        MethodInfo? afterAutoPostPlay = AccessTools.DeclaredMethod(
            typeof(Hook),
            nameof(Hook.AfterAutoPostPlayPhaseEntered));
        Assert(afterAutoPostPlay != null, "Resolved Hook.AfterAutoPostPlayPhaseEntered target method.");
        Patches? postPlayPatchInfo = Harmony.GetPatchInfo(afterAutoPostPlay);
        Patch? restorePatch = postPlayPatchInfo?.Prefixes.SingleOrDefault(
            patch => patch.PatchMethod?.DeclaringType?.Name == "RestoreVakuuPilesBeforeAutoPostPlayPatch");
        Assert(restorePatch != null && restorePatch.priority == Priority.First,
            $"RestoreVakuuPilesBeforeAutoPostPlayPatch is registered live at Priority.First (got {restorePatch?.priority.ToString() ?? "missing"}).");

        {
            Fixture s = await CreateScenario(players: 1, ascension: 0, seed: "vakuu-f2-c1994232-postplay");
            Player p = s.Player;
            PlayerCombatState pcs = p.PlayerCombatState!;
            ThingsVakuuProxyPower proxy = p.Creature.GetPower<ThingsVakuuProxyPower>()!;

            await PowerCmd.Apply<StampedePower>(Choice, p.Creature, 1, p.Creature, null);
            CardModel realStrike = s.State.CreateCard<StrikeIronclad>(p);
            await CardPileCmd.AddGeneratedCardToCombat(realStrike, PileType.Hand, null);
            pcs.Energy = 2;

            await EnterMonsterPhaseViaAutoPrePlayAsync(s.State, p);
            await MoveAllMonsterHandToDiscard(pcs);
            var swipe = pcs.AllCards.OfType<ThingsVakuuCasualSwipe>().First();
            MoveToHandSilent(pcs, swipe);
            pcs.Energy = 0;

            int handHpBefore = s.Hand.Creature.CurrentHp;
            var hookChoice = new HookPlayerChoiceContext(p, LocalContext.NetId ?? p.NetId, GameActionType.Combat);
            await Hook.AfterAutoPostPlayPhaseEntered(hookChoice, s.State, p);

            Assert(!proxy.IsInMonsterPhase && pcs.AllCards.All(c => c is not ThingsVakuuCommandCard),
                "AfterAutoPostPlayPhaseEntered Priority.First prefix restored real piles before StampedePower ran.");
            Assert(s.Hand.Creature.CurrentHp < handHpBefore,
                $"StampedePower auto-played restored real StrikeIronclad instead of Vakuu's command hand (handHp {handHpBefore} -> {s.Hand.Creature.CurrentHp}).");
            Assert(proxy.CommandAttacksPlayedThisTurn == 0 &&
                   s.Hand.NextMove.Intents.OfType<SingleAttackIntent>().All(IsInstinctiveBacklashIntent),
                "StampedePower did NOT auto-play CasualSwipe during AfterAutoPostPlayPhaseEntered.");
        }

        // b) Verify CardCmd.AutoPlay on a ThingsVakuuCommandCard during Phase 1 is blocked cleanly
        //    (both direct Hand auto-play and DistilledChaos / CardPileCmd.AutoPlayFromDrawPile Play-pile path),
        //    while real player cards in Phase 2 still auto-play normally.
        {
            Fixture s = await CreateScenario(players: 1, ascension: 0, seed: "vakuu-f2-c1994232-autoplay");
            Player p = s.Player;
            PlayerCombatState pcs = p.PlayerCombatState!;
            ThingsVakuuProxyPower proxy = p.Creature.GetPower<ThingsVakuuProxyPower>()!;

            pcs.Energy = 3;
            await EnterMonsterPhaseViaAutoPrePlayAsync(s.State, p);
            await MoveAllMonsterHandToDiscard(pcs);
            proxy.RefreshBoundOrFallbackHandIntent();

            var swipe = pcs.AllCards.OfType<ThingsVakuuCasualSwipe>().First();
            MoveToHandSilent(pcs, swipe);
            pcs.Energy = 3;
            proxy.RefreshBoundOrFallbackHandIntent();
            int handPowersBefore = s.Hand.Creature.Powers.Count;

            Task blockedTask = CardCmd.AutoPlay(Choice, swipe, null);
            Assert(blockedTask.IsCompletedSuccessfully,
                "CardCmd.AutoPlay on Phase 1 ThingsVakuuCommandCard returns a completed task immediately.");
            await blockedTask;

            Assert(swipe.Pile?.Type == PileType.Hand,
                $"Blocked AutoPlay leaves ThingsVakuuCasualSwipe unplayed in Hand (got pile={swipe.Pile?.Type}).");
            Assert(pcs.Energy == 3 &&
                   proxy.CommandAttacksPlayedThisTurn == 0 &&
                   s.Hand.NextMove.Intents.OfType<SingleAttackIntent>().All(IsInstinctiveBacklashIntent) &&
                   !s.Hand.NextMove.Intents.OfType<DefendIntent>().Any(),
                $"Blocked AutoPlay executed zero command effects (energy={pcs.Energy}, atks={proxy.CommandAttacksPlayedThisTurn}, move={s.Hand.NextMove.Id}).");

            // DistilledChaos path: CardPileCmd.AutoPlayFromDrawPile moves top Draw cards to Play then calls CardCmd.AutoPlay.
            await CardPileCmd.AutoPlayFromDrawPile(Choice, p, 3, CardPilePosition.Top, forceExhaust: false);
            Assert(!pcs.PlayPile.Cards.Any(),
                $"AutoPlayFromDrawPile during Phase 1 leaves 0 command cards stranded in PlayPile (got {pcs.PlayPile.Cards.Count}).");
            Assert(pcs.Energy == 3 &&
                   proxy.CommandAttacksPlayedThisTurn == 0 &&
                   s.Hand.Creature.Powers.Count == handPowersBefore &&
                   s.Hand.NextMove.Intents.OfType<SingleAttackIntent>().All(IsInstinctiveBacklashIntent) &&
                   !s.Hand.NextMove.Intents.OfType<DefendIntent>().Any() &&
                   !s.Hand.NextMove.Intents.OfType<BuffIntent>().Any() &&
                   !s.Hand.NextMove.Intents.OfType<DebuffIntent>().Any() &&
                   !s.Hand.NextMove.Intents.OfType<StatusIntent>().Any(),
                $"AutoPlayFromDrawPile during Phase 1 executed zero command effects (energy={pcs.Energy}, atks={proxy.CommandAttacksPlayedThisTurn}, move={s.Hand.NextMove.Id}).");

            // Control check: CardCmd.AutoPlay still plays real player cards normally in Phase 2!
            await MoveAllMonsterHandToDiscard(pcs);
            pcs.Energy = 0;
            await ExitMonsterPhaseViaEndTurnActionAsync(p);
            Assert(!proxy.IsInMonsterPhase, "Exited Phase 1 cleanly before real-card AutoPlay control check.");

            CardModel realDefend = s.State.CreateCard<DefendIronclad>(p);
            await CardPileCmd.AddGeneratedCardToCombat(realDefend, PileType.Hand, null);
            int blockBefore = p.Creature.Block;
            await CardCmd.AutoPlay(Choice, realDefend, null);
            Assert(p.Creature.Block > blockBefore && realDefend.Pile?.Type == PileType.Discard,
                $"Real player card DefendIronclad still auto-plays normally in Phase 2 (block {blockBefore} -> {p.Creature.Block}, pile={realDefend.Pile?.Type}).");
        }

        // c) Verify direct PlayerCmd.EndTurn(player, canBackOut: true) during Phase 1 mirrors EndPlayerTurnActionGuardPatch:
        //    - While blocked (unspent Monster Energy + playable command card): stays in Phase 1, NOT ready to end turn.
        //    - When unblocked: transitions cleanly to Phase 2 (restores real hand & energy, zero leaked command cards)
        //      instead of ending the player's turn or letting AfterAutoPostPlayPhaseEntered run on Vakuu's command hand.
        //    - Subsequent call in Phase 2 ends the player's turn normally.
        {
            Fixture s = await CreateScenario(players: 1, ascension: 0, seed: "vakuu-f2-c1994232-endturn");
            Player p = s.Player;
            PlayerCombatState pcs = p.PlayerCombatState!;
            ThingsVakuuProxyPower proxy = p.Creature.GetPower<ThingsVakuuProxyPower>()!;

            CardModel realMarker = s.State.CreateCard<Burn>(p);
            await CardPileCmd.AddGeneratedCardToCombat(realMarker, PileType.Hand, null);
            pcs.Energy = 2;

            await EnterMonsterPhaseViaAutoPrePlayAsync(s.State, p);
            Assert(proxy.IsInMonsterPhase && pcs.Energy == 3 && !pcs.Hand.Cards.Contains(realMarker),
                "Phase 1 active with 3 Monster Energy and real Burn stashed.");

            // Direct PlayerCmd.EndTurn while blocked keeps player in Phase 1 and does not mark ready to end turn.
            PlayerCmd.EndTurn(p, canBackOut: true);
            Assert(proxy.IsInMonsterPhase && !CombatManager.Instance.IsPlayerReadyToEndTurn(p),
                "Direct PlayerCmd.EndTurn(canBackOut: true) during locked Phase 1 blocks exit and does NOT end turn.");

            // Spend/clear Phase 1 so transition is unlocked -> direct PlayerCmd.EndTurn transitions Phase 1 -> Phase 2!
            await MoveAllMonsterHandToDiscard(pcs);
            pcs.Energy = 0;
            proxy.RefreshBoundOrFallbackHandIntent();

            PlayerCmd.EndTurn(p, canBackOut: true);
            Assert(!proxy.IsInMonsterPhase,
                "Direct PlayerCmd.EndTurn(canBackOut: true) during unlocked Phase 1 transitions to Phase 2.");
            Assert(!CombatManager.Instance.IsPlayerReadyToEndTurn(p),
                "Direct PlayerCmd.EndTurn(canBackOut: true) Phase 1 -> Phase 2 transition does NOT mark player ready to end turn.");
            Assert(pcs.AllCards.All(c => c is not ThingsVakuuCommandCard) &&
                   pcs.Hand.Cards.Contains(realMarker) &&
                   pcs.Energy == 2,
                $"Phase 1 -> Phase 2 handoff via PlayerCmd.EndTurn restored real hand/Burn and stashed energy 2 (got {pcs.Energy}).");

            // Now in Phase 2, calling PlayerCmd.EndTurn(canBackOut: true) ends the player's turn normally.
            PlayerCmd.EndTurn(p, canBackOut: true);
            Assert(CombatManager.Instance.IsPlayerReadyToEndTurn(p),
                "Direct PlayerCmd.EndTurn(canBackOut: true) in Phase 2 marks player ready to end turn normally.");
            UndoReadyToEndTurn(p);
        }
    }

    private async Task RenderAllCardsPreviewPngs()
    {
        SaveManager.Instance.SettingsSave.Language = "zhs";
        LocManager.Instance.SetLanguage("zhs");

        string outDir = Path.Combine(_root, "build", "vakuu_remnant", "cards_zhs");
        Directory.CreateDirectory(outDir);

        Fixture s = await CreateScenario(players: 1, ascension: 0, seed: "vakuu-render-sheet");
        Player p = s.Player;
        PlayerCombatState pcs = p.PlayerCombatState!;
        pcs.Energy = 3;
        await EnterMonsterPhaseViaAutoPrePlayAsync(s.State, p);

        Type[] orderedTypes =
        [
            // Row 1 (7): Attacks & Attack-Hybrids + Core Debuffs/Status
            typeof(ThingsVakuuCasualSwipe),
            typeof(ThingsVakuuCardFlurry),
            typeof(ThingsVakuuGuardedStrike),
            typeof(ThingsVakuuDeckSlam),
            typeof(ThingsVakuuCardStorm),
            typeof(ThingsVakuuDazeCascade),
            typeof(ThingsVakuuSlipBurns),
            // Row 2 (7): Defense, Heal & Buffs
            typeof(ThingsVakuuStackedWall),
            typeof(ThingsVakuuFoldedBulwark),
            typeof(ThingsVakuuIronboundStack),
            typeof(ThingsVakuuSealedWard),
            typeof(ThingsVakuuSiphonVitality),
            typeof(ThingsVakuuDrawPower),
            typeof(ThingsVakuuThornedDeck),
            // Row 3 (7): High-Tier Buffs, Debuffs & Short-Buff/Long-Nerf
            typeof(ThingsVakuuGildedBinding),
            typeof(ThingsVakuuForbiddenRitual),
            typeof(ThingsVakuuDemonWhisper),
            typeof(ThingsVakuuInkMire),
            typeof(ThingsVakuuScorchedSurge),
            typeof(ThingsVakuuBrittleBastion),
            typeof(ThingsVakuuOverdrawSurge),
            // Row 4 (7): Long-Buff/Short-Nerf & Sabotage / Energy Trade-offs
            typeof(ThingsVakuuCoiledRestraint),
            typeof(ThingsVakuuShatteredPact),
            typeof(ThingsVakuuLendEnergy),
            typeof(ThingsVakuuThrottleFlow),
            typeof(ThingsVakuuSlackGrip),
            typeof(ThingsVakuuExposeFlaw),
            typeof(ThingsVakuuFeedVakuu),
        ];

        var viewport = new SubViewport
        {
            Size = new Vector2I(360, 490),
            Disable3D = true,
            TransparentBg = false,
            RenderTargetUpdateMode = SubViewport.UpdateMode.Always,
        };
        AddChild(viewport);

        var backdrop = new ColorRect
        {
            Color = new Color(0.075f, 0.088f, 0.122f, 1.0f),
            Size = new Vector2(360, 490),
        };
        viewport.AddChild(backdrop);

        try { Godot.Bridge.ScriptManagerBridge.LookupScriptsInAssembly(typeof(ModelDb).Assembly); } catch { }
        try { Godot.Bridge.ScriptManagerBridge.LookupScriptsInAssembly(typeof(ThingsVakuuCommandCard).Assembly); } catch { }

        var cardScene = GD.Load<PackedScene>("res://scenes/cards/card.tscn");
        Assert(cardScene != null, "Loaded res://scenes/cards/card.tscn for card sheet rendering.");

        for (int i = 0; i < orderedTypes.Length; i++)
        {
            CardModel card = pcs.AllCards.First(c => c.GetType() == orderedTypes[i]);
            var nCard = cardScene!.Instantiate<NCard>();
            nCard.Model = card;
            nCard.Position = new Vector2(180f, 248f);
            nCard.Scale = new Vector2(1.02f, 1.02f);
            viewport.AddChild(nCard);

            for (int f = 0; f < 3; f++)
                await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
            nCard.UpdateVisuals(PileType.Hand, CardPreviewMode.Normal);
            for (int f = 0; f < 3; f++)
                await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
            RenderingServer.ForceDraw(false);

            Image img = viewport.GetTexture().GetImage();
            string file = Path.Combine(outDir, $"{i:D2}_{card.Id.Entry.ToLowerInvariant()}.png");
            Error err = img.SavePng(file);
            Assert(err == Error.Ok, $"Saved card preview PNG {file} ({err}).");

            viewport.RemoveChild(nCard);
            nCard.QueueFree();
            await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
        }

        RemoveChild(viewport);
        viewport.QueueFree();
    }

    private static Task MoveAllMonsterHandToDiscard(PlayerCombatState pcs)
    {
        foreach (CardModel card in pcs.Hand.Cards.ToList())
        {
            pcs.Hand.RemoveInternal(card, silent: true);
            pcs.DiscardPile.AddInternal(card, -1, silent: true);
        }
        return Task.CompletedTask;
    }

    private static void MoveToHandSilent(PlayerCombatState pcs, CardModel card)
    {
        if (card.Pile == pcs.Hand)
            return;
        card.Pile?.RemoveInternal(card, silent: true);
        pcs.Hand.AddInternal(card, -1, silent: true);
    }

    private static async Task PlayCommandCardAsync(CardModel card, Player player, Creature? target)
    {
        Assert(card.CanPlay(), $"Command card {card.Id.Entry} is playable (Energy={player.PlayerCombatState!.Energy}, Cost={card.EnergyCost.GetWithModifiers(CostModifiers.All)}).");
        var (energySpent, starsSpent) = await card.SpendResources();
        var resources = new ResourceInfo
        {
            EnergySpent = energySpent,
            EnergyValue = energySpent,
            StarsSpent = starsSpent,
            StarValue = starsSpent,
        };
        await card.OnPlayWrapper(Choice, target, isAutoPlay: false, resources, skipCardPileVisuals: true);
    }
}
