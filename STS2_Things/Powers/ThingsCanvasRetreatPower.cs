using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using Godot;
using MegaCrit.Sts2.Core.Combat;
using MegaCrit.Sts2.Core.Entities.Creatures;
using MegaCrit.Sts2.Core.Entities.Powers;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.HoverTips;
using MegaCrit.Sts2.Core.Localization.DynamicVars;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Models.Powers;
using MegaCrit.Sts2.Core.ValueProps;
using STS2_Things.Compatibility;
using STS2_Things.Core.Models;
using STS2_Things.Monsters;

namespace STS2_Things.Powers;

/// <summary>
/// 遁入画境 (Canvas Retreat) — Signature innate power on <see cref="ThingsUnframedPortrait"/>.
/// Tracks unblocked HP damage taken during the Player Turn against a multiplayer-scaled threshold
/// (<see cref="Creature.ScaleHpForMultiplayer"/>: 55 in 1P, 132 in 2P, 198 in 3P, 264 in 4P in Act 3).
/// While a <see cref="ThingsStillLifeFrame"/> partner lives, reaching the threshold immediately pulls
/// the Portrait back into its gilded canvas with native <see cref="IntangiblePower"/> until it emerges
/// on the upcoming enemy turn (<c>FRAME_BREACH</c>), switching its intent immediately.
/// </summary>
public sealed class ThingsCanvasRetreatPower : ThingsPowerModel
{
    public const int BaseThreshold = 55;

    private static readonly Color FramedAmountLabelColor = new("8CA8C8");

    private int _damageTakenThisTurn;

    public static int ComputeTurnThreshold(ICombatState? combatState)
    {
        if (combatState == null)
            return BaseThreshold;
        int effPlayers = Math.Max(1, STS2_Things.Platform.MultiplayerCompat.GetEffectivePlayerCount(combatState));
        if (effPlayers <= 1)
            return BaseThreshold;
        return Math.Max(BaseThreshold, (int)Math.Floor(Creature.ScaleHpForMultiplayer(
            BaseThreshold,
            combatState.Encounter,
            effPlayers,
            combatState.RunState.CurrentActIndex)));
    }

    public override PowerType Type => PowerType.Buff;

    public override PowerStackType StackType => PowerStackType.Counter;

    public override bool AllowNegative => false;

    // Multiplayer threshold scaling (55 / 132 / 198 / 264 in Act 3) is applied explicitly via
    // ComputeTurnThreshold using Creature.ScaleHpForMultiplayer + MultiplayerCompat.
    public override bool ShouldScaleInMultiplayer => false;

    public bool IsOwnerInsideFrame =>
        IsMutable && Owner?.Monster is ThingsUnframedPortrait { IsInsideFrame: true };

    public int DamageTakenThisTurn => _damageTakenThisTurn;

    public override int DisplayAmount =>
        IsMutable
            ? (IsOwnerInsideFrame ? 0 : Math.Max(0, Amount - _damageTakenThisTurn))
            : BaseThreshold;

    public override Color AmountLabelColor =>
        IsOwnerInsideFrame ? FramedAmountLabelColor : _normalAmountLabelColor;

    protected override IEnumerable<DynamicVar> CanonicalVars =>
    [
        new IntVar("Threshold", BaseThreshold),
        new IntVar("Remaining", BaseThreshold),
    ];

    protected override IEnumerable<IHoverTip> ExtraHoverTips =>
        IsMutable && IsOwnerInsideFrame
            ? [HoverTipFactory.FromPower<IntangiblePower>(), HoverTipFactory.FromPower<VulnerablePower>()]
            : [HoverTipFactory.FromPower<IntangiblePower>()];

    protected override string SmartDescriptionLocKey
    {
        get
        {
            if (IsMutable)
                UpdateDynamicVars();
            return IsOwnerInsideFrame
                ? Id.Entry + ".framedDescription"
                : base.SmartDescriptionLocKey;
        }
    }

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
        if (side == CombatSide.Player &&
            IsMutable &&
            Owner != null &&
            Owner.IsAlive &&
            !CombatManager.Instance.IsOverOrEnding &&
            Owner.Monster is ThingsUnframedPortrait portrait &&
            !portrait.IsInsideFrame &&
            portrait.HasLivingStillLifePartner())
        {
            ResetTurnCounter(ComputeTurnThreshold(combatState));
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
        if (target != Owner ||
            !IsMutable ||
            Owner == null ||
            !Owner.IsAlive ||
            CombatManager.Instance.IsOverOrEnding ||
            ExternalCombatSimulationGuard.IsActive(Owner))
        {
            return;
        }

        if (CombatState?.CurrentSide != CombatSide.Player ||
            result.WasFullyBlocked ||
            result.UnblockedDamage <= 0)
        {
            return;
        }

        if (Owner.Monster is not ThingsUnframedPortrait portrait ||
            portrait.IsInsideFrame ||
            portrait.IsPerformingMove ||
            !portrait.HasLivingStillLifePartner())
        {
            return;
        }

        _damageTakenThisTurn += result.UnblockedDamage;
        UpdateDynamicVars();
        InvokeDisplayAmountChanged();

        if (_damageTakenThisTurn >= Amount)
        {
            Flash();
            await portrait.EnterFrameFromDamageAsync(choiceContext);
            if (IsMutable)
            {
                UpdateDynamicVars();
                InvokeDisplayAmountChanged();
            }
        }
    }

    internal void ResetTurnCounter(int? newThreshold = null)
    {
        if (!IsMutable)
            return;

        _damageTakenThisTurn = 0;
        if (newThreshold is > 0 && Amount != newThreshold.Value)
            SetAmount(newThreshold.Value, silent: true);

        UpdateDynamicVars();
        InvokeDisplayAmountChanged();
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
