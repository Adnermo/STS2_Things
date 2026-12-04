using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.HoverTips;
using MegaCrit.Sts2.Core.Localization.DynamicVars;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Models.Powers;
using STS2_Things.Platform;

namespace STS2_Things.Cards;

/// <summary>
/// 冰镇柠檬气泡水 (Iced Citrus Fizz) — 1-cost Coastal-Express Dish token card.
/// Exhaust, Ethereal. Gain 1 Artifact; set the cost of 1 random other card in your Hand to 3 this turn.
/// </summary>
public sealed class ThingsIcedCitrusFizz : ThingsDiningDishCard
{
    public const int ArtifactStacks = 1;
    public const int TargetCost = 3;

    protected override IEnumerable<DynamicVar> CanonicalVars =>
    [
        new PowerVar<ArtifactPower>(ArtifactStacks),
        new IntVar("TargetCost", TargetCost),
    ];

    protected override IEnumerable<IHoverTip> ExtraHoverTips =>
        [HoverTipFactory.FromPower<ArtifactPower>()];

    private static bool IsEligibleCostTarget(CardModel self, CardModel candidate) =>
        candidate != self && !candidate.EnergyCost.CostsX && candidate.EnergyCost.Canonical >= 0;

    protected override async Task OnPlay(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        if (Owner.Creature.IsAlive)
        {
            await PowerCmd.Apply<ArtifactPower>(
                choiceContext,
                Owner.Creature,
                DynamicVars["ArtifactPower"].BaseValue,
                Owner.Creature,
                this);
        }

        int newCost = DynamicVars["TargetCost"].IntValue;
        List<CardModel> candidates = PileType.Hand.GetPile(Owner).Cards
            .Where(c => IsEligibleCostTarget(this, c))
            .ToList();
        if (candidates.Count == 0)
            return;

        List<CardModel> preferred = candidates
            .Where(c => c.EnergyCost.GetWithModifiers(CostModifiers.All) != newCost)
            .ToList();
        List<CardModel> pool = preferred.Count > 0 ? preferred : candidates;

        CardModel? picked = Owner.RunState.Rng.CombatEnergyCosts.NextItem(pool);
        if (picked != null)
        {
            picked.EnergyCost.SetThisTurnOrUntilPlayed(newCost);
            Sts2VersionSeam.PlayCardCostFeedback(picked);
        }
    }
}
