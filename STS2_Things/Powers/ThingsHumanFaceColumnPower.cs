using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using MegaCrit.Sts2.Core.Combat;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.Entities.Creatures;
using MegaCrit.Sts2.Core.Entities.Powers;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.HoverTips;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Models.Powers;
using MegaCrit.Sts2.Core.ValueProps;
using STS2_Things.Compatibility;
using STS2_Things.Core.Models;
using STS2_Things.Monsters;

namespace STS2_Things.Powers;

/// <summary>
/// One native counter displays shared column layers and height-dependent protection.
/// All damage negated by the top (50%) and middle (25%) layers is redirected to the bottom layer.
/// </summary>
public sealed class ThingsHumanFaceColumnPower : ThingsPowerModel
{
    private sealed class PendingRedirect(Creature bottomTarget, decimal amount, ValueProp props)
    {
        public Creature BottomTarget { get; } = bottomTarget;
        public decimal Amount { get; set; } = amount;
        public ValueProp Props { get; } = props;
    }

    private sealed class RedirectData
    {
        public bool IsBypassingReduction;
        public decimal StagedNegatedDamage;
        public ValueProp? StagedProps;
        public bool StagedReductionSkipped;
        public readonly Queue<PendingRedirect> PendingRedirects = new();
        public PendingRedirect? LastEnqueuedRedirect;
    }

    public override PowerType Type => PowerType.Buff;
    public override PowerStackType StackType => PowerStackType.Counter;
    public override bool ShouldPlayVfx => false;
    protected override IEnumerable<IHoverTip> ExtraHoverTips => [HoverTipFactory.Static(StaticHoverTip.Stun)];

    protected override object InitInternalData() => new RedirectData();

    public void RefreshHeightDisplay() => InvokeDisplayAmountChanged();

    private int Level => IsMutable && Owner?.Monster is ThingsHumanFaceColumn column ? column.Level : 0;

    internal bool IsBypassingReduction
    {
        get => IsMutable && GetInternalData<RedirectData>().IsBypassingReduction;
        set
        {
            if (IsMutable)
                GetInternalData<RedirectData>().IsBypassingReduction = value;
        }
    }

    internal void StageModifyNegatedDamage(decimal negated, ValueProp props, bool reductionSkipped = false)
    {
        if (!IsMutable)
            return;
        RedirectData data = GetInternalData<RedirectData>();
        data.StagedNegatedDamage = Math.Max(0m, negated);
        data.StagedProps = props;
        data.StagedReductionSkipped = reductionSkipped;
    }

    private decimal GetDamageFactor() => Level >= 2 ? 0.5m : Level == 1 ? 0.75m : 1m;

    protected override string SmartDescriptionLocKey => !IsMutable ? base.SmartDescriptionLocKey :
        Level switch
        {
            2 => "THINGS_HUMAN_FACE_COLUMN_POWER.topDescription",
            1 => "THINGS_HUMAN_FACE_COLUMN_POWER.middleDescription",
            _ => "THINGS_HUMAN_FACE_COLUMN_POWER.bottomDescription",
        };

    protected override decimal OnModifyDamageMultiplicative(
        Creature? target, decimal amount, ValueProp props, Creature? dealer, CardModel? cardSource, CardPlay? cardPlay)
    {
        if (target != Owner || IsBypassingReduction)
            return 1m;
        return GetDamageFactor();
    }

    public override Task BeforeDamageReceived(
        PlayerChoiceContext choiceContext,
        Creature target,
        decimal amount,
        ValueProp props,
        Creature? dealer,
        CardModel? cardSource)
    {
        if (target != Owner || !IsMutable || ExternalCombatSimulationGuard.IsActive(Owner))
            return Task.CompletedTask;

        RedirectData data = GetInternalData<RedirectData>();
        decimal staged = data.StagedNegatedDamage;
        ValueProp? stagedProps = data.StagedProps;
        bool reductionSkipped = data.StagedReductionSkipped;
        data.StagedNegatedDamage = 0m;
        data.StagedProps = null;
        data.StagedReductionSkipped = false;

        if (Level < 1 || Owner.Monster is not ThingsHumanFaceColumn column)
            return Task.CompletedTask;

        if (staged <= 0m &&
            !reductionSkipped &&
            amount > 0m &&
            !data.IsBypassingReduction &&
            !Owner.HasPower<IntangiblePower>())
        {
            decimal factor = GetDamageFactor();
            if (factor > 0m && factor < 1m)
                staged = Math.Max(0m, decimal.Truncate(amount / factor) - decimal.Truncate(amount));
        }

        Creature? bottom = column.BottomLivingCreature;
        if (bottom == null || bottom == Owner)
            return Task.CompletedTask;

        var entry = new PendingRedirect(bottom, staged, stagedProps ?? props);
        data.PendingRedirects.Enqueue(entry);
        data.LastEnqueuedRedirect = entry;
        return Task.CompletedTask;
    }

    public override async Task AfterDamageGiven(
        PlayerChoiceContext choiceContext,
        Creature? dealer,
        DamageResult result,
        ValueProp props,
        Creature target,
        CardModel? cardSource)
    {
        if (target != Owner || !IsMutable || ExternalCombatSimulationGuard.IsActive(Owner))
            return;

        RedirectData data = GetInternalData<RedirectData>();
        if (!data.PendingRedirects.TryDequeue(out PendingRedirect? redirect))
            return;

        if (ReferenceEquals(data.LastEnqueuedRedirect, redirect))
            data.LastEnqueuedRedirect = null;

        if (redirect.Amount <= 0m || CombatManager.Instance.IsOverOrEnding)
            return;

        Creature bottom = redirect.BottomTarget;
        if (!bottom.IsAlive || bottom == Owner ||
            bottom.CombatState is not { } bottomCombat ||
            !bottomCombat.IsLiveCombat() ||
            !bottomCombat.ContainsCreature(bottom))
            return;

        Flash();
        ValueProp redirectProps = ValueProp.Unpowered | (redirect.Props & ValueProp.Unblockable);
        Creature? redirectDealer = dealer is { IsAlive: true } ? dealer : null;
        await CreatureCmd.Damage(choiceContext, bottom, redirect.Amount, redirectProps, redirectDealer, null, null);
    }

    protected override Task OnCreatureDeathAsync(
        PlayerChoiceContext choiceContext,
        Creature creature,
        CardModel? source,
        bool wasRemovalPrevented,
        float deathAnimLength)
    {
        if (creature == Owner && IsMutable && !ExternalCombatSimulationGuard.IsActive(Owner))
        {
            RedirectData data = GetInternalData<RedirectData>();
            data.StagedNegatedDamage = 0m;
            data.StagedProps = null;
            data.StagedReductionSkipped = false;
            data.PendingRedirects.Clear();
            data.LastEnqueuedRedirect = null;
        }
        return Task.CompletedTask;
    }
}
