using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using MegaCrit.Sts2.Core.Animation;
using MegaCrit.Sts2.Core.Combat;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Commands.Builders;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.Entities.Creatures;
using MegaCrit.Sts2.Core.Entities.Powers;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.Localization.DynamicVars;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Random;
using MegaCrit.Sts2.Core.Runs;
using MegaCrit.Sts2.Core.ValueProps;
using STS2_Things.Compatibility;
using STS2_Things.Core.Models;
using STS2_Things.Visuals;

namespace STS2_Things.Powers;

/// <summary>
/// 彩窗折射 (Prism Refraction) — Signature passive buff of <see cref="Monsters.ThingsStainedGlassSparrow"/>.
/// Whenever attacked (powered attack), has a 50% chance (using synced combat RNG, never during hover preview)
/// to negate all damage to the owner (0 HP loss and 0 Block loss), raise its twin stained-glass wings in front,
/// and refract half of the incoming damage (Unpowered, non-recursive, blockable) to a random living teammate.
/// Inactive when no living teammates remain.
/// </summary>
public sealed class ThingsPrismRefractionPower : ThingsPowerModel
{
    public const float TriggerChance = 0.5f;
    public const decimal DamageMultiplier = 0.5m;
    public const string RefractSfx = "event:/sfx/enemy/enemy_attacks/infested_prisms/infested_prisms_buff";

    // Guards against any nested refraction regardless of how many sparrows are alive.
    private static int _refractionDepth;

    // Re-entrancy guard when projecting post-modifier damage across other hook listeners.
    private bool _computingRefractProjection;

    // Lightweight diagnostic counters for regression probes (never affects gameplay/RNG).
    public static int TotalRefractionRollsForProbe { get; private set; }
    public static int TotalRefractionsTriggeredForProbe { get; private set; }
    public static decimal LastRefractedDamageForProbe { get; private set; }

    public static void ResetProbeCounters()
    {
        TotalRefractionRollsForProbe = 0;
        TotalRefractionsTriggeredForProbe = 0;
        LastRefractedDamageForProbe = 0m;
    }

    private sealed class RefractionState
    {
        public bool InLiveAttack;
        public Creature? ActiveAttacker;
        public CardModel? ActiveCardSource;
        public CardPlay? ActiveCardPlay;
        public bool HasRolledCurrentHit;
        public bool HasComputedProjectedDamage;
        public bool RefractActive;
        public Creature? RefractAlly;
        public decimal PendingRefractDamage;
        public ValueProp PendingRefractProps;

        public void ResetHit()
        {
            HasRolledCurrentHit = false;
            HasComputedProjectedDamage = false;
            RefractActive = false;
            RefractAlly = null;
            PendingRefractDamage = 0m;
            PendingRefractProps = default;
        }

        public void ClearAll()
        {
            InLiveAttack = false;
            ActiveAttacker = null;
            ActiveCardSource = null;
            ActiveCardPlay = null;
            ResetHit();
        }
    }

    public override PowerType Type => PowerType.Buff;

    public override PowerStackType StackType => PowerStackType.Single;

    protected override IEnumerable<DynamicVar> CanonicalVars =>
        [new IntVar("Chance", 50)];

    protected override string SmartDescriptionLocKey =>
        IsMutable && Owner != null && !HasLivingTeammate()
            ? "THINGS_PRISM_REFRACTION_POWER.aloneDescription"
            : base.SmartDescriptionLocKey;

    protected override object InitInternalData() => new RefractionState();

    public override Task BeforeAttack(AttackCommand command)
    {
        if (!IsMutable || Owner == null || !Owner.IsAlive || ExternalCombatSimulationGuard.IsActive(Owner))
            return Task.CompletedTask;

        if (_refractionDepth > 0 || !command.DamageProps.IsPoweredAttack())
            return Task.CompletedTask;

        if (command.Attacker == null || command.Attacker.Side == Owner.Side)
            return Task.CompletedTask;

        RefractionState state = GetInternalData<RefractionState>();
        state.ClearAll();
        state.InLiveAttack = true;
        state.ActiveAttacker = command.Attacker;
        state.ActiveCardSource = command.ModelSource as CardModel;
        state.ActiveCardPlay = command.CardPlay;
        return Task.CompletedTask;
    }

    protected override decimal OnModifyDamageMultiplicative(
        Creature? target,
        decimal amount,
        ValueProp props,
        Creature? dealer,
        CardModel? cardSource,
        CardPlay? cardPlay)
    {
        if (_computingRefractProjection || target != Owner || !IsMutable || Owner == null || !Owner.IsAlive)
            return 1m;

        if (_refractionDepth > 0 || !props.IsPoweredAttack() || ExternalCombatSimulationGuard.IsActive(Owner))
            return 1m;

        RefractionState state = GetInternalData<RefractionState>();
        if (!state.InLiveAttack || !MatchesActiveAttack(state, dealer, cardSource, cardPlay))
            return 1m;

        if (!state.HasRolledCurrentHit)
        {
            state.HasRolledCurrentHit = true;
            RollForCurrentHit(state, dealer);
        }

        if (!state.RefractActive)
            return 1m;

        if (!state.HasComputedProjectedDamage)
        {
            state.HasComputedProjectedDamage = true;
            decimal projected = ComputeProjectedDamage(amount, props, dealer, cardSource, cardPlay);
            state.PendingRefractDamage = projected > 0m
                ? Math.Max(1m, Math.Floor(projected * DamageMultiplier))
                : 0m;
            state.PendingRefractProps = props;
        }

        // Refracting negates all damage to the owner (0 HP loss and 0 Block loss).
        return 0m;
    }

    protected override decimal OnModifyDamageCap(
        Creature? target,
        ValueProp props,
        Creature? dealer,
        CardModel? cardSource,
        CardPlay? cardPlay)
    {
        if (_computingRefractProjection || target != Owner || !IsMutable || Owner == null || !Owner.IsAlive)
            return decimal.MaxValue;

        if (_refractionDepth > 0 || !props.IsPoweredAttack() || ExternalCombatSimulationGuard.IsActive(Owner))
            return decimal.MaxValue;

        RefractionState state = GetInternalData<RefractionState>();
        if (!state.InLiveAttack || !state.RefractActive || !MatchesActiveAttack(state, dealer, cardSource, cardPlay))
            return decimal.MaxValue;

        return 0m;
    }

    public override async Task AfterDamageGiven(
        PlayerChoiceContext choiceContext,
        Creature? dealer,
        DamageResult result,
        ValueProp props,
        Creature target,
        CardModel? cardSource)
    {
        if (target != Owner || !IsMutable || Owner == null || ExternalCombatSimulationGuard.IsActive(Owner))
            return;

        if (_refractionDepth > 0 || !props.IsPoweredAttack())
            return;

        RefractionState state = GetInternalData<RefractionState>();
        if (!state.InLiveAttack)
            return;

        bool didRefract = state.RefractActive;
        decimal refractDamage = state.PendingRefractDamage;
        Creature? ally = state.RefractAlly;
        ValueProp srcProps = state.PendingRefractProps;

        // Reset immediately so subsequent hits of a multi-hit attack each get an independent 50% roll.
        state.ResetHit();

        if (!didRefract || refractDamage <= 0m || CombatManager.Instance.IsOverOrEnding)
            return;

        // If our pre-rolled ally died earlier during the same AOE hit, re-pick another living teammate.
        if (ally == null || !ally.IsAlive || ally == Owner)
        {
            var remaining = GetLivingTeammates();
            if (remaining.Count == 0)
                return;
            Rng? rng = ResolveSyncedRng(dealer);
            ally = rng != null ? rng.NextItem(remaining) : remaining[0];
        }

        if (ally == null || !ally.IsAlive || ally == Owner)
            return;

        TotalRefractionsTriggeredForProbe++;
        LastRefractedDamageForProbe = refractDamage;

        Flash();
        // Because the owner took 0 damage, vanilla CreatureCmd skips the automatic Hit trigger;
        // fire it explicitly so the sparrow snaps BOTH stained-glass wings forward as a prism shield!
        if (Owner.IsAlive)
        {
            await CreatureCmd.TriggerAnim(Owner, CreatureAnimator.hitTrigger, 0f);
        }
        NPrismRefractionBeamVfx.Play(Owner, ally);
        SfxCmd.Play(RefractSfx);

        ValueProp refractProps = ValueProp.Unpowered | (srcProps & ValueProp.Unblockable);
        Creature? refractDealer = dealer is { IsAlive: true } ? dealer : null;

        _refractionDepth++;
        try
        {
            await CreatureCmd.Damage(choiceContext, ally, refractDamage, refractProps, refractDealer, null, null);
        }
        finally
        {
            _refractionDepth--;
        }
    }

    public override Task AfterAttack(PlayerChoiceContext choiceContext, AttackCommand command)
    {
        if (IsMutable && Owner != null && !ExternalCombatSimulationGuard.IsActive(Owner))
        {
            GetInternalData<RefractionState>().ClearAll();
        }
        return Task.CompletedTask;
    }

    public override Task AfterRemoved(Creature oldOwner)
    {
        if (IsMutable)
        {
            GetInternalData<RefractionState>().ClearAll();
        }
        return base.AfterRemoved(oldOwner);
    }

    protected override Task OnCreatureDeathAsync(
        PlayerChoiceContext choiceContext,
        Creature creature,
        CardModel? source,
        bool wasRemovalPrevented,
        float deathAnimLength)
    {
        if (IsMutable && Owner != null && !ExternalCombatSimulationGuard.IsActive(Owner))
        {
            if (creature == Owner)
            {
                GetInternalData<RefractionState>().ClearAll();
            }
            else if (creature.Side == Owner.Side)
            {
                // Refresh dynamic tooltip text if this sparrow just became the last survivor.
                InvokeDisplayAmountChanged();
            }
        }
        return Task.CompletedTask;
    }

    private decimal ComputeProjectedDamage(
        decimal amountBeforeThis,
        ValueProp props,
        Creature? dealer,
        CardModel? cardSource,
        CardPlay? cardPlay)
    {
        if (Owner == null || amountBeforeThis <= 0m)
            return 0m;

        IRunState? runState = CombatState?.RunState
            ?? dealer?.Player?.RunState
            ?? CombatState?.Players.FirstOrDefault()?.RunState;

        if (runState == null)
            return amountBeforeThis;

        decimal projected = amountBeforeThis;
        decimal cap = decimal.MaxValue;
        bool seenSelf = false;

        _computingRefractProjection = true;
        try
        {
            foreach (AbstractModel listener in runState.IterateHookListeners(CombatState))
            {
                if (ReferenceEquals(listener, this))
                {
                    seenSelf = true;
                    continue;
                }

                if (seenSelf)
                {
                    projected *= listener.ModifyDamageMultiplicative(Owner, projected, props, dealer, cardSource, cardPlay);
                }

                decimal listenerCap = listener.ModifyDamageCap(Owner, props, dealer, cardSource, cardPlay);
                if (listenerCap < cap)
                    cap = listenerCap;
            }
        }
        finally
        {
            _computingRefractProjection = false;
        }

        if (projected > cap)
            projected = cap;
        return projected > 0m ? projected : 0m;
    }

    private void RollForCurrentHit(RefractionState state, Creature? dealer)
    {
        var allies = GetLivingTeammates();
        if (allies.Count == 0)
        {
            state.RefractActive = false;
            state.RefractAlly = null;
            return;
        }

        Rng? rng = ResolveSyncedRng(dealer);
        if (rng == null)
        {
            state.RefractActive = false;
            state.RefractAlly = null;
            return;
        }

        TotalRefractionRollsForProbe++;
        if (rng.NextFloat() < TriggerChance)
        {
            state.RefractActive = true;
            state.RefractAlly = rng.NextItem(allies);
        }
        else
        {
            state.RefractActive = false;
            state.RefractAlly = null;
        }
    }

    private static bool MatchesActiveAttack(
        RefractionState state,
        Creature? dealer,
        CardModel? cardSource,
        CardPlay? cardPlay)
    {
        if (state.ActiveCardPlay != null)
            return ReferenceEquals(cardPlay, state.ActiveCardPlay);

        if (cardPlay != null)
            return false;

        if (state.ActiveAttacker != null && dealer != null && dealer != state.ActiveAttacker)
            return false;

        if (state.ActiveCardSource != null && cardSource != null && !ReferenceEquals(cardSource, state.ActiveCardSource))
            return false;

        return true;
    }

    private bool HasLivingTeammate()
    {
        if (CombatState == null || Owner == null)
            return false;

        return CombatState.GetTeammatesOf(Owner).Any(c => c != Owner && c.IsAlive);
    }

    private List<Creature> GetLivingTeammates()
    {
        if (CombatState == null || Owner == null)
            return [];

        return CombatState.GetTeammatesOf(Owner)
            .Where(c => c != Owner && c.IsAlive)
            .ToList();
    }

    private Rng? ResolveSyncedRng(Creature? dealer)
    {
        return Owner?.Monster?.RunRng?.CombatTargets
            ?? dealer?.Player?.RunState?.Rng?.CombatTargets
            ?? CombatState?.Players.FirstOrDefault()?.RunState?.Rng?.CombatTargets;
    }
}
