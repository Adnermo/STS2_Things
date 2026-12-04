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
using MegaCrit.Sts2.Core.ValueProps;
using STS2_Things.Core.Models;

namespace STS2_Things.Potions;

/// <summary>
/// Event potion from 海上信号楼与扳道闸 (The Sea-Signal Switchbox):
/// Gain 12 Block and reduce ALL enemies' Strength by 4 for this turn.
/// </summary>
public sealed class ThingsSignalSmokePotion : ThingsPotionModel
{
    public const int BlockAmount = 12;
    public const int StrengthLossAmount = 4;

    private static readonly Color MistTint = new("7ec9d4");

    public override PotionRarity Rarity => PotionRarity.Event;
    public override PotionUsage Usage => PotionUsage.CombatOnly;
    public override TargetType TargetType => TargetType.Self;
    public override bool CanBeGeneratedInCombat => false;

    protected override IEnumerable<DynamicVar> CanonicalVars =>
    [
        new BlockVar(BlockAmount, ValueProp.Unpowered),
        new PowerVar<StrengthPower>(StrengthLossAmount),
    ];

    public override IEnumerable<IHoverTip> ExtraHoverTips =>
    [
        HoverTipFactory.Static(StaticHoverTip.Block),
        HoverTipFactory.FromPower<StrengthPower>(),
    ];

    protected override async Task OnUse(PlayerChoiceContext choiceContext, Creature? target)
    {
        Creature playerCreature = Owner.Creature;
        NCombatRoom.Instance?.PlaySplashVfx(playerCreature, MistTint);
        await CreatureCmd.GainBlock(playerCreature, DynamicVars.Block, null);

        if (playerCreature.CombatState is not { } combatState)
            return;

        IReadOnlyList<Creature> enemies = combatState.HittableEnemies;
        foreach (Creature enemy in enemies)
            NCombatRoom.Instance?.PlaySplashVfx(enemy, MistTint);

        await PowerCmd.Apply<ShacklingPotionPower>(
            choiceContext,
            enemies,
            DynamicVars.Strength.IntValue,
            playerCreature,
            null);
    }
}
