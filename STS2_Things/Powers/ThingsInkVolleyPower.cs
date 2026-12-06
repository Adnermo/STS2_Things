using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using MegaCrit.Sts2.Core.Combat;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.Entities.Powers;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.Localization.DynamicVars;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.ValueProps;
using STS2_Things.Core.Models;

namespace STS2_Things.Powers;

/// <summary>
/// 墨印齐鸣 (Ink-Stained Volley) — Power stamp buff for 「手订残卷」 (<see cref="Cards.ThingsBoundFolio"/>).
/// Persists across turns: every <see cref="TriggerThreshold"/> cards played triggers
/// <see cref="PowerModel.Amount"/> unpowered AoE damage to all hittable enemies.
/// </summary>
public sealed class ThingsInkVolleyPower : ThingsPowerModel
{
    public const int TriggerThreshold = 3;
    public const int DefaultDamageAmount = 8;

    private int _cardsProgress;
    private Dictionary<CardModel, int> _trackedPendingPlays = new();

    public override PowerType Type => PowerType.Buff;
    public override PowerStackType StackType => PowerStackType.Counter;
    public override bool ShouldScaleInMultiplayer => false;

    protected override IEnumerable<DynamicVar> CanonicalVars =>
    [
        new IntVar("TriggerCount", TriggerThreshold),
        new IntVar("CardsLeft", TriggerThreshold),
    ];

    protected override string SmartDescriptionLocKey
    {
        get
        {
            if (IsMutable)
                DynamicVars["CardsLeft"].BaseValue = Math.Max(1, TriggerThreshold - _cardsProgress);
            return base.SmartDescriptionLocKey;
        }
    }

    protected override void AfterCloned()
    {
        base.AfterCloned();
        _cardsProgress = 0;
        _trackedPendingPlays.Clear();
        DynamicVars["CardsLeft"].BaseValue = TriggerThreshold;
    }

    protected override void DeepCloneFields()
    {
        base.DeepCloneFields();
        _trackedPendingPlays = new();
    }

    public override Task BeforeCardPlayed(CardPlay cardPlay)
    {
        if (CombatManager.Instance.IsOverOrEnding || GetCardPlayActor(cardPlay).Creature != Owner || Amount <= 0)
            return Task.CompletedTask;

        _trackedPendingPlays.TryGetValue(cardPlay.Card, out int count);
        _trackedPendingPlays[cardPlay.Card] = count + 1;
        return Task.CompletedTask;
    }

    public override async Task AfterCardPlayed(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        if (GetCardPlayActor(cardPlay).Creature != Owner ||
            !_trackedPendingPlays.TryGetValue(cardPlay.Card, out int pending) ||
            pending <= 0)
        {
            return;
        }

        if (pending == 1)
            _trackedPendingPlays.Remove(cardPlay.Card);
        else
            _trackedPendingPlays[cardPlay.Card] = pending - 1;

        _cardsProgress++;
        if (_cardsProgress >= TriggerThreshold)
        {
            _cardsProgress = 0;
            DynamicVars["CardsLeft"].BaseValue = TriggerThreshold;
            InvokeDisplayAmountChanged();

            if (Owner.IsAlive && !CombatManager.Instance.IsOverOrEnding && CombatState != null && Amount > 0)
            {
                Flash();
                await CreatureCmd.Damage(
                    choiceContext,
                    CombatState.HittableEnemies,
                    Amount,
                    ValueProp.Unpowered,
                    Owner);
            }
        }
        else
        {
            DynamicVars["CardsLeft"].BaseValue = TriggerThreshold - _cardsProgress;
            InvokeDisplayAmountChanged();
        }
    }
}
