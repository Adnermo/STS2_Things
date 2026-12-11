using System.Collections.Generic;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Rooms;
using STS2_Things.Monsters;

namespace STS2_Things.Encounters;

/// <summary>
/// Standalone Act 3 Journey Railway Regular encounter on the OpenDeck coastal express carriage:
/// 信号灯守 (Signalman) — solo eerie coastal railway watchman sprinting parallel
/// outside the open wrought-iron balcony railing!
/// Registered automatically via ModelDb and wired into <see cref="Acts.ThingsJourney.AllTrainRegularEncounters"/>
/// without altering the vanilla Glory act pool.
/// </summary>
public sealed class ThingsFoghornSignalmanEncounter : EncounterModel
{
    public const string SignalmanSlot = "signalman";

    public override RoomType RoomType => RoomType.Monster;

    public override bool IsWeak => false;

    public override bool HasScene => true;

    protected override bool HasCustomBackground => true;

    public override IReadOnlyList<string> Slots => [SignalmanSlot];

    public override IEnumerable<MonsterModel> AllPossibleMonsters =>
    [
        ModelDb.Monster<ThingsFoghornSignalman>(),
    ];

    protected override IReadOnlyList<(MonsterModel, string?)> GenerateMonsters()
    {
        var signalman = ModelDb.Monster<ThingsFoghornSignalman>().ToMutable();
        return
        [
            (signalman, SignalmanSlot),
        ];
    }
}
