using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Models.Powers;
using STS2_Things.Cards;

namespace STS2_Things.Powers;

/// <summary>
/// 炭烤余辣 (Skewer Spice) — Temporary Strength buff granted for the current turn by
/// <see cref="ThingsCoalFiredSkewer"/> (炭烤铁签).
/// Inherits vanilla <see cref="TemporaryStrengthPower"/> for native end-of-turn revert and UX.
/// </summary>
public sealed class ThingsSkewerSpicePower : TemporaryStrengthPower
{
    public override AbstractModel OriginModel => ModelDb.Card<ThingsCoalFiredSkewer>();
}
