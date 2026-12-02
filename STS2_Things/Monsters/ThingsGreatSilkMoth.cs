using MegaCrit.Sts2.Core.Entities.Ascension;
using MegaCrit.Sts2.Core.Helpers;

namespace STS2_Things.Monsters;

/// <summary>A sturdy silk caster: two upcoming player turns, one pair per turn.</summary>
public sealed class ThingsGreatSilkMoth : ThingsSilkMoth
{
    public override int MinInitialHp => AscensionHelper.GetValueIfAscension(AscensionLevel.ToughEnemies, 60, 46);
    public override int MaxInitialHp => AscensionHelper.GetValueIfAscension(AscensionLevel.ToughEnemies, 67, 52);
    public override float HpBarSizeReduction => 55f;
    protected override int WeaveLayers => 2;
    protected override int FlutterDamage => AscensionHelper.GetValueIfAscension(AscensionLevel.DeadlyEnemies, 6, 4);
}
