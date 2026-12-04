using System.Collections.Generic;
using System.Threading.Tasks;
using Godot;
using MegaCrit.Sts2.Core.Combat;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.Entities.Creatures;
using MegaCrit.Sts2.Core.Entities.Players;
using MegaCrit.Sts2.Core.Entities.Potions;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.HoverTips;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Models.Orbs;
using MegaCrit.Sts2.Core.Nodes.Rooms;
using STS2_Things.Core.Models;

namespace STS2_Things.Potions;

/// <summary>
/// Rare Defect class potion: Channel 1 Lightning, 1 Frost, 1 Dark, and 1 Plasma Orb in sequence.
/// With the default 3 Orb slots, channeling the 4th (Plasma) naturally evokes the Lightning Orb.
/// </summary>
public sealed class ThingsTetraCorePlasma : ThingsPotionModel
{
    private static readonly Color SplashTint = new("6be8ff");

    public override PotionRarity Rarity => PotionRarity.Rare;

    public override PotionUsage Usage => PotionUsage.CombatOnly;

    public override TargetType TargetType => TargetType.AnyPlayer;

    public override IEnumerable<IHoverTip> ExtraHoverTips =>
    [
        HoverTipFactory.Static(StaticHoverTip.Channeling),
        HoverTipFactory.FromOrb<LightningOrb>(),
        HoverTipFactory.FromOrb<FrostOrb>(),
        HoverTipFactory.FromOrb<DarkOrb>(),
        HoverTipFactory.FromOrb<PlasmaOrb>(),
        HoverTipFactory.Static(StaticHoverTip.Evoke),
    ];

    protected override async Task OnUse(PlayerChoiceContext choiceContext, Creature? target)
    {
        AssertValidForTargetedPotion(target);
        if (target.Player is not { } targetPlayer)
            return;

        NCombatRoom.Instance?.PlaySplashVfx(target, SplashTint);
        await ChannelIfAlive<LightningOrb>(choiceContext, targetPlayer);
        await ChannelIfAlive<FrostOrb>(choiceContext, targetPlayer);
        await ChannelIfAlive<DarkOrb>(choiceContext, targetPlayer);
        await ChannelIfAlive<PlasmaOrb>(choiceContext, targetPlayer);
    }

    private static async Task ChannelIfAlive<TOrb>(PlayerChoiceContext choiceContext, Player player)
        where TOrb : OrbModel
    {
        if (CombatManager.Instance.IsOverOrEnding || !player.Creature.IsAlive)
            return;

        await OrbCmd.Channel<TOrb>(choiceContext, player);
    }
}
