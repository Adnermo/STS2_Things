using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.Entities.Creatures;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.Helpers;
using MegaCrit.Sts2.Core.HoverTips;
using MegaCrit.Sts2.Core.Localization.DynamicVars;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Models.Cards;
using MegaCrit.Sts2.Core.Nodes.Rooms;
using MegaCrit.Sts2.Core.Nodes.Vfx;
using MegaCrit.Sts2.Core.ValueProps;

namespace STS2_Things.Cards;

/// <summary>
/// 火焰朗姆可丽饼 (Flambé Crêpe) — 1-cost Coastal-Express Dish token card.
/// Exhaust, Ethereal. Deal 12 damage to ALL enemies and add 1 Burn into your Hand.
/// </summary>
public sealed class ThingsFlambeCrepe : ThingsDiningDishCard
{
    public const int DamageAmount = 12;
    public const int BurnCount = 1;

    public ThingsFlambeCrepe()
        : base(CardType.Attack, TargetType.AllEnemies)
    {
    }

    protected override IEnumerable<string> ExtraRunAssetPaths => base.ExtraRunAssetPaths
        .Concat([ModelDb.Card<Burn>().PortraitPath])
        .Concat(NGroundFireVfx.AssetPaths);

    protected override IEnumerable<DynamicVar> CanonicalVars =>
    [
        new DamageVar(DamageAmount, ValueProp.Move),
        new CardsVar(BurnCount),
    ];

    protected override IEnumerable<IHoverTip> ExtraHoverTips =>
        [HoverTipFactory.FromCard<Burn>()];

    protected override async Task OnPlay(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        if (CombatState != null)
        {
            await DamageCmd.Attack(DynamicVars.Damage.BaseValue)
                .FromCard(this, cardPlay)
                .TargetingAllOpponents(CombatState)
                .WithHitFx("vfx/vfx_attack_blunt", "event:/sfx/characters/attack_fire")
                .BeforeDamage(() =>
                {
                    if (NCombatRoom.Instance != null)
                    {
                        foreach (Creature enemy in CombatState.HittableEnemies)
                        {
                            NCombatRoom.Instance.CombatVfxContainer.AddChildSafely(NGroundFireVfx.Create(enemy));
                        }
                    }

                    return Task.CompletedTask;
                })
                .Execute(choiceContext);
        }

        if (Owner.Creature.IsAlive)
        {
            await CardPileCmd.AddToCombatAndPreview<Burn>(
                Owner.Creature,
                PileType.Hand,
                DynamicVars.Cards.IntValue,
                Owner);
        }
    }
}
