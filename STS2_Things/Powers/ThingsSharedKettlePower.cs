using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using MegaCrit.Sts2.Core.Combat;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.Entities.Creatures;
using MegaCrit.Sts2.Core.Entities.Powers;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.HoverTips;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.ValueProps;
using STS2_Things.Core.Models;

namespace STS2_Things.Powers;

/// <summary>
/// 共鸣茶汤 (Shared Kettle) — Single-turn player buff applied by <see cref="Potions.ThingsSharedKettle"/>.
/// Whenever the bearer plays a card this turn, ALL living players gain <see cref="PowerModel.Amount"/>
/// unpowered Block; automatically clears at the end of the player turn.
/// </summary>
public sealed class ThingsSharedKettlePower : ThingsPowerModel
{
    private sealed class Data
    {
        public readonly Dictionary<CardModel, int> AmountsForPlayedCards = new();
    }

    public override PowerType Type => PowerType.Buff;

    public override PowerStackType StackType => PowerStackType.Counter;

    public override bool ShouldScaleInMultiplayer => false;

    protected override IEnumerable<IHoverTip> ExtraHoverTips =>
    [
        HoverTipFactory.Static(StaticHoverTip.Block),
    ];

    protected override object InitInternalData() => new Data();

    public override Task BeforeCardPlayed(CardPlay cardPlay)
    {
        if (CombatManager.Instance.IsOverOrEnding || GetCardPlayActor(cardPlay).Creature != Owner)
            return Task.CompletedTask;

        GetInternalData<Data>().AmountsForPlayedCards[cardPlay.Card] = Amount;
        return Task.CompletedTask;
    }

    public override async Task AfterCardPlayed(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        if (GetCardPlayActor(cardPlay).Creature != Owner ||
            !GetInternalData<Data>().AmountsForPlayedCards.Remove(cardPlay.Card, out int blockAmount) ||
            blockAmount <= 0 ||
            !Owner.IsAlive ||
            CombatManager.Instance.IsOverOrEnding ||
            Owner.CombatState is not { } combatState)
        {
            return;
        }

        List<Creature> allies = combatState
            .GetTeammatesOf(Owner)
            .Where(static creature => creature is { IsAlive: true, IsPlayer: true })
            .ToList();
        if (allies.Count == 0)
            return;

        Flash();
        foreach (Creature ally in allies)
        {
            if (ally.IsAlive && !CombatManager.Instance.IsOverOrEnding)
            {
                await CreatureCmd.GainBlock(ally, blockAmount, ValueProp.Unpowered, null, fast: true);
            }
        }
    }

    public override async Task AfterSideTurnEnd(
        PlayerChoiceContext choiceContext,
        CombatSide side,
        IEnumerable<Creature> participants)
    {
        if (side == CombatSide.Player && participants.Contains(Owner) && Owner.Powers.Contains(this))
        {
            Flash();
            await PowerCmd.Remove(this);
        }
    }
}
