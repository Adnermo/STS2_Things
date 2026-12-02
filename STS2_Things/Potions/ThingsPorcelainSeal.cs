using System.Collections.Generic;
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
using MegaCrit.Sts2.Core.Models.Powers;
using MegaCrit.Sts2.Core.Nodes.Rooms;
using MegaCrit.Sts2.Core.ValueProps;
using STS2_Things.Core.Models;

namespace STS2_Things.Potions;

/// <summary>
/// Rare automatic shared potion: When your Block is broken by an enemy, discard this potion,
/// gain 16 Block in time to continue absorbing the same hit's remaining damage, and apply 2 Weak to the attacker.
/// </summary>
public sealed class ThingsPorcelainSeal : ThingsPotionModel
{
    private static readonly Color SplashTint = new("d8ecfa");

    public override PotionRarity Rarity => PotionRarity.Rare;

    public override PotionUsage Usage => PotionUsage.Automatic;

    public override TargetType TargetType => TargetType.Self;

    protected override IEnumerable<DynamicVar> CanonicalVars =>
    [
        new BlockVar(16m, ValueProp.Unpowered),
        new PowerVar<WeakPower>(2m),
    ];

    public override IEnumerable<IHoverTip> ExtraHoverTips =>
    [
        HoverTipFactory.Static(StaticHoverTip.Block),
        HoverTipFactory.FromPower<WeakPower>(),
    ];

    public override Task AfterBlockBroken(
        PlayerChoiceContext choiceContext,
        Creature target,
        Creature? breaker)
    {
        if (HasBeenRemovedFromState ||
            target != Owner.Creature ||
            !target.IsAlive ||
            target.Block > 0 ||
            breaker is not { IsAlive: true } ||
            breaker.Side == target.Side)
        {
            return Task.CompletedTask;
        }

        return TriggerOnBlockBrokenAsync(choiceContext, target, breaker);
    }

    internal async Task TriggerOnBlockBrokenAsync(
        PlayerChoiceContext choiceContext,
        Creature target,
        Creature? attacker)
    {
        if (HasBeenRemovedFromState || target.IsDead)
            return;

        // Intentionally uses PotionCmd.Discard to match the "discard this potion" wording
        // and trigger potion-discard hooks (such as BeltBuckle).
        await PotionCmd.Discard(this);
        NCombatRoom.Instance?.PlaySplashVfx(target, SplashTint);
        await CreatureCmd.GainBlock(target, DynamicVars.Block, null);
        if (attacker is { IsAlive: true })
        {
            bool alreadyHasWeak = attacker.HasPower<WeakPower>();
            WeakPower? applied = await PowerCmd.Apply<WeakPower>(
                choiceContext,
                attacker,
                DynamicVars.Weak.BaseValue,
                target,
                null);
            if (applied is not null &&
                !alreadyHasWeak &&
                attacker.CombatState?.CurrentSide == CombatSide.Enemy)
            {
                applied.SkipNextDurationTick = true;
            }
        }
    }
}
