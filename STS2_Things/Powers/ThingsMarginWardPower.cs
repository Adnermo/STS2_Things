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
/// 装订留白 (Margin Ward) — Power stamp buff for 「手订残卷」 (<see cref="Cards.ThingsBoundFolio"/>).
/// Once per turn, the first non-Basic card you play grants <see cref="PowerModel.Amount"/> unpowered Block.
/// </summary>
public sealed class ThingsMarginWardPower : ThingsPowerModel
{
    public const int DefaultBlockAmount = 6;

    private bool _triggeredThisTurn;
    private Dictionary<CardModel, int> _pendingBlockByCard = new();

    public override PowerType Type => PowerType.Buff;
    public override PowerStackType StackType => PowerStackType.Counter;
    public override bool ShouldScaleInMultiplayer => false;

    protected override IEnumerable<IHoverTip> ExtraHoverTips =>
        [HoverTipFactory.Static(StaticHoverTip.Block)];

    protected override string SmartDescriptionLocKey =>
        IsMutable && _triggeredThisTurn
            ? "THINGS_MARGIN_WARD_POWER.triggeredDescription"
            : base.SmartDescriptionLocKey;

    protected override void AfterCloned()
    {
        base.AfterCloned();
        _triggeredThisTurn = false;
        _pendingBlockByCard.Clear();
    }

    protected override void DeepCloneFields()
    {
        base.DeepCloneFields();
        _pendingBlockByCard = new();
    }

    public override Task BeforeCardPlayed(CardPlay cardPlay)
    {
        if (CombatManager.Instance.IsOverOrEnding ||
            GetCardPlayActor(cardPlay).Creature != Owner ||
            _triggeredThisTurn ||
            Amount <= 0 ||
            cardPlay.Card.Rarity == CardRarity.Basic)
        {
            return Task.CompletedTask;
        }

        _triggeredThisTurn = true;
        _pendingBlockByCard[cardPlay.Card] = Amount;
        return Task.CompletedTask;
    }

    public override async Task AfterCardPlayed(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        if (GetCardPlayActor(cardPlay).Creature != Owner ||
            !_pendingBlockByCard.Remove(cardPlay.Card, out int blockAmount) ||
            blockAmount <= 0 ||
            !Owner.IsAlive ||
            CombatManager.Instance.IsOverOrEnding)
        {
            return;
        }

        Flash();
        InvokeDisplayAmountChanged();
        await CreatureCmd.GainBlock(Owner, blockAmount, ValueProp.Unpowered, null, fast: true);
    }

    public override Task AfterSideTurnStart(
        CombatSide side,
        IReadOnlyList<Creature> participants,
        ICombatState combatState)
    {
        if (side == CombatSide.Player && participants.Contains(Owner))
        {
            _triggeredThisTurn = false;
            _pendingBlockByCard.Clear();
            InvokeDisplayAmountChanged();
        }
        return Task.CompletedTask;
    }
}
