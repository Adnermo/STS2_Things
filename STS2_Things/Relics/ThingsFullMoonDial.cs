using System.Collections.Generic;
using System.Threading.Tasks;
using MegaCrit.Sts2.Core.Combat;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Players;
using MegaCrit.Sts2.Core.Entities.Relics;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.HoverTips;
using MegaCrit.Sts2.Core.Localization.DynamicVars;
using MegaCrit.Sts2.Core.Rooms;
using MegaCrit.Sts2.Core.ValueProps;
using STS2_Things.Core.Models;

namespace STS2_Things.Relics;

/// <summary>
/// Event relic from 月相石井 (Moonphase Well) Option 1:
/// Every 3rd turn of combat (Turns 3, 6, 9, ...), gain 1 Energy, draw 2 additional cards, and gain 8 Block.
/// </summary>
public sealed class ThingsFullMoonDial : ThingsRelicModel
{
    public const int CycleTurns = 3;
    public const int EnergyGain = 1;
    public const int DrawCards = 2;
    public const int BlockGain = 8;

    private int _phaseDisplay;

    public override RelicRarity Rarity => RelicRarity.Event;
    public override bool ShowCounter => true;
    public override int DisplayAmount => _phaseDisplay;

    protected override IEnumerable<DynamicVar> CanonicalVars =>
    [
        new IntVar("Cycle", CycleTurns),
        new EnergyVar(EnergyGain),
        new CardsVar(DrawCards),
        new BlockVar(BlockGain, ValueProp.Unpowered),
    ];

    protected override IEnumerable<IHoverTip> ExtraHoverTips =>
    [
        HoverTipFactory.ForEnergy(this),
        HoverTipFactory.Static(StaticHoverTip.Block),
    ];

    private bool IsFullMoonTurn =>
        Owner.PlayerCombatState is { TurnNumber: > 0 and var turn } && (turn % CycleTurns == 0);

    protected override void AfterCloned()
    {
        base.AfterCloned();
        _phaseDisplay = 0;
    }

    private void SyncCounter(int turnNumber)
    {
        if (turnNumber <= 0)
        {
            _phaseDisplay = 0;
            Status = RelicStatus.Normal;
        }
        else
        {
            int mod = turnNumber % CycleTurns;
            _phaseDisplay = mod == 0 ? CycleTurns : mod;
            Status = mod == 0 ? RelicStatus.Active : RelicStatus.Normal;
        }
        InvokeDisplayAmountChanged();
    }

    public override Task BeforeHandDraw(Player player, PlayerChoiceContext choiceContext, ICombatState combatState)
    {
        if (player == Owner)
            SyncCounter(Owner.PlayerCombatState?.TurnNumber ?? 0);
        return Task.CompletedTask;
    }

    public override decimal ModifyHandDraw(Player player, decimal count)
    {
        if (player != Owner || !IsFullMoonTurn)
            return count;

        return count + DynamicVars.Cards.BaseValue;
    }

    public override Task AfterModifyingHandDraw()
    {
        Flash();
        return Task.CompletedTask;
    }

    public override async Task AfterPlayerTurnStart(PlayerChoiceContext choiceContext, Player player)
    {
        if (player != Owner || CombatManager.Instance.IsOverOrEnding || Owner.Creature.IsDead)
            return;

        SyncCounter(Owner.PlayerCombatState?.TurnNumber ?? 0);
        if (!IsFullMoonTurn)
            return;

        Flash();
        await PlayerCmd.GainEnergy(DynamicVars.Energy.BaseValue, Owner);
        await CreatureCmd.GainBlock(Owner.Creature, DynamicVars.Block, null);
    }

    public override Task AfterCombatEnd(CombatRoom room)
    {
        SyncCounter(0);
        return Task.CompletedTask;
    }
}
