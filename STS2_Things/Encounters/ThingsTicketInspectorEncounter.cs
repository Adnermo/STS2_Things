using System.Collections.Generic;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Rooms;
using STS2_Things.Monsters;

namespace STS2_Things.Encounters;

/// <summary>
/// Standalone Act 3 Normal/Strong duo encounter on the intact Vintage Coastal Train carriage:
/// 列车检票员与售票员 (Ticket Inspector &amp; Seller).
/// Registered automatically via ModelDb without altering the vanilla Glory act pool.
/// </summary>
public sealed class ThingsTicketInspectorEncounter : EncounterModel
{
    public const string InspectorSlot = "inspector";
    public const string SellerSlot = "seller";

    public override RoomType RoomType => RoomType.Monster;

    public override bool IsWeak => false;

    public override bool HasScene => true;

    protected override bool HasCustomBackground => true;

    public override IReadOnlyList<string> Slots => [InspectorSlot, SellerSlot];

    public override IEnumerable<MonsterModel> AllPossibleMonsters =>
    [
        ModelDb.Monster<ThingsTicketInspector>(),
        ModelDb.Monster<ThingsTicketSeller>(),
    ];

    protected override IReadOnlyList<(MonsterModel, string?)> GenerateMonsters()
    {
        var inspector = ModelDb.Monster<ThingsTicketInspector>().ToMutable();
        var seller = ModelDb.Monster<ThingsTicketSeller>().ToMutable();
        return
        [
            (inspector, InspectorSlot),
            (seller, SellerSlot),
        ];
    }
}
