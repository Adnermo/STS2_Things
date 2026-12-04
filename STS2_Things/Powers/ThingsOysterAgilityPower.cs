using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Models.Powers;
using STS2_Things.Cards;

namespace STS2_Things.Powers;

/// <summary>
/// 沿海鲜脆 (Oyster Agility) — Temporary Dexterity buff granted for the current turn by
/// <see cref="ThingsCoastalOysters"/> (冰镇沿海生蚝).
/// Inherits vanilla <see cref="TemporaryDexterityPower"/> for native end-of-turn revert and UX.
/// </summary>
public sealed class ThingsOysterAgilityPower : TemporaryDexterityPower
{
    public override AbstractModel OriginModel => ModelDb.Card<ThingsCoastalOysters>();
}
