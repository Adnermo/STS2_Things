using MegaCrit.Sts2.Core.Entities.Powers;
using STS2_Things.Core.Models;

namespace STS2_Things.Powers;

/// <summary>
/// 暗潮狂涌 (Abyssal Surge) — 渊墨巨蛸已隐藏的历史阶段标识状态（保留类型以兼容旧存档）。
/// 二阶段强化（喷墨/浪涌增伤、潮汐裂波双倍弱脆与召腕上限提升至 2 条小触腕）已直接由 Phase 2 逻辑与意图体现。
/// </summary>
public sealed class ThingsAbyssalSurgePower : ThingsPowerModel
{
    public override PowerType Type => PowerType.Buff;
    public override PowerStackType StackType => PowerStackType.Single;
    protected override bool IsVisibleInternal => false;
}
