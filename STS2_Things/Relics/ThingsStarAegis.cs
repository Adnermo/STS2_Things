using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using MegaCrit.Sts2.Core.Combat;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.Entities.Creatures;
using MegaCrit.Sts2.Core.Entities.Relics;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.HoverTips;
using MegaCrit.Sts2.Core.Localization.DynamicVars;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Rooms;
using MegaCrit.Sts2.Core.ValueProps;
using STS2_Things.Core.Models;

namespace STS2_Things.Relics;

public sealed class ThingsStarAegis : ThingsRelicModel
{
    public const int BlockBonus = 6;

    private bool _usedThisTurn;
    private CardPlay? _affectedCardPlay;

    public override RelicRarity Rarity => RelicRarity.Event;

    protected override IEnumerable<DynamicVar> CanonicalVars =>
        [new BlockVar(BlockBonus, ValueProp.Unpowered)];

    protected override IEnumerable<IHoverTip> ExtraHoverTips =>
        [HoverTipFactory.Static(StaticHoverTip.Block)];

    protected override void AfterCloned()
    {
        base.AfterCloned();
        _usedThisTurn = false;
        _affectedCardPlay = null;
    }

    public override Task BeforeSideTurnStart(
        PlayerChoiceContext choiceContext,
        CombatSide side,
        IReadOnlyList<Creature> participants,
        ICombatState combatState)
    {
        if (side != CombatSide.Player || !participants.Contains(Owner.Creature))
            return Task.CompletedTask;

        _usedThisTurn = false;
        _affectedCardPlay = null;
        Status = RelicStatus.Active;
        return Task.CompletedTask;
    }

    public override decimal ModifyBlockAdditive(
        Creature target,
        decimal block,
        ValueProp props,
        CardModel? cardSource,
        CardPlay? cardPlay)
    {
        if (_usedThisTurn || target != Owner?.Creature || cardSource == null || cardSource.Type != CardType.Skill)
            return 0m;

        if (cardSource.Owner != Owner || !props.IsPoweredCardOrMonsterMoveBlock())
            return 0m;

        if (_affectedCardPlay != null && cardPlay != _affectedCardPlay)
            return 0m;

        return DynamicVars.Block.BaseValue;
    }

    public override Task AfterModifyingBlockAmount(decimal modifiedAmount, CardModel? cardSource, CardPlay? cardPlay)
    {
        if (_usedThisTurn || modifiedAmount <= 0m || cardPlay == null)
            return Task.CompletedTask;

        if (_affectedCardPlay != null && _affectedCardPlay != cardPlay)
            return Task.CompletedTask;

        _affectedCardPlay = cardPlay;
        return Task.CompletedTask;
    }

    public override Task AfterCardPlayed(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        if (_affectedCardPlay == null || cardPlay != _affectedCardPlay)
            return Task.CompletedTask;

        _usedThisTurn = true;
        _affectedCardPlay = null;
        Status = RelicStatus.Normal;
        Flash();
        return Task.CompletedTask;
    }

    public override Task AfterCombatEnd(CombatRoom room)
    {
        _usedThisTurn = false;
        _affectedCardPlay = null;
        Status = RelicStatus.Normal;
        return Task.CompletedTask;
    }
}
