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
using MegaCrit.Sts2.Core.Rooms;
using STS2_Things.Afflictions;
using STS2_Things.Compatibility;
using STS2_Things.Core.Models;

namespace STS2_Things.Powers;

/// <summary>
/// Permanent Phase-2 Sun Boss card-play cadence passive on “日与月” ("Sun and Moon").
/// Tracks each player's played cards independently across turns (never resets on turn end).
/// Every <see cref="CardInterval"/> cards a player plays, randomly afflicts 1 unafflicted card
/// in that player's Hand with <see cref="ThingsAflame"/> (<see cref="EmberPlays"/>).
/// </summary>
public sealed class ThingsSolarEmberCadencePower : ThingsPowerModel
{
    public const int CardInterval = 2;
    public const int EmberPlays = ThingsSolarScorchPower.DefaultEmberPlays;

    private Dictionary<Player, int> _cardsPlayedByPlayer = [];

    public override PowerType Type => PowerType.Buff;
    public override PowerStackType StackType => PowerStackType.Counter;
    public override bool ShouldScaleInMultiplayer => false;

    public int GetCardsPlayed(Player player) =>
        _cardsPlayedByPlayer.TryGetValue(player, out int count) ? Math.Clamp(count, 0, CardInterval - 1) : 0;

    public int GetCardsRemaining(Player player) =>
        Math.Clamp(CardInterval - GetCardsPlayed(player), 1, CardInterval);

    public override int DisplayAmount => !IsMutable ? CardInterval : GetLocalRemaining();

    public override Color AmountLabelColor =>
        IsMutable && GetLocalRemaining() <= 1 ? _debuffAmountLabelColor : _normalAmountLabelColor;

    protected override IEnumerable<DynamicVar> CanonicalVars =>
    [
        new IntVar("Interval", CardInterval),
        new IntVar("Remaining", CardInterval),
        new IntVar("EmberPlays", EmberPlays),
    ];

    protected override IEnumerable<IHoverTip> ExtraHoverTips =>
        HoverTipFactory.FromAffliction<ThingsAflame>(EmberPlays)
            .Append(HoverTipFactory.FromKeyword(CardKeyword.Exhaust))
            .DistinctBy(static t => t.Id);

    protected override string SmartDescriptionLocKey
    {
        get
        {
            if (IsMutable)
                UpdateDynamicVars();
            return base.SmartDescriptionLocKey;
        }
    }

    protected override void DeepCloneFields()
    {
        base.DeepCloneFields();
        _cardsPlayedByPlayer = new Dictionary<Player, int>(_cardsPlayedByPlayer);
    }

    protected override void AfterCloned()
    {
        base.AfterCloned();
        _cardsPlayedByPlayer = [];
    }

    public override Task AfterApplied(Creature? applier, CardModel? cardSource)
    {
        _cardsPlayedByPlayer.Clear();
        UpdateDynamicVars();
        InvokeDisplayAmountChanged();
        return Task.CompletedTask;
    }

    public override async Task AfterCardPlayed(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        if (!Owner.IsAlive ||
            CombatManager.Instance.IsOverOrEnding ||
            ExternalCombatSimulationGuard.IsActive(Owner))
        {
            return;
        }

        if (cardPlay.PlayIndex != 0)
            return;

        Player? actor = GetCardPlayActor(cardPlay);
        if (actor == null || actor.Creature.IsDead)
            return;

        int next = GetCardsPlayed(actor) + 1;
        if (next >= CardInterval)
        {
            _cardsPlayedByPlayer[actor] = 0;
            UpdateDynamicVars();
            InvokeDisplayAmountChanged();
            await ThingsCelestialCadenceHelper.TryIgniteRandomHandCardAsync(choiceContext, actor, cardPlay, EmberPlays);
            Flash();
            return;
        }

        _cardsPlayedByPlayer[actor] = next;
        UpdateDynamicVars();
        InvokeDisplayAmountChanged();
    }

    public override Task AfterRemoved(Creature oldOwner)
    {
        _cardsPlayedByPlayer.Clear();
        return Task.CompletedTask;
    }

    public override Task AfterCombatEnd(CombatRoom room)
    {
        _cardsPlayedByPlayer.Clear();
        return Task.CompletedTask;
    }

    private int GetLocalRemaining()
    {
        if (!IsMutable)
            return CardInterval;
        Player? displayPlayer = ThingsCelestialCadenceHelper.ResolveDisplayPlayer(Owner?.CombatState);
        return displayPlayer != null ? GetCardsRemaining(displayPlayer) : CardInterval;
    }

    private void UpdateDynamicVars()
    {
        if (!IsMutable)
            return;
        DynamicVars["Interval"].BaseValue = CardInterval;
        DynamicVars["Remaining"].BaseValue = GetLocalRemaining();
        DynamicVars["EmberPlays"].BaseValue = EmberPlays;
    }
}
