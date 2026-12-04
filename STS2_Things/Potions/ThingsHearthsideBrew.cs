using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Godot;
using MegaCrit.Sts2.Core.Combat;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.Entities.Creatures;
using MegaCrit.Sts2.Core.Entities.Potions;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.HoverTips;
using MegaCrit.Sts2.Core.Localization.DynamicVars;
using MegaCrit.Sts2.Core.Nodes.Rooms;
using MegaCrit.Sts2.Core.ValueProps;
using STS2_Things.Core.Models;
using STS2_Things.Platform;

namespace STS2_Things.Potions;

/// <summary>
/// Uncommon All-Allies shared potion: ALL living players gain 10 Block and draw 1 card.
/// </summary>
public sealed class ThingsHearthsideBrew : ThingsPotionModel
{
    private static readonly Color SplashTint = new("f5aa42");

    public override PotionRarity Rarity => PotionRarity.Uncommon;

    public override PotionUsage Usage => PotionUsage.CombatOnly;

    public override TargetType TargetType => TargetType.AllAllies;

    public override bool IsMultiplayerOnly => true;

    protected override IEnumerable<DynamicVar> CanonicalVars =>
    [
        new BlockVar(10m, ValueProp.Unpowered),
        new CardsVar(1),
    ];

    public override IEnumerable<IHoverTip> ExtraHoverTips =>
    [
        HoverTipFactory.Static(StaticHoverTip.Block),
    ];

    protected override async Task OnUse(PlayerChoiceContext choiceContext, Creature? target)
    {
        if (Owner.Creature.CombatState is not { } combatState)
            return;

        List<Creature> allies = combatState
            .GetTeammatesOf(Owner.Creature)
            .Where(creature => creature is { IsAlive: true, IsPlayer: true })
            .ToList();

        foreach (Creature ally in allies)
        {
            NCombatRoom.Instance?.PlaySplashVfx(ally, SplashTint);
            await CreatureCmd.GainBlock(ally, DynamicVars.Block, null);
        }

        foreach (Creature ally in allies)
        {
            if (ally.IsAlive && ally.Player is { } allyPlayer)
            {
                await Sts2VersionSeam.DrawWithoutBlockingOnOtherPlayers(
                    choiceContext,
                    DynamicVars.Cards.BaseValue,
                    allyPlayer,
                    this);
            }
        }
    }
}
