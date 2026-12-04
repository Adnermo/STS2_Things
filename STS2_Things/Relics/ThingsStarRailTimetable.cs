using System.Collections.Generic;
using System.Threading.Tasks;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Players;
using MegaCrit.Sts2.Core.Entities.Relics;
using MegaCrit.Sts2.Core.Localization.DynamicVars;
using MegaCrit.Sts2.Core.Map;
using MegaCrit.Sts2.Core.Rooms;
using MegaCrit.Sts2.Core.Saves.Runs;
using STS2_Things.Acts;
using STS2_Things.Core.Models;
using STS2_Things.Map.Journey;

namespace STS2_Things.Relics;

/// <summary>
/// Event relic from 海上信号楼与扳道闸 (The Sea-Signal Switchbox):
/// Entering a Journey Railway station heals 6 HP and grants 25 Gold;
/// entering a Journey Corridor room grants +1 card drawn on Turn 1 of the current/next combat.
/// </summary>
public sealed class ThingsStarRailTimetable : ThingsRelicModel
{
    public const int RailHealAmount = 6;
    public const int RailGoldAmount = 25;
    public const int CorridorDrawAmount = 1;

    private int _lastTriggeredTotalFloor = -1;
    private bool _pendingTurnOneDraw;

    public override RelicRarity Rarity => RelicRarity.Event;

    protected override IEnumerable<DynamicVar> CanonicalVars =>
    [
        new HealVar(RailHealAmount),
        new GoldVar(RailGoldAmount),
        new CardsVar(CorridorDrawAmount),
    ];

    [SavedProperty]
    public int LastTriggeredTotalFloor
    {
        get => _lastTriggeredTotalFloor;
        private set
        {
            AssertMutable();
            _lastTriggeredTotalFloor = value;
        }
    }

    [SavedProperty]
    public bool PendingTurnOneDraw
    {
        get => _pendingTurnOneDraw;
        private set
        {
            AssertMutable();
            _pendingTurnOneDraw = value;
            Status = _pendingTurnOneDraw ? RelicStatus.Active : RelicStatus.Normal;
        }
    }

    public override Task AfterObtained()
    {
        if (Owner != null)
            LastTriggeredTotalFloor = Owner.RunState.TotalFloor;

        return Task.CompletedTask;
    }

    public override async Task AfterRoomEntered(AbstractRoom room)
    {
        if (Owner == null ||
            Owner.Creature.IsDead ||
            Owner.RunState.CurrentRoomCount > 1 ||
            room is EventRoom { IsPreFinished: true })
        {
            return;
        }

        if (Owner.RunState.TotalFloor <= LastTriggeredTotalFloor)
            return;

        LastTriggeredTotalFloor = Owner.RunState.TotalFloor;

        if (Owner.RunState.Act is not ThingsJourney || Owner.RunState.CurrentMapPoint is not { } point)
            return;

        if (point.PointType == MapPointType.Ancient)
            return;

        JourneyRailwayPlan? plan = JourneyRailwayPlan.Resolve(Owner.RunState, Owner.RunState.Map);
        bool isRailStation = plan != null &&
            ((plan.IsRailStation(point.coord) && point.coord.row >= plan.StartRow) ||
             point.coord == plan.RailBossCoord);

        if (isRailStation)
        {
            Flash();
            await CreatureCmd.Heal(Owner.Creature, DynamicVars.Heal.BaseValue);
            await PlayerCmd.GainGold(DynamicVars.Gold.IntValue, Owner);
        }
        else
        {
            Flash();
            PendingTurnOneDraw = true;
        }
    }

    public override decimal ModifyHandDraw(Player player, decimal count)
    {
        if (player != Owner || !PendingTurnOneDraw || player.PlayerCombatState?.TurnNumber != 1)
            return count;

        return count + DynamicVars.Cards.BaseValue;
    }

    public override Task AfterModifyingHandDraw()
    {
        PendingTurnOneDraw = false;
        Flash();
        return Task.CompletedTask;
    }
}
