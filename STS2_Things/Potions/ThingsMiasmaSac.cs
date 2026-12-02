using System.Collections.Generic;
using System.Threading.Tasks;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.Entities.Creatures;
using MegaCrit.Sts2.Core.Entities.Potions;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.Helpers;
using MegaCrit.Sts2.Core.HoverTips;
using MegaCrit.Sts2.Core.Localization.DynamicVars;
using MegaCrit.Sts2.Core.Models.Powers;
using MegaCrit.Sts2.Core.Nodes.Rooms;
using MegaCrit.Sts2.Core.Nodes.Vfx;
using STS2_Things.Core.Models;

namespace STS2_Things.Potions;

/// <summary>
/// Silent common potion: Apply 4 Poison and 1 Weak to ALL enemies.
/// </summary>
public sealed class ThingsMiasmaSac : ThingsPotionModel
{
    public override PotionRarity Rarity => PotionRarity.Common;

    public override PotionUsage Usage => PotionUsage.CombatOnly;

    public override TargetType TargetType => TargetType.AllEnemies;

    protected override IEnumerable<DynamicVar> CanonicalVars =>
    [
        new PowerVar<PoisonPower>(4m),
        new PowerVar<WeakPower>(1m),
    ];

    public override IEnumerable<IHoverTip> ExtraHoverTips =>
    [
        HoverTipFactory.FromPower<PoisonPower>(),
        HoverTipFactory.FromPower<WeakPower>(),
    ];

    protected override async Task OnUse(PlayerChoiceContext choiceContext, Creature? target)
    {
        if (Owner.Creature.CombatState is not { } combatState)
            return;

        IReadOnlyList<Creature> targets = combatState.HittableEnemies;
        foreach (Creature enemy in targets)
        {
            NCombatRoom.Instance?.CombatVfxContainer.AddChildSafely(
                NSmokePuffVfx.Create(enemy, NSmokePuffVfx.SmokePuffColor.Green));
        }

        await PowerCmd.Apply<PoisonPower>(choiceContext, targets, DynamicVars["PoisonPower"].BaseValue, Owner.Creature, null);
        await PowerCmd.Apply<WeakPower>(choiceContext, targets, DynamicVars["WeakPower"].BaseValue, Owner.Creature, null);
    }
}
