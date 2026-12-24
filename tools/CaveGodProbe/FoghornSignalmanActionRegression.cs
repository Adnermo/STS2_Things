// Native headless gameplay + Spine 4.2 + OpenDeck 2.5D regression for Act 3 Journey Railway Regular encounter:
//   - ThingsFoghornSignalmanEncounter (1x ThingsFoghornSignalman "信号灯守 / Signalman", OpenDeck preset, MotionDirection = +1.0)
//   - ThingsGreenSignalPower (total damage race incl. Blocked dmg -> live downgrade STALL_RAM -> CLEAR_WHISTLE)
//   - ThingsRedSignalPower (Skills/Powers safe; Attacks stack ThingsSignalViolationPower cap 4, live intent jump)
//   - ThingsSignalViolationPower (+4/A9:+5 dmg per stack on RED_HORN_MOVE, cleared after acting)
//   - Ascension A8/A9 + Multiplayer 2P/4P scaling + non-leakage into Corridor/Glory pools
using System.Reflection;
using Godot;
using HarmonyLib;
using MegaCrit.Sts2.Core.Combat;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.Entities.Creatures;
using MegaCrit.Sts2.Core.Entities.Players;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.Hooks;
using MegaCrit.Sts2.Core.HoverTips;
using MegaCrit.Sts2.Core.Localization;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Models.Acts;
using MegaCrit.Sts2.Core.Models.Cards;
using MegaCrit.Sts2.Core.Models.Characters;
using MegaCrit.Sts2.Core.Models.Powers;
using MegaCrit.Sts2.Core.MonsterMoves.Intents;
using MegaCrit.Sts2.Core.Nodes.Combat;
using MegaCrit.Sts2.Core.Rooms;
using MegaCrit.Sts2.Core.Runs;
using MegaCrit.Sts2.Core.Unlocks;
using MegaCrit.Sts2.Core.ValueProps;
using STS2_Things.Acts;
using STS2_Things.Config;
using STS2_Things.Encounters;
using STS2_Things.Hooks;
using STS2_Things.Monsters;
using STS2_Things.Powers;
using STS2_Things.Visuals;

public partial class CaveGodProbeNode
{
    private static bool FoghornSignalmanCreatureNode(Creature __instance, ref NCreature? __result)
    {
        if (__instance.Monster is not ThingsFoghornSignalman && !__instance.IsPlayer)
            return true;
        __result = ActionRoom?.GetCreatureNode(__instance);
        return false;
    }

    private static CombatState BuildFoghornSignalmanScenario(
        int playerCount,
        int ascension,
        string seed,
        out ThingsFoghornSignalman signalman)
    {
        var players = Enumerable.Range(1, playerCount)
            .Select(i => Player.CreateForNewRun<Ironclad>(UnlockState.all, (ulong)i))
            .ToArray();
        var run = RunState.CreateForTest(players, seed: seed, ascensionLevel: ascension);
        typeof(RunManager).GetProperty("State", BindingFlags.NonPublic | BindingFlags.Instance)!.SetValue(RunManager.Instance, run);
        typeof(RunManager).GetProperty("AscensionManager")!.SetValue(RunManager.Instance, ProbeRuntimeApi.Ascension(ascension));
        ProbeRuntimeApi.PrepareSelectors(run);

        var mutableEnc = (EncounterModel)ModelDb.Encounter<ThingsFoghornSignalmanEncounter>().ToMutable();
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

        ThingsFoghornSignalman? found = null;
        foreach (var (monster, slot) in mutableEnc.MonstersWithSlots)
        {
            var creature = room.CombatState.CreateCreature(monster, CombatSide.Enemy, slot);
            room.CombatState.AddCreature(creature);
            if (monster is ThingsFoghornSignalman s)
                found = s;
        }

        if (found == null)
            throw new InvalidOperationException("ThingsFoghornSignalmanEncounter did not spawn ThingsFoghornSignalman.");

        signalman = found;
        ActivateSyntheticCombat(room.CombatState);
        return room.CombatState;
    }

    private static async Task StartFoghornSignalmanCombatAsync(CombatState state, ThingsFoghornSignalman signalman)
    {
        await signalman.BeforeCombatStart();
        await signalman.AfterAddedToRoom();
        signalman.SetUpForCombat();
        signalman.Creature.OnSideSwitch();
        signalman.RollMove(state.PlayerCreatures);

        state.CurrentSide = CombatSide.Player;
        await Hook.BeforeSideTurnStart(state, CombatSide.Player, state.PlayerCreatures);
        await Hook.AfterSideTurnStart(state, CombatSide.Player, state.PlayerCreatures);
    }

    private static async Task StepSignalmanEnemyTurnAsync(CombatState state, ThingsFoghornSignalman signalman)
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

        if (signalman.Creature.IsAlive)
            await signalman.Creature.TakeTurn();

        await Hook.BeforeSideTurnEnd(state, CombatSide.Enemy, state.Enemies.Where(e => e.IsAlive).ToArray());
        await Hook.AfterSideTurnEnd(state, CombatSide.Enemy, state.Enemies.Where(e => e.IsAlive).ToArray());

        if (signalman.Creature.IsAlive)
        {
            signalman.Creature.OnSideSwitch();
            signalman.RollMove(state.PlayerCreatures);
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

    private static async Task PlaySignalmanCardAsync(CombatState state, Player player, CardModel card, Creature? target = null)
    {
        await CardPileCmd.Add(card, PileType.Hand, skipVisuals: true);
        await CardCmd.AutoPlay(new BlockingPlayerChoiceContext(), card, target, AutoPlayType.Default, skipXCapture: false, skipCardPileVisuals: true);
    }

    private async Task VerifyFoghornSignalmanActions()
    {
        string root = Path.GetFullPath(Path.Combine(ProjectSettings.GlobalizePath("res://"), "../.."));
        LocManager.Initialize();
        LocManager.Instance.SetLanguage("zhs");

        var spineStatus = GDExtensionManager.LoadExtension(Path.Combine(root, "addons/spine/spine_godot_extension.gdextension"));
        if (spineStatus is not (GDExtensionManager.LoadStatus.Ok or GDExtensionManager.LoadStatus.AlreadyLoaded))
            throw new InvalidOperationException($"Spine GDExtension failed to load: {spineStatus}");

        var checks = new List<string>();
        void Assert(bool cond, string msg)
        {
            if (!cond) throw new InvalidOperationException("ASSERT FAILED: " + msg);
            checks.Add("OK: " + msg);
        }

        void AssertPowerTipClean(PowerModel power, string label)
        {
            foreach (string lang in new[] { "zhs", "eng" })
            {
                LocManager.Instance.SetLanguage(lang);
                HoverTip[] tips = power.HoverTips.OfType<HoverTip>().ToArray();
                Assert(tips.Length > 0, $"{label} ({lang}) exposes HoverTips");
                foreach (HoverTip tip in tips)
                {
                    string desc = tip.Description;
                    Assert(!string.IsNullOrWhiteSpace(desc) && !desc.Contains('{') && !desc.Contains('}'),
                        $"{label} ({lang}) tip '{tip.Title}' formatted cleanly: {desc}");
                    Assert(!desc.Contains("（最多") && !desc.Contains("(max "),
                        $"{label} ({lang}) tip '{tip.Title}' avoids parenthetical max cap: {desc}");
                }

                string primaryDesc = tips[0].Description;
                if (power is ThingsGreenSignalPower)
                {
                    Assert(!primaryDesc.Contains("16") && !primaryDesc.Contains("19"),
                        $"{label} ({lang}) omits static ClearWhistle damage: {primaryDesc}");
                }
            }
            LocManager.Instance.SetLanguage("zhs");
        }

        // =====================================================================
        // Suite 0: Static catalog, Train-exclusive pool, Config, Loc, OpenDeck scene & Spine 4.2
        // =====================================================================
        {
            var enc = ModelDb.Encounter<ThingsFoghornSignalmanEncounter>();
            var mon = ModelDb.Monster<ThingsFoghornSignalman>();
            var greenPow = ModelDb.Power<ThingsGreenSignalPower>();
            var redPow = ModelDb.Power<ThingsRedSignalPower>();
            var violPow = ModelDb.Power<ThingsSignalViolationPower>();
            var journey = ModelDb.Act<ThingsJourney>();
            var glory = ModelDb.Act<Glory>();

            Assert(enc.RoomType == RoomType.Monster && !enc.IsWeak,
                "Suite 0: ThingsFoghornSignalmanEncounter is Act 3 Regular Monster (!IsWeak)");
            Assert(enc.HasScene && enc.Slots.SequenceEqual([ThingsFoghornSignalmanEncounter.SignalmanSlot]),
                "Suite 0: Encounter declares single slot 'signalman'");
            Assert(ThingsJourney.AllTrainRegularEncounters.Any(e => e.Id == enc.Id) && ThingsJourney.AllTrainRegularEncounters.Count == 4,
                $"Suite 0: ThingsJourney.AllTrainRegularEncounters contains Signalman (count={ThingsJourney.AllTrainRegularEncounters.Count})");
            Assert(ThingsJourney.GetEnabledTrainRegularEncounters().Any(e => e.Id == enc.Id),
                "Suite 0: ThingsJourney.GetEnabledTrainRegularEncounters() contains Signalman");
            Assert(ThingsJourney.IsTrainExclusiveNonBossEncounter(enc),
                "Suite 0: Signalman is marked Train-exclusive non-boss encounter");
            Assert(journey.GenerateAllEncounters().Any(e => e.Id == enc.Id),
                "Suite 0: Runtime ThingsJourney.GenerateAllEncounters() includes enabled Signalman for Act/ModelDb lookup");
            Assert(!glory.GenerateAllEncounters().Any(e => e.Id == enc.Id),
                "Suite 0: Vanilla Glory encounter pool is untouched");

            Assert(EncounterSelectionPolicy.EnabledKey(enc) == ThingsModConfig.EncounterFoghornSignalmanEnabled,
                "Suite 0: EncounterSelectionPolicy.EnabledKey resolves EncounterFoghornSignalmanEnabled");
            Assert(EncounterSelectionPolicy.WeightKey(enc) == ThingsModConfig.EncounterFoghornSignalmanWeightPercent,
                "Suite 0: EncounterSelectionPolicy.WeightKey resolves EncounterFoghornSignalmanWeightPercent");
            Assert(EncounterSelectionPolicy.StatKey(enc) == ThingsModConfig.EncounterFoghornSignalmanStatPercent,
                "Suite 0: EncounterSelectionPolicy.StatKey resolves EncounterFoghornSignalmanStatPercent");
            Assert(ThingsSettingsCatalog.Encounters.Any(e => e.Id == "foghorn_signalman"),
                "Suite 0: ThingsSettingsCatalog registers foghorn_signalman");

            // Localization keys across BOTH eng & zhs
            foreach (string lang in new[] { "eng", "zhs" })
            {
                LocManager.Instance.SetLanguage(lang);
                string mName = mon.Title.GetFormattedText();
                string eTitle = enc.Title.GetFormattedText();
                string gTitle = greenPow.Title.GetFormattedText();
                string rTitle = redPow.Title.GetFormattedText();
                string vTitle = violPow.Title.GetFormattedText();
                Assert(!string.IsNullOrWhiteSpace(mName) && !mName.Contains("THINGS_"), $"Suite 0: monster name in {lang}: {mName}");
                Assert(!string.IsNullOrWhiteSpace(eTitle) && !eTitle.Contains("THINGS_"), $"Suite 0: encounter title in {lang}: {eTitle}");
                string expectedName = lang == "zhs" ? "信号灯守" : "Signalman";
                Assert(mName == expectedName && eTitle == expectedName,
                    $"Suite 0: renamed display title in {lang} == '{expectedName}' (mon='{mName}', enc='{eTitle}')");
                Assert(!string.IsNullOrWhiteSpace(gTitle) && !gTitle.Contains("THINGS_"), $"Suite 0: GreenSignal title in {lang}: {gTitle}");
                Assert(!string.IsNullOrWhiteSpace(rTitle) && !rTitle.Contains("THINGS_"), $"Suite 0: RedSignal title in {lang}: {rTitle}");
                Assert(!string.IsNullOrWhiteSpace(vTitle) && !vTitle.Contains("THINGS_"), $"Suite 0: SignalViolation title in {lang}: {vTitle}");
                var expectedMoves = lang == "zhs"
                    ? new Dictionary<string, string>
                    {
                        ["THINGS_FOGHORN_SIGNALMAN.moves.STALL_RAM.title"] = "冲撞",
                        ["THINGS_FOGHORN_SIGNALMAN.moves.CLEAR_WHISTLE.title"] = "鸣哨",
                        ["THINGS_FOGHORN_SIGNALMAN.moves.RED_HORN.title"] = "警笛",
                    }
                    : new Dictionary<string, string>
                    {
                        ["THINGS_FOGHORN_SIGNALMAN.moves.STALL_RAM.title"] = "Ram",
                        ["THINGS_FOGHORN_SIGNALMAN.moves.CLEAR_WHISTLE.title"] = "Clear Whistle",
                        ["THINGS_FOGHORN_SIGNALMAN.moves.RED_HORN.title"] = "Red Horn",
                    };
                foreach ((string key, string expectedMoveTitle) in expectedMoves)
                {
                    string actualTitle = new LocString("monsters", key).GetRawText();
                    Assert(actualTitle == expectedMoveTitle,
                        $"Suite 0: monsters loc '{key}' ({lang}) == '{expectedMoveTitle}' (actual='{actualTitle}')");
                }
                string lossText = new LocString("encounters", "THINGS_FOGHORN_SIGNALMAN_ENCOUNTER.loss").GetRawText();
                Assert(!string.IsNullOrWhiteSpace(lossText) && !lossText.Contains("雾笛"),
                    $"Suite 0: encounter loss ({lang}) updated cleanly: {lossText}");
                foreach (string key in new[]
                {
                    "THINGS_GREEN_SIGNAL_POWER.smartDescription",
                    "THINGS_GREEN_SIGNAL_POWER.clearedDescription",
                    "THINGS_RED_SIGNAL_POWER.smartDescription",
                    "THINGS_RED_SIGNAL_POWER.multiplayerDescription",
                    "THINGS_SIGNAL_VIOLATION_POWER.smartDescription",
                })
                {
                    Assert(!string.IsNullOrWhiteSpace(new LocString("powers", key).GetRawText()),
                        $"Suite 0: powers loc '{key}' ({lang}) resolved");
                }
            }

            Assert(ResourceLoader.Exists(greenPow.ResolvedBigIconPath)
                && ResourceLoader.Exists(redPow.ResolvedBigIconPath)
                && ResourceLoader.Exists(violPow.ResolvedBigIconPath),
                "Suite 0: All 3 Signalman Power big icon textures exist in PCK");
            Assert(ResourceLoader.Exists("res://images/atlases/power_atlas.sprites/things_green_signal_power.tres")
                && ResourceLoader.Exists("res://images/atlases/power_atlas.sprites/things_red_signal_power.tres")
                && ResourceLoader.Exists("res://images/atlases/power_atlas.sprites/things_signal_violation_power.tres"),
                "Suite 0: All 3 Signalman Power AtlasTexture .tres exist in PCK");

            // ParallelForestTrain OpenDeck multi-car consist background contract:
            // real multi-car parallel train on visible rails (rail_y=0.508), empty coupled car slot #2 for Signalman, zero unwanted roof turrets!
            string bgPath = "res://scenes/backgrounds/things_foghorn_signalman_encounter/things_foghorn_signalman_encounter_background.tscn";
            Assert(ResourceLoader.Exists(bgPath), "Suite 0: ParallelForest OpenDeck background scene exists");
            var bgPacked = ResourceLoader.Load<PackedScene>(bgPath);
            var bgInst = bgPacked.Instantiate<NJourneyTrainBackground>();
            Assert(bgInst.InitialPreset == NJourneyTrainBackground.TrainDamagePreset.OpenDeck,
                $"Suite 0: Background InitialPreset == OpenDeck ({bgInst.InitialPreset})");
            Assert(bgInst.InitialTheme == NJourneyTrainBackground.TrainBackdropTheme.ParallelForestTrain,
                $"Suite 0: Background InitialTheme == ParallelForestTrain ({bgInst.InitialTheme})");
            Assert(bgInst.MotionDirection > 0f,
                $"Suite 0: Background MotionDirection == +1.0 ({bgInst.MotionDirection})");
            Assert(!bgInst.SuppressParallelConsist && bgInst.SuppressArmedParallelTurrets,
                "Suite 0: Multi-car Parallel Train consist enabled with background roof turrets suppressed");
            Assert(bgInst.ParallelEmptyCarSlotIndex == 2 && bgInst.ParallelLockedCarPos > 1.0f,
                $"Suite 0: Coupled Signalman car slot #2 reserved cleanly (slot={bgInst.ParallelEmptyCarSlotIndex}, pos={bgInst.ParallelLockedCarPos})");
            Assert(bgInst.ParallelRailUvYOverride >= 0.45f && bgInst.ParallelRailUvYOverride <= 0.53f,
                $"Suite 0: Background ParallelRailUvYOverride visible through OpenDeck railing ({bgInst.ParallelRailUvYOverride})");
            bgInst.QueueFree();

            Assert(ResourceLoader.Exists("res://scenes/backgrounds/things_foghorn_signalman_encounter/layers/things_foghorn_signalman_encounter_bg_00_a.tscn")
                && !ResourceLoader.Exists("res://scenes/backgrounds/things_foghorn_signalman_encounter/layers/things_foghorn_signalman_encounter_bg_00_b.tscn")
                && !ResourceLoader.Exists("res://scenes/backgrounds/things_foghorn_signalman_encounter/layers/things_foghorn_signalman_encounter_bg_00_c.tscn"),
                "Suite 0: Dedicated single ParallelForest OpenDeck rail backdrop (zero Sea/Snow leak)");

            // Spine 4.2 live stepping of all animations + tracker bone checks
            var visPacked = ResourceLoader.Load<PackedScene>("res://scenes/creature_visuals/foghorn_signalman.tscn");
            var visNode = visPacked.Instantiate<NThingsSpineCreatureVisuals>();
            AddChild(visNode);
            await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);

            var spineBody = visNode.SpineBody;
            Assert(spineBody != null && GodotObject.IsInstanceValid(spineBody.BoundObject),
                "Suite 0: foghorn_signalman.tscn SpineBody mounted cleanly");
            var animState = spineBody!.TryGetAnimationState();
            Assert(animState != null, "Suite 0: SpineBody animation state active");

            foreach (string clip in new[]
            {
                "run_green_loop", "run_red_loop", "idle_loop",
                "flip_to_red", "flip_to_green",
                "attack_ram", "attack_whistle", "attack_horn", "violation_chirp",
                "hurt_green", "hurt_red", "die",
            })
            {
                animState!.SetAnimation(clip, clip.EndsWith("_loop", StringComparison.Ordinal), 0);
                await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
                var cur = animState.GetCurrent(0);
                Assert(cur != null && cur.GetAnimationName() == clip,
                    $"Suite 0: Spine 4.2 clip '{clip}' stepped live cleanly");
            }
            Assert(spineBody.GetGlobalBoneTransform("lantern_lens").HasValue
                && spineBody.GetGlobalBoneTransform("horn_muzzle").HasValue,
                "Suite 0: Tracker bones 'lantern_lens' and 'horn_muzzle' resolve in live Spine world space");

            visNode.QueueFree();
            await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
            Assert(mon.MinInitialHp == ThingsFoghornSignalman.BaseMinHp && mon.MaxInitialHp == ThingsFoghornSignalman.BaseMaxHp,
                $"Suite 0: Base HP range calibrated {mon.MinInitialHp}..{mon.MaxInitialHp}");
        }

        var patchHarmony = new Harmony("sts2_things.probe.foghorn_signalman");
        var getNodeMethod = typeof(Creature).GetMethod("GetCreatureNode", BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance);
        if (getNodeMethod != null)
        {
            patchHarmony.Patch(getNodeMethod, prefix: new HarmonyMethod(typeof(CaveGodProbeNode), nameof(FoghornSignalmanCreatureNode)));
        }

        try
        {
            // =================================================================
            // Suite 1: A0 1P — T1 Green Stall (insufficient dmg -> 27 dmg + 1 Weak -> flips to Red)
            // =================================================================
            {
                CombatState state = BuildFoghornSignalmanScenario(1, 0, "SIG_S1", out ThingsFoghornSignalman sig);
                await StartFoghornSignalmanCombatAsync(state, sig);
                Player p1 = state.Players[0];

                Assert(sig.Creature.MaxHp >= 228 && sig.Creature.MaxHp <= 238,
                    $"Suite 1: A0 initial HP in [228..238] ({sig.Creature.MaxHp})");
                Assert(!sig.IsRedSignal && sig.Creature.HasPower<ThingsGreenSignalPower>() && !sig.Creature.HasPower<ThingsRedSignalPower>(),
                    "Suite 1: Opens on Green Signal with ThingsGreenSignalPower");
                Assert(sig.NextMove?.Id == ThingsFoghornSignalman.StallRamMoveId,
                    $"Suite 1: T1 opens with STALL_RAM_MOVE ({sig.NextMove?.Id})");
                var greenPow = sig.Creature.GetPower<ThingsGreenSignalPower>()!;
                Assert(greenPow.Amount == 28 && greenPow.DisplayAmount == 28 && !greenPow.IsClearedThisTurn,
                    $"Suite 1: Green threshold == 28 (amt={greenPow.Amount}, disp={greenPow.DisplayAmount})");
                AssertPowerTipClean(greenPow, "Suite 1: GreenSignal smartDescription");

                // Deal only 10 dmg (< 28): remains STALL_RAM_MOVE
                await CreatureCmd.Damage(new ThrowingPlayerChoiceContext(), sig.Creature, 10m, ValueProp.Move, null, null);
                Assert(greenPow.DisplayAmount == 18 && !greenPow.IsClearedThisTurn && sig.NextMove?.Id == ThingsFoghornSignalman.StallRamMoveId,
                    $"Suite 1: 10 dmg leaves 18 remaining & keeps STALL_RAM_MOVE (disp={greenPow.DisplayAmount})");

                int hpBefore = p1.Creature.CurrentHp;
                await StepSignalmanEnemyTurnAsync(state, sig);
                Assert(hpBefore - p1.Creature.CurrentHp == 27,
                    $"Suite 1: Uncleared STALL_RAM_MOVE deals 27 dmg (dealt={hpBefore - p1.Creature.CurrentHp})");
                Assert(p1.Creature.GetPowerAmount<WeakPower>() == 1,
                    $"Suite 1: Uncleared STALL_RAM_MOVE applies 1 Weak (weak={p1.Creature.GetPowerAmount<WeakPower>()})");
                Assert(sig.IsRedSignal && sig.Creature.HasPower<ThingsRedSignalPower>() && !sig.Creature.HasPower<ThingsGreenSignalPower>(),
                    "Suite 1: Flips cleanly to Red Signal after Green move");
                Assert(sig.NextMove?.Id == ThingsFoghornSignalman.RedHornMoveId,
                    $"Suite 1: T2 rolls RED_HORN_MOVE ({sig.NextMove?.Id})");
            }

            // =================================================================
            // Suite 2: A0 1P — T1 Green Speed Check PASS -> live downgrade to CLEAR_WHISTLE_MOVE (16 dmg, 0 Weak)
            // =================================================================
            {
                CombatState state = BuildFoghornSignalmanScenario(1, 0, "SIG_S2", out ThingsFoghornSignalman sig);
                await StartFoghornSignalmanCombatAsync(state, sig);
                Player p1 = state.Players[0];

                // Deal 28 unpowered/non-attack damage (proving Orbs/Osty/all damage types count!)
                await CreatureCmd.Damage(new ThrowingPlayerChoiceContext(), sig.Creature, 28m, ValueProp.Unpowered, null, null);
                var greenPow = sig.Creature.GetPower<ThingsGreenSignalPower>()!;
                Assert(greenPow.IsClearedThisTurn && greenPow.DisplayAmount == 0,
                    $"Suite 2: 28 non-attack dmg clears Green check (cleared={greenPow.IsClearedThisTurn}, disp={greenPow.DisplayAmount})");
                AssertPowerTipClean(greenPow, "Suite 2: GreenSignal clearedDescription");
                Assert(sig.NextMove?.Id == ThingsFoghornSignalman.ClearWhistleMoveId,
                    $"Suite 2: Intent downgrades LIVE to CLEAR_WHISTLE_MOVE ({sig.NextMove?.Id})");

                int hpBefore = p1.Creature.CurrentHp;
                await StepSignalmanEnemyTurnAsync(state, sig);
                Assert(hpBefore - p1.Creature.CurrentHp == 16,
                    $"Suite 2: Downgraded CLEAR_WHISTLE_MOVE deals 16 dmg (dealt={hpBefore - p1.Creature.CurrentHp})");
                Assert(p1.Creature.GetPowerAmount<WeakPower>() == 0,
                    $"Suite 2: CLEAR_WHISTLE_MOVE applies ZERO Weak (weak={p1.Creature.GetPowerAmount<WeakPower>()})");
                Assert(sig.IsRedSignal && sig.Creature.HasPower<ThingsRedSignalPower>(),
                    "Suite 2: Still switches cleanly to Red Signal after CLEAR_WHISTLE_MOVE");
            }

            // =================================================================
            // Suite 3: A0 1P — T2 Red Discipline (Skills safe -> 0 Violations -> 16 dmg + 14 Block + +2 Str -> Green T3)
            //          + T3 Green counts Blocked damage into leftover 14 Block!
            // =================================================================
            {
                CombatState state = BuildFoghornSignalmanScenario(1, 0, "SIG_S3", out ThingsFoghornSignalman sig);
                await StartFoghornSignalmanCombatAsync(state, sig);
                Player p1 = state.Players[0];
                await StepSignalmanEnemyTurnAsync(state, sig); // T1 Green -> T2 Red

                Assert(sig.IsRedSignal && sig.CurrentRedHornDamage == 16,
                    $"Suite 3: T2 Red base damage == 16 ({sig.CurrentRedHornDamage})");

                // Play 3 Skill cards (DefendIronclad) -> ZERO Signal Violation!
                for (int i = 0; i < 3; i++)
                    await PlaySignalmanCardAsync(state, p1, state.CreateCard<DefendIronclad>(p1));

                Assert(sig.ViolationStacks == 0 && sig.CurrentRedHornDamage == 16,
                    $"Suite 3: 3 Skills trigger 0 Violations (stacks={sig.ViolationStacks}, dmg={sig.CurrentRedHornDamage})");

                // Reset player block so we measure exact damage taken cleanly
                p1.Creature.LoseBlockInternal(p1.Creature.Block);
                int hpBefore = p1.Creature.CurrentHp;
                await StepSignalmanEnemyTurnAsync(state, sig);
                Assert(hpBefore - p1.Creature.CurrentHp == 16,
                    $"Suite 3: Clean Red Horn deals 16 dmg (dealt={hpBefore - p1.Creature.CurrentHp})");
                Assert(sig.Creature.Block == 14,
                    $"Suite 3: Red Horn grants 14 Block (block={sig.Creature.Block})");
                Assert(sig.Creature.GetPowerAmount<StrengthPower>() == 2,
                    $"Suite 3: Red Horn grants +2 permanent Strength (str={sig.Creature.GetPowerAmount<StrengthPower>()})");
                Assert(!sig.IsRedSignal && sig.Creature.HasPower<ThingsGreenSignalPower>() && sig.NextMove?.Id == ThingsFoghornSignalman.StallRamMoveId,
                    "Suite 3: T3 flips back to Green Signal & STALL_RAM_MOVE");

                // T3 Green: Hit 14 into leftover 14 Block + 14 into HP = 28 TOTAL -> MUST clear Green speed check!
                await CreatureCmd.Damage(new ThrowingPlayerChoiceContext(), sig.Creature, 28m, ValueProp.Move, null, null);
                Assert(sig.Creature.Block == 0 && sig.NextMove?.Id == ThingsFoghornSignalman.ClearWhistleMoveId,
                    $"Suite 3: Blocked + unblocked damage (14 blk + 14 hp = 28) clears Green check live ({sig.NextMove?.Id})");
            }

            // =================================================================
            // Suite 4: A0 1P — T2 Red Attack Violations (1..5 Attacks -> live 20/24/28/32/32 cap -> clears after move)
            // =================================================================
            {
                CombatState state = BuildFoghornSignalmanScenario(1, 0, "SIG_S4", out ThingsFoghornSignalman sig);
                await StartFoghornSignalmanCombatAsync(state, sig);
                Player p1 = state.Players[0];
                await StepSignalmanEnemyTurnAsync(state, sig); // T1 -> T2 Red

                int[] expected = [20, 24, 28, 32, 32];
                for (int i = 0; i < 5; i++)
                {
                    CardModel strike = state.CreateCard<StrikeIronclad>(p1);
                    await PlaySignalmanCardAsync(state, p1, strike, sig.Creature);
                    int expStacks = Math.Min(4, i + 1);
                    Assert(sig.ViolationStacks == expStacks && sig.CurrentRedHornDamage == expected[i],
                        $"Suite 4: Attack #{i + 1} -> stacks={sig.ViolationStacks} (exp {expStacks}), live dmg={sig.CurrentRedHornDamage} (exp {expected[i]})");

                    // Regression: Echo Form / Double Tap replay (PlayIndex > 0) must NOT double-count Red Signal violations!
                    if (i == 0)
                    {
                        var replay = new CardPlay
                        {
                            Card = strike,
                            Player = p1,
                            Target = sig.Creature,
                            ResultPile = PileType.Discard,
                            Resources = new ResourceInfo { EnergySpent = 0, EnergyValue = 0, StarsSpent = 0, StarValue = 0 },
                            IsAutoPlay = false,
                            PlayIndex = 1,
                            PlayCount = 2,
                        };
                        await Hook.AfterCardPlayed(state, Choice, replay);
                        Assert(sig.ViolationStacks == 1 && sig.CurrentRedHornDamage == 20,
                            $"Suite 4: Attack replay (PlayIndex=1) must NOT double-count Violation (stacks={sig.ViolationStacks}, dmg={sig.CurrentRedHornDamage})");
                    }
                }

                // Verify live SingleAttackIntent reflects 32!
                AssertPowerTipClean(sig.Creature.GetPower<ThingsRedSignalPower>()!, "Suite 4: RedSignal 1P smartDescription");
                AssertPowerTipClean(sig.Creature.GetPower<ThingsSignalViolationPower>()!, "Suite 4: SignalViolation smartDescription");
                var atkIntent = sig.NextMove!.Intents.OfType<SingleAttackIntent>().First();
                Assert(atkIntent.GetTotalDamage([p1.Creature], sig.Creature) == 32,
                    $"Suite 4: Live SingleAttackIntent reports 32 dmg (got {atkIntent.GetTotalDamage([p1.Creature], sig.Creature)})");

                p1.Creature.LoseBlockInternal(p1.Creature.Block);
                int hpBefore = p1.Creature.CurrentHp;
                await StepSignalmanEnemyTurnAsync(state, sig);
                Assert(hpBefore - p1.Creature.CurrentHp == 32,
                    $"Suite 4: 4-stack Violation RED_HORN_MOVE deals 32 dmg (dealt={hpBefore - p1.Creature.CurrentHp})");
                Assert(sig.ViolationStacks == 0 && !sig.Creature.HasPower<ThingsSignalViolationPower>(),
                    "Suite 4: Violation stacks cleared cleanly after Red Horn resolves");
                Assert(!sig.IsRedSignal && sig.Creature.HasPower<ThingsGreenSignalPower>(),
                    "Suite 4: Returned cleanly to Green Signal on T3");
            }

            // =================================================================
            // Suite 5: Ascension A8/A9 Scaling (HP 248..258, Green 32, Ram 32, Whistle 19, Red 19+5*4=39, Blk 17, +2 Str)
            // =================================================================
            {
                CombatState state = BuildFoghornSignalmanScenario(1, 9, "SIG_S5", out ThingsFoghornSignalman sig);
                await StartFoghornSignalmanCombatAsync(state, sig);
                Player p1 = state.Players[0];

                Assert(sig.Creature.MaxHp >= 248 && sig.Creature.MaxHp <= 258,
                    $"Suite 5: A9 HP in [248..258] ({sig.Creature.MaxHp})");
                Assert(sig.GreenThreshold == 32 && sig.StallRamDamage == 32 && sig.ClearWhistleDamage == 19,
                    $"Suite 5: A9 Green values (thr={sig.GreenThreshold}, ram={sig.StallRamDamage}, whistle={sig.ClearWhistleDamage})");
                Assert(sig.RedHornBaseDamage == 19 && sig.RedHornBlock == 17 && sig.ViolationBonusPerStack == 5,
                    $"Suite 5: A9 Red values (base={sig.RedHornBaseDamage}, blk={sig.RedHornBlock}, bonus={sig.ViolationBonusPerStack})");

                // 31 dmg does NOT clear A9 Green (32 required), 1 more dmg DOES!
                await CreatureCmd.Damage(new ThrowingPlayerChoiceContext(), sig.Creature, 31m, ValueProp.Move, null, null);
                Assert(sig.NextMove?.Id == ThingsFoghornSignalman.StallRamMoveId,
                    "Suite 5: A9 31 dmg does not yet clear Green (32 required)");
                await CreatureCmd.Damage(new ThrowingPlayerChoiceContext(), sig.Creature, 1m, ValueProp.Move, null, null);
                Assert(sig.NextMove?.Id == ThingsFoghornSignalman.ClearWhistleMoveId,
                    "Suite 5: A9 32nd dmg clears Green -> CLEAR_WHISTLE_MOVE");

                int hpBefore = p1.Creature.CurrentHp;
                await StepSignalmanEnemyTurnAsync(state, sig);
                Assert(hpBefore - p1.Creature.CurrentHp == 19,
                    $"Suite 5: A9 CLEAR_WHISTLE_MOVE deals 19 dmg (dealt={hpBefore - p1.Creature.CurrentHp})");

                // T2 A9 Red: 4 Attacks -> 19 + 4*5 = 39 dmg + 17 Block + +2 Str
                for (int i = 0; i < 4; i++)
                    await PlaySignalmanCardAsync(state, p1, state.CreateCard<StrikeIronclad>(p1), sig.Creature);
                Assert(sig.ViolationStacks == 4 && sig.CurrentRedHornDamage == 39,
                    $"Suite 5: A9 4 Attacks -> 39 dmg ({sig.CurrentRedHornDamage})");

                p1.Creature.LoseBlockInternal(p1.Creature.Block);
                hpBefore = p1.Creature.CurrentHp;
                await StepSignalmanEnemyTurnAsync(state, sig);
                Assert(hpBefore - p1.Creature.CurrentHp == 39 && sig.Creature.Block == 17 && sig.Creature.GetPowerAmount<StrengthPower>() == 2,
                    $"Suite 5: A9 4-stack Red Horn deals 39 dmg, gains 17 Block & +2 Str (dealt={hpBefore - p1.Creature.CurrentHp}, blk={sig.Creature.Block}, str={sig.Creature.GetPowerAmount<StrengthPower>()})");
            }

            // =================================================================
            // Suite 6: Multiplayer 2P & 4P Scaling (Green threshold + Red AttacksPerViolation + All-player Weak)
            // =================================================================
            {
                Assert(ThingsFoghornSignalman.ComputeAttacksPerViolation(1) == 1
                    && ThingsFoghornSignalman.ComputeAttacksPerViolation(2) == 2
                    && ThingsFoghornSignalman.ComputeAttacksPerViolation(3) == 2
                    && ThingsFoghornSignalman.ComputeAttacksPerViolation(4) == 3,
                    "Suite 6: MP AttacksPerViolation curve == 1P:1, 2P:2, 3P:2, 4P:3");

                // 4P A0 test
                CombatState state = BuildFoghornSignalmanScenario(4, 0, "SIG_S6", out ThingsFoghornSignalman sig);
                await StartFoghornSignalmanCombatAsync(state, sig);
                var greenPow = sig.Creature.GetPower<ThingsGreenSignalPower>()!;
                Assert(greenPow.Amount > ThingsFoghornSignalman.BaseGreenThreshold,
                    $"Suite 6: 4P Green threshold scales above solo 28 (amt={greenPow.Amount})");

                // Stall T1 -> ALL 4 living players get 1 Weak!
                await StepSignalmanEnemyTurnAsync(state, sig);
                Assert(state.Players.All(p => p.Creature.GetPowerAmount<WeakPower>() == 1),
                    "Suite 6: 4P STALL_RAM_MOVE applies 1 Weak to all 4 living players");

                // T2 4P Red: 3 Attacks needed per 1 Violation stack!
                await PlaySignalmanCardAsync(state, state.Players[0], state.CreateCard<StrikeIronclad>(state.Players[0]), sig.Creature);
                await PlaySignalmanCardAsync(state, state.Players[1], state.CreateCard<StrikeIronclad>(state.Players[1]), sig.Creature);
                Assert(sig.ViolationStacks == 0,
                    $"Suite 6: 4P 2 Attacks -> still 0 Violation stacks (stacks={sig.ViolationStacks})");
                await PlaySignalmanCardAsync(state, state.Players[2], state.CreateCard<StrikeIronclad>(state.Players[2]), sig.Creature);
                Assert(sig.ViolationStacks == 1 && sig.CurrentRedHornDamage == 20,
                    $"Suite 6: 4P 3rd Attack -> 1 Violation stack & live 20 dmg (stacks={sig.ViolationStacks}, dmg={sig.CurrentRedHornDamage})");
                AssertPowerTipClean(sig.Creature.GetPower<ThingsRedSignalPower>()!, "Suite 6: RedSignal 4P multiplayerDescription");
            }

            // =================================================================
            // Suite 7: Poison tick at enemy turn start (AfterSideTurnStart) completes Green speed check before TakeTurn()!
            // =================================================================
            {
                CombatState state = BuildFoghornSignalmanScenario(1, 0, "SIG_S7", out ThingsFoghornSignalman sig);
                await StartFoghornSignalmanCombatAsync(state, sig);
                Player p1 = state.Players[0];

                // Deal 14 direct dmg during Player turn (< 28) + apply 14 Poison (ticks during AfterSideTurnStart(Enemy) before TakeTurn)
                await CreatureCmd.Damage(new ThrowingPlayerChoiceContext(), sig.Creature, 14m, ValueProp.Move, null, null);
                await PowerCmd.Apply<PoisonPower>(new ThrowingPlayerChoiceContext(), sig.Creature, 14m, p1.Creature, null);
                Assert(sig.NextMove?.Id == ThingsFoghornSignalman.StallRamMoveId,
                    "Suite 7: Before enemy turn, 14 direct dmg keeps STALL_RAM_MOVE");

                int hpBefore = p1.Creature.CurrentHp;
                await StepSignalmanEnemyTurnAsync(state, sig);
                Assert(hpBefore - p1.Creature.CurrentHp == 16 && p1.Creature.GetPowerAmount<WeakPower>() == 0,
                    $"Suite 7: 14 direct + 14 Poison tick at enemy turn start downgrades to CLEAR_WHISTLE_MOVE (dealt={hpBefore - p1.Creature.CurrentHp}, weak={p1.Creature.GetPowerAmount<WeakPower>()})");
                Assert(sig.IsRedSignal && sig.Creature.HasPower<ThingsRedSignalPower>(),
                    "Suite 7: Still switches cleanly to Red Signal after Poison-cleared Green move");
            }
        }
        finally
        {
            patchHarmony.UnpatchAll("sts2_things.probe.foghorn_signalman");
        }

        GD.Print($"ThingsFoghornSignalman action regression: PASS ({checks.Count} checks)");
    }
}
