using MegaCrit.Sts2.Core.Entities.Ascension;
using MegaCrit.Sts2.Core.Helpers;

namespace STS2_Things.Monsters;

/// <summary>A sturdy silk caster: two upcoming player turns, one pair per turn.</summary>
public sealed class ThingsGreatSilkMoth : ThingsSilkMoth
{
    public override int MinInitialHp => AscensionHelper.GetValueIfAscension(AscensionLevel.ToughEnemies, 58, 52);
    public override int MaxInitialHp => AscensionHelper.GetValueIfAscension(AscensionLevel.ToughEnemies, 64, 58);
    public override float HpBarSizeReduction => 55f;
    protected override int WeaveLayers => 2;
}
