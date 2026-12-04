using System.Collections.Generic;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Rooms;
using STS2_Things.Monsters;

namespace STS2_Things.Encounters;

/// <summary>
/// Standalone Act 3 Normal duo encounter: 日之图腾与月之图腾 (Sun &amp; Moon Totems) for the "Journey" (征程) corridor.
/// Registered automatically via ModelDb without altering the vanilla Glory act pool.
/// </summary>
public sealed class ThingsSunMoonTotemsEncounter : EncounterModel
{
    public const string SunSlot = "sun";
    public const string MoonSlot = "moon";

    public override RoomType RoomType => RoomType.Monster;

    public override bool IsWeak => false;

    public override bool HasScene => true;

    protected override bool HasCustomBackground => true;

    public override IReadOnlyList<string> Slots => [SunSlot, MoonSlot];

    public override IEnumerable<MonsterModel> AllPossibleMonsters =>
        [ModelDb.Monster<ThingsSunTotem>(), ModelDb.Monster<ThingsMoonTotem>()];

    protected override IReadOnlyList<(MonsterModel, string?)> GenerateMonsters() =>
    [
        (ModelDb.Monster<ThingsSunTotem>().ToMutable(), SunSlot),
        (ModelDb.Monster<ThingsMoonTotem>().ToMutable(), MoonSlot),
    ];
}
