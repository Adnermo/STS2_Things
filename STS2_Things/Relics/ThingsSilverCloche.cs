using System.Collections.Generic;
using System.Threading.Tasks;
using MegaCrit.Sts2.Core.Combat;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.Entities.Players;
using MegaCrit.Sts2.Core.Entities.Relics;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.HoverTips;
using MegaCrit.Sts2.Core.Localization.DynamicVars;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Rooms;
using STS2_Things.Cards;
using STS2_Things.Core.Models;

namespace STS2_Things.Relics;

/// <summary>
/// Event relic from 深夜餐车厨房 (After-Hours Galley):
/// At the start of Turn 1 of each combat, add 1 random 0-cost Coastal-Express Dish
/// (from the 8 universal dishes, excluding <see cref="ThingsConductorsBento"/>) to your Hand.
/// </summary>
public sealed class ThingsSilverCloche : ThingsRelicModel
{
    public const int DishCount = 1;

    private bool _triggeredThisCombat;

    public override RelicRarity Rarity => RelicRarity.Event;

    protected override IEnumerable<DynamicVar> CanonicalVars =>
        [new CardsVar(DishCount)];

    protected override IEnumerable<IHoverTip> ExtraHoverTips =>
    [
        HoverTipFactory.FromKeyword(CardKeyword.Exhaust),
        HoverTipFactory.FromKeyword(CardKeyword.Ethereal),
    ];

    private static IReadOnlyList<CardModel> GetDishModels() =>
    [
        ModelDb.Card<ThingsSeaSaltBisque>(),
        ModelDb.Card<ThingsExpressVintage>(),
        ModelDb.Card<ThingsCaramelCustard>(),
        ModelDb.Card<ThingsCoalFiredSkewer>(),
        ModelDb.Card<ThingsEspressoShot>(),
        ModelDb.Card<ThingsIcedCitrusFizz>(),
        ModelDb.Card<ThingsCoastalOysters>(),
        ModelDb.Card<ThingsFlambeCrepe>(),
    ];

    protected override void AfterCloned()
    {
        base.AfterCloned();
        _triggeredThisCombat = false;
    }

    public override async Task AfterPlayerTurnStart(PlayerChoiceContext choiceContext, Player player)
    {
        if (player != Owner
            || _triggeredThisCombat
            || CombatManager.Instance.IsOverOrEnding
            || !Owner.Creature.IsAlive
            || Owner.PlayerCombatState?.TurnNumber != 1)
        {
            return;
        }

        ICombatState? combatState = Owner.Creature.CombatState;
        if (combatState == null)
            return;

        CardModel? chosen = Owner.RunState.Rng.CombatCardGeneration.NextItem(GetDishModels());
        if (chosen == null)
            return;

        _triggeredThisCombat = true;
        CardModel card = combatState.CreateCard(chosen, Owner);
        card.EnergyCost.SetThisCombat(0);
        Flash();
        await CardPileCmd.AddGeneratedCardToCombat(card, PileType.Hand, Owner);
    }

    public override Task AfterCombatEnd(CombatRoom room)
    {
        _triggeredThisCombat = false;
        return Task.CompletedTask;
    }
}
