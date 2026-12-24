using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using MegaCrit.Sts2.Core.Combat;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.Entities.Creatures;
using MegaCrit.Sts2.Core.Entities.Powers;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.HoverTips;
using MegaCrit.Sts2.Core.Localization.DynamicVars;
using MegaCrit.Sts2.Core.Models;
using STS2_Things.Compatibility;
using STS2_Things.Core.Models;
using STS2_Things.Monsters;

namespace STS2_Things.Powers;

/// <summary>
/// 红灯停 (Red Signal) — Active signal stance on <see cref="ThingsFoghornSignalman"/> on Red turns.
/// Skills, Powers, and Orbs are completely safe. Each Attack card played during the player turn
/// (in multiplayer, every <c>AttacksPerViolation</c> Attack cards: 1P=1, 2P=2, 3P=2, 4P=3) grants
/// +1 stack of <see cref="ThingsSignalViolationPower"/> (max 4 stacks), live-escalating his
/// <c>RED_HORN_MOVE</c> damage by +4 (A9: +5) per stack!
/// </summary>
public sealed class ThingsRedSignalPower : ThingsPowerModel
{
    private int _attacksProgress;

    public override PowerType Type => PowerType.Buff;

    public override PowerStackType StackType => PowerStackType.Single;

    public int AttacksProgress => _attacksProgress;

    private int ResolvedAttacksPerViolation =>
        IsMutable && Owner?.Monster is ThingsFoghornSignalman signalman
            ? signalman.GetAttacksPerViolation()
            : 1;

    protected override string SmartDescriptionLocKey
    {
        get
        {
            if (IsMutable)
                UpdateDynamicVars();
            return ResolvedAttacksPerViolation > 1
                ? "THINGS_RED_SIGNAL_POWER.multiplayerDescription"
                : base.SmartDescriptionLocKey;
        }
    }

    protected override IEnumerable<DynamicVar> CanonicalVars =>
    [
        new IntVar("RemainingAttacks", 1),
    ];

    protected override IEnumerable<IHoverTip> ExtraHoverTips =>
        new IHoverTip[]
        {
            HoverTipFactory.FromPower<ThingsSignalViolationPower>(),
            HoverTipFactory.FromPower<ThingsGreenSignalPower>(),
        }.DistinctBy(static tip => tip.Id);

    protected override void AfterCloned()
    {
        base.AfterCloned();
        _attacksProgress = 0;
    }

    public override Task AfterApplied(Creature? applier, CardModel? cardSource)
    {
        _attacksProgress = 0;
        UpdateDynamicVars();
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
            _attacksProgress = 0;
            UpdateDynamicVars();
        }
        return Task.CompletedTask;
    }

    public override async Task AfterCardPlayed(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        if (Owner == null || !Owner.IsAlive || CombatManager.Instance.IsOverOrEnding || ExternalCombatSimulationGuard.IsActive(Owner))
            return;

        if (CombatState?.CurrentSide != CombatSide.Player)
            return;

        if (!cardPlay.IsFirstInSeries || cardPlay.Card.Type != CardType.Attack)
            return;

        if (Owner.Monster is not ThingsFoghornSignalman signalman || !signalman.IsRedSignal || signalman.IsPerformingMove)
            return;

        int currentStacks = Owner.GetPowerAmount<ThingsSignalViolationPower>();
        if (currentStacks >= ThingsFoghornSignalman.MaxViolationStacks)
            return;

        int perStack = Math.Max(1, signalman.GetAttacksPerViolation());
        _attacksProgress++;
        if (_attacksProgress < perStack)
        {
            UpdateDynamicVars();
            return;
        }

        _attacksProgress -= perStack;
        UpdateDynamicVars();
        Flash();

        await PowerCmd.Apply<ThingsSignalViolationPower>(choiceContext, Owner, 1, Owner, null);
        await signalman.OnRedViolationTriggeredAsync();
    }

    internal void RefreshDisplay()
    {
        if (!IsMutable)
            return;

        UpdateDynamicVars();
    }

    private void UpdateDynamicVars()
    {
        if (!IsMutable)
            return;

        ThingsFoghornSignalman? signalman = Owner?.Monster as ThingsFoghornSignalman;
        int perStack = Math.Max(1, signalman?.GetAttacksPerViolation() ?? 1);
        DynamicVars["RemainingAttacks"].BaseValue = Math.Max(1, perStack - _attacksProgress);
    }
}
