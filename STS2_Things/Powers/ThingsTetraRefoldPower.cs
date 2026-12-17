using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Godot;
using MegaCrit.Sts2.Core.Combat;
using MegaCrit.Sts2.Core.Entities.Creatures;
using MegaCrit.Sts2.Core.Entities.Powers;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.HoverTips;
using MegaCrit.Sts2.Core.Localization.DynamicVars;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Models.Cards;
using MegaCrit.Sts2.Core.Nodes.Combat;
using MegaCrit.Sts2.Core.Nodes.Rooms;
using STS2_Things.Core.Models;
using STS2_Things.Monsters;
using STS2_Things.Platform;

namespace STS2_Things.Powers;

/// <summary>
/// 几何重构 (Geometric Refold) — Innate one-time revival power on 失败作#C1001 四体 (Failed Subject #C1001: Tetra).
/// Mirrors vanilla <c>AdaptablePower</c> with a full buff/debuff purge on collapse:
/// on first defeat, keeps the construct in combat in a collapsed state, removes all other powers and Block,
/// queues <c>REFOLD_MOVE</c> for the enemy turn, and unfolds into 失败作#C1000 六体 (Failed Subject #C1000: Hexa).
/// </summary>
public sealed class ThingsTetraRefoldPower : ThingsPowerModel
{
    private bool _isReviving;

    public override PowerType Type => PowerType.Buff;

    public override PowerStackType StackType => PowerStackType.Single;

    public override bool ShouldScaleInMultiplayer => false;

    public bool IsReviving => _isReviving;

    protected override IEnumerable<DynamicVar> CanonicalVars =>
    [
        new IntVar("DazedCount", ThingsTetraConstruct.HexaDazedCount),
    ];

    protected override IEnumerable<IHoverTip> ExtraHoverTips =>
    [
        HoverTipFactory.FromCard<Dazed>(),
    ];

    protected override string SmartDescriptionLocKey
    {
        get
        {
            if (IsMutable)
            {
                DynamicVars["DazedCount"].BaseValue = ThingsTetraConstruct.HexaDazedCount;
                if (_isReviving)
                    return $"{Id.Entry}.revivingDescription";
            }

            return base.SmartDescriptionLocKey;
        }
    }

    protected override void AfterCloned()
    {
        base.AfterCloned();
        _isReviving = false;
    }

    public override Task AfterApplied(Creature? applier, CardModel? cardSource)
    {
        _isReviving = false;
        DynamicVars["DazedCount"].BaseValue = ThingsTetraConstruct.HexaDazedCount;
        return Task.CompletedTask;
    }

    public void CompleteRevive()
    {
        AssertMutable();
        _isReviving = false;
    }

    public new void Flash()
    {
        base.Flash();
    }

    /// <summary>
    /// Refold is strictly an enemy-side phase transition for <see cref="ThingsTetraConstruct"/> in Tetra form.
    /// If another mod steals or copies this power onto a player or unrelated creature, it must remain inert
    /// so it can never block combat from ending or suppress normal death handling.
    /// </summary>
    private bool CanRefoldOwner() =>
        IsMutable
        && Owner is { Side: CombatSide.Enemy, Monster: ThingsTetraConstruct construct }
        && (!construct.IsHexaForm || _isReviving)
        && Owner.CombatState?.Enemies.Contains(Owner) == true;

    public override Task AfterRemoved(Creature oldOwner)
    {
        bool wasReviving = _isReviving;
        _isReviving = false;

        if (wasReviving
            && oldOwner.IsDead
            && oldOwner.Side == CombatSide.Enemy
            && oldOwner.Monster is ThingsTetraConstruct { IsHexaForm: false }
            && oldOwner.CombatState is { } combatState
            && combatState.ContainsCreature(oldOwner))
        {
            NCreature? node = Sts2VersionSeam.GetCreatureNode(oldOwner);
            if (node != null && GodotObject.IsInstanceValid(node))
            {
                node.StartDeathAnim(shouldRemove: true);
                NCombatRoom.Instance?.RemoveCreatureNode(node);
            }

            CombatManager.Instance.RemoveCreature(oldOwner);
            if (combatState.ContainsCreature(oldOwner))
                combatState.RemoveCreature(oldOwner);
        }

        return Task.CompletedTask;
    }

    protected override async Task OnCreatureDeathAsync(
        PlayerChoiceContext choiceContext,
        Creature creature,
        CardModel? source,
        bool wasRemovalPrevented,
        float deathAnimLength)
    {
        if (wasRemovalPrevented || creature != Owner || !CanRefoldOwner())
            return;
        if (creature.Monster is not ThingsTetraConstruct construct || construct.IsHexaForm)
            return;

        AssertMutable();
        _isReviving = true;
        await construct.TriggerCollapsedStateAsync(this);
    }

    public override bool ShouldAllowHitting(Creature creature)
    {
        if (creature != Owner || !CanRefoldOwner())
            return true;
        return !_isReviving;
    }

    public override bool ShouldStopCombatFromEnding() => CanRefoldOwner();

    public override bool ShouldCreatureBeRemovedFromCombatAfterDeath(Creature creature)
    {
        if (creature != Owner)
            return true;
        return !CanRefoldOwner();
    }

    public override bool ShouldPowerBeRemovedAfterOwnerDeath() => !CanRefoldOwner();

    public override bool ShouldOwnerDeathTriggerFatal() => !CanRefoldOwner();
}
