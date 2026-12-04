using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using MegaCrit.Sts2.Core.Combat;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Creatures;
using MegaCrit.Sts2.Core.Entities.Players;
using MegaCrit.Sts2.Core.Entities.Relics;
using MegaCrit.Sts2.Core.HoverTips;
using MegaCrit.Sts2.Core.Localization.DynamicVars;
using MegaCrit.Sts2.Core.Rooms;
using MegaCrit.Sts2.Core.Saves.Runs;
using MegaCrit.Sts2.Core.ValueProps;
using STS2_Things.Core.Models;

namespace STS2_Things.Relics;

/// <summary>
/// Event relic from 廊边提灯 (Corridor Lantern):
/// For your next 2 combats, at the start of Turn 1 gain 12 Block and draw 2 additional cards.
/// </summary>
public sealed class ThingsEverlitWick : ThingsRelicModel
{
    public const int Duration = 2;
    public const int BlockAmount = 12;
    public const int ExtraCards = 2;

    private int _remainingCombats = Duration;
    private bool _appliedThisCombat;

    public override RelicRarity Rarity => RelicRarity.Event;
    public override bool ShowCounter => true;
    public override int DisplayAmount => RemainingCombats;
    public override bool IsUsedUp => RemainingCombats <= 0;

    protected override IEnumerable<DynamicVar> CanonicalVars =>
    [
        new IntVar("Combats", Duration),
        new BlockVar(BlockAmount, ValueProp.Unpowered),
        new CardsVar(ExtraCards),
    ];

    protected override IEnumerable<IHoverTip> ExtraHoverTips =>
        [HoverTipFactory.Static(StaticHoverTip.Block)];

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
        if (player != Owner || IsUsedUp || player.PlayerCombatState?.TurnNumber != 1)
            return count;

        return count + DynamicVars.Cards.BaseValue;
    }

    public override async Task AfterSideTurnStart(
        CombatSide side,
        IReadOnlyList<Creature> participants,
        ICombatState combatState)
    {
        if (IsUsedUp || AppliedThisCombat || !participants.Contains(Owner.Creature))
            return;

        if (Owner.PlayerCombatState?.TurnNumber != 1)
            return;

        AppliedThisCombat = true;
        Flash();
        await CreatureCmd.GainBlock(Owner.Creature, DynamicVars.Block, null);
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
