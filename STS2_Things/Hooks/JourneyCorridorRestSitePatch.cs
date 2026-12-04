using System;
using Godot;
using HarmonyLib;
using MegaCrit.Sts2.Core.Assets;
using MegaCrit.Sts2.Core.Map;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Nodes.Rooms;
using MegaCrit.Sts2.Core.Runs;
using STS2_Things.Acts;
using STS2_Things.Map.Journey;
using STS2_Things.Visuals;

namespace STS2_Things.Hooks;

/// <summary>
/// Dual-route rest-site background selector and deterministic 3-mood sky controller for Act 3 "The Journey".
/// <list type="bullet">
///   <item>Coastal Railway nodes (<see cref="JourneyRailwayPlan.IsRailStation"/> with <c>row &gt;= StartRow</c>)
///     use the existing open-air coastal waiting station (<c>things_journey_rest_site.tscn</c>).</item>
///   <item>Corridor nodes use the Broken Sky-Bridge Overlook (<c>things_journey_corridor_rest_site.tscn</c>)
///     with automatic <see cref="JourneySkyMood"/> (<c>Daylight</c> / <c>Dusk</c> / <c>StarryNight</c>)
///     matching <see cref="NJourneyCorridorBackground"/>'s deterministic seed/floor hash.</item>
///   <item>When no active run or map coordinate exists (<c>state == null</c>), <see cref="ActModel.CreateRestSiteBackground"/>
///     preserves the default coastal station scene for full backwards compatibility.</item>
/// </list>
/// </summary>
[HarmonyPatch(typeof(ActModel), nameof(ActModel.CreateRestSiteBackground))]
public static class JourneyCorridorRestSitePatch
{
    public const string CorridorBgNodeName = "ThingsJourneyCorridorRestSite";
    public const string CorridorScenePath = "res://scenes/rest_site/things_journey_corridor_rest_site.tscn";

    /// <summary>
    /// Pure route-selection rule mirrored from <c>JourneyEncounterRouter</c>:
    /// rail stations at or past <paramref name="railStartRow"/> render the Coastal Station;
    /// all other Journey nodes render the Broken Sky-Bridge Corridor Overlook.
    /// </summary>
    public static bool ShouldUseCorridorRestSite(bool isRailStation, int coordRow, int railStartRow) =>
        !(isRailStation && coordRow >= railStartRow);

    /// <summary>
    /// Resolves whether the active run state is currently visiting a Corridor rest site in Act 3 Journey.
    /// Returns <see langword="false"/> when no run or map coordinate is active so standalone callers keep
    /// the default Coastal Station scene.
    /// </summary>
    public static bool ShouldUseCorridorRestSite(IRunState? state)
    {
        if (state == null || state.CurrentMapCoord is not { } coord || state.Map == null)
            return false;

        JourneyRailwayPlan? plan = JourneyRailwayPlan.Resolve(state, state.Map);
        if (plan == null)
            return true;

        return ShouldUseCorridorRestSite(plan.IsRailStation(coord), coord.row, plan.StartRow);
    }

    /// <summary>
    /// Exact deterministic 3-mood selector matching <see cref="NJourneyCorridorBackground"/>:
    /// <c>((ulong)(uint)state.Rng.Seed + (ulong)state.TotalFloor * 2654435761UL) % 3UL</c>.
    /// Falls back to <see cref="JourneySkyMood.Dusk"/> when previewed outside a live run.
    /// </summary>
    public static JourneySkyMood PickDeterministicCorridorMood(IRunState? state)
    {
        if (state != null)
        {
            ulong hash = (ulong)(uint)state.Rng.Seed + (ulong)state.TotalFloor * 2654435761UL;
            return (JourneySkyMood)(int)(hash % 3UL);
        }

        return JourneySkyMood.Dusk;
    }

    public static JourneySkyMood PickDeterministicCorridorMoodFromActiveRun()
    {
        try
        {
            return PickDeterministicCorridorMood(RunManager.Instance?.DebugOnlyGetState());
        }
        catch (InvalidOperationException)
        {
            return JourneySkyMood.Dusk;
        }
        catch (NullReferenceException)
        {
            return JourneySkyMood.Dusk;
        }
    }

    /// <summary>
    /// Instantiates the Corridor rest-site background scene directly (used by routing prefix and native probes).
    /// </summary>
    public static Control? CreateCorridorRestSiteBackground()
    {
        PackedScene? packed = PreloadManager.Cache.ContainsKey(CorridorScenePath)
            ? PreloadManager.Cache.GetScene(CorridorScenePath)
            : ResourceLoader.Exists(CorridorScenePath)
                ? ResourceLoader.Load<PackedScene>(CorridorScenePath, null, ResourceLoader.CacheMode.Reuse)
                : null;

        return packed?.Instantiate<Control>(PackedScene.GenEditState.Disabled);
    }

    /// <summary>
    /// Applies a <see cref="JourneySkyMood"/> (<c>Daylight</c>, <c>Dusk</c>, or <c>StarryNight</c>) to an active
    /// <c>ThingsJourneyCorridorRestSite</c> room across base stone grading, sky/cloud sea, light shafts,
    /// distant leaning-spire beacon, ambient motes, and prop/vignette balance.
    /// </summary>
    public static void ApplyCorridorSkyMood(NRestSiteRoom? room, JourneySkyMood mood)
    {
        if (room == null || !GodotObject.IsInstanceValid(room))
            return;

        Control? corridorBg = room.GetNodeOrNull<Control>("BgContainer")?.GetNodeOrNull<Control>(CorridorBgNodeName);
        if (corridorBg == null || !GodotObject.IsInstanceValid(corridorBg))
            return;

        ApplyCorridorSkyMood(corridorBg, mood);
        JourneyRestSiteLayoutPatch.SyncJourneyCorridorMoodMeta(corridorBg, room, mood);
    }

    public static void ApplyCorridorSkyMood(Control corridorBg, JourneySkyMood mood)
    {
        Vector3 weights = mood switch
        {
            JourneySkyMood.Daylight => new Vector3(1f, 0f, 0f),
            JourneySkyMood.StarryNight => new Vector3(0f, 0f, 1f),
            _ => new Vector3(0f, 1f, 0f),
        };

        foreach (string childName in new[]
                 {
                     "CorridorSkybridgeBg",
                     "CorridorSkyCloudsOverlay",
                     "CorridorLightShaftsOverlay",
                 })
        {
            if (corridorBg.GetNodeOrNull<CanvasItem>(childName)?.Material is ShaderMaterial mat)
                mat.SetShaderParameter("mood_weights", weights);
        }

        if (corridorBg.GetNodeOrNull<TextureRect>("DistantSpireBeacon") is { } beacon)
        {
            beacon.Visible = mood != JourneySkyMood.Daylight;
            if (beacon.Material is ShaderMaterial bMat)
            {
                bMat.SetShaderParameter("intensity", mood == JourneySkyMood.StarryNight ? 0.78f : 0.46f);
            }
        }

        if (corridorBg.GetNodeOrNull<CpuParticles2D>("SunbeamDustMotes") is { } sunMotes)
        {
            sunMotes.Modulate = mood switch
            {
                JourneySkyMood.Daylight => new Color(1.0f, 0.98f, 0.88f, 0.95f),
                JourneySkyMood.StarryNight => new Color(0.68f, 0.80f, 1.0f, 0.42f),
                _ => new Color(1.0f, 0.84f, 0.66f, 0.70f),
            };
        }

        if (corridorBg.GetNodeOrNull<CpuParticles2D>("CloudBreezeMotes") is { } breezeMotes)
        {
            breezeMotes.Modulate = mood switch
            {
                JourneySkyMood.Daylight => new Color(1.0f, 0.98f, 0.94f, 0.68f),
                JourneySkyMood.StarryNight => new Color(0.66f, 0.82f, 1.0f, 0.85f),
                _ => new Color(0.95f, 0.86f, 0.92f, 0.78f),
            };
        }

        if (corridorBg.GetNodeOrNull<TextureRect>("EdgeVignette") is { } vignette)
        {
            vignette.Modulate = mood switch
            {
                JourneySkyMood.Daylight => new Color(0.76f, 0.82f, 0.90f, 0.18f),
                JourneySkyMood.StarryNight => new Color(0.46f, 0.54f, 0.76f, 0.40f),
                _ => new Color(0.72f, 0.76f, 0.86f, 0.30f),
            };
        }

        corridorBg.SetMeta("journey_corridor_mood", (int)mood);
    }

    private static bool Prefix(ActModel __instance, ref Control __result)
    {
        if (__instance is not ThingsJourney)
            return true;

        IRunState? state = null;
        try
        {
            state = RunManager.Instance?.DebugOnlyGetState();
        }
        catch (InvalidOperationException)
        {
            return true;
        }
        catch (NullReferenceException)
        {
            return true;
        }

        if (!ShouldUseCorridorRestSite(state))
            return true;

        Control? corridorBg = CreateCorridorRestSiteBackground();
        if (corridorBg == null)
            return true;

        __result = corridorBg;
        return false;
    }
}
