using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using MegaCrit.Sts2.Core.Combat;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Players;
using MegaCrit.Sts2.Core.Entities.Relics;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.HoverTips;
using MegaCrit.Sts2.Core.Localization.DynamicVars;
using MegaCrit.Sts2.Core.Models.Powers;
using MegaCrit.Sts2.Core.Rooms;
using MegaCrit.Sts2.Core.Saves.Runs;
using STS2_Things.Core.Models;

namespace STS2_Things.Relics;

/// <summary>
/// Event relic from 深夜餐车厨房 (After-Hours Galley):
/// For the next 1 combat, draw 1 fewer card (minimum 1) and gain 1 Weak on Turn 1.
/// </summary>
public sealed class ThingsStuffedStomach : ThingsRelicModel
{
    public const int Duration = 1;
    public const int DrawPenalty = 1;
    public const int WeakStacks = 1;

    private int _remainingCombats = Duration;
    private bool _appliedThisCombat;

    public override RelicRarity Rarity => RelicRarity.Event;
    public override bool ShowCounter => true;
    public override int DisplayAmount => RemainingCombats;
    public override bool IsUsedUp => RemainingCombats <= 0;

    protected override IEnumerable<DynamicVar> CanonicalVars =>
    [
        new IntVar("Combats", Duration),
        new CardsVar(DrawPenalty),
        new PowerVar<WeakPower>(WeakStacks),
    ];

    protected override IEnumerable<IHoverTip> ExtraHoverTips =>
        [HoverTipFactory.FromPower<WeakPower>()];

    [SavedProperty]
    public int RemainingCombats
    {
        get => _remainingCombats;
        private set
        {
            AssertMutable();
            _remainingCombats = Math.Max(0, value);
            Refresh();
        }
    }

    [SavedProperty]
    public bool AppliedThisCombat
    {
        get => _appliedThisCombat;
        private set
        {
            AssertMutable();
            _appliedThisCombat = value;
            Refresh();
        }
    }

    private void Refresh()
    {
        DynamicVars["Combats"].BaseValue = RemainingCombats;
        Status = IsUsedUp
            ? RelicStatus.Disabled
            : AppliedThisCombat ? RelicStatus.Active : RelicStatus.Normal;
        InvokeDisplayAmountChanged();
    }

    internal void Extend() => RemainingCombats += Duration;

    public override decimal ModifyHandDraw(Player player, decimal count)
    {
        if (player != Owner || IsUsedUp || Owner.PlayerCombatState?.TurnNumber != 1)
            return count;

        return Math.Max(1m, count - DynamicVars.Cards.BaseValue);
    }

    public override async Task AfterPlayerTurnStart(PlayerChoiceContext choiceContext, Player player)
    {
        if (player != Owner
            || IsUsedUp
            || AppliedThisCombat
            || CombatManager.Instance.IsOverOrEnding
            || player.Creature.IsDead
            || player.PlayerCombatState?.TurnNumber != 1)
        {
            return;
        }

        AppliedThisCombat = true;
        Flash();
        await PowerCmd.Apply<WeakPower>(
            choiceContext,
            Owner.Creature,
            DynamicVars.Weak.BaseValue,
            Owner.Creature,
            null);
    }

    public override Task AfterCombatEnd(CombatRoom room)
    {
        if (AppliedThisCombat)
        {
            RemainingCombats--;
            AppliedThisCombat = false;
        }

        return Task.CompletedTask;
    }
}
