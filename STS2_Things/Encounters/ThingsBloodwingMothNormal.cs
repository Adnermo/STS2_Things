using System.Collections.Generic;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Rooms;
using STS2_Things.Monsters;

namespace STS2_Things.Encounters;

/// <summary>
/// Act 1 Overgrowth regular encounter: 1× 血翼悬蛾 (Bloodwing Moth) suspended upside-down
/// from an overhead canopy branch.
/// </summary>
public sealed class ThingsBloodwingMothNormal : EncounterModel
{
    public override RoomType RoomType => RoomType.Monster;

    public override bool IsWeak => false;

    public override bool HasScene => true;

    public override IReadOnlyList<string> Slots => ["center"];

    public override IEnumerable<MonsterModel> AllPossibleMonsters =>
        [ModelDb.Monster<ThingsBloodwingMoth>()];

    protected override IReadOnlyList<(MonsterModel, string?)> GenerateMonsters()
    {
        return [(ModelDb.Monster<ThingsBloodwingMoth>().ToMutable(), "center")];
    }
}
