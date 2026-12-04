using System.Collections.Generic;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Rooms;
using STS2_Things.Afflictions;
using STS2_Things.Cards;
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

    public override bool IsWeak => false;

    public override bool HasScene => false;

    protected override bool HasCustomBackground => true;

    public override IEnumerable<MonsterModel> AllPossibleMonsters =>
        [ModelDb.Monster<ThingsImaginationBeast>()];

    public override IEnumerable<string> ExtraAssetPaths =>
    [
        "res://images/map/imagination_beast_boss_icon.png",
        "res://images/map/imagination_beast_boss_icon_outline.png",
        "res://images/ui/run_history/things_imagination_beast_boss_encounter.png",
        "res://images/ui/run_history/things_imagination_beast_boss_encounter_outline.png",
        "res://images/rooms/imagination_beast/van_gogh_starry_panorama.png",
        "res://images/rooms/imagination_beast/van_gogh_starry_flow.png",
        "res://images/rooms/imagination_beast/van_gogh_oil_corridor.png",
        "res://images/rooms/imagination_beast/van_gogh_corridor_flow.png",
        "res://shaders/backgrounds/journey_sky_backdrop.gdshader",
        "res://shaders/backgrounds/journey_corridor_lighting.gdshader",
        "res://shaders/backgrounds/journey_tyndall_rays.gdshader",
        "res://shaders/monsters/imagination_beast_doodle.gdshader",
        "res://materials/monsters/imagination_beast_doodle.tres",
        "res://shaders/cards/scribbled_rim.gdshader",
        "res://materials/vfx/ui/card/scribbled/scribbled_rim.tres",
        "res://images/vfx/ui/card/scribbled/scribbled_card_rim.png",
        "res://images/vfx/ui/card/scribbled/scribbled_card_flow.png",
        "res://images/vfx/ui/card/scribbled/scribbled_star_a.png",
        "res://images/vfx/ui/card/scribbled/scribbled_star_b.png",
        "res://images/vfx/ui/card/scribbled/scribbled_crescent.png",
        ModelDb.Affliction<ThingsScribbled>().OverlayPath,
        NScribbledCardOverlay.EffectScenePath,
        ModelDb.Affliction<ThingsAsciiEncoded>().OverlayPath,
        NAsciiCrtScreenOverlay.ShaderPath,
        ..ImaginationCorridorStyleSpec.Ascii.GetAssetPaths(),
        ModelDb.Card<ThingsDoodleCard>().PortraitPath,
        ModelDb.Power<ThingsFlowingScribblesPower>().ResolvedBigIconPath,
        ModelDb.Power<ThingsPurityPower>().ResolvedBigIconPath,
        ModelDb.Power<ThingsMaximalismPower>().ResolvedBigIconPath,
        ..ModelDb.Monster<ThingsImaginationBeast>().AssetPaths,
    ];

    protected override IReadOnlyList<(MonsterModel, string?)> GenerateMonsters() =>
        [(ModelDb.Monster<ThingsImaginationBeast>().ToMutable(), null)];
}
