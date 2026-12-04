using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using MegaCrit.Sts2.Core.Combat;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.Entities.Creatures;
using MegaCrit.Sts2.Core.Entities.Relics;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.HoverTips;
using MegaCrit.Sts2.Core.Localization.DynamicVars;
using MegaCrit.Sts2.Core.Models.Powers;
using MegaCrit.Sts2.Core.ValueProps;
using STS2_Things.Core.Models;

namespace STS2_Things.Relics;

/// <summary>
/// Event relic from 无主货箱 (Unclaimed Freight):
/// At the start of each combat, gain 1 Vulnerable. Whenever you play a 0-cost card, gain 3 Block.
/// </summary>
public sealed class ThingsWhistleBrass : ThingsRelicModel
{
    public const int ZeroCostBlock = 3;
    public const int StartVulnerableStacks = 1;

    public override RelicRarity Rarity => RelicRarity.Event;

    protected override IEnumerable<DynamicVar> CanonicalVars =>
    [
        new BlockVar(ZeroCostBlock, ValueProp.Unpowered),
        new PowerVar<VulnerablePower>(StartVulnerableStacks),
    ];

    protected override IEnumerable<IHoverTip> ExtraHoverTips =>
    [
        HoverTipFactory.Static(StaticHoverTip.Block),
        HoverTipFactory.FromPower<VulnerablePower>(),
    ];

    public override async Task AfterSideTurnStart(
        CombatSide side,
        IReadOnlyList<Creature> participants,
        ICombatState combatState)
    {
        if (side != CombatSide.Player
            || !participants.Contains(Owner.Creature)
            || Owner.PlayerCombatState?.TurnNumber != 1
            || CombatManager.Instance.IsOverOrEnding
            || !Owner.Creature.IsAlive)
        {
            return;
        }

        Flash();
        await PowerCmd.Apply<VulnerablePower>(
            new ThrowingPlayerChoiceContext(),
            Owner.Creature,
            DynamicVars.Vulnerable.BaseValue,
            Owner.Creature,
            null);
    }

    public override async Task AfterCardPlayed(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        if (CombatManager.Instance.IsOverOrEnding
            || !Owner.Creature.IsAlive
            || cardPlay.Card.Owner != Owner
            || cardPlay.Card.EnergyCost.CostsX
            || cardPlay.Resources.EnergyValue != 0)
        {
            return;
        }

        Flash();
        await CreatureCmd.GainBlock(Owner.Creature, DynamicVars.Block, null);
    }
}
