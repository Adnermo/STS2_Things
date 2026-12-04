using System.Collections.Generic;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Rooms;
using STS2_Things.Monsters;

namespace STS2_Things.Encounters;

/// <summary>
/// Standalone Act 3 Train-exclusive Elite encounter on the intact Vintage Coastal Train carriage:
/// 司闸鬼 (Brake Fiend).
/// Routed exclusively onto Journey Railway Elite stations via <c>ThingsJourney.AllTrainEliteEncounters</c>
/// and <c>JourneyEncounterRouter</c>, without altering vanilla Glory pools or Corridor Elite rooms.
/// </summary>
public sealed class ThingsBrakeFiendEncounter : EncounterModel
{
    public const string BrakeFiendSlot = "brake_fiend";

    public override RoomType RoomType => RoomType.Elite;

    public override bool IsWeak => false;

    public override bool HasScene => true;

    protected override bool HasCustomBackground => true;

    public override IReadOnlyList<string> Slots => [BrakeFiendSlot];

    public override IEnumerable<MonsterModel> AllPossibleMonsters =>
    [
        ModelDb.Monster<ThingsBrakeFiend>(),
    ];

    protected override IReadOnlyList<(MonsterModel, string?)> GenerateMonsters()
    {
        var fiend = ModelDb.Monster<ThingsBrakeFiend>().ToMutable();
        return [(fiend, BrakeFiendSlot)];
    }
}
