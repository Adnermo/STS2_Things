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
using MegaCrit.Sts2.Core.Models.Powers;
using MegaCrit.Sts2.Core.Nodes.Rooms;
using STS2_Things.Core.Models;

namespace STS2_Things.Potions;

/// <summary>
/// Necrobinder rare potion: Apply 15 Doom, then immediately execute if Doom is at least the enemy's HP.
/// </summary>
public sealed class ThingsKnellOil : ThingsPotionModel
{
    private static readonly Color SplashTint = new("8f4ef2");

    public override PotionRarity Rarity => PotionRarity.Rare;

    public override PotionUsage Usage => PotionUsage.CombatOnly;

    public override TargetType TargetType => TargetType.AnyEnemy;

    protected override IEnumerable<DynamicVar> CanonicalVars =>
    [
        new PowerVar<DoomPower>(15m),
    ];

    public override IEnumerable<IHoverTip> ExtraHoverTips =>
    [
        HoverTipFactory.FromPower<DoomPower>(),
    ];

    protected override async Task OnUse(PlayerChoiceContext choiceContext, Creature? target)
    {
        AssertValidForTargetedPotion(target);
        NCombatRoom.Instance?.PlaySplashVfx(target, SplashTint);
        await PowerCmd.Apply<DoomPower>(choiceContext, target, DynamicVars.Doom.BaseValue, Owner.Creature, null);
        if (target.IsAlive && target.CombatState is not null)
        {
            IReadOnlyList<Creature> doomed = DoomPower.GetDoomedCreatures([target]);
            if (doomed.Count > 0)
            {
                await DoomPower.DoomKill(doomed);
            }
        }
    }
}
