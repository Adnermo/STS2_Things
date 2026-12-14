using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Godot;
using MegaCrit.Sts2.Core.Animation;
using MegaCrit.Sts2.Core.Combat;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.Entities.Creatures;
using MegaCrit.Sts2.Core.Entities.Powers;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.Helpers;
using MegaCrit.Sts2.Core.Localization.DynamicVars;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Random;
using MegaCrit.Sts2.Core.ValueProps;
using STS2_Things.Compatibility;
using STS2_Things.Core.Models;
using STS2_Things.Platform;
using STS2_Things.Visuals;

namespace STS2_Things.Powers;

/// <summary>
/// 彩窗折射 (Prism Refraction) — Signature passive buff of <see cref="Monsters.ThingsStainedGlassSparrow"/>.
/// Every 3 times the owner takes damage (any >0 non-refracted damage hit), primes Prism Refraction (counter 0 -> 1 -> 2 -> 3).
/// On the next >0 damage received while primed (and with a living teammate), reduces damage taken by 50%,
/// reflects that 50% (Unpowered, preserving Unblockable, non-recursive) to a random living teammate, and resets the counter to 0.
/// Automatically removed once no living teammates remain.
/// </summary>
public sealed class ThingsPrismRefractionPower : ThingsPowerModel
{
    public const int HitThreshold = 3;
    public const decimal DamageMultiplier = 0.5m;
    public const string RefractSfx = "event:/sfx/enemy/enemy_attacks/infested_prisms/infested_prisms_buff";

    // Guards against any nested refraction regardless of how many sparrows are alive.
    private static readonly AsyncLocal<int> RefractionDepth = new();

    // Prevents duplicate PowerCmd.Remove calls if multiple teammates die in the same AOE kill batch.
    private bool _removingWhenAlone;

    // Lightweight diagnostic counters for regression probes (never affects gameplay/RNG).
    public static int TotalRefractionsTriggeredForProbe { get; private set; }
    public static decimal LastRefractedDamageForProbe { get; private set; }

    public static void ResetProbeCounters()
    {
        TotalRefractionsTriggeredForProbe = 0;
        LastRefractedDamageForProbe = 0m;
    }

    private sealed class PendingDamageHit
    {
        public Creature? Dealer;
        public CardModel? CardSource;
        public ValueProp Props;
        public decimal ModifiedAmount;
        public bool WasPrimed;
        public decimal PendingRefractDamage;
    }

    private sealed class RefractionState
    {
        public int HitsTaken;
        public readonly List<PendingDamageHit> PendingHits = [];

        public void Push(PendingDamageHit hit)
        {
            PendingHits.Add(hit);
        }

        public PendingDamageHit? PopMatching(Creature? dealer, CardModel? cardSource, ValueProp props)
        {
            for (int i = PendingHits.Count - 1; i >= 0; i--)
            {
                PendingDamageHit hit = PendingHits[i];
                if (ReferenceEquals(hit.Dealer, dealer) &&
                    ReferenceEquals(hit.CardSource, cardSource) &&
                    hit.Props == props)
                {
                    PendingHits.RemoveAt(i);
                    return hit;
                }
            }

            if (PendingHits.Count > 0)
            {
                int last = PendingHits.Count - 1;
                PendingDamageHit fallback = PendingHits[last];
                PendingHits.RemoveAt(last);
                return fallback;
            }

            return null;
        }

        public void ClearPending()
        {
            PendingHits.Clear();
        }
    }

    public override PowerType Type => PowerType.Buff;

    public override PowerStackType StackType => PowerStackType.Counter;

    public override int DisplayAmount => IsMutable ? GetInternalData<RefractionState>().HitsTaken : 0;

    public bool IsPrimed => IsMutable && GetInternalData<RefractionState>().HitsTaken >= HitThreshold;

    public override Color AmountLabelColor => IsPrimed ? StsColors.gold : base.AmountLabelColor;

    protected override IEnumerable<DynamicVar> CanonicalVars =>
    [
        new IntVar("Threshold", HitThreshold),
        new IntVar("Reduction", 50),
        new IntVar("Hits", 0),
    ];

    protected override object InitInternalData() => new RefractionState();

    protected override void AfterCloned()
    {
        base.AfterCloned();
        _removingWhenAlone = false;
    }

    public override Task AfterApplied(Creature? applier, CardModel? cardSource)
    {
        SyncCounterVars();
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
        if (target != Owner || !IsMutable || Owner == null || !Owner.IsAlive)
            return 1m;

        if (RefractionDepth.Value > 0 || ExternalCombatSimulationGuard.IsActive(Owner))
            return 1m;

        if (!IsPrimed || !HasLivingTeammate())
            return 1m;

        return DamageMultiplier;
    }

    public override Task BeforeDamageReceived(
        PlayerChoiceContext choiceContext,
        Creature target,
        decimal amount,
        ValueProp props,
        Creature? dealer,
        CardModel? cardSource)
    {
        if (target != Owner || !IsMutable || Owner == null || ExternalCombatSimulationGuard.IsActive(Owner))
            return Task.CompletedTask;

        if (RefractionDepth.Value > 0)
            return Task.CompletedTask;

        RefractionState state = GetInternalData<RefractionState>();
        bool primedForHit = state.HitsTaken >= HitThreshold && amount > 0m && HasLivingTeammate();
        decimal refractDamage = primedForHit
            ? Math.Max(1m, Math.Floor(amount))
            : 0m;

        state.Push(new PendingDamageHit
        {
            Dealer = dealer,
            CardSource = cardSource,
            Props = props,
            ModifiedAmount = amount,
            WasPrimed = primedForHit,
            PendingRefractDamage = refractDamage,
        });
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
        if (target != Owner || !IsMutable || Owner is not { } owner || ExternalCombatSimulationGuard.IsActive(owner))
            return;

        if (RefractionDepth.Value > 0)
            return;

        RefractionState state = GetInternalData<RefractionState>();
        PendingDamageHit? hit = state.PopMatching(dealer, cardSource, props);
        if (hit == null)
            return;

        if (!hit.WasPrimed)
        {
            if (result.TotalDamage <= 0 && result.OverkillDamage <= 0)
                return;

            if (owner.IsAlive && !CombatManager.Instance.IsOverOrEnding)
            {
                if (!HasLivingTeammate())
                {
                    await RemoveIfAloneAsync();
                    return;
                }

                if (state.HitsTaken < HitThreshold)
                {
                    state.HitsTaken++;
                    SyncCounterVars();
                    if (state.HitsTaken >= HitThreshold)
                    {
                        Flash();
                    }
                    InvokeDisplayAmountChanged();
                }
            }
            return;
        }

        if (hit.ModifiedAmount <= 0m)
            return;

        // Primed hit resolved: reset counter immediately before dealing reflected damage so re-entrant kills stay clean.
        state.HitsTaken = 0;
        SyncCounterVars();
        InvokeDisplayAmountChanged();

        if (hit.PendingRefractDamage <= 0m || CombatManager.Instance.IsOverOrEnding)
            return;

        var remaining = GetLivingTeammates();
        if (remaining.Count == 0)
        {
            await RemoveIfAloneAsync();
            return;
        }

        Rng? rng = ResolveSyncedRng(dealer);
        Creature? ally = rng != null ? rng.NextItem(remaining) : remaining[0];
        if (ally == null || !ally.IsAlive || ally == owner)
            return;

        TotalRefractionsTriggeredForProbe++;
        LastRefractedDamageForProbe = hit.PendingRefractDamage;

        Flash();
        // When the owner's own 50% was fully blocked (or floored to 0 on a 1-dmg hit),
        // fire Hit explicitly so the sparrow still flashes its twin stained-glass wings!
        if (owner.IsAlive && result.UnblockedDamage <= 0)
        {
            await CreatureCmd.TriggerAnim(owner, CreatureAnimator.hitTrigger, 0f);
        }
        NPrismRefractionBeamVfx.Play(owner, ally);
        SfxCmd.Play(RefractSfx);

        ValueProp refractProps = ValueProp.Unpowered | (hit.Props & ValueProp.Unblockable);
        Creature? refractDealer = dealer is { IsAlive: true } ? dealer : null;

        int depth = RefractionDepth.Value;
        RefractionDepth.Value = depth + 1;
        try
        {
            await CreatureCmd.Damage(choiceContext, ally, hit.PendingRefractDamage, refractProps, refractDealer, null, null);
        }
        finally
        {
            RefractionDepth.Value = depth;
        }

        if (owner.IsAlive && !HasLivingTeammate())
        {
            await RemoveIfAloneAsync();
        }
    }

    public override Task AfterRemoved(Creature oldOwner)
    {
        if (IsMutable)
        {
            GetInternalData<RefractionState>().ClearPending();
            _removingWhenAlone = false;
        }
        return base.AfterRemoved(oldOwner);
    }

    protected override async Task OnCreatureDeathAsync(
        PlayerChoiceContext choiceContext,
        Creature creature,
        CardModel? source,
        bool wasRemovalPrevented,
        float deathAnimLength)
    {
        if (!IsMutable || Owner is not { } owner || ExternalCombatSimulationGuard.IsActive(owner))
            return;

        if (creature == owner)
        {
            GetInternalData<RefractionState>().ClearPending();
            return;
        }

        if (!wasRemovalPrevented &&
            creature.Side == owner.Side &&
            owner.IsAlive &&
            !HasLivingTeammate())
        {
            await RemoveIfAloneAsync();
        }
    }

    private async Task RemoveIfAloneAsync()
    {
        if (_removingWhenAlone || !IsMutable || Owner == null || !Owner.IsAlive || CombatManager.Instance.IsOverOrEnding)
            return;

        if (HasLivingTeammate())
            return;

        if (!ReferenceEquals(Owner.GetPower<ThingsPrismRefractionPower>(), this))
            return;

        _removingWhenAlone = true;
        try
        {
            await PowerCmd.Remove(this);
        }
        finally
        {
            _removingWhenAlone = false;
        }
    }

    private void SyncCounterVars()
    {
        if (!IsMutable)
            return;

        DynamicVars["Hits"].BaseValue = GetInternalData<RefractionState>().HitsTaken;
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
