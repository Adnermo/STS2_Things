using System.Collections.Generic;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Rooms;
using STS2_Things.Monsters;

namespace STS2_Things.Encounters;

/// <summary>
/// Standalone Act 3 Weak encounter: 彩窗残翼 ×3 (Stained-Glass Sparrows) for the "Journey" (征程) corridor.
/// Three staggered stained-glass sparrows share <see cref="Powers.ThingsPrismRefractionPower"/>,
/// bouncing halved hits across their flock until thinned down.
/// Registered automatically via ModelDb without altering the vanilla Glory act pool.
/// </summary>
public sealed class ThingsStainedGlassSparrowsWeak : EncounterModel
{
    public override RoomType RoomType => RoomType.Monster;

    public override bool IsWeak => true;

    public override bool HasScene => true;

    protected override bool HasCustomBackground => true;

    public override IReadOnlyList<string> Slots =>
        ["sparrow_front", "sparrow_mid", "sparrow_rear"];

    public override IEnumerable<MonsterModel> AllPossibleMonsters =>
        [ModelDb.Monster<ThingsStainedGlassSparrow>()];

    protected override IReadOnlyList<(MonsterModel, string?)> GenerateMonsters()
    {
        var front = (ThingsStainedGlassSparrow)ModelDb.Monster<ThingsStainedGlassSparrow>().ToMutable();
        front.SetOpeningPhase(0);

        var mid = (ThingsStainedGlassSparrow)ModelDb.Monster<ThingsStainedGlassSparrow>().ToMutable();
        mid.SetOpeningPhase(1);

        var rear = (ThingsStainedGlassSparrow)ModelDb.Monster<ThingsStainedGlassSparrow>().ToMutable();
        rear.SetOpeningPhase(2);

        return
        [
            (front, "sparrow_front"),
            (mid, "sparrow_mid"),
            (rear, "sparrow_rear"),
        ];
    }
}
