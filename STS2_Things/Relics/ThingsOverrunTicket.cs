using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using MegaCrit.Sts2.Core.Combat;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Creatures;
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
/// Event relic from 海上信号楼与扳道闸 (The Sea-Signal Switchbox):
/// For your next 2 combats, all enemies start combat with +2 Strength,
/// and winning those combats awards +65 bonus Gold.
/// </summary>
public sealed class ThingsOverrunTicket : ThingsRelicModel
{
    public const int Duration = 2;
    public const int EnemyStrengthAmount = 2;
    public const int BonusGoldAmount = 65;

    private int _remainingCombats = Duration;
    private bool _appliedThisCombat;

    public override RelicRarity Rarity => RelicRarity.Event;
    public override bool ShowCounter => true;
    public override int DisplayAmount => RemainingCombats;
    public override bool IsUsedUp => RemainingCombats <= 0;

    protected override IEnumerable<DynamicVar> CanonicalVars =>
    [
        new IntVar("Combats", Duration),
        new PowerVar<StrengthPower>(EnemyStrengthAmount),
        new GoldVar(BonusGoldAmount),
    ];

    protected override IEnumerable<IHoverTip> ExtraHoverTips =>
        [HoverTipFactory.FromPower<StrengthPower>()];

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

    public override Task AfterRoomEntered(AbstractRoom room)
    {
        if (room is CombatRoom && AppliedThisCombat)
            AppliedThisCombat = false;

        return Task.CompletedTask;
    }

    public override async Task BeforeCombatStart()
    {
        if (IsUsedUp || AppliedThisCombat || Owner.Creature.IsDead)
            return;

        if (Owner.Creature.CombatState is not { } combatState)
            return;

        List<Creature> enemies = combatState.Enemies
            .Where(static enemy => enemy.IsAlive)
            .ToList();
        if (enemies.Count == 0)
            return;

        AppliedThisCombat = true;
        Flash();
        await PowerCmd.Apply<StrengthPower>(
            new ThrowingPlayerChoiceContext(),
            enemies,
            DynamicVars.Strength.BaseValue,
            null,
            null);
    }

    public override async Task AfterCombatVictory(CombatRoom room)
    {
        if (!AppliedThisCombat || IsUsedUp)
            return;

        AppliedThisCombat = false;
        RemainingCombats--;
        Flash();
        await PlayerCmd.GainGold(DynamicVars.Gold.IntValue, Owner);
    }
}
