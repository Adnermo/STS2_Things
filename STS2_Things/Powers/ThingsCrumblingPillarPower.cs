using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Godot;
using MegaCrit.Sts2.Core.Combat;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.Entities.Creatures;
using MegaCrit.Sts2.Core.Entities.Powers;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.Localization.DynamicVars;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Nodes.Combat;
using MegaCrit.Sts2.Core.Nodes.Rooms;
using MegaCrit.Sts2.Core.ValueProps;
using STS2_Things.Core.Models;
using STS2_Things.Monsters;
using STS2_Things.Platform;

namespace STS2_Things.Powers;

/// <summary>
/// 危柱掩护 (Precarious Pillar) — Signature innate power on <see cref="ThingsCrumblingPillar"/>.
/// While standing upright: reduces Attack damage dealt to any living <see cref="ThingsCorridorMason"/> ally by 50%.
/// When defeated while a Mason lives (or in standalone test mode): stays in combat at 0 HP in a fractured,
/// untargetable teetering state, drops cover immediately, and queues <c>COLLAPSE_CRUSH_MOVE</c> (30 damage
/// toppling onto the player on the next enemy turn), then clears cleanly from combat once collapsed.
/// </summary>
public sealed class ThingsCrumblingPillarPower : ThingsPowerModel
{
    public const int CoverReductionPercent = 50;
    public const decimal CoverDamageMultiplier = 0.5m;

    private bool _isTeetering;
    private bool _hasCollapsed;
    private bool _masonDefeated;
    private bool _hadMasonPartner;

    public override PowerType Type => PowerType.Buff;

    public override PowerStackType StackType => PowerStackType.Single;

    public override bool ShouldScaleInMultiplayer => false;

    public bool IsTeetering => _isTeetering;

    public bool HasCollapsed => _hasCollapsed;

    protected override IEnumerable<DynamicVar> CanonicalVars =>
    [
        new IntVar("ReductionPercent", CoverReductionPercent),
        new IntVar("CollapseDamage", ThingsCrumblingPillar.BaseCollapseDamage),
    ];

    protected override string SmartDescriptionLocKey
    {
        get
        {
            if (IsMutable && Owner?.Monster is ThingsCrumblingPillar pillar)
            {
                DynamicVars["CollapseDamage"].BaseValue = pillar.CollapseDamage;
                if (_isTeetering)
                    return Id.Entry + ".teeteringDescription";
            }

            return base.SmartDescriptionLocKey;
        }
    }

    protected override void AfterCloned()
    {
        base.AfterCloned();
        _isTeetering = false;
        _hasCollapsed = false;
        _masonDefeated = false;
        _hadMasonPartner = false;
    }

    public override Task AfterApplied(Creature? applier, CardModel? cardSource)
    {
        _isTeetering = false;
        _hasCollapsed = false;
        _masonDefeated = false;
        _hadMasonPartner = HasLivingMason();
        if (Owner?.Monster is ThingsCrumblingPillar pillar)
        {
            DynamicVars["CollapseDamage"].BaseValue = pillar.CollapseDamage;
            if (pillar.HadMasonPartner)
                _hadMasonPartner = true;
        }
        return Task.CompletedTask;
    }

    public void MarkCollapsed()
    {
        AssertMutable();
        _hasCollapsed = true;
        _isTeetering = false;
    }

    public void RecordMasonPartnerPresence()
    {
        AssertMutable();
        _hadMasonPartner = true;
    }

    private bool IsActiveOnEnemyPillar() =>
        IsMutable
        && Owner is { Side: CombatSide.Enemy, Monster: ThingsCrumblingPillar }
        && Owner.CombatState?.Enemies.Contains(Owner) == true;

    public override Task AfterRemoved(Creature oldOwner)
    {
        bool wasTeetering = _isTeetering && !_hasCollapsed;
        _isTeetering = false;

        if (wasTeetering
            && oldOwner.IsDead
            && oldOwner.Side == CombatSide.Enemy
            && oldOwner.Monster is ThingsCrumblingPillar
            && oldOwner.CombatState is { } combatState
            && combatState.ContainsCreature(oldOwner))
        {
            NCreature? node = Sts2VersionSeam.GetCreatureNode(oldOwner);
            if (node != null && GodotObject.IsInstanceValid(node))
            {
                node.AnimHideIntent();
                NCombatRoom.Instance?.RemoveCreatureNode(node);
                node.Visible = false;
            }

            CombatManager.Instance.RemoveCreature(oldOwner);
            if (combatState.ContainsCreature(oldOwner))
                combatState.RemoveCreature(oldOwner);
        }

        return Task.CompletedTask;
    }

    public bool ShouldRemainInCombatForCollapse()
    {
        if (!IsActiveOnEnemyPillar() || _hasCollapsed || _masonDefeated)
            return false;
        // Keep in combat if a Mason ally is still alive, OR if spawned standalone without a Mason partner.
        return HasLivingMason() || !_hadMasonPartner;
    }

    private bool HasLivingMason()
    {
        ICombatState? combatState = Owner?.CombatState;
        if (combatState == null)
            return false;
        return combatState.Enemies.Any(e => e.IsAlive && e != Owner && e.Monster is ThingsCorridorMason);
    }

    private bool IsProvidingCoverFor(Creature? target, ValueProp props, Creature? dealer)
    {
        if (!IsActiveOnEnemyPillar() || _isTeetering || _hasCollapsed || Owner == null || !Owner.IsAlive)
            return false;
        if (target == null || target == Owner || !target.IsAlive)
            return false;
        if (target.Monster is not ThingsCorridorMason)
            return false;
        if (!props.IsPoweredAttack())
            return false;
        if (dealer != null && dealer.Side == CombatSide.Enemy)
            return false;
        return true;
    }

    protected override decimal OnModifyDamageMultiplicative(
        Creature? target,
        decimal amount,
        ValueProp props,
        Creature? dealer,
        CardModel? cardSource,
        CardPlay? cardPlay)
    {
        return IsProvidingCoverFor(target, props, dealer) ? CoverDamageMultiplier : 1m;
    }

    public override Task AfterModifyingDamageAmount(CardModel? cardSource)
    {
        if (IsActiveOnEnemyPillar() && !_isTeetering && !_hasCollapsed && Owner != null && Owner.IsAlive && HasLivingMason())
            Flash();
        return Task.CompletedTask;
    }

    protected override async Task OnCreatureDeathAsync(
        PlayerChoiceContext choiceContext,
        Creature creature,
        CardModel? source,
        bool wasRemovalPrevented,
        float deathAnimLength)
    {
        if (!IsActiveOnEnemyPillar())
            return;

        if (creature == Owner)
        {
            if (wasRemovalPrevented || _hasCollapsed || _isTeetering)
                return;
            if (!ShouldRemainInCombatForCollapse())
                return;
            if (Owner.Monster is not ThingsCrumblingPillar pillar)
                return;

            AssertMutable();
            _isTeetering = true;
            await pillar.EnterTeeteringStateAsync(this);
            return;
        }

        // If the last Corridor Mason dies while this pillar is teetering, drop the hold so combat ends cleanly.
        if (creature.Monster is ThingsCorridorMason && !HasLivingMason())
        {
            AssertMutable();
            _masonDefeated = true;
            if (Owner?.Monster is ThingsCrumblingPillar pillar)
                pillar.OnAllMasonsDefeated();
        }
    }

    public override bool ShouldAllowHitting(Creature creature)
    {
        if (creature != Owner || !IsActiveOnEnemyPillar())
            return true;
        return !_isTeetering;
    }

    public override bool ShouldCreatureBeRemovedFromCombatAfterDeath(Creature creature)
    {
        if (creature != Owner)
            return true;
        return !ShouldRemainInCombatForCollapse();
    }

    public override bool ShouldPowerBeRemovedAfterOwnerDeath() => !ShouldRemainInCombatForCollapse();

    public override bool ShouldStopCombatFromEnding()
    {
        // In duo combat with a Mason, MinionPower lets killing the Mason end combat cleanly in Victory.
        // Only hold combat open if this Pillar was spawned standalone (console/test) and is teetering.
        return IsActiveOnEnemyPillar() && !_hadMasonPartner && _isTeetering && !_hasCollapsed;
    }

    public override bool ShouldOwnerDeathTriggerFatal() => !ShouldRemainInCombatForCollapse();
}
