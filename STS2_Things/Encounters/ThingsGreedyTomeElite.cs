using System.Collections.Generic;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Rooms;
using STS2_Things.Monsters;

namespace STS2_Things.Encounters;

/// <summary>
/// Act 3 "Journey" (征程) Elite encounter: 贪婪巨著 (Greedy Tome).
/// Fights inside the Infinitely Tall Wooden Cylindrical Library background.
/// </summary>
public sealed class ThingsGreedyTomeElite : EncounterModel
{
    public override RoomType RoomType => RoomType.Elite;

    public override bool HasScene => false;

    protected override bool HasCustomBackground => true;

    public override IEnumerable<MonsterModel> AllPossibleMonsters =>
        [ModelDb.Monster<ThingsGreedyTome>()];

    protected override IReadOnlyList<(MonsterModel, string?)> GenerateMonsters() =>
        [(ModelDb.Monster<ThingsGreedyTome>().ToMutable(), null)];
}
