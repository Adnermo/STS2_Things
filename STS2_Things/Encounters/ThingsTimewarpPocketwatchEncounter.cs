using System.Collections.Generic;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Rooms;
using STS2_Things.Monsters;

namespace STS2_Things.Encounters;

/// <summary>
/// Standalone Act 3 Journey corridor encounter: 时间扭曲之怀表 (Timewarp Pocketwatch).
/// Registered automatically via ModelDb without altering the vanilla Glory act pool.
/// </summary>
public sealed class ThingsTimewarpPocketwatchEncounter : EncounterModel
{
    public override RoomType RoomType => RoomType.Monster;

    public override bool IsWeak => false;

    public override bool HasScene => false;

    protected override bool HasCustomBackground => true;

    public override IEnumerable<MonsterModel> AllPossibleMonsters =>
        [ModelDb.Monster<ThingsTimewarpPocketwatch>()];

    protected override IReadOnlyList<(MonsterModel, string?)> GenerateMonsters() =>
        [(ModelDb.Monster<ThingsTimewarpPocketwatch>().ToMutable(), null)];
}
