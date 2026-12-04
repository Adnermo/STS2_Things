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
using STS2_Things.Core.Models;

namespace STS2_Things.Powers;

/// <summary>
/// 销毁证据（本回合 Buff）：本回合你丢弃的下一张非奇巧牌将消耗；回合结束移除。
/// 依赖原生 <see cref="AbstractModel.AfterCardDiscarded"/>（不响应回合结束的 <c>FlushPlayerHand</c>），
/// 并在扣减层数后再执行 <see cref="CardCmd.Exhaust"/>，防止消耗连锁弃牌导致重入双触发。
/// </summary>
public sealed class ThingsDestroyEvidencePower : ThingsPowerModel
{
    public override PowerType Type => PowerType.Buff;

    public override PowerStackType StackType => PowerStackType.Counter;

    protected override IEnumerable<IHoverTip> ExtraHoverTips =>
    [
        HoverTipFactory.FromKeyword(CardKeyword.Sly),
        HoverTipFactory.FromKeyword(CardKeyword.Exhaust)
    ];

    public override async Task AfterCardDiscarded(PlayerChoiceContext choiceContext, CardModel card)
    {
        if (!Owner.IsAlive
            || CombatManager.Instance.IsOverOrEnding
            || Amount <= 0
            || card.Owner.Creature != Owner
            || card.HasBeenRemovedFromState
            || card.Pile?.Type == PileType.Exhaust
            || card.IsSlyThisTurn)
        {
            return;
        }

        Flash();
        await PowerCmd.Decrement(this);
        await CardCmd.Exhaust(choiceContext, card);
    }

    public override async Task AfterSideTurnEnd(
        PlayerChoiceContext choiceContext,
        CombatSide side,
        IEnumerable<Creature> participants)
    {
        if (side == Owner.Side && participants.Contains(Owner) && Owner.Powers.Contains(this))
        {
            await PowerCmd.Remove(this);
        }
    }
}
