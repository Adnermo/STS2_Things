using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using MegaCrit.Sts2.Core.Combat;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Commands.Builders;
using MegaCrit.Sts2.Core.Entities.Creatures;
using MegaCrit.Sts2.Core.Entities.Powers;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.HoverTips;
using MegaCrit.Sts2.Core.Localization.DynamicVars;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.ValueProps;
using STS2_Things.Cards;
using STS2_Things.Core.Models;
using STS2_Things.Monsters;

namespace STS2_Things.Powers;

/// <summary>
/// 验票核查 (Fare Inspection) — Innate countdown power shared by <see cref="ThingsTicketInspector"/>
/// and <see cref="ThingsTicketSeller"/>. Tracks the 2-turn peaceful ticket-check window:
/// - If neither railway automaton is attacked during Turn 1 and Turn 2, they collect 150 Gold once
///   as fare and escape to end combat immediately.
/// - The instant any player attacks EITHER automaton during those 2 turns (even if blocked or lethal),
///   BOTH living automatons immediately switch into blazing crimson hostile enforcement mode!
/// </summary>
public sealed class ThingsFareInspectionPower : ThingsPowerModel
{
    public const string FareGoldKey = "FareGold";
    public const string ScrapCountKey = "ScrapCount";
    public const string ScrapGoldKey = "ScrapGold";

    private bool _provocationTriggered;

    public override PowerType Type => PowerType.Buff;

    public override PowerStackType StackType => PowerStackType.Counter;

    protected override IEnumerable<DynamicVar> CanonicalVars =>
    [
        new DynamicVar(FareGoldKey, ThingsTicketInspector.FareGoldCost),
        new DynamicVar(ScrapCountKey, ThingsTicketInspector.InitialScrapTickets),
        new DynamicVar(ScrapGoldKey, ThingsScrapTicket.GoldPenalty),
    ];

    protected override IEnumerable<IHoverTip> ExtraHoverTips =>
        [HoverTipFactory.FromCard<ThingsScrapTicket>()];

    protected override void AfterCloned()
    {
        base.AfterCloned();
        _provocationTriggered = false;
    }

    private static bool IsRailwayAutomaton(Creature? creature)
        => creature?.Monster is ThingsTicketInspector or ThingsTicketSeller;

    public override async Task AfterAttack(PlayerChoiceContext choiceContext, AttackCommand command)
    {
        if (_provocationTriggered || Owner == null)
            return;

        if (command.Attacker?.Side != CombatSide.Player)
            return;

        if (!command.Results.Any(hit => hit.Any(r => IsRailwayAutomaton(r.Receiver))))
            return;

        await TriggerProvocationAsync();
    }

    public override async Task AfterDamageReceived(
        PlayerChoiceContext choiceContext,
        Creature target,
        DamageResult result,
        ValueProp props,
        Creature? dealer,
        CardModel? cardSource)
    {
        if (_provocationTriggered || Owner == null)
            return;

        if (!IsRailwayAutomaton(target) || !props.IsPoweredAttack())
            return;

        if (dealer != null && dealer.Side != CombatSide.Player)
            return;

        await TriggerProvocationAsync();
    }

    private async Task TriggerProvocationAsync()
    {
        if (_provocationTriggered || Owner == null)
            return;

        if (CombatState == null || CombatManager.Instance.IsOverOrEnding)
            return;

        _provocationTriggered = true;
        if (Owner.IsAlive)
        {
            Flash();
        }

        List<Creature> enemies = CombatState.Enemies.Where(e => e.IsAlive).ToList();

        // Mark every ally's Fare Inspection power triggered first to prevent re-entrant loops.
        foreach (Creature enemy in enemies)
        {
            ThingsFareInspectionPower? allyPower = enemy.GetPower<ThingsFareInspectionPower>();
            if (allyPower != null)
            {
                allyPower._provocationTriggered = true;
            }
        }

        // Provoke ALL living railway automatons (Inspector + Seller) immediately!
        foreach (Creature enemy in enemies)
        {
            if (enemy.Monster is ThingsTicketInspector inspector)
            {
                await inspector.OnProvokedAsync();
            }
            else if (enemy.Monster is ThingsTicketSeller seller)
            {
                await seller.OnProvokedAsync();
            }
        }

        // Remove Fare Inspection countdown cleanly from every living railway automaton.
        foreach (Creature enemy in enemies)
        {
            ThingsFareInspectionPower? allyPower = enemy.GetPower<ThingsFareInspectionPower>();
            if (enemy.IsAlive && allyPower != null)
            {
                await PowerCmd.Remove(allyPower);
            }
        }
    }
}
