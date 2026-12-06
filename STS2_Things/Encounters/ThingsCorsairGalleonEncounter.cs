using System;
using System.Collections.Generic;
using Godot;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Rooms;
using STS2_Things.Monsters;

namespace STS2_Things.Encounters;

/// <summary>
/// Standalone Act 3「征程」Train-exclusive Elite encounter #3 set in the ruined coastal carriage:
/// 铁帆海盗船 (Ironclad Corsair).
/// Opens with the galleon floating beyond the rear mahogany sill alongside two permanently severable
/// deck zip-line anchors (<c>zipline_a</c>, <c>zipline_b</c>), plus ten primary carpet slots
/// (<c>bot_1..bot_10</c>) and deterministic overflow fanning for unlimited boarding waves.
/// </summary>
public sealed class ThingsCorsairGalleonEncounter : EncounterModel
{
    public const string ShipSlot = "ship";
    public const string ZiplineASlot = "zipline_a";
    public const string ZiplineBSlot = "zipline_b";

    public static readonly IReadOnlyList<string> BotSlots =
    [
        "bot_1",
        "bot_2",
        "bot_3",
        "bot_4",
        "bot_5",
        "bot_6",
        "bot_7",
        "bot_8",
        "bot_9",
        "bot_10",
    ];

    public static readonly IReadOnlyDictionary<string, Vector2> SlotLandingPositions =
        new Dictionary<string, Vector2>(StringComparer.Ordinal)
        {
            [ShipSlot] = new Vector2(1235f, 488f),
            [ZiplineASlot] = new Vector2(862f, 600f),
            [ZiplineBSlot] = new Vector2(1768f, 604f),
            ["bot_1"] = new Vector2(1120f, 818f),
            ["bot_2"] = new Vector2(1490f, 828f),
            ["bot_3"] = new Vector2(935f, 862f),
            ["bot_4"] = new Vector2(1305f, 868f),
            ["bot_5"] = new Vector2(1665f, 864f),
            ["bot_6"] = new Vector2(1015f, 756f),
            ["bot_7"] = new Vector2(1210f, 754f),
            ["bot_8"] = new Vector2(1395f, 754f),
            ["bot_9"] = new Vector2(1595f, 758f),
            ["bot_10"] = new Vector2(1805f, 845f),
        };

    private static readonly float[] OverflowRowY = [748f, 804f, 862f];

    private static readonly float[][] OverflowRowX =
    [
        [915f, 1135f, 1345f, 1545f, 1745f, 1025f],
        [875f, 1055f, 1265f, 1485f, 1695f, 1805f],
        [865f, 1045f, 1215f, 1395f, 1565f, 1735f],
    ];

    private static readonly float[] OverflowWrapDx = [0f, 22f, -22f, 40f, -38f];
    private static readonly float[] OverflowWrapDy = [0f, 10f, -8f];

    public override RoomType RoomType => RoomType.Elite;

    public override bool IsWeak => false;

    public override bool HasScene => true;

    protected override bool HasCustomBackground => true;

    public override IReadOnlyList<string> Slots =>
    [
        ShipSlot,
        ZiplineASlot,
        ZiplineBSlot,
        "bot_1",
        "bot_2",
        "bot_3",
        "bot_4",
        "bot_5",
        "bot_6",
        "bot_7",
        "bot_8",
        "bot_9",
        "bot_10",
    ];

    public override IEnumerable<MonsterModel> AllPossibleMonsters =>
    [
        ModelDb.Monster<ThingsCorsairGalleon>(),
        ModelDb.Monster<ThingsCorsairZipline>(),
        ModelDb.Monster<ThingsCorsairCutlassBot>(),
        ModelDb.Monster<ThingsCorsairGunnerBot>(),
        ModelDb.Monster<ThingsCorsairPowderBot>(),
        ModelDb.Monster<ThingsCorsairBulwarkBot>(),
        ModelDb.Monster<ThingsCorsairBosunBot>(),
    ];

    protected override IReadOnlyList<(MonsterModel, string?)> GenerateMonsters()
    {
        var ship = (ThingsCorsairGalleon)ModelDb.Monster<ThingsCorsairGalleon>().ToMutable();
        var anchorA = (ThingsCorsairZipline)ModelDb.Monster<ThingsCorsairZipline>().ToMutable();
        anchorA.LaneIndex = 0;
        var anchorB = (ThingsCorsairZipline)ModelDb.Monster<ThingsCorsairZipline>().ToMutable();
        anchorB.LaneIndex = 1;
        return
        [
            (ship, ShipSlot),
            (anchorA, ZiplineASlot),
            (anchorB, ZiplineBSlot),
        ];
    }

    /// <summary>
    /// Deterministically computes an encounter-space (<c>1920x1080</c>) burgundy-carpet landing position
    /// once all ten primary <see cref="BotSlots"/> are occupied. Fans across three staggered rows
        /// strictly inside <c>x = [855, 1815]</c> and <c>y = [692, 874]</c> (well above the <c>y = 912</c>
    /// hand-card safe zone) with zero RNG consumption.
    /// </summary>
    public static Vector2 ComputeOverflowPosition(int overflowIndex)
    {
        int idx = Math.Max(0, overflowIndex);
        int row = idx % OverflowRowY.Length;
        float[] cols = OverflowRowX[row];
        int col = (idx / OverflowRowY.Length) % cols.Length;
        int wrap = idx / (OverflowRowY.Length * cols.Length);

        float dx = OverflowWrapDx[wrap % OverflowWrapDx.Length] + (wrap > 0 && row == 1 ? 8f : 0f);
        float dy = OverflowWrapDy[wrap % OverflowWrapDy.Length];

        float x = Mathf.Clamp(cols[col] + dx, 855f, 1815f);
        float y = Mathf.Clamp(OverflowRowY[row] + dy, 692f, 874f);
        return new Vector2(x, y);
    }
}
