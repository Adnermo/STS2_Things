using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Players;
using MegaCrit.Sts2.Core.Events;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.HoverTips;
using MegaCrit.Sts2.Core.Localization;
using MegaCrit.Sts2.Core.Localization.DynamicVars;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Runs;
using MegaCrit.Sts2.Core.ValueProps;
using STS2_Things.Audio;
using STS2_Things.Core.Models;
using STS2_Things.Relics;

namespace STS2_Things.Events;

public sealed class ThingsMycelialBank : ThingsEventModel
{
    private bool _settling;

    protected override void AfterCloned()
    {
        base.AfterCloned();
        _settling = false;
    }

    protected override IEnumerable<DynamicVar> CanonicalVars =>
    [
        new HpLossVar(ThingsMycelialDeposit.ShortPrincipal), new HealVar(ThingsMycelialDeposit.ShortRepayment),
        new IntVar("Payments", ThingsMycelialDeposit.ShortPayments), new IntVar("MaxHpCost", ThingsMycelialDeposit.LongPrincipal),
        new IntVar("MaxHpReturn", ThingsMycelialDeposit.LongRepayment),
    ];

    public override bool IsAllowed(IRunState runState) =>
        runState.Players.Any(player =>
            !player.Creature.IsDead
            && player.GetRelic<ThingsMycelialDeposit>() == null
            && (player.Creature.CurrentHp > ThingsMycelialDeposit.ShortPrincipal
                || player.Creature.MaxHp > ThingsMycelialDeposit.LongPrincipal));
    private bool HasAccount => EventOwner.GetRelic<ThingsMycelialDeposit>() != null;
    private bool CanShort => !HasAccount && !EventOwner.Creature.IsDead && EventOwner.Creature.CurrentHp > ThingsMycelialDeposit.ShortPrincipal;
    private bool CanLong => !HasAccount && !EventOwner.Creature.IsDead && EventOwner.Creature.MaxHp > ThingsMycelialDeposit.LongPrincipal;

    private IEnumerable<IHoverTip> Terms(bool longTerm)
    {
        var preview = (ThingsMycelialDeposit)ModelDb.Relic<ThingsMycelialDeposit>().ToMutable();
        preview.Open(longTerm, EventOwner.RunState.CurrentActIndex);
        return preview.HoverTips;
    }

    public override IEnumerable<LocString> GameInfoOptions =>
        DepthsEventDefaults.DescribeOptions(this, "SHORT", "LONG");

    public override IEnumerable<string> GetAssetPaths(IRunState runState) =>
        base.GetAssetPaths(runState).Concat(ThingsSfx.MycelialBankAssetPaths).Distinct();

    protected override IReadOnlyList<EventOption> GenerateInitialOptions()
    {
        EventOption shortOption = CanShort
            ? new EventOption(this, DepositShort, InitialOptionKey("SHORT"), Terms(false))
                .ThatDoesDamage(ThingsMycelialDeposit.ShortPrincipal)
            : new EventOption(this, null, InitialOptionKey("SHORT_LOCKED"), Terms(false));

        EventOption longOption = CanLong
            ? new EventOption(this, DepositLong, InitialOptionKey("LONG"), Terms(true))
                .ThatDecreasesMaxHp(ThingsMycelialDeposit.LongPrincipal)
            : new EventOption(this, null, InitialOptionKey("LONG_LOCKED"), Terms(true));

        List<EventOption> options = [shortOption, longOption];
        // Zero-softlock fallback only when both deposit tiers are locked (e.g. already owns deposit or low HP/MaxHP peer).
        if (!CanShort && !CanLong)
        {
            options.Add(new EventOption(this, Leave, InitialOptionKey("LEAVE")));
        }
        return options;
    }

    private async Task DepositShort()
    {
        if (IsFinished || _settling) return;
        if (!CanShort)
        {
            if (EventOwner.Creature.IsDead) Finish("DEATH");
            else SetEventState(InitialDescription, GenerateInitialOptions());
            return;
        }
        _settling = true;
        ThingsSfx.PlayForLocal(EventOwner, ThingsSfx.MycoPulse);
        await CreatureCmd.Damage(new ThrowingPlayerChoiceContext(), EventOwner.Creature,
            ThingsMycelialDeposit.ShortPrincipal, ValueProp.Unblockable | ValueProp.Unpowered, null, null);
        if (EventOwner.Creature.IsDead)
        {
            Finish("DEATH");
            return;
        }
        await OpenAccount(false);
        Finish("SHORT");
    }

    private async Task DepositLong()
    {
        if (IsFinished || _settling) return;
        if (!CanLong)
        {
            if (EventOwner.Creature.IsDead) Finish("DEATH");
            else SetEventState(InitialDescription, GenerateInitialOptions());
            return;
        }
        _settling = true;
        ThingsSfx.PlayForLocal(EventOwner, ThingsSfx.MycoPulse);
        await LoseEventOwnerMaxHpAsync(new ThrowingPlayerChoiceContext(), ThingsMycelialDeposit.LongPrincipal);
        if (EventOwner.Creature.IsDead)
        {
            Finish("DEATH");
            return;
        }
        await OpenAccount(true);
        Finish("LONG");
    }

    private async Task OpenAccount(bool longTerm)
    {
        var receipt = (ThingsMycelialDeposit)ModelDb.Relic<ThingsMycelialDeposit>().ToMutable();
        receipt.Open(longTerm, EventOwner.RunState.CurrentActIndex);
        await RelicCmd.Obtain(receipt, EventOwner);
    }

    private Task Leave()
    {
        if (IsFinished || _settling) return Task.CompletedTask;
        _settling = true;
        Finish("LEAVE");
        return Task.CompletedTask;
    }

    private void Finish(string page) => SetEventFinished(L10NLookup($"THINGS_MYCELIAL_BANK.pages.{page}.description"));
}
