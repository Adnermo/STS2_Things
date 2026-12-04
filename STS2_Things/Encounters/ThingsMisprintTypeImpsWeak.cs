using System.Collections.Generic;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Rooms;
using STS2_Things.Monsters;

namespace STS2_Things.Encounters;

/// <summary>
/// Standalone Act 3 Weak encounter: 错印活字偶 ×2 (Misprint Type-Imps) for the "Journey" (征程) corridor.
/// Two opposing lead-type gremlins fight inside the Infinitely Tall Wooden Cylindrical Library,
/// opening in opposite movable-type glyph stances (Blade Glyph in front, Shield Glyph in rear)
/// and staggered attack cycles, then flipping their glyphs at the end of every enemy turn.
/// Registered automatically via ModelDb without altering the vanilla Glory act pool.
/// </summary>
public sealed class ThingsMisprintTypeImpsWeak : EncounterModel
{
    public override RoomType RoomType => RoomType.Monster;

    public override bool IsWeak => true;

    public override bool HasScene => true;

    protected override bool HasCustomBackground => true;

    public override IReadOnlyList<string> Slots =>
        ["imp_front", "imp_rear"];

    public override IEnumerable<MonsterModel> AllPossibleMonsters =>
        [ModelDb.Monster<ThingsMisprintTypeImp>()];

    protected override IReadOnlyList<(MonsterModel, string?)> GenerateMonsters()
    {
        var front = (ThingsMisprintTypeImp)ModelDb.Monster<ThingsMisprintTypeImp>().ToMutable();
        front.ConfigureInstance(startsWithBladeStamp: true, openingPhase: 0);

        var rear = (ThingsMisprintTypeImp)ModelDb.Monster<ThingsMisprintTypeImp>().ToMutable();
        rear.ConfigureInstance(startsWithBladeStamp: false, openingPhase: 1);

        return
        [
            (front, "imp_front"),
            (rear, "imp_rear"),
        ];
    }
}
