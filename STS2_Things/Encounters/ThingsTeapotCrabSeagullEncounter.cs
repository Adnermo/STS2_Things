using System.Collections.Generic;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Rooms;
using STS2_Things.Monsters;

namespace STS2_Things.Encounters;

/// <summary>
/// Standalone Act 3 Normal/Strong trio encounter on the intact Vintage Coastal Train carriage:
/// 茶壶蟹与煤烟海鸥 (Teapot Crabs &amp; Soot Gull: 茶壶寄居蟹 ×2 + 煤烟海鸥).
/// Slot order: <c>crab_front</c> (opens with <c>BREW_SHELL_MOVE</c>, shielding itself and allies) ->
/// <c>crab_rear</c> (opens with <c>CLAW_PINCH_MOVE</c>) -> <c>seagull</c> (opens with
/// <c>SNATCH_SWOOP_MOVE</c>).
/// Registered automatically via ModelDb without altering the vanilla Glory act pool.
/// </summary>
public sealed class ThingsTeapotCrabSeagullEncounter : EncounterModel
{
    public const string CrabFrontSlot = "crab_front";
    public const string CrabRearSlot = "crab_rear";
    public const string SeagullSlot = "seagull";

    public override RoomType RoomType => RoomType.Monster;

    public override bool IsWeak => false;

    public override bool HasScene => true;

    protected override bool HasCustomBackground => true;

    public override IReadOnlyList<string> Slots => [CrabFrontSlot, CrabRearSlot, SeagullSlot];

    public override IEnumerable<MonsterModel> AllPossibleMonsters =>
    [
        ModelDb.Monster<ThingsTeapotHermitCrab>(),
        ModelDb.Monster<ThingsSootSeagull>(),
    ];

    protected override IReadOnlyList<(MonsterModel, string?)> GenerateMonsters()
    {
        var crabFront = (ThingsTeapotHermitCrab)ModelDb.Monster<ThingsTeapotHermitCrab>().ToMutable();
        crabFront.StartsWithBrew = true;

        var crabRear = (ThingsTeapotHermitCrab)ModelDb.Monster<ThingsTeapotHermitCrab>().ToMutable();
        crabRear.StartsWithBrew = false;

        var seagull = (ThingsSootSeagull)ModelDb.Monster<ThingsSootSeagull>().ToMutable();

        return
        [
            (crabFront, CrabFrontSlot),
            (crabRear, CrabRearSlot),
            (seagull, SeagullSlot),
        ];
    }
}
