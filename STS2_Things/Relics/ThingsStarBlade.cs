using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using MegaCrit.Sts2.Core.Combat;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.Entities.Creatures;
using MegaCrit.Sts2.Core.Entities.Relics;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.Localization.DynamicVars;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Rooms;
using MegaCrit.Sts2.Core.ValueProps;
using STS2_Things.Core.Models;

namespace STS2_Things.Relics;

public sealed class ThingsStarBlade : ThingsRelicModel
{
    public const int DamageBonus = 6;

    private bool _usedThisTurn;
    private CardPlay? _activeAttackPlay;
    private bool _boostedActivePlay;

    public override RelicRarity Rarity => RelicRarity.Event;

    protected override IEnumerable<DynamicVar> CanonicalVars =>
        [new DamageVar(DamageBonus, ValueProp.Unpowered)];

    protected override void AfterCloned()
    {
        base.AfterCloned();
        _usedThisTurn = false;
        _activeAttackPlay = null;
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
        _activeAttackPlay = null;
        _boostedActivePlay = false;
        Status = RelicStatus.Active;
        return Task.CompletedTask;
    }

    public override Task BeforeCardPlayed(CardPlay cardPlay)
    {
        if (_usedThisTurn || _activeAttackPlay != null)
            return Task.CompletedTask;

        if (cardPlay.Card.Owner != Owner || cardPlay.Card.Type != CardType.Attack)
            return Task.CompletedTask;

        _activeAttackPlay = cardPlay;
        _boostedActivePlay = false;
        return Task.CompletedTask;
    }

    public override decimal ModifyDamageAdditive(
        Creature? target,
        decimal amount,
        ValueProp props,
        Creature? dealer,
        CardModel? cardSource,
        CardPlay? cardPlay)
    {
        if (_usedThisTurn || cardSource == null || cardSource.Type != CardType.Attack)
            return 0m;

        if (!props.IsPoweredAttack())
            return 0m;

        if (cardSource.Owner != Owner || (dealer != Owner.Creature && dealer != Owner.Osty))
            return 0m;

        if (_activeAttackPlay != null && cardPlay != _activeAttackPlay)
            return 0m;

        if (cardPlay != null)
            _boostedActivePlay = true;

        return DynamicVars.Damage.BaseValue;
    }

    public override Task AfterCardPlayed(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        if (_usedThisTurn || cardPlay.Card.Owner != Owner || cardPlay.Card.Type != CardType.Attack)
            return Task.CompletedTask;

        if (_activeAttackPlay != null && cardPlay != _activeAttackPlay)
            return Task.CompletedTask;

        _usedThisTurn = true;
        _activeAttackPlay = null;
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
        _activeAttackPlay = null;
        _boostedActivePlay = false;
        Status = RelicStatus.Normal;
        return Task.CompletedTask;
    }
}
