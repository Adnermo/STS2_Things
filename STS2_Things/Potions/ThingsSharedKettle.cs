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
/// Rare shared potion: This turn, whenever you play a card, ALL players gain 3 Block.
/// </summary>
public sealed class ThingsSharedKettle : ThingsPotionModel
{
    private static readonly Color SplashTint = new("e6a24c");

    public override PotionRarity Rarity => PotionRarity.Rare;

    public override PotionUsage Usage => PotionUsage.CombatOnly;

    public override TargetType TargetType => TargetType.AnyPlayer;

    public override bool IsMultiplayerOnly => true;

    protected override IEnumerable<DynamicVar> CanonicalVars =>
    [
        new PowerVar<ThingsSharedKettlePower>(3m),
    ];

    public override IEnumerable<IHoverTip> ExtraHoverTips =>
    [
        HoverTipFactory.FromPower<ThingsSharedKettlePower>(),
        HoverTipFactory.Static(StaticHoverTip.Block),
    ];

    protected override async Task OnUse(PlayerChoiceContext choiceContext, Creature? target)
    {
        AssertValidForTargetedPotion(target);
        NCombatRoom.Instance?.PlaySplashVfx(target, SplashTint);
        await PowerCmd.Apply<ThingsSharedKettlePower>(
            choiceContext,
            target,
            DynamicVars["ThingsSharedKettlePower"].BaseValue,
            Owner.Creature,
            null);
    }
}
