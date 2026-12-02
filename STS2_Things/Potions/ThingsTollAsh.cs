using System.Collections.Generic;
using System.Linq;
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
/// Common Necrobinder class potion: Apply 12 Doom to ALL enemies.
/// </summary>
public sealed class ThingsTollAsh : ThingsPotionModel
{
    private static readonly Color SplashTint = new("7be0c3");

    public override PotionRarity Rarity => PotionRarity.Common;

    public override PotionUsage Usage => PotionUsage.CombatOnly;

    public override TargetType TargetType => TargetType.AllEnemies;

    protected override IEnumerable<DynamicVar> CanonicalVars =>
    [
        new PowerVar<DoomPower>(12m),
    ];

    public override IEnumerable<IHoverTip> ExtraHoverTips =>
    [
        HoverTipFactory.FromPower<DoomPower>(),
    ];

    protected override async Task OnUse(PlayerChoiceContext choiceContext, Creature? target)
    {
        if (Owner.Creature.CombatState is not { } combatState)
            return;

        List<Creature> enemies = combatState.HittableEnemies.ToList();
        foreach (Creature enemy in enemies)
        {
            NCombatRoom.Instance?.PlaySplashVfx(enemy, SplashTint);
        }

        if (enemies.Count > 0)
        {
            await PowerCmd.Apply<DoomPower>(
                choiceContext,
                enemies,
                DynamicVars.Doom.BaseValue,
                Owner.Creature,
                null);
        }
    }
}
