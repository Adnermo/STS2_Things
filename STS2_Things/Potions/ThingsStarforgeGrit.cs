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

namespace STS2_Things.Potions;

/// <summary>
/// Regent common potion: Gain 2 Stars and Forge 8.
/// </summary>
public sealed class ThingsStarforgeGrit : ThingsPotionModel
{
    private static readonly Color SplashTint = new("e0b24c");

    public override PotionRarity Rarity => PotionRarity.Common;

    public override PotionUsage Usage => PotionUsage.CombatOnly;

    public override TargetType TargetType => TargetType.AnyPlayer;

    protected override IEnumerable<DynamicVar> CanonicalVars =>
    [
        new StarsVar(2),
        new ForgeVar(8),
    ];

    public override IEnumerable<IHoverTip> ExtraHoverTips =>
    [
        .. HoverTipFactory.FromForge(),
    ];

    protected override async Task OnUse(PlayerChoiceContext choiceContext, Creature? target)
    {
        AssertValidForTargetedPotion(target);
        if (target.Player is not { } targetPlayer)
            return;

        NCombatRoom.Instance?.PlaySplashVfx(target, SplashTint);
        await PlayerCmd.GainStars(DynamicVars.Stars.BaseValue, targetPlayer);
        await ForgeCmd.Forge(DynamicVars.Forge.IntValue, targetPlayer, this);
    }
}
