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
using MegaCrit.Sts2.Core.Localization.DynamicVars;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Models.Cards;
using STS2_Things.Core.Models;

namespace STS2_Things.Powers;

public sealed class ThingsReusePower : ThingsPowerModel
{
    private const string UpgradeFuelKey = "UpgradeFuel";

    private sealed class Data
    {
        public int TriggersThisTurn;
    }

    public override PowerType Type => PowerType.Buff;

    public override PowerStackType StackType => PowerStackType.Counter;

    public override PowerInstanceType InstanceType => PowerInstanceType.Instanced;

    public bool UpgradesFuel => DynamicVars[UpgradeFuelKey].IntValue > 0;

    protected override IEnumerable<DynamicVar> CanonicalVars =>
    [
        new IntVar(UpgradeFuelKey, 0m)
    ];

    protected override object InitInternalData() => new Data();

    protected override IEnumerable<IHoverTip> ExtraHoverTips =>
        HoverTipFactory.FromCardWithCardHoverTips<Fuel>(UpgradesFuel)
            .Append(HoverTipFactory.Static(StaticHoverTip.Transform));

    public void SetUpgradesFuel(bool upgradesFuel)
    {
        AssertMutable();
        DynamicVars[UpgradeFuelKey].BaseValue = upgradesFuel ? 1m : 0m;
    }

    public override Task BeforeSideTurnStart(
        PlayerChoiceContext choiceContext,
        CombatSide side,
        IReadOnlyList<Creature> participants,
        ICombatState combatState)
    {
        if (side == CombatSide.Player && participants.Contains(Owner))
        {
            GetInternalData<Data>().TriggersThisTurn = 0;
        }

        return Task.CompletedTask;
    }

    public override async Task AfterCardDrawn(
        PlayerChoiceContext choiceContext,
        CardModel card,
        bool fromHandDraw)
    {
        // 触发条件：
        // 1. 拥有者存活且战斗未结束
        // 2. 抽到的牌属于这个能力的拥有者（不是队友的牌）
        // 3. 抽到的是状态牌（Status），未被移除、仍在手牌中且可变化
        if (!Owner.IsAlive
            || CombatManager.Instance.IsOverOrEnding
            || card.Owner.Creature != Owner
            || card.Type != CardType.Status
            || card.HasBeenRemovedFromState
            || card.Pile?.Type != PileType.Hand
            || !card.IsTransformable)
        {
            return;
        }

        if (Owner.Player is not { } player)
            return;

        Data data = GetInternalData<Data>();
        if (data.TriggersThisTurn >= Amount)
            return;

        data.TriggersThisTurn++;
        Flash();

        CardModel fuelCard = CombatState.CreateCard<Fuel>(player);
        if (UpgradesFuel)
        {
            CardCmd.Upgrade(fuelCard);
        }

        await CardCmd.Transform(card, fuelCard);
    }
}
