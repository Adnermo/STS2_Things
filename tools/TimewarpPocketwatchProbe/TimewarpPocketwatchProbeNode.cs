// Standalone behavior, 24-hour celestial glide, live clock badge Harmony patch,
// clock-hand sync, localization, and 3-turn moveset regression probe for
// 时间扭曲之怀表 (ThingsTimewarpPocketwatch).
using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Runtime.Loader;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;
using Godot;
using HarmonyLib;
using MegaCrit.Sts2.addons.mega_text;
using MegaCrit.Sts2.Core.Combat;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Context;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.Entities.Creatures;
using MegaCrit.Sts2.Core.Entities.Players;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.Helpers;
using MegaCrit.Sts2.Core.Hooks;
using MegaCrit.Sts2.Core.Localization;
using MegaCrit.Sts2.Core.Modding;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Models.Cards;
using MegaCrit.Sts2.Core.Models.Characters;
using MegaCrit.Sts2.Core.Models.Powers;
using MegaCrit.Sts2.Core.MonsterMoves.Intents;
using MegaCrit.Sts2.Core.Nodes.Combat;
using MegaCrit.Sts2.Core.Rooms;
using MegaCrit.Sts2.Core.Runs;
using MegaCrit.Sts2.Core.Saves;
using MegaCrit.Sts2.Core.TestSupport;
using MegaCrit.Sts2.Core.Unlocks;
using MegaCrit.Sts2.Core.ValueProps;
using STS2_Things.Encounters;
using STS2_Things.Monsters;
using STS2_Things.Powers;
using STS2_Things.Visuals;

public partial class TimewarpPocketwatchProbeNode : Node
{
    private static readonly Assembly ImplementationAssembly = typeof(STS2_ThingsInit).Assembly;
    private static readonly PlayerChoiceContext Choice = new ThrowingPlayerChoiceContext();

    public override void _Ready() => _ = RunAsync();

    private async Task RunAsync()
    {
        try
        {
            TestMode.TurnOnInternal();
            string root = Path.GetFullPath(Path.Combine(ProjectSettings.GlobalizePath("res://"), "../.."));
            string gamePck = System.Environment.GetEnvironmentVariable("THINGS_PROBE_GAME_PCK")
                ?? "D:/Steam/steamapps/common/Slay the Spire 2/SlayTheSpire2.pck";
            if (File.Exists(gamePck))
            {
                ProjectSettings.LoadResourcePack(gamePck);
            }

            string? modPck = System.Environment.GetEnvironmentVariable("THINGS_PROBE_PCK");
            if (!string.IsNullOrWhiteSpace(modPck) && File.Exists(modPck))
            {
                ProjectSettings.LoadResourcePack(modPck);
            }

            EnsureVisualScriptPathsResolvable(root);

            try
            {
                SaveManager.Instance.InitSettingsDataForTest();
                SaveManager.Instance.InitPrefsDataForTest();
                SaveManager.Instance.SettingsSave.Language = "eng";
                LocManager.Initialize();
            }
            catch (Exception ex)
            {
                GD.PrintErr($"LocManager.Initialize warning: {ex.Message}");
            }

            STS2_Things.Platform.Sts2VersionSeam.InitializeBeforeModelDatabase();
            InitializeModelDb();
            EnsureScriptsLookedUp();

            VerifyMetadataAndLocalization(root);
            VerifyCelestialGlideAndClockSync();
            await VerifyCustomPowerBadgeHarmonyPatchAsync();
            await VerifyFullClockAndMovesetAsync(ascension: 0, playerCount: 1);
            await VerifyFullClockAndMovesetAsync(ascension: 9, playerCount: 1);
            await VerifyMidnightDebuffAttenuationAsync();
            await VerifyMultiplayerMidnightAndMovesetAsync();
            await VerifyLethalCard24DoesNotTriggerMidnightAsync();

            GD.Print("ThingsTimewarpPocketwatch regression: PASS");
            GetTree().Quit(0);
        }
        catch (Exception ex)
        {
            GD.PrintErr($"ThingsTimewarpPocketwatch regression: FAIL\n{ex}");
            GetTree().Quit(1);
        }
    }

    private static void VerifyMetadataAndLocalization(string root)
    {
        var encounter = ModelDb.Encounter<ThingsTimewarpPocketwatchEncounter>();
        Assert(encounter.RoomType == RoomType.Monster && !encounter.IsWeak && !encounter.HasScene,
            $"Encounter metadata mismatch: RoomType={encounter.RoomType}, IsWeak={encounter.IsWeak}, HasScene={encounter.HasScene}");
        Assert(encounter.AllPossibleMonsters.Any(static m => m is ThingsTimewarpPocketwatch),
            "Encounter AllPossibleMonsters missing ThingsTimewarpPocketwatch.");

        var monster = ModelDb.Monster<ThingsTimewarpPocketwatch>();
        var clockPower = ModelDb.Power<ThingsTimewarpClockPower>();
        Assert(monster != null && clockPower != null, "ModelDb missing Timewarp Pocketwatch monster or clock power.");

        // Verify all key 24h -> celestial phase mappings.
        AssertNear(ThingsTimewarpClockPower.HourToCelestialPhase(0), 0.75f, 1e-5f, "00:00 -> 0.75 (Midnight Moon)");
        AssertNear(ThingsTimewarpClockPower.HourToCelestialPhase(6), 0.00f, 1e-5f, "06:00 -> 0.00 (Dawn)");
        AssertNear(ThingsTimewarpClockPower.HourToCelestialPhase(12), 0.25f, 1e-5f, "12:00 -> 0.25 (High Noon)");
        AssertNear(ThingsTimewarpClockPower.HourToCelestialPhase(18), 0.50f, 1e-5f, "18:00 -> 0.50 (Dusk)");
        AssertNear(ThingsTimewarpClockPower.HourToCelestialPhase(23), 17f / 24f, 1e-5f, "23:00 -> 17/24");

        // Verify both zhs & eng localization JSON files contain all required non-empty keys.
        var requiredByTable = new Dictionary<string, string[]>
        {
            ["monsters"] =
            [
                "THINGS_TIMEWARP_POCKETWATCH.name",
                "THINGS_TIMEWARP_POCKETWATCH.moves.REVERBERATE.title",
                "THINGS_TIMEWARP_POCKETWATCH.moves.TIME_RIPPLE.title",
                "THINGS_TIMEWARP_POCKETWATCH.moves.PENDULUM_SLAM.title",
            ],
            ["powers"] =
            [
                "THINGS_TIMEWARP_CLOCK_POWER.title",
                "THINGS_TIMEWARP_CLOCK_POWER.description",
                "THINGS_TIMEWARP_CLOCK_POWER.smartDescription",
            ],
            ["encounters"] =
            [
                "THINGS_TIMEWARP_POCKETWATCH_ENCOUNTER.title",
                "THINGS_TIMEWARP_POCKETWATCH_ENCOUNTER.loss",
            ],
        };

        foreach (string lang in new[] { "zhs", "eng" })
        {
            foreach (var (table, keys) in requiredByTable)
            {
                string jsonPath = Path.Combine(root, "STS2_Things", "localization", lang, $"{table}.json");
                Assert(File.Exists(jsonPath), $"Missing localization file: {jsonPath}");
                using JsonDocument doc = JsonDocument.Parse(File.ReadAllText(jsonPath));
                foreach (string key in keys)
                {
                    Assert(doc.RootElement.TryGetProperty(key, out JsonElement val),
                        $"Missing localization key '{key}' in {lang}/{table}.json");
                    string? text = val.GetString();
                    Assert(!string.IsNullOrWhiteSpace(text),
                        $"Empty localization value for '{key}' in {lang}/{table}.json");
                }

                if (table == "powers")
                {
                    string smart = doc.RootElement.GetProperty("THINGS_TIMEWARP_CLOCK_POWER.smartDescription").GetString()!;
                    foreach (string placeholder in new[] { "{ClockTime}", "{DayCount}", "{HoursRemaining}", "{StrengthGain}", "{BlockGain}", "{StatusCount}" })
                    {
                        Assert(smart.Contains(placeholder, StringComparison.Ordinal),
                            $"{lang}/powers.json smartDescription missing placeholder {placeholder}");
                    }
                }
            }
        }

        GD.Print("  [PASS] Metadata, 24h phase mapping, and zhs/eng localization checks");
    }

    private void VerifyCelestialGlideAndClockSync()
    {
        var bg = new NJourneyCorridorBackground
        {
            RandomizeMoodOnReady = false,
            AutoCycleMoods = false,
            EnableCelestialCycle = true,
            EnableActorLightIntegration = false,
        };
        AddChild(bg);

        // 1. Instant snap locks target and freezes during _Process without drifting freely.
        bg.SetCelestialPhaseSmooth(0.75f, durationSeconds: 0f, forceForward: true);
        Assert(bg.CelestialTargetLocked, "SetCelestialPhaseSmooth must engage CelestialTargetLocked.");
        AssertNear(bg.CelestialPhase, 0.75f, 1e-4f, "Instant snap to 00:00 (0.75)");
        bg._Process(5.0);
        AssertNear(bg.CelestialPhase, 0.75f, 1e-4f, "Locked celestial phase must stay frozen during _Process");

        // 2. Forward smooth glide from 23:00 (17/24) -> 00:00 (18/24 = 0.75).
        float phase23 = ThingsTimewarpClockPower.HourToCelestialPhase(23);
        bg.SetCelestialPhaseSmooth(phase23, durationSeconds: 0f, forceForward: true);
        bg.SetCelestialPhaseSmooth(0.75f, durationSeconds: 0.55f, forceForward: true);
        bg._Process(0.275);
        Assert(bg.CelestialPhase > phase23 && bg.CelestialPhase < 0.75f,
            $"23:00 -> 00:00 midpoint should glide forward in ({phase23:F4}, 0.7500), got {bg.CelestialPhase:F4}");
        bg._Process(0.35);
        AssertNear(bg.CelestialPhase, 0.75f, 1e-4f, "23:00 -> 00:00 glide completion");

        // 3. Forward wrap-around glide from 05:00 (23/24 = 0.9583) -> 06:00 (0.0000) MUST NOT rewind backwards!
        float phase05 = ThingsTimewarpClockPower.HourToCelestialPhase(5);
        bg.SetCelestialPhaseSmooth(phase05, durationSeconds: 0f, forceForward: true);
        bg.SetCelestialPhaseSmooth(0.0f, durationSeconds: 0.50f, forceForward: true);
        bg._Process(0.25);
        Assert(bg.CelestialPhase > phase05 && bg.CelestialPhase < 1.0f,
            $"05:00 -> 06:00 wrap-around must advance forward past {phase05:F4} (NOT rewind!), got {bg.CelestialPhase:F4}");
        bg._Process(0.30);
        AssertNear(bg.CelestialPhase, 0.0f, 1e-4f, "05:00 -> 06:00 wrap-around completion");

        // 4. Backward compatibility: legacy setters clear CelestialTargetLocked cleanly.
        bg.SetCelestialPhase(0.25f);
        Assert(!bg.CelestialTargetLocked, "SetCelestialPhase must clear CelestialTargetLocked.");
        bg.SetCelestialPhaseSmooth(0.75f, 0f);
        bg.SetCelestialCycle(true, 28f);
        Assert(!bg.CelestialTargetLocked, "SetCelestialCycle must clear CelestialTargetLocked.");
        bg.SetCelestialPhaseSmooth(0.75f, 0f);
        bg.SetMood(JourneySkyMood.Daylight, instant: true);
        Assert(!bg.CelestialTargetLocked, "SetMood must clear CelestialTargetLocked.");
        bg.SetCelestialPhaseSmooth(0.75f, 0f);
        bg.SetMoodWeights(new Vector3(1f, 0f, 0f), JourneySkyMood.Daylight, instant: true);
        Assert(!bg.CelestialTargetLocked, "SetMoodWeights must clear CelestialTargetLocked.");
        bg.SetCelestialPhaseSmooth(0.75f, 0f);
        bg.SetSolarEclipse(false, 0f, instant: true);
        Assert(!bg.CelestialTargetLocked, "SetSolarEclipse must clear CelestialTargetLocked.");

        bg.QueueFree();

        // 5. NTimewarpPocketwatchClockSync math, spring ratchet-detent & 2Hz escapement second hand.
        var sync = new NTimewarpPocketwatchClockSync();
        AddChild(sync);
        AssertNear(sync.DisplayedHours, 0f, 1e-4f, "Initial DisplayedHours == 0");
        AssertNear(sync.HourHandRotationDegrees, 0f, 1e-4f, "Initial HourHand == 0 deg");
        AssertNear(sync.MinuteHandRotationDegrees, 0f, 1e-4f, "Initial MinuteHand == 0 deg");
        AssertNear(sync.SecondHandRotationDegrees, 0f, 1e-4f, "Initial SecondHand == 0 deg");
        AssertNear(sync.DetentOffsetDegrees, 0f, 1e-4f, "Initial DetentOffset == 0 deg");
        Assert(!sync.IsStopped, "Initial IsStopped == false");

        sync.SetHourImmediate(3.25f);
        AssertNear(sync.HourHandRotationDegrees, -97.5f, 1e-3f, "3.25h -> HourHand == -97.5 deg");
        AssertNear(sync.MinuteHandRotationDegrees, -90.0f, 1e-3f, "3.25h -> MinuteHand == -90 deg");
        AssertNear(sync.DetentOffsetDegrees, 0f, 1e-4f, "SetHourImmediate clears DetentOffset");

        sync.SetTargetHours(6.0f);
        sync._Process(0.1);
        Assert(sync.DisplayedHours > 3.25f && sync.DisplayedHours < 6.0f,
            $"ClockSync spring should ease between 3.25 and 6.0, got {sync.DisplayedHours:F3}");
        for (int i = 0; i < 20; i++)
            sync._Process(0.1);
        AssertNear(sync.DisplayedHours, 6.0f, 1e-3f, "ClockSync converged to 6.0h");
        AssertNear(sync.HourHandRotationDegrees, -180.0f, 1e-2f, "6.0h -> HourHand == -180 deg");
        AssertNear(sync.DetentOffsetDegrees, 0f, 1e-4f, "Settled DetentOffset returns to 0 deg");

        // 2Hz escapement second hand (-3 deg CW every 0.50s, +12% ~65ms overshoot, 60s revolution) & stop freeze.
        sync.SetEscapementTime(0f);
        AssertNear(sync.SecondHandRotationDegrees, 0f, 1e-4f, "t=0.00s -> SecondHand == 0 deg");
        sync.SetEscapementTime(0.49f);
        AssertNear(sync.SecondHandRotationDegrees, 0f, 1e-4f, "t=0.49s -> SecondHand still 0 deg before beat");
        sync.SetEscapementTime(0.50f);
        AssertNear(sync.SecondHandRotationDegrees, -3.0f, 1e-2f, "t=0.50s -> SecondHand == -3 deg");
        sync.SetEscapementTime(0.523f);
        Assert(sync.SecondHandRotationDegrees < -3.15f && sync.SecondHandRotationDegrees >= -3.45f,
            $"t=0.523s -> SecondHand should show crisp +12% CW overshoot in [-3.45, -3.15), got {sync.SecondHandRotationDegrees:F3}");
        sync.SetEscapementTime(0.60f);
        AssertNear(sync.SecondHandRotationDegrees, -3.0f, 1e-2f, "t=0.60s -> SecondHand settled at -3 deg");
        sync.SetEscapementTime(1.00f);
        AssertNear(sync.SecondHandRotationDegrees, -6.0f, 1e-2f, "t=1.00s -> SecondHand == -6 deg");
        sync.SetEscapementTime(60.00f);
        AssertNear(sync.SecondHandRotationDegrees, 0f, 1e-2f, "t=60.00s -> SecondHand wraps to 0 deg");

        sync.SetEscapementTime(0f);
        sync._Process(0.50);
        AssertNear(sync.SecondHandRotationDegrees, -3.0f, 1e-2f, "_Process(0.50) advances SecondHand to -3 deg");
        sync._Process(0.50);
        AssertNear(sync.SecondHandRotationDegrees, -6.0f, 1e-2f, "_Process(1.00) advances SecondHand to -6 deg");

        sync.SetStopped(true);
        Assert(sync.IsStopped, "SetStopped(true) engages IsStopped");
        float frozenSecondAngle = sync.SecondHandRotationDegrees;
        float frozenEscapementTime = sync.EscapementElapsedSeconds;
        sync._Process(1.50);
        AssertNear(sync.EscapementElapsedSeconds, frozenEscapementTime, 1e-5f, "Stopped clock freezes EscapementElapsedSeconds");
        AssertNear(sync.SecondHandRotationDegrees, frozenSecondAngle, 1e-5f, "Stopped clock freezes SecondHandRotationDegrees");

        sync.SetStopped(false);
        Assert(!sync.IsStopped, "SetStopped(false) clears IsStopped");
        sync._Process(0.50);
        AssertNear(sync.SecondHandRotationDegrees, -9.0f, 1e-2f, "Resumed clock advances SecondHand to -9 deg");
        sync.QueueFree();

        GD.Print("  [PASS] NJourneyCorridorBackground.SetCelestialPhaseSmooth & NTimewarpPocketwatchClockSync");
    }

    private async Task VerifyCustomPowerBadgeHarmonyPatchAsync()
    {
        Type? patchType = ImplementationAssembly.GetType("STS2_Things.Hooks.ThingsCustomPowerBadgePatch");
        Assert(patchType != null, "Missing STS2_Things.Hooks.ThingsCustomPowerBadgePatch in STS2_Things.dll");

        MethodInfo? refreshMethod = AccessTools.Method(typeof(NPower), "RefreshAmount");
        Assert(refreshMethod != null, "NPower.RefreshAmount method not found.");

        var harmony = new Harmony("ThingsTimewarpPocketwatch.BadgePatchTest");
        try
        {
            harmony.CreateClassProcessor(patchType!).Patch();
            Patches? patchInfo = Harmony.GetPatchInfo(refreshMethod);
            Assert(patchInfo != null && patchInfo.Postfixes.Any(p => p.owner == harmony.Id),
                "ThingsCustomPowerBadgePatch failed to attach postfix to NPower.RefreshAmount.");

            // Exercise the REAL vanilla power.tscn NPower node + DisplayAmountChanged signal + patched RefreshAmount!
            var (state, pocketwatch) = CreateScenario(1, ascension: 0, seed: "timewarp-badge-test");
            try
            {
                await pocketwatch.AfterAddedToRoom();
                var clock = pocketwatch.Creature.GetPower<ThingsTimewarpClockPower>()!;
                var nPower = GD.Load<PackedScene>("res://scenes/combat/power.tscn").Instantiate<NPower>();
                nPower.Model = clock;
                AddChild(nPower);

                var amountLabel = (MegaLabel)typeof(NPower)
                    .GetField("_amountLabel", BindingFlags.Instance | BindingFlags.NonPublic)!
                    .GetValue(nPower)!;

                Assert(amountLabel.Text == "00:00", $"Patched NPower label expected '00:00', got '{amountLabel.Text}'");

                // Advance to 18:00 (gold) and 21:00 (red): InvokeDisplayAmountChanged() automatically triggers NPower.RefreshAmount!
                Player p0 = state.Players[0];
                for (int h = 1; h <= 18; h++)
                    await PlayCardFromHandAsync<DefendIronclad>(state, p0, null);
                Assert(amountLabel.Text == "18:00", $"Patched NPower label at 18:00 expected '18:00', got '{amountLabel.Text}'");
                Assert(amountLabel.GetThemeColor(ThemeConstants.Label.FontColor) == StsColors.gold,
                    $"Patched NPower font color at 18:00 expected gold, got {amountLabel.GetThemeColor(ThemeConstants.Label.FontColor)}");

                for (int h = 19; h <= 21; h++)
                    await PlayCardFromHandAsync<DefendIronclad>(state, p0, null);
                Assert(amountLabel.Text == "21:00", $"Patched NPower label at 21:00 expected '21:00', got '{amountLabel.Text}'");
                Assert(amountLabel.GetThemeColor(ThemeConstants.Label.FontColor) == StsColors.red,
                    $"Patched NPower font color at 21:00 expected red, got {amountLabel.GetThemeColor(ThemeConstants.Label.FontColor)}");

                nPower.QueueFree();
            }
            finally
            {
                DeactivateSyntheticCombat();
            }
        }
        finally
        {
            harmony.UnpatchAll(harmony.Id);
        }

        GD.Print("  [PASS] NPower.RefreshAmount Harmony patch & live 00:00/18:00/21:00 clock badge");
    }

    private static async Task VerifyFullClockAndMovesetAsync(int ascension, int playerCount)
    {
        bool deadly = ascension >= 4;
        bool tough = ascension >= 7;
        int expectedHp = tough ? 252 : 232;
        int expectedStr = deadly ? 5 : 4;
        int expectedMidnightBlock = tough ? 34 : 26;
        int expectedReverbDmg = deadly ? 7 : 6;
        int expectedRippleBlock = tough ? 21 : 17;
        int expectedSlamDmg = deadly ? 26 : 22;

        var (state, pocketwatch) = CreateScenario(playerCount, ascension, seed: $"timewarp-a{ascension}-{playerCount}p");
        try
        {
            Assert(pocketwatch.Creature.MaxHp == expectedHp,
                $"A{ascension} initial MaxHp mismatch: got {pocketwatch.Creature.MaxHp}, expected {expectedHp}");

            await pocketwatch.AfterAddedToRoom();
            await pocketwatch.BeforeCombatStart();

            var clock = pocketwatch.Creature.GetPower<ThingsTimewarpClockPower>();
            Assert(clock != null, $"A{ascension}: ThingsTimewarpClockPower missing after room init.");
            Assert(clock!.CurrentHour == 0 && clock.CustomBadgeText == "00:00" && clock.DayCount == 1 &&
                   clock.DaysCompleted == 0 && clock.TotalHoursAdvanced == 0 && clock.HoursRemaining == 24,
                $"A{ascension}: initial clock state mismatch ({clock.CustomBadgeText}, Day={clock.DayCount})");
            Assert(clock.AmountLabelColor == StsColors.cream,
                $"A{ascension}: initial badge color at 00:00 expected cream, got {clock.AmountLabelColor}");
            Assert(pocketwatch.NextMove.Id == ThingsTimewarpPocketwatch.ReverberateMoveId,
                $"A{ascension}: Turn 1 move must be REVERBERATE_MOVE, got {pocketwatch.NextMove.Id}");

            Player p0 = state.Players[0];

            // --- Cards 1..23: advance 01:00..23:00 with ZERO premature Midnight Strike ---
            for (int h = 1; h <= 23; h++)
            {
                await PlayCardFromHandAsync<DefendIronclad>(state, p0, null);
                Assert(clock.CurrentHour == h && clock.CustomBadgeText == $"{h:D2}:00" &&
                       clock.TotalHoursAdvanced == h && clock.DaysCompleted == 0 && clock.DayCount == 1 &&
                       clock.HoursRemaining == 24 - h,
                    $"A{ascension} card {h}: clock state mismatch (hour={clock.CurrentHour}, badge={clock.CustomBadgeText})");

                Color expectedColor = h >= 21 ? StsColors.red : (h >= 18 ? StsColors.gold : StsColors.cream);
                Assert(clock.AmountLabelColor == expectedColor,
                    $"A{ascension} card {h} ({clock.CustomBadgeText}): expected color {expectedColor}, got {clock.AmountLabelColor}");
                Assert(pocketwatch.Creature.GetPowerAmount<StrengthPower>() == 0 &&
                       pocketwatch.Creature.Block == 0 &&
                       CountCardsInDiscard<Dazed>(p0) == 0,
                    $"A{ascension} card {h}: Midnight Strike triggered prematurely!");
            }

            // --- Pre-apply Weak(2), Vulnerable(1), Poison(5), NEGATIVE Strength(-4), Doom(25), and Single-stack Confused(1) BEFORE Card 24 ---
            await PowerCmd.Apply<WeakPower>(Choice, pocketwatch.Creature, 2m, p0.Creature, null, silent: true);
            await PowerCmd.Apply<VulnerablePower>(Choice, pocketwatch.Creature, 1m, p0.Creature, null, silent: true);
            await PowerCmd.Apply<PoisonPower>(Choice, pocketwatch.Creature, 5m, p0.Creature, null, silent: true);
            await PowerCmd.Apply<StrengthPower>(Choice, pocketwatch.Creature, -4m, p0.Creature, null, silent: true);
            await PowerCmd.Apply<DoomPower>(Choice, pocketwatch.Creature, 25m, p0.Creature, null, silent: true);
            await PowerCmd.Apply<ConfusedPower>(Choice, pocketwatch.Creature, 1m, p0.Creature, null, silent: true);
            Assert(pocketwatch.Creature.GetPowerAmount<WeakPower>() == 2 &&
                   pocketwatch.Creature.GetPowerAmount<VulnerablePower>() == 1 &&
                   pocketwatch.Creature.GetPowerAmount<PoisonPower>() == 5 &&
                   pocketwatch.Creature.GetPowerAmount<StrengthPower>() == -4 &&
                   pocketwatch.Creature.GetPowerAmount<DoomPower>() == 25 &&
                   pocketwatch.Creature.HasPower<ConfusedPower>(),
                $"A{ascension}: failed to set pre-Midnight debuffs");

            // --- Card 24: MIDNIGHT STRIKE (23:00 -> 00:00) ---
            state.CurrentSide = CombatSide.Player;
            await PlayCardFromHandAsync<DefendIronclad>(state, p0, null);

            Assert(clock.CurrentHour == 0 && clock.CustomBadgeText == "00:00" &&
                   clock.DaysCompleted == 1 && clock.DayCount == 2 && clock.TotalHoursAdvanced == 24,
                $"A{ascension} card 24: Midnight wrap failed (hour={clock.CurrentHour}, days={clock.DaysCompleted})");
            Assert(state.CurrentSide == CombatSide.Player,
                $"A{ascension} card 24: Midnight Strike MUST NOT force-end the player's turn!");

            // Attenuation check: counter debuffs halve toward 0 (removed at 0), non-stacking debuffs removed,
            // Doom stays 100% intact, and negative Strength halves (-4 -> -2) BEFORE gaining permanent Strength!
            Assert(pocketwatch.Creature.GetPowerAmount<WeakPower>() == 1,
                $"A{ascension}: WeakPower(2) should halve to 1, got {pocketwatch.Creature.GetPowerAmount<WeakPower>()}");
            Assert(!pocketwatch.Creature.HasPower<VulnerablePower>(),
                $"A{ascension}: VulnerablePower(1) should halve to 0 and be removed!");
            Assert(pocketwatch.Creature.GetPowerAmount<PoisonPower>() == 2,
                $"A{ascension}: PoisonPower(5) should halve to 2, got {pocketwatch.Creature.GetPowerAmount<PoisonPower>()}");
            Assert(!pocketwatch.Creature.HasPower<ConfusedPower>(),
                $"A{ascension}: non-stacking ConfusedPower should be removed at Midnight!");
            Assert(pocketwatch.Creature.GetPowerAmount<DoomPower>() == 25,
                $"A{ascension}: DoomPower(25) must stay completely intact, got {pocketwatch.Creature.GetPowerAmount<DoomPower>()}");
            Assert(pocketwatch.Creature.GetPowerAmount<StrengthPower>() == expectedStr - 2,
                $"A{ascension}: expected {expectedStr - 2} Strength (-4 halved to -2, then +{expectedStr}), got {pocketwatch.Creature.GetPowerAmount<StrengthPower>()}");
            Assert(pocketwatch.Creature.Block == expectedMidnightBlock,
                $"A{ascension}: expected {expectedMidnightBlock} Midnight Block, got {pocketwatch.Creature.Block}");
            Assert(CountCardsInDiscard<Dazed>(p0) == 2,
                $"A{ascension}: expected 2 Dazed in Discard Pile, got {CountCardsInDiscard<Dazed>(p0)}");

            // Normalize residual test debuffs/Strength so the 3-turn moveset math checks exact clean base + Day 1 Strength.
            if (pocketwatch.Creature.GetPower<WeakPower>() is { } residualWeak)
                await PowerCmd.Remove(residualWeak);
            if (pocketwatch.Creature.GetPower<PoisonPower>() is { } residualPoison)
                await PowerCmd.Remove(residualPoison);
            if (pocketwatch.Creature.GetPower<DoomPower>() is { } residualDoom)
                await PowerCmd.Remove(residualDoom);
            await PowerCmd.Apply<StrengthPower>(Choice, pocketwatch.Creature, 2m, pocketwatch.Creature, null, silent: true);

            // --- Card 25 immediately on the SAME player turn -> 01:00! ---
            await PlayCardFromHandAsync<DefendIronclad>(state, p0, null);
            Assert(clock.CurrentHour == 1 && clock.CustomBadgeText == "01:00" && clock.TotalHoursAdvanced == 25,
                $"A{ascension} card 25: player must be able to keep playing immediately (-> 01:00), got {clock.CustomBadgeText}");

            // --- Full 3-Turn Moveset Verification (with Day 1 Strength active!) ---
            // Turn 1: REVERBERATE_MOVE ((6/7 + Str) x 3)
            {
                p0.Creature.LoseBlockInternal(p0.Creature.Block);
                int hpBefore = p0.Creature.CurrentHp;
                await RunEnemyTurnAsync(state, pocketwatch);
                int expectedTotal = (expectedReverbDmg + expectedStr) * 3;
                Assert(hpBefore - p0.Creature.CurrentHp == expectedTotal,
                    $"A{ascension} T1 REVERBERATE_MOVE: expected {expectedTotal} dmg, got {hpBefore - p0.Creature.CurrentHp}");
                await AdvanceToPlayerTurnAsync(state, pocketwatch);
                Assert(pocketwatch.NextMove.Id == ThingsTimewarpPocketwatch.TimeRippleMoveId,
                    $"A{ascension} T2 move expected TIME_RIPPLE_MOVE, got {pocketwatch.NextMove.Id}");
            }

            // Turn 2: TIME_RIPPLE_MOVE (17/21 Block + 1 Weak + 1 Vuln [+ 1 Frail on A9+])
            {
                await RunEnemyTurnAsync(state, pocketwatch);
                Assert(pocketwatch.Creature.Block == expectedRippleBlock,
                    $"A{ascension} T2 TIME_RIPPLE_MOVE: expected {expectedRippleBlock} Block, got {pocketwatch.Creature.Block}");
                Assert(p0.Creature.GetPowerAmount<WeakPower>() == 1,
                    $"A{ascension} T2 TIME_RIPPLE_MOVE: expected 1 Weak, got {p0.Creature.GetPowerAmount<WeakPower>()}");
                Assert(p0.Creature.GetPowerAmount<VulnerablePower>() == 1,
                    $"A{ascension} T2 TIME_RIPPLE_MOVE: expected 1 Vulnerable, got {p0.Creature.GetPowerAmount<VulnerablePower>()}");
                int expectedFrail = deadly ? 1 : 0;
                Assert(p0.Creature.GetPowerAmount<FrailPower>() == expectedFrail,
                    $"A{ascension} T2 TIME_RIPPLE_MOVE: expected {expectedFrail} Frail, got {p0.Creature.GetPowerAmount<FrailPower>()}");
                await AdvanceToPlayerTurnAsync(state, pocketwatch);
                Assert(pocketwatch.NextMove.Id == ThingsTimewarpPocketwatch.PendulumSlamMoveId,
                    $"A{ascension} T3 move expected PENDULUM_SLAM_MOVE, got {pocketwatch.NextMove.Id}");
            }

            // Turn 3: PENDULUM_SLAM_MOVE ((22/26 + Str) with Vulnerable 1.5x -> floor((base+Str)*1.5) + 1 Dazed!)
            {
                // Clear Vulnerable on player first so we check exact clean damage math!
                if (p0.Creature.GetPower<VulnerablePower>() is { } vuln)
                    await PowerCmd.Remove(vuln);
                p0.Creature.LoseBlockInternal(p0.Creature.Block);
                int hpBefore = p0.Creature.CurrentHp;
                int dazedBefore = CountCardsInDiscard<Dazed>(p0);

                await RunEnemyTurnAsync(state, pocketwatch);

                int expectedDmg = expectedSlamDmg + expectedStr;
                Assert(hpBefore - p0.Creature.CurrentHp == expectedDmg,
                    $"A{ascension} T3 PENDULUM_SLAM_MOVE: expected {expectedDmg} dmg, got {hpBefore - p0.Creature.CurrentHp}");
                Assert(CountCardsInDiscard<Dazed>(p0) == dazedBefore + 1,
                    $"A{ascension} T3 PENDULUM_SLAM_MOVE: expected +1 Dazed, got {CountCardsInDiscard<Dazed>(p0) - dazedBefore}");

                await AdvanceToPlayerTurnAsync(state, pocketwatch);
                Assert(pocketwatch.NextMove.Id == ThingsTimewarpPocketwatch.ReverberateMoveId,
                    $"A{ascension} T4 move must loop back to REVERBERATE_MOVE, got {pocketwatch.NextMove.Id}");
            }

            // --- Repeatable Day 2 Trigger (Cards 26..48) ---
            pocketwatch.Creature.LoseBlockInternal(pocketwatch.Creature.Block);
            for (int c = 26; c <= 47; c++)
            {
                await PlayCardFromHandAsync<DefendIronclad>(state, p0, null);
            }
            Assert(clock.CurrentHour == 23 && clock.DaysCompleted == 1,
                $"A{ascension} card 47: expected 23:00 on Day 2, got {clock.CustomBadgeText} (days={clock.DaysCompleted})");

            // Apply Weak(1), Poison(10), and Doom(40) before card 48 to verify Day 2 attenuates debuffs
            // while preserving Doom AND positive Day 1 Strength!
            await PowerCmd.Apply<WeakPower>(Choice, pocketwatch.Creature, 1m, p0.Creature, null, silent: true);
            await PowerCmd.Apply<PoisonPower>(Choice, pocketwatch.Creature, 10m, p0.Creature, null, silent: true);
            await PowerCmd.Apply<DoomPower>(Choice, pocketwatch.Creature, 40m, p0.Creature, null, silent: true);
            int dazedBeforeDay2 = CountCardsInDiscard<Dazed>(p0);

            await PlayCardFromHandAsync<DefendIronclad>(state, p0, null); // Card 48!

            Assert(clock.CurrentHour == 0 && clock.CustomBadgeText == "00:00" &&
                   clock.DaysCompleted == 2 && clock.DayCount == 3 && clock.TotalHoursAdvanced == 48,
                $"A{ascension} card 48: Day 2 Midnight Strike state mismatch");
            Assert(!pocketwatch.Creature.HasPower<WeakPower>(),
                $"A{ascension} card 48: Day 2 must remove WeakPower(1)");
            Assert(pocketwatch.Creature.GetPowerAmount<PoisonPower>() == 5,
                $"A{ascension} card 48: Day 2 must halve PoisonPower(10) -> 5, got {pocketwatch.Creature.GetPowerAmount<PoisonPower>()}");
            Assert(pocketwatch.Creature.GetPowerAmount<DoomPower>() == 40,
                $"A{ascension} card 48: Day 2 must preserve DoomPower(40), got {pocketwatch.Creature.GetPowerAmount<DoomPower>()}");
            Assert(pocketwatch.Creature.GetPowerAmount<StrengthPower>() == expectedStr * 2,
                $"A{ascension} card 48: Day 2 Strength must stack to {expectedStr * 2}, got {pocketwatch.Creature.GetPowerAmount<StrengthPower>()}");
            Assert(pocketwatch.Creature.Block == expectedMidnightBlock,
                $"A{ascension} card 48: Day 2 Block expected {expectedMidnightBlock}, got {pocketwatch.Creature.Block}");
            Assert(CountCardsInDiscard<Dazed>(p0) == dazedBeforeDay2 + 2,
                $"A{ascension} card 48: Day 2 expected +2 Dazed, got {CountCardsInDiscard<Dazed>(p0) - dazedBeforeDay2}");
        }
        finally
        {
            DeactivateSyntheticCombat();
        }

        GD.Print($"  [PASS] Full 48-card dual-day clock + debuff attenuation + 3-turn moveset (A{ascension}, {playerCount}P)");
    }

    private static async Task VerifyMidnightDebuffAttenuationAsync()
    {
        static async Task AdvanceCardsAsync(CombatState state, Player player, int count)
        {
            state.CurrentSide = CombatSide.Player;
            for (int i = 0; i < count; i++)
                await PlayCardFromHandAsync<DefendIronclad>(state, player, null);
        }

        // Subcase A: Counter debuffs halve toward 0 (10->5->2, 2->1->removed, 1->removed, 5->2->1),
        // permanent negative Strength (-6 -> -3 before +4 = +1), non-stacking Single debuff removed,
        // Doom(77) untouched across consecutive Midnights, and positive Strength/ClockPower preserved.
        {
            var (state, pocketwatch) = CreateScenario(1, ascension: 0, seed: "timewarp-atten-a");
            try
            {
                await pocketwatch.AfterAddedToRoom();
                await pocketwatch.BeforeCombatStart();
                Player p0 = state.Players[0];
                var clock = pocketwatch.Creature.GetPower<ThingsTimewarpClockPower>()!;

                await AdvanceCardsAsync(state, p0, 23);

                await PowerCmd.Apply<PoisonPower>(Choice, pocketwatch.Creature, 10m, p0.Creature, null, silent: true);
                await PowerCmd.Apply<WeakPower>(Choice, pocketwatch.Creature, 2m, p0.Creature, null, silent: true);
                await PowerCmd.Apply<VulnerablePower>(Choice, pocketwatch.Creature, 1m, p0.Creature, null, silent: true);
                await PowerCmd.Apply<FrailPower>(Choice, pocketwatch.Creature, 5m, p0.Creature, null, silent: true);
                await PowerCmd.Apply<StrengthPower>(Choice, pocketwatch.Creature, -6m, p0.Creature, null, silent: true);
                await PowerCmd.Apply<ConfusedPower>(Choice, pocketwatch.Creature, 1m, p0.Creature, null, silent: true);
                await PowerCmd.Apply<DoomPower>(Choice, pocketwatch.Creature, 77m, p0.Creature, null, silent: true);

                var confused = pocketwatch.Creature.GetPower<ConfusedPower>()!;
                Assert(confused.StackType == MegaCrit.Sts2.Core.Entities.Powers.PowerStackType.Single &&
                       confused.TypeForCurrentAmount == MegaCrit.Sts2.Core.Entities.Powers.PowerType.Debuff,
                    "Subcase A: ConfusedPower must be a non-stacking Single debuff.");

                await AdvanceCardsAsync(state, p0, 1); // Day 1 Midnight

                Assert(pocketwatch.Creature.GetPowerAmount<PoisonPower>() == 5,
                    $"Subcase A D1: Poison 10->5 expected, got {pocketwatch.Creature.GetPowerAmount<PoisonPower>()}");
                Assert(pocketwatch.Creature.GetPowerAmount<WeakPower>() == 1,
                    $"Subcase A D1: Weak 2->1 expected, got {pocketwatch.Creature.GetPowerAmount<WeakPower>()}");
                Assert(!pocketwatch.Creature.HasPower<VulnerablePower>(),
                    "Subcase A D1: Vulnerable 1->removed expected.");
                Assert(pocketwatch.Creature.GetPowerAmount<FrailPower>() == 2,
                    $"Subcase A D1: Frail 5->2 expected, got {pocketwatch.Creature.GetPowerAmount<FrailPower>()}");
                Assert(!pocketwatch.Creature.HasPower<ConfusedPower>(),
                    "Subcase A D1: non-stacking ConfusedPower must be removed.");
                Assert(pocketwatch.Creature.GetPowerAmount<DoomPower>() == 77,
                    $"Subcase A D1: DoomPower 77 must stay intact, got {pocketwatch.Creature.GetPowerAmount<DoomPower>()}");
                Assert(pocketwatch.Creature.GetPowerAmount<StrengthPower>() == 1,
                    $"Subcase A D1: Strength -6->-3 then +4 expected 1, got {pocketwatch.Creature.GetPowerAmount<StrengthPower>()}");
                Assert(pocketwatch.Creature.GetPower<ThingsTimewarpClockPower>() == clock && clock.DaysCompleted == 1,
                    "Subcase A D1: ThingsTimewarpClockPower must remain untouched.");

                // Second Midnight on residual stacks: Poison 5->2, Weak 1->removed, Frail 2->1, Doom still 77, positive Str +1 preserved (+4 = +5).
                await AdvanceCardsAsync(state, p0, 24);
                Assert(pocketwatch.Creature.GetPowerAmount<PoisonPower>() == 2,
                    $"Subcase A D2: Poison 5->2 expected, got {pocketwatch.Creature.GetPowerAmount<PoisonPower>()}");
                Assert(!pocketwatch.Creature.HasPower<WeakPower>(),
                    "Subcase A D2: Weak 1->removed expected.");
                Assert(pocketwatch.Creature.GetPowerAmount<FrailPower>() == 1,
                    $"Subcase A D2: Frail 2->1 expected, got {pocketwatch.Creature.GetPowerAmount<FrailPower>()}");
                Assert(pocketwatch.Creature.GetPowerAmount<DoomPower>() == 77,
                    $"Subcase A D2: DoomPower 77 must stay intact, got {pocketwatch.Creature.GetPowerAmount<DoomPower>()}");
                Assert(pocketwatch.Creature.GetPowerAmount<StrengthPower>() == 5,
                    $"Subcase A D2: positive Strength 1 preserved then +4 expected 5, got {pocketwatch.Creature.GetPowerAmount<StrengthPower>()}");
            }
            finally
            {
                DeactivateSyntheticCombat();
            }
        }

        // Subcase B: Permanent negative Strength -1 -> removed (0) before +4 Midnight Strength; Doom(1) stays 1.
        {
            var (state, pocketwatch) = CreateScenario(1, ascension: 0, seed: "timewarp-atten-b");
            try
            {
                await pocketwatch.AfterAddedToRoom();
                await pocketwatch.BeforeCombatStart();
                Player p0 = state.Players[0];

                await AdvanceCardsAsync(state, p0, 23);
                await PowerCmd.Apply<StrengthPower>(Choice, pocketwatch.Creature, -1m, p0.Creature, null, silent: true);
                await PowerCmd.Apply<DoomPower>(Choice, pocketwatch.Creature, 1m, p0.Creature, null, silent: true);

                await AdvanceCardsAsync(state, p0, 1);

                Assert(pocketwatch.Creature.GetPowerAmount<StrengthPower>() == 4,
                    $"Subcase B: Strength -1->0 then +4 expected 4, got {pocketwatch.Creature.GetPowerAmount<StrengthPower>()}");
                Assert(pocketwatch.Creature.GetPowerAmount<DoomPower>() == 1,
                    $"Subcase B: DoomPower(1) must stay 1 (never removed), got {pocketwatch.Creature.GetPowerAmount<DoomPower>()}");
            }
            finally
            {
                DeactivateSyntheticCombat();
            }
        }

        // Subcase C: TemporaryStrengthPower debuff alone (DarkShackles 6 on 0 permanent Str -> 3 temp, +1 Str after +4, +4 after expiry).
        {
            var (state, pocketwatch) = CreateScenario(1, ascension: 0, seed: "timewarp-atten-c");
            try
            {
                await pocketwatch.AfterAddedToRoom();
                await pocketwatch.BeforeCombatStart();
                Player p0 = state.Players[0];

                await AdvanceCardsAsync(state, p0, 23);
                await PowerCmd.Apply<DarkShacklesPower>(Choice, pocketwatch.Creature, 6m, p0.Creature, null, silent: true);
                Assert(pocketwatch.Creature.GetPowerAmount<DarkShacklesPower>() == 6 &&
                       pocketwatch.Creature.GetPowerAmount<StrengthPower>() == -6,
                    "Subcase C: pre-Midnight DarkShackles(6) should set Strength=-6.");

                await AdvanceCardsAsync(state, p0, 1);

                Assert(pocketwatch.Creature.GetPowerAmount<DarkShacklesPower>() == 3,
                    $"Subcase C: DarkShackles 6->3 expected, got {pocketwatch.Creature.GetPowerAmount<DarkShacklesPower>()}");
                Assert(pocketwatch.Creature.GetPowerAmount<StrengthPower>() == 1,
                    $"Subcase C: Strength expected 0-3+4=1 (no double-halving), got {pocketwatch.Creature.GetPowerAmount<StrengthPower>()}");

                await Hook.AfterSideTurnEnd(state, CombatSide.Enemy, state.Enemies.ToArray());
                Assert(!pocketwatch.Creature.HasPower<DarkShacklesPower>() &&
                       pocketwatch.Creature.GetPowerAmount<StrengthPower>() == 4,
                    $"Subcase C: post-expiry Strength expected 4 (zero permanent leak), got {pocketwatch.Creature.GetPowerAmount<StrengthPower>()}");
            }
            finally
            {
                DeactivateSyntheticCombat();
            }
        }

        // Subcase D: TemporaryStrengthPower debuff (DarkShackles 6) + permanent negative Strength (-4) -> current -10.
        // Expected: DarkShackles 6->3, permanent -4->-2, attenuated Str = -5, after +4 Midnight Str = -1, post-expiry Str = +2 (-2+4).
        {
            var (state, pocketwatch) = CreateScenario(1, ascension: 0, seed: "timewarp-atten-d");
            try
            {
                await pocketwatch.AfterAddedToRoom();
                await pocketwatch.BeforeCombatStart();
                Player p0 = state.Players[0];

                await AdvanceCardsAsync(state, p0, 23);
                await PowerCmd.Apply<StrengthPower>(Choice, pocketwatch.Creature, -4m, p0.Creature, null, silent: true);
                await PowerCmd.Apply<DarkShacklesPower>(Choice, pocketwatch.Creature, 6m, p0.Creature, null, silent: true);
                Assert(pocketwatch.Creature.GetPowerAmount<StrengthPower>() == -10,
                    $"Subcase D: pre-Midnight Strength expected -10, got {pocketwatch.Creature.GetPowerAmount<StrengthPower>()}");

                await AdvanceCardsAsync(state, p0, 1);

                Assert(pocketwatch.Creature.GetPowerAmount<DarkShacklesPower>() == 3,
                    $"Subcase D: DarkShackles 6->3 expected, got {pocketwatch.Creature.GetPowerAmount<DarkShacklesPower>()}");
                Assert(pocketwatch.Creature.GetPowerAmount<StrengthPower>() == -1,
                    $"Subcase D: Strength expected -2-3+4=-1, got {pocketwatch.Creature.GetPowerAmount<StrengthPower>()}");

                await Hook.AfterSideTurnEnd(state, CombatSide.Enemy, state.Enemies.ToArray());
                Assert(!pocketwatch.Creature.HasPower<DarkShacklesPower>() &&
                       pocketwatch.Creature.GetPowerAmount<StrengthPower>() == 2,
                    $"Subcase D: post-expiry Strength expected -2+4=2 (exact half of -4 + 4), got {pocketwatch.Creature.GetPowerAmount<StrengthPower>()}");
            }
            finally
            {
                DeactivateSyntheticCombat();
            }
        }

        // Subcase E: TemporaryStrengthPower debuff (DarkShackles 6) + permanent POSITIVE Strength (+5) -> current -1 (appears negative!).
        // Expected: positive permanent +5 is NOT halved, DarkShackles 6->3, attenuated Str = +2, after +4 Midnight Str = +6, post-expiry = +9.
        {
            var (state, pocketwatch) = CreateScenario(1, ascension: 0, seed: "timewarp-atten-e");
            try
            {
                await pocketwatch.AfterAddedToRoom();
                await pocketwatch.BeforeCombatStart();
                Player p0 = state.Players[0];

                await AdvanceCardsAsync(state, p0, 23);
                await PowerCmd.Apply<StrengthPower>(Choice, pocketwatch.Creature, 5m, pocketwatch.Creature, null, silent: true);
                await PowerCmd.Apply<DarkShacklesPower>(Choice, pocketwatch.Creature, 6m, p0.Creature, null, silent: true);
                Assert(pocketwatch.Creature.GetPowerAmount<StrengthPower>() == -1,
                    $"Subcase E: pre-Midnight Strength expected -1, got {pocketwatch.Creature.GetPowerAmount<StrengthPower>()}");

                await AdvanceCardsAsync(state, p0, 1);

                Assert(pocketwatch.Creature.GetPowerAmount<DarkShacklesPower>() == 3,
                    $"Subcase E: DarkShackles 6->3 expected, got {pocketwatch.Creature.GetPowerAmount<DarkShacklesPower>()}");
                Assert(pocketwatch.Creature.GetPowerAmount<StrengthPower>() == 6,
                    $"Subcase E: Strength expected +5-3+4=6 (positive permanent Str preserved!), got {pocketwatch.Creature.GetPowerAmount<StrengthPower>()}");

                await Hook.AfterSideTurnEnd(state, CombatSide.Enemy, state.Enemies.ToArray());
                Assert(!pocketwatch.Creature.HasPower<DarkShacklesPower>() &&
                       pocketwatch.Creature.GetPowerAmount<StrengthPower>() == 9,
                    $"Subcase E: post-expiry Strength expected +5+4=9, got {pocketwatch.Creature.GetPowerAmount<StrengthPower>()}");
            }
            finally
            {
                DeactivateSyntheticCombat();
            }
        }

        // Subcase F: Multiple odd/1 TemporaryStrengthPower debuffs (DarkShackles 1 + PiercingWail 5) + permanent negative Strength (-5) -> current -11.
        // Expected: DarkShackles removed (1->0), PiercingWail 5->2, permanent -5->-2, attenuated Str = -4, after +4 Midnight Str = 0 (removed), post-expiry = +2.
        {
            var (state, pocketwatch) = CreateScenario(1, ascension: 0, seed: "timewarp-atten-f");
            try
            {
                await pocketwatch.AfterAddedToRoom();
                await pocketwatch.BeforeCombatStart();
                Player p0 = state.Players[0];

                await AdvanceCardsAsync(state, p0, 23);
                await PowerCmd.Apply<StrengthPower>(Choice, pocketwatch.Creature, -5m, p0.Creature, null, silent: true);
                await PowerCmd.Apply<DarkShacklesPower>(Choice, pocketwatch.Creature, 1m, p0.Creature, null, silent: true);
                await PowerCmd.Apply<PiercingWailPower>(Choice, pocketwatch.Creature, 5m, p0.Creature, null, silent: true);
                Assert(pocketwatch.Creature.GetPowerAmount<StrengthPower>() == -11,
                    $"Subcase F: pre-Midnight Strength expected -11, got {pocketwatch.Creature.GetPowerAmount<StrengthPower>()}");

                await AdvanceCardsAsync(state, p0, 1);

                Assert(!pocketwatch.Creature.HasPower<DarkShacklesPower>(),
                    "Subcase F: DarkShackles(1) should halve to 0 and be removed.");
                Assert(pocketwatch.Creature.GetPowerAmount<PiercingWailPower>() == 2,
                    $"Subcase F: PiercingWail 5->2 expected, got {pocketwatch.Creature.GetPowerAmount<PiercingWailPower>()}");
                Assert(!pocketwatch.Creature.HasPower<StrengthPower>() &&
                       pocketwatch.Creature.GetPowerAmount<StrengthPower>() == 0,
                    $"Subcase F: Strength expected -2-2+4=0 (removed), got {pocketwatch.Creature.GetPowerAmount<StrengthPower>()}");

                await Hook.AfterSideTurnEnd(state, CombatSide.Enemy, state.Enemies.ToArray());
                Assert(!pocketwatch.Creature.HasPower<PiercingWailPower>() &&
                       pocketwatch.Creature.GetPowerAmount<StrengthPower>() == 2,
                    $"Subcase F: post-expiry Strength expected -2+4=2, got {pocketwatch.Creature.GetPowerAmount<StrengthPower>()}");
            }
            finally
            {
                DeactivateSyntheticCombat();
            }
        }

        GD.Print("  [PASS] Midnight debuff attenuation edge cases (counter halving, Single removal, Doom immunity, TempStrength/Strength parity)");
    }

    private static async Task VerifyMultiplayerMidnightAndMovesetAsync()
    {
        var (state, pocketwatch) = CreateScenario(2, ascension: 0, seed: "timewarp-2p");
        try
        {
            await pocketwatch.AfterAddedToRoom();
            await pocketwatch.BeforeCombatStart();

            var clock = pocketwatch.Creature.GetPower<ThingsTimewarpClockPower>()!;
            Assert(clock.CardsPerHour == 2,
                $"2P Timewarp clock expected CardsPerHour == 2, got {clock.CardsPerHour}");

            Player p0 = state.Players[0];
            Player p1 = state.Players[1];

            // Alternate card plays across both players: 24 cards advances 12 hours (no premature Midnight Strike in 2P!).
            for (int c = 1; c <= 24; c++)
            {
                Player actor = (c % 2 == 1) ? p0 : p1;
                await PlayCardFromHandAsync<DefendIronclad>(state, actor, null);
            }
            Assert(clock.CurrentHour == 12 && clock.DaysCompleted == 0 &&
                   CountCardsInDiscard<Dazed>(p0) == 0 && CountCardsInDiscard<Dazed>(p1) == 0,
                $"2P card 24 must sit at 12:00 with 0 Midnight Strikes (hour={clock.CurrentHour}, days={clock.DaysCompleted})");

            // Cards 25..48 complete 24 hours (24 * 2 = 48 cards in 2P) -> BOTH alive players receive 2 Dazed & Midnight Block scales via ValueProp.Move!
            for (int c = 25; c <= 48; c++)
            {
                Player actor = (c % 2 == 1) ? p0 : p1;
                await PlayCardFromHandAsync<DefendIronclad>(state, actor, null);
            }

            Assert(clock.CurrentHour == 0 && clock.DaysCompleted == 1,
                $"2P card 48 must trigger Day 1 Midnight Strike (hour={clock.CurrentHour}, days={clock.DaysCompleted})");
            int expected2PMidnightBlock = (int)Hook.ModifyBlock(state, pocketwatch.Creature, clock.MidnightBlockGain, ValueProp.Move, null, null, out _);
            Assert(pocketwatch.Creature.Block == expected2PMidnightBlock && pocketwatch.Creature.Block > clock.MidnightBlockGain,
                $"2P Midnight Block must scale natively via ValueProp.Move (expected {expected2PMidnightBlock}, got {pocketwatch.Creature.Block})");
            Assert(CountCardsInDiscard<Dazed>(p0) == 2 && CountCardsInDiscard<Dazed>(p1) == 2,
                $"2P Midnight Strike must add 2 Dazed into EACH alive player (got p0={CountCardsInDiscard<Dazed>(p0)}, p1={CountCardsInDiscard<Dazed>(p1)})");

            // Skip T1 -> T2 TIME_RIPPLE_MOVE: both players receive Weak + Vulnerable.
            await RunEnemyTurnAsync(state, pocketwatch);
            await AdvanceToPlayerTurnAsync(state, pocketwatch);
            await RunEnemyTurnAsync(state, pocketwatch);
            Assert(p0.Creature.GetPowerAmount<WeakPower>() == 1 && p1.Creature.GetPowerAmount<WeakPower>() == 1 &&
                   p0.Creature.GetPowerAmount<VulnerablePower>() == 1 && p1.Creature.GetPowerAmount<VulnerablePower>() == 1,
                "2P TIME_RIPPLE_MOVE must apply Weak & Vulnerable to both players.");

            // T3 PENDULUM_SLAM_MOVE: both players receive +1 Dazed.
            await AdvanceToPlayerTurnAsync(state, pocketwatch);
            await RunEnemyTurnAsync(state, pocketwatch);
            Assert(CountCardsInDiscard<Dazed>(p0) == 3 && CountCardsInDiscard<Dazed>(p1) == 3,
                $"2P PENDULUM_SLAM_MOVE must add 1 Dazed to EACH alive player (got p0={CountCardsInDiscard<Dazed>(p0)}, p1={CountCardsInDiscard<Dazed>(p1)})");
        }
        finally
        {
            DeactivateSyntheticCombat();
        }

        GD.Print("  [PASS] 2P Multiplayer Midnight Strike & moveset checks");
    }

    private static async Task VerifyLethalCard24DoesNotTriggerMidnightAsync()
    {
        var (state, pocketwatch) = CreateScenario(1, ascension: 0, seed: "timewarp-lethal-24");
        try
        {
            await pocketwatch.AfterAddedToRoom();
            await pocketwatch.BeforeCombatStart();
            var clock = pocketwatch.Creature.GetPower<ThingsTimewarpClockPower>()!;
            Player p0 = state.Players[0];

            for (int c = 1; c <= 23; c++)
                await PlayCardFromHandAsync<DefendIronclad>(state, p0, null);

            pocketwatch.Creature.SetCurrentHpInternal(1);
            await PlayCardFromHandAsync<StrikeIronclad>(state, p0, pocketwatch.Creature);

            Assert(pocketwatch.Creature.IsDead, "Pocketwatch should be dead after lethal card 24.");
            Assert(clock.DaysCompleted == 0 && CountCardsInDiscard<Dazed>(p0) == 0,
                $"Lethal card 24 must NOT trigger Midnight Strike on dead monster (days={clock.DaysCompleted}, dazed={CountCardsInDiscard<Dazed>(p0)})");
        }
        finally
        {
            DeactivateSyntheticCombat();
        }

        GD.Print("  [PASS] Lethal card 24 dead-monster guard");
    }

    private static int CountCardsInDiscard<TCard>(Player player) where TCard : CardModel
        => PileType.Discard.GetPile(player).Cards.OfType<TCard>().Count();

    private static (CombatState state, ThingsTimewarpPocketwatch pocketwatch) CreateScenario(
        int count,
        int ascension,
        string seed)
    {
        var players = Enumerable.Range(1, count)
            .Select(i => Player.CreateForNewRun<Ironclad>(UnlockState.all, (ulong)i))
            .ToArray();
        var run = RunState.CreateForTest(players, seed: seed, ascensionLevel: ascension);
        typeof(RunManager).GetProperty("State", BindingFlags.NonPublic | BindingFlags.Instance)!.SetValue(RunManager.Instance, run);
        typeof(RunManager).GetProperty("AscensionManager")!.SetValue(RunManager.Instance, ProbeRuntimeApi.Ascension(ascension));
        ProbeRuntimeApi.PrepareSelectors(run);

        var room = new CombatRoom(ModelDb.Encounter<ThingsTimewarpPocketwatchEncounter>().ToMutable(), run);
        run.PushRoom(room);
        foreach (var player in players)
        {
            player.ResetCombatState();
            room.CombatState.AddPlayer(player);
            player.PopulateCombatState(player.RunState.Rng.Shuffle, room.CombatState);
            player.Creature.SetMaxHpInternal(10000);
            player.Creature.SetCurrentHpInternal(10000);
        }

        var monster = (ThingsTimewarpPocketwatch)ModelDb.Monster<ThingsTimewarpPocketwatch>().ToMutable();
        var creature = room.CombatState.CreateCreature(monster, CombatSide.Enemy, "timewarp_pocketwatch");
        room.CombatState.AddCreature(creature);
        monster.SetUpForCombat();
        monster.RollMove(room.CombatState.PlayerCreatures);

        ActivateSyntheticCombat(room.CombatState);
        return (room.CombatState, monster);
    }

    private static async Task<CardModel> PlayCardFromHandAsync<TCard>(
        CombatState state,
        Player player,
        Creature? target) where TCard : CardModel
    {
        CardModel card = state.CreateCard<TCard>(player);
        await CardPileCmd.Add(card, PileType.Hand, skipVisuals: true);
        await CardCmd.AutoPlay(Choice, card, target, AutoPlayType.Default, skipXCapture: false, skipCardPileVisuals: true);
        return card;
    }

    private static async Task RunEnemyTurnAsync(CombatState state, ThingsTimewarpPocketwatch monster)
    {
        state.CurrentSide = CombatSide.Enemy;
        monster.Creature.LoseBlockInternal(monster.Creature.Block);
        await Hook.BeforeSideTurnStart(state, CombatSide.Enemy, state.Enemies.ToArray());
        if (monster.Creature.IsAlive)
        {
            await monster.PerformMove();
        }
        await Hook.AfterSideTurnEnd(state, CombatSide.Enemy, state.Enemies.ToArray());
    }

    private static async Task AdvanceToPlayerTurnAsync(CombatState state, ThingsTimewarpPocketwatch monster)
    {
        state.CurrentSide = CombatSide.Player;
        foreach (Player player in state.Players)
        {
            player.Creature.LoseBlockInternal(player.Creature.Block);
        }

        await Hook.BeforeSideTurnStart(state, CombatSide.Player, state.PlayerCreatures);
        if (monster.Creature.IsAlive)
        {
            monster.RollMove(state.PlayerCreatures);
        }

        await Hook.AfterSideTurnStart(state, CombatSide.Player, state.PlayerCreatures);
        foreach (Player player in state.Players)
        {
            await Hook.AfterPlayerTurnStart(state, Choice, player);
        }
    }

    private static void InitializeModelDb()
    {
        AssemblyLoadContext.Default.Resolving += ResolveRuntimeDependency;
        EnsureRuntimeDependency("System.IO.Hashing");

        Type[] modTypes = ImplementationAssembly.GetTypes();
        Type[] modelTypes = AbstractModelSubtypes.All
            .Concat(modTypes.Where(type => !type.IsAbstract && typeof(AbstractModel).IsAssignableFrom(type)))
            .Distinct()
            .ToArray();
        typeof(ReflectionHelper).GetField("_modTypes", BindingFlags.NonPublic | BindingFlags.Static)!
            .SetValue(null, modTypes);
        RegisterSyntheticMod(ImplementationAssembly);

        PropertyInfo? managerState = typeof(ModManager).GetProperty("State", BindingFlags.Public | BindingFlags.Static);
        if (managerState != null)
        {
            managerState.SetValue(null, Enum.Parse(managerState.PropertyType, "Initialized"));
        }

        Type? assemblyInfo = typeof(ModelDb).Assembly.GetType("MegaCrit.Sts2.Core.Modding.AssemblyInfo");
        assemblyInfo?.GetMethod("Init", BindingFlags.Public | BindingFlags.Static)?.Invoke(null, null);
        typeof(ModelDb).GetMethod("ResetForTest", BindingFlags.Public | BindingFlags.Static)?.Invoke(null, null);

        MethodInfo init = typeof(ModelDb).GetMethods(BindingFlags.Public | BindingFlags.Static)
            .Single(method => method.Name == "Init");
        init.Invoke(null, init.GetParameters().Length == 0 ? null : [modelTypes]);

        Type serializationCache = typeof(ModelDb).Assembly.GetType(
            "MegaCrit.Sts2.Core.Multiplayer.Serialization.ModelIdSerializationCache",
            throwOnError: true)!;
        serializationCache.GetMethod("Init", BindingFlags.Public | BindingFlags.Static)!.Invoke(null, null);
        typeof(ModelDb).GetMethod("InitIds", BindingFlags.Public | BindingFlags.Static)!.Invoke(null, null);
    }

    private static void RegisterSyntheticMod(Assembly implementationAssembly)
    {
        Assembly gameAssembly = typeof(ModManager).Assembly;
        Type modType = gameAssembly.GetType("MegaCrit.Sts2.Core.Modding.Mod", throwOnError: true)!;
        Type manifestType = gameAssembly.GetType("MegaCrit.Sts2.Core.Modding.ModManifest", throwOnError: true)!;
        object mod = Activator.CreateInstance(modType)!;
        object manifest = Activator.CreateInstance(manifestType)!;
        manifestType.GetField("id")!.SetValue(manifest, "STS2_Things");
        manifestType.GetField("name")?.SetValue(manifest, "STS2_Things Timewarp Probe");
        manifestType.GetField("affectsGameplay")?.SetValue(manifest, true);
        modType.GetField("path")!.SetValue(mod, "probe://STS2_Things");
        modType.GetField("manifest")!.SetValue(mod, manifest);
        FieldInfo stateField = modType.GetField("state")!;
        stateField.SetValue(mod, Enum.Parse(stateField.FieldType, "Loaded"));

        if (modType.GetField("assemblies")?.GetValue(mod) is IList assemblies)
        {
            assemblies.Add(implementationAssembly);
        }
        else
        {
            modType.GetField("assembly")!.SetValue(mod, implementationAssembly);
        }

        IList mods = (IList)typeof(ModManager)
            .GetField("_mods", BindingFlags.NonPublic | BindingFlags.Static)!
            .GetValue(null)!;
        mods.Clear();
        mods.Add(mod);
    }

    private static void ActivateSyntheticCombat(CombatState state)
    {
        LocalContext.NetId = state.Players[0].NetId;
        CombatManager manager = CombatManager.Instance;
        FieldInfo? legacyStateField = typeof(CombatManager).GetField("_state", BindingFlags.NonPublic | BindingFlags.Instance);
        if (legacyStateField != null)
        {
            legacyStateField.SetValue(manager, state);
            typeof(CombatManager).GetField("<IsInProgress>k__BackingField", BindingFlags.NonPublic | BindingFlags.Instance)!
                .SetValue(manager, true);
        }
        else
        {
            FieldInfo turnStateField = typeof(CombatManager).GetField("_turnState", BindingFlags.NonPublic | BindingFlags.Instance)
                ?? throw new MissingFieldException(typeof(CombatManager).FullName, "_turnState");
            object turnState = Activator.CreateInstance(
                    turnStateField.FieldType,
                    BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic,
                    binder: null,
                    args: [state],
                    culture: null)
                ?? throw new InvalidOperationException("Could not create combat turn state.");
            turnState.GetType().GetProperty("IsInProgress")!.SetValue(turnState, true);
            turnState.GetType().GetProperty("IsStarting")!.SetValue(turnState, false);
            turnStateField.SetValue(manager, turnState);
        }

        ProbeRuntimeApi.EnterCombat(state);
        manager.StateTracker.SetState(state);
    }

    private static void DeactivateSyntheticCombat()
    {
        LocalContext.NetId = null;
        CombatManager manager = CombatManager.Instance;
        FieldInfo? legacyStateField = typeof(CombatManager).GetField("_state", BindingFlags.NonPublic | BindingFlags.Instance);
        if (legacyStateField != null)
        {
            typeof(CombatManager).GetField("<IsInProgress>k__BackingField", BindingFlags.NonPublic | BindingFlags.Instance)?
                .SetValue(manager, false);
            legacyStateField.SetValue(manager, null);
            return;
        }

        FieldInfo turnStateField = typeof(CombatManager).GetField("_turnState", BindingFlags.NonPublic | BindingFlags.Instance)
            ?? throw new MissingFieldException(typeof(CombatManager).FullName, "_turnState");
        object? turnState = turnStateField.GetValue(manager);
        turnState?.GetType().GetMethod("Cancel", BindingFlags.Public | BindingFlags.Instance)?.Invoke(turnState, null);
        turnStateField.SetValue(manager, null);
    }

    private static void EnsureRuntimeDependency(string assemblyName)
    {
        if (AppDomain.CurrentDomain.GetAssemblies().Any(a => string.Equals(a.GetName().Name, assemblyName, StringComparison.Ordinal)))
            return;

        string path = FindRuntimeDependencyPath(assemblyName)
            ?? throw new FileNotFoundException($"Could not locate probe runtime dependency {assemblyName}.dll.");
        AssemblyLoadContext.Default.LoadFromAssemblyPath(path);
    }

    private static Assembly? ResolveRuntimeDependency(AssemblyLoadContext context, AssemblyName assemblyName)
    {
        if (string.IsNullOrWhiteSpace(assemblyName.Name))
            return null;
        string? path = FindRuntimeDependencyPath(assemblyName.Name);
        return path == null ? null : context.LoadFromAssemblyPath(path);
    }

    private static string? FindRuntimeDependencyPath(string assemblyName)
    {
        string projectRoot = ProjectSettings.GlobalizePath("res://");
        string? assemblyDirectory = Path.GetDirectoryName(typeof(TimewarpPocketwatchProbeNode).Assembly.Location);
        string[] candidates =
        [
            Path.Combine(projectRoot, ".godot", "mono", "temp", "bin", "Debug", $"{assemblyName}.dll"),
            Path.Combine(projectRoot, ".godot", "mono", "temp", "bin", "Release", $"{assemblyName}.dll"),
            Path.Combine(assemblyDirectory ?? string.Empty, $"{assemblyName}.dll"),
        ];
        return candidates.FirstOrDefault(File.Exists);
    }

    private static void EnsureVisualScriptPathsResolvable(string root)
    {
        string[] requiredScripts =
        [
            "STS2_Things/Visuals/NThingsCombatBackground.cs",
            "STS2_Things/Visuals/NJourneyCorridorBackground.cs",
            "STS2_Things/Visuals/NTimewarpPocketwatchClockSync.cs",
        ];

        var missing = requiredScripts
            .Where(rel => !ResourceLoader.Exists($"res://{rel}"))
            .ToArray();
        const string clockPowerAtlasRes = "res://images/atlases/power_atlas.sprites/things_timewarp_clock_power.tres";
        bool needsIconStub = !ResourceLoader.Exists(clockPowerAtlasRes);
        if (missing.Length == 0 && !needsIconStub)
            return;

        string overlayPath = Path.Combine(Path.GetTempPath(), $"timewarp_probe_scripts_{Guid.NewGuid():N}.pck");
        var packer = new PckPacker();
        if (packer.PckStart(overlayPath) != Error.Ok)
            return;

        foreach (string rel in missing)
        {
            string abs = Path.Combine(root, rel.Replace('/', Path.DirectorySeparatorChar));
            if (File.Exists(abs))
            {
                packer.AddFile($"res://{rel}", abs);
            }
        }

        if (needsIconStub)
        {
            // Pre-PCK-build fallback only: reuse an already-imported atlas entry so NPower.Reload() logs zero errors.
            string fallbackTres = Path.Combine(root, "images", "atlases", "power_atlas.sprites", "things_solar_eclipse_power.tres");
            if (File.Exists(fallbackTres))
            {
                packer.AddFile(clockPowerAtlasRes, fallbackTres);
            }
        }

        if (packer.Flush() == Error.Ok && File.Exists(overlayPath))
        {
            ProjectSettings.LoadResourcePack(overlayPath);
        }
    }

    private static void EnsureScriptsLookedUp()
    {
        try { Godot.Bridge.ScriptManagerBridge.LookupScriptsInAssembly(typeof(ModelDb).Assembly); } catch { }
        try { Godot.Bridge.ScriptManagerBridge.LookupScriptsInAssembly(ImplementationAssembly); } catch { }
    }

    private static void Assert(bool condition, string message)
    {
        if (!condition)
            throw new InvalidOperationException(message);
    }

    private static void AssertNear(float actual, float expected, float tolerance, string label)
    {
        if (MathF.Abs(actual - expected) > tolerance)
            throw new InvalidOperationException($"{label}: expected {expected:F5} (±{tolerance:F5}), got {actual:F5}");
    }
}
