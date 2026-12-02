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
using MegaCrit.Sts2.Core.Models.Cards;
using MegaCrit.Sts2.Core.Nodes.Rooms;
using STS2_Things.Core.Models;

namespace STS2_Things.Potions;

/// <summary>
/// Uncommon Regent class potion: Forge 6. Put Sovereign Blade into your Hand from anywhere. It costs 0 this turn.
/// </summary>
public sealed class ThingsStarlightQuench : ThingsPotionModel
{
    private static readonly Color SplashTint = new("5684f2");

    public override PotionRarity Rarity => PotionRarity.Uncommon;

    public override PotionUsage Usage => PotionUsage.CombatOnly;

    public override TargetType TargetType => TargetType.AnyPlayer;

    protected override IEnumerable<DynamicVar> CanonicalVars =>
    [
        new ForgeVar(6),
    ];

    public override IEnumerable<IHoverTip> ExtraHoverTips =>
    [
        .. HoverTipFactory.FromForge(),
    ];

    protected override async Task OnUse(PlayerChoiceContext choiceContext, Creature? target)
    {
        AssertValidForTargetedPotion(target);
        if (target.Player is not { } targetPlayer || targetPlayer.PlayerCombatState is not { } combatState)
            return;

        NCombatRoom.Instance?.PlaySplashVfx(target, SplashTint);

        // Move any existing Sovereign Blade(s) from Draw / Discard / Exhaust into Hand BEFORE forging
        // (matching vanilla SummonForth so an Exhausted Sovereign Blade is rescued rather than duplicated).
        List<SovereignBlade> offHandBlades = combatState.AllCards
            .OfType<SovereignBlade>()
            .Where(static card => card.Pile is null || card.Pile.Type != PileType.Hand)
            .ToList();
        if (offHandBlades.Count > 0)
        {
            await CardPileCmd.Add(offHandBlades, PileType.Hand);
        }

        // Forge 6 buffs all Sovereign Blades and spawns one into Hand if the recipient had none anywhere.
        IEnumerable<SovereignBlade> forgedBlades = await ForgeCmd.Forge(
            DynamicVars.Forge.IntValue,
            targetPlayer,
            this);

        HashSet<SovereignBlade> freeTargets = new(PileType.Hand.GetPile(targetPlayer).Cards.OfType<SovereignBlade>());
        foreach (SovereignBlade blade in offHandBlades)
            freeTargets.Add(blade);
        foreach (SovereignBlade blade in forgedBlades)
            freeTargets.Add(blade);

        foreach (SovereignBlade blade in freeTargets)
        {
            blade.SetToFreeThisTurn();
        }
    }
}
