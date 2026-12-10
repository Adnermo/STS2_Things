using System;
using Godot;
using HarmonyLib;
using MegaCrit.Sts2.Core.Combat;
using MegaCrit.Sts2.Core.Logging;
using MegaCrit.Sts2.Core.Nodes.Audio;
using MegaCrit.Sts2.Core.Rooms;
using MegaCrit.Sts2.Core.Runs;
using STS2_Things.Acts;

namespace STS2_Things.Audio;

/// <summary>
/// Routes mod-owned res:// music through Godot. The native controller requests
/// the custom track while combat is still being assembled, so actual playback
/// waits for its post-setup track update to avoid room-transition cleanup.
/// Playback fades out when combat ends and hard-stops on room exit, act change,
/// or run music shutdown.
/// </summary>
[HarmonyPatch(typeof(NRunMusicController), nameof(NRunMusicController.PlayCustomMusic))]
internal static class CustomMusicPlayPatch
{
    internal static float CombatEndFadeOutSeconds { get; set; } = 1.5f;

    internal const string GravetideTheme =
        "res://music/gravetide_slug/gravetide_slug_boss_theme.wav";

    internal const string HumanFaceTowerTheme =
        "res://music/human_face_tower/human_face_tower_boss_theme.wav";

    internal const string OriginFogmogTheme =
        "res://music/origin_fogmog/origin_fogmog_boss_theme.wav";

    internal const string ScaleBeetleTheme =
        "res://music/scale_beetle/scale_beetle_boss_theme.wav";

    internal const string CaveGodTheme =
        "res://music/cave_god/cave_god_boss_theme.wav";

    internal const string BowlbugProgenitorTheme =
        "res://music/bowlbug_progenitor/bowlbug_progenitor_boss_theme.wav";

    internal const string AbyssalInkmawTheme =
        "res://music/abyssal_inkmaw/abyssal_inkmaw_boss_theme.wav";

    internal const string SunAndMoonTheme =
        SunAndMoonBossMusicController.MoonThemePath;

    internal const string ImaginationBeastTheme =
        ImaginationBeastBossMusicController.StarryNightThemePath;

    private static bool _startAfterCombatSetup;
    private static bool _resumeSunAndMoonLivePhase;
    private static bool _resumeImaginationLiveState;
    private static string? _pendingTrack;
    private static WeakReference<CombatState>? _pendingCombatState;

    internal static string? PendingTrack => _pendingTrack;
    internal static bool SuppressedNativeTrackForModMusic { get; set; }

    internal static void MarkResumeSunAndMoonLivePhase() => _resumeSunAndMoonLivePhase = true;
    internal static void MarkResumeImaginationLiveState() => _resumeImaginationLiveState = true;

    internal static bool TryGetAuthoredVolumeDb(string? customMusic, out float volumeDb)
    {
        if (string.Equals(customMusic, GravetideTheme, StringComparison.Ordinal) ||
            string.Equals(customMusic, HumanFaceTowerTheme, StringComparison.Ordinal) ||
            string.Equals(customMusic, OriginFogmogTheme, StringComparison.Ordinal) ||
            string.Equals(customMusic, ScaleBeetleTheme, StringComparison.Ordinal) ||
            string.Equals(customMusic, CaveGodTheme, StringComparison.Ordinal) ||
            string.Equals(customMusic, BowlbugProgenitorTheme, StringComparison.Ordinal) ||
            string.Equals(customMusic, AbyssalInkmawTheme, StringComparison.Ordinal) ||
            string.Equals(customMusic, SunAndMoonTheme, StringComparison.Ordinal) ||
            string.Equals(customMusic, ImaginationBeastTheme, StringComparison.Ordinal))
        {
            // Dedicated Boss WAVs are mastered uniformly to -20.0 dBFS RMS; -4.5 dB aligns
            // playback loudness to ~-24.5 dBFS so combat SFX remain crisp over each Boss theme.
            volumeDb = -4.5f;
            return true;
        }

        volumeDb = 0f;
        return false;
    }

    internal static bool IsModMusicTrack(string? customMusic)
        => TryGetAuthoredVolumeDb(customMusic, out _);

    internal static bool StartAfterCombatSetup
    {
        get => _startAfterCombatSetup;
        set
        {
            _startAfterCombatSetup = value;
            if (!value)
            {
                _pendingTrack = null;
                _pendingCombatState = null;
            }
            else
            {
                CombatState? current = CombatManager.Instance.DebugOnlyGetState();
                _pendingCombatState = current != null ? new WeakReference<CombatState>(current) : null;
            }
        }
    }

    private static bool MatchesPendingCombatState()
    {
        if (_pendingCombatState == null)
            return true;
        CombatState? active = CombatManager.Instance.DebugOnlyGetState();
        return active != null &&
               _pendingCombatState.TryGetTarget(out CombatState? expected) &&
               ReferenceEquals(expected, active);
    }

    internal static bool IsPendingForActiveCombat()
    {
        if (!_startAfterCombatSetup || string.IsNullOrEmpty(_pendingTrack) || !CombatManager.Instance.IsInProgress)
            return false;
        return MatchesPendingCombatState();
    }

    internal static bool IsPendingForStartingOrActiveCombat()
    {
        if (!_startAfterCombatSetup || string.IsNullOrEmpty(_pendingTrack))
            return false;
        if (!CombatManager.Instance.IsInProgress && !CombatManager.Instance.IsStarting)
            return false;
        return MatchesPendingCombatState();
    }

    internal static bool ConsumeResumeSunAndMoonLivePhase()
    {
        bool resume = _resumeSunAndMoonLivePhase;
        _resumeSunAndMoonLivePhase = false;
        return resume;
    }

    internal static bool ConsumeResumeImaginationLiveState()
    {
        bool resume = _resumeImaginationLiveState;
        _resumeImaginationLiveState = false;
        return resume;
    }

    internal static void StopModMusicImmediate(bool clearSuppressedNativeTrack, bool stopSequentialLoop = false)
    {
        StartAfterCombatSetup = false;
        _resumeSunAndMoonLivePhase = false;
        _resumeImaginationLiveState = false;
        if (clearSuppressedNativeTrack)
            SuppressedNativeTrackForModMusic = false;
        if (stopSequentialLoop)
            NativeSfxPlayer.StopSequentialLoop();
        NativeSfxPlayer.StopMusic();
        SunAndMoonBossMusicController.StopImmediate();
        ImaginationBeastBossMusicController.StopImmediate();
    }

    [HarmonyPrefix]
    private static bool Prefix(NRunMusicController __instance, string customMusic)
    {
        try
        {
            if (!IsModMusicTrack(customMusic))
            {
                StopModMusicImmediate(clearSuppressedNativeTrack: true);
                return true;
            }

            if (!ModMusicPolicy.Enabled)
            {
                StopModMusicImmediate(clearSuppressedNativeTrack: true);
                return false;
            }

            _pendingTrack = customMusic;
            StartAfterCombatSetup = true;
            SuppressedNativeTrackForModMusic = true;
            __instance.GetNodeOrNull<Node>("Proxy")?.Call("stop_music");
            NativeSfxPlayer.StopMusic();
            SunAndMoonBossMusicController.StopImmediate();
            ImaginationBeastBossMusicController.StopImmediate();
            return false;
        }
        catch (Exception ex)
        {
            Log.Warn($"[CustomMusicPlayPatch] Prefix error: {ex.Message}");
            return true;
        }
    }
}

#if STS2_V113_1
[HarmonyPatch(
    typeof(NRunMusicController),
    nameof(NRunMusicController.UpdateTrack),
    new[] { typeof(RoomType) })]
#else
[HarmonyPatch(
    typeof(NRunMusicController),
    nameof(NRunMusicController.UpdateTrack),
    new Type[] { })]
#endif
internal static class CustomMusicStartAfterCombatSetupPatch
{
    [HarmonyPrefix]
    private static void Prefix(NRunMusicController __instance)
    {
        try
        {
            if (!CustomMusicPlayPatch.SuppressedNativeTrackForModMusic ||
                CustomMusicPlayPatch.StartAfterCombatSetup ||
                NativeSfxPlayer.ActiveMusicPath != null ||
                SunAndMoonBossMusicController.IsActive ||
                ImaginationBeastBossMusicController.IsActive)
                return;

            IRunState? runState = RunManager.Instance.DebugOnlyGetState();
            AbstractRoom? room = runState?.CurrentRoom;
            if (room == null)
                return;

            if (room.IsVictoryRoom)
            {
                // The Architect victory room stays silent like vanilla.
                CustomMusicPlayPatch.SuppressedNativeTrackForModMusic = false;
                NativeSfxPlayer.StopMusic();
                return;
            }

            if (room is MapRoom || room is CombatRoom { Encounter.HasBgm: true })
                return;

            // Leaving a mod-BGM boss room into another room in the same Act: restore the native Act track
            // before UpdateTrack applies the new room's Progress parameter.
            CustomMusicPlayPatch.SuppressedNativeTrackForModMusic = false;
            NativeSfxPlayer.StopMusic();
            if (!(runState!.Act is (ThingsDepths or ThingsJourney) && ModMusicPolicy.Enabled))
                __instance.StopCustomMusic();
        }
        catch (Exception ex)
        {
            Log.Warn($"[CustomMusicStartAfterCombatSetupPatch] Prefix error: {ex.Message}");
        }
    }

    [HarmonyPostfix]
    private static void Postfix(NRunMusicController __instance)
    {
        try
        {
            if (!ModMusicPolicy.Enabled)
            {
                CustomMusicPlayPatch.StartAfterCombatSetup = false;
                if (CustomMusicPlayPatch.IsModMusicTrack(NativeSfxPlayer.ActiveMusicPath))
                    NativeSfxPlayer.StopMusic();
                SunAndMoonBossMusicController.StopImmediate();
                ImaginationBeastBossMusicController.StopImmediate();
                return;
            }

            if (!CustomMusicPlayPatch.IsPendingForActiveCombat())
            {
                if (CustomMusicPlayPatch.StartAfterCombatSetup &&
                    !CustomMusicPlayPatch.IsPendingForStartingOrActiveCombat())
                {
                    CustomMusicPlayPatch.StartAfterCombatSetup = false;
                }

                if (!CombatManager.Instance.IsInProgress && !CombatManager.Instance.IsStarting)
                {
                    if (CustomMusicPlayPatch.IsModMusicTrack(NativeSfxPlayer.ActiveMusicPath))
                    {
                        NativeSfxPlayer.FadeOutAndStopMusic(CustomMusicPlayPatch.CombatEndFadeOutSeconds);
                        DepthsActMusicController.NotifyCustomMusicStopped(__instance);
                        JourneyActMusicController.NotifyCustomMusicStopped(__instance);
                    }

                    // Let victory defeat-stingers finish their natural hall decay inside the boss room;
                    // non-victory combat ends fade out cleanly, and room exit hard-stops immediately.
                    if (SunAndMoonBossMusicController.IsActive && !SunAndMoonBossMusicController.IsPlayingDefeatStinger)
                    {
                        SunAndMoonBossMusicController.FadeOutAndStop(CustomMusicPlayPatch.CombatEndFadeOutSeconds);
                        DepthsActMusicController.NotifyCustomMusicStopped(__instance);
                        JourneyActMusicController.NotifyCustomMusicStopped(__instance);
                    }

                    if (ImaginationBeastBossMusicController.IsActive && !ImaginationBeastBossMusicController.IsPlayingDefeatStinger)
                    {
                        ImaginationBeastBossMusicController.FadeOutAndStop(CustomMusicPlayPatch.CombatEndFadeOutSeconds);
                        DepthsActMusicController.NotifyCustomMusicStopped(__instance);
                        JourneyActMusicController.NotifyCustomMusicStopped(__instance);
                    }
                }
                return;
            }

            string? pendingTrack = CustomMusicPlayPatch.PendingTrack;
            bool resumeSunMoon = CustomMusicPlayPatch.ConsumeResumeSunAndMoonLivePhase();
            bool resumeImagination = CustomMusicPlayPatch.ConsumeResumeImaginationLiveState();
            CustomMusicPlayPatch.StartAfterCombatSetup = false;
            if (CustomMusicPlayPatch.TryGetAuthoredVolumeDb(pendingTrack, out float volumeDb))
            {
                if (string.Equals(pendingTrack, CustomMusicPlayPatch.SunAndMoonTheme, StringComparison.Ordinal))
                    SunAndMoonBossMusicController.StartForCombat(volumeDb, resumeLivePhase: resumeSunMoon);
                else if (string.Equals(pendingTrack, CustomMusicPlayPatch.ImaginationBeastTheme, StringComparison.Ordinal))
                    ImaginationBeastBossMusicController.StartForCombat(volumeDb, resumeLiveState: resumeImagination);
                else
                    NativeSfxPlayer.PlayMusic(pendingTrack!, "Master", volumeDb);
            }
        }
        catch (Exception ex)
        {
            Log.Warn($"[CustomMusicStartAfterCombatSetupPatch] Postfix error: {ex.Message}");
        }
    }
}

[HarmonyPatch(typeof(NRunMusicController), nameof(NRunMusicController.StopCustomMusic))]
internal static class CustomMusicStopCustomPatch
{
    [HarmonyPrefix]
    private static void Prefix()
    {
        CustomMusicPlayPatch.StopModMusicImmediate(clearSuppressedNativeTrack: true);
    }
}

[HarmonyPatch(typeof(NRunMusicController), nameof(NRunMusicController.StopMusic))]
internal static class CustomMusicStopPatch
{
    [HarmonyPrefix]
    private static void Prefix()
    {
        CustomMusicPlayPatch.StopModMusicImmediate(clearSuppressedNativeTrack: true, stopSequentialLoop: true);
    }
}

[HarmonyPatch(typeof(NRunMusicController), nameof(NRunMusicController._ExitTree))]
internal static class CustomMusicExitTreePatch
{
    [HarmonyPrefix]
    private static void Prefix(NRunMusicController __instance)
    {
        if (NRunMusicController.Instance != null && !ReferenceEquals(__instance, NRunMusicController.Instance))
            return;
        CustomMusicPlayPatch.StopModMusicImmediate(clearSuppressedNativeTrack: true, stopSequentialLoop: true);
    }
}

[HarmonyPatch(typeof(NRunMusicController), nameof(NRunMusicController.UpdateMusic))]
internal static class CustomMusicUpdateActPatch
{
    [HarmonyPrefix]
    private static void Prefix()
    {
        CustomMusicPlayPatch.StopModMusicImmediate(clearSuppressedNativeTrack: true);
    }
}
