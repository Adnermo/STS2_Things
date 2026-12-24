using System.Reflection;
using System.Reflection.Emit;
using System.Runtime.CompilerServices;
using Godot;
using HarmonyLib;
using MegaCrit.Sts2.Core.Assets;
using MegaCrit.Sts2.Core.Bindings.MegaSpine;
using MegaCrit.Sts2.Core.Combat;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.Entities.Creatures;
using MegaCrit.Sts2.Core.Entities.Multiplayer;
using MegaCrit.Sts2.Core.Entities.Players;
using MegaCrit.Sts2.Core.Factories;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.Hooks;
using MegaCrit.Sts2.Core.Map;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Models.Acts;
using MegaCrit.Sts2.Core.Models.Cards;
using MegaCrit.Sts2.Core.Models.Characters;
using MegaCrit.Sts2.Core.Models.Modifiers;
using MegaCrit.Sts2.Core.Models.PotionPools;
using MegaCrit.Sts2.Core.Models.Powers;
using MegaCrit.Sts2.Core.Models.Relics;
using MegaCrit.Sts2.Core.MonsterMoves.MonsterMoveStateMachine;
using MegaCrit.Sts2.Core.Multiplayer;
using MegaCrit.Sts2.Core.Multiplayer.Game;
using MegaCrit.Sts2.Core.Multiplayer.Quality;
using MegaCrit.Sts2.Core.Multiplayer.Serialization;
using MegaCrit.Sts2.Core.Nodes.HoverTips;
using MegaCrit.Sts2.Core.Nodes.Screens.Shops;
using MegaCrit.Sts2.Core.Platform;
using MegaCrit.Sts2.Core.Random;
using MegaCrit.Sts2.Core.Rooms;
using MegaCrit.Sts2.Core.Runs;
using MegaCrit.Sts2.Core.Saves;
using MegaCrit.Sts2.Core.Saves.Runs;
using MegaCrit.Sts2.Core.Unlocks;
using MegaCrit.Sts2.Core.ValueProps;
using STS2_Things;
using STS2_Things.Acts;
using STS2_Things.Audio;
using STS2_Things.Cards;
using STS2_Things.Config;
using STS2_Things.Core.Models;
using STS2_Things.Enchantments;
using STS2_Things.Encounters;
using STS2_Things.Events;
using STS2_Things.Events.Minigames;
using STS2_Things.Hooks;
using STS2_Things.Hooks.DefensiveGuards;
using STS2_Things.Monsters;
using STS2_Things.Modifiers;
using STS2_Things.Potions;
using STS2_Things.Powers;
using STS2_Things.Visuals;

internal static class BugFixRegressions
{
    private const BindingFlags NonPublicStatic = BindingFlags.NonPublic | BindingFlags.Static;

    public static void Run(Node host)
    {
        VerifyGravetideLoopAndVolume();
        VerifyBowlbugSlotOrder();
        VerifyHiveDiscoveryAndSecondBossGuard();
        VerifyPortraitResolverMatcherAndAdapters();
        VerifyHoverTipNonOverlappingLayout(host);
        VerifyCaveGodForceKillContracts();
        VerifyDailySaveCrossroadExtraction();
        VerifySnailChipRunAssetRetention();
        VerifyBossStateDisplayEffectiveZAndPckGuard(host);
        VerifyGenerateRoomsTranspilerFallbacks();
        VerifyPotionAtlasAndSettingsTabLayering(host);
        VerifyTranspilerCoexistenceAndIsolatedPatchAll();
        VerifyZeroRvaMethodBodies();
        VerifyConfigGalleryWrappingBounds(host);
        VerifyDeckSelectionEmptyCancelAndPreviewGuards(host);
        VerifyPorcelainSealTranspilerCoexistenceAndFallback();
        VerifyAtlasFallbackReentrancyGuard();
        VerifyThingsCardDirectPngPortraits();
        VerifyCauldronHandPersistentHandlerLifecycle();
        VerifyThingsWeightedUnpoweredDamageAndGodByrd();
        VerifyBloodwingMothOutOfBandPeekZeroMutation();
        VerifyThingsAssetCacheIconProtection();
        VerifyDirectPngRelicAndEventPreloads();
        VerifyPotionFilterCompatAndMerchantSlotGuard();
        VerifyJourneyTrainAllEncountersAndCorridorRoomGenScope();
        VerifyIceCellarDisposedTextureReloadAndGuard();
        VerifyCorridorBackgroundDisposedSpineGuard();
        VerifySfxOverridesAndGravetideUid();
        VerifyCorsairAndSignalmanDepthFailSafe(host);
        GD.Print("BUGFIX_REGRESSIONS_PASS groups=29");
    }

    public static void RunHeadlessCoreRegressions()
    {
        VerifyAtlasFallbackReentrancyGuard();
        VerifyThingsCardDirectPngPortraits();
        VerifyCauldronHandPersistentHandlerLifecycle();
        VerifyThingsWeightedUnpoweredDamageAndGodByrd();
        VerifyBloodwingMothOutOfBandPeekZeroMutation();
        VerifyThingsAssetCacheIconProtection();
        VerifyDirectPngRelicAndEventPreloads();
        VerifyPotionFilterCompatAndMerchantSlotGuard();
        VerifyJourneyTrainAllEncountersAndCorridorRoomGenScope();
        VerifyIceCellarDisposedTextureReloadAndGuard();
        VerifyCorridorBackgroundDisposedSpineGuard();
        VerifySfxOverridesAndGravetideUid();
        GD.Print("BUGFIX_HEADLESS_CORE_PASS groups=12");
    }

    public static async Task RunAsync(
        Action<CombatState, Player> activateSyntheticCombat,
        Action deactivateSyntheticCombat)
    {
        await VerifyHumanFaceTowerOrphanActiveFaceRecoveryAsync(
            activateSyntheticCombat,
            deactivateSyntheticCombat);
        await VerifyEnemyRevivePowerBuffTheftAndRemovalAsync(
            activateSyntheticCombat,
            deactivateSyntheticCombat);
        await VerifyArmorSiphonDoesNotWastePorcelainSealAsync(
            activateSyntheticCombat,
            deactivateSyntheticCombat);
        await VerifyQuirkyHopperStealsEternalCurseNotQuestAsync(
            activateSyntheticCombat,
            deactivateSyntheticCombat);
        await VerifyFurCoatWithTetraConstructAndChromaticSplitAsync(
            activateSyntheticCombat,
            deactivateSyntheticCombat);
        GD.Print("BUGFIX_REGRESSIONS_ASYNC_PASS groups=5");
    }

    private static void VerifyGravetideLoopAndVolume()
    {
        var wav = ResourceLoader.Load<AudioStreamWav>("res://music/gravetide_slug/gravetide_slug_boss_theme.wav");
        Require(wav != null, "Gravetide boss theme failed to load from published PCK.");
        Require(wav!.LoopMode == AudioStreamWav.LoopModeEnum.Forward && wav.LoopEnd > 6_500_000 && wav.MixRate == 48_000 && wav.Stereo,
            $"Gravetide boss theme has invalid loop/format metadata: mode={wav.LoopMode}, end={wav.LoopEnd}, rate={wav.MixRate}, stereo={wav.Stereo}.");

        var towerWav = ResourceLoader.Load<AudioStreamWav>("res://music/human_face_tower/human_face_tower_boss_theme.wav");
        Require(towerWav != null, "Human Face Tower boss theme failed to load from published PCK.");
        Require(towerWav!.LoopMode == AudioStreamWav.LoopModeEnum.Forward && towerWav.LoopEnd > 5_500_000 && towerWav.MixRate == 48_000 && towerWav.Stereo,
            $"Human Face Tower boss theme has invalid loop/format metadata: mode={towerWav.LoopMode}, end={towerWav.LoopEnd}, rate={towerWav.MixRate}, stereo={towerWav.Stereo}.");

        var caveGodWav = ResourceLoader.Load<AudioStreamWav>("res://music/cave_god/cave_god_boss_theme.wav");
        Require(caveGodWav != null, "Cave God boss theme failed to load from published PCK.");
        Require(caveGodWav!.LoopMode == AudioStreamWav.LoopModeEnum.Forward && caveGodWav.LoopEnd > 5_800_000 && caveGodWav.MixRate == 48_000 && caveGodWav.Stereo,
            $"Cave God boss theme has invalid loop/format metadata: mode={caveGodWav.LoopMode}, end={caveGodWav.LoopEnd}, rate={caveGodWav.MixRate}, stereo={caveGodWav.Stereo}.");

        var bowlbugWav = ResourceLoader.Load<AudioStreamWav>("res://music/bowlbug_progenitor/bowlbug_progenitor_boss_theme.wav");
        Require(bowlbugWav != null, "Bowlbug Progenitor boss theme failed to load from published PCK.");
        Require(bowlbugWav!.LoopMode == AudioStreamWav.LoopModeEnum.Forward && bowlbugWav.LoopEnd > 6_000_000 && bowlbugWav.MixRate == 48_000 && bowlbugWav.Stereo,
            $"Bowlbug Progenitor boss theme has invalid loop/format metadata: mode={bowlbugWav.LoopMode}, end={bowlbugWav.LoopEnd}, rate={bowlbugWav.MixRate}, stereo={bowlbugWav.Stereo}.");

        var inkmawWav = ResourceLoader.Load<AudioStreamWav>("res://music/abyssal_inkmaw/abyssal_inkmaw_boss_theme.wav");
        Require(inkmawWav != null, "Abyssal Inkmaw boss theme failed to load from published PCK.");
        Require(inkmawWav!.LoopMode == AudioStreamWav.LoopModeEnum.Forward && inkmawWav.LoopEnd > 5_500_000 && inkmawWav.MixRate == 48_000 && inkmawWav.Stereo,
            $"Abyssal Inkmaw boss theme has invalid loop/format metadata: mode={inkmawWav.LoopMode}, end={inkmawWav.LoopEnd}, rate={inkmawWav.MixRate}, stereo={inkmawWav.Stereo}.");

        var fogmogWav = ResourceLoader.Load<AudioStreamWav>("res://music/origin_fogmog/origin_fogmog_boss_theme.wav");
        Require(fogmogWav != null, "Origin Fogmog boss theme failed to load from published PCK.");
        Require(fogmogWav!.LoopMode == AudioStreamWav.LoopModeEnum.Forward && fogmogWav.LoopEnd > 5_000_000 && fogmogWav.MixRate == 48_000 && fogmogWav.Stereo,
            $"Origin Fogmog boss theme has invalid loop/format metadata: mode={fogmogWav.LoopMode}, end={fogmogWav.LoopEnd}, rate={fogmogWav.MixRate}, stereo={fogmogWav.Stereo}.");

        var beetleWav = ResourceLoader.Load<AudioStreamWav>("res://music/scale_beetle/scale_beetle_boss_theme.wav");
        Require(beetleWav != null, "Scale Beetle boss theme failed to load from published PCK.");
        Require(beetleWav!.LoopMode == AudioStreamWav.LoopModeEnum.Forward && beetleWav.LoopEnd > 4_000_000 && beetleWav.MixRate == 48_000 && beetleWav.Stereo,
            $"Scale Beetle boss theme has invalid loop/format metadata: mode={beetleWav.LoopMode}, end={beetleWav.LoopEnd}, rate={beetleWav.MixRate}, stereo={beetleWav.Stereo}.");

        Type customMusicPatchType = typeof(NativeSfxPlayer).Assembly.GetType("STS2_Things.Audio.CustomMusicPlayPatch")
            ?? throw new InvalidOperationException("Missing STS2_Things.Audio.CustomMusicPlayPatch.");
        MethodInfo tryGetVolume = customMusicPatchType.GetMethod("TryGetAuthoredVolumeDb", NonPublicStatic)
            ?? throw new InvalidOperationException("Missing CustomMusicPlayPatch.TryGetAuthoredVolumeDb.");

        bool origBgmEnabled = ThingsModConfig.GetBool(ThingsModConfig.FeatureCustomBgmEnabled);
        ThingsModConfig.SetValue(ThingsModConfig.FeatureCustomBgmEnabled, true);
        try
        {
            var gravetideEnc = (ThingsGravetideSlugBossEncounter)ModelDb.Encounter<ThingsGravetideSlugBossEncounter>().ToMutable();
            var fogmogEnc = (ThingsOriginFogmogBossEncounter)ModelDb.Encounter<ThingsOriginFogmogBossEncounter>().ToMutable();
            var beetleEnc = (ThingsScaleBeetleBossEncounter)ModelDb.Encounter<ThingsScaleBeetleBossEncounter>().ToMutable();
            var towerEnc = (ThingsHumanFaceTowerBossEncounter)ModelDb.Encounter<ThingsHumanFaceTowerBossEncounter>().ToMutable();
            var caveGodEnc = (ThingsCaveGodBossEncounter)ModelDb.Encounter<ThingsCaveGodBossEncounter>().ToMutable();
            var bowlbugEnc = (ThingsBowlbugProgenitorBossEncounter)ModelDb.Encounter<ThingsBowlbugProgenitorBossEncounter>().ToMutable();
            var inkmawEnc = (ThingsAbyssalInkmawBossEncounter)ModelDb.Encounter<ThingsAbyssalInkmawBossEncounter>().ToMutable();
            Require(gravetideEnc.CustomBgm == "res://music/gravetide_slug/gravetide_slug_boss_theme.wav",
                $"Gravetide Slug CustomBgm mismatch: {gravetideEnc.CustomBgm}");
            Require(fogmogEnc.CustomBgm == "res://music/origin_fogmog/origin_fogmog_boss_theme.wav",
                $"Origin Fogmog CustomBgm mismatch: {fogmogEnc.CustomBgm}");
            Require(beetleEnc.CustomBgm == "res://music/scale_beetle/scale_beetle_boss_theme.wav",
                $"Scale Beetle CustomBgm mismatch: {beetleEnc.CustomBgm}");
            Require(towerEnc.CustomBgm == "res://music/human_face_tower/human_face_tower_boss_theme.wav",
                $"Human Face Tower CustomBgm mismatch: {towerEnc.CustomBgm}");
            Require(caveGodEnc.CustomBgm == "res://music/cave_god/cave_god_boss_theme.wav",
                $"Cave God CustomBgm mismatch: {caveGodEnc.CustomBgm}");
            Require(bowlbugEnc.CustomBgm == "res://music/bowlbug_progenitor/bowlbug_progenitor_boss_theme.wav",
                $"Bowlbug Progenitor CustomBgm mismatch: {bowlbugEnc.CustomBgm}");
            Require(inkmawEnc.CustomBgm == "res://music/abyssal_inkmaw/abyssal_inkmaw_boss_theme.wav",
                $"Abyssal Inkmaw CustomBgm mismatch: {inkmawEnc.CustomBgm}");

            foreach (string track in new[] { gravetideEnc.CustomBgm, fogmogEnc.CustomBgm, beetleEnc.CustomBgm, towerEnc.CustomBgm, caveGodEnc.CustomBgm, bowlbugEnc.CustomBgm, inkmawEnc.CustomBgm })
            {
                object?[] args = [track, 0f];
                bool recognized = (bool)tryGetVolume.Invoke(null, args)!;
                float volDb = (float)args[1]!;
                Require(recognized && Math.Abs(volDb - (-4.5f)) < 0.05f,
                    $"CustomMusicPlayPatch did not recognize authored Boss theme {track} (recognized={recognized}, volDb={volDb}).");
            }
        }
        finally
        {
            ThingsModConfig.SetValue(ThingsModConfig.FeatureCustomBgmEnabled, origBgmEnabled);
        }

        MethodInfo resolveDb = typeof(NativeSfxPlayer).GetMethod("ResolveMusicVolumeDb", NonPublicStatic)
            ?? throw new InvalidOperationException("Missing NativeSfxPlayer.ResolveMusicVolumeDb.");
        float origMaster = SaveManager.Instance.SettingsSave.VolumeMaster;
        float origBgm = SaveManager.Instance.SettingsSave.VolumeBgm;
        try
        {
            SaveManager.Instance.SettingsSave.VolumeMaster = 0.5f;
            SaveManager.Instance.SettingsSave.VolumeBgm = 0f;
            float mutedDb = (float)resolveDb.Invoke(null, [-6f])!;
            Require(mutedDb <= -79f, $"Muted BGM volume did not silence NativeSfxPlayer ({mutedDb} dB).");

            SaveManager.Instance.SettingsSave.VolumeBgm = 0.5f;
            float defaultDb = (float)resolveDb.Invoke(null, [0f])!;
            Require(Math.Abs(defaultDb) < 0.05f, $"Default 0.5x0.5 volume drifted from 0 dB ({defaultDb} dB).");
        }
        finally
        {
            SaveManager.Instance.SettingsSave.VolumeMaster = origMaster;
            SaveManager.Instance.SettingsSave.VolumeBgm = origBgm;
        }
    }

    private static void VerifyBowlbugSlotOrder()
    {
        var encounter = (ThingsBowlbugProgenitorBossEncounter)ModelDb.Encounter<ThingsBowlbugProgenitorBossEncounter>().ToMutable();
        IReadOnlyList<string> slots = encounter.Slots;
        Require(slots.Count == 17 && slots[0] == "bowlbug_1" && slots[^1] == "bowlbug_progenitor",
            $"BowlbugProgenitorBossEncounter slot order broke minion-before-boss ordering: [{string.Join(',', slots)}].");
    }

    private static void VerifyHiveDiscoveryAndSecondBossGuard()
    {
        Hive hive = (Hive)ModelDb.Act<Hive>().ToMutable();
        Require(hive.AllBossEncounters.Any(e => e is ThingsCaveGodBossEncounter),
            "Hive.AllBossEncounters must retain CaveGodBossEncounter.");
        Require(hive.BossDiscoveryOrder.All(e => e is not ThingsCaveGodBossEncounter),
            "Hive.BossDiscoveryOrder must not tutorial-force CaveGodBossEncounter when BossCaveGodForced is off.");
        ThingsDepths depths = (ThingsDepths)ModelDb.Act<ThingsDepths>().ToMutable();
        Require(depths.BossDiscoveryOrder.Any(e => e is ThingsCaveGodBossEncounter),
            "Depths.BossDiscoveryOrder must still discover CaveGodBossEncounter.");

        ThingsModConfig.SetValue(ThingsModConfig.BossCaveGodForced, true);
        try
        {
            Hive forcedHive = (Hive)ModelDb.Act<Hive>().ToMutable();
            Require(forcedHive.BossDiscoveryOrder.Any(e => e is ThingsCaveGodBossEncounter),
                "BossCaveGodForced=true must include CaveGodBossEncounter in Hive.BossDiscoveryOrder.");
        }
        finally
        {
            ThingsModConfig.SetValue(ThingsModConfig.BossCaveGodForced, false);
        }

        ThingsModConfig.SetValue(ThingsModConfig.BossOnlyModBosses, true);
        try
        {
            Overgrowth multiBossAct = (Overgrowth)ModelDb.Act<Overgrowth>().ToMutable();
            multiBossAct.GenerateRooms(new Rng(17), UnlockState.all);
            multiBossAct.SetSecondBossEncounter(null);
            Require(multiBossAct.SecondBossEncounter is null,
                "Multi-boss act unexpectedly set SecondBossEncounter when SetSecondBossEncounter(null) was called.");
        }
        finally
        {
            ThingsModConfig.SetValue(ThingsModConfig.BossOnlyModBosses, false);
        }
    }

    private static bool DummyResolver4(string cardId, ulong instanceId, int key, out Texture2D? tex)
    {
        tex = null;
        return false;
    }

    private static bool DummyResolver5(CardModel card, string cardId, ulong instanceId, int key, out Texture2D? tex)
    {
        tex = null;
        return false;
    }

    private static void VerifyPortraitResolverMatcherAndAdapters()
    {
        Assembly asm = typeof(STS2_ThingsInit).Assembly;
        Type guard = asm.GetType("STS2_Things.Compatibility.Internal.PortraitCacheGuard", throwOnError: true)!;
        MethodInfo matcher4 = guard.GetMethod("MatchesReplacementResolver4", NonPublicStatic)!;
        MethodInfo matcher5 = guard.GetMethod("MatchesReplacementResolver5", NonPublicStatic)!;
        MethodInfo m4 = typeof(BugFixRegressions).GetMethod(nameof(DummyResolver4), NonPublicStatic)!;
        MethodInfo m5 = typeof(BugFixRegressions).GetMethod(nameof(DummyResolver5), NonPublicStatic)!;
        Require((bool)matcher4.Invoke(null, [m4])! && !(bool)matcher4.Invoke(null, [m5])!,
            "PortraitCacheGuard.MatchesReplacementResolver4 must match only 4-arg CardArtEditor resolvers.");
        Require((bool)matcher5.Invoke(null, [m5])! && !(bool)matcher5.Invoke(null, [m4])!,
            "PortraitCacheGuard.MatchesReplacementResolver5 must match only 5-arg CardArtEditor resolvers.");

        Type adaptersType = asm.GetType("STS2_Things.Compatibility.Mods.KnownModAdapters", throwOnError: true)!;
        var adapters = (System.Collections.IEnumerable)adaptersType
            .GetField("All", BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Static)!
            .GetValue(null)!;
        HashSet<string> ids = adapters.Cast<object>()
            .Select(a => (string)a.GetType().GetProperty("Id", BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance)!.GetValue(a)!)
            .ToHashSet(StringComparer.Ordinal);
        foreach (string expected in new[]
        {
            "AiSilentNsfw",
            "CardArtProjectExportMod",
            "MechanekoDefectCardArt",
            "PornographicBeautificationCardsV21",
            "PornographicBeautificationCardsV20",
            "PornographicBeautificationCardsV19",
            "PornographicBeautificationCardsV18",
        })
        {
            Require(ids.Contains(expected), $"Missing KnownModAdapters entry '{expected}'.");
        }
    }

    private static void VerifyHoverTipNonOverlappingLayout(Node host)
    {
        Type patch = typeof(STS2_ThingsInit).Assembly.GetType("STS2_Things.Hooks.MonsterHoverTipLayoutPatch", throwOnError: true)!;
        MethodInfo layout = patch.GetMethod("LayoutNonOverlapping", NonPublicStatic)!;
        var textContainer = new Control();
        var cardContainer = new NHoverTipCardContainer();
        host.AddChild(textContainer);
        host.AddChild(cardContainer);
        try
        {
            Rect2 leftArmHitbox = new(new Vector2(280f, 380f), new Vector2(180f, 220f));
            Vector2 viewport = new(1920f, 1080f);
            Vector2 textSize = new(360f, 280f);
            Vector2 cardSize = new(540f, 360f);
            layout.Invoke(null, [leftArmHitbox, viewport, true, textContainer, textSize, cardContainer, cardSize, true]);

            Rect2 textRect = new(textContainer.GlobalPosition, textSize);
            Rect2 cardRect = new(cardContainer.GlobalPosition, cardSize);
            Require(!textRect.Intersects(cardRect),
                $"Left-side hover tips overlapped: text={textRect}, cards={cardRect}.");
            Require(textRect.Position.X >= 12f && textRect.End.X <= 1908f && textRect.Position.Y >= 12f && textRect.End.Y <= 1068f,
                $"Left-side text hover tip exceeded viewport margin: {textRect}.");
            Require(cardRect.Position.X >= 12f && cardRect.End.X <= 1908f && cardRect.Position.Y >= 12f && cardRect.End.Y <= 1068f,
                $"Left-side card hover tip exceeded viewport margin: {cardRect}.");
        }
        finally
        {
            textContainer.Free();
            cardContainer.Free();
        }
    }

    private static void VerifyCaveGodForceKillContracts()
    {
        MethodInfo agingRemove = typeof(ThingsCaveGodAgingPower).GetMethod(nameof(PowerModel.ShouldPowerBeRemovedAfterOwnerDeath))!;
        MethodInfo agingFatal = typeof(ThingsCaveGodAgingPower).GetMethod(nameof(PowerModel.ShouldOwnerDeathTriggerFatal))!;
        MethodInfo bulwarkModify = typeof(ThingsCaveGodAncientCorePower).GetMethod(
            "OnModifyDamageMultiplicative",
            BindingFlags.NonPublic | BindingFlags.Instance)!;
        MethodInfo handRemove = typeof(ThingsCaveGodHand).GetMethod(nameof(MonsterModel.ShouldCreatureBeRemovedFromCombatAfterDeath))!;
        PropertyInfo bodyFade = typeof(ThingsCaveGodBody).GetProperty(nameof(MonsterModel.ShouldFadeAfterDeath))!;
        Require(agingRemove.DeclaringType == typeof(ThingsCaveGodAgingPower) && agingFatal.DeclaringType == typeof(ThingsCaveGodAgingPower),
            "ThingsCaveGodAgingPower must override ShouldPowerBeRemovedAfterOwnerDeath and ShouldOwnerDeathTriggerFatal.");
        Require(bulwarkModify.DeclaringType == typeof(ThingsCaveGodAncientCorePower),
            "ThingsCaveGodAncientCorePower must override OnModifyDamageMultiplicative.");
        Require(handRemove.DeclaringType == typeof(ThingsCaveGodHand) && bodyFade.DeclaringType == typeof(ThingsCaveGodBody),
            "ThingsCaveGodHand must override ShouldCreatureBeRemovedFromCombatAfterDeath and ThingsCaveGodBody must override ShouldFadeAfterDeath.");
#if STS2_V113_1
        PropertyInfo interactable = typeof(ThingsCaveGodHand).GetProperty("IsInteractable", BindingFlags.Public | BindingFlags.Instance)!;
        Require(interactable.GetMethod?.GetBaseDefinition().DeclaringType == typeof(MonsterModel),
            "ThingsCaveGodHand.IsInteractable must override MonsterModel.IsInteractable on v0.113.1.");
        var caveGodHand = (ThingsCaveGodLeftHand)ModelDb.Monster<ThingsCaveGodLeftHand>().ToMutable();
        Require(caveGodHand.IsInteractable, "Active ThingsCaveGodLeftHand must expose IsInteractable=true on v0.113.1.");
        typeof(ThingsCaveGodHand).GetProperty(nameof(ThingsCaveGodHand.IsGrabbing))!.SetValue(caveGodHand, true);
        Require(!caveGodHand.IsInteractable, "Grabbing ThingsCaveGodLeftHand must expose IsInteractable=false on v0.113.1.");
#else
        PropertyInfo healthBarVisible = typeof(ThingsCaveGodHand).GetProperty("IsHealthBarVisible", BindingFlags.Public | BindingFlags.Instance)!;
        Require(healthBarVisible.GetMethod?.GetBaseDefinition().DeclaringType == typeof(MonsterModel),
            "ThingsCaveGodHand.IsHealthBarVisible must override MonsterModel.IsHealthBarVisible on v0.111.1.");
        var caveGodHand = (ThingsCaveGodLeftHand)ModelDb.Monster<ThingsCaveGodLeftHand>().ToMutable();
        Require(caveGodHand.IsHealthBarVisible, "Active ThingsCaveGodLeftHand must expose IsHealthBarVisible=true on v0.111.1.");
        typeof(ThingsCaveGodHand).GetProperty(nameof(ThingsCaveGodHand.IsGrabbing))!.SetValue(caveGodHand, true);
        Require(!caveGodHand.IsHealthBarVisible, "Grabbing ThingsCaveGodLeftHand must expose IsHealthBarVisible=false on v0.111.1.");
#endif
    }

    private static void VerifyDailySaveCrossroadExtraction()
    {
        var ledger = (ThingsCrossroads)ModelDb.Modifier<ThingsCrossroads>().ToMutable();
        ledger.Data = "{\"Version\":1,\"Acts\":[{\"Act\":0,\"Fingerprint\":999,\"Roads\":[],\"History\":[]}]}";
        var dailySave = new SerializableRun
        {
            Modifiers =
            [
                ModelDb.Modifier<Specialized>().ToMutable().ToSerializable(),
                ModelDb.Modifier<Vintage>().ToMutable().ToSerializable(),
                ModelDb.Modifier<Specialized>().ToMutable().ToSerializable(),
                ledger.ToSerializable(),
            ],
        };
        MethodInfo extract = typeof(STS2_Things.Map.Crossroads).GetMethod("ExtractSerializedLedger", NonPublicStatic)!;
        var extracted = (SerializableModifier?)extract.Invoke(null, [dailySave]);
        Require(extracted != null && dailySave.Modifiers.Count == 3 &&
                dailySave.Modifiers.All(m => m.Id?.Entry != "THINGS_CROSSROADS"),
            "Legacy 4-modifier Daily save did not strip THINGS_CROSSROADS down to 3 Daily modifiers.");
        var restored = (ThingsCrossroads)ModifierModel.FromSerializable(extracted!);
        Require(restored.Data == ledger.Data, "Extracted Daily save ledger lost its serialized route data.");
    }

    private static void VerifySnailChipRunAssetRetention()
    {
        var chip = ModelDb.Card<ThingsSnailCrystalChip>();
        var prop = typeof(CardModel).GetProperty("ExtraRunAssetPaths", BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public)!;
        var paths = (IEnumerable<string>)prop.GetValue(chip)!;
        Require(paths.Contains(chip.PortraitPath),
            "SnailCrystalChip must retain its portrait path in ExtraRunAssetPaths across room unloads.");
    }

    private static void VerifyBossStateDisplayEffectiveZAndPckGuard(Node host)
    {
        // 1) ComputeEffectiveZIndex walks ZAsRelative parents and stops at !ZAsRelative (cf56c660 regression).
        MethodInfo computeEffectiveZ = typeof(STS2_ThingsInit).Assembly
            .GetType("STS2_Things.Hooks.BossStateDisplayLayerPatch", throwOnError: true)!
            .GetMethod("ComputeEffectiveZIndex", NonPublicStatic)!;
        var sceneContainer = new Control { ZIndex = -10, ZAsRelative = true };
        var allyContainer = new Control { ZIndex = 0, ZAsRelative = true };
        var normalCreature = new Control { ZIndex = 0, ZAsRelative = true };
        var absoluteWrapper = new Control { ZIndex = 0, ZAsRelative = false };
        var moddedCreature = new Control { ZIndex = 0, ZAsRelative = true };
        host.AddChild(sceneContainer);
        sceneContainer.AddChild(allyContainer);
        allyContainer.AddChild(normalCreature);
        sceneContainer.AddChild(absoluteWrapper);
        absoluteWrapper.AddChild(moddedCreature);
        try
        {
            int normalZ = (int)computeEffectiveZ.Invoke(null, [normalCreature])!;
            int moddedZ = (int)computeEffectiveZ.Invoke(null, [moddedCreature])!;
            Require(normalZ == -10, $"Expected effective Z=-10 under SceneContainer, got {normalZ}.");
            Require(moddedZ == 0, $"Expected effective Z=0 under ZAsRelative=false wrapper, got {moddedZ}.");
        }
        finally
        {
            sceneContainer.Free();
        }

        // 2) PckIntegrityGuard pins files read-shared on Windows, permitting readers while blocking writers.
        if (OperatingSystem.IsWindows() && !STS2_Things.Platform.PckIntegrityGuard.IsPinned)
        {
            string tempPck = Path.Combine(Path.GetTempPath(), $"sts2_things_pck_guard_{Guid.NewGuid():N}.pck");
            File.WriteAllText(tempPck, "synthetic-pck-guard-probe");
            MethodInfo tryPinPath = typeof(STS2_Things.Platform.PckIntegrityGuard)
                .GetMethod("TryPinPath", NonPublicStatic)!;
            MethodInfo releaseForTest = typeof(STS2_Things.Platform.PckIntegrityGuard)
                .GetMethod("ReleaseForTest", NonPublicStatic)!;
            try
            {
                bool pinned = (bool)tryPinPath.Invoke(null, [tempPck])!;
                Require(pinned && STS2_Things.Platform.PckIntegrityGuard.IsPinned,
                    "PckIntegrityGuard.TryPinPath failed to pin temporary PCK on Windows.");
                using (var reader = new FileStream(tempPck, FileMode.Open, System.IO.FileAccess.Read, FileShare.ReadWrite | FileShare.Delete))
                {
                    Require(reader.Length > 0, "Pinned PCK must remain readable by Godot and SHA-256 hashing.");
                }

                bool writeBlocked = false;
                try
                {
                    using var writer = new FileStream(tempPck, FileMode.Open, System.IO.FileAccess.Write, FileShare.None);
                }
                catch (IOException)
                {
                    writeBlocked = true;
                }
                Require(writeBlocked, "Pinned PCK allowed an external write stream instead of blocking mid-session hot-swap.");
            }
            finally
            {
                releaseForTest.Invoke(null, null);
                if (File.Exists(tempPck))
                    File.Delete(tempPck);
            }
            Require(!STS2_Things.Platform.PckIntegrityGuard.IsPinned,
                "PckIntegrityGuard.ReleaseForTest did not release the pinned handle.");
        }
    }

    private static void VerifyGenerateRoomsTranspilerFallbacks()
    {
        // Regression (F2 61b4dac6): Encounter/Event transpilers on ActModel.GenerateRooms must never
        // hard-throw when another mod rewrites the IL, and postfix fallback helpers must enforce
        // Things boss/event config deterministically without mutating caller RNG.
        Assembly asm = typeof(STS2_ThingsInit).Assembly;
        Type encounterPatch = asm.GetType("STS2_Things.Hooks.ConfiguredEncounterDrawPatch", throwOnError: true)!;
        Type eventPatch = asm.GetType("STS2_Things.Hooks.ConfiguredEventShufflePatch", throwOnError: true)!;

        PropertyInfo bossMatchedProp = encounterPatch.GetProperty("IsActGenerateRoomsBossTranspilerMatched", NonPublicStatic)!;
        PropertyInfo bagsMatchedProp = encounterPatch.GetProperty("IsActGenerateRoomsBagsTranspilerMatched", NonPublicStatic)!;
        PropertyInfo validateMatchedProp = encounterPatch.GetProperty("IsValidateRoomsBossTranspilerMatched", NonPublicStatic)!;
        PropertyInfo runSecondMatchedProp = encounterPatch.GetProperty("IsRunGenerateRoomsSecondBossTranspilerMatched", NonPublicStatic)!;
        PropertyInfo eventMatchedProp = eventPatch.GetProperty("IsEventShuffleTranspilerMatched", NonPublicStatic)!;

        bool prevBossMatched = (bool)bossMatchedProp.GetValue(null)!;
        bool prevBagsMatched = (bool)bagsMatchedProp.GetValue(null)!;
        bool prevEventMatched = (bool)eventMatchedProp.GetValue(null)!;

        Require(prevBossMatched && prevBagsMatched
                && (bool)validateMatchedProp.GetValue(null)!
                && (bool)runSecondMatchedProp.GetValue(null)!
                && prevEventMatched,
            "All GenerateRooms/ValidateRooms encounter & event transpilers should match on clean game assembly.");

#if STS2_V113_1
        MethodInfo generateRooms = AccessTools.Method(typeof(ActModel), nameof(ActModel.GenerateRooms),
            [typeof(Rng), typeof(UnlockState), typeof(bool), typeof(bool)]);
#else
        MethodInfo generateRooms = AccessTools.Method(typeof(ActModel), nameof(ActModel.GenerateRooms),
            [typeof(Rng), typeof(UnlockState), typeof(bool)]);
#endif
        MethodInfo encounterTranspiler = encounterPatch.GetMethod("Transpiler", NonPublicStatic)!;
        MethodInfo eventTranspiler = eventPatch.GetMethod("Transpiler", NonPublicStatic)!;

        try
        {
            var alteredIl = new List<CodeInstruction> { new(OpCodes.Nop), new(OpCodes.Ret) };
            var encResult = ((IEnumerable<CodeInstruction>)encounterTranspiler.Invoke(null, [alteredIl, generateRooms])!).ToList();
            Require(encResult.Count == 2
                    && !(bool)bossMatchedProp.GetValue(null)!
                    && !(bool)bagsMatchedProp.GetValue(null)!,
                "ConfiguredEncounterDrawPatch.Transpiler must keep altered IL untouched and flip match flags without throwing.");

            var evResult = ((IEnumerable<CodeInstruction>)eventTranspiler.Invoke(null, [alteredIl])!).ToList();
            Require(evResult.Count == 2 && !(bool)eventMatchedProp.GetValue(null)!,
                "ConfiguredEventShufflePatch.Transpiler must keep altered IL untouched and flip match flag without throwing.");
        }
        finally
        {
            bossMatchedProp.SetValue(null, prevBossMatched);
            bagsMatchedProp.SetValue(null, prevBagsMatched);
            eventMatchedProp.SetValue(null, prevEventMatched);
        }

        FieldInfo roomsField = AccessTools.Field(typeof(ActModel), "_rooms");
        try
        {
            // 1) Disabled boss replaced cleanly without mutating caller RNG.
            ThingsModConfig.SetValue(ThingsModConfig.BossScaleBeetleEnabled, false);
            var actDisabled = (Overgrowth)ModelDb.Act<Overgrowth>().ToMutable();
            actDisabled.GenerateRooms(new Rng(101), UnlockState.all);
            actDisabled.SetBossEncounter(ModelDb.Encounter<ThingsScaleBeetleBossEncounter>());
            var rngA = new Rng(202);
            var rngBaseline = new Rng(202);
            EncounterSelectionPolicy.ApplyFallbackBossSelection(actDisabled, rngA);
            Require(actDisabled.BossEncounter is not ThingsScaleBeetleBossEncounter,
                "ApplyFallbackBossSelection did not replace a disabled boss.");
            Require(rngA.NextInt() == rngBaseline.NextInt(),
                "ApplyFallbackBossSelection must not mutate the caller's RNG.");

            // 2) SecondBoss fallback replaces disabled/duplicate second boss.
            EncounterModel validFirst = actDisabled.BossEncounter;
            actDisabled.SetSecondBossEncounter(ModelDb.Encounter<ThingsScaleBeetleBossEncounter>());
            EncounterSelectionPolicy.ApplyFallbackSecondBossSelection(actDisabled, new Rng(303));
            Require(actDisabled.SecondBossEncounter is not null
                    && actDisabled.SecondBossEncounter is not ThingsScaleBeetleBossEncounter
                    && actDisabled.SecondBossEncounter.Id != validFirst.Id,
                "ApplyFallbackSecondBossSelection did not replace a disabled second boss with a distinct valid boss.");

            // 3) Forced boss overrides vanilla boss.
            ThingsModConfig.SetValue(ThingsModConfig.BossScaleBeetleEnabled, true);
            EncounterModel vanillaBoss = ModelDb.Act<Overgrowth>().AllBossEncounters.First(
                e => !EncounterSelectionPolicy.IsOwnedBoss(e));
            ThingsModConfig.SetValue(ThingsModConfig.BossOriginFogmogForced, true);
            var actForced = (Overgrowth)ModelDb.Act<Overgrowth>().ToMutable();
            actForced.GenerateRooms(new Rng(404), UnlockState.all);
            actForced.SetBossEncounter(vanillaBoss);
            EncounterSelectionPolicy.ApplyFallbackBossSelection(actForced, new Rng(405));
            Require(actForced.BossEncounter is ThingsOriginFogmogBossEncounter,
                "ApplyFallbackBossSelection did not enforce forced boss selection.");

            // 4) Default config leaves an existing valid boss untouched (respects other mods).
            ThingsModConfig.SetValue(ThingsModConfig.BossOriginFogmogForced, false);
            var actDefault = (Overgrowth)ModelDb.Act<Overgrowth>().ToMutable();
            actDefault.GenerateRooms(new Rng(505), UnlockState.all);
            actDefault.SetBossEncounter(vanillaBoss);
            EncounterSelectionPolicy.ApplyFallbackBossSelection(actDefault, new Rng(506));
            Require(actDefault.BossEncounter.Id == vanillaBoss.Id,
                "ApplyFallbackBossSelection unexpectedly overwrote a valid boss under default config.");

            // 5) Event fallback removes disabled events and applies deterministic weighted shuffle without mutating caller RNG.
            ThingsModConfig.SetValue(ThingsModConfig.EventBackroomsEnabled, false);
            var actEvents = (Overgrowth)ModelDb.Act<Overgrowth>().ToMutable();
            actEvents.GenerateRooms(new Rng(606), UnlockState.all);
            var rooms = (RoomSet)roomsField.GetValue(actEvents)!;
            rooms.events.Insert(0, ModelDb.Event<ThingsBackrooms>());
            EventSelectionPolicy.ApplyFallbackEventSelection(actEvents, new Rng(607));
            Require(rooms.events.Count > 0 && rooms.events.All(e => e is not ThingsBackrooms),
                "ApplyFallbackEventSelection did not strip a disabled event from RoomSet.events.");

            // Safety guard: never empty RoomSet.events if every event in the list is disabled.
            rooms.events.Clear();
            rooms.events.Add(ModelDb.Event<ThingsBackrooms>());
            EventSelectionPolicy.ApplyFallbackEventSelection(actEvents, new Rng(608));
            Require(rooms.events.Count == 1,
                "ApplyFallbackEventSelection emptied RoomSet.events when all remaining events were disabled.");

            ThingsModConfig.SetValue(ThingsModConfig.EventBackroomsEnabled, true);
            ThingsModConfig.SetValue(ThingsModConfig.EventEchoingWellWeightPercent, 1000);
            var depthsA = (ThingsDepths)ModelDb.Act<ThingsDepths>().ToMutable();
            var depthsB = (ThingsDepths)ModelDb.Act<ThingsDepths>().ToMutable();
            depthsA.GenerateRooms(new Rng(707), UnlockState.all);
            depthsB.GenerateRooms(new Rng(707), UnlockState.all);
            var evRngA = new Rng(808);
            var evRngB = new Rng(808);
            var evRngBaseline = new Rng(808);
            EventSelectionPolicy.ApplyFallbackEventSelection(depthsA, evRngA);
            EventSelectionPolicy.ApplyFallbackEventSelection(depthsB, evRngB);
            var roomsA = (RoomSet)roomsField.GetValue(depthsA)!;
            var roomsB = (RoomSet)roomsField.GetValue(depthsB)!;
            Require(roomsA.events.Select(e => e.Id).SequenceEqual(roomsB.events.Select(e => e.Id)),
                "ApplyFallbackEventSelection must be deterministic across identical seeds.");
            Require(evRngA.NextInt() == evRngBaseline.NextInt(),
                "ApplyFallbackEventSelection must not mutate the caller's RNG.");
        }
        finally
        {
            ThingsModConfig.SetValue(ThingsModConfig.BossScaleBeetleEnabled, true);
            ThingsModConfig.SetValue(ThingsModConfig.BossOriginFogmogForced, false);
            ThingsModConfig.SetValue(ThingsModConfig.EventBackroomsEnabled, true);
            ThingsModConfig.SetValue(ThingsModConfig.EventEchoingWellWeightPercent, 100);
        }
    }

    internal static void VerifyPotionAtlasAndSettingsTabLayering(Node host)
    {
        VerifyPotionAtlasCore();
        GC.Collect();
        GC.WaitForPendingFinalizers();
        GC.Collect();
        _ = host;
    }

    private static void VerifyPotionAtlasCore()
    {
        // Regression (v2.1.1):
        // AtlasResourceLoader is registered atFront: true in real game startup and intercepts
        // potion_atlas.sprites/*.tres & potion_outline_atlas.sprites/*.tres. All 21 mod potions must
        // resolve to their 80x80 lineless *_packed.png and 80x80 white *_outline.png on both v111.1 and v114.0.
        try { Godot.Bridge.ScriptManagerBridge.LookupScriptsInAssembly(typeof(ModelDb).Assembly); } catch (ArgumentException) { }
        var atlasLoader = new AtlasResourceLoader();
        ResourceLoader.AddResourceFormatLoader(atlasLoader, atFront: true);
        try
        {
            AtlasManager.LoadAtlas("potion_atlas");
            AtlasManager.LoadAtlas("potion_outline_atlas");

            var modPotions = ModelDb.AllPotions
                .Where(p => string.Equals(p.GetType().Namespace, "STS2_Things.Potions", StringComparison.Ordinal))
                .ToList();
            HashSet<ModelId> eventPotionIds = ModelDb.PotionPool<MegaCrit.Sts2.Core.Models.PotionPools.EventPotionPool>()
                .AllPotions
                .Select(p => p.Id)
                .ToHashSet();
            int expectedEventPotions = 13;
            int expectedTotalPotions = ThingsSettingsCatalog.Potions.Count + expectedEventPotions;
            Require(modPotions.Count(p => !eventPotionIds.Contains(p.Id)) == ThingsSettingsCatalog.Potions.Count,
                $"Expected {ThingsSettingsCatalog.Potions.Count} configurable mod potions matching ThingsSettingsCatalog.Potions.Count.");
            Require(modPotions.Count(eventPotion => eventPotionIds.Contains(eventPotion.Id)) == expectedEventPotions,
                $"Expected {expectedEventPotions} event mod potions in EventPotionPool.");
            Require(modPotions.Count == expectedTotalPotions,
                $"Expected {expectedTotalPotions} total mod potions ({ThingsSettingsCatalog.Potions.Count} pool + {expectedEventPotions} event), found {modPotions.Count}.");

            MethodInfo? getFallback = typeof(AtlasResourceLoader).GetMethod(
                "GetFallbackPath",
                BindingFlags.Static | BindingFlags.NonPublic | BindingFlags.Public,
                null,
                [typeof(string), typeof(string)],
                null);
            Require(getFallback != null, "AtlasResourceLoader.GetFallbackPath(string, string) not found.");

            foreach (PotionModel potion in modPotions)
            {
                string slug = potion.Id.Entry.ToLowerInvariant();
                string expectedPacked = $"res://images/potions/{slug}_packed.png";
                string expectedOutline = $"res://images/atlases/potion_outline_atlas.sprites/{slug}_outline.png";

                string? fbImage = (string?)getFallback!.Invoke(null, ["potion_atlas", slug]);
                string? fbOutline = (string?)getFallback.Invoke(null, ["potion_outline_atlas", slug]);
                Require(fbImage == expectedPacked,
                    $"AtlasResourceLoader.GetFallbackPath('potion_atlas', '{slug}') returned '{fbImage ?? "<null>"}', expected '{expectedPacked}'.");
                Require(fbOutline == expectedOutline,
                    $"AtlasResourceLoader.GetFallbackPath('potion_outline_atlas', '{slug}') returned '{fbOutline ?? "<null>"}', expected '{expectedOutline}'.");

                Require(atlasLoader._Exists(potion.ImagePath),
                    $"AtlasResourceLoader._Exists failed for {potion.ImagePath}.");
                Texture2D? img = atlasLoader._Load(potion.ImagePath, potion.ImagePath, false, (int)ResourceLoader.CacheMode.Reuse).AsGodotObject() as Texture2D;
                Require(img is CompressedTexture2D && img.ResourcePath == expectedPacked &&
                        img.GetWidth() == 80 && img.GetHeight() == 80,
                    $"Potion {slug} Image resolved to {img?.GetType().Name} '{img?.ResourcePath}' ({img?.GetSize()}), expected '{expectedPacked}' (80x80).");

                Require(potion.OutlinePath != null && atlasLoader._Exists(potion.OutlinePath),
                    $"AtlasResourceLoader._Exists failed for {potion.OutlinePath ?? "<null>"}.");
                Texture2D? outline = atlasLoader._Load(potion.OutlinePath!, potion.OutlinePath!, false, (int)ResourceLoader.CacheMode.Reuse).AsGodotObject() as Texture2D;
                Require(outline is CompressedTexture2D && outline.ResourcePath == expectedOutline &&
                        outline.GetWidth() == 80 && outline.GetHeight() == 80,
                    $"Potion {slug} Outline resolved to {outline?.GetType().Name} '{outline?.ResourcePath}' ({outline?.GetSize()}), expected '{expectedOutline}' (80x80).");
            }
        }
        finally
        {
            AtlasManager.Clear();
            ResourceLoader.RemoveResourceFormatLoader(atlasLoader);
            atlasLoader.Dispose();
        }
    }

    private static bool _strictTranspilerSawOriginalBossNextItem;

    private static IEnumerable<CodeInstruction> StrictHiroStyleBossTranspiler(IEnumerable<CodeInstruction> instructions)
    {
        List<CodeInstruction> code = instructions.ToList();
        int bossNextItemCalls = code.Count(instruction =>
            instruction.operand is MethodInfo method
            && method.DeclaringType == typeof(Rng)
            && method.Name == nameof(Rng.NextItem)
            && method.IsGenericMethod
            && method.GetGenericArguments().SequenceEqual([typeof(EncounterModel)]));
        if (bossNextItemCalls == 0)
        {
            throw new InvalidOperationException(
                "Simulated HiroMod transpiler could not locate Rng.NextItem<EncounterModel> in ActModel.GenerateRooms.");
        }

        _strictTranspilerSawOriginalBossNextItem = true;
        return code;
    }

    [MethodImpl(MethodImplOptions.NoInlining)]
    private static int IsolatedPatchDummyTarget(int value) => value;

    [HarmonyPatch(typeof(BugFixRegressions), nameof(IsolatedPatchDummyTarget))]
    private static class IsolatedThrowingDummyPatch
    {
        private static IEnumerable<CodeInstruction> Transpiler(IEnumerable<CodeInstruction> instructions)
        {
            _ = instructions;
            throw new InvalidOperationException("Simulated third-party transpiler conflict");
        }
    }

    [HarmonyPatch(typeof(BugFixRegressions), nameof(IsolatedPatchDummyTarget))]
    private static class IsolatedValidDummyPatch
    {
        private static void Postfix(ref int __result)
        {
            __result += 42;
        }
    }

    private static void RequirePriority(MethodInfo method, int expectedPriority, string label)
    {
        HarmonyPriority? attr = method.GetCustomAttribute<HarmonyPriority>();
        Require(attr != null && attr.info.priority == expectedPriority,
            $"{label} must declare [HarmonyPriority({expectedPriority})], got {attr?.info.priority.ToString() ?? "<none>"}.");
    }

    private static void VerifyTranspilerCoexistenceAndIsolatedPatchAll()
    {
        // Regression (L1 / HiroMod ActModel.GenerateRooms conflict & unisolated PatchAll):
        // 1) All Things call-replacing transpilers run at Priority.Last so Priority.Normal third-party
        //    transpilers still see original vanilla IL; AfterBlockBroken guard runs at Priority.First.
        // 2) STS2_ThingsInit.InstallHarmonyPatchesIsolated isolates per-class failures and continues.
        Assembly asm = typeof(STS2_ThingsInit).Assembly;
        Type encounterPatch = asm.GetType("STS2_Things.Hooks.ConfiguredEncounterDrawPatch", throwOnError: true)!;
        Type eventPatch = asm.GetType("STS2_Things.Hooks.ConfiguredEventShufflePatch", throwOnError: true)!;
        Type neowPatch = asm.GetType("STS2_Things.Map.CrossroadNeowPatch", throwOnError: true)!;
        Type poisonPatch = asm.GetType("STS2_Things.Hooks.BorrowedShadowPoisonPatch", throwOnError: true)!;
        Type blockBrokenGuardPatch = asm.GetType("STS2_Things.Hooks.AfterBlockBrokenNullCombatStateGuardPatch", throwOnError: true)!;

        RequirePriority(encounterPatch.GetMethod("Transpiler", NonPublicStatic)!, Priority.Last, "ConfiguredEncounterDrawPatch.Transpiler");
        RequirePriority(eventPatch.GetMethod("Transpiler", NonPublicStatic)!, Priority.Last, "ConfiguredEventShufflePatch.Transpiler");
        RequirePriority(neowPatch.GetMethod("Transpiler", NonPublicStatic)!, Priority.Last, "CrossroadNeowPatch.Transpiler");
        RequirePriority(poisonPatch.GetMethod("Transpiler", NonPublicStatic)!, Priority.Last, "BorrowedShadowPoisonPatch.Transpiler");
        RequirePriority(blockBrokenGuardPatch.GetMethod("Prefix", NonPublicStatic)!, Priority.First, "AfterBlockBrokenNullCombatStateGuardPatch.Prefix");

        MethodInfo generateRooms = typeof(ActModel)
            .GetMethods(BindingFlags.Public | BindingFlags.Instance)
            .Single(m => m.Name == nameof(ActModel.GenerateRooms)
                         && m.GetParameters() is { Length: >= 3 } p
                         && p[0].ParameterType == typeof(Rng));
        PropertyInfo bossMatchedProp = encounterPatch.GetProperty("IsActGenerateRoomsBossTranspilerMatched", NonPublicStatic)!;
        PropertyInfo bagsMatchedProp = encounterPatch.GetProperty("IsActGenerateRoomsBagsTranspilerMatched", NonPublicStatic)!;

        const string strictHarmonyId = "ThingsConfigProbe.StrictHiroStyleTranspiler";
        var strictHarmony = new Harmony(strictHarmonyId);
        _strictTranspilerSawOriginalBossNextItem = false;
        try
        {
            MethodInfo strictTranspiler = typeof(BugFixRegressions).GetMethod(nameof(StrictHiroStyleBossTranspiler), NonPublicStatic)!;
            strictHarmony.Patch(generateRooms, transpiler: new HarmonyMethod(strictTranspiler));
            Require(_strictTranspilerSawOriginalBossNextItem,
                "Simulated HiroMod Priority.Normal transpiler did not see vanilla Rng.NextItem<EncounterModel> before ConfiguredEncounterDrawPatch ran.");
            Require((bool)bossMatchedProp.GetValue(null)! && (bool)bagsMatchedProp.GetValue(null)!,
                "ConfiguredEncounterDrawPatch must remain matched on ActModel.GenerateRooms after a non-destructive Priority.Normal transpiler.");

            var act = (Overgrowth)ModelDb.Act<Overgrowth>().ToMutable();
            act.GenerateRooms(new Rng(909), UnlockState.all);
            Require(act.BossEncounter != null,
                "ActModel.GenerateRooms produced a null BossEncounter with both Priority.Normal and Priority.Last transpilers active.");
        }
        finally
        {
            strictHarmony.UnpatchAll(strictHarmonyId);
        }
        Require((bool)bossMatchedProp.GetValue(null)! && (bool)bagsMatchedProp.GetValue(null)!,
            "ConfiguredEncounterDrawPatch flags should stay matched after unpatching the temporary Priority.Normal transpiler.");

        MethodInfo? installIsolated = typeof(STS2_ThingsInit).GetMethod(
            "InstallHarmonyPatchesIsolated",
            NonPublicStatic,
            binder: null,
            types: [typeof(Harmony), typeof(IEnumerable<Type>), typeof(Action<Type, Exception>)],
            modifiers: null);
        Require(installIsolated != null,
            "Missing STS2_ThingsInit.InstallHarmonyPatchesIsolated(Harmony, IEnumerable<Type>, Action<Type, Exception>).");

        const string isolatedHarmonyId = "ThingsConfigProbe.IsolatedPatchAll";
        var isolatedHarmony = new Harmony(isolatedHarmonyId);
        var capturedFailures = new List<(Type Type, Exception Exception)>();
        Action<Type, Exception> onError = (t, ex) => capturedFailures.Add((t, ex));
        try
        {
            int failedCount = (int)installIsolated!.Invoke(null, [
                isolatedHarmony,
                new[] { typeof(IsolatedThrowingDummyPatch), typeof(IsolatedValidDummyPatch) },
                onError,
            ])!;
            Require(failedCount == 1 && capturedFailures.Count == 1 && capturedFailures[0].Type == typeof(IsolatedThrowingDummyPatch),
                $"InstallHarmonyPatchesIsolated should report exactly 1 failure for IsolatedThrowingDummyPatch (failedCount={failedCount}, captured={capturedFailures.Count}).");
            int patchedValue = IsolatedPatchDummyTarget(10);
            Require(patchedValue == 52,
                $"InstallHarmonyPatchesIsolated stopped after a failing patch class instead of installing IsolatedValidDummyPatch (got {patchedValue}, expected 52).");
        }
        finally
        {
            isolatedHarmony.UnpatchAll(isolatedHarmonyId);
        }
        Require(IsolatedPatchDummyTarget(10) == 10,
            "Unpatching IsolatedValidDummyPatch did not restore IsolatedPatchDummyTarget.");
    }

    private static void VerifyZeroRvaMethodBodies()
    {
        // Regression (L3 / TheArchitect BadImageFormatException: Method has zero rva):
        // Every concrete IL method in STS2_Things.dll must have a valid readable MethodBody
        // and zero [UnsafeAccessor] zero-RVA extern stubs.
        Assembly asm = typeof(STS2_ThingsInit).Assembly;
        const BindingFlags AllDeclared =
            BindingFlags.DeclaredOnly | BindingFlags.Public | BindingFlags.NonPublic |
            BindingFlags.Instance | BindingFlags.Static;

        int checkedMethods = 0;
        foreach (Type type in AccessTools.GetTypesFromAssembly(asm))
        {
            IEnumerable<MethodBase> members = type.GetMethods(AllDeclared)
                .Cast<MethodBase>()
                .Concat(type.GetConstructors(AllDeclared));

            foreach (MethodBase m in members)
            {
                Require(!m.IsDefined(typeof(UnsafeAccessorAttribute), inherit: false),
                    $"Forbidden [UnsafeAccessor] zero-RVA stub found on {type.FullName}.{m.Name}.");

                if (m.IsAbstract ||
                    (m.MethodImplementationFlags & MethodImplAttributes.CodeTypeMask) != MethodImplAttributes.IL ||
                    (m.MethodImplementationFlags & MethodImplAttributes.InternalCall) != 0 ||
                    (m.Attributes & MethodAttributes.PinvokeImpl) != 0)
                {
                    continue;
                }

                MethodBody? body;
                try
                {
                    body = m.GetMethodBody();
                }
                catch (BadImageFormatException ex)
                {
                    throw new InvalidOperationException(
                        $"BugFixRegressions: Zero-RVA / unreadable IL body on {type.FullName}.{m.Name}: {ex.Message}",
                        ex);
                }

                Require(body != null,
                    $"Method {type.FullName}.{m.Name} returned null MethodBody (zero RVA).");
                checkedMethods++;
            }
        }

        Require(checkedMethods > 500,
            $"Zero-RVA PE scan checked unexpectedly few methods ({checkedMethods}).");
    }

    private static void VerifyConfigGalleryWrappingBounds(Node host)
    {
        // Regression (F2 dc0b9655 / v3.2.0):
        // Adding cards/relics into a single non-wrapping HBoxContainer pushed TabPanel0 / TabPanel2
        // far wider than ContentWidth (1120px), shoving switches and buttons off the right screen edge.
        Type submenuType = typeof(STS2_Things.UI.Config.NThingsSettingsSubmenu);
        float contentWidth = (float)submenuType.GetField("ContentWidth", NonPublicStatic)!.GetRawConstantValue()!;
        int cardsPerRow = (int)submenuType.GetField("CardsPerRow", NonPublicStatic)!.GetRawConstantValue()!;
        int relicsPerRow = (int)submenuType.GetField("RelicsPerRow", NonPublicStatic)!.GetRawConstantValue()!;
        Require(Math.Abs(contentWidth - 1120f) < 0.1f && cardsPerRow == 5 && relicsPerRow == 4,
            $"Unexpected NThingsSettingsSubmenu layout constants: ContentWidth={contentWidth}, CardsPerRow={cardsPerRow}, RelicsPerRow={relicsPerRow}.");

        var submenu = new STS2_Things.UI.Config.NThingsSettingsSubmenu
        {
            Visible = false,
            Size = new Vector2(1920f, 1080f),
        };
        MegaCrit.Sts2.Core.Nodes.NGame? syntheticGame = null;
        MegaCrit.Sts2.Core.Nodes.CommonUi.NInputManager? syntheticInput = null;
        MegaCrit.Sts2.Core.Nodes.CommonUi.NControllerManager? syntheticController = null;
        MegaCrit.Sts2.Core.Nodes.CommonUi.NHotkeyManager? syntheticHotkey = null;
        if (MegaCrit.Sts2.Core.Nodes.NGame.Instance is null)
        {
            syntheticGame = new MegaCrit.Sts2.Core.Nodes.NGame();
            syntheticInput = new MegaCrit.Sts2.Core.Nodes.CommonUi.NInputManager();
            syntheticController = new MegaCrit.Sts2.Core.Nodes.CommonUi.NControllerManager();
            syntheticHotkey = new MegaCrit.Sts2.Core.Nodes.CommonUi.NHotkeyManager();
            typeof(MegaCrit.Sts2.Core.Nodes.CommonUi.NInputManager)
                .GetProperty(nameof(MegaCrit.Sts2.Core.Nodes.CommonUi.NInputManager.ControllerManager))!
                .SetValue(syntheticInput, syntheticController);
            typeof(MegaCrit.Sts2.Core.Nodes.NGame)
                .GetProperty(nameof(MegaCrit.Sts2.Core.Nodes.NGame.InputManager))!
                .SetValue(syntheticGame, syntheticInput);
            typeof(MegaCrit.Sts2.Core.Nodes.NGame)
                .GetProperty(nameof(MegaCrit.Sts2.Core.Nodes.NGame.HotkeyManager))!
                .SetValue(syntheticGame, syntheticHotkey);
            typeof(MegaCrit.Sts2.Core.Nodes.NGame)
                .GetProperty(nameof(MegaCrit.Sts2.Core.Nodes.NGame.Instance))!
                .SetValue(null, syntheticGame);
        }

        host.AddChild(submenu);
        try
        {
            MethodInfo ensureTabBuilt = submenuType.GetMethod("EnsureTabBuilt", BindingFlags.NonPublic | BindingFlags.Instance)!;
            for (int tab = 0; tab < 4; tab++)
                ensureTabBuilt.Invoke(submenu, [tab]);

            var tabPanels = (List<VBoxContainer>)submenuType
                .GetField("_tabPanels", BindingFlags.NonPublic | BindingFlags.Instance)!
                .GetValue(submenu)!;
            Require(tabPanels.Count == 4, $"Expected 4 config tab panels, got {tabPanels.Count}.");

            for (int tab = 0; tab < tabPanels.Count; tab++)
            {
                float minWidth = tabPanels[tab].GetCombinedMinimumSize().X;
                Require(minWidth <= contentWidth + 1f,
                    $"Config TabPanel{tab} minimum width {minWidth:F1}px exceeded ContentWidth {contentWidth:F1}px.");
            }

            var cardsRows = tabPanels[0].FindChild("CardsRows", recursive: true, owned: false) as VBoxContainer;
            Require(cardsRows != null, "TabPanel0 is missing wrapped CardsRows container.");
            int expectedCardRows = (ThingsSettingsCatalog.Cards.Count + cardsPerRow - 1) / cardsPerRow;
            Require(cardsRows!.GetChildCount() == expectedCardRows,
                $"Expected {expectedCardRows} card rows for {ThingsSettingsCatalog.Cards.Count} cards, got {cardsRows.GetChildCount()}.");
            int totalCardTiles = 0;
            foreach (Node child in cardsRows.GetChildren())
            {
                Require(child is HBoxContainer row && row.GetChildCount() > 0 && row.GetChildCount() <= cardsPerRow,
                    $"Invalid wrapped card row '{child.Name}' ({child.GetType().Name}, children={child.GetChildCount()}).");
                totalCardTiles += child.GetChildCount();
            }
            Require(totalCardTiles == ThingsSettingsCatalog.Cards.Count,
                $"Expected {ThingsSettingsCatalog.Cards.Count} card tiles across CardsRows, got {totalCardTiles}.");

            var relicsRows = tabPanels[2].FindChild("RelicsGalleryRows", recursive: true, owned: false) as VBoxContainer;
            Require(relicsRows != null, "TabPanel2 is missing wrapped RelicsGalleryRows container.");
            int expectedRelicRows = (ThingsSettingsCatalog.Relics.Count + relicsPerRow - 1) / relicsPerRow;
            Require(relicsRows!.GetChildCount() == expectedRelicRows,
                $"Expected {expectedRelicRows} relic rows for {ThingsSettingsCatalog.Relics.Count} relics, got {relicsRows.GetChildCount()}.");
            int totalRelicTiles = 0;
            foreach (Node child in relicsRows.GetChildren())
            {
                Require(child is HBoxContainer row && row.GetChildCount() > 0 && row.GetChildCount() <= relicsPerRow,
                    $"Invalid wrapped relic row '{child.Name}' ({child.GetType().Name}, children={child.GetChildCount()}).");
                totalRelicTiles += child.GetChildCount();
            }
            Require(totalRelicTiles == ThingsSettingsCatalog.Relics.Count,
                $"Expected {ThingsSettingsCatalog.Relics.Count} relic tiles across RelicsGalleryRows, got {totalRelicTiles}.");
        }
        finally
        {
            submenu.Free();
            if (syntheticGame != null)
            {
                typeof(MegaCrit.Sts2.Core.Nodes.NGame)
                    .GetProperty(nameof(MegaCrit.Sts2.Core.Nodes.NGame.Instance))!
                    .SetValue(null, null);
                syntheticHotkey?.Free();
                syntheticController?.Free();
                syntheticInput?.Free();
                syntheticGame.Free();
            }
        }
    }

    private static void VerifyDeckSelectionEmptyCancelAndPreviewGuards(Node host)
    {
        // Regression (v3.2.2, F2 27d74fbb):
        // Vanilla NDeck{Card,Enchant,Transform,Upgrade}SelectScreen.CancelSelection calls _selectedCards.Last()
        // without checking Count > 0, throwing InvalidOperationException on empty preview cancel or duplicate cancel.
        // Also NDeckEnchantSelectScreen.PreviewSelection() must block 0-card previews even when MinSelect == 0.
        MegaCrit.Sts2.Core.Nodes.NGame? syntheticGame = null;
        MegaCrit.Sts2.Core.Nodes.CommonUi.NInputManager? syntheticInput = null;
        MegaCrit.Sts2.Core.Nodes.CommonUi.NControllerManager? syntheticController = null;
        MegaCrit.Sts2.Core.Nodes.CommonUi.NHotkeyManager? syntheticHotkey = null;
        var root = new Node { Name = "DeckSelectGuardProbeRoot" };
        host.AddChild(root);

        static void SetField(object target, string fieldName, object? value)
        {
            FieldInfo field = AccessTools.Field(target.GetType(), fieldName)
                ?? throw new InvalidOperationException($"Missing field {target.GetType().Name}.{fieldName}");
            field.SetValue(target, value);
        }

        static bool IsButtonEnabled(MegaCrit.Sts2.Core.Nodes.GodotExtensions.NClickableControl btn) =>
            (bool)(AccessTools.Field(typeof(MegaCrit.Sts2.Core.Nodes.GodotExtensions.NClickableControl), "_isEnabled")!
                .GetValue(btn)!);

        MegaCrit.Sts2.Core.Nodes.CommonUi.NBackButton MakeBack(bool startEnabled)
        {
            var btn = new MegaCrit.Sts2.Core.Nodes.CommonUi.NBackButton();
            btn.AddChild(new Control { Name = "Outline" });
            btn.AddChild(new Control { Name = "Image" });
            root.AddChild(btn);
            if (startEnabled) btn.Enable(); else btn.Disable();
            return btn;
        }

        MegaCrit.Sts2.Core.Nodes.CommonUi.NConfirmButton MakeConfirm(bool startEnabled)
        {
            var btn = new MegaCrit.Sts2.Core.Nodes.CommonUi.NConfirmButton();
            btn.AddChild(new Control { Name = "Outline" });
            btn.AddChild(new Control { Name = "Image" });
            root.AddChild(btn);
            if (startEnabled) btn.Enable(); else btn.Disable();
            return btn;
        }

        var detachedNodes = new List<Node>();

        MegaCrit.Sts2.Core.Nodes.Cards.NCardGrid MakeGrid()
        {
            var grid = new MegaCrit.Sts2.Core.Nodes.Cards.NCardGrid
            {
                FocusBehaviorRecursive = Control.FocusBehaviorRecursiveEnum.Disabled
            };
            grid.SetCanScroll(false);
            detachedNodes.Add(grid);
            return grid;
        }

        try
        {
            if (MegaCrit.Sts2.Core.Nodes.NGame.Instance is null)
            {
                syntheticGame = new MegaCrit.Sts2.Core.Nodes.NGame();
                syntheticInput = new MegaCrit.Sts2.Core.Nodes.CommonUi.NInputManager();
                syntheticController = new MegaCrit.Sts2.Core.Nodes.CommonUi.NControllerManager();
                syntheticHotkey = new MegaCrit.Sts2.Core.Nodes.CommonUi.NHotkeyManager();
                typeof(MegaCrit.Sts2.Core.Nodes.CommonUi.NInputManager)
                    .GetProperty(nameof(MegaCrit.Sts2.Core.Nodes.CommonUi.NInputManager.ControllerManager))!
                    .SetValue(syntheticInput, syntheticController);
                typeof(MegaCrit.Sts2.Core.Nodes.NGame)
                    .GetProperty(nameof(MegaCrit.Sts2.Core.Nodes.NGame.InputManager))!
                    .SetValue(syntheticGame, syntheticInput);
                typeof(MegaCrit.Sts2.Core.Nodes.NGame)
                    .GetProperty(nameof(MegaCrit.Sts2.Core.Nodes.NGame.HotkeyManager))!
                    .SetValue(syntheticGame, syntheticHotkey);
                typeof(MegaCrit.Sts2.Core.Nodes.NGame)
                    .GetProperty(nameof(MegaCrit.Sts2.Core.Nodes.NGame.Instance))!
                    .SetValue(null, syntheticGame);
            }

            // 1) NDeckEnchantSelectScreen: empty preview blocked (even when MinSelect == 0) + single/multi empty cancel safe.
            {
                var screen = new MegaCrit.Sts2.Core.Nodes.Screens.CardSelection.NDeckEnchantSelectScreen();
                var grid = MakeGrid();
                var singleContainer = new Control { Visible = true, MouseFilter = Control.MouseFilterEnum.Stop };
                var multiContainer = new Control { Visible = true, MouseFilter = Control.MouseFilterEnum.Stop };
                var multiPreview = new Control();
                var dummyPreviewChild = new Control();
                multiPreview.AddChild(dummyPreviewChild);
                root.AddChild(singleContainer);
                root.AddChild(multiContainer);
                root.AddChild(multiPreview);
                var singleCancel = MakeBack(true);
                var singleConfirm = MakeConfirm(true);
                var multiCancel = MakeBack(true);
                var multiConfirm = MakeConfirm(true);
                var mainConfirm = MakeConfirm(true);
                var closeBtn = MakeBack(false);

                SetField(screen, "_grid", grid);
                SetField(screen, "_selectedCards", new HashSet<CardModel>());
                SetField(screen, "_enchantSinglePreviewContainer", singleContainer);
                SetField(screen, "_singlePreviewCancelButton", singleCancel);
                SetField(screen, "_singlePreviewConfirmButton", singleConfirm);
                SetField(screen, "_enchantMultiPreviewContainer", multiContainer);
                SetField(screen, "_multiPreview", multiPreview);
                SetField(screen, "_multiPreviewCancelButton", multiCancel);
                SetField(screen, "_multiPreviewConfirmButton", multiConfirm);
                SetField(screen, "_confirmButton", mainConfirm);
                SetField(screen, "_closeButton", closeBtn);

                // 1a) Single-selection empty CancelSelection + MinSelect == 0 PreviewSelection block
                var singlePrefs = new MegaCrit.Sts2.Core.CardSelection.CardSelectorPrefs(
                    new MegaCrit.Sts2.Core.Localization.LocString("card_selection", "ENCHANT"), 0, 1) { Cancelable = true };
                SetField(screen, "_prefs", singlePrefs);

                MethodInfo cancelMethod = AccessTools.Method(typeof(MegaCrit.Sts2.Core.Nodes.Screens.CardSelection.NDeckEnchantSelectScreen), "CancelSelection")!;
                cancelMethod.Invoke(screen, [null]);
                Require(!singleContainer.Visible && singleContainer.MouseFilter == Control.MouseFilterEnum.Ignore,
                    "NDeckEnchantSelectScreen empty single cancel did not hide single preview container.");
                Require(!IsButtonEnabled(singleCancel) && !IsButtonEnabled(singleConfirm),
                    "NDeckEnchantSelectScreen empty single cancel did not disable single preview buttons.");
                Require(IsButtonEnabled(closeBtn),
                    "NDeckEnchantSelectScreen empty single cancel did not re-enable close button.");
                Require(grid.FocusBehaviorRecursive == Control.FocusBehaviorRecursiveEnum.Inherited,
                    "NDeckEnchantSelectScreen empty single cancel did not restore grid focus.");

                MethodInfo previewMethod = AccessTools.Method(typeof(MegaCrit.Sts2.Core.Nodes.Screens.CardSelection.NDeckEnchantSelectScreen), "PreviewSelection", Type.EmptyTypes)!;
                previewMethod.Invoke(screen, null);
                Require(!singleContainer.Visible,
                    "NDeckEnchantSelectScreen.PreviewSelection() must block 0-card preview even when MinSelect == 0.");

                // 1b) Multi-selection empty CancelSelection
                grid.FocusBehaviorRecursive = Control.FocusBehaviorRecursiveEnum.Disabled;
                closeBtn.Disable();
                var multiPrefs = new MegaCrit.Sts2.Core.CardSelection.CardSelectorPrefs(
                    new MegaCrit.Sts2.Core.Localization.LocString("card_selection", "ENCHANT"), 1, 2) { Cancelable = true };
                SetField(screen, "_prefs", multiPrefs);
                cancelMethod.Invoke(screen, [null]);
                Require(!multiContainer.Visible && multiContainer.MouseFilter == Control.MouseFilterEnum.Ignore,
                    "NDeckEnchantSelectScreen empty multi cancel did not hide multi preview container.");
                Require(dummyPreviewChild.IsQueuedForDeletion(),
                    "NDeckEnchantSelectScreen empty multi cancel did not queue-free multi preview children.");
                Require(!IsButtonEnabled(multiCancel) && !IsButtonEnabled(multiConfirm) && !IsButtonEnabled(mainConfirm),
                    "NDeckEnchantSelectScreen empty multi cancel did not disable preview and confirm buttons.");
                Require(IsButtonEnabled(closeBtn),
                    "NDeckEnchantSelectScreen empty multi cancel did not re-enable close button.");
                screen.Free();
            }

            // 2) NDeckCardSelectScreen empty CancelSelection (e.g. MinSelect == 0 preview cancel or double cancel)
            {
                var screen = new MegaCrit.Sts2.Core.Nodes.Screens.CardSelection.NDeckCardSelectScreen();
                var grid = MakeGrid();
                var previewContainer = new Control { Visible = true, MouseFilter = Control.MouseFilterEnum.Stop };
                var previewCards = new Control();
                var dummyChild = new Control();
                previewCards.AddChild(dummyChild);
                root.AddChild(previewContainer);
                root.AddChild(previewCards);
                var cancelBtn = MakeBack(true);
                var confirmBtn = MakeConfirm(true);
                var mainConfirm = MakeConfirm(false);
                var closeBtn = MakeBack(false);

                SetField(screen, "_grid", grid);
                SetField(screen, "_selectedCards", new HashSet<CardModel>());
                SetField(screen, "_previewContainer", previewContainer);
                SetField(screen, "_previewCards", previewCards);
                SetField(screen, "_previewCancelButton", cancelBtn);
                SetField(screen, "_previewConfirmButton", confirmBtn);
                SetField(screen, "_confirmButton", mainConfirm);
                SetField(screen, "_closeButton", closeBtn);
                SetField(screen, "_prefs", new MegaCrit.Sts2.Core.CardSelection.CardSelectorPrefs(
                    new MegaCrit.Sts2.Core.Localization.LocString("card_selection", "CHOOSE_CARD"), 0, 2) { Cancelable = true });

                AccessTools.Method(typeof(MegaCrit.Sts2.Core.Nodes.Screens.CardSelection.NDeckCardSelectScreen), "CancelSelection")!
                    .Invoke(screen, [null]);
                Require(!previewContainer.Visible && previewContainer.MouseFilter == Control.MouseFilterEnum.Ignore,
                    "NDeckCardSelectScreen empty cancel did not hide preview container.");
                Require(dummyChild.IsQueuedForDeletion(),
                    "NDeckCardSelectScreen empty cancel did not queue-free preview cards.");
                Require(!IsButtonEnabled(cancelBtn) && !IsButtonEnabled(confirmBtn) && IsButtonEnabled(closeBtn),
                    "NDeckCardSelectScreen empty cancel left buttons in wrong enabled state.");
                Require(grid.FocusBehaviorRecursive == Control.FocusBehaviorRecursiveEnum.Inherited,
                    "NDeckCardSelectScreen empty cancel did not restore grid focus.");
                screen.Free();
            }

            // 3) NDeckTransformSelectScreen empty CancelSelection
            {
                var screen = new MegaCrit.Sts2.Core.Nodes.Screens.CardSelection.NDeckTransformSelectScreen();
                var grid = MakeGrid();
                var previewContainer = new Control { Visible = true, MouseFilter = Control.MouseFilterEnum.Stop };
                var transformPreview = new MegaCrit.Sts2.Core.Nodes.Cards.NTransformPreview();
                detachedNodes.Add(transformPreview);
                var cts = new System.Threading.CancellationTokenSource();
                SetField(transformPreview, "_cancelTokenSource", cts);
                root.AddChild(previewContainer);
                var cancelBtn = MakeBack(true);
                var confirmBtn = MakeConfirm(true);
                var mainConfirm = MakeConfirm(true);
                var closeBtn = MakeBack(false);

                SetField(screen, "_grid", grid);
                SetField(screen, "_selectedCards", new HashSet<CardModel>());
                SetField(screen, "_previewContainer", previewContainer);
                SetField(screen, "_transformPreview", transformPreview);
                SetField(screen, "_previewCancelButton", cancelBtn);
                SetField(screen, "_previewConfirmButton", confirmBtn);
                SetField(screen, "_confirmButton", mainConfirm);
                SetField(screen, "_closeButton", closeBtn);
                SetField(screen, "_prefs", new MegaCrit.Sts2.Core.CardSelection.CardSelectorPrefs(
                    new MegaCrit.Sts2.Core.Localization.LocString("card_selection", "TRANSFORM"), 1, 2) { Cancelable = true });

                AccessTools.Method(typeof(MegaCrit.Sts2.Core.Nodes.Screens.CardSelection.NDeckTransformSelectScreen), "CancelSelection")!
                    .Invoke(screen, [null]);
                Require(!previewContainer.Visible && previewContainer.MouseFilter == Control.MouseFilterEnum.Ignore,
                    "NDeckTransformSelectScreen empty cancel did not hide preview container.");
                Require(cts.IsCancellationRequested,
                    "NDeckTransformSelectScreen empty cancel did not uninitialize transform preview.");
                Require(!IsButtonEnabled(cancelBtn) && !IsButtonEnabled(confirmBtn) && !IsButtonEnabled(mainConfirm) && IsButtonEnabled(closeBtn),
                    "NDeckTransformSelectScreen empty cancel left buttons in wrong enabled state.");
                SetField(transformPreview, "_cancelTokenSource", null);
                cts.Dispose();
                screen.Free();
            }

            // 4) NDeckUpgradeSelectScreen empty CancelSelection (single & multi)
            {
                var screen = new MegaCrit.Sts2.Core.Nodes.Screens.CardSelection.NDeckUpgradeSelectScreen();
                var grid = MakeGrid();
                var singleContainer = new Control { Visible = true, MouseFilter = Control.MouseFilterEnum.Stop };
                var multiContainer = new Control { Visible = true, MouseFilter = Control.MouseFilterEnum.Stop };
                var multiPreview = new Control();
                var dummyChild = new Control();
                multiPreview.AddChild(dummyChild);
                root.AddChild(singleContainer);
                root.AddChild(multiContainer);
                root.AddChild(multiPreview);
                var singleCancel = MakeBack(true);
                var singleConfirm = MakeConfirm(true);
                var multiCancel = MakeBack(true);
                var multiConfirm = MakeConfirm(true);
                var closeBtn = MakeBack(false);

                SetField(screen, "_grid", grid);
                SetField(screen, "_selectedCards", new HashSet<CardModel>());
                SetField(screen, "_upgradeSinglePreviewContainer", singleContainer);
                SetField(screen, "_singlePreviewCancelButton", singleCancel);
                SetField(screen, "_singlePreviewConfirmButton", singleConfirm);
                SetField(screen, "_upgradeMultiPreviewContainer", multiContainer);
                SetField(screen, "_multiPreview", multiPreview);
                SetField(screen, "_multiPreviewCancelButton", multiCancel);
                SetField(screen, "_multiPreviewConfirmButton", multiConfirm);
                SetField(screen, "_closeButton", closeBtn);

                MethodInfo cancelMethod = AccessTools.Method(typeof(MegaCrit.Sts2.Core.Nodes.Screens.CardSelection.NDeckUpgradeSelectScreen), "CancelSelection")!;

                SetField(screen, "_prefs", new MegaCrit.Sts2.Core.CardSelection.CardSelectorPrefs(
                    new MegaCrit.Sts2.Core.Localization.LocString("card_selection", "UPGRADE"), 1, 1) { Cancelable = true });
                cancelMethod.Invoke(screen, [null]);
                Require(!singleContainer.Visible && !IsButtonEnabled(singleCancel) && !IsButtonEnabled(singleConfirm) && IsButtonEnabled(closeBtn),
                    "NDeckUpgradeSelectScreen empty single cancel did not cleanly reset state.");

                grid.FocusBehaviorRecursive = Control.FocusBehaviorRecursiveEnum.Disabled;
                closeBtn.Disable();
                SetField(screen, "_prefs", new MegaCrit.Sts2.Core.CardSelection.CardSelectorPrefs(
                    new MegaCrit.Sts2.Core.Localization.LocString("card_selection", "UPGRADE"), 1, 2) { Cancelable = true });
                cancelMethod.Invoke(screen, [null]);
                Require(!multiContainer.Visible && dummyChild.IsQueuedForDeletion() && !IsButtonEnabled(multiCancel) && !IsButtonEnabled(multiConfirm) && IsButtonEnabled(closeBtn),
                    "NDeckUpgradeSelectScreen empty multi cancel did not cleanly reset state.");
                screen.Free();
            }
        }
        finally
        {
            foreach (Node detached in detachedNodes)
            {
                if (GodotObject.IsInstanceValid(detached))
                    detached.Free();
            }
            root.Free();
            if (syntheticGame != null)
            {
                typeof(MegaCrit.Sts2.Core.Nodes.NGame)
                    .GetProperty(nameof(MegaCrit.Sts2.Core.Nodes.NGame.Instance))!
                    .SetValue(null, null);
                syntheticHotkey?.Free();
                syntheticController?.Free();
                syntheticInput?.Free();
                syntheticGame.Free();
            }
        }
    }

    private static Task SimulatedSayaAfterModifyingDamageWrapper(
        IRunState runState,
        ICombatState? combatState,
        CardModel? cardSource,
        IEnumerable<AbstractModel> modifiers)
        => Hook.AfterModifyingDamageAmount(runState, combatState, cardSource, modifiers);

    private static Task SimulatedTotalRewriteBeforeDamageReceivedWrapper(
        PlayerChoiceContext choiceContext,
        IRunState runState,
        ICombatState? combatState,
        Creature target,
        decimal amount,
        ValueProp props,
        Creature? dealer,
        CardModel? cardSource)
        => Hook.BeforeDamageReceived(choiceContext, runState, combatState, target, amount, props, dealer, cardSource);

    private static IEnumerable<CodeInstruction> SimulatedSayaDamageTranspiler(IEnumerable<CodeInstruction> instructions)
    {
        MethodInfo vanillaAfterModify = AccessTools.Method(
            typeof(Hook),
            nameof(Hook.AfterModifyingDamageAmount),
            [typeof(IRunState), typeof(ICombatState), typeof(CardModel), typeof(IEnumerable<AbstractModel>)])!;
        MethodInfo wrapper = typeof(BugFixRegressions).GetMethod(nameof(SimulatedSayaAfterModifyingDamageWrapper), NonPublicStatic)!;
        foreach (CodeInstruction ci in instructions)
        {
            if ((ci.opcode == OpCodes.Call || ci.opcode == OpCodes.Callvirt) &&
                ci.operand is MethodInfo called && called == vanillaAfterModify)
            {
                yield return new CodeInstruction(OpCodes.Call, wrapper).MoveLabelsFrom(ci).MoveBlocksFrom(ci);
                continue;
            }
            yield return ci;
        }
    }

    private static IEnumerable<CodeInstruction> SimulatedBothHooksReplacedDamageTranspiler(IEnumerable<CodeInstruction> instructions)
    {
        MethodInfo vanillaBeforeDamage = AccessTools.Method(
            typeof(Hook),
            nameof(Hook.BeforeDamageReceived),
            [
                typeof(PlayerChoiceContext), typeof(IRunState), typeof(ICombatState),
                typeof(Creature), typeof(decimal), typeof(ValueProp), typeof(Creature), typeof(CardModel),
            ])!;
        MethodInfo wrapper = typeof(BugFixRegressions).GetMethod(nameof(SimulatedTotalRewriteBeforeDamageReceivedWrapper), NonPublicStatic)!;
        foreach (CodeInstruction ci in SimulatedSayaDamageTranspiler(instructions))
        {
            if ((ci.opcode == OpCodes.Call || ci.opcode == OpCodes.Callvirt) &&
                ci.operand is MethodInfo called && called == vanillaBeforeDamage)
            {
                yield return new CodeInstruction(OpCodes.Call, wrapper).MoveLabelsFrom(ci).MoveBlocksFrom(ci);
                continue;
            }
            yield return ci;
        }
    }

    private static void VerifyPorcelainSealTranspilerCoexistenceAndFallback()
    {
        // Regression (8c8d6d2a / figure_Saya transpiler conflict on CreatureCmd.<Damage>d__*.MoveNext):
        // 1) On clean vanilla IL, PorcelainSealCreatureCmdDamageMoveNextPatch matches Hook.AfterModifyingDamageAmount.
        // 2) When a Priority.Normal third-party transpiler replaces Hook.AfterModifyingDamageAmount,
        //    PorcelainSealCreatureCmdDamageMoveNextPatch falls back cleanly to Hook.BeforeDamageReceived without throwing.
        // 3) When BOTH anchors are replaced, transpiler skips cleanly without throwing and
        //    PorcelainSealBeforeDamageReceivedFallbackPatch Postfix remains registered on Hook.BeforeDamageReceived.
        Assembly asm = typeof(STS2_ThingsInit).Assembly;
        Type patchType = asm.GetType("STS2_Things.Hooks.PorcelainSealCreatureCmdDamageMoveNextPatch", throwOnError: true)!;
        Type fallbackPatchType = asm.GetType("STS2_Things.Hooks.PorcelainSealBeforeDamageReceivedFallbackPatch", throwOnError: true)!;
        PropertyInfo installedProp = patchType.GetProperty("IsTranspilerInstalled", NonPublicStatic)!;
        PropertyInfo anchorProp = patchType.GetProperty("MatchedAnchorName", NonPublicStatic)!;
        MethodInfo targetMethodResolver = patchType.GetMethod("TargetMethod", NonPublicStatic)!;
        MethodBase moveNext = (MethodBase)targetMethodResolver.Invoke(null, null)!;

        Require((bool)installedProp.GetValue(null)! && (string)anchorProp.GetValue(null)! == nameof(Hook.AfterModifyingDamageAmount),
            $"Expected PorcelainSeal transpiler matched on AfterModifyingDamageAmount initially, got installed={installedProp.GetValue(null)}, anchor={anchorProp.GetValue(null)}.");

        MethodInfo hookBeforeDamage = AccessTools.Method(typeof(Hook), nameof(Hook.BeforeDamageReceived))!;
        Patches? hookPatches = Harmony.GetPatchInfo(hookBeforeDamage);
        Require(hookPatches != null && hookPatches.Postfixes.Any(p => p.PatchMethod.DeclaringType == fallbackPatchType),
            "PorcelainSealBeforeDamageReceivedFallbackPatch Postfix must be registered on Hook.BeforeDamageReceived.");

        const string sayaSimId = "ThingsConfigProbe.SimulatedSayaDamageTranspiler";
        var simHarmony = new Harmony(sayaSimId);
        try
        {
            MethodInfo sayaTranspiler = typeof(BugFixRegressions).GetMethod(nameof(SimulatedSayaDamageTranspiler), NonPublicStatic)!;
            simHarmony.Patch(moveNext, transpiler: new HarmonyMethod(sayaTranspiler));
            Require((bool)installedProp.GetValue(null)! && (string)anchorProp.GetValue(null)! == nameof(Hook.BeforeDamageReceived),
                $"Expected secondary BeforeDamageReceived anchor under simulated figure_Saya transpiler, got installed={installedProp.GetValue(null)}, anchor={anchorProp.GetValue(null)}.");

            simHarmony.UnpatchAll(sayaSimId);
            MethodInfo bothTranspiler = typeof(BugFixRegressions).GetMethod(nameof(SimulatedBothHooksReplacedDamageTranspiler), NonPublicStatic)!;
            simHarmony.Patch(moveNext, transpiler: new HarmonyMethod(bothTranspiler));
            Require(!(bool)installedProp.GetValue(null)! && (string)anchorProp.GetValue(null)! == "none",
                $"Expected non-throwing fallback mode when both anchors are replaced, got installed={installedProp.GetValue(null)}, anchor={anchorProp.GetValue(null)}.");
        }
        finally
        {
            simHarmony.UnpatchAll(sayaSimId);
        }

        Require((bool)installedProp.GetValue(null)! && (string)anchorProp.GetValue(null)! == nameof(Hook.AfterModifyingDamageAmount),
            $"Expected PorcelainSeal transpiler to restore AfterModifyingDamageAmount after unpatching, got installed={installedProp.GetValue(null)}, anchor={anchorProp.GetValue(null)}.");
    }

    private static Type FindModType(Assembly asm, string simpleName)
    {
        return asm.GetType("STS2_Things.Hooks." + simpleName, throwOnError: false)
            ?? asm.GetTypes().Single(t => string.Equals(t.Name, simpleName, StringComparison.Ordinal));
    }

    private static (bool ContinueOriginal, Variant Result, object? State) InvokeVariantGuardPrefix(
        MethodInfo prefix,
        string? path = null,
        string? atlasName = null)
    {
        ParameterInfo[] parameters = prefix.GetParameters();
        object?[] args = new object?[parameters.Length];
        int resultIndex = -1;
        int stateIndex = -1;

        for (int i = 0; i < parameters.Length; i++)
        {
            ParameterInfo p = parameters[i];
            Type effectiveType = p.ParameterType.IsByRef ? p.ParameterType.GetElementType()! : p.ParameterType;
            switch (p.Name)
            {
                case "path":
                case "originalPath":
                    args[i] = path ?? string.Empty;
                    break;
                case "atlasName":
                    args[i] = atlasName ?? string.Empty;
                    break;
                case "useSubThreads":
                    args[i] = false;
                    break;
                case "cacheMode":
                    args[i] = (int)ResourceLoader.CacheMode.Reuse;
                    break;
                case "__result":
                    args[i] = default(Variant);
                    resultIndex = i;
                    break;
                case "__state":
                    args[i] = effectiveType.IsValueType ? Activator.CreateInstance(effectiveType) : null;
                    stateIndex = i;
                    break;
                default:
                    if (effectiveType == typeof(string))
                        args[i] = path ?? atlasName ?? string.Empty;
                    else
                        args[i] = effectiveType.IsValueType ? Activator.CreateInstance(effectiveType) : null;
                    break;
            }
        }

        bool continueOriginal = (bool)prefix.Invoke(null, args)!;
        Variant result = resultIndex >= 0 && args[resultIndex] is Variant v ? v : default;
        object? state = stateIndex >= 0 ? args[stateIndex] : null;
        return (continueOriginal, result, state);
    }

    private static void InvokeGuardFinalizer(MethodInfo finalizer, object? state)
    {
        ParameterInfo[] parameters = finalizer.GetParameters();
        object?[] args = new object?[parameters.Length];
        for (int i = 0; i < parameters.Length; i++)
        {
            ParameterInfo p = parameters[i];
            Type effectiveType = p.ParameterType.IsByRef ? p.ParameterType.GetElementType()! : p.ParameterType;
            if (p.Name == "__state" && state != null && effectiveType.IsInstanceOfType(state))
                args[i] = state;
            else
                args[i] = effectiveType.IsValueType ? Activator.CreateInstance(effectiveType) : null;
        }

        finalizer.Invoke(null, args);
    }

    private static void VerifyAtlasFallbackReentrancyGuard()
    {
        // Regression (Android STS2Mobile & F2 AtlasResourceLoader re-entrancy loops):
        // 1) AtlasFallbackReentrancyGuardPatch caps recursive LoadFallback loops cleanly to null while preserving normal loads.
        // 2) AtlasResourceLoaderLoadReentrancyGuardPatch caps recursive _Load loops cleanly to Error.FileNotFound (7L)
        //    while serving already-loaded vanilla atlas sprites directly and always unwinding _loadDepth to 0.
        // 3) AtlasMissingTextureCacheAndGuardPatch caches missing placeholder textures and caps recursive
        //    GetMissingTexture loops cleanly to Error.FileNotFound (7L).
        Assembly asm = typeof(STS2_ThingsInit).Assembly;
        Type guardType = FindModType(asm, "AtlasFallbackReentrancyGuardPatch");
        FieldInfo depthField = guardType.GetField("_depth", NonPublicStatic)!;
        FieldInfo? maxFallbackDepthField = guardType.GetField(
            "MaxDepth",
            BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Static);
        int maxFallbackDepth = maxFallbackDepthField != null ? Convert.ToInt32(maxFallbackDepthField.GetValue(null)) : 2;
        MethodInfo loadFallback = AccessTools.Method(typeof(AtlasResourceLoader), "LoadFallback", [typeof(string), typeof(string)])!;

        int savedDepth = (int)depthField.GetValue(null)!;
        try
        {
            depthField.SetValue(null, maxFallbackDepth);
            object? blocked = loadFallback.Invoke(null, ["potion_atlas", "things_porcelain_seal"]);
            Require(blocked == null,
                $"AtlasFallbackReentrancyGuardPatch must short-circuit recursive LoadFallback to null at depth>={maxFallbackDepth}, got {blocked?.GetType().FullName}.");
            Require((int)depthField.GetValue(null)! == maxFallbackDepth,
                $"AtlasFallbackReentrancyGuardPatch must not corrupt depth on short-circuit, got {depthField.GetValue(null)}.");

            depthField.SetValue(null, 0);
            object? loaded = loadFallback.Invoke(null, ["potion_atlas", "things_porcelain_seal"]);
            Require(loaded is Texture2D,
                $"AtlasFallbackReentrancyGuardPatch must still allow normal LoadFallback texture loading, got {loaded?.GetType().FullName ?? "<null>"}.");
            Require((int)depthField.GetValue(null)! == 0,
                $"AtlasFallbackReentrancyGuardPatch must unwind depth back to 0 after normal LoadFallback, got {depthField.GetValue(null)}.");
        }
        finally
        {
            depthField.SetValue(null, savedDepth);
        }

        // 2) AtlasResourceLoaderLoadReentrancyGuardPatch on AtlasResourceLoader._Load
        Type loadGuardType = FindModType(asm, "AtlasResourceLoaderLoadReentrancyGuardPatch");
        MethodInfo loadMethod = AccessTools.Method(
            typeof(AtlasResourceLoader),
            nameof(AtlasResourceLoader._Load),
            [typeof(string), typeof(string), typeof(bool), typeof(int)])!;
        Patches? loadPatches = Harmony.GetPatchInfo(loadMethod);
        Require(loadPatches != null && loadPatches.Prefixes.Any(p => p.PatchMethod.DeclaringType == loadGuardType),
            "AtlasResourceLoaderLoadReentrancyGuardPatch Prefix must be patched on AtlasResourceLoader._Load.");
        Require(loadPatches!.Finalizers.Any(p => p.PatchMethod.DeclaringType == loadGuardType),
            "AtlasResourceLoaderLoadReentrancyGuardPatch Finalizer must be patched on AtlasResourceLoader._Load.");

        MethodInfo loadPrefix = loadPatches.Prefixes.Single(p => p.PatchMethod.DeclaringType == loadGuardType).PatchMethod;
        MethodInfo loadFinalizer = loadPatches.Finalizers.Single(p => p.PatchMethod.DeclaringType == loadGuardType).PatchMethod;
        FieldInfo loadDepthField = loadGuardType.GetField("_loadDepth", NonPublicStatic)
            ?? throw new InvalidOperationException("Missing _loadDepth field on AtlasResourceLoaderLoadReentrancyGuardPatch.");
        FieldInfo? maxLoadDepthField = loadGuardType.GetField(
            "MaxLoadDepth",
            BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Static);
        int maxLoadDepth = maxLoadDepthField != null ? Convert.ToInt32(maxLoadDepthField.GetValue(null)) : 1;
        Require(maxLoadDepth == 1,
            $"Expected AtlasResourceLoaderLoadReentrancyGuardPatch.MaxLoadDepth == 1, got {maxLoadDepth}.");

        int savedLoadDepth = (int)loadDepthField.GetValue(null)!;
        bool loadedTempPotionAtlas = false;
        AtlasTexture? createdAtlasTex = null;
        try
        {
            // Re-entrant _Load for a missing mod sprite short-circuits to Error.FileNotFound (7L).
            loadDepthField.SetValue(null, maxLoadDepth);
            const string missingModSpritePath = "res://images/atlases/relic_atlas.sprites/things_nonexistent_reentrant_probe.tres";
            var (contMissing, resMissing, stateMissing) = InvokeVariantGuardPrefix(loadPrefix, path: missingModSpritePath);
            Require(!contMissing,
                "AtlasResourceLoaderLoadReentrancyGuardPatch Prefix must return false at _loadDepth >= MaxLoadDepth for missing mod sprite.");
            Require(resMissing.VariantType == Variant.Type.Int && resMissing.AsInt64() == (long)Godot.Error.FileNotFound,
                $"AtlasResourceLoaderLoadReentrancyGuardPatch Prefix must set __result to 7L (Error.FileNotFound), got {resMissing.VariantType}:{resMissing}.");
            InvokeGuardFinalizer(loadFinalizer, stateMissing);
            Require((int)loadDepthField.GetValue(null)! == maxLoadDepth,
                $"AtlasResourceLoaderLoadReentrancyGuardPatch must not corrupt _loadDepth on short-circuit, got {loadDepthField.GetValue(null)}.");

            // Re-entrant _Load for an already atlas-loaded vanilla sprite returns its AtlasTexture without entering LoadFallback/GetMissingTexture.
            if (!AtlasManager.IsAtlasLoaded("potion_atlas") &&
                Godot.FileAccess.FileExists("res://images/atlases/potion_atlas.tpsheet"))
            {
                AtlasManager.LoadAtlas("potion_atlas");
                loadedTempPotionAtlas = AtlasManager.IsAtlasLoaded("potion_atlas");
            }

            if (AtlasManager.IsAtlasLoaded("potion_atlas"))
            {
                PotionModel? vanillaPotion = ModelDb.AllPotions.FirstOrDefault(
                    p => p is not ThingsPotionModel &&
                         AtlasManager.HasSprite("potion_atlas", p.Id.Entry.ToLowerInvariant()));
                if (vanillaPotion != null)
                {
                    string vanillaPath = $"res://images/atlases/potion_atlas.sprites/{vanillaPotion.Id.Entry.ToLowerInvariant()}.tres";
                    var (contVanilla, resVanilla, stateVanilla) = InvokeVariantGuardPrefix(loadPrefix, path: vanillaPath);
                    createdAtlasTex = resVanilla.VariantType == Variant.Type.Object
                        ? resVanilla.AsGodotObject() as AtlasTexture
                        : null;
                    Require(!contVanilla && createdAtlasTex != null,
                        $"AtlasResourceLoaderLoadReentrancyGuardPatch Prefix must return loaded vanilla AtlasTexture for {vanillaPath} without entering LoadFallback/GetMissingTexture (cont={contVanilla}, type={resVanilla.VariantType}).");
                    InvokeGuardFinalizer(loadFinalizer, stateVanilla);
                    Require((int)loadDepthField.GetValue(null)! == maxLoadDepth,
                        $"AtlasResourceLoaderLoadReentrancyGuardPatch must not corrupt _loadDepth when serving cached vanilla sprite, got {loadDepthField.GetValue(null)}.");
                }
            }

            // Normal _Load entry increments _loadDepth to 1 and Finalizer always unwinds back to 0.
            loadDepthField.SetValue(null, 0);
            const string modPotionSpritePath = "res://images/atlases/potion_atlas.sprites/things_porcelain_seal.tres";
            var (contNormal, _, stateNormal) = InvokeVariantGuardPrefix(loadPrefix, path: modPotionSpritePath);
            Require(contNormal && (int)loadDepthField.GetValue(null)! == 1,
                $"AtlasResourceLoaderLoadReentrancyGuardPatch normal _Load entry must continue and set _loadDepth=1 (cont={contNormal}, depth={loadDepthField.GetValue(null)}).");
            InvokeGuardFinalizer(loadFinalizer, stateNormal);
            Require((int)loadDepthField.GetValue(null)! == 0,
                $"AtlasResourceLoaderLoadReentrancyGuardPatch Finalizer must unwind _loadDepth back to 0, got {loadDepthField.GetValue(null)}.");
        }
        finally
        {
            loadDepthField.SetValue(null, savedLoadDepth);
            if (loadedTempPotionAtlas)
            {
                AtlasManager.Clear();
                if (createdAtlasTex != null && GodotObject.IsInstanceValid(createdAtlasTex))
                    createdAtlasTex.Dispose();
                GC.Collect();
                GC.WaitForPendingFinalizers();
                GC.Collect();
            }
        }

        // 3) AtlasMissingTextureCacheAndGuardPatch on AtlasResourceLoader.GetMissingTexture
        Type missingGuardType = FindModType(asm, "AtlasMissingTextureCacheAndGuardPatch");
        MethodInfo getMissingTexture = AccessTools.Method(typeof(AtlasResourceLoader), "GetMissingTexture", [typeof(string)])!;
        Patches? missingPatches = Harmony.GetPatchInfo(getMissingTexture);
        Require(missingPatches != null && missingPatches.Prefixes.Any(p => p.PatchMethod.DeclaringType == missingGuardType),
            "AtlasMissingTextureCacheAndGuardPatch Prefix must be patched on AtlasResourceLoader.GetMissingTexture.");
        Require(missingPatches!.Postfixes.Any(p => p.PatchMethod.DeclaringType == missingGuardType),
            "AtlasMissingTextureCacheAndGuardPatch Postfix must be patched on AtlasResourceLoader.GetMissingTexture.");
        Require(missingPatches.Finalizers.Any(p => p.PatchMethod.DeclaringType == missingGuardType),
            "AtlasMissingTextureCacheAndGuardPatch Finalizer must be patched on AtlasResourceLoader.GetMissingTexture.");

        MethodInfo missingPrefix = missingPatches.Prefixes.Single(p => p.PatchMethod.DeclaringType == missingGuardType).PatchMethod;
        MethodInfo missingFinalizer = missingPatches.Finalizers.Single(p => p.PatchMethod.DeclaringType == missingGuardType).PatchMethod;
        FieldInfo missingDepthField = missingGuardType.GetField("_missingDepth", NonPublicStatic)
            ?? throw new InvalidOperationException("Missing _missingDepth field on AtlasMissingTextureCacheAndGuardPatch.");

        int savedMissingDepth = (int)missingDepthField.GetValue(null)!;
        try
        {
            const string uncachedAtlas = "__things_probe_uncached_atlas__";
            missingDepthField.SetValue(null, 1);

            var (contMissingTex, resMissingTex, stateMissingTex) = InvokeVariantGuardPrefix(missingPrefix, atlasName: uncachedAtlas);
            Require(!contMissingTex,
                "AtlasMissingTextureCacheAndGuardPatch Prefix must return false at _missingDepth >= 1 for an uncached atlas.");
            Require(resMissingTex.VariantType == Variant.Type.Int && resMissingTex.AsInt64() == (long)Godot.Error.FileNotFound,
                $"AtlasMissingTextureCacheAndGuardPatch Prefix must set __result to 7L (Error.FileNotFound), got {resMissingTex.VariantType}:{resMissingTex}.");
            InvokeGuardFinalizer(missingFinalizer, stateMissingTex);
            Require((int)missingDepthField.GetValue(null)! == 1,
                $"AtlasMissingTextureCacheAndGuardPatch must not corrupt _missingDepth on short-circuit, got {missingDepthField.GetValue(null)}.");

            // End-to-end Harmony invocation of static GetMissingTexture at _missingDepth=1 also short-circuits cleanly to 7L.
            Variant blockedEndToEnd = (Variant)getMissingTexture.Invoke(null, [uncachedAtlas])!;
            Require(blockedEndToEnd.VariantType == Variant.Type.Int && blockedEndToEnd.AsInt64() == (long)Godot.Error.FileNotFound,
                $"Patched AtlasResourceLoader.GetMissingTexture must return 7L at _missingDepth=1, got {blockedEndToEnd.VariantType}:{blockedEndToEnd}.");

            missingDepthField.SetValue(null, 0);
            var (contNormalMissing, _, stateNormalMissing) = InvokeVariantGuardPrefix(missingPrefix, atlasName: uncachedAtlas);
            Require(contNormalMissing && (int)missingDepthField.GetValue(null)! == 1,
                $"AtlasMissingTextureCacheAndGuardPatch normal entry must continue and set _missingDepth=1 (cont={contNormalMissing}, depth={missingDepthField.GetValue(null)}).");
            InvokeGuardFinalizer(missingFinalizer, stateNormalMissing);
            Require((int)missingDepthField.GetValue(null)! == 0,
                $"AtlasMissingTextureCacheAndGuardPatch Finalizer must unwind _missingDepth back to 0, got {missingDepthField.GetValue(null)}.");
        }
        finally
        {
            missingDepthField.SetValue(null, savedMissingDepth);
        }

        // 4) AssetLoadingSessionCheckLoadingStatusTokenDrainPatch + ThreadedScenePreloadGuardPatch main-thread atlas prewarm
        // Regression (dd17747a / missing enemy intents):
        // When a WorkerThreadPool task short-circuits with 7L (Error.FileNotFound), Godot 4.5.1 leaves a failed
        // LoadToken pinned in thread_load_tasks because vanilla AssetLoadingSession.CheckLoadingStatus never calls
        // LoadThreadedGet on ThreadLoadStatus.Failed. Our Priority.First Prefix drains the failed token so main-thread
        // ResourceLoader.Load genuinely recovers the real AtlasTexture / fallback texture without poisoning _failedAssets.
        Type drainPatchType = FindModType(asm, "AssetLoadingSessionCheckLoadingStatusTokenDrainPatch");
        MethodInfo checkLoadingStatus = AccessTools.Method(typeof(AssetLoadingSession), "CheckLoadingStatus")
            ?? throw new InvalidOperationException("Missing AssetLoadingSession.CheckLoadingStatus.");
        Patches? checkPatches = Harmony.GetPatchInfo(checkLoadingStatus);
        Patch? drainPrefix = checkPatches?.Prefixes.FirstOrDefault(p => p.PatchMethod.DeclaringType == drainPatchType);
        Require(drainPrefix != null && drainPrefix.priority == Priority.First,
            "AssetLoadingSessionCheckLoadingStatusTokenDrainPatch Priority.First Prefix must be patched on AssetLoadingSession.CheckLoadingStatus.");
        Require(drainPrefix!.PatchMethod.GetParameters().All(p => !p.IsOut),
            "AssetLoadingSessionCheckLoadingStatusTokenDrainPatch Prefix must have zero out parameters (ARM64 safe).");

        FieldInfo loadingQueueField = AccessTools.Field(typeof(AssetLoadingSession), "_loading")
            ?? throw new InvalidOperationException("Missing AssetLoadingSession._loading field.");
        FieldInfo failedAssetsField = AccessTools.Field(typeof(AssetCache), "_failedAssets")
            ?? throw new InvalidOperationException("Missing AssetCache._failedAssets field.");

        var atlasLoader = new AtlasResourceLoader();
        ResourceLoader.AddResourceFormatLoader(atlasLoader, atFront: true);
        try
        {
            // 4a) Main-thread AssetLoadingSession ctor prewarms unloaded atlases (e.g. intent_atlas) before worker tasks run.
            if (Godot.FileAccess.FileExists("res://images/atlases/intent_atlas.tpsheet"))
            {
                const string intentSpritePath = "res://images/atlases/intent_atlas.sprites/defend/intent_defend_00.tres";
                AtlasManager.Clear();
                Require(!AtlasManager.IsAtlasLoaded("intent_atlas"),
                    "Precondition failed: intent_atlas should start unloaded after AtlasManager.Clear().");

                var prewarmCache = new System.Collections.Concurrent.ConcurrentDictionary<string, Resource>(StringComparer.Ordinal);
                var prewarmAssetCache = new AssetCache();
                var session = new AssetLoadingSession("ProbeAtlasPrewarm", [intentSpritePath], prewarmCache, prewarmAssetCache);
                Require(AtlasManager.IsAtlasLoaded("intent_atlas"),
                    "ThreadedScenePreloadGuardPatch must prewarm unloaded intent_atlas on the main thread during AssetLoadingSession construction.");

                // 4b) Running CheckLoadingStatus with our Priority.First Prefix on an unstarted/drained queue item
                // cleanly falls back to main-thread sync load and populates the Texture2D without poisoning _failedAssets.
                var loadingQueue = (Queue<string>)loadingQueueField.GetValue(session)!;
                loadingQueue.Clear();
                loadingQueue.Enqueue(intentSpritePath);
                checkLoadingStatus.Invoke(session, null);

                Require(prewarmCache.TryGetValue(intentSpritePath, out Resource? recovered)
                        && recovered is Texture2D recoveredTex
                        && GodotObject.IsInstanceValid(recoveredTex),
                    $"AssetLoadingSession.CheckLoadingStatus failed to recover Texture2D for {intentSpritePath}.");
                var failedSet = (HashSet<string>)failedAssetsField.GetValue(prewarmAssetCache)!;
                Require(!failedSet.Contains(intentSpritePath),
                    $"Recovered asset {intentSpritePath} must not be poisoned in AssetCache._failedAssets.");
                ResourceLoader.ThreadLoadStatus postStatus = ResourceLoader.LoadThreadedGetStatus(intentSpritePath);
                Require(postStatus == ResourceLoader.ThreadLoadStatus.InvalidResource,
                    $"CheckLoadingStatus should leave no leaked user_load_tokens for {intentSpritePath}, got {postStatus}.");
            }
        }
        finally
        {
            ResourceLoader.RemoveResourceFormatLoader(atlasLoader);
            AtlasManager.Clear();
            GC.Collect();
            GC.WaitForPendingFinalizers();
            GC.Collect();
        }
    }

    private static void VerifyThingsCardDirectPngPortraits()
    {
        // Regression (AtlasResourceLoader: Missing sprite 'token/things_*'):
        // ThingsCardModel.PortraitPath must resolve standalone packed PNG portraits directly instead of
        // routing through virtual card_atlas.sprites/...tres paths.
        CardModel tidalDrench = ModelDb.Card<ThingsTidalDrenchCard>();
        Require(
            string.Equals(
                tidalDrench.PortraitPath,
                "res://images/packed/card_portraits/token/things_tidal_drench_card.png",
                StringComparison.Ordinal),
            $"ThingsTidalDrenchCard must resolve directly to standalone packed PNG, got {tidalDrench.PortraitPath}.");
        Require(ResourceLoader.Exists(tidalDrench.PortraitPath),
            $"ThingsTidalDrenchCard portrait missing from PCK: {tidalDrench.PortraitPath}.");

        CardModel surrender = ModelDb.Card<ThingsSurrender>();
        Require(
            string.Equals(
                surrender.PortraitPath,
                "res://images/packed/card_portraits/event/things_surrender.png",
                StringComparison.Ordinal),
            $"Ancient card ThingsSurrender must resolve directly to standalone packed PNG, got {surrender.PortraitPath}.");
        Require(ResourceLoader.Exists(surrender.PortraitPath),
            $"ThingsSurrender portrait missing from PCK: {surrender.PortraitPath}.");

        Type[] cardTypes = typeof(STS2_ThingsInit).Assembly.GetTypes()
            .Where(t => !t.IsAbstract && typeof(ThingsCardModel).IsAssignableFrom(t))
            .OrderBy(t => t.FullName, StringComparer.Ordinal)
            .ToArray();
        Require(cardTypes.Length >= 40,
            $"Expected at least 40 concrete ThingsCardModel subclasses, found {cardTypes.Length}.");

        MethodInfo modelDbCard = typeof(ModelDb).GetMethods(BindingFlags.Public | BindingFlags.Static)
            .Single(m => m.Name == nameof(ModelDb.Card) && m.IsGenericMethodDefinition && m.GetParameters().Length == 0);
        PropertyInfo? customPortraitProp = typeof(ThingsCardModel).GetProperty(
            "CustomPortraitPath",
            BindingFlags.Instance | BindingFlags.NonPublic);

        int vakuuCardCount = 0;
        foreach (Type cardType in cardTypes)
        {
            var card = (ThingsCardModel)modelDbCard.MakeGenericMethod(cardType).Invoke(null, null)!;
            string portraitPath = card.PortraitPath;
            if (typeof(ThingsVakuuCommandCard).IsAssignableFrom(cardType))
                vakuuCardCount++;

            Require(
                portraitPath.EndsWith(".png", StringComparison.OrdinalIgnoreCase) &&
                !portraitPath.Contains("card_atlas.sprites", StringComparison.OrdinalIgnoreCase) &&
                !portraitPath.EndsWith(".tres", StringComparison.OrdinalIgnoreCase),
                $"{cardType.Name} PortraitPath must resolve directly to .png and never card_atlas.sprites/...tres (got {portraitPath}).");

            string? customPortrait = (string?)customPortraitProp?.GetValue(card);
            if (string.IsNullOrEmpty(customPortrait))
            {
                Require(
                    portraitPath.StartsWith("res://images/packed/card_portraits/", StringComparison.OrdinalIgnoreCase),
                    $"{cardType.Name} PortraitPath must resolve under res://images/packed/card_portraits/ (got {portraitPath}).");
            }

            Require(ResourceLoader.Exists(portraitPath),
                $"{cardType.Name} PortraitPath does not exist in mounted PCK: {portraitPath}.");
        }

        Require(vakuuCardCount >= 28,
            $"Expected at least 28 concrete ThingsVakuuCommandCard subclasses verified, got {vakuuCardCount}.");
    }

    private sealed class CauldronHandTestNetService : INetGameService
    {
        private readonly Dictionary<Type, List<Delegate>> _handlers = [];

        public ulong NetId { get; set; } = 1UL;
        public bool IsConnected { get; set; } = true;
        public bool IsGameLoading => false;
        public NetGameType Type => NetGameType.Host;
        public PlatformType Platform => PlatformType.None;
        public PeerVersionInfo LocalVersion => PeerVersionInfo.LocalDefault();

        public event Action<NetErrorInfo>? Disconnected;

        public List<INetMessage> SentMessages { get; } = [];

        public int GetHandlerCount<T>() where T : INetMessage =>
            _handlers.TryGetValue(typeof(T), out List<Delegate>? list) ? list.Count : 0;

        public void SendMessage<T>(T message, ulong playerId) where T : INetMessage => SentMessages.Add(message);

        public void SendMessage<T>(T message) where T : INetMessage => SentMessages.Add(message);

        public void RegisterMessageHandler<T>(MessageHandlerDelegate<T> messageHandlerDelegate) where T : INetMessage
        {
            if (!_handlers.TryGetValue(typeof(T), out List<Delegate>? list))
            {
                list = [];
                _handlers[typeof(T)] = list;
            }
            list.Add(messageHandlerDelegate);
        }

        public void UnregisterMessageHandler<T>(MessageHandlerDelegate<T> messageHandlerDelegate) where T : INetMessage
        {
            if (!_handlers.TryGetValue(typeof(T), out List<Delegate>? list))
                return;
            list.Remove(messageHandlerDelegate);
            if (list.Count == 0)
                _handlers.Remove(typeof(T));
        }

        public void Deliver<T>(T message, ulong senderId) where T : INetMessage
        {
            if (!_handlers.TryGetValue(typeof(T), out List<Delegate>? list) || list.Count == 0)
                throw new InvalidOperationException($"No message handlers registered for {typeof(T).Name}.");

            foreach (Delegate handler in list.ToArray())
                ((MessageHandlerDelegate<T>)handler)(message, senderId);
        }

        public void RaiseDisconnected()
        {
            IsConnected = false;
            Disconnected?.Invoke(default);
        }

        public void Update() { }
        public void Disconnect(NetError reason, bool now = false) { }
        public ConnectionStats? GetStatsForPeer(ulong peerId) => null;
        public void SetGameLoading(bool isLoading) { }
        public void SetBufferMessages(bool bufferMessages) { }
        public string? GetRawLobbyIdentifier() => "cauldron-hand-test";
    }

    private static void VerifyCauldronHandPersistentHandlerLifecycle()
    {
        // Regression (F2 b7878477 / fault-1b1d70c5-2):
        // ThingsCauldronHandMessage is Unreliable + ShouldBuffer=false, so its handler must stay
        // registered on INetGameService across RunManager.CleanUp/Unbind (silently dropping stale
        // packets) and unregister only when INetGameService.Disconnected fires.
        MethodInfo beginCleanUp = typeof(ThingsEventMinigameSync).GetMethod("BeginRunCleanUp", NonPublicStatic)!;
        MethodInfo endCleanUp = typeof(ThingsEventMinigameSync).GetMethod("EndRunCleanUp", NonPublicStatic)!;
        MethodInfo onRunCleanUp = typeof(ThingsEventMinigameSync).GetMethod("OnRunCleanUp", NonPublicStatic)!;
        MethodInfo attachSession = typeof(ThingsEventMinigameSync).GetMethod("AttachCauldronSession", NonPublicStatic)!;
        MethodInfo sendHandUpdate = typeof(ThingsEventMinigameSync).GetMethod("SendCauldronHandUpdate", NonPublicStatic)!;

        FieldInfo? stateField = typeof(RunManager).GetField("_state", BindingFlags.Instance | BindingFlags.NonPublic);
        PropertyInfo? stateProp = typeof(RunManager).GetProperty("State", BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic);
        PropertyInfo oneOffProp = typeof(RunManager).GetProperty(
            nameof(RunManager.OneOffSynchronizer),
            BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic)!;

        void SetRunState(RunState? state)
        {
            if (stateField != null)
                stateField.SetValue(RunManager.Instance, state);
            else
                stateProp?.SetValue(RunManager.Instance, state);
        }

        RunState? savedState = RunManager.Instance.DebugOnlyGetState();
        OneOffSynchronizer? savedOneOff = RunManager.Instance.OneOffSynchronizer;

        var netService = new CauldronHandTestNetService { NetId = 1UL };
        Player p1 = Player.CreateForNewRun<Ironclad>(UnlockState.all, 1UL);
        Player p2 = Player.CreateForNewRun<Silent>(UnlockState.all, 2UL);
        RunState runState = RunState.CreateForTest([p1, p2], seed: "CAULDRON_HAND_LIFECYCLE");
        var buffer = new RunLocationTargetedMessageBuffer(netService);
        var locA = new RunLocation(1, null, 0);
        var locB = new RunLocation(1, null, 1);
        buffer.OnLocationChanged(locA);

        var oneOff = new OneOffSynchronizer(buffer, netService, runState, localPlayerId: 1UL);
        var cauldron = new BronzeCauldronMinigame([p1, p2], localPlayerNetId: 1UL, isHostAuthority: true, sharedSeed: 77u);
        CauldronHandState remoteHand = cauldron.Hands.Single(h => h.Player.NetId == 2UL);

        try
        {
            SetRunState(runState);
            oneOffProp.SetValue(RunManager.Instance, oneOff);
            endCleanUp.Invoke(null, null);

            Require(netService.GetHandlerCount<ThingsCauldronHandMessage>() == 1,
                $"Expected 1 persistent ThingsCauldronHandMessage handler after Bind, got {netService.GetHandlerCount<ThingsCauldronHandMessage>()}.");
            Require(netService.GetHandlerCount<ThingsCauldronGrabAckMessage>() == 1,
                "Expected reliable ThingsCauldronGrabAckMessage handler registered after Bind.");

            attachSession.Invoke(null, [cauldron]);

            // Active SendCauldronHandUpdate emits a message at CurrentLocation.
            sendHandUpdate.Invoke(null, [120f, 240f, true]);
            Require(netService.SentMessages.OfType<ThingsCauldronHandMessage>().Count() == 1,
                "Active SendCauldronHandUpdate must send a ThingsCauldronHandMessage.");

            // Mismatched location hand frame is silently dropped without moving the remote hand.
            float startX = remoteHand.TargetX;
            float startY = remoteHand.TargetY;
            netService.Deliver(new ThingsCauldronHandMessage
            {
                Location = locB,
                HandX = 222f,
                HandY = 333f,
                IsClenched = true,
            }, senderId: 2UL);
            Require(remoteHand.TargetX == startX && remoteHand.TargetY == startY && !remoteHand.IsClenched,
                "ThingsCauldronHandMessage for a mismatched RunLocation must be silently dropped.");

            // Matching location hand frame updates the active cauldron session.
            netService.Deliver(new ThingsCauldronHandMessage
            {
                Location = locA,
                HandX = 111f,
                HandY = 222f,
                IsClenched = true,
            }, senderId: 2UL);
            Require(remoteHand.TargetX == 111f && remoteHand.TargetY == 222f && remoteHand.IsClenched,
                $"Matching active ThingsCauldronHandMessage did not update remote hand (got {remoteHand.TargetX},{remoteHand.TargetY}, clenched={remoteHand.IsClenched}).");

            // Simulate RunManager.CleanUp(): reliable handlers unregister, persistent hand handler stays registered.
            beginCleanUp.Invoke(null, null);
            onRunCleanUp.Invoke(null, [RunManager.Instance]);
            oneOff.Dispose();

            Require(netService.GetHandlerCount<ThingsCauldronHandMessage>() == 1,
                $"ThingsCauldronHandMessage handler must stay registered after CleanUp/Unbind, got {netService.GetHandlerCount<ThingsCauldronHandMessage>()}.");
            Require(netService.GetHandlerCount<ThingsCauldronGrabAckMessage>() == 0,
                "Reliable ThingsCauldronGrabAckMessage handler must unregister on CleanUp/Unbind.");

            // SendCauldronHandUpdate is a silent no-op while inactive.
            int sentBeforeInactive = netService.SentMessages.Count;
            sendHandUpdate.Invoke(null, [50f, 60f, false]);
            Require(netService.SentMessages.Count == sentBeforeInactive,
                "SendCauldronHandUpdate must be a no-op once RunManager cleanup begins.");

            // Stale incoming ThingsCauldronHandMessage during cleanup AND after State=null is a silent no-op.
            netService.Deliver(new ThingsCauldronHandMessage
            {
                Location = locA,
                HandX = 300f,
                HandY = 400f,
                IsClenched = false,
            }, senderId: 2UL);
            SetRunState(null);
            endCleanUp.Invoke(null, null);
            netService.Deliver(new ThingsCauldronHandMessage
            {
                Location = locA,
                HandX = 350f,
                HandY = 450f,
                IsClenched = false,
            }, senderId: 2UL);
            Require(remoteHand.TargetX == 111f && remoteHand.TargetY == 222f,
                "Stale post-cleanup ThingsCauldronHandMessage must not mutate detached cauldron state.");

            // Re-binding a second run on the same INetGameService must not duplicate the persistent handler.
            var buffer2 = new RunLocationTargetedMessageBuffer(netService);
            var oneOff2 = new OneOffSynchronizer(buffer2, netService, runState, localPlayerId: 1UL);
            Require(netService.GetHandlerCount<ThingsCauldronHandMessage>() == 1,
                $"Re-binding a second run on the same INetGameService must keep exactly 1 hand handler, got {netService.GetHandlerCount<ThingsCauldronHandMessage>()}.");
            oneOff2.Dispose();
            Require(netService.GetHandlerCount<ThingsCauldronHandMessage>() == 1,
                "Disposing second run's OneOffSynchronizer must keep persistent hand handler until Disconnected.");

            // Firing Disconnected unregisters the persistent handler cleanly with zero leaks.
            netService.RaiseDisconnected();
            Require(netService.GetHandlerCount<ThingsCauldronHandMessage>() == 0,
                $"INetGameService.Disconnected must unregister ThingsCauldronHandMessage handler, got {netService.GetHandlerCount<ThingsCauldronHandMessage>()}.");
        }
        finally
        {
            endCleanUp.Invoke(null, null);
            SetRunState(savedState);
            oneOffProp.SetValue(RunManager.Instance, savedOneOff);
        }
    }

    private static void VerifyThingsWeightedUnpoweredDamageAndGodByrd()
    {
        // Regression: ThingsWeighted must support unpowered damage skills (CaptureSpirit and v115.0 GOD_BYRD),
        // doubling both unpowered damage and GOD_BYRD's GOD_BYRD_POWER application without affecting other powers/cards.
        ThingsWeighted canonicalWeighted = ModelDb.Enchantment<ThingsWeighted>();

        // 1) CaptureSpirit (present in both v111.1 and v115.0)
        CardModel captureSpirit = ModelDb.Card<CaptureSpirit>().ToMutable();
        Require(canonicalWeighted.CanEnchant(captureSpirit),
            "ThingsWeighted.CanEnchant must return true for CaptureSpirit.");
        var captureWeighted = (ThingsWeighted)canonicalWeighted.ToMutable();
        captureSpirit.EnchantInternal(captureWeighted, 1m);

        decimal captureUnpoweredMult = captureWeighted.EnchantDamageMultiplicative(10m, ValueProp.Unpowered);
        Require(captureUnpoweredMult == ThingsWeighted.EffectMultiplier,
            $"ThingsWeighted.EnchantDamageMultiplicative(10m, Unpowered) on CaptureSpirit expected multiplier {ThingsWeighted.EffectMultiplier}m (doubling 10m -> 20m), got {captureUnpoweredMult}m.");
        decimal capturePropsMult = captureWeighted.EnchantDamageMultiplicative(
            captureSpirit.DynamicVars.Damage.BaseValue,
            captureSpirit.DynamicVars.Damage.Props);
        Require(capturePropsMult == ThingsWeighted.EffectMultiplier,
            $"ThingsWeighted.EnchantDamageMultiplicative with CaptureSpirit's DamageVar props expected {ThingsWeighted.EffectMultiplier}m, got {capturePropsMult}m.");
        captureSpirit.DynamicVars.Damage.UpdateCardPreview(captureSpirit, CardPreviewMode.Normal, null, runGlobalHooks: false);
        decimal expectedCapturePreview = captureSpirit.DynamicVars.Damage.BaseValue * ThingsWeighted.EffectMultiplier;
        Require(captureSpirit.DynamicVars.Damage.PreviewValue == expectedCapturePreview,
            $"CaptureSpirit preview damage expected {expectedCapturePreview}m, got {captureSpirit.DynamicVars.Damage.PreviewValue}m.");

        // 2) GOD_BYRD + GOD_BYRD_POWER (v115.0+, dynamically looked up without #if)
        CardModel? godByrdCanonical = ModelDb.GetByIdOrNull<CardModel>(new ModelId("CARD", "GOD_BYRD"));
        if (godByrdCanonical != null)
        {
            PowerModel? godByrdPower = ModelDb.GetByIdOrNull<PowerModel>(new ModelId("POWER", "GOD_BYRD_POWER"));
            Require(godByrdPower != null,
                "ModelDb must contain POWER.GOD_BYRD_POWER whenever CARD.GOD_BYRD is present.");

            CardModel godByrd = godByrdCanonical.ToMutable();
            Require(canonicalWeighted.CanEnchant(godByrd),
                "ThingsWeighted.CanEnchant must return true for GOD_BYRD.");
            var godByrdWeighted = (ThingsWeighted)canonicalWeighted.ToMutable();
            godByrd.EnchantInternal(godByrdWeighted, 1m);

            decimal godByrdDamageMult = godByrdWeighted.EnchantDamageMultiplicative(30m, ValueProp.Unpowered);
            Require(godByrdDamageMult == ThingsWeighted.EffectMultiplier,
                $"ThingsWeighted.EnchantDamageMultiplicative(30m, Unpowered) on GOD_BYRD expected multiplier {ThingsWeighted.EffectMultiplier}m (doubling 30m -> 60m), got {godByrdDamageMult}m.");
            godByrd.DynamicVars.Damage.UpdateCardPreview(godByrd, CardPreviewMode.Normal, null, runGlobalHooks: false);
            Require(godByrd.DynamicVars.Damage.PreviewValue == 60m,
                $"GOD_BYRD preview damage expected 60m, got {godByrd.DynamicVars.Damage.PreviewValue}m.");

            Player player = Player.CreateForNewRun<Ironclad>(UnlockState.all, 9201UL);
            Creature giver = player.Creature;

            decimal matchingPowerMult = godByrdWeighted.ModifyPowerAmountGivenMultiplicative(
                godByrdPower!, giver, 30m, giver, godByrd);
            Require(matchingPowerMult == ThingsWeighted.EffectMultiplier,
                $"ThingsWeighted.ModifyPowerAmountGivenMultiplicative(GOD_BYRD_POWER, ..., godByrd) expected {ThingsWeighted.EffectMultiplier}m, got {matchingPowerMult}m.");

            decimal otherPowerMult = godByrdWeighted.ModifyPowerAmountGivenMultiplicative(
                ModelDb.Power<StrengthPower>(), giver, 3m, giver, godByrd);
            Require(otherPowerMult == 1m,
                $"ThingsWeighted.ModifyPowerAmountGivenMultiplicative for StrengthPower expected 1m, got {otherPowerMult}m.");

            decimal otherCardSourceMult = godByrdWeighted.ModifyPowerAmountGivenMultiplicative(
                godByrdPower!, giver, 30m, giver, captureSpirit);
            Require(otherCardSourceMult == 1m,
                $"ThingsWeighted.ModifyPowerAmountGivenMultiplicative for non-matching cardSource expected 1m, got {otherCardSourceMult}m.");

            decimal nullCardSourceMult = godByrdWeighted.ModifyPowerAmountGivenMultiplicative(
                godByrdPower!, giver, 30m, giver, null);
            Require(nullCardSourceMult == 1m,
                $"ThingsWeighted.ModifyPowerAmountGivenMultiplicative for null cardSource expected 1m, got {nullCardSourceMult}m.");
            GD.Print("GOD_BYRD_WEIGHTED_VERIFY: PASS");
        }
    }

    private static void VerifyBloodwingMothOutOfBandPeekZeroMutation()
    {
        // Regression: out-of-band GetNextState peeks on ThingsBloodwingMoth.NoRepeatBagBranchState
        // (e.g. intent preview/graph tools calling GetNextState without OnEnterState or with a foreign Rng)
        // must never mutate _remainingBag, _isFirstBagDraw, _lastMoveId, or the passed Rng.
        Player player = Player.CreateForNewRun<Ironclad>(UnlockState.all, 9202UL);
        RunState runState = RunState.CreateForTest([player], seed: "BLOODWING_MOTH_PEEK");
        var encounter = (ThingsBloodwingMothNormal)ModelDb.Encounter<ThingsBloodwingMothNormal>().ToMutable();
        var room = new CombatRoom(encounter, runState);
        runState.PushRoom(room);

        var moth = (ThingsBloodwingMoth)ModelDb.Monster<ThingsBloodwingMoth>().ToMutable();
        Creature owner = room.CombatState.CreateCreature(moth, CombatSide.Enemy, "center");
        moth.SetUpForCombat();

        MonsterMoveStateMachine stateMachine = moth.MoveStateMachine
            ?? throw new InvalidOperationException("ThingsBloodwingMoth.MoveStateMachine was null after SetUpForCombat.");
        Require(stateMachine.States.TryGetValue("BAG_BRANCH", out MonsterState? bagBranch) && bagBranch != null,
            "ThingsBloodwingMoth MoveStateMachine is missing BAG_BRANCH state.");

        Type bagType = bagBranch!.GetType();
        const BindingFlags NonPublicInstance = BindingFlags.Instance | BindingFlags.NonPublic;
        FieldInfo bagField = bagType.GetField("_remainingBag", NonPublicInstance)
            ?? throw new InvalidOperationException("Missing _remainingBag field on NoRepeatBagBranchState.");
        FieldInfo firstDrawField = bagType.GetField("_isFirstBagDraw", NonPublicInstance)
            ?? throw new InvalidOperationException("Missing _isFirstBagDraw field on NoRepeatBagBranchState.");
        FieldInfo lastMoveField = bagType.GetField("_lastMoveId", NonPublicInstance)
            ?? bagType.GetField("_lastRolledMoveId", NonPublicInstance)
            ?? throw new InvalidOperationException("Missing _lastMoveId/_lastRolledMoveId field on NoRepeatBagBranchState.");

        string[] SnapshotBag() => ((List<string>)bagField.GetValue(bagBranch)!).ToArray();
        bool SnapshotFirstDraw() => (bool)firstDrawField.GetValue(bagBranch)!;
        string? SnapshotLastMove() => (string?)lastMoveField.GetValue(bagBranch);

        // Case 1: Initial empty bag, out-of-band peek without OnEnterState().
        string[] bagBefore1 = SnapshotBag();
        bool firstDrawBefore1 = SnapshotFirstDraw();
        string? lastMoveBefore1 = SnapshotLastMove();
        var peekRng1 = new Rng(12345u);
        SerializableRng rngBefore1 = peekRng1.ToSerializable();

        string peeked1 = bagBranch.GetNextState(owner, peekRng1);
        Require(peeked1 is ThingsBloodwingMoth.BiteMoveId or ThingsBloodwingMoth.RazorWingMoveId,
            $"Initial BloodwingMoth bag peek must avoid CocoonMoveId and return Bite or RazorWing, got {peeked1}.");
        Require(SnapshotBag().SequenceEqual(bagBefore1),
            $"Out-of-band GetNextState mutated _remainingBag (before=[{string.Join(",", bagBefore1)}], after=[{string.Join(",", SnapshotBag())}]).");
        Require(SnapshotFirstDraw() == firstDrawBefore1,
            $"Out-of-band GetNextState mutated _isFirstBagDraw ({firstDrawBefore1} -> {SnapshotFirstDraw()}).");
        Require(SnapshotLastMove() == lastMoveBefore1,
            $"Out-of-band GetNextState mutated _lastMoveId ({lastMoveBefore1 ?? "<null>"} -> {SnapshotLastMove() ?? "<null>"}).");
        Require(peekRng1.ToSerializable() == rngBefore1,
            $"Out-of-band GetNextState mutated caller Rng (before={rngBefore1}, after={peekRng1.ToSerializable()}).");

        // Case 2: After a real committed roll, out-of-band peek without OnEnterState() still performs zero mutation.
        bagBranch.OnEnterState();
        string committed = bagBranch.GetNextState(owner, moth.RunRng.MonsterAi);
        bagBranch.OnExitState();
        Require(SnapshotBag().Length == 2 && !SnapshotFirstDraw() && SnapshotLastMove() == committed,
            $"Committed BloodwingMoth bag roll did not advance bag state (count={SnapshotBag().Length}, first={SnapshotFirstDraw()}, last={SnapshotLastMove()}).");

        string[] bagBefore2 = SnapshotBag();
        bool firstDrawBefore2 = SnapshotFirstDraw();
        string? lastMoveBefore2 = SnapshotLastMove();
        var peekRng2 = new Rng(12345u);
        SerializableRng rngBefore2 = peekRng2.ToSerializable();

        string peeked2 = bagBranch.GetNextState(owner, peekRng2);
        Require(bagBefore2.Contains(peeked2),
            $"Mid-bag peek must choose from remaining bag [{string.Join(",", bagBefore2)}], got {peeked2}.");
        Require(SnapshotBag().SequenceEqual(bagBefore2) &&
                SnapshotFirstDraw() == firstDrawBefore2 &&
                SnapshotLastMove() == lastMoveBefore2 &&
                peekRng2.ToSerializable() == rngBefore2,
            "Mid-bag out-of-band GetNextState without OnEnterState mutated branch state or caller Rng.");

        // Case 3: Even while entered, passing a foreign Rng (!ReferenceEquals(rng, liveMonsterAi)) must not mutate state or Rng.
        var peekRng3 = new Rng(12345u);
        SerializableRng rngBefore3 = peekRng3.ToSerializable();
        bagBranch.OnEnterState();
        try
        {
            string peeked3 = bagBranch.GetNextState(owner, peekRng3);
            Require(bagBefore2.Contains(peeked3),
                $"Foreign-Rng peek must choose from remaining bag [{string.Join(",", bagBefore2)}], got {peeked3}.");
        }
        finally
        {
            bagBranch.OnExitState();
        }
        Require(SnapshotBag().SequenceEqual(bagBefore2) &&
                SnapshotFirstDraw() == firstDrawBefore2 &&
                SnapshotLastMove() == lastMoveBefore2 &&
                peekRng3.ToSerializable() == rngBefore3,
            "Foreign-Rng GetNextState mutated branch state or caller Rng.");
    }

    private static void VerifyThingsAssetCacheIconProtection()
    {
        // Regression (F2 AssetCache.UnloadAssets / UnloadMissedCacheAssets disposing shared mod icon PNGs):
        // Mod shared icons (cards, relics, potions, powers, enchantments, outline PNGs) must survive room/menu
        // cache evictions while heavy non-icon assets (event illustrations, backgrounds, monsters, vanilla portraits)
        // remain fully unloadable.
        Assembly asm = typeof(STS2_ThingsInit).Assembly;
        Type patchType = FindModType(asm, "ThingsAssetCacheIconProtectionPatch");
        MethodInfo isProtectedMethod = patchType.GetMethod(
            "IsProtectedSharedIconPath",
            BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Static,
            binder: null,
            types: [typeof(string)],
            modifiers: null)
            ?? throw new InvalidOperationException("Missing ThingsAssetCacheIconProtectionPatch.IsProtectedSharedIconPath(string).");

        MethodInfo unloadAssetsMethod = AccessTools.Method(typeof(AssetCache), nameof(AssetCache.UnloadAssets), [typeof(IEnumerable<string>)])!;
        MethodInfo unloadMissedMethod = AccessTools.Method(typeof(AssetCache), nameof(AssetCache.UnloadMissedCacheAssets), Type.EmptyTypes)!;
        Patches? unloadAssetsPatches = Harmony.GetPatchInfo(unloadAssetsMethod);
        Patches? unloadMissedPatches = Harmony.GetPatchInfo(unloadMissedMethod);
        Require(unloadAssetsPatches != null &&
                (unloadAssetsPatches.Prefixes.Any(p => p.PatchMethod.DeclaringType == patchType) ||
                 unloadAssetsPatches.Transpilers.Any(p => p.PatchMethod.DeclaringType == patchType)),
            "ThingsAssetCacheIconProtectionPatch must be patched on AssetCache.UnloadAssets.");
        Require(unloadMissedPatches != null &&
                (unloadMissedPatches.Prefixes.Any(p => p.PatchMethod.DeclaringType == patchType) ||
                 unloadMissedPatches.Transpilers.Any(p => p.PatchMethod.DeclaringType == patchType)),
            "ThingsAssetCacheIconProtectionPatch must be patched on AssetCache.UnloadMissedCacheAssets.");

        bool IsProtected(string path) => (bool)isProtectedMethod.Invoke(null, [path])!;

        string[] expectedProtectedPaths =
        [
            "res://images/packed/card_portraits/event/things_daylight.png",
            "res://images/packed/card_portraits/quest/things_bounty_notice.png",
            "res://images/cards/things_leech_parasite.png",
            "res://images/relics/things_silver_cloche_packed.png",
            "res://images/potions/things_cocktail_nebula_packed.png",
            "res://images/powers/things_boiler_pressure_power.png",
            "res://images/enchantments/things_weighted.png",
            "res://images/atlases/relic_outline_atlas.sprites/things_silver_cloche_outline.png",
        ];
        foreach (string path in expectedProtectedPaths)
        {
            Require(IsProtected(path),
                $"ThingsAssetCacheIconProtectionPatch.IsProtectedSharedIconPath must return true for '{path}'.");
        }

        string[] expectedUnprotectedPaths =
        [
            "res://images/events/things_twin_lecterns.png",
            "res://images/backgrounds/depths_bg.png",
            "res://images/monsters/bowlbug_progenitor.png",
            "res://animations/monsters/gravetide_slug/gravetide_slug.png",
            "res://images/packed/card_portraits/ironclad/strike_ironclad.png",
        ];
        foreach (string path in expectedUnprotectedPaths)
        {
            Require(!IsProtected(path),
                $"ThingsAssetCacheIconProtectionPatch.IsProtectedSharedIconPath must return false for heavy/vanilla asset '{path}'.");
        }

        const string protectedKey = "res://images/packed/card_portraits/event/things_daylight.png";
        const string unprotectedKey = "res://images/events/things_twin_lecterns.png";

        var protectedTex = new ImageTexture();
        var unprotectedTex = new ImageTexture();
        var protectedMissedTex = new ImageTexture();
        var unprotectedMissedTex = new ImageTexture();
        try
        {
            MethodInfo? flushPending = typeof(AssetCache).GetMethod(
                "FlushPendingDisposesForTest",
                BindingFlags.Instance | BindingFlags.NonPublic);

            // 1) AssetCache.UnloadAssets retains protected icon key & disposes/removes heavy event illustration.
            var cache = new AssetCache();
            cache.SetAsset(protectedKey, protectedTex);
            cache.SetAsset(unprotectedKey, unprotectedTex);
            cache.UnloadAssets([protectedKey, unprotectedKey]);
            flushPending?.Invoke(cache, null);

            Require(cache.ContainsKey(protectedKey),
                "AssetCache.UnloadAssets must retain protected shared mod icon key in cache.");
            Require(GodotObject.IsInstanceValid(protectedTex),
                "AssetCache.UnloadAssets must keep protected shared mod icon ImageTexture valid.");
            Require(!cache.ContainsKey(unprotectedKey),
                "AssetCache.UnloadAssets must unload non-protected heavy event illustration key.");

            // 2) AssetCache.UnloadMissedCacheAssets retains protected icon key & removes non-protected missed key.
            var missedCache = new AssetCache();
            FieldInfo missedField = typeof(AssetCache).GetField("_missedCacheAssets", BindingFlags.Instance | BindingFlags.NonPublic)
                ?? throw new InvalidOperationException("Missing AssetCache._missedCacheAssets field.");
            var missedSet = (HashSet<string>)missedField.GetValue(missedCache)!;
            missedCache.SetAsset(protectedKey, protectedMissedTex);
            missedCache.SetAsset(unprotectedKey, unprotectedMissedTex);
            missedSet.Add(protectedKey);
            missedSet.Add(unprotectedKey);

            missedCache.UnloadMissedCacheAssets();
            flushPending?.Invoke(missedCache, null);

            Require(missedCache.ContainsKey(protectedKey),
                "AssetCache.UnloadMissedCacheAssets must retain protected shared mod icon key in cache.");
            Require(GodotObject.IsInstanceValid(protectedMissedTex),
                "AssetCache.UnloadMissedCacheAssets must keep protected shared mod icon ImageTexture valid.");
            Require(!missedCache.ContainsKey(unprotectedKey),
                "AssetCache.UnloadMissedCacheAssets must unload non-protected missed cache key.");
            Require(!missedSet.Contains(unprotectedKey),
                "AssetCache.UnloadMissedCacheAssets must remove non-protected key from _missedCacheAssets.");
        }
        finally
        {
            foreach (ImageTexture tex in new[] { protectedTex, unprotectedTex, protectedMissedTex, unprotectedMissedTex })
            {
                if (GodotObject.IsInstanceValid(tex))
                    tex.Dispose();
            }
        }
    }

    private static void VerifyDirectPngRelicAndEventPreloads()
    {
        // Regression (direct PNG resolution for mod relics & Journey event preloads):
        // 1) Every concrete ThingsRelicModel in ModelDb.AllRelics resolves PackedIconPath directly to an existing .png.
        // 2) ThingsStarlightBarCar and ThingsSeaSignalSwitchbox GetAssetPaths contain zero .sprites/things_*.tres paths
        //    and resolve direct existing .png preload paths.
        RelicModel[] modRelics = ModelDb.AllRelics
            .Where(r => r is ThingsRelicModel)
            .OrderBy(r => r.GetType().FullName, StringComparer.Ordinal)
            .ToArray();
        Require(modRelics.Length >= 30,
            $"Expected at least 30 concrete ThingsRelicModel entries in ModelDb.AllRelics, found {modRelics.Length}.");

        foreach (RelicModel relic in modRelics)
        {
            string packedIconPath = relic.PackedIconPath;
            Require(
                packedIconPath.EndsWith(".png", StringComparison.OrdinalIgnoreCase) &&
                !packedIconPath.Contains(".sprites/", StringComparison.OrdinalIgnoreCase) &&
                !packedIconPath.EndsWith(".tres", StringComparison.OrdinalIgnoreCase),
                $"{relic.GetType().Name}.PackedIconPath must resolve directly to a .png and never .sprites/*.tres (got {packedIconPath}).");
            Require(ResourceLoader.Exists(packedIconPath),
                $"{relic.GetType().Name}.PackedIconPath does not exist in mounted PCK: {packedIconPath}.");
        }

        Player player = Player.CreateForNewRun<Ironclad>(UnlockState.all, 9203UL);
        RunState runState = RunState.CreateForTest([player], seed: "DIRECT_PNG_PRELOADS");

        string[] starlightPaths = ModelDb.Event<ThingsStarlightBarCar>().GetAssetPaths(runState).ToArray();
        Require(starlightPaths.Length > 0,
            "ThingsStarlightBarCar.GetAssetPaths must return preload asset paths.");
        string[] starlightBadSprites = starlightPaths
            .Where(p => p.Contains(".sprites/things_", StringComparison.OrdinalIgnoreCase) &&
                        p.EndsWith(".tres", StringComparison.OrdinalIgnoreCase))
            .ToArray();
        Require(starlightBadSprites.Length == 0,
            $"ThingsStarlightBarCar.GetAssetPaths must contain zero .sprites/things_*.tres paths, found: {string.Join(", ", starlightBadSprites)}.");
        string[] starlightPngs = starlightPaths
            .Where(p => p.EndsWith(".png", StringComparison.OrdinalIgnoreCase))
            .ToArray();
        Require(starlightPngs.Length >= 12,
            $"ThingsStarlightBarCar.GetAssetPaths must contain direct .png preload paths, found {starlightPngs.Length}.");
        foreach (string pngPath in starlightPngs)
        {
            Require(ResourceLoader.Exists(pngPath),
                $"ThingsStarlightBarCar preload PNG missing from mounted PCK: {pngPath}.");
        }

        string[] switchboxPaths = ModelDb.Event<ThingsSeaSignalSwitchbox>().GetAssetPaths(runState).ToArray();
        Require(switchboxPaths.Length > 0,
            "ThingsSeaSignalSwitchbox.GetAssetPaths must return preload asset paths.");
        string[] switchboxBadSprites = switchboxPaths
            .Where(p => p.Contains(".sprites/things_", StringComparison.OrdinalIgnoreCase) &&
                        p.EndsWith(".tres", StringComparison.OrdinalIgnoreCase))
            .ToArray();
        Require(switchboxBadSprites.Length == 0,
            $"ThingsSeaSignalSwitchbox.GetAssetPaths must contain zero .sprites/things_*.tres paths, found: {string.Join(", ", switchboxBadSprites)}.");
        string[] switchboxPngs = switchboxPaths
            .Where(p => p.EndsWith(".png", StringComparison.OrdinalIgnoreCase))
            .ToArray();
        Require(switchboxPngs.Length >= 3,
            $"ThingsSeaSignalSwitchbox.GetAssetPaths must contain direct .png preload paths, found {switchboxPngs.Length}.");
        foreach (string pngPath in switchboxPngs)
        {
            Require(ResourceLoader.Exists(pngPath),
                $"ThingsSeaSignalSwitchbox preload PNG missing from mounted PCK: {pngPath}.");
        }
    }

    private static void SimulateDownstreamBlockAllPotionsPostfix(ref IEnumerable<PotionModel> __result)
    {
        __result = Array.Empty<PotionModel>();
    }

    private static void VerifyPotionFilterCompatAndMerchantSlotGuard()
    {
        // Regression (2026-12-13, Sts2CardGuard v0.9.3 potion filter compatibility):
        // 1. CharacterPotionPoolUnlockedPotionsPatches must run at Priority.First so downstream
        //    Priority.Normal filter mods (e.g. Sts2CardGuard) can filter/ban STS2_Things class potions.
        // 2. ThingsEventHelpers.TryCreateRandomPotionOutOfCombat & HasUnlockedPotions must return
        //    null/false cleanly without throwing InvalidOperationException when pools are emptied.
        // 3. MerchantSlotNullEntryGuard must protect NMerchantInventory navigation & GetAllSlots when
        //    third-party potion filters leave 0, 1, or 2 potion entries instead of 3.
        Assembly modAssembly = typeof(STS2_ThingsInit).Assembly;
        Type charPoolPatchType = modAssembly.GetType("STS2_Things.Hooks.CharacterPotionPoolUnlockedPotionsPatches")
            ?? throw new InvalidOperationException("CharacterPotionPoolUnlockedPotionsPatches type not found.");
        Type eventHelpersType = modAssembly.GetType("STS2_Things.Events.ThingsEventHelpers")
            ?? throw new InvalidOperationException("ThingsEventHelpers type not found.");
        Type merchantGuardType = modAssembly.GetType("STS2_Things.Hooks.DefensiveGuards.MerchantSlotNullEntryGuard")
            ?? throw new InvalidOperationException("MerchantSlotNullEntryGuard type not found.");

        MethodInfo tryCreatePotionMethod = AccessTools.Method(
            eventHelpersType,
            "TryCreateRandomPotionOutOfCombat",
            [typeof(Player), typeof(Rng), typeof(IEnumerable<PotionModel>)])
            ?? throw new InvalidOperationException("ThingsEventHelpers.TryCreateRandomPotionOutOfCombat not found.");
        MethodInfo hasUnlockedPotionsMethod = AccessTools.Method(
            eventHelpersType,
            "HasUnlockedPotions",
            [typeof(Player)])
            ?? throw new InvalidOperationException("ThingsEventHelpers.HasUnlockedPotions not found.");

        MethodInfo ironcladUnlocked = typeof(IroncladPotionPool).GetMethod(
            nameof(PotionPoolModel.GetUnlockedPotions),
            BindingFlags.Instance | BindingFlags.Public | BindingFlags.DeclaredOnly,
            binder: null,
            types: [typeof(UnlockState)],
            modifiers: null)!;
        Patches patchInfo = Harmony.GetPatchInfo(ironcladUnlocked)
            ?? throw new InvalidOperationException("IroncladPotionPool.GetUnlockedPotions has no Harmony patches.");
        Patch? thingsPostfix = patchInfo.Postfixes.FirstOrDefault(p =>
            p.PatchMethod.DeclaringType == charPoolPatchType);
        Require(thingsPostfix != null,
            "CharacterPotionPoolUnlockedPotionsPatches.Postfix is not attached to IroncladPotionPool.GetUnlockedPotions.");
        Require(thingsPostfix!.priority > Priority.Normal,
            $"CharacterPotionPoolUnlockedPotionsPatches.Postfix priority must exceed Priority.Normal (400), got {thingsPostfix.priority}.");

        Player player = Player.CreateForNewRun<Ironclad>(UnlockState.all, 9401UL);
        RunState runState = RunState.CreateForTest([player], seed: "POTION_FILTER_COMPAT");
        _ = runState;

        var rng = new Rng(12345u);
        var normalRoll = (PotionModel?)tryCreatePotionMethod.Invoke(null, [player, rng, null]);
        Require(normalRoll != null, "TryCreateRandomPotionOutOfCombat should return a valid potion on normal pools.");
        Require((bool)hasUnlockedPotionsMethod.Invoke(null, [player])!, "HasUnlockedPotions should be true on normal pools.");

        // Blacklisting every unlocked potion simulates a starved/empty pool without patching vanilla.
        List<PotionModel> allUnlocked = PotionFactory.GetPotionOptions(player).ToList();
        var exhaustedRoll = (PotionModel?)tryCreatePotionMethod.Invoke(null, [player, rng, allUnlocked]);
        Require(exhaustedRoll == null,
            "TryCreateRandomPotionOutOfCombat must return null (not throw) when blacklist excludes all unlocked potions.");

        // Simulate a downstream Priority.Normal content-filter mod (like Sts2CardGuard) banning all potions.
        MethodInfo sharedUnlocked = typeof(SharedPotionPool).GetMethod(
            nameof(PotionPoolModel.GetUnlockedPotions),
            BindingFlags.Instance | BindingFlags.Public | BindingFlags.DeclaredOnly,
            binder: null,
            types: [typeof(UnlockState)],
            modifiers: null)!;
        var simHarmony = new Harmony("STS2_Things.Probe.SimContentFilter");
        var blockPostfix = new HarmonyMethod(typeof(BugFixRegressions), nameof(SimulateDownstreamBlockAllPotionsPostfix));
        try
        {
            simHarmony.Patch(ironcladUnlocked, postfix: blockPostfix);
            simHarmony.Patch(sharedUnlocked, postfix: blockPostfix);

            PotionModel[] filteredIronclad = ModelDb.PotionPool<IroncladPotionPool>()
                .GetUnlockedPotions(UnlockState.all)
                .ToArray();
            Require(filteredIronclad.Length == 0,
                $"Downstream Priority.Normal potion ban must exclude STS2_Things class potions, but {filteredIronclad.Length} leaked back in: {string.Join(", ", filteredIronclad.Select(p => p.Id.Entry))}.");

            Require(!(bool)hasUnlockedPotionsMethod.Invoke(null, [player])!,
                "HasUnlockedPotions must return false when downstream filter empties both pools.");
            var fullBanRoll = (PotionModel?)tryCreatePotionMethod.Invoke(null, [player, rng, null]);
            Require(fullBanRoll == null,
                "TryCreateRandomPotionOutOfCombat must return null cleanly under full potion ban.");
        }
        finally
        {
            simHarmony.UnpatchAll(simHarmony.Id);
        }

        // Verify MerchantSlotNullEntryGuard on null-Entry NMerchantPotion slots (both v115 and v111.1).
        MethodInfo hasNullSlotMethod = AccessTools.Method(merchantGuardType, "HasNullOrUnfilledSlot", [typeof(List<NMerchantSlot>)])
            ?? throw new InvalidOperationException("MerchantSlotNullEntryGuard.HasNullOrUnfilledSlot not found.");
        MethodInfo filterNullSlotsMethod = AccessTools.Method(merchantGuardType, "FilterNullEntrySlots", [typeof(IEnumerable<NMerchantSlot>)])
            ?? throw new InvalidOperationException("MerchantSlotNullEntryGuard.FilterNullEntrySlots not found.");
        MethodInfo safeWrappedMethod = AccessTools.Method(merchantGuardType, "SafeGetWrappedStockedSlotInRow", [typeof(List<NMerchantSlot>), typeof(int), typeof(int)])
            ?? throw new InvalidOperationException("MerchantSlotNullEntryGuard.SafeGetWrappedStockedSlotInRow not found.");
        MethodInfo safeClosestMethod = AccessTools.Method(merchantGuardType, "SafeGetClosestStockedSlot", [typeof(int), typeof(List<NMerchantSlot>)])
            ?? throw new InvalidOperationException("MerchantSlotNullEntryGuard.SafeGetClosestStockedSlot not found.");

        var unfilledSlotA = new NMerchantPotion { Visible = true };
        var unfilledSlotB = new NMerchantPotion { Visible = true };
        try
        {
            List<NMerchantSlot> withUnfilled = [unfilledSlotA, unfilledSlotB];
            Require((bool)hasNullSlotMethod.Invoke(null, [withUnfilled])!,
                "HasNullOrUnfilledSlot should detect unfilled NMerchantPotion slots.");

            var stripped = (IEnumerable<NMerchantSlot>)filterNullSlotsMethod.Invoke(null, [withUnfilled])!;
            Require(!stripped.Any(),
                "FilterNullEntrySlots must strip unfilled NMerchantSlot instances with null Entry.");

            var wrapped = (NMerchantSlot?)safeWrappedMethod.Invoke(null, [withUnfilled, 0, 1]);
            Require(ReferenceEquals(wrapped, unfilledSlotA),
                "SafeGetWrappedStockedSlotInRow should fall back to row[idx] without throwing when all entries are null.");

            var closest = (Control?)safeClosestMethod.Invoke(null, [0, withUnfilled]);
            Require(closest == null,
                "SafeGetClosestStockedSlot should return null without throwing when all entries are null.");

            // On v0.114+/v0.115+, invoke the actual Harmony-patched private vanilla methods directly.
            MethodInfo? wrappedMethod = AccessTools.Method(
                typeof(NMerchantInventory),
                "GetWrappedStockedSlotInRow",
                [typeof(List<NMerchantSlot>), typeof(int), typeof(int)]);
            if (wrappedMethod != null)
            {
                object? wrappedResult = wrappedMethod.Invoke(null, [withUnfilled, 0, 1]);
                Require(ReferenceEquals(wrappedResult, unfilledSlotA),
                    "Patched NMerchantInventory.GetWrappedStockedSlotInRow failed on null-Entry slots.");
            }

            MethodInfo? closestMethod = AccessTools.Method(
                typeof(NMerchantInventory),
                "GetClosestStockedSlot",
                [typeof(int), typeof(List<NMerchantSlot>)]);
            if (closestMethod != null)
            {
                var dummyInventoryNode = new NMerchantInventory();
                try
                {
                    object? closestResult = closestMethod.Invoke(dummyInventoryNode, [0, withUnfilled]);
                    Require(closestResult == null,
                        "Patched NMerchantInventory.GetClosestStockedSlot failed on null-Entry slots.");
                }
                finally
                {
                    dummyInventoryNode.Free();
                }
            }
        }
        finally
        {
            unfilledSlotB.Free();
            unfilledSlotA.Free();
        }
    }

    private static void VerifyJourneyTrainAllEncountersAndCorridorRoomGenScope()
    {
        // Regression (2026-12-15 / Journey railway combat "Missing event source for combat"):
        // ThingsJourney.AllEncounters, ModelDb.AllEncounters, and UnlockState.all must expose
        // enabled Train Regular/Elite encounters during normal runtime so third-party mods
        // indexing act encounters do not misclassify railway combats as event-only combats,
        // while ActModel.GenerateRooms isolates Corridor RoomSet via IsJourneyCorridorRoomGenScope.
        MethodInfo? generateRoomsMethod = typeof(ActModel)
            .GetMethods(BindingFlags.Instance | BindingFlags.Public)
            .FirstOrDefault(m =>
                m.Name == nameof(ActModel.GenerateRooms) &&
                m.GetParameters() is { Length: >= 3 } ps &&
                ps[0].ParameterType == typeof(Rng));
        Require(generateRoomsMethod != null, "Could not locate ActModel.GenerateRooms.");
        Patches? patchInfo = Harmony.GetPatchInfo(generateRoomsMethod!);
        Require(patchInfo != null &&
                patchInfo.Prefixes.Any(p => p.PatchMethod.DeclaringType?.Name == "JourneyCorridorRoomGenerationScopePatch") &&
                patchInfo.Finalizers.Any(p => p.PatchMethod.DeclaringType?.Name == "JourneyCorridorRoomGenerationScopePatch"),
            "JourneyCorridorRoomGenerationScopePatch Prefix/Finalizer was not installed on ActModel.GenerateRooms.");

        Type catalogType = typeof(STS2_ThingsInit).Assembly
            .GetType("STS2_Things.Hooks.MonsterEncounterCatalog", throwOnError: true)!;
        PropertyInfo isCorridorGenProp = catalogType.GetProperty(
            "IsJourneyCorridorRoomGenScope", BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic)!;
        MethodInfo enterUnfiltered = catalogType.GetMethod(
            "EnterUnfilteredCatalogScope", BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic)!;
        MethodInfo exitUnfiltered = catalogType.GetMethod(
            "ExitUnfilteredCatalogScope", BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic)!;
        FieldInfo actRoomsField = typeof(ActModel).GetField("_rooms", BindingFlags.Instance | BindingFlags.NonPublic)!;

        bool prevSignalman = ThingsModConfig.GetBool(ThingsModConfig.EncounterFoghornSignalmanEnabled);
        ThingsModConfig.SetValue(ThingsModConfig.EncounterFoghornSignalmanEnabled, true);
        try
        {
            var journey = (ThingsJourney)ModelDb.Act<ThingsJourney>().ToMutable();
            EncounterModel[] runtimeAll = journey.AllEncounters.ToArray();
            EncounterModel[] trainPool = ThingsJourney.AllTrainRegularEncounters
                .Concat(ThingsJourney.AllTrainEliteEncounters)
                .ToArray();
            Require(trainPool.Length == 7, $"Expected 7 Journey Train Regular/Elite encounters, got {trainPool.Length}.");

            foreach (EncounterModel trainEnc in trainPool)
            {
                Require(runtimeAll.Any(e => e.Id == trainEnc.Id),
                    $"ThingsJourney.AllEncounters missing Train encounter {trainEnc.Id} during normal runtime.");
                Require(ModelDb.AllEncounters.Any(e => e.Id == trainEnc.Id),
                    $"ModelDb.AllEncounters missing Train encounter {trainEnc.Id} during normal runtime.");
                Require(UnlockState.all.HasSeenEncounter(trainEnc),
                    $"UnlockState.all missing Train encounter {trainEnc.Id}.");
            }

            journey.GenerateRooms(new Rng(88421UL), UnlockState.all);
            Require(!(bool)isCorridorGenProp.GetValue(null)!,
                "IsJourneyCorridorRoomGenScope remained true after ThingsJourney.GenerateRooms.");
            var rooms = (RoomSet)actRoomsField.GetValue(journey)!;
            Require(rooms.normalEncounters.Count > 0 &&
                    rooms.normalEncounters.All(e => !ThingsJourney.IsTrainExclusiveNonBossEncounter(e)),
                "ThingsJourney.GenerateRooms leaked a Train-exclusive encounter into Corridor normalEncounters.");
            Require(rooms.eliteEncounters.Count > 0 &&
                    rooms.eliteEncounters.All(e => !ThingsJourney.IsTrainExclusiveNonBossEncounter(e)),
                "ThingsJourney.GenerateRooms leaked a Train-exclusive encounter into Corridor eliteEncounters.");

            // Corridor room generation must never pollute the normal runtime cache.
            Require(journey.AllEncounters.Any(e => e.Id == ModelDb.Encounter<ThingsFoghornSignalmanEncounter>().Id) &&
                    journey.AllEncounters.Any(e => e.Id == ModelDb.Encounter<ThingsCoalbellyFurnaceEncounter>().Id),
                "ThingsJourney.AllEncounters lost Train encounters after GenerateRooms().");

            // Disabling a Train encounter removes it from filtered runtime pool while keeping UnfilteredCatalogScope intact.
            ModelId signalmanId = ModelDb.Encounter<ThingsFoghornSignalmanEncounter>().Id;
            ThingsModConfig.SetValue(ThingsModConfig.EncounterFoghornSignalmanEnabled, false);
            Require(journey.AllEncounters.All(e => e.Id != signalmanId),
                "Disabling Signalman did not hide it from filtered ThingsJourney.AllEncounters.");
            enterUnfiltered.Invoke(null, null);
            try
            {
                Require(journey.AllEncounters.Any(e => e.Id == signalmanId),
                    "UnfilteredCatalogScope hid disabled Signalman.");
            }
            finally
            {
                exitUnfiltered.Invoke(null, null);
            }
        }
        finally
        {
            ThingsModConfig.SetValue(ThingsModConfig.EncounterFoghornSignalmanEnabled, prevSignalman);
        }
    }

    private static async Task VerifyHumanFaceTowerOrphanActiveFaceRecoveryAsync(
        Action<CombatState, Player> activateSyntheticCombat,
        Action deactivateSyntheticCombat)
    {
        // Regression (b318ff59 / Human Face Tower boss softlock):
        // When Wrath, Lament, and Mockery are dead while Bastion remains alive in HIDDEN_MOVE and ActiveFace is
        // null or stuck pointing at dead Mockery, turn start, enemy turn end, move-router roll, and sibling death
        // fallback must all recover ActiveFace -> Bastion so Bastion becomes hittable and rolls an active move.
        Player player = Player.CreateForNewRun<Ironclad>(UnlockState.all, 9101UL);
        RunState runState = RunState.CreateForTest([player], seed: "TOWER_ORPHAN_RECOVERY");
        var encounter = (ThingsHumanFaceTowerBossEncounter)ModelDb.Encounter<ThingsHumanFaceTowerBossEncounter>().ToMutable();
        var room = new CombatRoom(encounter, runState);
        runState.PushRoom(room);
        player.ResetCombatState();
        room.CombatState.AddPlayer(player);

        IReadOnlyList<(MonsterModel Monster, string? Slot)> initial = HumanFaceTowerController.CreateInitial();
        var faces = new List<ThingsHumanFaceTowerFace>(4);
        foreach ((MonsterModel monster, string? slot) in initial)
        {
            Creature creature = room.CombatState.CreateCreature(monster, CombatSide.Enemy, slot);
            room.CombatState.AddCreature(creature);
            faces.Add((ThingsHumanFaceTowerFace)monster);
        }

        ThingsHumanFaceTowerFace wrath = faces[0];
        ThingsHumanFaceTowerFace lament = faces[1];
        ThingsHumanFaceTowerFace bastion = faces[2];
        ThingsHumanFaceTowerFace mockery = faces[3];
        HumanFaceTowerController ctrl = bastion.Controller
            ?? throw new InvalidOperationException("HumanFaceTower faces missing shared controller.");

        activateSyntheticCombat(room.CombatState, player);
        try
        {
            foreach (ThingsHumanFaceTowerFace face in faces)
            {
                face.SetUpForCombat();
                face.RollMove([player.Creature]);
                await face.AfterAddedToRoom();
            }

            // Kill Wrath, Lament, and Mockery directly to leave only Bastion alive & hidden, simulating b318ff59.
            wrath.Creature.SetCurrentHpInternal(0m);
            lament.Creature.SetCurrentHpInternal(0m);
            mockery.Creature.SetCurrentHpInternal(0m);
            room.CombatState.RemoveCreature(wrath.Creature);
            room.CombatState.RemoveCreature(lament.Creature);
            room.CombatState.RemoveCreature(mockery.Creature);

            // Case 1: ActiveFace == null, Bastion hidden -> OnSideTurnStartAsync recovers Bastion & exits HIDDEN_MOVE.
            PropertyInfo activeFaceProp = typeof(HumanFaceTowerController).GetProperty(nameof(HumanFaceTowerController.ActiveFace))!;
            MethodInfo resetToHidden = typeof(ThingsHumanFaceTowerFace).GetMethod(
                "ResetStateMachineToHiddenAfterRotation",
                BindingFlags.Instance | BindingFlags.NonPublic)!;
            activeFaceProp.SetValue(ctrl, null);
            resetToHidden.Invoke(bastion, null);
            Require(!bastion.IsActiveFace && !bastion.ShouldAllowHitting(bastion.Creature) && bastion.NextMove?.StateId == "HIDDEN_MOVE",
                "Precondition failed: Bastion should start hidden and unhittable when ActiveFace is null.");

            var choiceContext = new BlockingPlayerChoiceContext();
            await ctrl.OnSideTurnStartAsync(bastion, choiceContext);
            Require(ReferenceEquals(ctrl.ActiveFace, bastion) && bastion.IsActiveFace,
                "OnSideTurnStartAsync failed to recover orphan Bastion into ActiveFace.");
            Require(bastion.ShouldAllowHitting(bastion.Creature) && bastion.ShouldAllowTargeting(bastion.Creature),
                "Recovered Bastion must immediately become hittable and targetable.");
            Require(bastion.NextMove != null && bastion.NextMove.StateId != "HIDDEN_MOVE",
                $"Recovered Bastion must roll an active move instead of HIDDEN_MOVE, got {bastion.NextMove?.StateId ?? "<null>"}.");

            // Case 2: ActiveFace stuck on dead Mockery -> OnEnemySideTurnEndedAsync recovers Bastion.
            activeFaceProp.SetValue(ctrl, mockery);
            resetToHidden.Invoke(bastion, null);
            await ctrl.OnEnemySideTurnEndedAsync(bastion, choiceContext);
            Require(ReferenceEquals(ctrl.ActiveFace, bastion) && bastion.IsActiveFace && bastion.NextMove?.StateId != "HIDDEN_MOVE",
                "OnEnemySideTurnEndedAsync failed to recover Bastion when ActiveFace pointed to dead Mockery.");

            // Case 3: ActiveFace stuck on dead Mockery -> MoveRouter RollMove immediately recovers Bastion.
            activeFaceProp.SetValue(ctrl, mockery);
            resetToHidden.Invoke(bastion, null);
            bastion.RollMove([player.Creature]);
            Require(ReferenceEquals(ctrl.ActiveFace, bastion) && bastion.IsActiveFace && bastion.NextMove?.StateId != "HIDDEN_MOVE",
                $"MoveRouter RollMove failed to self-heal orphan Bastion, active={ctrl.ActiveFace?.Id.Entry ?? "<null>"}, move={bastion.NextMove?.StateId ?? "<null>"}.");

            // Case 4: Sibling AfterDeath fallback promotes Bastion even if dead Mockery's own AfterDeath never ran.
            activeFaceProp.SetValue(ctrl, mockery);
            resetToHidden.Invoke(bastion, null);
            FieldInfo deathHandledField = typeof(ThingsHumanFaceTowerFace).GetField("_deathHandled", BindingFlags.Instance | BindingFlags.NonPublic)!;
            deathHandledField.SetValue(mockery, false);
#if STS2_V113_1
            await bastion.AfterDeath(choiceContext, mockery.Creature, null, wasRemovalPrevented: false, deathAnimLength: 0f);
#else
            await bastion.AfterDeath(choiceContext, mockery.Creature, wasRemovalPrevented: false, deathAnimLength: 0f);
#endif
            Require(ReferenceEquals(ctrl.ActiveFace, bastion) && bastion.IsActiveFace && bastion.ShouldAllowHitting(bastion.Creature),
                "Sibling AfterDeath fallback failed to promote Bastion when Mockery died.");
        }
        finally
        {
            deactivateSyntheticCombat();
        }
    }

    private static void VerifyIceCellarDisposedTextureReloadAndGuard()
    {
        // Regression (F2 4d867efc): Leaving a Journey Railway Ice-Cellar shop causes AssetCache.UnloadAssets
        // to dispose the preloaded veil CompressedTexture2D handles. Cached static fields must detect disposed
        // instances via IsInstanceValid and transparently reload them so subsequent shops and LordsParasol
        // never throw ObjectDisposedException inside NMerchantInventory.Open().
        Require(NJourneyRailFrozenSlotVisual.HasAllBlockTexturesLoaded(),
            "Expected all 7 Ice-Cellar frozen slot veil textures to load initially.");

        FieldInfo cardBackField = typeof(NJourneyRailFrozenSlotVisual).GetField("_cardBackTex", NonPublicStatic)!;
        FieldInfo itemBackField = typeof(NJourneyRailFrozenSlotVisual).GetField("_itemBackTex", NonPublicStatic)!;
        FieldInfo cardVeilsField = typeof(NJourneyRailFrozenSlotVisual).GetField("_cardVeilTex", NonPublicStatic)!;
        FieldInfo itemVeilsField = typeof(NJourneyRailFrozenSlotVisual).GetField("_itemVeilTex", NonPublicStatic)!;
        MethodInfo hasValidCached = typeof(NJourneyRailFrozenSlotVisual).GetMethod("HasValidCachedBlockTextures", NonPublicStatic)!;

        Require((bool)hasValidCached.Invoke(null, null)!,
            "HasValidCachedBlockTextures should be true right after initial load.");

        var cardBack = (Texture2D?)cardBackField.GetValue(null);
        var itemBack = (Texture2D?)itemBackField.GetValue(null);
        var cardVeils = (Texture2D?[])cardVeilsField.GetValue(null)!;
        var itemVeils = (Texture2D?[])itemVeilsField.GetValue(null)!;
        Require(cardBack != null && itemBack != null && cardVeils[0] != null && itemVeils[0] != null,
            "Static veil texture slots should be populated after initial load.");

        // Simulate vanilla AssetCache.UnloadAssets -> DisposeAtEndOfFrame disposing the cached handles.
        cardBack!.Dispose();
        itemBack!.Dispose();
        cardVeils[0]!.Dispose();
        itemVeils[0]!.Dispose();

        Require(!(bool)hasValidCached.Invoke(null, null)!,
            "HasValidCachedBlockTextures must return false once cached Texture2D handles are disposed.");

        // Reloading must detect the disposed handles and fetch fresh valid textures without throwing.
        Require(NJourneyRailFrozenSlotVisual.HasAllBlockTexturesLoaded(),
            "HasAllBlockTexturesLoaded failed to recover after static textures were disposed.");
        Require((bool)hasValidCached.Invoke(null, null)!,
            "HasValidCachedBlockTextures should be true after reloading disposed veil textures.");

        var mockContainer = new Node2D { Name = "IceCellarDisposeProbeHost" };
        var mockVisual = new Node2D { Name = "MockCardVisual" };
        mockContainer.AddChild(mockVisual);
        try
        {
            NJourneyRailFrozenSlotVisual veil = NJourneyRailFrozenSlotVisual.AttachToMockContainer(
                mockContainer,
                mockVisual,
                JourneyFrozenSlotKind.Card,
                variantIndex: 0,
                offset: Vector2.Zero,
                scale: Vector2.One,
                flipH: false,
                rotDeg: 0f);
            veil._Ready();

            Sprite2D? backSprite = mockContainer.GetNodeOrNull<Sprite2D>(NJourneyRailFrozenSlotVisual.BackNodeName);
            Sprite2D? frontSprite = veil.GetNodeOrNull<Sprite2D>("IceFrontSprite");
            Require(backSprite != null && GodotObject.IsInstanceValid(backSprite.Texture),
                "Reloaded back veil Sprite2D should hold a valid Texture2D.");
            Require(frontSprite != null && GodotObject.IsInstanceValid(frontSprite.Texture),
                "Reloaded front veil Sprite2D should hold a valid Texture2D.");
        }
        finally
        {
            mockContainer.Free();
        }
    }

    private static void VerifyCorridorBackgroundDisposedSpineGuard()
    {
        // Regression (F2 4689cc2f / fault-08bfcb38-31): Third-party form/skin mods or ReturnToMainMenu teardown
        // can dispose a creature's underlying SpineSprite Node2D before NJourneyCorridorBackground.UnbindActor runs.
        MethodInfo isValid = typeof(NJourneyCorridorBackground).GetMethod("IsSpineBodyValid", NonPublicStatic)!;
        MethodInfo tryGet = typeof(NJourneyCorridorBackground).GetMethod("TryGetNormalMaterial", NonPublicStatic)!;
        MethodInfo trySet = typeof(NJourneyCorridorBackground).GetMethod("TrySetNormalMaterial", NonPublicStatic)!;

        var fakeSpineNode = new Node2D { Name = "DisposedSpineProbeNode" };
        var megaSprite = (MegaSprite)RuntimeHelpers.GetUninitializedObject(typeof(MegaSprite));
        typeof(MegaSpineBinding).GetProperty(nameof(MegaSpineBinding.BoundObject))!
            .SetValue(megaSprite, fakeSpineNode);
        Require((bool)isValid.Invoke(null, [megaSprite])!,
            "IsSpineBodyValid should return true for a live Node2D-backed MegaSprite.");

        fakeSpineNode.Free();

        Require(!(bool)isValid.Invoke(null, [megaSprite])!,
            "IsSpineBodyValid must return false after the underlying Node2D is freed.");

        object?[] getArgs = [megaSprite, null];
        bool gotMat = (bool)tryGet.Invoke(null, getArgs)!;
        Require(!gotMat && getArgs[1] == null,
            "TryGetNormalMaterial must return false cleanly without throwing on a disposed MegaSprite.");

        bool setMat = (bool)trySet.Invoke(null, [megaSprite, null])!;
        Require(!setMat,
            "TrySetNormalMaterial must return false cleanly without throwing on a disposed MegaSprite.");
    }

    private static async Task VerifyEnemyRevivePowerBuffTheftAndRemovalAsync(
        Action<CombatState, Player> activateSyntheticCombat,
        Action deactivateSyntheticCombat)
    {
        // Regression (F2 4689cc2f): When a third-party mod steals or removes ThingsTetraRefoldPower (or sibling
        // enemy-revive/split powers) onto a player or strips it from TetraConstruct, combat must NEVER softlock.
        Player player = Player.CreateForNewRun<Ironclad>(UnlockState.all, 9202UL);
        RunState runState = RunState.CreateForTest([player], seed: "TETRA_BUFF_THEFT_GUARD");
        var encounter = (ThingsTetraConstructWeak)ModelDb.Encounter<ThingsTetraConstructWeak>().ToMutable();
        var room = new CombatRoom(encounter, runState);
        runState.PushRoom(room);
        player.ResetCombatState();
        room.CombatState.AddPlayer(player);

        var tetra = (ThingsTetraConstruct)ModelDb.Monster<ThingsTetraConstruct>().ToMutable();
        Creature tetraCreature = room.CombatState.CreateCreature(tetra, CombatSide.Enemy, "tetra");
        room.CombatState.AddCreature(tetraCreature);

        activateSyntheticCombat(room.CombatState, player);
        try
        {
            tetra.SetUpForCombat();
            tetra.RollMove([player.Creature]);
            await tetra.AfterAddedToRoom();

            var choiceContext = new BlockingPlayerChoiceContext();

            // 1. Baseline: Tetra holds ThingsTetraRefoldPower -> blocks combat end and normal death removal.
            ThingsTetraRefoldPower? tetraRefold = tetraCreature.GetPower<ThingsTetraRefoldPower>();
            Require(tetraRefold != null, "Precondition failed: Tetra should start with ThingsTetraRefoldPower.");
            Require(tetraRefold!.ShouldStopCombatFromEnding(),
                "Active ThingsTetraRefoldPower on enemy Tetra must keep combat from ending before Phase 2.");
            Require(!tetraRefold.ShouldCreatureBeRemovedFromCombatAfterDeath(tetraCreature),
                "Active ThingsTetraRefoldPower on enemy Tetra must prevent removal on Phase 1 death.");
            Require(!tetraRefold.ShouldOwnerDeathTriggerFatal(),
                "Active ThingsTetraRefoldPower on enemy Tetra must suppress fatal on Phase 1 collapse.");
            Require(!tetra.ShouldDisappearFromDoom,
                "Enemy Tetra with active Refold power should not disappear from Doom in Phase 1.");

            // 2. Third-party buff theft: strip ThingsTetraRefoldPower from Tetra and apply it onto Player.
            await PowerCmd.Remove(tetraRefold);
            ThingsTetraRefoldPower? stolenRefold = await PowerCmd.Apply<ThingsTetraRefoldPower>(
                choiceContext, player.Creature, 1m, player.Creature, null);
            Require(stolenRefold != null, "Failed to apply stolen ThingsTetraRefoldPower onto Player.");
            Require(!stolenRefold!.ShouldStopCombatFromEnding(),
                "Stolen ThingsTetraRefoldPower on Player must NOT stop combat from ending.");
            Require(stolenRefold.ShouldCreatureBeRemovedFromCombatAfterDeath(player.Creature),
                "Stolen ThingsTetraRefoldPower on Player must NOT block normal death removal.");
            Require(stolenRefold.ShouldPowerBeRemovedAfterOwnerDeath(),
                "Stolen ThingsTetraRefoldPower on Player must NOT persist after owner death.");
            Require(stolenRefold.ShouldOwnerDeathTriggerFatal(),
                "Stolen ThingsTetraRefoldPower on Player must NOT suppress fatal triggers.");
            Require(!Hook.ShouldStopCombatFromEnding(room.CombatState),
                "CombatState with stolen ThingsTetraRefoldPower on Player must allow combat to end.");
            Require(tetra.ShouldDisappearFromDoom,
                "Enemy Tetra whose Refold power was removed must allow Doom disappearance.");
            await PowerCmd.Remove(stolenRefold);

            // 3. Sibling enemy-revive / split powers stolen onto Player must also never block combat end.
            ThingsSoulRoesPower? stolenRoes = await PowerCmd.Apply<ThingsSoulRoesPower>(
                choiceContext, player.Creature, 3m, player.Creature, null);
            ThingsCrumblingPillarPower? stolenPillar = await PowerCmd.Apply<ThingsCrumblingPillarPower>(
                choiceContext, player.Creature, 1m, player.Creature, null);
            ThingsCelestialCyclePower? stolenCycle = await PowerCmd.Apply<ThingsCelestialCyclePower>(
                choiceContext, player.Creature, 1m, player.Creature, null);
            ThingsChromaticFissionPower? stolenFission = await PowerCmd.Apply<ThingsChromaticFissionPower>(
                choiceContext, player.Creature, 1m, player.Creature, null);

            Require(stolenRoes != null && !stolenRoes.ShouldStopCombatFromEnding(),
                "Stolen ThingsSoulRoesPower on Player must NOT stop combat from ending.");
            Require(stolenPillar != null && !stolenPillar.ShouldStopCombatFromEnding() && stolenPillar.ShouldOwnerDeathTriggerFatal(),
                "Stolen ThingsCrumblingPillarPower on Player must NOT stop combat end or suppress fatal.");
            Require(stolenCycle != null && !stolenCycle.ShouldStopCombatFromEnding() && stolenCycle.ShouldOwnerDeathTriggerFatal(),
                "Stolen ThingsCelestialCyclePower on Player must NOT stop combat end or suppress fatal.");
            Require(stolenFission != null && !stolenFission.ShouldStopCombatFromEnding(),
                "Stolen ThingsChromaticFissionPower on Player must NOT stop combat from ending.");
            Require(!Hook.ShouldStopCombatFromEnding(room.CombatState),
                "CombatState with stolen sibling enemy powers on Player must allow combat to end.");

            await PowerCmd.Remove(stolenRoes!);
            await PowerCmd.Remove(stolenPillar!);
            await PowerCmd.Remove(stolenCycle!);
            await PowerCmd.Remove(stolenFission!);

            // 4. Stripping ThingsTetraRefoldPower AFTER Tetra already collapsed to 0 HP awaiting Refold
            // must cleanly detach the dead husk and unblock combat end.
            ThingsTetraRefoldPower? reappliedRefold = await PowerCmd.Apply<ThingsTetraRefoldPower>(
                choiceContext, tetraCreature, 1m, tetraCreature, null);
            Require(reappliedRefold != null, "Failed to re-apply ThingsTetraRefoldPower onto Tetra.");
            tetraCreature.SetCurrentHpInternal(0m);
#if STS2_V113_1
            await reappliedRefold!.AfterDeath(choiceContext, tetraCreature, null, wasRemovalPrevented: false, deathAnimLength: 0f);
#else
            await reappliedRefold!.AfterDeath(choiceContext, tetraCreature, wasRemovalPrevented: false, deathAnimLength: 0f);
#endif
            Require(reappliedRefold.IsReviving && tetraCreature.IsDead && room.CombatState.ContainsCreature(tetraCreature),
                "Precondition failed: collapsed Tetra should be dead, reviving, and still in CombatState.");

            await PowerCmd.Remove(reappliedRefold);
            Require(!reappliedRefold.IsReviving,
                "Removing ThingsTetraRefoldPower from collapsed Tetra must clear IsReviving.");
            Require(!room.CombatState.ContainsCreature(tetraCreature),
                "Removing ThingsTetraRefoldPower from collapsed 0-HP Tetra must remove the dead husk from CombatState.");
            Require(!Hook.ShouldStopCombatFromEnding(room.CombatState),
                "CombatState must allow Victory immediately after collapsed Tetra loses ThingsTetraRefoldPower.");

            // 5. Normal Refold transition must keep ShouldStopCombatFromEnding() true AFTER IsHexaForm flips
            // and BEFORE CreatureCmd.Heal restores HP above 0 (so Phase 2 Hexa unfold never aborts early).
            var tetra2 = (ThingsTetraConstruct)ModelDb.Monster<ThingsTetraConstruct>().ToMutable();
            Creature tetra2Creature = room.CombatState.CreateCreature(tetra2, CombatSide.Enemy, "tetra");
            room.CombatState.AddCreature(tetra2Creature);
            tetra2.SetUpForCombat();
            tetra2.RollMove([player.Creature]);
            await tetra2.AfterAddedToRoom();
            ThingsTetraRefoldPower refold2 = tetra2Creature.GetPower<ThingsTetraRefoldPower>()!;
            tetra2Creature.SetCurrentHpInternal(0m);
#if STS2_V113_1
            await refold2.AfterDeath(choiceContext, tetra2Creature, null, wasRemovalPrevented: false, deathAnimLength: 0f);
#else
            await refold2.AfterDeath(choiceContext, tetra2Creature, wasRemovalPrevented: false, deathAnimLength: 0f);
#endif
            Require(refold2.IsReviving && Hook.ShouldStopCombatFromEnding(room.CombatState),
                "Collapsed Tetra must hold combat open while awaiting RefoldMove.");
            // Simulate RefoldMove midpoint: IsHexaForm becomes true while HP is still 0 and _isReviving is still true.
            typeof(ThingsTetraConstruct).GetProperty(nameof(ThingsTetraConstruct.IsHexaForm))!
                .SetValue(tetra2, true);
            Require(refold2.ShouldStopCombatFromEnding() && Hook.ShouldStopCombatFromEnding(room.CombatState),
                "Mid-Refold Tetra (IsHexaForm=true, HP=0, IsReviving=true) must STILL keep combat open until Heal completes.");
            refold2.CompleteRevive();
            Require(!refold2.ShouldStopCombatFromEnding(),
                "Completed Refold (IsHexaForm=true, IsReviving=false) must release combat-end hold.");
        }
        finally
        {
            deactivateSyntheticCombat();
        }
    }

    public static void VerifySfxOverridesAndGravetideUid()
    {
        var hatchling = (ThingsLagavulinHatchling)ModelDb.Monster<ThingsLagavulinHatchling>().ToMutable();
        Require(hatchling.DeathSfx == "event:/sfx/enemy/enemy_attacks/lagavulin_matriarch/lagavulin_matriarch_die",
            $"ThingsLagavulinHatchling.DeathSfx must point to valid FMOD bank event, got '{hatchling.DeathSfx}'.");

        var scarab = (ThingsGildedScarab)ModelDb.Monster<ThingsGildedScarab>().ToMutable();
        Require(scarab.DeathSfx == "event:/sfx/enemy/enemy_attacks/shrinker_beetle/shrinker_beetle_die",
            $"ThingsGildedScarab.DeathSfx must point to valid FMOD bank event, got '{scarab.DeathSfx}'.");
        PropertyInfo castSfxProp = typeof(MonsterModel).GetProperty("CastSfx", BindingFlags.Instance | BindingFlags.NonPublic)!;
        string? scarabCastSfx = castSfxProp.GetValue(scarab) as string;
        Require(scarabCastSfx == "event:/sfx/enemy/enemy_attacks/shrinker_beetle/shrinker_beetle_cast",
            $"ThingsGildedScarab.CastSfx must point to valid FMOD bank event, got '{scarabCastSfx}'.");

        var propMonster = (ThingsCombatPropMonster)ModelDb.Monster<ThingsCombatPropMonster>().ToMutable();
        Require(!propMonster.HasDeathSfx,
            "ThingsCombatPropMonster.HasDeathSfx must be false so props never query nonexistent FMOD death events.");

        const string gravetideSkelPath =
            "res://STS2_Things/animations/monsters/gravetide_slug/gravetide_slug_skel_data.tres";
        Require(Godot.FileAccess.FileExists(gravetideSkelPath),
            $"Mounted PCK is missing {gravetideSkelPath}.");
        string gravetideSkelText = Godot.FileAccess.GetFileAsString(gravetideSkelPath);
        Require(gravetideSkelText.Contains("res://animations/monsters/corpse_slug/corpse_slug.skel", StringComparison.Ordinal) &&
                !gravetideSkelText.Contains("uid://", StringComparison.Ordinal),
            "gravetide_slug_skel_data.tres must reference corpse_slug.skel without a stale vanilla uid:// attribute.");
    }

    public static void VerifyCorsairAndSignalmanDepthFailSafe(Node host)
    {
        // Regression (F2 1eb77c42): External background patches (e.g. shifted BgContainer Z, hidden Layer_00,
        // sibling full-screen backdrop, or replaced train background) must NEVER hide Corsair Galleon /
        // anchors / zipline cables behind the background layer.
        var sceneContainer = new Control { Name = "MockSceneContainer", ZAsRelative = true, ZIndex = -10 };
        var bgContainer = new Control { Name = "BgContainer", ZAsRelative = true, ZIndex = 12 };
        var enemyContainer = new Control { Name = "EnemyContainer", ZAsRelative = true, ZIndex = 0 };
        var isolatedEnemyContainer = new Control { Name = "IsolatedEnemyContainer", ZAsRelative = true, ZIndex = 0 };

        var trainBg = new NJourneyTrainBackground { Name = "MockJourneyTrainBg", ZAsRelative = true, ZIndex = 0 };
        var layer00 = new Control { Name = "Layer_00", ZAsRelative = true, ZIndex = -2 };
        trainBg.AddChild(layer00);

        bgContainer.AddChild(trainBg);
        sceneContainer.AddChild(bgContainer);
        sceneContainer.AddChild(enemyContainer);
        host.AddChild(sceneContainer);
        host.AddChild(isolatedEnemyContainer);

        MethodInfo tryGetLayer00EffZ = typeof(NJourneyTrainBackground).GetMethod(
            "TryGetLayer00EffectiveZ",
            BindingFlags.Instance | BindingFlags.NonPublic)!;
        MethodInfo isDepthSafeFor = typeof(NJourneyTrainBackground).GetMethod(
            "IsCorsairWindowDepthSafeFor",
            BindingFlags.Instance | BindingFlags.NonPublic)!;

        try
        {
            // Case A: BgContainer shifted to +12 -> dynamic Layer_00 Z compensation restores effective -18 < -17.
            NJourneyTrainBackground? foundBg = NJourneyTrainBackground.FindActiveBackground(enemyContainer);
            Require(ReferenceEquals(foundBg, trainBg),
                "NJourneyTrainBackground.FindActiveBackground(enemyContainer) must locate train background via ancestor walk.");

            NCorsairZiplineCable? cable = NCorsairZiplineCable.EnsureAttachedToContainer(enemyContainer, null);
            Require(cable != null, "NCorsairZiplineCable failed to attach to mock EnemyContainer.");
            object?[] effArgs = [0];
            bool hasEffZ = (bool)tryGetLayer00EffZ.Invoke(trainBg, effArgs)!;
            int compensatedEffZ = (int)effArgs[0]!;
            Require(hasEffZ && compensatedEffZ == -18,
                $"Dynamic Layer_00 Z compensation expected effective -18 with BgContainer Z=+12, got {compensatedEffZ} (local Z={layer00.ZIndex}).");
            Require((bool)isDepthSafeFor.Invoke(trainBg, [enemyContainer, NCorsairZiplineCable.ShipZIndex])!,
                "Compensated Layer_00 must be reported safe for Corsair window depth sandwich.");
            Require(cable!.ZIndex == NCorsairZiplineCable.CableZIndex,
                $"Safe depth sandwich expected cable ZIndex={NCorsairZiplineCable.CableZIndex}, got {cable.ZIndex}.");

            // Case B: External mod injects a visible sibling backdrop inside BgContainer at ZIndex=0 (effective +2 >= -17)
            // -> depth sandwich is unsafe -> fail-safe keeps cable at ZIndex=0 instead of hiding behind it.
            var externalBackdrop = new ColorRect { Name = "ExternalCharacterBackdrop", ZAsRelative = true, ZIndex = 0, Visible = true };
            bgContainer.AddChild(externalBackdrop);
            Require(!(bool)isDepthSafeFor.Invoke(trainBg, [enemyContainer, NCorsairZiplineCable.ShipZIndex])!,
                "Visible sibling backdrop inside BgContainer at >= ShipZIndex must mark depth sandwich unsafe.");
            cable.EnforceCombatZOrder();
            Require(cable.ZIndex == 0,
                $"Unsafe sibling backdrop fail-safe expected cable ZIndex=0, got {cable.ZIndex}.");
            externalBackdrop.Visible = false;

            // Case C: External mod hides Layer_00 -> depth sandwich is unsafe -> fail-safe keeps cable at ZIndex=0.
            layer00.Visible = false;
            Require(!(bool)isDepthSafeFor.Invoke(trainBg, [enemyContainer, NCorsairZiplineCable.ShipZIndex])!,
                "Hidden Layer_00 must mark depth sandwich unsafe.");
            cable.EnforceCombatZOrder();
            Require(cable.ZIndex == 0,
                $"Hidden Layer_00 fail-safe expected cable ZIndex=0, got {cable.ZIndex}.");

            // Restore visibility and remove trainBg completely to verify Case D (no train background at all).
            layer00.Visible = true;
            bgContainer.RemoveChild(trainBg);
            trainBg.Free();

            NCorsairZiplineCable? isolatedCable = NCorsairZiplineCable.EnsureAttachedToContainer(isolatedEnemyContainer, null);
            Require(isolatedCable != null && isolatedCable.ZIndex == 0,
                $"Missing NJourneyTrainBackground fail-safe expected cable ZIndex=0, got {isolatedCable?.ZIndex}.");
        }
        finally
        {
            if (GodotObject.IsInstanceValid(isolatedEnemyContainer))
                isolatedEnemyContainer.Free();
            if (GodotObject.IsInstanceValid(sceneContainer))
                sceneContainer.Free();
        }
    }

    private static async Task VerifyArmorSiphonDoesNotWastePorcelainSealAsync(
        Action<CombatState, Player> activateSyntheticCombat,
        Action deactivateSyntheticCombat)
    {
        // Regression (2026-12-25 player report): ThingsScalePeeler's end-of-turn ThingsArmorSiphonPower
        // drains residual player Block as a power effect (remover: null) and must NOT waste ThingsPorcelainSeal,
        // whereas real enemy attack damage breaking Block right afterward must still trigger ThingsPorcelainSeal.
        Player player = Player.CreateForNewRun<Ironclad>(UnlockState.all, 9210UL);
        RunState runState = RunState.CreateForTest([player], seed: "ARMOR_SIPHON_PORCELAIN_SEAL");
        var encounter = (ThingsScalePeelerWeak)ModelDb.Encounter<ThingsScalePeelerWeak>().ToMutable();
        var room = new CombatRoom(encounter, runState);
        runState.PushRoom(room);
        player.ResetCombatState();
        room.CombatState.AddPlayer(player);

        var peeler = (ThingsScalePeeler)ModelDb.Monster<ThingsScalePeeler>().ToMutable();
        Creature peelerCreature = room.CombatState.CreateCreature(peeler, CombatSide.Enemy, "peeler");
        room.CombatState.AddCreature(peelerCreature);

        activateSyntheticCombat(room.CombatState, player);
        try
        {
            peeler.SetUpForCombat();
            peeler.RollMove([player.Creature]);
            await peeler.AfterAddedToRoom();
            await peeler.BeforeCombatStart();

            var choiceContext = new BlockingPlayerChoiceContext();
            ThingsArmorSiphonPower? siphonPower = peelerCreature.GetPower<ThingsArmorSiphonPower>();
            Require(siphonPower != null, "Precondition failed: ThingsScalePeeler did not start with ThingsArmorSiphonPower.");

            await PotionCmd.TryToProcure(ModelDb.Potion<ThingsPorcelainSeal>().ToMutable(), player);
            await CreatureCmd.GainBlock(player.Creature, 12m, ValueProp.Unpowered, null);
            Require(player.Potions.OfType<ThingsPorcelainSeal>().Count() == 1 && player.Creature.Block == 12,
                "Precondition failed: player should hold 1 ThingsPorcelainSeal and 12 Block.");

            await siphonPower!.AfterSideTurnEnd(choiceContext, CombatSide.Enemy, [peelerCreature]);

            Require(player.Creature.Block == 0,
                $"Armor Siphon should drain all 12 player Block, remaining={player.Creature.Block}.");
            Require(peelerCreature.Block >= 12,
                $"Armor Siphon should transfer siphoned Block to Wyrm, got {peelerCreature.Block}.");
            Require(player.Potions.OfType<ThingsPorcelainSeal>().Count() == 1,
                "Armor Siphon end-of-turn Block drain must NOT consume ThingsPorcelainSeal.");
            Require(peelerCreature.GetPowerAmount<WeakPower>() == 0,
                "Armor Siphon Block drain must NOT apply Weak from ThingsPorcelainSeal.");

            // Verify Porcelain Seal STILL triggers normally when the Wyrm breaks Block with an actual attack.
            int hpBeforeHit = player.Creature.CurrentHp;
            await CreatureCmd.GainBlock(player.Creature, 8m, ValueProp.Unpowered, null);
            await CreatureCmd.Damage(choiceContext, player.Creature, 15m, ValueProp.Move, peelerCreature);
            Require(!player.Potions.OfType<ThingsPorcelainSeal>().Any(),
                "Porcelain Seal should still trigger when enemy attack damage breaks player Block.");
            Require(player.Creature.CurrentHp == hpBeforeHit && player.Creature.Block == 9,
                $"Porcelain Seal should absorb remaining 7 damage via 16 Block (expected hp={hpBeforeHit}, block=9; got hp={player.Creature.CurrentHp}, block={player.Creature.Block}).");
            Require(peelerCreature.GetPowerAmount<WeakPower>() == 2,
                $"Porcelain Seal should apply 2 Weak to attacking Wyrm, got {peelerCreature.GetPowerAmount<WeakPower>()}.");
        }
        finally
        {
            deactivateSyntheticCombat();
        }
    }

    private static async Task VerifyQuirkyHopperStealsEternalCurseNotQuestAsync(
        Action<CombatState, Player> activateSyntheticCombat,
        Action deactivateSyntheticCombat)
    {
        // Regression (2026-12-25 player report + user rule: 不排除永恒牌):
        // Quirky Hopper must prioritize Eternal Curses (AscendersBane) in tier 0 while protecting Quest cards,
        // keep the stolen Eternal Curse on death, and remove it cleanly from the deck on escape.
        Player player = Player.CreateForNewRun<Ironclad>(UnlockState.all, 9211UL);
        RunState runState = RunState.CreateForTest([player], seed: "QUIRKY_ETERNAL_CURSE");
        foreach (CardModel existing in player.Deck.Cards.ToArray())
            player.Deck.RemoveInternal(existing, silent: true);

        CardModel bane = runState.CreateCard<AscendersBane>(player);
        CardModel strike = runState.CreateCard<StrikeIronclad>(player);
        CardModel anger = runState.CreateCard<Anger>(player);
        CardModel quest = runState.CreateCard<ThingsStampBookQuest>(player);
        player.Deck.AddInternal(bane, silent: true);
        player.Deck.AddInternal(strike, silent: true);
        player.Deck.AddInternal(anger, silent: true);
        player.Deck.AddInternal(quest, silent: true);

        var encounter = (ThingsQuirkyHopperWeak)ModelDb.Encounter<ThingsQuirkyHopperWeak>().ToMutable();
        var room = new CombatRoom(encounter, runState);
        runState.PushRoom(room);
        player.ResetCombatState();
        room.CombatState.AddPlayer(player);

        var hopper = (ThingsQuirkyHopper)ModelDb.Monster<ThingsQuirkyHopper>().ToMutable();
        Creature hopperCreature = room.CombatState.CreateCreature(hopper, CombatSide.Enemy, "hopper");
        room.CombatState.AddCreature(hopperCreature);

        MethodInfo selectMethod = typeof(ThingsQuirkyHopper).GetMethod(
            "SelectCardToSteal",
            BindingFlags.Instance | BindingFlags.NonPublic)!;

        activateSyntheticCombat(room.CombatState, player);
        try
        {
            // Populate Draw pile with combat clones linked to DeckVersion (matching real combat setup).
            player.PopulateCombatState(runState.Rng.Shuffle, room.CombatState);

            CardModel? selected = selectMethod.Invoke(hopper, [player]) as CardModel;
            Require(selected is AscendersBane && ReferenceEquals(selected.DeckVersion, bane),
                $"Quirky Hopper must steal Eternal Curse AscendersBane first, got {selected?.Id.Entry ?? "<null>"}.");

            // Quest-only Draw/Discard must yield null.
            foreach (CardModel nonQuest in CardPile.GetCards(player, PileType.Draw, PileType.Discard)
                         .Where(c => c.Rarity != CardRarity.Quest).ToArray())
            {
                await CardPileCmd.RemoveFromCombat(nonQuest);
            }
            CardModel? selectedQuestOnly = selectMethod.Invoke(hopper, [player]) as CardModel;
            Require(selectedQuestOnly is null,
                $"Quirky Hopper must not steal Quest cards, got {selectedQuestOnly?.Id.Entry}.");

            // Verify death retains Eternal Curse in Deck while escape cleanly removes Eternal Curse from Deck.
            var choiceContext = new BlockingPlayerChoiceContext();
            var deathPower = (ThingsQuirkPower)ModelDb.Power<ThingsQuirkPower>().ToMutable();
            int deathAmt = deathPower.ConfigureCardState(player, bane, null);
            await PowerCmd.Apply(choiceContext, deathPower, hopperCreature, deathAmt, hopperCreature, null);
            await deathPower.BeforeDeath(hopperCreature);
            Require(player.Deck.Cards.Contains(bane),
                "Killing Quirky Hopper must keep the escrowed AscendersBane in the player's Deck.");

            var escapePower = (ThingsQuirkPower)ModelDb.Power<ThingsQuirkPower>().ToMutable();
            int escapeAmt = escapePower.ConfigureCardState(player, bane, null);
            await PowerCmd.Apply(choiceContext, escapePower, hopperCreature, escapeAmt, hopperCreature, null);
            await escapePower.ResolveEscape();
            Require(!player.Deck.Cards.Contains(bane),
                "Escaping Quirky Hopper must cleanly remove stolen Eternal Curse AscendersBane from Deck.");
        }
        finally
        {
            deactivateSyntheticCombat();
        }
    }

    private static async Task VerifyFurCoatWithTetraConstructAndChromaticSplitAsync(
        Action<CombatState, Player> activateSyntheticCombat,
        Action deactivateSyntheticCombat)
    {
        // Regression (F2 c12c58af): FurCoat (皮草大衣) marks Monster/Elite rooms so every enemy starts at 1 HP.
        // 1) ThingsTetraConstruct Phase 2 (RefoldMove -> Hexa) must respect FurCoat and unfold at 1 HP (keeping full MaxHp).
        // 2) ThingsChromaticFissionPower split children must preserve FurCoat's 1 HP instead of overwriting back to splitHp.
        var choiceContext = new BlockingPlayerChoiceContext();

        // Subtest A: FurCoat + ThingsTetraConstruct Phase 1 -> RefoldMove -> Phase 2 (1 HP).
        {
            Player player = Player.CreateForNewRun<Ironclad>(UnlockState.all, 9212UL);
            RunState runState = RunState.CreateForTest([player], seed: "FURCOAT_TETRA_REFOLD");
            runState.Map = runState.Act.CreateMap(runState, replaceTreasureWithElites: false);
            FurCoat furCoat = await RelicCmd.Obtain<FurCoat>(player);
            List<MapCoord>? markedCoords = furCoat.GetMarkedCoords();
            Require(markedCoords != null && markedCoords.Count > 0,
                "Precondition failed: FurCoat did not mark any map coordinates.");
            MapCoord markedCoord = markedCoords![0];
            runState.AddVisitedMapCoord(markedCoord);

            var encounter = (ThingsTetraConstructWeak)ModelDb.Encounter<ThingsTetraConstructWeak>().ToMutable();
            runState.AppendToMapPointHistory(MapPointType.Monster, RoomType.Monster, encounter.Id);
            var room = new CombatRoom(encounter, runState);
            runState.PushRoom(room);
            player.ResetCombatState();
            room.CombatState.AddPlayer(player);

            var tetra = (ThingsTetraConstruct)ModelDb.Monster<ThingsTetraConstruct>().ToMutable();
            Creature tetraCreature = room.CombatState.CreateCreature(tetra, CombatSide.Enemy, "tetra");
            room.CombatState.AddCreature(tetraCreature);

            activateSyntheticCombat(room.CombatState, player);
            try
            {
                tetra.SetUpForCombat();
                tetra.RollMove([player.Creature]);
                await tetra.AfterAddedToRoom();
                await furCoat.BeforeCombatStart();

                Require(tetraCreature.CurrentHp == 1,
                    $"FurCoat BeforeCombatStart should reduce Tetra Phase 1 to 1 HP, got {tetraCreature.CurrentHp}.");

                // Kill Phase 1 through real CreatureCmd.Damage so ThingsTetraRefoldPower collapses cleanly.
                await CreatureCmd.Damage(choiceContext, tetraCreature, 5m, ValueProp.Unblockable | ValueProp.Unpowered, player.Creature);
                Require(tetraCreature.IsDead && tetraCreature.GetPower<ThingsTetraRefoldPower>() is { IsReviving: true },
                    "Tetra Phase 1 should collapse into reviving state after 1-HP FurCoat defeat.");

                MethodInfo refoldMove = typeof(ThingsTetraConstruct).GetMethod(
                    "RefoldMove",
                    BindingFlags.Instance | BindingFlags.NonPublic)!;
                await (Task)refoldMove.Invoke(tetra, [new Creature[] { player.Creature }])!;

                Require(tetra.IsHexaForm, "RefoldMove should transition Tetra into Hexa form.");
                Require(tetraCreature.MaxHp >= tetra.SecondFormHp,
                    $"Hexa MaxHp should stay scaled (>= {tetra.SecondFormHp}), got {tetraCreature.MaxHp}.");
                Require(tetraCreature.CurrentHp == 1,
                    $"FurCoat must reduce Tetra Phase 2 (Hexa) to 1 HP after RefoldMove, got {tetraCreature.CurrentHp}/{tetraCreature.MaxHp}.");
            }
            finally
            {
                deactivateSyntheticCombat();
            }
        }

        // Subtest B: FurCoat + ThingsChromaticFissionPower split children keep 1 HP.
        {
            Player player = Player.CreateForNewRun<Ironclad>(UnlockState.all, 9213UL);
            RunState runState = RunState.CreateForTest([player], seed: "FURCOAT_CHROMATIC_SPLIT");
            runState.Map = runState.Act.CreateMap(runState, replaceTreasureWithElites: false);
            FurCoat furCoat = await RelicCmd.Obtain<FurCoat>(player);
            List<MapCoord>? markedCoords = furCoat.GetMarkedCoords();
            Require(markedCoords != null && markedCoords.Count > 0,
                "Precondition failed: FurCoat did not mark any map coordinates for slime subtest.");
            runState.AddVisitedMapCoord(markedCoords![0]);

            var encounter = (ThingsChromaticSlimeWeak)ModelDb.Encounter<ThingsChromaticSlimeWeak>().ToMutable();
            runState.AppendToMapPointHistory(MapPointType.Monster, RoomType.Monster, encounter.Id);
            var room = new CombatRoom(encounter, runState);
            runState.PushRoom(room);
            player.ResetCombatState();
            room.CombatState.AddPlayer(player);

            var largeSlime = (ThingsChromaticSlimeLarge)ModelDb.Monster<ThingsChromaticSlimeLarge>().ToMutable();
            Creature largeCreature = room.CombatState.CreateCreature(largeSlime, CombatSide.Enemy, "large");
            room.CombatState.AddCreature(largeCreature);

            activateSyntheticCombat(room.CombatState, player);
            try
            {
                largeSlime.SetUpForCombat();
                largeSlime.RollMove([player.Creature]);
                await largeSlime.AfterAddedToRoom();
                await largeSlime.BeforeCombatStart();
                await furCoat.BeforeCombatStart();

                Require(largeCreature.CurrentHp == 1,
                    $"FurCoat BeforeCombatStart should reduce Large Chromatic Slime to 1 HP, got {largeCreature.CurrentHp}.");

                await CreatureCmd.Damage(choiceContext, largeCreature, 5m, ValueProp.Unblockable | ValueProp.Unpowered, player.Creature);

                List<Creature> mediumChildren = room.CombatState.Enemies
                    .Where(e => e.IsAlive && e.Monster is ThingsChromaticSlimeMediumBase)
                    .ToList();
                Require(mediumChildren.Count == 2,
                    $"Chromatic Fission should spawn 2 Medium slimes, got {mediumChildren.Count}.");
                foreach (Creature child in mediumChildren)
                {
                    Require(child.MaxHp > 1 && child.CurrentHp == 1,
                        $"FurCoat must keep split child {child.Monster?.Id.Entry} at 1 HP (MaxHp > 1), got {child.CurrentHp}/{child.MaxHp}.");
                }
            }
            finally
            {
                deactivateSyntheticCombat();
            }
        }
    }

    private static void Require(bool condition, string message)
    {
        if (!condition)
            throw new InvalidOperationException("BugFixRegressions: " + message);
    }
}
