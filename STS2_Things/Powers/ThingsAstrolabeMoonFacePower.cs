using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Godot;
using MegaCrit.Sts2.Core.Combat;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Ascension;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.Entities.Creatures;
using MegaCrit.Sts2.Core.Entities.Powers;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.Helpers;
using MegaCrit.Sts2.Core.HoverTips;
using MegaCrit.Sts2.Core.Localization.DynamicVars;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.ValueProps;
using STS2_Things.Core.Models;
using STS2_Things.Monsters;

namespace STS2_Things.Powers;

/// <summary>
/// Moon-lit dark hemisphere stance on 双面星盘卫 (Twin-Faced Astrolabe): 【静月面 / Moon-Lit Side】.
/// - Whenever any player plays a Skill card, the Astrolabe gains 3 (A8: 4) Block.
/// - Tracks unblocked HP damage received this turn (scales natively in multiplayer via <see cref="ShouldScaleInMultiplayer"/>).
///   Reaching <see cref="PowerModel.Amount"/> force-flips the planetoid back to 【烈日面】 (<see cref="ThingsAstrolabeSunFacePower"/>),
///   interrupting its heavy Moon intent!
/// </summary>
public sealed class ThingsAstrolabeMoonFacePower : ThingsPowerModel
{
    public const int BaseSkillBlock = 3;
    public const int ToughSkillBlock = 4;

    private static readonly Color LockedAmountLabelColor = new("8C96A8");

    private int _damageTakenThisTurn;

    public override PowerType Type => PowerType.Buff;

    public override PowerStackType StackType => PowerStackType.Counter;

    public override bool ShouldScaleInMultiplayer => true;

    public static int SkillBlockAmount =>
        AscensionHelper.GetValueIfAscension(AscensionLevel.ToughEnemies, ToughSkillBlock, BaseSkillBlock);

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
                ? "THINGS_ASTROLABE_MOON_FACE_POWER.lockedDescription"
                : base.SmartDescriptionLocKey;
        }
    }

    protected override IEnumerable<DynamicVar> CanonicalVars =>
    [
        new IntVar("Threshold", ThingsTwinAstrolabe.BaseFlipThreshold),
        new IntVar("Remaining", ThingsTwinAstrolabe.BaseFlipThreshold),
        new BlockVar("SkillBlock", BaseSkillBlock, ValueProp.Unpowered),
    ];

    protected override IEnumerable<IHoverTip> ExtraHoverTips =>
        new IHoverTip[]
            {
                HoverTipFactory.Static(StaticHoverTip.Block),
                HoverTipFactory.FromPower<ThingsAstrolabeSunFacePower>(),
            }
            .DistinctBy(static tip => tip.Id);

    protected override void AfterCloned()
    {
        base.AfterCloned();
        _damageTakenThisTurn = 0;
    }

    public override Task AfterApplied(Creature? applier, CardModel? cardSource)
    {
        _damageTakenThisTurn = 0;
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
            UpdateDynamicVars();
            InvokeDisplayAmountChanged();
        }
        return Task.CompletedTask;
    }

    public override async Task AfterCardPlayed(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        if (!Owner.IsAlive || CombatManager.Instance.IsOverOrEnding ||
            CombatState?.CurrentSide != CombatSide.Player ||
            STS2_Things.Compatibility.ExternalCombatSimulationGuard.IsActive(Owner))
            return;

        if (cardPlay.PlayIndex != 0 || cardPlay.Card.Type != CardType.Skill)
            return;

        Flash();
        await CreatureCmd.GainBlock(Owner, SkillBlockAmount, ValueProp.Unpowered, null);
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

        if (result.WasFullyBlocked || result.UnblockedDamage <= 0 || IsFlipLockedThisTurn)
            return;

        if (CombatState?.CurrentSide != CombatSide.Player ||
            Owner.Monster is not ThingsTwinAstrolabe astrolabe ||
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
            await astrolabe.ForceFlipFromDamageAsync(choiceContext, toMoon: false);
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
        DynamicVars["SkillBlock"].BaseValue = SkillBlockAmount;
    }
}
