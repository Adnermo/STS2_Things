using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using MegaCrit.Sts2.Core.Combat;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Creatures;
using MegaCrit.Sts2.Core.Entities.Powers;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.HoverTips;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Models.Powers;
using STS2_Things.Core.Models;

namespace STS2_Things.Powers;

/// <summary>
/// 微弱虹吸 (Weak Siphon) — Combined temporary Strength and Dexterity drain inflicted by
/// <see cref="Monsters.ThingsLagavulinHatchling"/> on <c>DROWSY_PINCH_MOVE</c>.
/// - Uses a single clean <see cref="PowerType.Debuff"/> icon so <see cref="ArtifactPower"/> blocks
///   the entire debuff cleanly (consuming 1 Artifact and preventing <see cref="AfterApplied"/> from running).
/// - Tracks the exact Strength and Dexterity deltas actually applied, restoring those exact amounts
///   at the end of the afflicted player's turn (or immediately if cleansed early via <see cref="AfterRemoved"/>),
///   guaranteeing zero free-stat exploits and zero permanent stat leaks.
/// </summary>
public sealed class ThingsJuvenileSiphonPower : ThingsPowerModel
{
    private int _appliedStrLoss;
    private int _appliedDexLoss;

    public override PowerType Type => PowerType.Debuff;

    public override PowerStackType StackType => PowerStackType.Counter;

    public override bool ShouldScaleInMultiplayer => false;

    protected override IEnumerable<IHoverTip> ExtraHoverTips =>
    [
        HoverTipFactory.FromPower<StrengthPower>(),
        HoverTipFactory.FromPower<DexterityPower>(),
    ];

    protected override void AfterCloned()
    {
        base.AfterCloned();
        _appliedStrLoss = 0;
        _appliedDexLoss = 0;
    }

    public override async Task AfterApplied(Creature? applier, CardModel? cardSource)
    {
        if (!IsMutable || Owner is not { IsAlive: true } || Amount <= 0)
            return;

        await ApplyDrainDeltaAsync(new ThrowingPlayerChoiceContext(), Amount, applier, cardSource);
    }

    public override async Task AfterPowerAmountChanged(
        PlayerChoiceContext choiceContext,
        PowerModel power,
        decimal amount,
        Creature? applier,
        CardModel? cardSource)
    {
        if (!IsMutable || !ReferenceEquals(power, this) || Owner is not { IsAlive: true })
            return;

        int delta = (int)amount;
        if (delta > 0 && amount != Amount)
        {
            await ApplyDrainDeltaAsync(choiceContext, delta, applier, cardSource);
        }
    }

    public override async Task AfterSideTurnEnd(
        PlayerChoiceContext choiceContext,
        CombatSide side,
        IEnumerable<Creature> participants)
    {
        if (!IsMutable || Owner is not { IsAlive: true } owner || !participants.Contains(owner))
            return;

        int restoreStr = _appliedStrLoss;
        int restoreDex = _appliedDexLoss;
        _appliedStrLoss = 0;
        _appliedDexLoss = 0;

        Flash();
        await PowerCmd.Remove(this);
        await RestoreStatsAsync(choiceContext, owner, restoreStr, restoreDex);
    }

    public override async Task AfterRemoved(Creature oldOwner)
    {
        await base.AfterRemoved(oldOwner);
        if (!IsMutable || (_appliedStrLoss <= 0 && _appliedDexLoss <= 0))
            return;

        int restoreStr = _appliedStrLoss;
        int restoreDex = _appliedDexLoss;
        _appliedStrLoss = 0;
        _appliedDexLoss = 0;

        if (oldOwner is { IsAlive: true } && !CombatManager.Instance.IsOverOrEnding)
        {
            await RestoreStatsAsync(new ThrowingPlayerChoiceContext(), oldOwner, restoreStr, restoreDex);
        }
    }

    private async Task ApplyDrainDeltaAsync(
        PlayerChoiceContext choiceContext,
        int delta,
        Creature? applier,
        CardModel? cardSource)
    {
        if (delta <= 0 || Owner is not { IsAlive: true } owner || CombatManager.Instance.IsOverOrEnding)
            return;

        int strBefore = owner.GetPowerAmount<StrengthPower>();
        await PowerCmd.Apply<StrengthPower>(choiceContext, owner, -delta, applier, cardSource, silent: true);
        int strLost = Math.Max(0, strBefore - owner.GetPowerAmount<StrengthPower>());
        _appliedStrLoss += strLost;

        if (!owner.IsAlive || CombatManager.Instance.IsOverOrEnding)
            return;

        int dexBefore = owner.GetPowerAmount<DexterityPower>();
        await PowerCmd.Apply<DexterityPower>(choiceContext, owner, -delta, applier, cardSource, silent: true);
        int dexLost = Math.Max(0, dexBefore - owner.GetPowerAmount<DexterityPower>());
        _appliedDexLoss += dexLost;
    }

    private static async Task RestoreStatsAsync(
        PlayerChoiceContext choiceContext,
        Creature target,
        int restoreStr,
        int restoreDex)
    {
        if (!target.IsAlive || CombatManager.Instance.IsOverOrEnding)
            return;

        if (restoreStr > 0)
        {
            await PowerCmd.Apply<StrengthPower>(choiceContext, target, restoreStr, target, null, silent: true);
        }

        if (restoreDex > 0 && target.IsAlive && !CombatManager.Instance.IsOverOrEnding)
        {
            await PowerCmd.Apply<DexterityPower>(choiceContext, target, restoreDex, target, null, silent: true);
        }
    }
}
