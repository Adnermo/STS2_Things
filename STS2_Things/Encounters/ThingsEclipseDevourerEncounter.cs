using System.Collections.Generic;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Rooms;
using STS2_Things.Monsters;

namespace STS2_Things.Encounters;

/// <summary>
/// Standalone Act 3 Elite encounter: 衔日食影兽 (Eclipse Devourer) for the "Journey" (征程) corridor.
/// Registered automatically via ModelDb without altering the vanilla Glory act pool.
/// </summary>
public sealed class ThingsEclipseDevourerEncounter : EncounterModel
{
    public override RoomType RoomType => RoomType.Elite;

    public override bool IsWeak => false;

    public override bool HasScene => false;

    protected override bool HasCustomBackground => true;

    public override IEnumerable<MonsterModel> AllPossibleMonsters =>
        [ModelDb.Monster<ThingsEclipseDevourer>()];

    protected override IReadOnlyList<(MonsterModel, string?)> GenerateMonsters() =>
        [(ModelDb.Monster<ThingsEclipseDevourer>().ToMutable(), null)];
}
