using System;
using System.Collections.Generic;
using System.Runtime.CompilerServices;
using System.Threading;
using System.Threading.Tasks;
using Godot;
using MegaCrit.Sts2.Core.Combat;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.Entities.Creatures;
using MegaCrit.Sts2.Core.Entities.Players;
using MegaCrit.Sts2.Core.Entities.Powers;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.HoverTips;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Models.Powers;
using STS2_Things.Compatibility;
using STS2_Things.Core.Models;
using STS2_Things.Platform;

namespace STS2_Things.Powers;

/// <summary>
/// 祛魅 (Disenchanted) — Signature Boss buff granted by 想象之兽 (Beast of Imagination)
/// during its Realism documentary form (【现实形态】).
///
/// While any living creature in combat holds <see cref="ThingsDisenchantedPower"/>,
/// all 7 core stat modifiers across ALL creatures (<see cref="StrengthPower"/>,
/// <see cref="DexterityPower"/>, <see cref="FocusPower"/>, <see cref="VigorPower"/>,
/// <see cref="VulnerablePower"/>, <see cref="WeakPower"/>, and <see cref="FrailPower"/>)
/// are temporarily neutralized without mutating or deleting stacks (and <see cref="VigorPower"/>
/// stacks are preserved instead of wasted while suppressed to 0). When removed or when the
/// Boss dies, all original stacks resume full effect immediately.
/// </summary>
public sealed class ThingsDisenchantedPower : ThingsPowerModel
{
    private sealed class CombatTracker
    {
        public readonly List<WeakReference<ThingsDisenchantedPower>> Instances = new(2);
        public int Count;
    }

    // Strict lock ordering to guarantee zero deadlocks: TrackerLock -> CombatTracker.
    private static readonly object TrackerLock = new();
    private static readonly ConditionalWeakTable<ICombatState, CombatTracker> CombatTrackers = new();
    private static readonly List<WeakReference<ThingsDisenchantedPower>> UnregisteredInstances = new();
    private static int _everClonedMutable;
    private static int _unregisteredCount;

    private ICombatState? _registeredCombatState;
    private volatile bool _removed;

    public override PowerType Type => PowerType.Buff;
    public override PowerStackType StackType => PowerStackType.Single;
    public override bool ShouldScaleInMultiplayer => false;

    // Keep the hover panel compact: the 7 suppressed stats are core vanilla powers already named in the main text.
    protected override IEnumerable<IHoverTip> ExtraHoverTips => [];

    /// <summary>
    /// O(1) fast-path, zero-allocation check returning <c>true</c> iff any living creature in
    /// <paramref name="combatState"/> currently holds an active <see cref="ThingsDisenchantedPower"/>.
    /// Backed by per-<see cref="ICombatState"/> weak-ref trackers fed from <see cref="AfterCloned"/>,
    /// <see cref="BeforeApplied"/>, <see cref="AfterApplied"/>, <see cref="PowerModel.Removed"/>, and
    /// <see cref="AfterRemoved"/> so non-Realism combats skip creature/power scanning completely while
    /// direct <c>ApplyInternal</c> calls, clones, death/revive, and mid-apply awaits can never false-negative.
    /// </summary>
    public static bool IsActiveInCombat(ICombatState? combatState)
    {
        if (combatState == null || Volatile.Read(ref _everClonedMutable) == 0)
            return false;

        if (Volatile.Read(ref _unregisteredCount) > 0)
        {
            DrainUnregisteredInstances();
        }

        if (!CombatTrackers.TryGetValue(combatState, out CombatTracker? tracker) ||
            Volatile.Read(ref tracker.Count) == 0)
        {
            return false;
        }

        lock (tracker)
        {
            List<WeakReference<ThingsDisenchantedPower>> list = tracker.Instances;
            bool pruned = false;
            bool active = false;

            for (int i = list.Count - 1; i >= 0; i--)
            {
                if (!list[i].TryGetTarget(out ThingsDisenchantedPower? instance) ||
                    !instance.IsMutable ||
                    instance._removed)
                {
                    SwapPop(list, i);
                    pruned = true;
                    continue;
                }

                Creature? owner = instance.Owner;
                if (owner == null)
                    continue;

                if (!ReferenceEquals(owner.CombatState, combatState))
                {
                    SwapPop(list, i);
                    pruned = true;
                    continue;
                }

                if (!active &&
                    instance.Amount > 0 &&
                    owner.IsAlive &&
                    ContainsPowerReference(owner.Powers, instance))
                {
                    active = true;
                }
            }

            if (pruned)
            {
                Volatile.Write(ref tracker.Count, list.Count);
            }

            return active;
        }
    }

    /// <summary>
    /// Fast zero-allocation guard used by Harmony prefixes on vanilla stat powers.
    /// Safe on canonical/detached prototypes because <see cref="AbstractModel.IsMutable"/>
    /// is verified before accessing <see cref="PowerModel.Owner"/>.
    /// </summary>
    public static bool IsActiveForPower(PowerModel? power)
    {
        if (Volatile.Read(ref _everClonedMutable) == 0 || power == null || !power.IsMutable)
            return false;

        ICombatState? combatState = power.Owner?.CombatState;
        return combatState != null && IsActiveInCombat(combatState);
    }

    protected override void AfterCloned()
    {
        base.AfterCloned();
        _removed = false;
        _registeredCombatState = null;
        Removed += OnPowerRemovedInternal;
        TrackUnregistered(this);
    }

    public override Task BeforeApplied(Creature target, decimal amount, Creature? applier, CardModel? cardSource)
    {
        EnsureRegisteredForCombat(target?.CombatState);
        return Task.CompletedTask;
    }

    public override Task AfterApplied(Creature? applier, CardModel? cardSource)
    {
        EnsureRegisteredForCombat(Owner?.CombatState);
        RefreshCombatUi(Owner);
        return Task.CompletedTask;
    }

    public override Task AfterRemoved(Creature oldOwner)
    {
        _removed = true;
        UnregisterInstance(oldOwner?.CombatState ?? _registeredCombatState);
        RefreshCombatUi(oldOwner);
        return Task.CompletedTask;
    }

    private void OnPowerRemovedInternal()
    {
        _removed = true;
        ICombatState? cs = _registeredCombatState ?? (IsMutable ? Owner?.CombatState : null);
        UnregisterInstance(cs);
    }

    private static void TrackUnregistered(ThingsDisenchantedPower instance)
    {
        lock (TrackerLock)
        {
            UnregisteredInstances.Add(new WeakReference<ThingsDisenchantedPower>(instance));
            Volatile.Write(ref _unregisteredCount, UnregisteredInstances.Count);
            Volatile.Write(ref _everClonedMutable, 1);
        }
    }

    private static void DrainUnregisteredInstances()
    {
        lock (TrackerLock)
        {
            for (int i = UnregisteredInstances.Count - 1; i >= 0; i--)
            {
                WeakReference<ThingsDisenchantedPower> weakRef = UnregisteredInstances[i];
                if (!weakRef.TryGetTarget(out ThingsDisenchantedPower? instance) ||
                    !instance.IsMutable ||
                    instance._removed)
                {
                    SwapPop(UnregisteredInstances, i);
                    continue;
                }

                ICombatState? cs = instance._registeredCombatState ?? instance.Owner?.CombatState;
                if (cs != null)
                {
                    AddToCombatTrackerLocked(cs, instance, weakRef);
                    SwapPop(UnregisteredInstances, i);
                }
            }

            Volatile.Write(ref _unregisteredCount, UnregisteredInstances.Count);
        }
    }

    private void EnsureRegisteredForCombat(ICombatState? combatState)
    {
        if (combatState == null || _removed)
            return;

        lock (TrackerLock)
        {
            if (_removed)
                return;

            WeakReference<ThingsDisenchantedPower>? recycled = RemoveFromUnregisteredLocked(this);
            if (!ReferenceEquals(_registeredCombatState, combatState))
            {
                if (_registeredCombatState != null)
                {
                    RemoveFromCombatTrackerLocked(_registeredCombatState, this);
                }
                AddToCombatTrackerLocked(combatState, this, recycled ?? new WeakReference<ThingsDisenchantedPower>(this));
            }
            Volatile.Write(ref _everClonedMutable, 1);
        }
    }

    private void UnregisterInstance(ICombatState? combatState)
    {
        lock (TrackerLock)
        {
            RemoveFromUnregisteredLocked(this);
            if (combatState != null)
            {
                RemoveFromCombatTrackerLocked(combatState, this);
            }
            if (_registeredCombatState != null && !ReferenceEquals(_registeredCombatState, combatState))
            {
                RemoveFromCombatTrackerLocked(_registeredCombatState, this);
            }
            _registeredCombatState = null;
        }
    }

    private static WeakReference<ThingsDisenchantedPower>? RemoveFromUnregisteredLocked(ThingsDisenchantedPower target)
    {
        WeakReference<ThingsDisenchantedPower>? found = null;
        for (int i = UnregisteredInstances.Count - 1; i >= 0; i--)
        {
            WeakReference<ThingsDisenchantedPower> weakRef = UnregisteredInstances[i];
            if (!weakRef.TryGetTarget(out ThingsDisenchantedPower? item))
            {
                SwapPop(UnregisteredInstances, i);
                continue;
            }
            if (ReferenceEquals(item, target))
            {
                found = weakRef;
                SwapPop(UnregisteredInstances, i);
            }
        }

        Volatile.Write(ref _unregisteredCount, UnregisteredInstances.Count);
        return found;
    }

    private static void AddToCombatTrackerLocked(
        ICombatState combatState,
        ThingsDisenchantedPower instance,
        WeakReference<ThingsDisenchantedPower> weakRef)
    {
        CombatTracker tracker = CombatTrackers.GetOrCreateValue(combatState);
        lock (tracker)
        {
            List<WeakReference<ThingsDisenchantedPower>> list = tracker.Instances;
            for (int i = 0; i < list.Count; i++)
            {
                if (list[i].TryGetTarget(out ThingsDisenchantedPower? existing) && ReferenceEquals(existing, instance))
                {
                    instance._registeredCombatState = combatState;
                    return;
                }
            }
            list.Add(weakRef);
            instance._registeredCombatState = combatState;
            Volatile.Write(ref tracker.Count, list.Count);
        }
    }

    private static void RemoveFromCombatTrackerLocked(ICombatState combatState, ThingsDisenchantedPower target)
    {
        if (!CombatTrackers.TryGetValue(combatState, out CombatTracker? tracker))
            return;

        lock (tracker)
        {
            List<WeakReference<ThingsDisenchantedPower>> list = tracker.Instances;
            for (int i = list.Count - 1; i >= 0; i--)
            {
                if (!list[i].TryGetTarget(out ThingsDisenchantedPower? existing) || ReferenceEquals(existing, target))
                {
                    SwapPop(list, i);
                }
            }
            Volatile.Write(ref tracker.Count, list.Count);
        }
    }

    private static void SwapPop(List<WeakReference<ThingsDisenchantedPower>> list, int index)
    {
        int last = list.Count - 1;
        if (index != last)
        {
            list[index] = list[last];
        }
        list.RemoveAt(last);
    }

    private static bool ContainsPowerReference(IReadOnlyList<PowerModel> powers, ThingsDisenchantedPower target)
    {
        for (int i = 0; i < powers.Count; i++)
        {
            if (ReferenceEquals(powers[i], target))
                return true;
        }

        return false;
    }

    protected override Task OnCreatureDeathAsync(
        PlayerChoiceContext choiceContext,
        Creature creature,
        CardModel? source,
        bool wasRemovalPrevented,
        float deathAnimLength)
    {
        if (creature == Owner && !wasRemovalPrevented)
        {
            RefreshCombatUi(Owner);
        }

        return Task.CompletedTask;
    }

    private static void RefreshCombatUi(Creature? referenceCreature)
    {
        if (referenceCreature == null ||
            CombatManager.Instance.IsOverOrEnding ||
            ExternalCombatSimulationGuard.IsActive(referenceCreature))
        {
            return;
        }

        ICombatState? combatState = referenceCreature.CombatState;
        if (combatState == null)
            return;

        IReadOnlyList<Creature> enemies = combatState.Enemies;
        for (int i = 0; i < enemies.Count; i++)
        {
            Creature enemy = enemies[i];
            if (enemy.IsAlive && enemy.IsMonster)
            {
                Sts2VersionSeam.RefreshMonsterIntentsUi(enemy);
            }
        }

        IReadOnlyList<Player> players = combatState.Players;
        for (int i = 0; i < players.Count; i++)
        {
            Player player = players[i];
            player.PlayerCombatState?.RecalculateCardValues();

            if (Sts2VersionSeam.GetCreatureNode(player.Creature) is { OrbManager: { } orbManager } &&
                GodotObject.IsInstanceValid(orbManager))
            {
                orbManager.UpdateVisuals(OrbEvokeType.None);
            }
        }
    }
}
