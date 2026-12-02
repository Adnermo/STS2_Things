using System.Collections.Generic;
using System.Threading.Tasks;
using Godot;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.Entities.Creatures;
using MegaCrit.Sts2.Core.Entities.Potions;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.HoverTips;
using MegaCrit.Sts2.Core.Localization.DynamicVars;
using MegaCrit.Sts2.Core.Nodes.Rooms;
using STS2_Things.Core.Models;
using STS2_Things.Powers;

namespace STS2_Things.Potions;

/// <summary>
/// Uncommon shared potion: This turn, whenever the enemy takes Attack damage, it takes 4 additional damage.
/// </summary>
public sealed class ThingsQuicksilverDrop : ThingsPotionModel
{
    private static readonly Color SplashTint = new("b2c8dd");

    public override PotionRarity Rarity => PotionRarity.Uncommon;

    public override PotionUsage Usage => PotionUsage.CombatOnly;

    public override TargetType TargetType => TargetType.AnyEnemy;

    protected override IEnumerable<DynamicVar> CanonicalVars =>
    [
        new PowerVar<ThingsQuicksilverDropPower>(4m),
    ];

    public override IEnumerable<IHoverTip> ExtraHoverTips =>
    [
        HoverTipFactory.FromPower<ThingsQuicksilverDropPower>(),
    ];

    protected override async Task OnUse(PlayerChoiceContext choiceContext, Creature? target)
    {
        AssertValidForTargetedPotion(target);
        NCombatRoom.Instance?.PlaySplashVfx(target, SplashTint);
        await PowerCmd.Apply<ThingsQuicksilverDropPower>(
            choiceContext,
            target,
            DynamicVars["ThingsQuicksilverDropPower"].BaseValue,
            Owner.Creature,
            null);
    }
}
