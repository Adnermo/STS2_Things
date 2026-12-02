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
/// Regent rare potion: Forge 6, and Sovereign Blades gain Replay 1 for the rest of combat via SwordSagePower.
/// </summary>
public sealed class ThingsSovereignPolish : ThingsPotionModel
{
    private static readonly Color SplashTint = new("f2b330");

    public override PotionRarity Rarity => PotionRarity.Rare;

    public override PotionUsage Usage => PotionUsage.CombatOnly;

    public override TargetType TargetType => TargetType.AnyPlayer;

    protected override IEnumerable<DynamicVar> CanonicalVars =>
    [
        new ForgeVar(6),
        new PowerVar<SwordSagePower>(1m),
    ];

    public override IEnumerable<IHoverTip> ExtraHoverTips =>
    [
        ..HoverTipFactory.FromForge(),
        HoverTipFactory.Static(StaticHoverTip.ReplayStatic),
    ];

    protected override async Task OnUse(PlayerChoiceContext choiceContext, Creature? target)
    {
        AssertValidForTargetedPotion(target);
        if (target.Player is not { } targetPlayer)
            return;

        NCombatRoom.Instance?.PlaySplashVfx(target, SplashTint);
        await ForgeCmd.Forge(DynamicVars.Forge.IntValue, targetPlayer, this);
        await PowerCmd.Apply<SwordSagePower>(
            choiceContext,
            target,
            DynamicVars["SwordSagePower"].BaseValue,
            Owner.Creature,
            null);
    }
}
