using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Godot;
using MegaCrit.Sts2.Core.Combat;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.Entities.Creatures;
using MegaCrit.Sts2.Core.Entities.Players;
using MegaCrit.Sts2.Core.Entities.Powers;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.HoverTips;
using MegaCrit.Sts2.Core.Localization.DynamicVars;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.ValueProps;
using STS2_Things.Afflictions;
using STS2_Things.Core.Models;
using STS2_Things.Monsters;

namespace STS2_Things.Powers;

/// <summary>
/// Sun-lit hemisphere stance on 双面星盘卫 (Twin-Faced Astrolabe): 【烈日面 / Sun-Lit Side】.
/// - First unblocked powered attack HP damage dealt by each player per turn ignites 1 random card in that player's Hand (<see cref="ThingsAflame"/>).
/// - Tracks unblocked HP damage received this turn (scales natively in multiplayer via <see cref="ShouldScaleInMultiplayer"/>).
///   Reaching <see cref="PowerModel.Amount"/> force-flips the planetoid to 【静月面】 (<see cref="ThingsAstrolabeMoonFacePower"/>),
///   interrupting its heavy Sun intent!
/// </summary>
public sealed class ThingsAstrolabeSunFacePower : ThingsPowerModel
{
    public const int IgnitePerHit = 1;

    private static readonly Color LockedAmountLabelColor = new("8C96A8");

    private int _damageTakenThisTurn;
    private HashSet<Player> _ignitedPlayersThisTurn = [];

    public override PowerType Type => PowerType.Buff;

    public override PowerStackType StackType => PowerStackType.Counter;

    public override bool ShouldScaleInMultiplayer => true;

    public bool IsFlipLockedThisTurn =>
        IsMutable && Owner?.Monster is ThingsTwinAstrolabe { HasForceFlippedThisTurn: true };

    public override int DisplayAmount =>
        IsMutable ? Math.Max(0, Amount - _damageTakenThisTurn) : ThingsTwinAstrolabe.BaseFlipThreshold;

    public override Color AmountLabelColor =>
        IsFlipLockedThisTurn ? LockedAmountLabelColor : _normalAmountLabelColor;

    public int DamageTakenThisTurn => _damageTakenThisTurn;

    protected override string SmartDescriptionLocKey
    {
        get
        {
            if (IsMutable)
                UpdateDynamicVars();
            return IsFlipLockedThisTurn
                ? "THINGS_ASTROLABE_SUN_FACE_POWER.lockedDescription"
                : base.SmartDescriptionLocKey;
        }
    }

    protected override IEnumerable<DynamicVar> CanonicalVars =>
    [
        new IntVar("Threshold", ThingsTwinAstrolabe.BaseFlipThreshold),
        new IntVar("Remaining", ThingsTwinAstrolabe.BaseFlipThreshold),
        new IntVar("IgniteCount", IgnitePerHit),
        new IntVar("Ticks", ThingsArsonist.EmberTickCount),
    ];

    protected override IEnumerable<IHoverTip> ExtraHoverTips =>
        HoverTipFactory.FromAffliction<ThingsAflame>()
            .Append(HoverTipFactory.FromKeyword(CardKeyword.Exhaust))
            .Append(HoverTipFactory.FromKeyword(CardKeyword.Retain))
            .Append(HoverTipFactory.FromPower<ThingsAstrolabeMoonFacePower>())
            .DistinctBy(static tip => tip.Id);

    protected override void DeepCloneFields()
    {
        base.DeepCloneFields();
        _ignitedPlayersThisTurn = [.. _ignitedPlayersThisTurn];
    }

    protected override void AfterCloned()
    {
        base.AfterCloned();
        _damageTakenThisTurn = 0;
        _ignitedPlayersThisTurn = [];
    }

    public override Task AfterApplied(Creature? applier, CardModel? cardSource)
    {
        _damageTakenThisTurn = 0;
        _ignitedPlayersThisTurn.Clear();
        UpdateDynamicVars();
        InvokeDisplayAmountChanged();
        return Task.CompletedTask;
    }

    public override Task BeforeSideTurnStart(
        PlayerChoiceContext choiceContext,
        CombatSide side,
        IReadOnlyList<Creature> participants,
        ICombatState combatState)
    {
        if (side == CombatSide.Player)
        {
            _damageTakenThisTurn = 0;
            _ignitedPlayersThisTurn.Clear();
            UpdateDynamicVars();
            InvokeDisplayAmountChanged();
        }
        return Task.CompletedTask;
    }

    public override async Task AfterDamageReceived(
        PlayerChoiceContext choiceContext,
        Creature target,
        DamageResult result,
        ValueProp props,
        Creature? dealer,
        CardModel? cardSource)
    {
        if (target != Owner || !Owner.IsAlive || CombatManager.Instance.IsOverOrEnding)
            return;

        if (result.WasFullyBlocked || result.UnblockedDamage <= 0)
            return;

        ThingsTwinAstrolabe? astrolabe = Owner.Monster as ThingsTwinAstrolabe;

        // 1. Retaliation Ember: once per attacking player per turn on powered attack HP damage
        if (props.IsPoweredAttack() && dealer != null && astrolabe != null)
        {
            Player? attacker = dealer.Player ?? dealer.PetOwner;
            if (attacker != null && !attacker.Creature.IsDead && _ignitedPlayersThisTurn.Add(attacker))
            {
                Flash();
                await astrolabe.IgniteRandomHandCardAsync(attacker, cardSource);
            }
        }

        if (!Owner.IsAlive || CombatManager.Instance.IsOverOrEnding)
            return;

        // 2. Forced-Flip damage threshold accumulation (at most once per player turn, never during enemy moves)
        if (IsFlipLockedThisTurn ||
            CombatState?.CurrentSide != CombatSide.Player ||
            astrolabe == null ||
            astrolabe.IsPerformingMove)
        {
            return;
        }

        _damageTakenThisTurn += result.UnblockedDamage;
        UpdateDynamicVars();
        InvokeDisplayAmountChanged();

        if (!astrolabe.HasForceFlippedThisTurn && _damageTakenThisTurn >= Amount)
        {
            Flash();
            await astrolabe.ForceFlipFromDamageAsync(choiceContext, toMoon: true);
        }
    }

    internal void RefreshDisplay()
    {
        if (!IsMutable)
            return;

        UpdateDynamicVars();
        InvokeDisplayAmountChanged();
    }

    private void UpdateDynamicVars()
    {
        if (!IsMutable)
            return;

        DynamicVars["Threshold"].BaseValue = Amount;
        DynamicVars["Remaining"].BaseValue = DisplayAmount;
    }
}
