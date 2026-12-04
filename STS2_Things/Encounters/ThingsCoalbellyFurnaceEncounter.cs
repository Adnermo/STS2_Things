using System.Collections.Generic;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Rooms;
using STS2_Things.Monsters;

namespace STS2_Things.Encounters;

/// <summary>
/// Standalone Act 3 Train-exclusive Elite encounter set in the ruined Parallel-Forest Train carriage:
/// 燃煤胃炉 (Coalbelly Furnace).
/// Routed exclusively onto Journey Railway Elite stations via <c>ThingsJourney.AllTrainEliteEncounters</c>
/// and <c>JourneyEncounterRouter</c>, without altering vanilla Glory pools or Corridor Elite rooms.
/// </summary>
public sealed class ThingsCoalbellyFurnaceEncounter : EncounterModel
{
    public const string FurnaceSlot = "furnace";

    public override RoomType RoomType => RoomType.Elite;

    public override bool IsWeak => false;

    public override bool HasScene => true;

    protected override bool HasCustomBackground => true;

    public override IReadOnlyList<string> Slots => [FurnaceSlot];

    public override IEnumerable<MonsterModel> AllPossibleMonsters =>
    [
        ModelDb.Monster<ThingsCoalbellyFurnace>(),
    ];

    protected override IReadOnlyList<(MonsterModel, string?)> GenerateMonsters()
    {
        var furnace = ModelDb.Monster<ThingsCoalbellyFurnace>().ToMutable();
        return [(furnace, FurnaceSlot)];
    }
}
