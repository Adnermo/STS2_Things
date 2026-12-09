using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using Godot;
using MegaCrit.Sts2.Core.Combat;
using MegaCrit.Sts2.Core.Commands.Builders;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.Entities.Creatures;
using MegaCrit.Sts2.Core.Entities.Powers;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.HoverTips;
using MegaCrit.Sts2.Core.Localization.DynamicVars;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.ValueProps;
using STS2_Things.Compatibility;
using STS2_Things.Core.Models;
using STS2_Things.Platform;

namespace STS2_Things.Powers;

/// <summary>
/// 极繁主义 (Maximalism) — Signature Boss buff granted by 想象之兽 (Beast of Imagination)
/// during its Gothic Stained-Glass × Illuminated Manuscript × Victorian Wunderkammer form.
///
/// For every deterministic visible non-instanced power currently on <see cref="PowerModel.Owner"/>
/// (excluding per-player <see cref="PowerModel.Target"/> powers such as <c>ImpaledPower</c> so
/// co-op combat math stays 100% deterministic across all clients), increases powered Attack damage
/// and powered Move <c>Block</c> gained by <see cref="PowerModel.Amount"/>.
/// </summary>
public sealed class ThingsMaximalismPower : ThingsPowerModel
{
    public const int MaxTrackedDebuffs = 6;

    private Creature? _subscribedOwner;
    private bool _uiRefreshQueued;
    private bool _intentRefreshPending;
    private bool _displayAmountDirty;
    private Creature? _pendingRefreshOwner;

    public override PowerType Type => PowerType.Buff;
    public override PowerStackType StackType => PowerStackType.Counter;
    public override bool ShouldScaleInMultiplayer => false;

    protected override IEnumerable<DynamicVar> CanonicalVars =>
    [
        new IntVar("PowerCount", 0),
        new IntVar("Bonus", 0),
    ];

    protected override IEnumerable<IHoverTip> ExtraHoverTips =>
    [
        HoverTipFactory.Static(StaticHoverTip.Block),
    ];

    protected override string SmartDescriptionLocKey
    {
        get
        {
            if (IsMutable && Owner != null)
            {
                SyncDynamicVarsOnly();
            }

            return base.SmartDescriptionLocKey;
        }
    }

    public int GetTrackedPowerCount()
    {
        if (!IsMutable)
            return 0;

        Creature? owner = Owner;
        if (owner == null)
            return 0;

        int buffCount = 0;
        int debuffCount = 0;
        foreach (PowerModel power in owner.Powers)
        {
            if (power.Target == null && power.Type != PowerType.None && power.IsVisible)
            {
                if (power.Type == PowerType.Debuff)
                {
                    debuffCount++;
                }
                else
                {
                    buffCount++;
                }
            }
        }

        // Cap debuff contribution so large multiplayer parties applying 10+ debuffs do not runaway-buff Boss damage/block.
        return buffCount + Math.Min(debuffCount, MaxTrackedDebuffs);
    }

    public int CurrentBonus => IsMutable ? Math.Max(0, Amount) * GetTrackedPowerCount() : 0;

    protected override void DeepCloneFields()
    {
        base.DeepCloneFields();
        _subscribedOwner = null;
        _uiRefreshQueued = false;
        _intentRefreshPending = false;
        _displayAmountDirty = false;
        _pendingRefreshOwner = null;
    }

    protected override void AfterCloned()
    {
        base.AfterCloned();
        _subscribedOwner = null;
        _uiRefreshQueued = false;
        _intentRefreshPending = false;
        _displayAmountDirty = false;
        _pendingRefreshOwner = null;
    }

    public override Task AfterApplied(Creature? applier, CardModel? cardSource)
    {
        AttachOwnerEvents();
        SyncDynamicVars(refreshIntents: true);
        return Task.CompletedTask;
    }

    public override Task AfterPowerAmountChanged(
        PlayerChoiceContext choiceContext,
        PowerModel power,
        decimal amount,
        Creature? applier,
        CardModel? cardSource)
    {
        if (!IsMutable || Owner == null)
            return Task.CompletedTask;

        if (ReferenceEquals(power, this))
        {
            AttachOwnerEvents();
        }

        if (power.Owner == Owner && !ExternalCombatSimulationGuard.IsActive(Owner))
        {
            SyncDynamicVars(refreshIntents: true);
        }

        return Task.CompletedTask;
    }

    public override Task AfterRemoved(Creature oldOwner)
    {
        DetachOwnerEvents();
        if (oldOwner.IsAlive &&
            oldOwner.IsMonster &&
            !CombatManager.Instance.IsOverOrEnding &&
            !ExternalCombatSimulationGuard.IsActive(oldOwner))
        {
            ScheduleDeferredUiSync(oldOwner, refreshIntents: true);
        }

        return Task.CompletedTask;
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
            DetachOwnerEvents();
            _intentRefreshPending = false;
            _displayAmountDirty = false;
            _pendingRefreshOwner = null;
        }

        return Task.CompletedTask;
    }

    protected override decimal OnModifyDamageAdditive(
        Creature? target,
        decimal amount,
        ValueProp props,
        Creature? dealer,
        CardModel? cardSource,
        CardPlay? cardPlay)
    {
        if (!IsMutable || dealer != Owner || !props.IsPoweredAttack())
        {
            return 0m;
        }

        return CurrentBonus;
    }

    public override decimal ModifyBlockAdditive(
        Creature target,
        decimal block,
        ValueProp props,
        CardModel? cardSource,
        CardPlay? cardPlay)
    {
        if (!IsMutable)
        {
            return 0m;
        }

        if (cardSource != null ? cardSource.Owner.Creature != Owner : target != Owner)
        {
            return 0m;
        }

        if (!props.IsPoweredCardOrMonsterMoveBlock())
        {
            return 0m;
        }

        return CurrentBonus;
    }

    public override Task AfterAttack(PlayerChoiceContext choiceContext, AttackCommand command)
    {
        if (IsMutable &&
            command.Attacker == Owner &&
            command.DamageProps.IsPoweredAttack() &&
            CurrentBonus > 0 &&
            !ExternalCombatSimulationGuard.IsActive(Owner))
        {
            Flash();
        }

        return Task.CompletedTask;
    }

    public override Task AfterBlockGained(Creature creature, decimal amount, ValueProp props, CardModel? cardSource)
    {
        if (IsMutable &&
            amount > 0m &&
            props.IsPoweredCardOrMonsterMoveBlock() &&
            (cardSource != null ? cardSource.Owner.Creature == Owner : creature == Owner) &&
            CurrentBonus > 0 &&
            !ExternalCombatSimulationGuard.IsActive(Owner))
        {
            Flash();
        }

        return Task.CompletedTask;
    }

    private void AttachOwnerEvents()
    {
        if (!IsMutable)
            return;

        Creature? owner = Owner;
        if (owner == null || ReferenceEquals(_subscribedOwner, owner))
            return;

        DetachOwnerEvents();
        _subscribedOwner = owner;
        owner.PowerApplied += OnOwnerPowerApplied;
        owner.PowerRemoved += OnOwnerPowerRemoved;
    }

    private void DetachOwnerEvents()
    {
        if (_subscribedOwner == null)
            return;

        _subscribedOwner.PowerApplied -= OnOwnerPowerApplied;
        _subscribedOwner.PowerRemoved -= OnOwnerPowerRemoved;
        _subscribedOwner = null;
    }

    private void OnOwnerPowerApplied(PowerModel _)
    {
        if (!IsMutable || Owner == null || ExternalCombatSimulationGuard.IsActive(Owner))
            return;

        SyncDynamicVars(refreshIntents: true);
    }

    private void OnOwnerPowerRemoved(PowerModel removed)
    {
        if (!IsMutable)
            return;

        Creature? owner = _subscribedOwner;
        if (ReferenceEquals(removed, this))
        {
            DetachOwnerEvents();
            if (owner != null &&
                owner.IsAlive &&
                owner.IsMonster &&
                !CombatManager.Instance.IsOverOrEnding &&
                !ExternalCombatSimulationGuard.IsActive(owner))
            {
                ScheduleDeferredUiSync(owner, refreshIntents: true);
            }

            return;
        }

        if (owner != null && ExternalCombatSimulationGuard.IsActive(owner))
            return;

        SyncDynamicVars(refreshIntents: true);
    }

    private void SyncDynamicVarsOnly()
    {
        if (!IsMutable || Owner == null)
            return;

        int count = GetTrackedPowerCount();
        int bonus = Math.Max(0, Amount) * count;
        DynamicVars["PowerCount"].BaseValue = count;
        DynamicVars["Bonus"].BaseValue = bonus;
    }

    private void SyncDynamicVars(bool refreshIntents)
    {
        if (!IsMutable)
            return;

        Creature? owner = Owner;
        if (owner == null)
            return;

        int count = GetTrackedPowerCount();
        int bonus = Math.Max(0, Amount) * count;
        bool changed = (int)DynamicVars["PowerCount"].BaseValue != count ||
                       (int)DynamicVars["Bonus"].BaseValue != bonus;

        DynamicVars["PowerCount"].BaseValue = count;
        DynamicVars["Bonus"].BaseValue = bonus;

        if (changed)
        {
            _displayAmountDirty = true;
        }

        bool needsIntents = refreshIntents &&
            owner.IsAlive &&
            owner.IsMonster &&
            !CombatManager.Instance.IsOverOrEnding &&
            !ExternalCombatSimulationGuard.IsActive(owner);
        if (needsIntents || (_displayAmountDirty && !ExternalCombatSimulationGuard.IsActive(owner)))
        {
            ScheduleDeferredUiSync(owner, needsIntents);
        }
    }

    private void ScheduleDeferredUiSync(Creature owner, bool refreshIntents)
    {
        if (refreshIntents)
        {
            _intentRefreshPending = true;
            _pendingRefreshOwner = owner;
        }

        if (!_intentRefreshPending && !_displayAmountDirty)
            return;

        if (Engine.GetMainLoop() is not SceneTree)
        {
            FlushDeferredUiSync();
            return;
        }

        if (_uiRefreshQueued)
            return;

        _uiRefreshQueued = true;
        Callable.From(FlushDeferredUiSync).CallDeferred();
    }

    private void FlushDeferredUiSync()
    {
        _uiRefreshQueued = false;
        bool doIntents = _intentRefreshPending;
        bool doDisplay = _displayAmountDirty;
        Creature? pendingOwner = _pendingRefreshOwner;
        _intentRefreshPending = false;
        _displayAmountDirty = false;
        _pendingRefreshOwner = null;

        if (!IsMutable)
            return;

        Creature? liveOwner = Owner;
        if (doDisplay &&
            liveOwner != null &&
            liveOwner.IsAlive &&
            !CombatManager.Instance.IsOverOrEnding &&
            !ExternalCombatSimulationGuard.IsActive(liveOwner))
        {
            InvokeDisplayAmountChanged();
        }

        Creature? intentOwner = (liveOwner != null && liveOwner.IsAlive) ? liveOwner : pendingOwner;
        if (doIntents &&
            intentOwner != null &&
            intentOwner.IsAlive &&
            intentOwner.IsMonster &&
            !CombatManager.Instance.IsOverOrEnding &&
            !ExternalCombatSimulationGuard.IsActive(intentOwner))
        {
            var creatureNode = Sts2VersionSeam.GetCreatureNode(intentOwner);
            if (creatureNode != null && GodotObject.IsInstanceValid(creatureNode))
            {
                Sts2VersionSeam.RefreshMonsterIntentsUi(intentOwner);
            }
        }
    }
}
