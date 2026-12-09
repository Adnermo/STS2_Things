using System.Collections.Generic;
using System.Linq;
using Godot;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Rooms;
using STS2_Things.Afflictions;
using STS2_Things.Cards;
using STS2_Things.Config;
using STS2_Things.Monsters;
using STS2_Things.Powers;
using STS2_Things.Visuals;

namespace STS2_Things.Encounters;

/// <summary>
/// 杰作 #A0002 日 · #A0003 月 / 未竟之作 #A???? 明 — Complete Three-Phase Act 3 "Journey" (征程) Monumental Boss Encounter.
/// Registered automatically via ModelDb without altering the vanilla Glory act pool.
/// Players stand centered on the severely wrecked vintage coastal train deck facing:
///   - Phase 1 (杰作 #A0003 月) -> Moonset -> serene 1-turn 0-monster Dawn Rest Turn
///   - Phase 2 (杰作 #A0002 日) -> Sun dips slightly as the rising Moon slowly merges in front of it
///   - Phase 3 (未竟之作 #A???? 明) -> star-studded midday Totality &amp; paper-burning eclipse climax!
/// </summary>
public sealed class ThingsSunAndMoonBossEncounter : ModBossEncounter
{
    public const string BossSlot = "boss";
    public const string SunBossSlot = "sun_boss";
    public const string EclipseBossSlot = "eclipse_boss";

    protected override string IconName => "sun_and_moon";

    public override RoomType RoomType => RoomType.Boss;

    // 日·月·曀专属多阶段自适应 Boss 战曲（仿原版 FMOD .bank 7 分轨状态机，经 SunAndMoonBossMusicController 调度）
    public override string CustomBgm => ConfiguredBgm("res://music/sun_and_moon/sun_and_moon_boss_theme.wav");

    public override bool IsWeak => false;

    public override bool HasScene => true;

    protected override bool HasCustomBackground => true;

    public override bool FullyCenterPlayers => true;

    public override float GetCameraScaling() => 0.72f;

    public override Vector2 GetCameraOffset() => Vector2.Zero;

    public override IReadOnlyList<string> Slots => [BossSlot, SunBossSlot, EclipseBossSlot];

    public override IEnumerable<MonsterModel> AllPossibleMonsters =>
    [
        ModelDb.Monster<ThingsMoonCelestial>(),
        ModelDb.Monster<ThingsSunCelestial>(),
        ModelDb.Monster<ThingsEclipseCelestial>(),
    ];

    public override IEnumerable<string> ExtraAssetPaths =>
    new[]
    {
        "res://images/map/sun_and_moon_boss_icon.png",
        "res://images/map/sun_and_moon_boss_icon_outline.png",
        "res://images/ui/run_history/things_sun_and_moon_boss_encounter.png",
        "res://images/ui/run_history/things_sun_and_moon_boss_encounter_outline.png",
        "res://images/rooms/sun_and_moon/moon_surface_equirect.png",
        "res://images/rooms/sun_and_moon/sun_surface_equirect.png",
        "res://images/rooms/journey_train/journey_train_ruined_interior.png",
        "res://images/rooms/journey_train/journey_train_ruined_window_mask.png",
        "res://images/rooms/journey_train/journey_train_ruined_fg.png",
        ResolveShaderAssetPath(
            "res://shaders/backgrounds/sun_and_moon_sea_backdrop.gdshader",
            "res://shaders/backgrounds/sun_and_moon_sea_backdrop_lowperf.gdshader"),
        ResolveShaderAssetPath(
            "res://shaders/backgrounds/sun_and_moon_celestial_orb.gdshader",
            "res://shaders/backgrounds/sun_and_moon_celestial_orb_lowperf.gdshader"),
        ResolveShaderAssetPath(
            "res://shaders/backgrounds/sun_and_moon_tidal_wave.gdshader",
            "res://shaders/backgrounds/sun_and_moon_tidal_wave_lowperf.gdshader"),
        "res://shaders/backgrounds/sun_and_moon_solar_flare.gdshader",
        ResolveShaderAssetPath(
            "res://shaders/backgrounds/sun_and_moon_train_lighting.gdshader",
            "res://shaders/backgrounds/sun_and_moon_train_lighting_lowperf.gdshader"),
        ModelDb.Power<ThingsCelestialCyclePower>().ResolvedBigIconPath,
        ModelDb.Power<ThingsLunarTidePower>().ResolvedBigIconPath,
        ModelDb.Power<ThingsLunarChillCadencePower>().ResolvedBigIconPath,
        ModelDb.Power<ThingsLunarFrostPower>().ResolvedBigIconPath,
        ModelDb.Power<ThingsSolarCoronaPower>().ResolvedBigIconPath,
        ModelDb.Power<ThingsSolarEmberCadencePower>().ResolvedBigIconPath,
        ModelDb.Power<ThingsSolarScorchPower>().ResolvedBigIconPath,
        ModelDb.Power<ThingsSyzygyCoronaPower>().ResolvedBigIconPath,
        ModelDb.Power<ThingsSolunarCadencePower>().ResolvedBigIconPath,
        ModelDb.Card<ThingsTidalDrenchCard>().PortraitPath,
        ModelDb.Card<ThingsSunstrokeCard>().PortraitPath,
        ModelDb.Affliction<ThingsFrozen>().OverlayPath,
        NFrozenCardOverlay.EffectScenePath,
        ModelDb.Affliction<ThingsAflame>().OverlayPath,
        NAflameCardOverlay.EffectScenePath,
        ModelDb.Affliction<ThingsMelting>().OverlayPath,
        NMeltingCardOverlay.EffectScenePath,
    }
    .Concat(NMeltingCardOverlay.RequiredAssetPaths)
    .Concat(ModelDb.Monster<ThingsMoonCelestial>().AssetPaths)
    .Concat(ModelDb.Monster<ThingsSunCelestial>().AssetPaths)
    .Concat(ModelDb.Monster<ThingsEclipseCelestial>().AssetPaths)
    .Distinct();

    private static string ResolveShaderAssetPath(string standardPath, string lowPerfPath) =>
        ThingsPerfProfile.IsLowPerfEnabled && ResourceLoader.Exists(lowPerfPath)
            ? lowPerfPath
            : standardPath;

    protected override IReadOnlyList<(MonsterModel, string?)> GenerateMonsters() =>
        [(ModelDb.Monster<ThingsMoonCelestial>().ToMutable(), BossSlot)];
}
