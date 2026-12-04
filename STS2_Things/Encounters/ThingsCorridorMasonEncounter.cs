using System.Collections.Generic;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Rooms;
using STS2_Things.Monsters;

namespace STS2_Things.Encounters;

/// <summary>
/// Standalone Act 3 Normal/Strong duo encounter: 残廊石匠与拱柱 (Corridor Mason &amp; Crumbling Pillar)
/// for the "Journey" (征程) corridor.
/// Slot order: <c>pillar</c> (front-left) acts before <c>mason</c> (rear-right) so a fractured column
/// crashes onto the player first and frees the slot for the Mason's next rebuild turn.
/// Registered automatically via ModelDb without altering the vanilla Glory act pool.
/// </summary>
public sealed class ThingsCorridorMasonEncounter : EncounterModel
{
    public const string PillarSlot = "pillar";
    public const string MasonSlot = "mason";

    public override RoomType RoomType => RoomType.Monster;

    public override bool IsWeak => false;

    public override bool HasScene => true;

    protected override bool HasCustomBackground => true;

    public override IReadOnlyList<string> Slots => [PillarSlot, MasonSlot];

    public override IEnumerable<MonsterModel> AllPossibleMonsters =>
        [ModelDb.Monster<ThingsCrumblingPillar>(), ModelDb.Monster<ThingsCorridorMason>()];

    protected override IReadOnlyList<(MonsterModel, string?)> GenerateMonsters()
    {
        var pillar = (ThingsCrumblingPillar)ModelDb.Monster<ThingsCrumblingPillar>().ToMutable();
        pillar.ConfigureInitialHp(pillar.MinInitialHp, hasMasonPartner: true);
        var mason = ModelDb.Monster<ThingsCorridorMason>().ToMutable();
        return
        [
            (pillar, PillarSlot),
            (mason, MasonSlot),
        ];
    }
}
