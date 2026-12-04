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
    private CardPlay? _activeSkillPlay;
    private bool _boostedActivePlay;

    public override RelicRarity Rarity => RelicRarity.Event;

    protected override IEnumerable<DynamicVar> CanonicalVars =>
        [new BlockVar(BlockBonus, ValueProp.Unpowered)];

    protected override IEnumerable<IHoverTip> ExtraHoverTips =>
        [HoverTipFactory.Static(StaticHoverTip.Block)];

    protected override void AfterCloned()
    {
        base.AfterCloned();
        _usedThisTurn = false;
        _activeSkillPlay = null;
        _boostedActivePlay = false;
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
        _activeSkillPlay = null;
        _boostedActivePlay = false;
        Status = RelicStatus.Active;
        return Task.CompletedTask;
    }

    public override Task BeforeCardPlayed(CardPlay cardPlay)
    {
        if (_usedThisTurn || _activeSkillPlay != null)
            return Task.CompletedTask;

        if (cardPlay.Card.Owner != Owner || cardPlay.Card.Type != CardType.Skill)
            return Task.CompletedTask;

        _activeSkillPlay = cardPlay;
        _boostedActivePlay = false;
        return Task.CompletedTask;
    }

    public override decimal ModifyBlockAdditive(
        Creature target,
        decimal block,
        ValueProp props,
        CardModel? cardSource,
        CardPlay? cardPlay)
    {
        if (_usedThisTurn || target != Owner.Creature || cardSource == null || cardSource.Type != CardType.Skill)
            return 0m;

        if (cardSource.Owner != Owner || !props.IsPoweredCardOrMonsterMoveBlock())
            return 0m;

        if (_activeSkillPlay != null && cardPlay != _activeSkillPlay)
            return 0m;

        if (cardPlay != null)
            _boostedActivePlay = true;

        return DynamicVars.Block.BaseValue;
    }

    public override Task AfterCardPlayed(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        if (_usedThisTurn || cardPlay.Card.Owner != Owner || cardPlay.Card.Type != CardType.Skill)
            return Task.CompletedTask;

        if (_activeSkillPlay != null && cardPlay != _activeSkillPlay)
            return Task.CompletedTask;

        _usedThisTurn = true;
        _activeSkillPlay = null;
        Status = RelicStatus.Normal;
        if (_boostedActivePlay)
        {
            _boostedActivePlay = false;
            Flash();
        }

        return Task.CompletedTask;
    }

    public override Task AfterCombatEnd(CombatRoom room)
    {
        _usedThisTurn = false;
        _activeSkillPlay = null;
        _boostedActivePlay = false;
        Status = RelicStatus.Normal;
        return Task.CompletedTask;
    }
}
