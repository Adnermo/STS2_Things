using System.Collections.Generic;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Rooms;
using STS2_Things.Monsters;

namespace STS2_Things.Encounters;

/// <summary>
/// Standalone Act 3 Corridor Regular duo encounter: 越框肖像画与静物陪框 (Unframed Portrait &amp; Still-Life)
/// for the "Journey" (征程) corridor.
/// Slot order: <c>still_life</c> (front-left) acts before <c>portrait</c> (rear-right) so Gilded Glaze
/// bolsters the Portrait's defense &amp; Strength ahead of its palette-knife strike.
/// Registered automatically via ModelDb without altering the vanilla Glory act pool.
/// </summary>
public sealed class ThingsUnframedPortraitEncounter : EncounterModel
{
    public const string StillLifeSlot = "still_life";
    public const string PortraitSlot = "portrait";

    public override RoomType RoomType => RoomType.Monster;

    public override bool IsWeak => false;

    public override bool HasScene => true;

    protected override bool HasCustomBackground => true;

    public override IReadOnlyList<string> Slots => [StillLifeSlot, PortraitSlot];

    public override IEnumerable<MonsterModel> AllPossibleMonsters =>
        [ModelDb.Monster<ThingsStillLifeFrame>(), ModelDb.Monster<ThingsUnframedPortrait>()];

    protected override IReadOnlyList<(MonsterModel, string?)> GenerateMonsters()
    {
        var stillLife = ModelDb.Monster<ThingsStillLifeFrame>().ToMutable();
        var portrait = ModelDb.Monster<ThingsUnframedPortrait>().ToMutable();
        return
        [
            (stillLife, StillLifeSlot),
            (portrait, PortraitSlot),
        ];
    }
}
