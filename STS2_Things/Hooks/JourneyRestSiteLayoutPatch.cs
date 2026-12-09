using System;
using System.Collections.Generic;
using System.Linq;
using Godot;
using HarmonyLib;
using MegaCrit.Sts2.Core.Logging;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Models.Characters;
using MegaCrit.Sts2.Core.Nodes;
using MegaCrit.Sts2.Core.Nodes.CommonUi;
using MegaCrit.Sts2.Core.Nodes.RestSite;
using MegaCrit.Sts2.Core.Nodes.Rooms;
using MegaCrit.Sts2.Core.Nodes.Screens.Capstones;
using MegaCrit.Sts2.Core.Nodes.Screens.Map;
using MegaCrit.Sts2.Core.Nodes.Screens.Overlays;
using MegaCrit.Sts2.Core.Nodes.Screens.ScreenContext;
using STS2_Things.Config;
using STS2_Things.Audio;
using STS2_Things.Platform;
using STS2_Things.Visuals;

namespace STS2_Things.Hooks;

/// <summary>
/// Custom character placement, bespoke Slay the Spire 2 Act 3 "The Journey" rest-site actor presentation
/// for both Coastal Waiting Station (<c>things_journey_rest_site.tscn</c>) and Broken Sky-Bridge Corridor
/// (<c>things_journey_corridor_rest_site.tscn</c>), including live animated Necrobinder + Osty blue soul-fire,
/// Defect billowing cape + Corridor Cracked Core breathing pulse, dual-layer grounded contact shadows,
/// directional campfire/lantern bounce lighting, Y-depth sorting, and serene moonlit extinguish handling.
///
/// Display policy on BOTH Journey rest sites (non-Journey rest sites are untouched):
/// - **At most one visible actor per distinct character type** in multiplayer (duplicates remain in
///   <c>NRestSiteRoom.Characters</c> with visuals &amp; hitbox hidden so native multiplayer hover/option/Mend
///   portrait hooks stay 100% crash-free). Prefers the first living player if multiple players share a character.
/// - **Unadapted third-party modded characters are hidden by default**. External mods may explicitly opt in
///   per scene via <see cref="RegisterAdaptedCharacter"/> (reflection-friendly primitive signature) or Godot
///   node metadata (<see cref="StationAdaptedMetaKey"/> / <see cref="CorridorAdaptedMetaKey"/> = <c>true</c>).
/// </summary>
[HarmonyPatch(typeof(NRestSiteRoom), nameof(NRestSiteRoom._Ready))]
public static class JourneyRestSiteLayoutPatch
{
    public const string HiddenReasonMetaKey = "sts2_things_journey_hidden_reason";
    public const string StationAdaptedMetaKey = "sts2_things_journey_station_adapted";
    public const string CorridorAdaptedMetaKey = "sts2_things_journey_corridor_adapted";

    private const string JourneyBgNodeName = "ThingsJourneyRestSite";
    private const string CorridorBgNodeName = JourneyCorridorRestSitePatch.CorridorBgNodeName;
    private const string LayoutMarkerName = "JourneyRestSiteLayoutApplied";
    private const string CustomActorRootName = "JourneyCustomActor";
    private const string CustomActorSpriteName = "ActorSprite";
    private const string OstyRootName = "OstyRoot";
    private const string OstySpriteName = "OstySprite";
    private const string NecroFireName = "NecroSoulFire";
    private const string OstyFireName = "OstySoulFire";

    private const string ActorShaderPath = "res://shaders/backgrounds/journey_rest_site_actor.gdshader";
    private const string SoulFireShaderPath = "res://shaders/backgrounds/journey_rest_site_soulfire.gdshader";
    private const string StationSeaShaderPath = "res://shaders/backgrounds/journey_rest_site_sea.gdshader";
    private const string StationSeaLowPerfShaderPath = "res://shaders/backgrounds/journey_rest_site_sea_lowperf.gdshader";
    private const string StationAtmoShaderPath = "res://shaders/backgrounds/journey_rest_site_atmosphere.gdshader";
    private const string StationAtmoLowPerfShaderPath = "res://shaders/backgrounds/journey_rest_site_atmosphere_lowperf.gdshader";
    private const string FirelightShaderPath = "res://shaders/backgrounds/journey_rest_site_firelight.gdshader";
    private const string FirelightLowPerfShaderPath = "res://shaders/backgrounds/journey_rest_site_firelight_lowperf.gdshader";
    private const string CorridorBgGradeShaderPath = "res://shaders/backgrounds/journey_corridor_rest_bg_grade.gdshader";
    private const string CorridorBgGradeLowPerfShaderPath = "res://shaders/backgrounds/journey_corridor_rest_bg_grade_lowperf.gdshader";
    private const string CorridorSkyShaderPath = "res://shaders/backgrounds/journey_corridor_rest_sky.gdshader";
    private const string CorridorSkyLowPerfShaderPath = "res://shaders/backgrounds/journey_corridor_rest_sky_lowperf.gdshader";
    private const string CorridorLightShaftsShaderPath = "res://shaders/backgrounds/journey_corridor_rest_lightshafts.gdshader";
    private const string CorridorLightShaftsLowPerfShaderPath = "res://shaders/backgrounds/journey_corridor_rest_lightshafts_lowperf.gdshader";
    private const string HeatHazeShaderPath = "res://shaders/backgrounds/journey_rest_site_heat_haze.gdshader";
    private const string HeatHazeLowPerfShaderPath = "res://shaders/vfx/journey_rest_site_heat_haze_lowperf.gdshader";
    private const string BrazierHeatHazeNodeName = "BrazierHeatHaze";
    private const string MetaPerfProfileBound = "things_rest_perf_bound";
    private const string MetaBaseProcessMode = "things_rest_base_process_mode";
    private const string MetaBaseFixedFps = "things_rest_base_fixed_fps";
    private static float RestSiteParticleLowPerfRatio => ThingsPerfProfile.IsMobileHardware() ? 0.45f : 0.65f;
    private const int RestSiteParticleMinAmount = 4;
    private static readonly StringName ParamMoodWeights = "mood_weights";
    private static readonly StringName ParamLightsOut = "lights_out";
    private const string OstyTexturePath = "res://images/rooms/journey_rest_site/char_osty.png";
    private const string CorridorOstyTexturePath = "res://images/rooms/journey_corridor_rest_site/char_osty.png";
    private const string NecroFireShapePath = "res://images/vfx/characters/necro_fire_shape.png";
    private const string OstyFireShapePath = "res://images/vfx/characters/osty_rest_fire_tex.png";
    private const string FireNoise1Path = "res://images/vfx/fire/triangle_noise_tile.png";
    private const string FireNoise2Path = "res://images/vfx/fire/basic_fire_noise.png";
    private const string FireDistortPath = "res://images/vfx/fire/zigzag_fire_distortion.png";
    private const string DotParticlePath = "res://images/vfx/dot.png";

    // BgContainer sits at (26, 74) inside 1920x1080 RestSiteRoom (anchors_preset = 8, offset = (-934, -466)).
    private static readonly Vector2 BgContainerViewportOrigin = new(26f, 74f);

    private enum JourneyActorArchetype
    {
        Ironclad,
        Silent,
        Defect,
        Necrobinder,
        Regent,
        Fool,
        OtherModded,
    }

    private readonly record struct ActorSlotSpec(
        Vector2 ViewportAnchor,
        float TargetHeightPx,
        float ShadowRadiusX,
        float ShadowRadiusY,
        float ShadowAlpha,
        float ShadowOffsetX,
        float ShadowOffsetY,
        float BreathAmp,
        float BreezeAmp,
        Vector2 RimDir,
        Color RimTint,
        float RimStrength,
        Color BounceTint,
        float BounceStrength,
        string? TexturePath,
        bool ModdedFaceLeft);

    private static Shader? _cachedActorShader;
    private static Shader? _cachedSoulFireShader;
    private static GradientTexture2D? _cachedWideShadowTexture;
    private static GradientTexture2D? _cachedCoreShadowTexture;
    private static GradientTexture2D? _cachedSoulAuraTexture;
    private static ImageTexture? _cachedWallContactAoTexture;
    private static readonly Dictionary<string, Texture2D?> TextureCache = new(StringComparer.Ordinal);
    private static readonly object AdaptedRegistryLock = new();
    private static readonly Dictionary<(string Key, bool IsCorridor), ActorSlotSpec> AdaptedModCharacters = new();

    // =========================================================================
    // Public opt-in API for third-party modded characters (zero hard-ref needed)
    // =========================================================================

    /// <summary>
    /// Explicitly opts a modded character into rendering on the specified Journey rest-site scene.
    /// Call once per scene (<paramref name="isCorridor"/> = <c>false</c> for Coastal Waiting Station,
    /// <c>true</c> for Broken Sky-Bridge Corridor). Unregistered modded characters remain hidden.
    /// Pass <paramref name="texturePath"/> to render a bespoke lineless 2D sprite through the Journey
    /// actor shader &amp; dual contact shadow, or <c>null</c> to keep the character's native rest-site visuals
    /// positioned at <paramref name="viewportAnchor"/> (1920x1080 space).
    /// Even when adapted, duplicate players sharing the same character ID still render only once.
    /// </summary>
    public static void RegisterAdaptedCharacter(
        string characterIdOrEntry,
        bool isCorridor,
        Vector2 viewportAnchor,
        float targetHeightPx = 230f,
        string? texturePath = null,
        bool faceLeft = false,
        float shadowRadiusX = 64f,
        float shadowRadiusY = 18f,
        float shadowAlpha = 0.72f,
        float shadowOffsetX = 0f,
        float shadowOffsetY = -8f,
        float breathAmp = 0.0038f,
        float breezeAmp = 0.0024f)
    {
        string key = NormalizeCharacterKey(characterIdOrEntry);
        if (key.Length == 0)
            return;

        Vector2 rimDir = isCorridor ? new Vector2(-0.78f, 0.62f) : new Vector2(-0.75f, 0.65f);
        var spec = new ActorSlotSpec(
            ViewportAnchor: viewportAnchor,
            TargetHeightPx: MathF.Max(16f, targetHeightPx),
            ShadowRadiusX: MathF.Max(0f, shadowRadiusX),
            ShadowRadiusY: MathF.Max(0f, shadowRadiusY),
            ShadowAlpha: Math.Clamp(shadowAlpha, 0f, 1f),
            ShadowOffsetX: shadowOffsetX,
            ShadowOffsetY: shadowOffsetY,
            BreathAmp: Math.Clamp(breathAmp, 0f, 0.025f),
            BreezeAmp: Math.Clamp(breezeAmp, 0f, 0.025f),
            RimDir: rimDir,
            RimTint: new Color(1.0f, 0.66f, 0.30f, 1f),
            RimStrength: 0.22f,
            BounceTint: new Color(1.0f, 0.58f, 0.22f, 1f),
            BounceStrength: 0.11f,
            TexturePath: string.IsNullOrWhiteSpace(texturePath) ? null : texturePath.Trim(),
            ModdedFaceLeft: faceLeft);

        lock (AdaptedRegistryLock)
        {
            AdaptedModCharacters[(key, isCorridor)] = spec;
        }
    }

    /// <summary>Removes a previously registered modded character adaptation (for one scene or both).</summary>
    public static bool UnregisterAdaptedCharacter(string characterIdOrEntry, bool? isCorridor = null)
    {
        string key = NormalizeCharacterKey(characterIdOrEntry);
        if (key.Length == 0)
            return false;

        lock (AdaptedRegistryLock)
        {
            if (isCorridor.HasValue)
                return AdaptedModCharacters.Remove((key, isCorridor.Value));

            bool removedStation = AdaptedModCharacters.Remove((key, false));
            bool removedCorridor = AdaptedModCharacters.Remove((key, true));
            return removedStation || removedCorridor;
        }
    }

    /// <summary>
    /// Returns <see langword="true"/> when <paramref name="model"/> is one of the 6 official built-in heroes
    /// or has explicitly opted into <paramref name="isCorridor"/> via <see cref="RegisterAdaptedCharacter"/>.
    /// </summary>
    public static bool HasAdaptedCharacter(CharacterModel? model, bool isCorridor)
    {
        if (model == null)
            return false;

        if (ClassifyCharacter(model) != JourneyActorArchetype.OtherModded)
            return true;

        return TryGetRegisteredModSlot(model, isCorridor, out _);
    }

    // =========================================================================
    // Act 3 Journey — Coastal Waiting Station primary single-hero slots
    // =========================================================================
    private static readonly ActorSlotSpec StationIroncladSlot =
        new(new(1656f, 926f), 274f, 82f, 22f, 0.72f, -26f, -6f, 0.0040f, 0.0020f,
            new(-1.0f, 0.35f), new(1.0f, 0.64f, 0.28f, 1f), 0.24f, new(1.0f, 0.56f, 0.20f, 1f), 0.13f,
            "res://images/rooms/journey_rest_site/char_ironclad.png", true);

    private static readonly ActorSlotSpec StationSilentSlot =
        new(new(1584f, 726f), 248f, 54f, 16f, 0.78f, 6f, -4f, 0.0036f, 0.0046f,
            new(0.88f, -0.45f), new(1.0f, 0.76f, 0.38f, 1f), 0.22f, new(1.0f, 0.70f, 0.32f, 1f), 0.09f,
            "res://images/rooms/journey_rest_site/char_silent.png", false);

    private static readonly ActorSlotSpec StationDefectSlot =
        new(new(1278f, 636f), 198f, 82f, 26f, 0.78f, -44f, -32f, 0.0030f, 0.0008f,
            new(0.45f, 0.88f), new(1.0f, 0.66f, 0.30f, 1f), 0.18f, new(0.96f, 0.58f, 0.24f, 1f), 0.08f,
            "res://images/rooms/journey_rest_site/char_defect.png", true);

    private static readonly ActorSlotSpec StationNecrobinderSlot =
        new(new(410f, 904f), 216f, 76f, 19f, 0.74f, -6f, -12f, 0.0042f, 0.0054f,
            new(0.25f, -0.96f), new(0.28f, 0.74f, 1.0f, 1f), 0.20f, new(0.24f, 0.62f, 0.98f, 1f), 0.08f,
            "res://images/rooms/journey_rest_site/char_necrobinder.png", true);

    private static readonly ActorSlotSpec StationRegentSlot =
        new(new(1460f, 794f), 348f, 98f, 28f, 0.80f, 2f, -8f, 0.0032f, 0.0030f,
            new(-0.52f, 0.85f), new(1.0f, 0.64f, 0.28f, 1f), 0.22f, new(1.0f, 0.56f, 0.20f, 1f), 0.11f,
            "res://images/rooms/journey_rest_site/char_regent.png", true);

    private static readonly ActorSlotSpec StationFoolSlot =
        new(new(914f, 938f), 166f, 102f, 28f, 0.76f, 4f, -54f, 0.0038f, 0.0005f,
            new(0.96f, 0.14f), new(1.0f, 0.66f, 0.28f, 1f), 0.24f, new(1.0f, 0.58f, 0.22f, 1f), 0.11f,
            "res://images/rooms/journey_rest_site/char_fool.png", false);

    // =========================================================================
    // Act 3 Journey — Corridor Rest Site ("The Broken Sky-Bridge Overlook") primary slots
    // =========================================================================
    private static readonly ActorSlotSpec CorridorIroncladSlot =
        new(new(1484f, 958f), 208f, 92f, 27f, 0.80f, -2f, -18f, 0.0040f, 0.0018f,
            new(-1.0f, 0.18f), new(1.0f, 0.64f, 0.28f, 1f), 0.25f, new(1.0f, 0.56f, 0.20f, 1f), 0.14f,
            "res://images/rooms/journey_corridor_rest_site/char_ironclad.png", true);

    private static readonly ActorSlotSpec CorridorSilentSlot =
        new(new(1570f, 718f), 224f, 40f, 11f, 0.82f, 4f, -4f, 0.0036f, 0.0040f,
            new(-0.82f, 0.56f), new(1.0f, 0.72f, 0.36f, 1f), 0.16f, new(1.0f, 0.66f, 0.30f, 1f), 0.07f,
            "res://images/rooms/journey_corridor_rest_site/char_silent.png", true);

    private static readonly ActorSlotSpec CorridorDefectSlot =
        new(new(530f, 808f), 242f, 72f, 17f, 0.80f, -37f, -20f, 0.0028f, 0.0006f,
            new(-0.88f, -0.45f), new(0.86f, 0.78f, 0.96f, 1f), 0.16f, new(0.96f, 0.68f, 0.44f, 1f), 0.07f,
            "res://images/rooms/journey_corridor_rest_site/char_defect.png", true);

    private static readonly ActorSlotSpec CorridorNecrobinderSlot =
        new(new(1038f, 902f), 242f, 52f, 16f, 0.80f, -10f, -6f, 0.0040f, 0.0044f,
            new(0.96f, 0.24f), new(1.0f, 0.66f, 0.28f, 1f), 0.26f, new(1.0f, 0.56f, 0.20f, 1f), 0.13f,
            "res://images/rooms/journey_corridor_rest_site/char_necrobinder.png", false);

    private static readonly ActorSlotSpec CorridorRegentSlot =
        new(new(1338f, 838f), 352f, 71f, 19f, 0.82f, -25f, -15f, 0.0030f, 0.0024f,
            new(-0.78f, 0.62f), new(1.0f, 0.64f, 0.26f, 1f), 0.28f, new(1.0f, 0.56f, 0.20f, 1f), 0.16f,
            "res://images/rooms/journey_corridor_rest_site/char_regent.png", true);

    private static readonly ActorSlotSpec CorridorFoolSlot =
        new(new(1172f, 736f), 158f, 64f, 18f, 0.80f, -4f, -16f, 0.0040f, 0.0020f,
            new(0.08f, 0.99f), new(1.0f, 0.64f, 0.26f, 1f), 0.28f, new(1.0f, 0.56f, 0.20f, 1f), 0.16f,
            "res://images/rooms/journey_corridor_rest_site/char_fool.png", false);

    [HarmonyPostfix]
    [HarmonyPriority(Priority.Low)]
    private static void Postfix(NRestSiteRoom __instance)
    {
        ApplyJourneyRestSiteLayout(__instance);
        bool lit = JourneyRestSiteExtinguishPatch.IsLightingVisible(__instance);
        JourneyRestSiteMusicController.NotifyRestSiteReady(__instance, lit);
    }

    private static bool TryFindJourneyBg(
        NRestSiteRoom? room,
        out Control? bgContainer,
        out Control? journeyBg,
        out bool isCorridor)
    {
        bgContainer = null;
        journeyBg = null;
        isCorridor = false;
        if (room == null || !GodotObject.IsInstanceValid(room))
            return false;

        bgContainer = room.GetNodeOrNull<Control>("BgContainer");
        if (bgContainer == null || !GodotObject.IsInstanceValid(bgContainer))
            return false;

        Control? corridor = bgContainer.GetNodeOrNull<Control>(CorridorBgNodeName);
        if (corridor != null && GodotObject.IsInstanceValid(corridor))
        {
            journeyBg = corridor;
            isCorridor = true;
            return true;
        }

        Control? station = bgContainer.GetNodeOrNull<Control>(JourneyBgNodeName);
        if (station != null && GodotObject.IsInstanceValid(station))
        {
            journeyBg = station;
            isCorridor = false;
            return true;
        }

        return false;
    }

    public static void ApplyJourneyRestSiteLayout(NRestSiteRoom? room)
    {
        if (!TryFindJourneyBg(room, out Control? bgContainer, out Control? journeyBg, out bool isCorridor) ||
            room == null || bgContainer == null || journeyBg == null)
        {
            return;
        }

        if (journeyBg.GetNodeOrNull(LayoutMarkerName) != null)
            return;

        journeyBg.AddChild(new Node { Name = LayoutMarkerName });

        JourneySkyMood activeMood = JourneySkyMood.Dusk;
        if (isCorridor)
        {
            activeMood = journeyBg.HasMeta("journey_corridor_mood")
                ? (JourneySkyMood)(int)journeyBg.GetMeta("journey_corridor_mood")
                : JourneyCorridorRestSitePatch.PickDeterministicCorridorMoodFromActiveRun();
            JourneyCorridorRestSitePatch.ApplyCorridorSkyMood(journeyBg, activeMood);
        }

        // Pass 1: resolve adaptation & choose exactly ONE representative index per distinct character type.
        // Prefer the first living player sharing a character type (falls back to first player if all are dead).
        var resolvedSlots = new ActorSlotSpec?[room.Characters.Count];
        var identityKeys = new string?[room.Characters.Count];
        var representativeByKey = new Dictionary<string, int>(StringComparer.Ordinal);
        var representativeIsAlive = new Dictionary<string, bool>(StringComparer.Ordinal);

        for (int i = 0; i < room.Characters.Count; i++)
        {
            NRestSiteCharacter ch = room.Characters[i];
            if (ch == null || !GodotObject.IsInstanceValid(ch))
                continue;

            CharacterModel? model = ch.Player?.Character;
            JourneyActorArchetype archetype = ClassifyCharacter(model);
            if (!TryResolvePrimarySlot(ch, model, archetype, isCorridor, out ActorSlotSpec slot))
                continue;

            string identityKey = GetCharacterIdentityKey(model, archetype);
            resolvedSlots[i] = slot;
            identityKeys[i] = identityKey;

            bool isAlive = !(ch.Player?.Creature?.IsDead ?? false);
            if (!representativeByKey.TryGetValue(identityKey, out int currentRep))
            {
                representativeByKey[identityKey] = i;
                representativeIsAlive[identityKey] = isAlive;
            }
            else if (!representativeIsAlive[identityKey] && isAlive)
            {
                representativeByKey[identityKey] = i;
                representativeIsAlive[identityKey] = true;
            }
            else
            {
                _ = currentRep;
            }
        }

        var visibleIndices = new HashSet<int>(representativeByKey.Values);
        var depthOrder = new List<(Node MoveTarget, float SortY, int Order)>();

        // Pass 2: hide unadapted modded characters & duplicate copies; lay out each unique visible character.
        for (int i = 0; i < room.Characters.Count; i++)
        {
            NRestSiteCharacter ch = room.Characters[i];
            if (ch == null || !GodotObject.IsInstanceValid(ch))
                continue;

            if (resolvedSlots[i] is not { } slot || identityKeys[i] == null)
            {
                HideRestSiteCharacter(ch, "unadapted_mod");
                continue;
            }

            if (!visibleIndices.Contains(i))
            {
                HideRestSiteCharacter(ch, "duplicate");
                continue;
            }

            if (!string.IsNullOrEmpty(slot.TexturePath) && LoadTexture(slot.TexturePath) == null)
            {
                Log.Warn($"STS2_Things: hiding adapted Journey rest-site character '{identityKeys[i]}' because texture '{slot.TexturePath}' could not be loaded.");
                HideRestSiteCharacter(ch, "missing_texture");
                visibleIndices.Remove(i);
                continue;
            }

            Vector2 bgLocalAnchor = slot.ViewportAnchor - BgContainerViewportOrigin;
            Node? parent = ch.GetParent();
            bool sharesParentWithVisibleOther = parent != null && visibleIndices.Any(otherIdx =>
                otherIdx != i &&
                GodotObject.IsInstanceValid(room.Characters[otherIdx]) &&
                room.Characters[otherIdx].GetParent() == parent);

            if (parent is Control parentCtrl && parentCtrl.GetParent() == bgContainer && !sharesParentWithVisibleOther)
            {
                parentCtrl.Position = bgLocalAnchor;
                ch.Position = Vector2.Zero;
                depthOrder.Add((parentCtrl, slot.ViewportAnchor.Y, i));
            }
            else
            {
                ch.Position = ConvertBgLocalToParentLocal(bgContainer, parent, bgLocalAnchor);
                depthOrder.Add((parent is Control p && p.GetParent() == bgContainer ? p : ch, slot.ViewportAnchor.Y, i));
            }

            if (!string.IsNullOrEmpty(slot.TexturePath))
            {
                JourneyActorArchetype archetype = ClassifyCharacter(ch.Player?.Character);
                ApplyBespokeActorVisual(ch, archetype, slot, phaseOffset: i * 1.15f, isCorridor: isCorridor);
            }
            else
            {
                if (IsCharacterFlipped(ch) != slot.ModdedFaceLeft)
                    ch.FlipX();
            }
        }

        if (isCorridor)
        {
            SyncJourneyCorridorMoodMeta(journeyBg, room, activeMood);
        }

        // Depth-sort visible character containers back-to-front by Y coordinate right after the Journey background
        int bgIndex = journeyBg.GetIndex();
        var uniqueTopNodes = depthOrder
            .GroupBy(e => e.MoveTarget)
            .Select(g => (Node: g.Key, SortY: g.Max(x => x.SortY), Order: g.Min(x => x.Order)))
            .Where(x => x.Node.GetParent() == bgContainer)
            .OrderBy(x => x.SortY)
            .ThenBy(x => x.Order)
            .ToList();

        for (int idx = 0; idx < uniqueTopNodes.Count; idx++)
        {
            bgContainer.MoveChild(uniqueTopNodes[idx].Node, bgIndex + 1 + idx);
        }

        foreach (IGrouping<Node?, NRestSiteCharacter> group in room.Characters
                     .Where(c => GodotObject.IsInstanceValid(c) && c.Visible)
                     .GroupBy(c => c.GetParent()))
        {
            if (group.Key == null || group.Count() <= 1)
                continue;

            List<NRestSiteCharacter> sorted = group.OrderBy(c => c.Position.Y).ThenBy(c => c.Position.X).ToList();
            for (int idx = 0; idx < sorted.Count; idx++)
                group.Key.MoveChild(sorted[idx], idx);
        }

        BindRestSitePerfProfile(room, journeyBg, isCorridor);
        SyncJourneyLightingState(room, JourneyRestSiteExtinguishPatch.IsLightingVisible(room));
    }

    private static bool IsRestSiteCoveredByOverlay()
    {
        if (NOverlayStack.Instance is { } overlayStack &&
            GodotObject.IsInstanceValid(overlayStack) &&
            overlayStack.ScreenCount > 0)
        {
            return true;
        }

        if (NCapstoneContainer.Instance is { } capstone &&
            GodotObject.IsInstanceValid(capstone) &&
            capstone.InUse)
        {
            return true;
        }

        if (NMapScreen.Instance is { } mapScreen &&
            GodotObject.IsInstanceValid(mapScreen) &&
            mapScreen.IsOpen)
        {
            return true;
        }

        if (NModalContainer.Instance is { } modalContainer &&
            GodotObject.IsInstanceValid(modalContainer) &&
            modalContainer.OpenModal != null)
        {
            return true;
        }

        if (NGame.Instance is { } game && GodotObject.IsInstanceValid(game))
        {
            if (game.InspectCardScreen is { } cardScreen &&
                GodotObject.IsInstanceValid(cardScreen) &&
                cardScreen.Visible)
            {
                return true;
            }

            if (game.InspectRelicScreen is { } relicScreen &&
                GodotObject.IsInstanceValid(relicScreen) &&
                relicScreen.Visible)
            {
                return true;
            }
        }

        return false;
    }

    private static void BindRestSitePerfProfile(NRestSiteRoom room, Control journeyBg, bool isCorridor)
    {
        ApplyRestSitePerfProfile(room, journeyBg, isCorridor);

        if (journeyBg.HasMeta(MetaPerfProfileBound))
            return;
        journeyBg.SetMeta(MetaPerfProfileBound, true);

        ActiveScreenContext? screenContext = ActiveScreenContext.Instance;

        void OnPerfProfileChanged()
        {
            if (!GodotObject.IsInstanceValid(journeyBg) || journeyBg.IsQueuedForDeletion())
            {
                ThingsPerfProfile.Changed -= OnPerfProfileChanged;
                if (screenContext != null)
                    screenContext.Updated -= OnScreenContextUpdated;
                return;
            }

            ApplyRestSitePerfProfile(room, journeyBg, isCorridor);
        }

        void OnScreenContextUpdated()
        {
            if (!GodotObject.IsInstanceValid(journeyBg) || journeyBg.IsQueuedForDeletion())
            {
                ThingsPerfProfile.Changed -= OnPerfProfileChanged;
                if (screenContext != null)
                    screenContext.Updated -= OnScreenContextUpdated;
                return;
            }

            ApplyRestSitePerfProfile(room, journeyBg, isCorridor);
        }

        void OnTreeExiting()
        {
            ThingsPerfProfile.Changed -= OnPerfProfileChanged;
            if (screenContext != null)
                screenContext.Updated -= OnScreenContextUpdated;
            if (GodotObject.IsInstanceValid(journeyBg))
            {
                if (journeyBg.HasMeta(MetaPerfProfileBound))
                    journeyBg.RemoveMeta(MetaPerfProfileBound);
                journeyBg.TreeExiting -= OnTreeExiting;
            }
        }

        ThingsPerfProfile.Changed += OnPerfProfileChanged;
        if (screenContext != null)
            screenContext.Updated += OnScreenContextUpdated;
        journeyBg.TreeExiting += OnTreeExiting;
    }

    public static void ApplyRestSitePerfProfile(NRestSiteRoom? room, Control journeyBg, bool isCorridor)
    {
        if (!GodotObject.IsInstanceValid(journeyBg) || journeyBg.IsQueuedForDeletion())
            return;

        Control? lighting = journeyBg.GetNodeOrNull<Control>("%RestSiteLighting")
            ?? journeyBg.GetNodeOrNull<Control>("RestSiteLighting");
        bool coveredByOverlay = IsRestSiteCoveredByOverlay();
        bool lit = lighting == null || !GodotObject.IsInstanceValid(lighting) || lighting.Visible;

        if (isCorridor)
        {
            if (journeyBg.GetNodeOrNull<CanvasItem>("CorridorSkybridgeBg")?.Material is ShaderMaterial bgGradeMat)
            {
                ThingsPerfProfile.SyncMaterialShaderVariant(
                    bgGradeMat, CorridorBgGradeShaderPath, CorridorBgGradeLowPerfShaderPath);
            }

            if (journeyBg.GetNodeOrNull<CanvasItem>("CorridorSkyCloudsOverlay")?.Material is ShaderMaterial skyMat &&
                ThingsPerfProfile.SyncMaterialShaderVariant(skyMat, CorridorSkyShaderPath, CorridorSkyLowPerfShaderPath))
            {
                JourneySkyMood mood = journeyBg.HasMeta("journey_corridor_mood")
                    ? (JourneySkyMood)(int)journeyBg.GetMeta("journey_corridor_mood")
                    : JourneySkyMood.Dusk;
                Vector3 weights = mood switch
                {
                    JourneySkyMood.Daylight => new Vector3(1f, 0f, 0f),
                    JourneySkyMood.StarryNight => new Vector3(0f, 0f, 1f),
                    _ => new Vector3(0f, 1f, 0f),
                };
                skyMat.SetShaderParameter(ParamMoodWeights, weights);
                skyMat.SetShaderParameter(ParamLightsOut, lit ? 0.0f : 1.0f);
            }

            if (journeyBg.GetNodeOrNull<CanvasItem>("CorridorLightShaftsOverlay")?.Material is ShaderMaterial shaftsMat)
            {
                ThingsPerfProfile.SyncMaterialShaderVariant(
                    shaftsMat, CorridorLightShaftsShaderPath, CorridorLightShaftsLowPerfShaderPath);
            }
        }
        else
        {
            if (journeyBg.GetNodeOrNull<CanvasItem>("OceanWaterOverlay")?.Material is ShaderMaterial seaMat)
            {
                ThingsPerfProfile.SyncMaterialShaderVariant(
                    seaMat, StationSeaShaderPath, StationSeaLowPerfShaderPath);
            }

            if (journeyBg.GetNodeOrNull<CanvasItem>("CoastalAtmosphereOverlay")?.Material is ShaderMaterial atmoMat)
            {
                ThingsPerfProfile.SyncMaterialShaderVariant(
                    atmoMat, StationAtmoShaderPath, StationAtmoLowPerfShaderPath);
            }
        }

        if (lighting != null && GodotObject.IsInstanceValid(lighting))
        {
            foreach (Node child in lighting.GetChildren())
            {
                if (child is CanvasItem ci && ci.Material is ShaderMaterial childMat)
                {
                    ThingsPerfProfile.SyncMaterialShaderVariant(
                        childMat, FirelightShaderPath, FirelightLowPerfShaderPath);
                }
            }

            ApplyBrazierFirePerfProfile(lighting);

            if (lighting.GetNodeOrNull<CanvasItem>(BrazierHeatHazeNodeName) is { } heatHaze &&
                GodotObject.IsInstanceValid(heatHaze))
            {
                if (heatHaze.Material is ShaderMaterial hazeMat &&
                    GodotObject.IsInstanceValid(hazeMat) &&
                    (!ThingsPerfProfile.IsLowPerfEnabled || ResourceLoader.Exists(HeatHazeLowPerfShaderPath)))
                {
                    ThingsPerfProfile.SyncMaterialShaderVariant(hazeMat, HeatHazeShaderPath, HeatHazeLowPerfShaderPath);
                    string? activePath = hazeMat.Shader != null && GodotObject.IsInstanceValid(hazeMat.Shader)
                        ? hazeMat.Shader.ResourcePath
                        : null;
                    heatHaze.Visible = !coveredByOverlay &&
                        (!ThingsPerfProfile.IsLowPerfEnabled ||
                         string.Equals(activePath, HeatHazeLowPerfShaderPath, StringComparison.Ordinal));
                }
                else
                {
                    heatHaze.Visible = !coveredByOverlay && !ThingsPerfProfile.IsLowPerfEnabled;
                }
            }
        }

        ThingsPerfProfile.ApplyParticleScaleRecursive(journeyBg, RestSiteParticleLowPerfRatio, RestSiteParticleMinAmount);
        ApplyOverlayPauseRecursive(journeyBg, coveredByOverlay);

        if (GodotObject.IsInstanceValid(room))
        {
            foreach (NRestSiteCharacter ch in room.Characters)
            {
                if (ch == null || !GodotObject.IsInstanceValid(ch))
                    continue;
                if (ch.GetNodeOrNull<Node2D>(CustomActorRootName) is { } actorRoot &&
                    GodotObject.IsInstanceValid(actorRoot))
                {
                    if (actorRoot.GetNodeOrNull<CpuParticles2D>("SoulFireWisps") is { } wisps)
                    {
                        ThingsPerfProfile.ApplyParticleScale(wisps, RestSiteParticleLowPerfRatio, RestSiteParticleMinAmount);
                        SetPausedProcessMode(wisps, coveredByOverlay);
                    }
                    ApplyOverlayPauseRecursive(actorRoot, coveredByOverlay);
                }
            }
        }
    }

    private static void ApplyBrazierFirePerfProfile(Control lighting)
    {
        if (lighting.GetNodeOrNull<Node>("BrazierFire") is not { } brazierFire ||
            !GodotObject.IsInstanceValid(brazierFire))
        {
            return;
        }

        if (brazierFire.GetNodeOrNull<CanvasItem>("SteppedFireAdd1") is { } fireAdd1 &&
            GodotObject.IsInstanceValid(fireAdd1))
        {
            fireAdd1.Visible = !ThingsPerfProfile.IsMobileHardware();
        }

        if (brazierFire.GetNodeOrNull<GpuParticles2D>("sparks big") is { } sparksBig &&
            GodotObject.IsInstanceValid(sparksBig))
        {
            if (!sparksBig.HasMeta(MetaBaseFixedFps))
                sparksBig.SetMeta(MetaBaseFixedFps, sparksBig.FixedFps);
            int baseFps = (int)sparksBig.GetMeta(MetaBaseFixedFps);
            sparksBig.FixedFps = ThingsPerfProfile.IsLowPerfEnabled
                ? (baseFps <= 0 ? 30 : Math.Min(baseFps, 30))
                : baseFps;
        }
    }

    private static void ApplyOverlayPauseRecursive(Node? root, bool paused)
    {
        if (root == null || !GodotObject.IsInstanceValid(root))
            return;

        if (root is CpuParticles2D or GpuParticles2D or AnimationPlayer)
        {
            SetPausedProcessMode(root, paused);
        }

        int childCount = root.GetChildCount();
        for (int i = 0; i < childCount; i++)
        {
            ApplyOverlayPauseRecursive(root.GetChild(i), paused);
        }
    }

    private static void SetPausedProcessMode(Node node, bool paused)
    {
        if (!node.HasMeta(MetaBaseProcessMode))
            node.SetMeta(MetaBaseProcessMode, (int)node.ProcessMode);

        node.ProcessMode = paused
            ? Node.ProcessModeEnum.Disabled
            : (Node.ProcessModeEnum)(int)node.GetMeta(MetaBaseProcessMode);
    }

    internal static void SyncJourneyCorridorMoodMeta(Control corridorBg, NRestSiteRoom room, JourneySkyMood mood)
    {
        bool lit = corridorBg.GetNodeOrNull<Control>("%RestSiteLighting") is not { } lighting || lighting.Visible;
        Color propMoodTint = GetCorridorPropTint(mood, lit);
        if (corridorBg.GetNodeOrNull<Sprite2D>("CorridorHearth") is { } hearth)
            hearth.Modulate = propMoodTint;

        Color actorMoodTint = mood switch
        {
            JourneySkyMood.Daylight => new Color(1.04f, 1.03f, 1.01f, 1.0f),
            JourneySkyMood.StarryNight => new Color(0.76f, 0.82f, 0.96f, 1.0f),
            _ => new Color(0.95f, 0.93f, 0.97f, 1.0f),
        };

        foreach (NRestSiteCharacter ch in room.Characters)
        {
            if (ch == null || !GodotObject.IsInstanceValid(ch))
                continue;
            if (ch.GetNodeOrNull<Node2D>(CustomActorRootName) is not { } actorRoot)
                continue;
            JourneyActorArchetype archetype = ClassifyCharacter(ch.Player?.Character);
            Color baseMod = archetype == JourneyActorArchetype.Silent
                ? new Color(0.76f, 0.80f, 0.86f, 1.0f)
                : Colors.White;
            if (actorRoot.GetNodeOrNull<Sprite2D>(CustomActorSpriteName) is { } sp)
                sp.Modulate = baseMod * actorMoodTint;
            if (actorRoot.GetNodeOrNull<Node2D>(OstyRootName)?.GetNodeOrNull<Sprite2D>(OstySpriteName) is { } osp)
                osp.Modulate = actorMoodTint;
        }
    }

    private static Color GetCorridorPropTint(JourneySkyMood mood, bool lit)
    {
        Color moodBase = mood switch
        {
            JourneySkyMood.Daylight => new Color(1.05f, 1.04f, 1.03f, 1.0f),
            JourneySkyMood.StarryNight => new Color(0.74f, 0.80f, 0.94f, 1.0f),
            _ => new Color(0.94f, 0.92f, 0.96f, 1.0f),
        };
        return lit ? moodBase : moodBase * new Color(0.68f, 0.76f, 0.90f, 1.0f);
    }

    /// <summary>
    /// Updates custom actor lighting uniforms, live Necrobinder/Osty soul-fire state, station/corridor grade,
    /// props tint, and ocean/sky dimming whenever rest-site lighting toggles between Lit &amp; Lights-Out.
    /// </summary>
    public static void SyncJourneyLightingState(NRestSiteRoom? room, bool lit)
    {
        if (!TryFindJourneyBg(room, out Control? bgContainer, out Control? journeyBg, out bool isCorridor) ||
            room == null || bgContainer == null || journeyBg == null)
        {
            return;
        }

        float lightsOut = lit ? 0.0f : 1.0f;
        if (isCorridor)
        {
            foreach (string childName in new[]
                     {
                         "CorridorSkybridgeBg",
                         "CorridorSkyCloudsOverlay",
                         "CorridorLightShaftsOverlay",
                         "DistantSpireBeacon",
                     })
            {
                if (journeyBg.GetNodeOrNull<CanvasItem>(childName)?.Material is ShaderMaterial cMat)
                    cMat.SetShaderParameter("lights_out", lightsOut);
            }

            JourneySkyMood mood = journeyBg.HasMeta("journey_corridor_mood")
                ? (JourneySkyMood)(int)journeyBg.GetMeta("journey_corridor_mood")
                : JourneySkyMood.Dusk;
            Color corridorPropTint = GetCorridorPropTint(mood, lit);
            if (journeyBg.GetNodeOrNull<Sprite2D>("CorridorHearth") is { } cHearth)
                cHearth.Modulate = corridorPropTint;
        }
        else
        {
            if (journeyBg.GetNodeOrNull<TextureRect>("CoastalStationBg")?.Material is ShaderMaterial bgMat)
                bgMat.SetShaderParameter("lights_out", lightsOut);
            if (journeyBg.GetNodeOrNull<TextureRect>("OceanWaterOverlay")?.Material is ShaderMaterial seaMat)
                seaMat.SetShaderParameter("lights_out_dim", lit ? 0.0f : 0.60f);
            if (journeyBg.GetNodeOrNull<TextureRect>("CoastalAtmosphereOverlay")?.Material is ShaderMaterial atmoMat)
                atmoMat.SetShaderParameter("lights_out", lightsOut);
            if (journeyBg.GetNodeOrNull<TextureRect>("DistantSeaBeacon")?.Material is ShaderMaterial distBeaconMat)
                distBeaconMat.SetShaderParameter("lights_out", lightsOut);
            if (journeyBg.GetNodeOrNull<TextureRect>("SemaphoreSignalLamp")?.Material is ShaderMaterial semLampMat)
                semLampMat.SetShaderParameter("lights_out", lightsOut);

            Color propTint = lit ? Colors.White : new Color(0.66f, 0.74f, 0.88f, 1.0f);
            if (journeyBg.GetNodeOrNull<Sprite2D>("StationHearth") is { } hearth)
                hearth.Modulate = propTint;
            if (journeyBg.GetNodeOrNull<Sprite2D>("StationBench") is { } bench)
                bench.Modulate = propTint;
        }

        float lightActive = lit ? 1.0f : 0.0f;
        foreach (NRestSiteCharacter ch in room.Characters)
        {
            if (ch == null || !GodotObject.IsInstanceValid(ch))
                continue;

            if (ch.GetNodeOrNull<Node2D>(CustomActorRootName) is { } actorRoot)
            {
                if (actorRoot.GetNodeOrNull<Sprite2D>(CustomActorSpriteName)?.Material is ShaderMaterial actorMat)
                    actorMat.SetShaderParameter("light_active", lightActive);
                if (actorRoot.GetNodeOrNull<Sprite2D>(NecroFireName)?.Material is ShaderMaterial necroFireMat)
                    necroFireMat.SetShaderParameter("light_active", lightActive);

                if (actorRoot.GetNodeOrNull<Node2D>(OstyRootName) is { } ostyRoot)
                {
                    if (ostyRoot.GetNodeOrNull<Sprite2D>(OstySpriteName)?.Material is ShaderMaterial ostyMat)
                        ostyMat.SetShaderParameter("light_active", lightActive);
                    if (ostyRoot.GetNodeOrNull<Sprite2D>(OstyFireName)?.Material is ShaderMaterial ostyFireMat)
                        ostyFireMat.SetShaderParameter("light_active", lightActive);
                }

                // Soften vanilla's harsh flat DarkGray crush on the character container so our bespoke
                // shader twilight tint & living soul-fire stay cohesive with the moonlit station backdrop.
                if (ch.GetParent() is Control parentCtrl && parentCtrl.GetParent() == bgContainer)
                {
                    parentCtrl.Modulate = lit ? Colors.White : new Color(0.92f, 0.95f, 1.0f, 1.0f);
                }
            }
        }
    }

    /// <summary>
    /// Sets deterministic animation time on the sea shader, flickering firelight pools, all character idle shaders,
    /// and live Necrobinder/Osty blue soul-fire shaders for reproducible native probe captures &amp; seamless 4.0s GIFs.
    /// </summary>
    public static void SetDeterministicPreviewTime(NRestSiteRoom? room, float timeSec)
    {
        if (!TryFindJourneyBg(room, out _, out Control? journeyBg, out bool isCorridor) ||
            room == null || journeyBg == null)
        {
            return;
        }

        string[] bgChildNames = isCorridor
            ? ["CorridorSkybridgeBg", "CorridorSkyCloudsOverlay", "CorridorLightShaftsOverlay", "DistantSpireBeacon"]
            : ["CoastalStationBg", "OceanWaterOverlay", "CoastalAtmosphereOverlay", "DistantSeaBeacon", "SemaphoreSignalLamp"];
        foreach (string bgChildName in bgChildNames)
        {
            if (journeyBg.GetNodeOrNull<CanvasItem>(bgChildName)?.Material is ShaderMaterial bgShaderMat)
            {
                bgShaderMat.SetShaderParameter("time_sec", timeSec);
            }
        }

        if (journeyBg?.GetNodeOrNull<Control>("%RestSiteLighting") is { } lighting)
        {
            foreach (Node child in lighting.GetChildren())
            {
                if (child is CanvasItem ci && ci.Material is ShaderMaterial glowMat)
                {
                    glowMat.SetShaderParameter("time_sec", timeSec);
                }
            }
        }

        foreach (NRestSiteCharacter ch in room.Characters)
        {
            if (ch?.GetNodeOrNull<Node2D>(CustomActorRootName) is not { } actorRoot)
                continue;

            if (actorRoot.GetNodeOrNull<Sprite2D>(CustomActorSpriteName)?.Material is ShaderMaterial mat)
                mat.SetShaderParameter("time_sec", timeSec);
            if (actorRoot.GetNodeOrNull<Sprite2D>(NecroFireName)?.Material is ShaderMaterial nfMat)
                nfMat.SetShaderParameter("time_sec", timeSec);

            if (actorRoot.GetNodeOrNull<Node2D>(OstyRootName) is { } ostyRoot)
            {
                if (ostyRoot.GetNodeOrNull<Sprite2D>(OstySpriteName)?.Material is ShaderMaterial om)
                    om.SetShaderParameter("time_sec", timeSec);
                if (ostyRoot.GetNodeOrNull<Sprite2D>(OstyFireName)?.Material is ShaderMaterial ofMat)
                    ofMat.SetShaderParameter("time_sec", timeSec);
            }
        }
    }

    private static void ApplyBespokeActorVisual(
        NRestSiteCharacter ch,
        JourneyActorArchetype archetype,
        ActorSlotSpec slot,
        float phaseOffset,
        bool isCorridor)
    {
        Texture2D? tex = LoadTexture(slot.TexturePath!);
        if (tex == null)
            return;

        // 1. Hide vanilla SpineSprite children & helpers without freeing them so vanilla HideFlameGlow() stays safe.
        foreach (Node child in ch.GetChildren())
        {
            if (child is Node2D n2d &&
                (string.Equals(n2d.GetClass(), "SpineSprite", StringComparison.Ordinal) ||
                 n2d.Name == "OstyRightAnchor"))
            {
                n2d.Visible = false;
            }
            else if (child is Sprite2D sp)
            {
                sp.Visible = false;
            }
        }

        // 2. Compute effective scale from NRestSiteCharacter local space to viewport pixels
        float parentScaleY = ch.GetParent() is Control pc && MathF.Abs(pc.Scale.Y) > 0.001f ? MathF.Abs(pc.Scale.Y) : 0.5f;
        float charScaleY = MathF.Abs(ch.Scale.Y) > 0.001f ? MathF.Abs(ch.Scale.Y) : 0.760006f;
        float combinedScale = parentScaleY * charScaleY;
        float invScale = 1.0f / MathF.Max(combinedScale, 0.05f);

        float texW = MathF.Max(1f, tex.GetWidth());
        float texH = MathF.Max(1f, tex.GetHeight());
        float spriteScale = (slot.TargetHeightPx / texH) * invScale;
        float localW = texW * spriteScale;
        float localH = texH * spriteScale;

        // 3. Build bespoke actor container at child index 0 (behind ControlRoot / ThoughtBubbles / SelectionReticle)
        var actorRoot = new Node2D
        {
            Name = CustomActorRootName,
            Position = Vector2.Zero,
        };

        // Dual-layer grounded contact shadow (soft ambient penumbra + crisp dark contact core!)
        AddDualContactShadow(
            actorRoot,
            "ContactShadow",
            new Vector2(slot.ShadowOffsetX * invScale, slot.ShadowOffsetY * invScale),
            slot.ShadowRadiusX * invScale,
            slot.ShadowRadiusY * invScale,
            slot.ShadowAlpha,
            rotationRad: archetype == JourneyActorArchetype.Defect
                ? (isCorridor ? -0.18f : -0.26f)
                : (archetype == JourneyActorArchetype.Fool && !isCorridor ? -0.05f : 0f));

        // Secondary grounded contact shadow under Defect's draped/billowing teal cloak
        if (archetype == JourneyActorArchetype.Defect)
        {
            float dr = slot.TargetHeightPx / (isCorridor ? 224f : 198f);
            if (isCorridor)
            {
                // Soft faint airborne breeze shadow on the flat balcony below the horizontal streaming cape
                AddDualContactShadow(
                    actorRoot,
                    "DefectCapeShadow",
                    new Vector2(46f * dr * invScale, -16f * dr * invScale),
                    52f * dr * invScale,
                    11f * dr * invScale,
                    0.22f,
                    rotationRad: 0.0f);
            }
            else
            {
                AddDualContactShadow(
                    actorRoot,
                    "DefectCapeShadow",
                    new Vector2(46f * dr * invScale, -46f * dr * invScale),
                    50f * dr * invScale,
                    14f * dr * invScale,
                    0.56f,
                    rotationRad: 0.14f);
            }
        }

        // Soft vertical stone-corner ambient occlusion behind Corridor Silent so her left shoulder, back cloak,
        // and propped-back left bare foot weld physically onto the shaded limestone pillar return face.
        if (isCorridor && archetype == JourneyActorArchetype.Silent)
        {
            AddSilentPillarContactAo(actorRoot, slot, invScale);
        }

        // Extra tight shadow directly beneath Regent's terracotta minion in front-right of the stone throne!
        if (archetype == JourneyActorArchetype.Regent)
        {
            float mr = isCorridor ? (slot.TargetHeightPx / 338f) : 1.0f;
            AddDualContactShadow(
                actorRoot,
                "MinionShadow",
                new Vector2((isCorridor ? 70f * mr : 44f) * invScale, (isCorridor ? -10f * mr : -4f) * invScale),
                (isCorridor ? 36f * mr : 32f) * invScale,
                (isCorridor ? 11f * mr : 11f) * invScale,
                0.78f);
        }

        // Osty floating skeletal hand + wrist soul-fire sits slightly behind Necrobinder's cloak hem
        if (archetype == JourneyActorArchetype.Necrobinder)
        {
            AttachOstyBehindNecrobinder(actorRoot, slot, invScale, phaseOffset, isCorridor);
        }

        ShaderMaterial? actorMat = CreateActorShaderMaterial(
            slot,
            phaseOffset,
            capeWindStrength: archetype == JourneyActorArchetype.Defect ? (isCorridor ? 1.15f : 1.05f) : 0.0f);
        if (actorMat != null && isCorridor && archetype == JourneyActorArchetype.Defect)
        {
            // Calibrated to calm upright 3/4 rear-view Corridor char_defect.png (684x675): relaxed right hanging brass
            // arm & claw end at u=0.629, v>=0.450; free-flying 3-tail teal cape streams right across u=[0.53..0.946]
            // (upper cowl above v=0.390) with 0 brass pixels flexed (>0.005) across the entire 4.0s loop!
            actorMat.SetShaderParameter("cape_start_u", 0.53f);
            actorMat.SetShaderParameter("cape_body_u0", 0.636f);
            actorMat.SetShaderParameter("cape_body_u1", 0.672f);
            actorMat.SetShaderParameter("cape_cowl_v0", 0.390f);
            actorMat.SetShaderParameter("cape_cowl_v1", 0.330f);
            actorMat.SetShaderParameter("cape_spine_abc", new Vector3(0.35f, 0.14f, 0.03f));
            // Calm 4.0s harmonic self-luminous breathing strictly inside the rear-3/4 Cracked Core glass sphere
            actorMat.SetShaderParameter("core_glow_strength", 0.16f);
            actorMat.SetShaderParameter("core_uv_ellipse", new Vector4(0.351f, 0.433f, 0.139f, 0.092f));
        }
        bool leanSilentOnPillar = isCorridor && archetype == JourneyActorArchetype.Silent;
        var sprite = new Sprite2D
        {
            Name = CustomActorSpriteName,
            Texture = tex,
            Centered = true,
            // Pivot Corridor Silent around her standing foot (0, 0) so -6.5 deg tilts her upper shoulder LEFT into the stone pillar!
            Position = leanSilentOnPillar ? Vector2.Zero : new Vector2(0f, -localH * 0.5f),
            Offset = leanSilentOnPillar ? new Vector2(0f, -texH * 0.5f) : Vector2.Zero,
            RotationDegrees = leanSilentOnPillar ? -6.5f : 0f,
            Scale = new Vector2(spriteScale, spriteScale),
            // Settle Silent slightly deeper into the cool shaded pillar alcove so she harmonizes with the twilight shelter.
            Modulate = archetype == JourneyActorArchetype.Silent
                ? new Color(isCorridor ? 0.76f : 0.78f, isCorridor ? 0.80f : 0.81f, isCorridor ? 0.86f : 0.87f, 1.0f)
                : Colors.White,
            Material = actorMat,
        };
        actorRoot.AddChild(sprite);

        // Necrobinder's live skull soul-fire crowns the TOP of her cranium — strictly ABOVE ActorSprite!
        if (archetype == JourneyActorArchetype.Necrobinder)
        {
            AttachNecrobinderHeadSoulFireAndWisps(actorRoot, slot, spriteScale, invScale, phaseOffset, isCorridor);
        }

        ch.AddChild(actorRoot);
        ch.MoveChild(actorRoot, 0);

        // 4. Normalize ControlRoot & align Hitbox / SelectionReticle / ThoughtBubbles tightly around actor
        if (ch.GetNodeOrNull<Control>("ControlRoot") is { } controlRoot)
        {
            controlRoot.Position = Vector2.Zero;
            controlRoot.Scale = new Vector2(
                MathF.Abs(controlRoot.Scale.X) > 0.001f ? MathF.Abs(controlRoot.Scale.X) : 1f,
                MathF.Abs(controlRoot.Scale.Y) > 0.001f ? MathF.Abs(controlRoot.Scale.Y) : 1f);

            float leftExtra = (archetype == JourneyActorArchetype.Necrobinder && isCorridor) ? 132f * invScale : 0f;
            float rightExtra = (archetype == JourneyActorArchetype.Necrobinder && !isCorridor) ? 148f * invScale : 0f;
            float halfW = localW * 0.46f;
            float padTop = localH * (archetype == JourneyActorArchetype.Necrobinder ? 1.24f : 0.98f);
            float padBot = localH * 0.04f;

            if (controlRoot.GetNodeOrNull<Control>("Hitbox") is { } hitbox)
            {
                hitbox.OffsetLeft = -halfW - leftExtra;
                hitbox.OffsetRight = halfW + rightExtra;
                hitbox.OffsetTop = -padTop;
                hitbox.OffsetBottom = padBot;
            }

            if (controlRoot.GetNodeOrNull<Control>("SelectionReticle") is { } reticle)
            {
                reticle.OffsetLeft = (-halfW - leftExtra) * 1.06f;
                reticle.OffsetRight = (halfW + rightExtra) * 1.06f;
                reticle.OffsetTop = -padTop * 1.04f;
                reticle.OffsetBottom = padBot * 1.15f;
            }

            float bubbleY = -localH * 0.96f;
            if (controlRoot.GetNodeOrNull<Control>("ThoughtBubbleLeft") is { } leftBubble)
            {
                leftBubble.OffsetLeft = -halfW * 0.72f;
                leftBubble.OffsetRight = -halfW * 0.72f;
                leftBubble.OffsetTop = bubbleY;
                leftBubble.OffsetBottom = bubbleY;
            }

            if (controlRoot.GetNodeOrNull<Control>("ThoughtBubbleRight") is { } rightBubble)
            {
                rightBubble.OffsetLeft = halfW * 0.72f + rightExtra * 0.45f;
                rightBubble.OffsetRight = halfW * 0.72f + rightExtra * 0.45f;
                rightBubble.OffsetTop = bubbleY;
                rightBubble.OffsetBottom = bubbleY;
            }
        }
    }

    private static void AttachOstyBehindNecrobinder(
        Node2D actorRoot,
        ActorSlotSpec slot,
        float invScale,
        float phaseOffset,
        bool isCorridor)
    {
        float heightRatio = slot.TargetHeightPx / (isCorridor ? 242f : 216f);

        // Osty chunky skeletal hand + dedicated drop shadow + LIVE animated wrist soul-fire!
        Texture2D? ostyTex = LoadTexture(isCorridor ? CorridorOstyTexturePath : OstyTexturePath);
        if (ostyTex == null)
            return;

        float ostyTargetH = (isCorridor ? 74f : 88f) * heightRatio;
        float ostyScale = (ostyTargetH / MathF.Max(1f, ostyTex.GetHeight())) * invScale;
        float ostyLocalH = ostyTex.GetHeight() * ostyScale;
        // On Corridor, Osty rests cozy behind-left of standing Necrobinder warming beside the campfire
        Vector2 ostyAnchor = isCorridor
            ? new Vector2(-102f * heightRatio * invScale, -24f * heightRatio * invScale)
            : new Vector2(102f * heightRatio * invScale, -62f * heightRatio * invScale);

        // Soft drop shadow directly underneath Osty's bone hand
        AddDualContactShadow(
            actorRoot,
            "OstyShadow",
            ostyAnchor + new Vector2(0f, (isCorridor ? 2f : 6f) * heightRatio * invScale),
            (isCorridor ? 48f : 56f) * heightRatio * invScale,
            (isCorridor ? 14f : 16f) * heightRatio * invScale,
            isCorridor ? 0.72f : 0.64f);

        var ostyRoot = new Node2D
        {
            Name = OstyRootName,
            Position = ostyAnchor,
        };

        // For Corridor char_osty.png (340x295), dark void-navy wrist cuff opens upper-left at px (83.5, 56.4)
        Vector2 ostyFirePos = isCorridor
            ? new Vector2(-62f * ostyScale, -290f * ostyScale)
            : new Vector2(25f * ostyScale, -ostyLocalH * 1.08f);

        var ostyAura = new Sprite2D
        {
            Name = "OstySoulAura",
            Texture = GetSoulAuraTexture(),
            Position = ostyFirePos,
            Scale = new Vector2(0.80f * heightRatio * invScale, 0.68f * heightRatio * invScale),
            Modulate = new Color(0.20f, 0.72f, 1.0f, 0.30f),
            Material = new CanvasItemMaterial { BlendMode = CanvasItemMaterial.BlendModeEnum.Add },
        };
        ostyRoot.AddChild(ostyAura);

        Texture2D? ostyFireShape = LoadTexture(OstyFireShapePath);
        if (ostyFireShape != null)
        {
            ShaderMaterial? ofMat = CreateSoulFireShaderMaterial(
                phaseOffset + 1.45f,
                breezeLean: isCorridor ? 0.16f : 0.14f,
                intensity: 1.08f,
                baseFadeBot: isCorridor ? 0.80f : 0.96f,
                baseFadeTop: isCorridor ? 0.56f : 0.80f,
                coreMaskTop: 0.34f,
                coreMaskBot: 0.86f);
            float oFireScale = ((isCorridor ? 160f : 148f) * heightRatio / MathF.Max(1f, ostyFireShape.GetHeight())) * invScale;
            var ostyFire = new Sprite2D
            {
                Name = OstyFireName,
                Texture = ostyFireShape,
                Centered = true,
                Position = ostyFirePos,
                Rotation = isCorridor ? 0.14f : 0.06f,
                Scale = new Vector2(oFireScale * 0.90f, oFireScale * 1.08f),
                Material = ofMat,
            };
            ostyRoot.AddChild(ostyFire);
        }

        ActorSlotSpec ostySlot = slot with
        {
            BreathAmp = 0.0115f, // Gentle hovering float bob for Osty!
            BreezeAmp = 0.0038f,
            RimDir = new Vector2(0.15f, -0.98f),
            RimStrength = 0.24f,
            BounceStrength = 0.10f,
        };
        var ostySprite = new Sprite2D
        {
            Name = OstySpriteName,
            Texture = ostyTex,
            Centered = true,
            Position = new Vector2(0f, -ostyLocalH * 0.5f),
            Scale = new Vector2(ostyScale, ostyScale),
            Material = CreateActorShaderMaterial(ostySlot, phaseOffset + 1.8f, anchorBottomY: 1.0f),
        };
        ostyRoot.AddChild(ostySprite);

        actorRoot.AddChild(ostyRoot);
    }

    private static void AttachNecrobinderHeadSoulFireAndWisps(
        Node2D actorRoot,
        ActorSlotSpec slot,
        float necroSpriteScale,
        float invScale,
        float phaseOffset,
        bool isCorridor)
    {
        float heightRatio = slot.TargetHeightPx / (isCorridor ? 242f : 216f);

        // 1. Live animated vanilla `vfx_stepped_shader_fire_dark` soul-fire crowning Necrobinder's head,
        //    strictly ABOVE ActorSprite with a gradual transparent-to-deepening upward fade across her skull:
        //    lower bone cranium remains clearly readable -> smoothly darkens upward into mottled midnight-black
        //    & vibrant cobalt/electric-blue flames (`OuterColor = (0.17, 0.613, 1.0)`) rising tall into the breeze!
        //    `necro_fire_shape.png` (500x500) teardrop sits +25px right of canvas center -> compensated via Offset.X = -24.
        //    Standing Corridor char_necrobinder.png (295x600): skull center at px (104.5, 68.3) -> local (-43, -524) * scale.
        Vector2 skullCrownAnchor = isCorridor
            ? new Vector2(-43f * necroSpriteScale, -524f * necroSpriteScale)
            : new Vector2(12f * necroSpriteScale, -226f * necroSpriteScale);
        var necroAura = new Sprite2D
        {
            Name = "NecroSoulAura",
            Texture = GetSoulAuraTexture(),
            Position = skullCrownAnchor + new Vector2(12f * necroSpriteScale, (isCorridor ? -105f : -56f) * necroSpriteScale),
            Scale = new Vector2(0.88f * heightRatio * invScale, 0.82f * heightRatio * invScale),
            Modulate = new Color(0.17f, 0.61f, 1.0f, 0.22f),
            Material = new CanvasItemMaterial { BlendMode = CanvasItemMaterial.BlendModeEnum.Add },
        };
        actorRoot.AddChild(necroAura);

        Texture2D? necroFireShape = LoadTexture(NecroFireShapePath);
        if (necroFireShape != null)
        {
            ShaderMaterial? nfMat = CreateSoulFireShaderMaterial(
                phaseOffset,
                breezeLean: 0.20f,
                intensity: 1.08f,
                baseFadeBot: 0.83f,
                baseFadeTop: 0.54f,
                coreMaskTop: 0.38f,
                coreMaskBot: 0.84f);
            float fireScale = ((isCorridor ? 204f : 224f) * heightRatio / MathF.Max(1f, necroFireShape.GetHeight())) * invScale;
            var necroFire = new Sprite2D
            {
                Name = NecroFireName,
                Texture = necroFireShape,
                Centered = true,
                Position = skullCrownAnchor,
                Offset = new Vector2(-24f, -necroFireShape.GetHeight() * 0.29f),
                Rotation = isCorridor ? 0.20f : 0.24f,
                Scale = new Vector2(fireScale * 0.80f, fireScale * 1.14f),
                Material = nfMat,
            };
            actorRoot.AddChild(necroFire);
        }

        // 2. Subtle rising spectral cyan soul-wisps drifting off Necrobinder & Osty in the coastal breeze
        Texture2D? dotTex = LoadTexture(DotParticlePath);
        if (dotTex != null)
        {
            var ramp = new Gradient
            {
                Offsets = [0.0f, 0.28f, 0.78f, 1.0f],
                Colors =
                [
                    new Color(0.24f, 0.76f, 1.0f, 0.0f),
                    new Color(0.32f, 0.82f, 1.0f, 0.85f),
                    new Color(0.12f, 0.44f, 0.92f, 0.45f),
                    new Color(0.06f, 0.20f, 0.55f, 0.0f),
                ],
            };
            var wisps = new CpuParticles2D
            {
                Name = "SoulFireWisps",
                Material = new CanvasItemMaterial { BlendMode = CanvasItemMaterial.BlendModeEnum.Add },
                Position = new Vector2((isCorridor ? -46f : 46f) * heightRatio * invScale, (isCorridor ? -212f : -196f) * heightRatio * invScale),
                Amount = 16,
                Texture = dotTex,
                Lifetime = 2.6,
                Preprocess = 2.0,
                LocalCoords = true,
                EmissionShape = CpuParticles2D.EmissionShapeEnum.Rectangle,
                EmissionRectExtents = new Vector2(64f * heightRatio * invScale, 28f * heightRatio * invScale),
                Direction = new Vector2(0.45f, -1.0f),
                Spread = 28.0f,
                Gravity = new Vector2(18f * invScale, -22f * invScale),
                InitialVelocityMin = 14f * invScale,
                InitialVelocityMax = 34f * invScale,
                ScaleAmountMin = 0.022f * invScale,
                ScaleAmountMax = 0.052f * invScale,
                ColorRamp = ramp,
            };
            actorRoot.AddChild(wisps);
        }
    }

    private static void AddDualContactShadow(
        Node2D parent,
        string baseName,
        Vector2 position,
        float radiusX,
        float radiusY,
        float alpha,
        float rotationRad = 0f)
    {
        var wide = new Sprite2D
        {
            Name = baseName + "Wide",
            Texture = GetWideShadowTexture(),
            Position = position,
            Rotation = rotationRad,
            Scale = new Vector2((radiusX * 2.15f) / 256f, (radiusY * 2.15f) / 128f),
            Modulate = new Color(1f, 1f, 1f, alpha * 0.72f),
        };
        parent.AddChild(wide);

        var core = new Sprite2D
        {
            Name = baseName + "Core",
            Texture = GetCoreShadowTexture(),
            Position = position + new Vector2(0f, -radiusY * 0.06f),
            Rotation = rotationRad,
            Scale = new Vector2((radiusX * 1.48f) / 128f, (radiusY * 1.38f) / 64f),
            Modulate = new Color(1f, 1f, 1f, MathF.Min(0.95f, alpha * 0.94f)),
        };
        parent.AddChild(core);
    }

    private static void AddSilentPillarContactAo(Node2D parent, ActorSlotSpec slot, float invScale)
    {
        float hr = slot.TargetHeightPx / 224f;
        float aoW = 42f * hr * invScale;
        float aoH = 178f * hr * invScale;
        // Left edge of the AO strip aligns right on Pillar 3's vertical stone corner (x=1522 -> dx=-48px at h=224),
        // stopping strictly at the bevel so shadow falls ONLY on the shaded perpendicular limestone return wall!
        var wallAo = new Sprite2D
        {
            Name = "PillarContactAo",
            Texture = GetWallContactAoTexture(),
            Centered = false,
            Position = new Vector2(-47f * hr * invScale, -186f * hr * invScale),
            Scale = new Vector2(aoW / 64f, aoH / 192f),
            Modulate = new Color(1f, 1f, 1f, 0.54f),
        };
        parent.AddChild(wallAo);

        // Tighter secondary contact patch right behind her propped-back left bare foot on the stone pedestal
        var footWallAo = new Sprite2D
        {
            Name = "PillarFootContactAo",
            Texture = GetCoreShadowTexture(),
            Position = new Vector2(-34f * hr * invScale, -56f * hr * invScale),
            Scale = new Vector2((24f * hr * invScale) / 128f, (42f * hr * invScale) / 64f),
            Modulate = new Color(1f, 1f, 1f, 0.42f),
        };
        parent.AddChild(footWallAo);
    }

    private static ImageTexture GetWallContactAoTexture()
    {
        if (_cachedWallContactAoTexture != null && GodotObject.IsInstanceValid(_cachedWallContactAoTexture))
            return _cachedWallContactAoTexture;

        const int w = 64;
        const int h = 192;
        const byte r = 13; // round(0.05f * 255f)
        const byte g = 15; // round(0.06f * 255f)
        const byte b = 26; // round(0.10f * 255f)
        byte[] bytes = new byte[w * h * 4];
        int offset = 0;
        for (int y = 0; y < h; y++)
        {
            float v = (y + 0.5f) / h;
            // Smooth vertical envelope fading out cleanly above her shoulder and just above the floor baseboard
            float vTop = Math.Clamp(v / 0.16f, 0f, 1f);
            float vBot = Math.Clamp((1f - v) / 0.14f, 0f, 1f);
            float vy = (vTop * vTop * (3f - 2f * vTop)) * (vBot * vBot * (3f - 2f * vBot));
            for (int x = 0; x < w; x++)
            {
                float u = (x + 0.5f) / w;
                // Crisp 2-3px soft bevel along the vertical stone corner (u=0), wide gentle decay rightward onto the wall
                float leftEdge = Math.Clamp(u / 0.08f, 0f, 1f);
                leftEdge = leftEdge * leftEdge * (3f - 2f * leftEdge);
                float rightFalloff = MathF.Pow(Math.Clamp(1f - u, 0f, 1f), 1.65f);
                float alpha = leftEdge * rightFalloff * vy;
                bytes[offset++] = r;
                bytes[offset++] = g;
                bytes[offset++] = b;
                bytes[offset++] = (byte)Math.Clamp((int)MathF.Round(alpha * 255f, MidpointRounding.AwayFromZero), 0, 255);
            }
        }

        using Image img = Image.CreateFromData(w, h, false, Image.Format.Rgba8, bytes);
        _cachedWallContactAoTexture = ImageTexture.CreateFromImage(img);
        return _cachedWallContactAoTexture;
    }

    private static ShaderMaterial? CreateActorShaderMaterial(
        ActorSlotSpec slot,
        float phaseOffset,
        float anchorBottomY = 0.92f,
        float capeWindStrength = 0.0f)
    {
        if (_cachedActorShader != null && !GodotObject.IsInstanceValid(_cachedActorShader))
            _cachedActorShader = null;
        _cachedActorShader ??= ResourceLoader.Exists(ActorShaderPath)
            ? ResourceLoader.Load<Shader>(ActorShaderPath, null, ResourceLoader.CacheMode.Reuse)
            : null;
        if (_cachedActorShader == null || !GodotObject.IsInstanceValid(_cachedActorShader))
            return null;

        var mat = new ShaderMaterial { Shader = _cachedActorShader };
        mat.SetShaderParameter("time_sec", -1.0f);
        mat.SetShaderParameter("phase_offset", phaseOffset);
        mat.SetShaderParameter("breath_amp", slot.BreathAmp);
        mat.SetShaderParameter("breath_speed", 1.5707963f); // Exact 4.0s loop harmonic
        mat.SetShaderParameter("breeze_amp", slot.BreezeAmp);
        mat.SetShaderParameter("breeze_speed", 1.5707963f);
        mat.SetShaderParameter("anchor_bottom_y", anchorBottomY);
        mat.SetShaderParameter("light_active", 1.0f);
        mat.SetShaderParameter("cape_wind_strength", capeWindStrength);
        mat.SetShaderParameter("rim_dir", slot.RimDir);
        mat.SetShaderParameter("rim_tint", slot.RimTint);
        mat.SetShaderParameter("rim_strength", slot.RimStrength);
        mat.SetShaderParameter("bounce_tint", slot.BounceTint);
        mat.SetShaderParameter("bounce_strength", slot.BounceStrength);
        return mat;
    }

    private static ShaderMaterial? CreateSoulFireShaderMaterial(
        float phaseOffset,
        float breezeLean,
        float intensity,
        float baseFadeBot = 0.90f,
        float baseFadeTop = 0.56f,
        float coreMaskTop = 0.36f,
        float coreMaskBot = 0.88f)
    {
        if (_cachedSoulFireShader != null && !GodotObject.IsInstanceValid(_cachedSoulFireShader))
            _cachedSoulFireShader = null;
        _cachedSoulFireShader ??= ResourceLoader.Exists(SoulFireShaderPath)
            ? ResourceLoader.Load<Shader>(SoulFireShaderPath, null, ResourceLoader.CacheMode.Reuse)
            : null;
        if (_cachedSoulFireShader == null || !GodotObject.IsInstanceValid(_cachedSoulFireShader))
            return null;

        var mat = new ShaderMaterial { Shader = _cachedSoulFireShader };
        if (LoadTexture(FireNoise1Path) is { } n1)
            mat.SetShaderParameter("noise_tex_1", n1);
        if (LoadTexture(FireNoise2Path) is { } n2)
            mat.SetShaderParameter("noise_tex_2", n2);
        if (LoadTexture(FireDistortPath) is { } dt)
            mat.SetShaderParameter("distort_tex", dt);

        mat.SetShaderParameter("time_sec", -1.0f);
        mat.SetShaderParameter("phase_offset", phaseOffset);
        // Exact vanilla `necrobinder_rest_site.tscn` OuterColor & InnerColor
        mat.SetShaderParameter("outer_color", new Color(0.17f, 0.6127f, 1.0f, 1.0f));
        mat.SetShaderParameter("inner_color", new Color(0.0f, 0.0373f, 0.08f, 1.0f));
        mat.SetShaderParameter("breeze_lean", breezeLean);
        mat.SetShaderParameter("flame_intensity", intensity);
        mat.SetShaderParameter("light_active", 1.0f);
        mat.SetShaderParameter("base_fade_bot", baseFadeBot);
        mat.SetShaderParameter("base_fade_top", baseFadeTop);
        mat.SetShaderParameter("core_mask_top", coreMaskTop);
        mat.SetShaderParameter("core_mask_bot", coreMaskBot);
        return mat;
    }

    private static Texture2D? LoadTexture(string path)
    {
        if (TextureCache.TryGetValue(path, out Texture2D? cached) && cached != null && GodotObject.IsInstanceValid(cached))
            return cached;

        if (!ResourceLoader.Exists(path))
            return null;

        Texture2D? loaded = ResourceLoader.Load<Texture2D>(path, null, ResourceLoader.CacheMode.Reuse);
        if (loaded != null && GodotObject.IsInstanceValid(loaded))
            TextureCache[path] = loaded;
        return loaded;
    }

    private static GradientTexture2D GetWideShadowTexture()
    {
        if (_cachedWideShadowTexture != null && GodotObject.IsInstanceValid(_cachedWideShadowTexture))
            return _cachedWideShadowTexture;

        var grad = new Gradient
        {
            Offsets = [0.0f, 0.55f, 1.0f],
            Colors = [new Color(0.02f, 0.04f, 0.08f, 0.72f), new Color(0.02f, 0.04f, 0.08f, 0.28f), new Color(0.02f, 0.04f, 0.08f, 0f)],
        };
        _cachedWideShadowTexture = new GradientTexture2D
        {
            Gradient = grad,
            Width = 256,
            Height = 128,
            Fill = GradientTexture2D.FillEnum.Radial,
            FillFrom = new Vector2(0.5f, 0.5f),
            FillTo = new Vector2(0.5f, 0.0f),
        };
        return _cachedWideShadowTexture;
    }

    private static GradientTexture2D GetCoreShadowTexture()
    {
        if (_cachedCoreShadowTexture != null && GodotObject.IsInstanceValid(_cachedCoreShadowTexture))
            return _cachedCoreShadowTexture;

        var grad = new Gradient
        {
            Offsets = [0.0f, 0.45f, 1.0f],
            Colors = [new Color(0.01f, 0.02f, 0.05f, 0.88f), new Color(0.01f, 0.02f, 0.05f, 0.40f), new Color(0.01f, 0.02f, 0.05f, 0f)],
        };
        _cachedCoreShadowTexture = new GradientTexture2D
        {
            Gradient = grad,
            Width = 128,
            Height = 64,
            Fill = GradientTexture2D.FillEnum.Radial,
            FillFrom = new Vector2(0.5f, 0.5f),
            FillTo = new Vector2(0.5f, 0.0f),
        };
        return _cachedCoreShadowTexture;
    }

    private static GradientTexture2D GetSoulAuraTexture()
    {
        if (_cachedSoulAuraTexture != null && GodotObject.IsInstanceValid(_cachedSoulAuraTexture))
            return _cachedSoulAuraTexture;

        var grad = new Gradient
        {
            Offsets = [0.0f, 0.45f, 0.90f, 1.0f],
            Colors =
            [
                new Color(0.28f, 0.78f, 1.0f, 0.85f),
                new Color(0.14f, 0.52f, 0.95f, 0.34f),
                new Color(0.06f, 0.28f, 0.72f, 0.0f),
                new Color(0.0f, 0.0f, 0.0f, 0.0f),
            ],
        };
        _cachedSoulAuraTexture = new GradientTexture2D
        {
            Gradient = grad,
            Width = 128,
            Height = 128,
            Fill = GradientTexture2D.FillEnum.Radial,
            FillFrom = new Vector2(0.5f, 0.5f),
            FillTo = new Vector2(0.5f, 0.0f),
        };
        return _cachedSoulAuraTexture;
    }

    private static void HideRestSiteCharacter(NRestSiteCharacter ch, string reason)
    {
        // Keep NRestSiteCharacter alive inside room.Characters & scene tree so native multiplayer option hover,
        // confirmation, HideFlameGlow(), and GetCharacterForPlayer() never throw; teammates remain Mend-targetable
        // via their top-left multiplayer portrait panels (NMultiplayerPlayerState).
        ch.Visible = false;
        ch.SetMeta(HiddenReasonMetaKey, reason);

        foreach (Node child in ch.GetChildren())
        {
            if (child is Node2D n2d &&
                (string.Equals(n2d.GetClass(), "SpineSprite", StringComparison.Ordinal) ||
                 n2d.Name == "OstyRightAnchor"))
            {
                n2d.Visible = false;
            }
            else if (child is Sprite2D sp)
            {
                sp.Visible = false;
            }
        }

        if (ch.GetNodeOrNull<Control>("ControlRoot") is { } controlRoot)
        {
            if (controlRoot.GetNodeOrNull<Control>("Hitbox") is { } hitbox)
            {
                hitbox.Visible = false;
                hitbox.MouseFilter = Control.MouseFilterEnum.Ignore;
                hitbox.FocusMode = Control.FocusModeEnum.None;
                hitbox.OffsetLeft = 0f;
                hitbox.OffsetRight = 0f;
                hitbox.OffsetTop = 0f;
                hitbox.OffsetBottom = 0f;
            }

            if (controlRoot.GetNodeOrNull<Control>("SelectionReticle") is { } reticle)
            {
                reticle.Visible = false;
            }
        }
    }

    private static string NormalizeCharacterKey(string? raw) =>
        string.IsNullOrWhiteSpace(raw) ? string.Empty : raw.Trim().ToUpperInvariant();

    private static string GetCharacterIdentityKey(CharacterModel? model, JourneyActorArchetype archetype)
    {
        if (archetype != JourneyActorArchetype.OtherModded)
            return archetype.ToString();

        if (model == null)
            return string.Empty;

        string idFull = NormalizeCharacterKey(model.Id?.ToString());
        if (idFull.Length > 0)
            return idFull;

        string idEntry = NormalizeCharacterKey(model.Id?.Entry);
        return idEntry.Length > 0 ? idEntry : (model.GetType().FullName ?? model.GetType().Name);
    }

    private static bool TryGetRegisteredModSlot(CharacterModel model, bool isCorridor, out ActorSlotSpec slot)
    {
        string fullKey = NormalizeCharacterKey(model.Id?.ToString());
        string entryKey = NormalizeCharacterKey(model.Id?.Entry);

        lock (AdaptedRegistryLock)
        {
            if (fullKey.Length > 0 && AdaptedModCharacters.TryGetValue((fullKey, isCorridor), out slot))
                return true;
            if (entryKey.Length > 0 && AdaptedModCharacters.TryGetValue((entryKey, isCorridor), out slot))
                return true;
        }

        slot = default;
        return false;
    }

    private static bool TryGetNodeMetaModSlot(NRestSiteCharacter ch, bool isCorridor, out ActorSlotSpec slot)
    {
        string flagKey = isCorridor ? CorridorAdaptedMetaKey : StationAdaptedMetaKey;
        if (!ch.HasMeta(flagKey))
        {
            slot = default;
            return false;
        }

        Variant flagVal = ch.GetMeta(flagKey);
        if (flagVal.VariantType != Variant.Type.Bool || !flagVal.AsBool())
        {
            slot = default;
            return false;
        }

        string prefix = isCorridor ? "sts2_things_journey_corridor_" : "sts2_things_journey_station_";
        Vector2 anchor = ch.HasMeta(prefix + "anchor") && ch.GetMeta(prefix + "anchor").VariantType == Variant.Type.Vector2
            ? ch.GetMeta(prefix + "anchor").AsVector2()
            : (isCorridor ? new Vector2(1372f, 822f) : new Vector2(1510f, 822f));
        float height = ch.HasMeta(prefix + "height") && ch.GetMeta(prefix + "height").VariantType is Variant.Type.Float or Variant.Type.Int
            ? MathF.Max(16f, (float)ch.GetMeta(prefix + "height").AsDouble())
            : 230f;
        string? texPath = ch.HasMeta(prefix + "texture") && ch.GetMeta(prefix + "texture").VariantType == Variant.Type.String
            ? ch.GetMeta(prefix + "texture").AsString()
            : null;
        bool faceLeft = ch.HasMeta(prefix + "face_left") && ch.GetMeta(prefix + "face_left").VariantType == Variant.Type.Bool
            && ch.GetMeta(prefix + "face_left").AsBool();

        slot = new ActorSlotSpec(
            ViewportAnchor: anchor,
            TargetHeightPx: height,
            ShadowRadiusX: 64f,
            ShadowRadiusY: 18f,
            ShadowAlpha: 0.72f,
            ShadowOffsetX: 0f,
            ShadowOffsetY: -8f,
            BreathAmp: 0.0038f,
            BreezeAmp: 0.0024f,
            RimDir: isCorridor ? new Vector2(-0.78f, 0.62f) : new Vector2(-0.75f, 0.65f),
            RimTint: new Color(1.0f, 0.66f, 0.30f, 1f),
            RimStrength: 0.22f,
            BounceTint: new Color(1.0f, 0.58f, 0.22f, 1f),
            BounceStrength: 0.11f,
            TexturePath: string.IsNullOrWhiteSpace(texPath) ? null : texPath.Trim(),
            ModdedFaceLeft: faceLeft);
        return true;
    }

    private static bool TryResolvePrimarySlot(
        NRestSiteCharacter ch,
        CharacterModel? model,
        JourneyActorArchetype archetype,
        bool isCorridor,
        out ActorSlotSpec slot)
    {
        if (archetype != JourneyActorArchetype.OtherModded)
        {
            slot = isCorridor
                ? archetype switch
                {
                    JourneyActorArchetype.Ironclad => CorridorIroncladSlot,
                    JourneyActorArchetype.Silent => CorridorSilentSlot,
                    JourneyActorArchetype.Defect => CorridorDefectSlot,
                    JourneyActorArchetype.Necrobinder => CorridorNecrobinderSlot,
                    JourneyActorArchetype.Regent => CorridorRegentSlot,
                    _ => CorridorFoolSlot,
                }
                : archetype switch
                {
                    JourneyActorArchetype.Ironclad => StationIroncladSlot,
                    JourneyActorArchetype.Silent => StationSilentSlot,
                    JourneyActorArchetype.Defect => StationDefectSlot,
                    JourneyActorArchetype.Necrobinder => StationNecrobinderSlot,
                    JourneyActorArchetype.Regent => StationRegentSlot,
                    _ => StationFoolSlot,
                };
            return true;
        }

        if (model != null && TryGetRegisteredModSlot(model, isCorridor, out slot))
            return true;

        return TryGetNodeMetaModSlot(ch, isCorridor, out slot);
    }

    private static JourneyActorArchetype ClassifyCharacter(CharacterModel? model)
    {
        if (model == null)
            return JourneyActorArchetype.OtherModded;

        return model switch
        {
            Ironclad => JourneyActorArchetype.Ironclad,
            Silent => JourneyActorArchetype.Silent,
            Defect => JourneyActorArchetype.Defect,
            Necrobinder => JourneyActorArchetype.Necrobinder,
            Regent => JourneyActorArchetype.Regent,
            _ when model.GetType().Assembly == typeof(Ironclad).Assembly &&
                   (string.Equals(model.GetType().Name, "Fool", StringComparison.Ordinal) ||
                    string.Equals(model.Id.Entry, "FOOL", StringComparison.OrdinalIgnoreCase))
                => JourneyActorArchetype.Fool,
            _ => JourneyActorArchetype.OtherModded,
        };
    }

    private static Vector2 ConvertBgLocalToParentLocal(Control bgContainer, Node? parent, Vector2 bgLocalPos)
    {
        if (parent == null || parent == bgContainer)
            return bgLocalPos;

        var chain = new List<Node>();
        Node? cursor = parent;
        while (cursor != null && cursor != bgContainer)
        {
            chain.Add(cursor);
            cursor = cursor.GetParent();
        }

        Vector2 local = bgLocalPos;
        for (int i = chain.Count - 1; i >= 0; i--)
        {
            if (chain[i] is Control ctrl)
            {
                float sx = MathF.Abs(ctrl.Scale.X) > 0.0001f ? ctrl.Scale.X : 1f;
                float sy = MathF.Abs(ctrl.Scale.Y) > 0.0001f ? ctrl.Scale.Y : 1f;
                local = new Vector2((local.X - ctrl.Position.X) / sx, (local.Y - ctrl.Position.Y) / sy);
            }
            else if (chain[i] is Node2D n2d)
            {
                float sx = MathF.Abs(n2d.Scale.X) > 0.0001f ? n2d.Scale.X : 1f;
                float sy = MathF.Abs(n2d.Scale.Y) > 0.0001f ? n2d.Scale.Y : 1f;
                local = new Vector2((local.X - n2d.Position.X) / sx, (local.Y - n2d.Position.Y) / sy);
            }
        }

        return local;
    }

    private static bool IsCharacterFlipped(NRestSiteCharacter ch)
    {
        if (ch.GetNodeOrNull<Control>("ControlRoot") is { } controlRoot)
            return controlRoot.Scale.X < 0f;

        foreach (Node child in ch.GetChildren())
        {
            if (child is Node2D n2d && string.Equals(n2d.GetClass(), "SpineSprite", StringComparison.Ordinal))
                return n2d.Scale.X < 0f;
        }

        return false;
    }
}

[HarmonyPatch(typeof(NRestSiteRoom), "ExtinguishFireIfAble")]
internal static class JourneyRestSiteExtinguishPatch
{
    private static readonly AccessTools.FieldRef<NRestSiteRoom, Control?> RestSiteLightingRef =
        AccessTools.FieldRefAccess<NRestSiteRoom, Control?>("_restSiteLighting");

    internal static bool IsLightingVisible(NRestSiteRoom room)
    {
        Control? lighting = RestSiteLightingRef(room);
        return lighting == null || lighting.Visible;
    }

    private static void Postfix(NRestSiteRoom __instance)
    {
        bool lit = IsLightingVisible(__instance);
        JourneyRestSiteLayoutPatch.SyncJourneyLightingState(__instance, lit);
        JourneyRestSiteMusicController.SyncCampfireLitState(__instance, lit);
    }
}
