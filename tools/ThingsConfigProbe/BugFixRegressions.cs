using System.Reflection;
using System.Reflection.Emit;
using System.Runtime.CompilerServices;
using Godot;
using HarmonyLib;
using MegaCrit.Sts2.Core.Assets;
using MegaCrit.Sts2.Core.Combat;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Creatures;
using MegaCrit.Sts2.Core.Entities.Players;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.Hooks;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Models.Acts;
using MegaCrit.Sts2.Core.Models.Characters;
using MegaCrit.Sts2.Core.Models.Modifiers;
using MegaCrit.Sts2.Core.Nodes.HoverTips;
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
using STS2_Things.Encounters;
using STS2_Things.Events;
using STS2_Things.Hooks;
using STS2_Things.Monsters;
using STS2_Things.Modifiers;
using STS2_Things.Powers;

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
        GD.Print("BUGFIX_REGRESSIONS_PASS groups=17");
    }

    public static async Task RunAsync(
        Action<CombatState, Player> activateSyntheticCombat,
        Action deactivateSyntheticCombat)
    {
        await VerifyHumanFaceTowerOrphanActiveFaceRecoveryAsync(
            activateSyntheticCombat,
            deactivateSyntheticCombat);
        GD.Print("BUGFIX_REGRESSIONS_ASYNC_PASS groups=1");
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

    private static void VerifyAtlasFallbackReentrancyGuard()
    {
        // Regression (Android STS2Mobile AtlasResourceLoader.LoadFallback infinite recursion):
        // Depth-capped guard short-circuits recursive LoadFallback loops cleanly to null while preserving normal loads.
        Assembly asm = typeof(STS2_ThingsInit).Assembly;
        Type guardType = asm.GetType("STS2_Things.Hooks.AtlasFallbackReentrancyGuardPatch", throwOnError: true)!;
        FieldInfo depthField = guardType.GetField("_depth", NonPublicStatic)!;
        MethodInfo loadFallback = AccessTools.Method(typeof(AtlasResourceLoader), "LoadFallback", [typeof(string), typeof(string)])!;

        int savedDepth = (int)depthField.GetValue(null)!;
        try
        {
            depthField.SetValue(null, 4);
            object? blocked = loadFallback.Invoke(null, ["potion_atlas", "things_porcelain_seal"]);
            Require(blocked == null,
                $"AtlasFallbackReentrancyGuardPatch must short-circuit recursive LoadFallback to null at depth>=4, got {blocked?.GetType().FullName}.");
            Require((int)depthField.GetValue(null)! == 4,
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

    private static void Require(bool condition, string message)
    {
        if (!condition)
            throw new InvalidOperationException("BugFixRegressions: " + message);
    }
}
