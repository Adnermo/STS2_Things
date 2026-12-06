using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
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
using STS2_Things.Afflictions;
using STS2_Things.Compatibility;
using STS2_Things.Core.Models;
using STS2_Things.Platform;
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
    private static readonly AsyncLocal<int> RefractionDepth = new();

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

    private sealed class ActiveAttackFrame
    {
        public required AttackCommand Command;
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
    }

    private sealed class RefractionState
    {
        public readonly List<ActiveAttackFrame> ActiveFrames = [];

        public void Push(AttackCommand command)
        {
            RemoveCommand(command);
            ActiveFrames.Add(new ActiveAttackFrame
            {
                Command = command,
                ActiveAttacker = command.Attacker,
                ActiveCardSource = command.ModelSource as CardModel,
                ActiveCardPlay = command.CardPlay,
            });
        }

        public void RemoveCommand(AttackCommand command)
        {
            for (int i = ActiveFrames.Count - 1; i >= 0; i--)
            {
                if (ReferenceEquals(ActiveFrames[i].Command, command))
                {
                    ActiveFrames.RemoveAt(i);
                    return;
                }
            }
        }

        public ActiveAttackFrame? FindMatchingFrame(
            Creature? dealer,
            CardModel? cardSource,
            CardPlay? cardPlay)
        {
            for (int i = ActiveFrames.Count - 1; i >= 0; i--)
            {
                if (MatchesActiveAttack(ActiveFrames[i], dealer, cardSource, cardPlay))
                    return ActiveFrames[i];
            }
            return null;
        }

        public ActiveAttackFrame? FindMatchingFrameForDamageGiven(
            Creature? dealer,
            CardModel? cardSource)
        {
            for (int i = ActiveFrames.Count - 1; i >= 0; i--)
            {
                ActiveAttackFrame frame = ActiveFrames[i];
                if (frame.ActiveAttacker != null && dealer != null && dealer != frame.ActiveAttacker)
                    continue;
                if (frame.ActiveCardSource != null)
                {
                    if (!ReferenceEquals(cardSource, frame.ActiveCardSource))
                        continue;
                }
                else if (cardSource != null)
                {
                    continue;
                }
                return frame;
            }
            return null;
        }

        public void ClearAll()
        {
            ActiveFrames.Clear();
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

    protected override void AfterCloned()
    {
        base.AfterCloned();
        _computingRefractProjection = false;
    }

    public override Task BeforeAttack(AttackCommand command)
    {
        if (!IsMutable || Owner == null || !Owner.IsAlive || ExternalCombatSimulationGuard.IsActive(Owner))
            return Task.CompletedTask;

        if (RefractionDepth.Value > 0 || !command.DamageProps.IsPoweredAttack())
            return Task.CompletedTask;

        if (command.Attacker == null || command.Attacker.Side == Owner.Side)
            return Task.CompletedTask;

        GetInternalData<RefractionState>().Push(command);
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

        if (RefractionDepth.Value > 0 || !props.IsPoweredAttack() || ExternalCombatSimulationGuard.IsActive(Owner))
            return 1m;

        ActiveAttackFrame? frame = GetInternalData<RefractionState>()
            .FindMatchingFrame(dealer, cardSource, cardPlay);
        if (frame == null)
            return 1m;

        if (!frame.HasRolledCurrentHit)
        {
            frame.HasRolledCurrentHit = true;
            RollForCurrentHit(frame, dealer);
        }

        if (!frame.RefractActive)
            return 1m;

        if (!frame.HasComputedProjectedDamage)
        {
            frame.HasComputedProjectedDamage = true;
            decimal projected = ComputeProjectedDamage(amount, props, dealer, cardSource, cardPlay);
            frame.PendingRefractDamage = projected > 0m
                ? Math.Max(1m, Math.Floor(projected * DamageMultiplier))
                : 0m;
            frame.PendingRefractProps = props;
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

        if (RefractionDepth.Value > 0 || !props.IsPoweredAttack() || ExternalCombatSimulationGuard.IsActive(Owner))
            return decimal.MaxValue;

        ActiveAttackFrame? frame = GetInternalData<RefractionState>()
            .FindMatchingFrame(dealer, cardSource, cardPlay);
        if (frame is not { RefractActive: true })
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

        if (RefractionDepth.Value > 0 || !props.IsPoweredAttack())
            return;

        ActiveAttackFrame? frame = GetInternalData<RefractionState>()
            .FindMatchingFrameForDamageGiven(dealer, cardSource);
        if (frame == null)
            return;

        bool didRefract = frame.RefractActive;
        decimal refractDamage = frame.PendingRefractDamage;
        Creature? ally = frame.RefractAlly;
        ValueProp srcProps = frame.PendingRefractProps;

        // Reset immediately so subsequent hits of a multi-hit attack each get an independent 50% roll.
        frame.ResetHit();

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

        int depth = RefractionDepth.Value;
        RefractionDepth.Value = depth + 1;
        try
        {
            await CreatureCmd.Damage(choiceContext, ally, refractDamage, refractProps, refractDealer, null, null);
        }
        finally
        {
            RefractionDepth.Value = depth;
        }
    }

    public override Task AfterAttack(PlayerChoiceContext choiceContext, AttackCommand command)
    {
        if (IsMutable && Owner != null && !ExternalCombatSimulationGuard.IsActive(Owner))
        {
            GetInternalData<RefractionState>().RemoveCommand(command);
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
            projected = Sts2VersionSeam.ApplyDamageMultiplicativeLate(
                runState, CombatState, this, Owner, projected, props, dealer, cardSource, cardPlay);
        }
        finally
        {
            _computingRefractProjection = false;
        }

        projected = ApplyPostMultiplicativeAfflictionDamageScaling(
            Owner, amountBeforeThis, projected, props, cardSource);

        if (projected > cap)
            projected = cap;
        return projected > 0m ? projected : 0m;
    }

    private static decimal ApplyPostMultiplicativeAfflictionDamageScaling(
        Creature? target,
        decimal inputDamage,
        decimal currentDamage,
        ValueProp props,
        CardModel? cardSource)
    {
        switch (cardSource?.Affliction)
        {
            case ThingsAsciiEncoded encoded
                when !encoded.SuppressHooks &&
                     encoded.IsInitialized &&
                     encoded.TryGetDamageMode(cardSource, inputDamage, props, target, out AsciiScaleMode mode):
            {
                int pre = (int)Math.Clamp(currentDamage, 0m, int.MaxValue);
                return pre > 0 ? ThingsAsciiEncoded.ComputeScaledValue(pre, mode) : currentDamage;
            }
            case ThingsScribbled scribble
                when !scribble.SuppressHooks &&
                     scribble.IsInitialized &&
                     scribble.TryGetDamageRatio(cardSource, inputDamage, props, target, out decimal ratio):
            {
                int pre = (int)Math.Clamp(currentDamage, 0m, int.MaxValue);
                return pre > 1 ? ThingsScribbled.ComputeScribbledValue(pre, ratio) : currentDamage;
            }
            default:
                return currentDamage;
        }
    }

    private void RollForCurrentHit(ActiveAttackFrame frame, Creature? dealer)
    {
        var allies = GetLivingTeammates();
        if (allies.Count == 0)
        {
            frame.RefractActive = false;
            frame.RefractAlly = null;
            return;
        }

        Rng? rng = ResolveSyncedRng(dealer);
        if (rng == null)
        {
            frame.RefractActive = false;
            frame.RefractAlly = null;
            return;
        }

        TotalRefractionRollsForProbe++;
        if (rng.NextFloat() < TriggerChance)
        {
            frame.RefractActive = true;
            frame.RefractAlly = rng.NextItem(allies);
        }
        else
        {
            frame.RefractActive = false;
            frame.RefractAlly = null;
        }
    }

    private static bool MatchesActiveAttack(
        ActiveAttackFrame frame,
        Creature? dealer,
        CardModel? cardSource,
        CardPlay? cardPlay)
    {
        if (frame.ActiveCardPlay != null)
            return ReferenceEquals(cardPlay, frame.ActiveCardPlay);

        if (cardPlay != null)
            return false;

        if (frame.ActiveAttacker != null && dealer != null && dealer != frame.ActiveAttacker)
            return false;

        if (frame.ActiveCardSource != null)
            return ReferenceEquals(cardSource, frame.ActiveCardSource);

        if (cardSource != null)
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
