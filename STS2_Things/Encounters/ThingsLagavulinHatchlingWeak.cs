using System.Collections.Generic;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Rooms;
using STS2_Things.Monsters;

namespace STS2_Things.Encounters;

/// <summary>
/// Act 1B Underdocks (暗港) Weak encounter: 1× 乐加维林幼体 (Lagavulin Hatchling).
/// </summary>
public sealed class ThingsLagavulinHatchlingWeak : EncounterModel
{
    public override RoomType RoomType => RoomType.Monster;

    public override bool IsWeak => true;

    public override IEnumerable<MonsterModel> AllPossibleMonsters =>
        [ModelDb.Monster<ThingsLagavulinHatchling>()];

    protected override IReadOnlyList<(MonsterModel, string?)> GenerateMonsters()
    {
        return [(ModelDb.Monster<ThingsLagavulinHatchling>().ToMutable(), null)];
    }
}
