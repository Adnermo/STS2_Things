using System.Collections.Generic;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Rooms;
using STS2_Things.Monsters;

namespace STS2_Things.Encounters;

/// <summary>
/// Act 1 Overgrowth weak encounter: 2× 倒挂绒虫 (Hanging Worms) suspended from an overhead branch.
/// The left worm opens aggressively (<c>BITE_MOVE</c>) with default coloration; the right worm
/// uses the <c>moss</c> Spine skin and opens defensively (<c>CURL_MOVE</c>) for staggered pacing.
/// </summary>
public sealed class ThingsHangingWormsWeak : EncounterModel
{
    public override RoomType RoomType => RoomType.Monster;

    public override bool IsWeak => true;

    public override bool HasScene => true;

    public override IReadOnlyList<string> Slots => ["left", "right"];

    public override IEnumerable<MonsterModel> AllPossibleMonsters =>
        [ModelDb.Monster<ThingsHangingWorm>()];

    protected override IReadOnlyList<(MonsterModel, string?)> GenerateMonsters()
    {
        var left = (ThingsHangingWorm)ModelDb.Monster<ThingsHangingWorm>().ToMutable();
        left.StartWithCurl = false;
        left.UseMossSkin = false;

        var right = (ThingsHangingWorm)ModelDb.Monster<ThingsHangingWorm>().ToMutable();
        right.StartWithCurl = true;
        right.UseMossSkin = true;

        return
        [
            (left, "left"),
            (right, "right"),
        ];
    }
}
