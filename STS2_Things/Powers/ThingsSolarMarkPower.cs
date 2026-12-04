using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Models.Powers;
using STS2_Things.Relics;

namespace STS2_Things.Powers;

/// <summary>
/// Temporary Strength buff granted at the start of odd turns by 「烈日印记 / Solar Mark」 (<see cref="ThingsSolarMark"/>).
/// Uses native <see cref="TemporaryStrengthPower"/> so it shares vanilla temporary-Strength UX and interactions.
/// </summary>
public sealed class ThingsSolarMarkPower : TemporaryStrengthPower
{
    public override AbstractModel OriginModel => ModelDb.Relic<ThingsSolarMark>();
}
