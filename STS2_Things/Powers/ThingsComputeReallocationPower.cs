using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Models.Powers;
using STS2_Things.Cards;

namespace STS2_Things.Powers;

/// <summary>
/// 算力重分配 (Compute Reallocation) — Temporary Focus buff granted for the current turn by
/// <see cref="ThingsComputeReallocation"/>.
/// Inherits vanilla <see cref="TemporaryFocusPower"/> for native end-of-turn revert, Artifact interaction, and UX.
/// </summary>
public sealed class ThingsComputeReallocationPower : TemporaryFocusPower
{
    public override AbstractModel OriginModel => ModelDb.Card<ThingsComputeReallocation>();
}
