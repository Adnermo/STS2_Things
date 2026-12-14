using System.Collections.Generic;
using Godot;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Rooms;
using STS2_Things.Monsters;
using STS2_Things.Powers;

namespace STS2_Things.Encounters;

/// <summary>
/// 闪光贾克斯树 — Act 1A Overgrowth（繁茂丛林）单体 Boss 遭遇。
/// 复用原版繁茂丛林战斗背景，以横踞右半屏的远古巨树与跨屏巨藤打造完整视觉焦点。
/// </summary>
public sealed class ThingsSnappingJaxtreeBossEncounter : ModBossEncounter
{
    protected override string IconName => "snapping_jaxtree";

    public override RoomType RoomType => RoomType.Boss;

    public override bool HasScene => true;

    protected override bool HasCustomBackground => false;

    public override float GetCameraScaling() => 0.88f;

    public override Vector2 GetCameraOffset() => new Vector2(-15f, -5f);

    public override IEnumerable<string> ExtraAssetPaths =>
    [
        "res://images/ui/run_history/things_snapping_jaxtree_boss_encounter.png",
        "res://images/ui/run_history/things_snapping_jaxtree_boss_encounter_outline.png",
        ModelDb.Power<ThingsRipeJaxfruitPower>().ResolvedBigIconPath,
    ];

    public override IReadOnlyList<string> Slots => ["jaxtree"];

    public override IEnumerable<MonsterModel> AllPossibleMonsters =>
    [
        ModelDb.Monster<ThingsSnappingJaxtree>(),
    ];

    protected override IReadOnlyList<(MonsterModel, string?)> GenerateMonsters()
    {
        return
        [
            (ModelDb.Monster<ThingsSnappingJaxtree>().ToMutable(), "jaxtree"),
        ];
    }
}
