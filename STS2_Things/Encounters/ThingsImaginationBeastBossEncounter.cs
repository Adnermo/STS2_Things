using System;
using System.Collections.Generic;
using System.Linq;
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
/// 想象之兽 (Beast of Imagination) — Standalone Act 3 "Journey" (征程) Boss encounter.
/// Registered automatically via ModelDb without altering the vanilla Glory act pool.
/// Features a colossal floating Van Gogh doodle-whale whose moves progressively repaint
/// the Journey corridor outdoor sky into a boiling animated Starry Night (0% -> 33% -> 66% -> 100%).
/// </summary>
public sealed class ThingsImaginationBeastBossEncounter : ModBossEncounter
{
    protected override string IconName => "imagination_beast";

    public override RoomType RoomType => RoomType.Boss;

    // 想象之兽专属 8 态同相位锁拍自适应 Boss 战曲（8 轨等长 135.574s QOA + 终结尾奏，经 ImaginationBeastBossMusicController 调度）
    public override string CustomBgm => ConfiguredBgm("res://music/imagination_beast/imagination_beast_boss_theme.wav");

    public override bool IsWeak => false;

    public override bool HasScene => false;

    protected override bool HasCustomBackground => true;

    public override IEnumerable<MonsterModel> AllPossibleMonsters =>
        [ModelDb.Monster<ThingsImaginationBeast>()];

    public override IEnumerable<string> ExtraAssetPaths => BuildExtraAssetPaths();

    private static IEnumerable<string> BuildExtraAssetPaths()
    {
        bool isLowPerf = ThingsPerfProfile.IsLowPerfEnabled;
        bool isMobile = NJourneyCorridorBackground.IsMobileRuntime();

        var paths = new List<string>
        {
            "res://images/map/imagination_beast_boss_icon.png",
            "res://images/map/imagination_beast_boss_icon_outline.png",
            "res://images/ui/run_history/things_imagination_beast_boss_encounter.png",
            "res://images/ui/run_history/things_imagination_beast_boss_encounter_outline.png",
            "res://images/rooms/imagination_beast/van_gogh_starry_panorama.png",
            "res://images/rooms/imagination_beast/van_gogh_starry_flow.png",
            "res://images/rooms/imagination_beast/van_gogh_oil_corridor.png",
            "res://images/rooms/imagination_beast/van_gogh_corridor_flow.png",
            isLowPerf
                ? NJourneyCorridorBackground.TyndallRaysLowPerfShaderPath
                : NJourneyCorridorBackground.TyndallRaysShaderPath,
            isLowPerf
                ? ThingsImaginationBeast.DoodleLowPerfShaderPath
                : ThingsImaginationBeast.DoodleShaderPath,
            "res://materials/monsters/imagination_beast_doodle.tres",
            "res://shaders/cards/scribbled_rim.gdshader",
            "res://materials/vfx/ui/card/scribbled/scribbled_rim.tres",
            "res://images/vfx/ui/card/scribbled/scribbled_card_rim.png",
            "res://images/vfx/ui/card/scribbled/scribbled_card_flow.png",
            "res://images/vfx/ui/card/scribbled/scribbled_card_vignette_masked.png",
            "res://images/vfx/ui/card/scribbled/scribbled_card_glow_masked.png",
            "res://images/vfx/ui/card/scribbled/scribbled_star_a.png",
            "res://images/vfx/ui/card/scribbled/scribbled_star_b.png",
            "res://images/vfx/ui/card/scribbled/scribbled_crescent.png",
            ModelDb.Affliction<ThingsScribbled>().OverlayPath,
            NScribbledCardOverlay.EffectScenePath,
            ModelDb.Affliction<ThingsAsciiEncoded>().OverlayPath,
            isLowPerf
                ? NAsciiCrtLowPerfFrameOverlay.ShaderPath
                : NAsciiCrtScreenOverlay.ShaderPath,
            ModelDb.Card<ThingsDoodleCard>().PortraitPath,
            ModelDb.Power<ThingsFlowingScribblesPower>().ResolvedBigIconPath,
            ModelDb.Power<ThingsPurityPower>().ResolvedBigIconPath,
            ModelDb.Power<ThingsMaximalismPower>().ResolvedBigIconPath,
            ModelDb.Power<ThingsDisenchantedPower>().ResolvedBigIconPath,
        };

        if (isMobile)
        {
            paths.Add(NJourneyCorridorBackground.MobileSkyBackdropShaderPath);
            paths.Add(NJourneyCorridorBackground.MobileCorridorLightingShaderPath);
            paths.Add(NJourneyCorridorBackground.SteadyMobileCorridorShaderPath);
        }
        else
        {
            paths.Add(NJourneyCorridorBackground.SteadyStarrySkyBackdropShaderPath);
            paths.Add(NJourneyCorridorBackground.SteadyStarryCorridorShaderPath);
            paths.Add(NJourneyCorridorBackground.SteadyArtCorridorShaderPath);
            paths.Add(NJourneyCorridorBackground.SteadyRealismCorridorShaderPath);
            paths.Add(NJourneyCorridorBackground.WaveArtCorridorShaderPath);
            paths.Add(NJourneyCorridorBackground.FullCorridorLightingShaderPath);
            paths.Add(NJourneyCorridorBackground.FullSkyBackdropShaderPath);
            paths.Add(NJourneyCorridorBackground.RealismNoiseLutTexPath);
        }

        if (!isLowPerf)
            paths.AddRange(ImaginationCorridorStyleSpec.Ascii.GetAssetPaths());

        paths.AddRange(ModelDb.Monster<ThingsImaginationBeast>().AssetPaths);
        return paths.Distinct();
    }

    protected override IReadOnlyList<(MonsterModel, string?)> GenerateMonsters() =>
        [(ModelDb.Monster<ThingsImaginationBeast>().ToMutable(), null)];
}
