using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using System.Runtime.CompilerServices;
using System.Threading.Tasks;
using Godot;
using HarmonyLib;
using MegaCrit.Sts2.Core.Combat;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Creatures;
using MegaCrit.Sts2.Core.Entities.Players;
using MegaCrit.Sts2.Core.Entities.Potions;
using MegaCrit.Sts2.Core.Factories;
using MegaCrit.Sts2.Core.Helpers;
using MegaCrit.Sts2.Core.Logging;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Models.Potions;
using MegaCrit.Sts2.Core.Nodes.Combat;
using MegaCrit.Sts2.Core.Nodes.Rooms;
using MegaCrit.Sts2.Core.Random;
using MegaCrit.Sts2.Core.Rooms;
using MegaCrit.Sts2.Core.Runs;
using STS2_Things.Compatibility;
using STS2_Things.Monsters;
using STS2_Things.Platform;
using STS2_Things.Visuals;

namespace STS2_Things.Features.JourneyProps;

public interface IJourneyPropVisualTarget
{
    NCreature? CreatureProxy { get; }
    void SetTargetedByIndicator(bool targeted);
    void OnPropDamaged(int unblockedDamage);
    void OnPropBroken(ThingsFloorPickupInstance? spawnedPickup);
}

public sealed class ThingsPropInstance
{
    public required int SlotIndex { get; init; }
    public required uint ReservedCombatId { get; init; }
    public required ThingsJourneyPropSpec Spec { get; init; }
    public required Creature ShadowCreature { get; init; }
    public required ThingsCombatPropMonster PropMonster { get; init; }
    public required uint DropRngSeed { get; init; }
    public bool IsBroken { get; set; }
    public ulong? BreakerNetId { get; set; }
    public WeakReference<NCreature>? BoundCreatureNode { get; set; }
    public WeakReference<NJourneyPropNode>? BoundPropNode { get; set; }
    public WeakReference<IJourneyPropVisualTarget>? BoundVisualTarget { get; set; }

    public bool IsParallelTrainCar => Spec.IsParallelTrainCar;
    public int ParallelCarIndex => Spec.ParallelCarIndex;
    public bool IsActiveParallelTarget => !IsParallelTrainCar || PropMonster.IsActiveTarget;
}

public sealed class ThingsFloorPickupInstance
{
    public required int PickupId { get; init; }
    public required int SourcePropSlotIndex { get; init; }
    public required JourneyFloorPickupKind Kind { get; init; }
    public PotionModel? CanonicalPotion { get; init; }
    public int GoldAmount { get; init; }
    public ulong? PreferredRecipientNetId { get; init; }
    public bool IsConsumed { get; set; }
    public WeakReference<NJourneyFloorPickupNode>? BoundPickupNode { get; set; }
}

public sealed class ThingsJourneyPropCombatSession
{
    public const uint FirstReservedCombatId = 56u;
    public const uint MaxReservedCombatId = 63u;

    private readonly List<ThingsPropInstance> _props = new();
    private readonly Dictionary<uint, ThingsPropInstance> _propsByCombatId = new();
    private readonly Dictionary<Creature, ThingsPropInstance> _propsByCreature = new(ReferenceEqualityComparer.Instance);
    private readonly List<ThingsFloorPickupInstance> _pickups = new();
    private readonly Dictionary<int, ThingsFloorPickupInstance> _pickupsById = new();

    private int _nextPickupId = 1;
    private uint _nextReservedCombatId = FirstReservedCombatId;
    private bool _victoryGoldCollected;

    private int _activeParallelCarIndex = -1;
    private int _parallelSwitchCooldownTurns;
    private int _parallelSwitchSequenceCount;
    private bool _brokenDuringCurrentEnemyTurn;

    public CombatState CombatState { get; }
    public JourneyPropSceneKind SceneKind { get; }
    public uint SessionSeed { get; }

    public IReadOnlyList<ThingsPropInstance> Props => _props;
    public IReadOnlyList<ThingsFloorPickupInstance> Pickups => _pickups;

    public bool IsParallelTrainSession =>
        SceneKind == JourneyPropSceneKind.TrainParallelForest || _props.Any(static p => p.IsParallelTrainCar);

    public int ActiveParallelCarIndex => _activeParallelCarIndex;
    public int ParallelSwitchCooldownTurns => _parallelSwitchCooldownTurns;
    public bool IsSwitchingParallelCar => IsParallelTrainSession && _parallelSwitchCooldownTurns > 0;
    public bool HasUndamagedParallelCar => _props.Any(static p => p.IsParallelTrainCar && !p.IsBroken);

    public ThingsPropInstance? ActiveParallelCarProp
    {
        get
        {
            if (!IsParallelTrainSession || _activeParallelCarIndex < 0 || _parallelSwitchCooldownTurns > 0)
                return null;

            for (int i = 0; i < _props.Count; i++)
            {
                ThingsPropInstance p = _props[i];
                if (p.IsParallelTrainCar &&
                    p.ParallelCarIndex == _activeParallelCarIndex &&
                    !p.IsBroken &&
                    p.PropMonster.IsActiveTarget)
                {
                    return p;
                }
            }
            return null;
        }
    }

    public event Action<ThingsPropInstance, int>? PropDamaged;
    public event Action<ThingsPropInstance, ThingsFloorPickupInstance?>? PropBroken;
    public event Action<ThingsFloorPickupInstance, Player>? PickupConsumed;

    public event Action<ThingsPropInstance>? ParallelCarAiming;
    public event Action<ThingsPropInstance, int, int>? ParallelCarShotFired;
    public event Action<ThingsPropInstance, ThingsFloorPickupInstance?, int>? ParallelCarWrecked;
    public event Action<int, ThingsPropInstance>? ParallelCarSwitched;

    internal ThingsJourneyPropCombatSession(CombatState combatState, JourneyPropSceneKind sceneKind, uint sessionSeed)
    {
        CombatState = combatState;
        SceneKind = sceneKind;
        SessionSeed = sessionSeed;
    }

    internal ThingsPropInstance AddProp(ThingsJourneyPropSpec spec, int hp, uint dropSeed)
    {
        uint combatId = _nextReservedCombatId++;
        if (combatId > MaxReservedCombatId)
            throw new InvalidOperationException("Exceeded reserved combat ID range (56..63) for Journey combat props.");

        var propMonster = (ThingsCombatPropMonster)ModelDb.Monster<ThingsCombatPropMonster>().ToMutable();
        propMonster.ConfigureProp(spec);

        var shadow = new Creature(propMonster, CombatSide.Enemy, null)
        {
            CombatState = CombatState,
            CombatId = combatId,
        };
        shadow.SetMaxHpInternal(hp);
        shadow.SetCurrentHpInternal(hp);

        var instance = new ThingsPropInstance
        {
            SlotIndex = _props.Count,
            ReservedCombatId = combatId,
            Spec = spec,
            ShadowCreature = shadow,
            PropMonster = propMonster,
            DropRngSeed = dropSeed,
        };

        _props.Add(instance);
        _propsByCombatId[combatId] = instance;
        _propsByCreature[shadow] = instance;
        return instance;
    }

    public bool TryGetPropByCombatId(uint combatId, out ThingsPropInstance? prop) =>
        _propsByCombatId.TryGetValue(combatId, out prop);

    public bool TryGetPropByCreature(Creature? creature, out ThingsPropInstance? prop)
    {
        if (creature == null)
        {
            prop = null;
            return false;
        }
        return _propsByCreature.TryGetValue(creature, out prop);
    }

    public bool TryGetPickup(int pickupId, out ThingsFloorPickupInstance? pickup) =>
        _pickupsById.TryGetValue(pickupId, out pickup);

    public ThingsPropInstance? FindParallelCarProp(int carIndex)
    {
        for (int i = 0; i < _props.Count; i++)
        {
            if (_props[i].IsParallelTrainCar && _props[i].ParallelCarIndex == carIndex)
                return _props[i];
        }
        return null;
    }

    internal void InitializeParallelConsistState(int initialCarIndex)
    {
        _activeParallelCarIndex = initialCarIndex;
        _parallelSwitchCooldownTurns = 0;
        _parallelSwitchSequenceCount = 0;
        _brokenDuringCurrentEnemyTurn = false;

        for (int i = 0; i < _props.Count; i++)
        {
            ThingsPropInstance p = _props[i];
            if (!p.IsParallelTrainCar)
                continue;

            p.PropMonster.SetActiveTarget(p.ParallelCarIndex == initialCarIndex);
            p.PropMonster.InitializeParallelTrainMoveState();
        }
    }

    internal void NotifyParallelCarAiming(ThingsPropInstance prop)
    {
        ParallelCarAiming?.Invoke(prop);
    }

    internal void NotifyParallelCarShotFired(ThingsPropInstance prop, int shotIndex, int totalShots)
    {
        ParallelCarShotFired?.Invoke(prop, shotIndex, totalShots);
    }

    internal void OnPlayerTurnStarted()
    {
        _brokenDuringCurrentEnemyTurn = false;
        if (!IsParallelTrainSession)
            return;

        ThingsPropInstance? activeProp = ActiveParallelCarProp;
        if (activeProp?.BoundCreatureNode != null &&
            activeProp.BoundCreatureNode.TryGetTarget(out NCreature? creatureNode) &&
            GodotObject.IsInstanceValid(creatureNode))
        {
            TaskHelper.RunSafely(creatureNode.RefreshIntents());
        }
    }

    /// <summary>
    /// Executes the active parallel train carriage's automatic machine-gun volley during the enemy turn,
    /// or ticks the 1–2 turn cooldown after a carriage is wrecked and shifts the consist to the next
    /// undamaged armed carriage.
    /// </summary>
    public async Task ExecuteParallelTrainEnemyTurnAsync()
    {
        if (!IsParallelTrainSession)
            return;

        if (!CombatManager.Instance.IsInProgress || CombatManager.Instance.IsEnding)
            return;

        if (!CombatState.PlayerCreatures.Any(static c => c.IsAlive))
            return;

        ThingsPropInstance? activeProp = ActiveParallelCarProp;
        if (activeProp != null && !activeProp.IsBroken && activeProp.ShadowCreature.IsAlive)
        {
            if (ThingsCombatPropMonster.IsPeacefulTicketInspection(CombatState))
                return;

            if (activeProp.BoundCreatureNode != null &&
                activeProp.BoundCreatureNode.TryGetTarget(out NCreature? creatureNode) &&
                GodotObject.IsInstanceValid(creatureNode))
            {
                await creatureNode.PerformIntent();
            }

            await activeProp.PropMonster.PerformParallelVolleyAsync(CombatState);
            return;
        }

        if (_brokenDuringCurrentEnemyTurn)
        {
            _brokenDuringCurrentEnemyTurn = false;
            return;
        }

        if (_parallelSwitchCooldownTurns > 0)
        {
            _parallelSwitchCooldownTurns--;
            if (_parallelSwitchCooldownTurns == 0 && HasUndamagedParallelCar)
            {
                ThingsPropInstance? nextProp = SelectNextUndamagedParallelCar();
                if (nextProp != null)
                {
                    _activeParallelCarIndex = nextProp.ParallelCarIndex;
                    nextProp.PropMonster.SetActiveTarget(true);
                    ParallelCarSwitched?.Invoke(_activeParallelCarIndex, nextProp);
                }
            }
        }
    }

    private ThingsPropInstance? SelectNextUndamagedParallelCar()
    {
        List<ThingsPropInstance> undamaged = _props
            .Where(static p => p.IsParallelTrainCar && !p.IsBroken && p.ShadowCreature.IsAlive)
            .ToList();
        if (undamaged.Count == 0)
            return null;

        // Prefer undamaged carriages 1–2 slots away so the consist visibly slides past the wrecked car!
        List<ThingsPropInstance> nearby = undamaged
            .Where(p => Math.Abs(p.ParallelCarIndex - _activeParallelCarIndex) is >= 1 and <= 2)
            .ToList();
        List<ThingsPropInstance> pool = nearby.Count > 0 ? nearby : undamaged;

        var rng = new Rng(ThingsJourneyPropRegistry.MixHash(
            SessionSeed,
            (uint)(0x5F356495u ^ ((uint)(_parallelSwitchSequenceCount + 1) * 0x85EBCA6Bu))));
        return pool[rng.NextInt(0, pool.Count)];
    }

    internal void NotifyDamaged(ThingsPropInstance prop, int unblockedDamage)
    {
        if (unblockedDamage <= 0)
            return;

        if (prop.BoundVisualTarget != null &&
            prop.BoundVisualTarget.TryGetTarget(out IJourneyPropVisualTarget? visualTarget) &&
            visualTarget is GodotObject targetObj &&
            GodotObject.IsInstanceValid(targetObj))
        {
            visualTarget.OnPropDamaged(unblockedDamage);
        }
        else if (prop.BoundPropNode != null &&
                 prop.BoundPropNode.TryGetTarget(out NJourneyPropNode? node) &&
                 GodotObject.IsInstanceValid(node))
        {
            node.OnPropDamaged(unblockedDamage);
        }

        PropDamaged?.Invoke(prop, unblockedDamage);
    }

    internal ThingsFloorPickupInstance? BreakPropDeterministically(ThingsPropInstance prop, Creature? dealer)
    {
        if (prop.IsBroken)
            return null;

        prop.IsBroken = true;
        prop.PropMonster.MarkBroken();
        Player? killer = dealer?.Player ?? dealer?.PetOwner;
        prop.BreakerNetId = killer?.NetId ?? CombatState.Players.FirstOrDefault()?.NetId;

        if (prop.IsParallelTrainCar)
        {
            _parallelSwitchSequenceCount++;
            if (HasUndamagedParallelCar)
            {
                var switchRng = new Rng(ThingsJourneyPropRegistry.MixHash(
                    SessionSeed,
                    (uint)(0x6C8E9CF5u ^ ((uint)_parallelSwitchSequenceCount * 0x9E3779B9u))));
                _parallelSwitchCooldownTurns = switchRng.NextInt(1, 3); // 1 or 2 turns!
            }
            else
            {
                _parallelSwitchCooldownTurns = 0;
            }

            if (CombatState.CurrentSide == CombatSide.Enemy)
                _brokenDuringCurrentEnemyTurn = true;
        }

        ThingsFloorPickupInstance? spawnedPickup = CreatePickupForBrokenProp(prop, killer);
        if (spawnedPickup != null)
        {
            _pickups.Add(spawnedPickup);
            _pickupsById[spawnedPickup.PickupId] = spawnedPickup;
        }

        if (prop.BoundVisualTarget != null &&
            prop.BoundVisualTarget.TryGetTarget(out IJourneyPropVisualTarget? visualTarget) &&
            visualTarget is GodotObject targetObj &&
            GodotObject.IsInstanceValid(targetObj))
        {
            visualTarget.OnPropBroken(spawnedPickup);
        }
        else if (prop.BoundPropNode != null &&
                 prop.BoundPropNode.TryGetTarget(out NJourneyPropNode? node) &&
                 GodotObject.IsInstanceValid(node))
        {
            node.OnPropBroken(spawnedPickup);
        }

        PropBroken?.Invoke(prop, spawnedPickup);
        if (prop.IsParallelTrainCar)
            ParallelCarWrecked?.Invoke(prop, spawnedPickup, _parallelSwitchCooldownTurns);

        return spawnedPickup;
    }

    internal void NotifyPickupConsumed(ThingsFloorPickupInstance pickup, Player actor)
    {
        if (pickup.BoundPickupNode != null &&
            pickup.BoundPickupNode.TryGetTarget(out NJourneyFloorPickupNode? node) &&
            GodotObject.IsInstanceValid(node))
        {
            node.PlayCollectedAndRemove();
        }

        PickupConsumed?.Invoke(pickup, actor);
    }

    internal async Task CollectRemainingGoldOnVictoryAsync()
    {
        if (_victoryGoldCollected)
            return;
        _victoryGoldCollected = true;

        foreach (ThingsFloorPickupInstance pickup in _pickups)
        {
            if (pickup.IsConsumed || pickup.Kind != JourneyFloorPickupKind.GoldPouch || pickup.GoldAmount <= 0)
                continue;

            Player? recipient = null;
            if (pickup.PreferredRecipientNetId.HasValue)
            {
                recipient = CombatState.Players.FirstOrDefault(p => p.NetId == pickup.PreferredRecipientNetId.Value);
            }
            recipient ??= CombatState.Players.FirstOrDefault();
            if (recipient == null)
                continue;

            pickup.IsConsumed = true;
            NotifyPickupConsumed(pickup, recipient);
            await PlayerCmd.GainGold(pickup.GoldAmount, recipient);
        }
    }

    private ThingsFloorPickupInstance? CreatePickupForBrokenProp(ThingsPropInstance prop, Player? breaker)
    {
        var rng = new Rng(prop.DropRngSeed);
        ThingsJourneyPropSpec spec = prop.Spec;
        JourneyFloorPickupKind dropKind = spec.GuaranteedDrop;
        int goldAmount = 0;

        if (dropKind == JourneyFloorPickupKind.None)
        {
            if (spec.AmbientSurpriseGoldChance > 0f && rng.NextFloat() < spec.AmbientSurpriseGoldChance)
            {
                dropKind = JourneyFloorPickupKind.GoldPouch;
                goldAmount = rng.NextInt(ThingsJourneyPropCatalog.AmbientSurpriseGoldMin, ThingsJourneyPropCatalog.AmbientSurpriseGoldMax + 1);
            }
            else
            {
                return null;
            }
        }
        else if (dropKind == JourneyFloorPickupKind.GoldPouch)
        {
            goldAmount = rng.NextInt(ThingsJourneyPropCatalog.FunctionalGoldMin, ThingsJourneyPropCatalog.FunctionalGoldMax + 1);
        }

        PotionModel? canonicalPotion = null;
        if (dropKind == JourneyFloorPickupKind.RandomPotion)
        {
            Player? poolPlayer = breaker ?? CombatState.Players.FirstOrDefault();
            if (poolPlayer == null)
                return null;

            canonicalPotion = RollCombatFloorPotion(poolPlayer, rng);
            if (canonicalPotion == null)
                return null;
        }

        return new ThingsFloorPickupInstance
        {
            PickupId = _nextPickupId++,
            SourcePropSlotIndex = prop.SlotIndex,
            Kind = dropKind,
            CanonicalPotion = canonicalPotion,
            GoldAmount = goldAmount,
            PreferredRecipientNetId = prop.BreakerNetId,
        };
    }

    private static PotionModel? RollCombatFloorPotion(Player player, Rng rng)
    {
        PotionModel? rolled = null;
        try
        {
            List<PotionModel> blacklist = PotionFactory.GetPotionOptions(player)
                .Where(p => p.Usage == PotionUsage.Automatic || p is FoulPotion)
                .ToList();
            rolled = PotionFactory.CreateRandomPotionInCombat(player, rng, blacklist);
        }
        catch (Exception ex)
        {
            Log.Warn($"STS2_Things: failed to roll floor combat potion via PotionFactory ({ex.Message}); falling back to unlocked combat potions.");
        }

        if (rolled != null)
            return rolled;

        List<PotionModel> fallback = PotionFactory.GetPotionOptions(player)
            .Where(p => p.CanBeGeneratedInCombat && p.Usage != PotionUsage.Automatic && p is not FoulPotion)
            .ToList();
        return fallback.Count > 0 ? rng.NextItem(fallback) : null;
    }
}

/// <summary>
/// Manages per-combat destructible Journey prop sessions cleanly outside <c>CombatState.Enemies</c>.
/// Uses strictly derived local <see cref="Rng"/> seeds so vanilla RNG streams are never shifted.
/// </summary>
public static class ThingsJourneyPropRegistry
{
    private enum BackgroundSceneRole
    {
        None = 0,
        Corridor = 1,
        Train = 2,
        SunAndMoon = 3,
    }

    private static readonly ConditionalWeakTable<CombatState, ThingsJourneyPropCombatSession> Sessions = new();
    private static readonly ConditionalWeakTable<Creature, ThingsJourneyPropCombatSession> SessionByPropCreature = new();

    private static readonly FieldInfo? EncounterBackgroundAssetsField =
        AccessTools.Field(typeof(EncounterModel), "_backgroundAssets");

    private static readonly MethodInfo? EncounterGetBackgroundAssetsMethod =
        AccessTools.Method(typeof(EncounterModel), "GetBackgroundAssets", [typeof(ActModel), typeof(Rng)]);

    private static readonly Dictionary<string, BackgroundSceneRole> SceneRoleCache = new(StringComparer.OrdinalIgnoreCase);
    private static readonly Dictionary<string, JourneyPropSceneKind> LayerKindCache = new(StringComparer.OrdinalIgnoreCase);

    public static bool IsPropCreature(Creature? creature) =>
        creature?.Monster is ThingsCombatPropMonster;

    public static bool TryGetSession(ICombatState? combatState, out ThingsJourneyPropCombatSession? session)
    {
        if (combatState is CombatState concrete && Sessions.TryGetValue(concrete, out session))
            return true;

        session = null;
        return false;
    }

    public static bool TryGetProp(Creature? creature, out ThingsJourneyPropCombatSession? session, out ThingsPropInstance? prop)
    {
        if (creature != null &&
            SessionByPropCreature.TryGetValue(creature, out session) &&
            session.TryGetPropByCreature(creature, out prop))
        {
            return true;
        }

        session = null;
        prop = null;
        return false;
    }

    public static Creature? TryGetPropCreatureByCombatId(ICombatState? combatState, uint? combatId)
    {
        if (!combatId.HasValue ||
            combatId.Value < ThingsJourneyPropCombatSession.FirstReservedCombatId ||
            combatId.Value > ThingsJourneyPropCombatSession.MaxReservedCombatId)
        {
            return null;
        }

        return TryGetSession(combatState, out ThingsJourneyPropCombatSession? session) &&
            session!.TryGetPropByCombatId(combatId.Value, out ThingsPropInstance? prop)
            ? prop!.ShadowCreature
            : null;
    }

    public static NCreature? TryGetPropCreatureNode(Creature? creature)
    {
        if (!TryGetProp(creature, out _, out ThingsPropInstance? prop) || prop?.BoundCreatureNode == null)
            return null;

        if (prop.BoundCreatureNode.TryGetTarget(out NCreature? node) && GodotObject.IsInstanceValid(node))
            return node;

        return null;
    }

    public static IEnumerable<NCreature> EnumerateLivePropNodes(ICombatState? combatState)
    {
        if (!TryGetSession(combatState, out ThingsJourneyPropCombatSession? session) || session == null)
            yield break;

        foreach (ThingsPropInstance prop in session.Props)
        {
            if (prop.IsBroken || !prop.ShadowCreature.IsAlive || !prop.IsActiveParallelTarget || prop.BoundCreatureNode == null)
                continue;

            if (prop.BoundCreatureNode.TryGetTarget(out NCreature? node) && GodotObject.IsInstanceValid(node))
                yield return node;
        }
    }

    public static IEnumerable<NCreature> EnumerateAllPropNodes(ICombatState? combatState)
    {
        if (!TryGetSession(combatState, out ThingsJourneyPropCombatSession? session) || session == null)
            yield break;

        foreach (ThingsPropInstance prop in session.Props)
        {
            if (prop.BoundCreatureNode == null)
                continue;

            if (prop.BoundCreatureNode.TryGetTarget(out NCreature? node) && GodotObject.IsInstanceValid(node))
                yield return node;
        }
    }

    /// <summary>
    /// Deterministically initializes the Journey combat prop session during non-visual combat setup
    /// (<see cref="CombatManager.SetUpCombat"/>), completely independent of local viewport resolution,
    /// creature hitboxes, or <see cref="NJourneyPropLayer"/> frame timing.
    /// Guarantees every multiplayer peer agrees 1:1 on reserved CombatIds (56..63), specs, HP, and drops.
    /// </summary>
    public static ThingsJourneyPropCombatSession? EnsureSessionForCombatSetup(CombatState? combatState)
    {
        if (combatState == null || !STS2_Things.Config.ThingsModConfig.JourneyCombatPropsEnabled)
            return null;

        if (Sessions.TryGetValue(combatState, out ThingsJourneyPropCombatSession? existing))
            return existing;

        if (!TryResolveSceneKindForCombat(combatState, out JourneyPropSceneKind sceneKind))
            return null;

        return GetOrCreateSession(combatState, sceneKind, forcedSpecs: null);
    }

    public static bool TryResolveSceneKindForCombat(CombatState? combatState, out JourneyPropSceneKind sceneKind)
    {
        sceneKind = default;
        EncounterModel? encounter = combatState?.Encounter;
        if (encounter == null)
            return false;

        BackgroundAssets? bgAssets = ResolveDeterministicBackgroundAssets(encounter, combatState!.RunState);
        if (bgAssets != null)
        {
            if (TryResolveSceneKindFromBackgroundAssets(bgAssets, out sceneKind))
                return true;

            // Non-Journey background explicitly resolved -> do not fall back.
            return false;
        }

        return TryResolveSceneKindFromEncounterEntry(encounter.Id.Entry, null, out sceneKind);
    }

    private static BackgroundAssets? ResolveDeterministicBackgroundAssets(EncounterModel encounter, IRunState? runState)
    {
        if (EncounterBackgroundAssetsField?.GetValue(encounter) is BackgroundAssets cached)
            return cached;

        if (EncounterGetBackgroundAssetsMethod == null || runState == null)
            return null;

        try
        {
            ActModel? act = runState.Act;
            if (act == null || runState.Rng == null)
                return null;

            Rng bgRng = NCombatRoom.GenerateBackgroundRngForCurrentPoint(runState);
            return EncounterGetBackgroundAssetsMethod.Invoke(encounter, [act, bgRng]) as BackgroundAssets;
        }
        catch (Exception ex)
        {
            Log.Warn($"STS2_Things: could not deterministically resolve BackgroundAssets for '{encounter.Id.Entry}' ({ex.Message}).");
            return null;
        }
    }

    private static bool TryResolveSceneKindFromBackgroundAssets(BackgroundAssets bgAssets, out JourneyPropSceneKind sceneKind)
    {
        sceneKind = default;
        string scenePath = bgAssets.BackgroundScenePath ?? string.Empty;
        if (string.IsNullOrEmpty(scenePath))
            return false;

        BackgroundSceneRole role = GetBackgroundSceneRole(scenePath);
        if (role == BackgroundSceneRole.None)
            return false;

        if (role == BackgroundSceneRole.SunAndMoon)
        {
            sceneKind = JourneyPropSceneKind.SunAndMoonRuinedTrain;
            return true;
        }

        string? primaryLayerPath = bgAssets.BgLayers.Count > 0 ? bgAssets.BgLayers[0] : null;
        if (!string.IsNullOrEmpty(primaryLayerPath))
        {
            if (LayerKindCache.TryGetValue(primaryLayerPath, out JourneyPropSceneKind cachedKind))
            {
                sceneKind = cachedKind;
                return true;
            }

            JourneyPropSceneKind resolved = ResolveKindForRoleAndLayer(role, scenePath, primaryLayerPath);
            LayerKindCache[primaryLayerPath] = resolved;
            sceneKind = resolved;
            return true;
        }

        sceneKind = ResolveKindFromPathString(role, scenePath);
        return true;
    }

    private static BackgroundSceneRole GetBackgroundSceneRole(string scenePath)
    {
        if (SceneRoleCache.TryGetValue(scenePath, out BackgroundSceneRole cached))
            return cached;

        BackgroundSceneRole role = BackgroundSceneRole.None;
        if (scenePath.Contains("things_sun_and_moon_boss_encounter", StringComparison.OrdinalIgnoreCase))
        {
            role = BackgroundSceneRole.SunAndMoon;
        }
        else if (scenePath.Contains("/journey_train_", StringComparison.OrdinalIgnoreCase))
        {
            role = BackgroundSceneRole.Train;
        }
        else if (scenePath.Contains("/journey_corridor", StringComparison.OrdinalIgnoreCase) ||
                 scenePath.Contains("/journey_architect_gate", StringComparison.OrdinalIgnoreCase))
        {
            role = BackgroundSceneRole.Corridor;
        }
        else if (ResourceLoader.Exists(scenePath))
        {
            try
            {
                string[] deps = ResourceLoader.GetDependencies(scenePath);
                for (int i = 0; i < deps.Length; i++)
                {
                    string dep = deps[i];
                    if (dep.Contains("NSunAndMoonBossBackground.cs", StringComparison.OrdinalIgnoreCase))
                    {
                        role = BackgroundSceneRole.SunAndMoon;
                        break;
                    }
                    if (dep.Contains("NJourneyTrainBackground.cs", StringComparison.OrdinalIgnoreCase))
                    {
                        role = BackgroundSceneRole.Train;
                        break;
                    }
                    if (dep.Contains("NJourneyCorridorBackground.cs", StringComparison.OrdinalIgnoreCase))
                    {
                        role = BackgroundSceneRole.Corridor;
                        break;
                    }
                }
            }
            catch (Exception)
            {
                // Fall through to deterministic path fallback below if dependency inspection is unavailable.
            }
        }

        if (role == BackgroundSceneRole.None &&
            TryResolveSceneKindFromEncounterEntry(scenePath, null, out JourneyPropSceneKind fallbackKind))
        {
            role = fallbackKind switch
            {
                JourneyPropSceneKind.SunAndMoonRuinedTrain => BackgroundSceneRole.SunAndMoon,
                JourneyPropSceneKind.TrainIntact
                    or JourneyPropSceneKind.TrainRuined
                    or JourneyPropSceneKind.TrainParallelForest => BackgroundSceneRole.Train,
                _ => BackgroundSceneRole.Corridor,
            };
        }

        SceneRoleCache[scenePath] = role;
        return role;
    }

    private static JourneyPropSceneKind ResolveKindForRoleAndLayer(
        BackgroundSceneRole role,
        string scenePath,
        string primaryLayerPath)
    {
        if (scenePath.Contains("things_foghorn_signalman_encounter", StringComparison.OrdinalIgnoreCase))
            return JourneyPropSceneKind.TrainRuined;

        if (ResourceLoader.Exists(primaryLayerPath))
        {
            try
            {
                bool sawRuined = false;
                bool sawWorn = false;
                bool sawIntact = false;
                bool sawParallelForest = false;

                string[] deps = ResourceLoader.GetDependencies(primaryLayerPath);
                for (int i = 0; i < deps.Length; i++)
                {
                    string dep = deps[i];
                    if (role == BackgroundSceneRole.Train)
                    {
                        if (dep.Contains("journey_train_parallel_forest", StringComparison.OrdinalIgnoreCase) ||
                            dep.Contains("train_parallel_forest_backdrop", StringComparison.OrdinalIgnoreCase))
                        {
                            sawParallelForest = true;
                        }
                        else if (dep.Contains("journey_train_ruined", StringComparison.OrdinalIgnoreCase) ||
                                 dep.Contains("journey_train_snow_forest_ruined", StringComparison.OrdinalIgnoreCase) ||
                                 dep.Contains("journey_train_open_deck", StringComparison.OrdinalIgnoreCase))
                            sawRuined = true;
                        else if (dep.Contains("journey_train_intact", StringComparison.OrdinalIgnoreCase) ||
                                 dep.Contains("journey_train_snow_forest_intact", StringComparison.OrdinalIgnoreCase))
                            sawIntact = true;
                    }
                    else if (role == BackgroundSceneRole.Corridor)
                    {
                        if (dep.Contains("journey_corridor_ruined", StringComparison.OrdinalIgnoreCase))
                            sawRuined = true;
                        else if (dep.Contains("journey_corridor_worn", StringComparison.OrdinalIgnoreCase))
                            sawWorn = true;
                        else if (dep.Contains("journey_corridor_01", StringComparison.OrdinalIgnoreCase) ||
                                 dep.Contains("journey_corridor_02", StringComparison.OrdinalIgnoreCase) ||
                                 dep.Contains("journey_architect_gate", StringComparison.OrdinalIgnoreCase))
                            sawIntact = true;
                    }
                }

                if (role == BackgroundSceneRole.Train)
                {
                    if (sawParallelForest)
                        return JourneyPropSceneKind.TrainParallelForest;
                    if (sawRuined)
                        return JourneyPropSceneKind.TrainRuined;
                    if (sawIntact)
                        return JourneyPropSceneKind.TrainIntact;
                }
                else if (role == BackgroundSceneRole.Corridor)
                {
                    if (sawRuined)
                        return JourneyPropSceneKind.CorridorRuined;
                    if (sawWorn)
                        return JourneyPropSceneKind.CorridorWorn;
                    if (sawIntact)
                        return JourneyPropSceneKind.CorridorIntact;
                }
            }
            catch (Exception)
            {
                // Fall through to deterministic path/encounter fallback below.
            }
        }

        if (TryResolveSceneKindFromEncounterEntry(scenePath, primaryLayerPath, out JourneyPropSceneKind fromEntry))
            return fromEntry;

        return ResolveKindFromPathString(role, primaryLayerPath + "|" + scenePath);
    }

    private static JourneyPropSceneKind ResolveKindFromPathString(BackgroundSceneRole role, string text)
    {
        if (role == BackgroundSceneRole.SunAndMoon)
            return JourneyPropSceneKind.SunAndMoonRuinedTrain;

        if (role == BackgroundSceneRole.Train)
        {
            if (text.Contains("parallel_forest", StringComparison.OrdinalIgnoreCase))
                return JourneyPropSceneKind.TrainParallelForest;

            return text.Contains("ruined", StringComparison.OrdinalIgnoreCase)
                ? JourneyPropSceneKind.TrainRuined
                : JourneyPropSceneKind.TrainIntact;
        }

        if (text.Contains("ruined", StringComparison.OrdinalIgnoreCase))
            return JourneyPropSceneKind.CorridorRuined;
        if (text.Contains("worn", StringComparison.OrdinalIgnoreCase))
            return JourneyPropSceneKind.CorridorWorn;
        return JourneyPropSceneKind.CorridorIntact;
    }

    private static bool TryResolveSceneKindFromEncounterEntry(
        string entryOrPath,
        string? primaryLayerPath,
        out JourneyPropSceneKind sceneKind)
    {
        sceneKind = default;
        if (string.IsNullOrEmpty(entryOrPath))
            return false;

        string normalized = entryOrPath.ToLowerInvariant();
        string layer = primaryLayerPath?.ToLowerInvariant() ?? string.Empty;

        if (normalized.Contains("things_sun_and_moon_boss_encounter", StringComparison.Ordinal))
        {
            sceneKind = JourneyPropSceneKind.SunAndMoonRuinedTrain;
            return true;
        }

        if (normalized.Contains("journey_train_parallel_forest", StringComparison.Ordinal) ||
            layer.Contains("journey_train_parallel_forest", StringComparison.Ordinal) ||
            normalized.Contains("things_coalbelly_furnace_encounter", StringComparison.Ordinal) ||
            layer.Contains("_bg_00_c", StringComparison.Ordinal) &&
            (normalized.Contains("things_ticket_inspector_encounter", StringComparison.Ordinal) ||
             normalized.Contains("things_dining_car_waiter_encounter", StringComparison.Ordinal) ||
             normalized.Contains("things_teapot_crab_seagull_encounter", StringComparison.Ordinal)))
        {
            sceneKind = JourneyPropSceneKind.TrainParallelForest;
            return true;
        }

        if (normalized.Contains("things_ticket_inspector_encounter", StringComparison.Ordinal) ||
            normalized.Contains("things_dining_car_waiter_encounter", StringComparison.Ordinal) ||
            normalized.Contains("things_teapot_crab_seagull_encounter", StringComparison.Ordinal) ||
            normalized.Contains("things_brake_fiend_encounter", StringComparison.Ordinal) ||
            normalized.Contains("journey_train_intact", StringComparison.Ordinal) ||
            normalized.Contains("journey_train_snow_forest_intact", StringComparison.Ordinal))
        {
            sceneKind = JourneyPropSceneKind.TrainIntact;
            return true;
        }

        if (normalized.Contains("things_corsair_galleon_encounter", StringComparison.Ordinal) ||
            normalized.Contains("things_foghorn_signalman_encounter", StringComparison.Ordinal) ||
            normalized.Contains("journey_train_ruined", StringComparison.Ordinal) ||
            normalized.Contains("journey_train_snow_forest_ruined", StringComparison.Ordinal))
        {
            sceneKind = JourneyPropSceneKind.TrainRuined;
            return true;
        }

        if (normalized.Contains("things_corridor_mason_encounter", StringComparison.Ordinal))
        {
            sceneKind = layer.Contains("_bg_00_b", StringComparison.Ordinal) || layer.Contains("ruined", StringComparison.Ordinal)
                ? JourneyPropSceneKind.CorridorRuined
                : JourneyPropSceneKind.CorridorWorn;
            return true;
        }

        if (normalized.Contains("things_twin_astrolabe_encounter", StringComparison.Ordinal) ||
            normalized.Contains("things_tetra_construct_weak", StringComparison.Ordinal) ||
            normalized.Contains("things_sun_moon_totems_encounter", StringComparison.Ordinal) ||
            normalized.Contains("things_stained_glass_sparrows_weak", StringComparison.Ordinal) ||
            normalized.Contains("things_arsonist_encounter", StringComparison.Ordinal) ||
            normalized.Contains("things_unframed_portrait_encounter", StringComparison.Ordinal))
        {
            sceneKind = layer.Contains("_bg_00_c", StringComparison.Ordinal) || layer.Contains("worn", StringComparison.Ordinal)
                ? JourneyPropSceneKind.CorridorWorn
                : JourneyPropSceneKind.CorridorIntact;
            return true;
        }

        if (normalized.Contains("things_timewarp_pocketwatch_encounter", StringComparison.Ordinal) ||
            normalized.Contains("things_eclipse_devourer_encounter", StringComparison.Ordinal) ||
            normalized.Contains("things_lantern_snuffer_encounter", StringComparison.Ordinal) ||
            normalized.Contains("things_imagination_beast_boss_encounter", StringComparison.Ordinal) ||
            normalized.Contains("journey_architect_gate", StringComparison.Ordinal))
        {
            sceneKind = JourneyPropSceneKind.CorridorIntact;
            return true;
        }

        if (normalized.Contains("journey_corridor", StringComparison.Ordinal))
        {
            sceneKind = ResolveKindFromPathString(BackgroundSceneRole.Corridor, normalized);
            return true;
        }

        return false;
    }

    public static int ComputeParallelCarHp(int baseHp, int playerCount)
    {
        int clampedExtra = Math.Clamp(playerCount - 1, 0, 7);
        double scale = 1.0 + 0.25 * clampedExtra;
        return Math.Max(1, (int)Math.Round(baseHp * scale));
    }

    public static ThingsJourneyPropCombatSession GetOrCreateSession(
        CombatState combatState,
        JourneyPropSceneKind sceneKind,
        IReadOnlyList<ThingsJourneyPropSpec>? forcedSpecs = null)
    {
        if (Sessions.TryGetValue(combatState, out ThingsJourneyPropCombatSession? existing))
            return existing;

        uint sessionSeed = DeriveSessionSeed(combatState, sceneKind);
        var session = new ThingsJourneyPropCombatSession(combatState, sceneKind, sessionSeed);

        bool isParallelTrain = sceneKind == JourneyPropSceneKind.TrainParallelForest ||
            (forcedSpecs != null && forcedSpecs.Any(static s => s.IsParallelTrainCar));

        List<ThingsJourneyPropSpec> chosenSpecs = forcedSpecs != null
            ? forcedSpecs.Take(6).ToList()
            : (isParallelTrain
                ? ThingsJourneyPropCatalog.ParallelTrainCars.ToList()
                : RollPropSpecs(sceneKind, sessionSeed));

        var rng = new Rng(MixHash(sessionSeed, 0x51A7BEEFu));
        int playerCount = Math.Max(1, MultiplayerCompat.GetEffectivePlayerCount(combatState));
        for (int i = 0; i < chosenSpecs.Count; i++)
        {
            ThingsJourneyPropSpec spec = chosenSpecs[i];
            int baseHp = rng.NextInt(spec.MinHp, spec.MaxHp + 1);
            int hp = spec.IsParallelTrainCar ? ComputeParallelCarHp(baseHp, playerCount) : baseHp;
            uint dropSeed = MixHash(sessionSeed, (uint)(0x7F4A7C15u * (uint)(i + 1)));
            ThingsPropInstance prop = session.AddProp(spec, hp, dropSeed);
            SessionByPropCreature.AddOrUpdate(prop.ShadowCreature, session);
        }

        if (isParallelTrain && session.Props.Any(static p => p.IsParallelTrainCar))
        {
            int[] interiorCandidates = [1, 2, 3, 4];
            List<int> availableInterior = interiorCandidates
                .Where(idx => session.FindParallelCarProp(idx) != null)
                .ToList();
            int initialCarIndex;
            if (availableInterior.Count > 0)
            {
                var startRng = new Rng(MixHash(sessionSeed, 0x3C6EF372u));
                initialCarIndex = availableInterior[startRng.NextInt(0, availableInterior.Count)];
            }
            else
            {
                initialCarIndex = session.Props.First(static p => p.IsParallelTrainCar).ParallelCarIndex;
            }
            session.InitializeParallelConsistState(initialCarIndex);
        }

        Sessions.Add(combatState, session);
        return session;
    }

    public static void BindPropVisual(ThingsPropInstance prop, NJourneyPropNode propNode, NCreature creatureNode)
    {
        prop.BoundPropNode = new WeakReference<NJourneyPropNode>(propNode);
        prop.BoundVisualTarget = new WeakReference<IJourneyPropVisualTarget>(propNode);
        prop.BoundCreatureNode = new WeakReference<NCreature>(creatureNode);
    }

    public static void BindVisualTarget(ThingsPropInstance prop, IJourneyPropVisualTarget visualTarget, NCreature creatureNode)
    {
        prop.BoundVisualTarget = new WeakReference<IJourneyPropVisualTarget>(visualTarget);
        prop.BoundCreatureNode = new WeakReference<NCreature>(creatureNode);
    }

    public static void NotifyParallelTurretAiming(Creature propCreature)
    {
        if (TryGetProp(propCreature, out ThingsJourneyPropCombatSession? session, out ThingsPropInstance? prop) &&
            session != null && prop != null)
        {
            session.NotifyParallelCarAiming(prop);
        }
    }

    public static void NotifyParallelTurretShot(Creature propCreature, int shotIndex, int totalShots)
    {
        if (TryGetProp(propCreature, out ThingsJourneyPropCombatSession? session, out ThingsPropInstance? prop) &&
            session != null && prop != null)
        {
            session.NotifyParallelCarShotFired(prop, shotIndex, totalShots);
        }
    }

    public static Task ExecuteParallelTrainEnemyTurnAsync(ICombatState? combatState)
    {
        if (TryGetSession(combatState, out ThingsJourneyPropCombatSession? session) &&
            session != null &&
            session.IsParallelTrainSession)
        {
            return session.ExecuteParallelTrainEnemyTurnAsync();
        }
        return Task.CompletedTask;
    }

    public static void NotifyPlayerTurnStarted(ICombatState? combatState)
    {
        if (TryGetSession(combatState, out ThingsJourneyPropCombatSession? session) &&
            session != null &&
            session.IsParallelTrainSession)
        {
            session.OnPlayerTurnStarted();
        }
    }

    public static void HandlePropDamaged(Creature propCreature, int unblockedDamage)
    {
        if (ExternalCombatSimulationGuard.IsActive(propCreature))
            return;

        if (TryGetProp(propCreature, out ThingsJourneyPropCombatSession? session, out ThingsPropInstance? prop) &&
            session != null && prop != null)
        {
            session.NotifyDamaged(prop, unblockedDamage);
        }
    }

    public static void HandlePropBroken(Creature propCreature, Creature? dealer)
    {
        if (ExternalCombatSimulationGuard.IsActive(propCreature) || ExternalCombatSimulationGuard.IsActive(dealer))
            return;

        if (TryGetProp(propCreature, out ThingsJourneyPropCombatSession? session, out ThingsPropInstance? prop) &&
            session != null && prop != null)
        {
            session.BreakPropDeterministically(prop, dealer);
        }
    }

    public static Task CollectRemainingGoldOnVictoryAsync(ICombatState? combatState)
    {
        if (TryGetSession(combatState, out ThingsJourneyPropCombatSession? session) && session != null)
            return session.CollectRemainingGoldOnVictoryAsync();
        return Task.CompletedTask;
    }

    /// <summary>
    /// Deterministically selects 1-3 unique props &amp; architectural structures for a combat room
    /// (strongly favoring at least 1 room-matched architectural piece alongside functional/clutter props, max 2 functional).
    /// </summary>
    public static List<ThingsJourneyPropSpec> RollPropSpecs(JourneyPropSceneKind sceneKind, uint seed)
    {
        var rng = new Rng(seed);
        float countRoll = rng.NextFloat();
        int desiredCount = countRoll < 0.14f ? 1 : (countRoll < 0.56f ? 2 : 3);

        var wallPool = ThingsJourneyPropCatalog.GetEligibleProps(sceneKind, wallMountedFilter: true).ToList();
        var archPool = ThingsJourneyPropCatalog.GetEligibleProps(sceneKind, architectureFilter: true, wallMountedFilter: false).ToList();
        var functionalPool = ThingsJourneyPropCatalog.GetEligibleProps(sceneKind, functionalFilter: true).ToList();
        var ambientPool = ThingsJourneyPropCatalog.GetEligibleProps(sceneKind, functionalFilter: false).ToList();
        var chosen = new List<ThingsJourneyPropSpec>(desiredCount);
        int functionalChosen = 0;

        // Rooms with intact gallery wall-mount zones get ~45% chance to feature a hanging Spire painting/tapestry!
        if (desiredCount >= 2 && wallPool.Count > 0 && rng.NextFloat() < 0.45f)
        {
            ThingsJourneyPropSpec wallArt = PickWeighted(wallPool, sceneKind, rng);
            chosen.Add(wallArt);
            wallPool.Remove(wallArt);
            ambientPool.Remove(wallArt);
        }

        // Strongly favor a floor architectural structure (~70%) so rooms feel authentically furnished
        if (chosen.Count < desiredCount && archPool.Count > 0 && rng.NextFloat() < 0.70f)
        {
            ThingsJourneyPropSpec firstArch = PickWeighted(archPool, sceneKind, rng);
            chosen.Add(firstArch);
            archPool.Remove(firstArch);
            functionalPool.Remove(firstArch);
            ambientPool.Remove(firstArch);
            if (firstArch.IsFunctional)
                functionalChosen++;
        }

        while (chosen.Count < desiredCount)
        {
            bool wantFunctional = functionalChosen < 2 &&
                functionalPool.Count > 0 &&
                (ambientPool.Count == 0 || rng.NextFloat() < 0.44f);

            List<ThingsJourneyPropSpec> pool = wantFunctional ? functionalPool : ambientPool;
            if (pool.Count == 0)
                pool = functionalPool.Count > 0 ? functionalPool : ambientPool;
            if (pool.Count == 0)
                break;

            ThingsJourneyPropSpec picked = PickWeighted(pool, sceneKind, rng);
            chosen.Add(picked);
            wallPool.Remove(picked);
            archPool.Remove(picked);
            functionalPool.Remove(picked);
            ambientPool.Remove(picked);
            if (picked.IsFunctional)
                functionalChosen++;
        }

        return chosen;
    }

    public static ThingsJourneyPropSpec? PickDowngradedSpec(
        JourneyPropSceneKind sceneKind,
        JourneyPropSizeTier maxAllowedTier,
        bool preferFunctional,
        HashSet<string> usedIds,
        uint seed,
        bool? wallMountedFilter = null)
    {
        var rng = new Rng(seed);
        List<ThingsJourneyPropSpec> primary = ThingsJourneyPropCatalog
            .GetEligibleProps(sceneKind, functionalFilter: preferFunctional, maxSize: maxAllowedTier, wallMountedFilter: wallMountedFilter)
            .Where(s => !usedIds.Contains(s.Id))
            .ToList();

        if (primary.Count > 0)
            return PickWeighted(primary, sceneKind, rng);

        List<ThingsJourneyPropSpec> fallback = ThingsJourneyPropCatalog
            .GetEligibleProps(sceneKind, functionalFilter: null, maxSize: maxAllowedTier, wallMountedFilter: wallMountedFilter)
            .Where(s => !usedIds.Contains(s.Id))
            .ToList();

        return fallback.Count > 0 ? PickWeighted(fallback, sceneKind, rng) : null;
    }

    private static ThingsJourneyPropSpec PickWeighted(
        IReadOnlyList<ThingsJourneyPropSpec> pool,
        JourneyPropSceneKind sceneKind,
        Rng rng)
    {
        float total = 0f;
        for (int i = 0; i < pool.Count; i++)
            total += MathF.Max(0.01f, pool[i].GetWeightForScene(sceneKind));

        float cursor = rng.NextFloat() * total;
        for (int i = 0; i < pool.Count; i++)
        {
            cursor -= MathF.Max(0.01f, pool[i].GetWeightForScene(sceneKind));
            if (cursor <= 0f)
                return pool[i];
        }

        return pool[^1];
    }

    public static uint DeriveSessionSeed(CombatState combatState, JourneyPropSceneKind sceneKind)
    {
        uint hash = 2166136261u;
        hash = MixString(hash, combatState.RunState?.Rng?.StringSeed ?? "journey_props");
        hash = MixHash(hash, (uint)(combatState.RunState?.CurrentActIndex ?? 0));
        hash = MixHash(hash, (uint)(combatState.RunState?.TotalFloor ?? 0));
        hash = MixString(hash, combatState.Encounter?.Id.Entry ?? "unknown");
        hash = MixHash(hash, (uint)sceneKind);
        return hash == 0u ? 0x20260319u : hash;
    }

    public static uint MixHash(uint h, uint value)
    {
        h ^= value;
        h *= 16777619u;
        h ^= h >> 15;
        return h;
    }

    private static uint MixString(uint h, string text)
    {
        for (int i = 0; i < text.Length; i++)
        {
            h ^= text[i];
            h *= 16777619u;
        }
        return h;
    }
}
