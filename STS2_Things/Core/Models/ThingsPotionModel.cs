using MegaCrit.Sts2.Core.Models;

namespace STS2_Things.Core.Models;

/// <summary>
/// Shared v2.0 base class for all <c>STS2_Things</c> potions.
/// </summary>
public abstract class ThingsPotionModel : PotionModel
{
    /// <summary>
    /// Whether this potion should only be generated in multiplayer runs (<c>Players.Count &gt; 1</c>),
    /// matching vanilla's <c>CardMultiplayerConstraint.MultiplayerOnly</c> convention for team-wide
    /// effects while keeping the potion unlocked and visible in the Potion Lab.
    /// </summary>
    public virtual bool IsMultiplayerOnly => false;
}
