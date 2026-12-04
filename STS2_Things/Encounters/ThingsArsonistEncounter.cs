using System.Collections.Generic;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Rooms;
using STS2_Things.Monsters;

namespace STS2_Things.Encounters;

/// <summary>
/// Standalone Act 3 Normal Enemy encounter: 纵火者 (Arsonist) for the "Journey" (征程) arched corridor.
/// Registered in ModelDb without altering the vanilla Glory act pool.
/// </summary>
public sealed class ThingsArsonistEncounter : EncounterModel
{
    public override RoomType RoomType => RoomType.Monster;

    public override bool IsWeak => false;

    public override bool HasScene => false;

    protected override bool HasCustomBackground => true;

    public override IEnumerable<MonsterModel> AllPossibleMonsters =>
        [ModelDb.Monster<ThingsArsonist>()];

    protected override IReadOnlyList<(MonsterModel, string?)> GenerateMonsters() =>
        [(ModelDb.Monster<ThingsArsonist>().ToMutable(), null)];
}
