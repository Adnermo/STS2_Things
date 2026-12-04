using System.Collections.Generic;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Rooms;
using STS2_Things.Monsters;

namespace STS2_Things.Encounters;

/// <summary>
/// Standalone Act 3 Normal/Strong duo encounter on the intact Vintage Coastal Train carriage:
/// 餐车侍者与特快餐车 (Dining Car Waiter &amp; Dining Cart).
/// Slot order: <c>cart</c> (front-left) acts before <c>waiter</c> (rear-right) so the Dining Cart
/// warms platters and shields Waiter before Waiter serves dishes or attacks.
/// Registered automatically via ModelDb without altering the vanilla Glory act pool.
/// </summary>
public sealed class ThingsDiningCarWaiterEncounter : EncounterModel
{
    public const string CartSlot = "cart";
    public const string WaiterSlot = "waiter";

    public override RoomType RoomType => RoomType.Monster;

    public override bool IsWeak => false;

    public override bool HasScene => true;

    protected override bool HasCustomBackground => true;

    public override IReadOnlyList<string> Slots => [CartSlot, WaiterSlot];

    public override IEnumerable<MonsterModel> AllPossibleMonsters =>
    [
        ModelDb.Monster<ThingsDiningCart>(),
        ModelDb.Monster<ThingsDiningCarWaiter>(),
    ];

    protected override IReadOnlyList<(MonsterModel, string?)> GenerateMonsters()
    {
        var cart = ModelDb.Monster<ThingsDiningCart>().ToMutable();
        var waiter = ModelDb.Monster<ThingsDiningCarWaiter>().ToMutable();
        return
        [
            (cart, CartSlot),
            (waiter, WaiterSlot),
        ];
    }
}
