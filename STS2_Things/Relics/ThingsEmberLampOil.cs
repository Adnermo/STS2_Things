using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using MegaCrit.Sts2.Core.Combat;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.Entities.Players;
using MegaCrit.Sts2.Core.Entities.Relics;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.Helpers;
using MegaCrit.Sts2.Core.HoverTips;
using MegaCrit.Sts2.Core.Localization.DynamicVars;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Nodes.CommonUi;
using MegaCrit.Sts2.Core.Nodes.Rooms;
using MegaCrit.Sts2.Core.Nodes.Vfx;
using MegaCrit.Sts2.Core.Random;
using MegaCrit.Sts2.Core.Rooms;
using MegaCrit.Sts2.Core.Saves.Runs;
using MegaCrit.Sts2.Core.TestSupport;
using STS2_Things.Afflictions;
using STS2_Things.Core.Models;
using STS2_Things.Enchantments;
using STS2_Things.Monsters;
using STS2_Things.Platform;
using STS2_Things.Powers;
using STS2_Things.Visuals;

namespace STS2_Things.Relics;

/// <summary>
/// Event relic from 廊边提灯 (Corridor Lantern):
/// At the start of Turn 1 of your next combat, 2 random cards in your Hand become Aflame (着火):
/// they Retain in Hand at end of turn, extinguish when played or leaving Hand, and Exhaust if still
/// Aflame in Hand after 3 cards are played.
/// </summary>
public sealed class ThingsEmberLampOil : ThingsRelicModel
{
    public const int Duration = 1;
    public const int IgniteCardCount = 2;
    public const int EmberTicks = ThingsArsonist.EmberTickCount;

    private int _remainingCombats = Duration;
    private bool _appliedThisCombat;
    private bool _emberActive;
    private int _ticksRemaining;
    private HashSet<CardModel> _pendingExhaustCards = [];
    private HashSet<CardModel> _ignitedCards = [];

    public override RelicRarity Rarity => RelicRarity.Event;
    public override bool ShowCounter => true;
    public override int DisplayAmount => _emberActive ? _ticksRemaining : RemainingCombats;
    public override bool IsUsedUp => RemainingCombats <= 0;

    protected override IEnumerable<DynamicVar> CanonicalVars =>
    [
        new IntVar("Combats", Duration),
        new CardsVar(IgniteCardCount),
        new IntVar("Ticks", EmberTicks),
    ];

    protected override IEnumerable<IHoverTip> ExtraHoverTips =>
        HoverTipFactory.FromAffliction<ThingsAflame>();

    [SavedProperty]
    public int RemainingCombats
    {
        get => _remainingCombats;
        private set
        {
            AssertMutable();
            _remainingCombats = Math.Max(0, value);
            Refresh();
        }
    }

    [SavedProperty]
    public bool AppliedThisCombat
    {
        get => _appliedThisCombat;
        private set
        {
            AssertMutable();
            _appliedThisCombat = value;
            Refresh();
        }
    }

    private void Refresh()
    {
        DynamicVars["Combats"].BaseValue = RemainingCombats;
        Status = IsUsedUp
            ? RelicStatus.Disabled
            : (_emberActive || AppliedThisCombat) ? RelicStatus.Active : RelicStatus.Normal;
        InvokeDisplayAmountChanged();
    }

    internal void Extend() => RemainingCombats += Duration;

    protected override void DeepCloneFields()
    {
        base.DeepCloneFields();
        _pendingExhaustCards = [.. _pendingExhaustCards];
        _ignitedCards = [.. _ignitedCards];
    }

    protected override void AfterCloned()
    {
        base.AfterCloned();
        _emberActive = false;
        _ticksRemaining = 0;
        _pendingExhaustCards = [];
        _ignitedCards = [];
    }

    private bool HasActiveEnemyAflameController() =>
        Owner.Creature.GetPower<ThingsArsonistEmberPower>() is { Active: true, Pending: false }
        || Owner.Creature.GetPower<ThingsSolarScorchPower>() is { Active: true, Pending: false };

    public override async Task AfterPlayerTurnStartLate(PlayerChoiceContext choiceContext, Player player)
    {
        if (player != Owner || IsUsedUp || AppliedThisCombat || CombatManager.Instance.IsOverOrEnding || player.Creature.IsDead)
            return;

        PlayerCombatState? pcs = player.PlayerCombatState;
        if (pcs == null || pcs.TurnNumber != 1)
            return;

        AppliedThisCombat = true;

        AfflictionModel aflameModel = ModelDb.Affliction<ThingsAflame>();
        List<CardModel> ignitable = pcs.Hand.Cards
            .Where(card => card.Affliction == null && card.Enchantment is not ThingsSunscorched && aflameModel.CanAfflict(card))
            .ToList();

        List<CardModel> chosen = ignitable.Count > IgniteCardCount
            ? PickDeterministicCards(ignitable, IgniteCardCount, player.RunState.Rng.CombatCardSelection)
            : ignitable;

        _ignitedCards.Clear();
        if (chosen.Count > 0)
        {
            await CardCmd.AfflictAndPreview<ThingsAflame>(chosen, 1, CardPreviewStyle.None);
            foreach (CardModel card in chosen)
            {
                if (card.Affliction is ThingsAflame && card.Pile?.Type == PileType.Hand)
                {
                    _ignitedCards.Add(card);
                    NAflameCardOverlay.RefreshUrgency(card, 0f);
                }
            }
        }

        if (_ignitedCards.Count > 0)
        {
            _emberActive = true;
            _ticksRemaining = EmberTicks;
            _pendingExhaustCards.Clear();
            Flash();
            Refresh();
        }
    }

    public override Task BeforeFlush(PlayerChoiceContext choiceContext, Player player)
    {
        if (!_emberActive || player != Owner || CombatManager.Instance.IsOverOrEnding || player.Creature.IsDead)
            return Task.CompletedTask;

        foreach (CardModel card in _ignitedCards.ToArray())
        {
            if (card.Pile?.Type == PileType.Hand && card.Affliction is ThingsAflame)
            {
                card.GiveSingleTurnRetain();
            }
            else if (card.Pile?.Type is not (PileType.Hand or PileType.Play))
            {
                _ignitedCards.Remove(card);
            }
        }

        if (_ignitedCards.Count == 0)
        {
            _emberActive = false;
            _pendingExhaustCards.Clear();
            Refresh();
        }

        return Task.CompletedTask;
    }

    public override async Task AfterCardPlayed(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        if (!_emberActive || CombatManager.Instance.IsOverOrEnding || Owner.Creature.IsDead)
            return;

        if (Sts2VersionSeam.GetCardPlayActor(cardPlay) != Owner)
            return;

        CardModel card = cardPlay.Card;
        bool isFirstPlay = cardPlay.PlayIndex == 0;
        bool isLastPlay = cardPlay.PlayIndex >= cardPlay.PlayCount - 1
            || ThingsGreedyTome.HasPendingTransformAfterPlay(card);

        if (isLastPlay && _ignitedCards.Remove(card))
        {
            if (card.Affliction is ThingsAflame)
            {
                NAflameCardOverlay.PlayExtinguish(card);
                CardCmd.ClearAffliction(card);
            }
        }

        _ignitedCards.RemoveWhere(static c =>
            c.Affliction is not ThingsAflame || c.Pile?.Type is not (PileType.Hand or PileType.Play));

        if (_ignitedCards.Count == 0)
        {
            _emberActive = false;
            _pendingExhaustCards.Clear();
            Refresh();
            return;
        }

        if (HasActiveEnemyAflameController())
            return;

        bool shouldExhaustNow = false;
        if (isFirstPlay)
        {
            _ticksRemaining = Math.Max(0, _ticksRemaining - 1);
            float urgency = _ticksRemaining <= 1 ? 1.0f : (_ticksRemaining == 2 ? 0.45f : 0.0f);
            foreach (CardModel burningCard in _ignitedCards)
            {
                if (burningCard.Pile?.Type == PileType.Hand && burningCard.Affliction is ThingsAflame)
                {
                    NAflameCardOverlay.RefreshUrgency(burningCard, urgency);
                }
            }
            InvokeDisplayAmountChanged();

            if (_ticksRemaining <= 0)
            {
                if (isLastPlay)
                    shouldExhaustNow = true;
                else
                    _pendingExhaustCards.Add(card);
            }
        }
        else if (isLastPlay && (_pendingExhaustCards.Remove(card) || _ticksRemaining <= 0))
        {
            shouldExhaustNow = true;
        }

        if (shouldExhaustNow)
        {
            PlayerCombatState? pcs = Owner.PlayerCombatState;
            CardModel[] burning = pcs?.Hand.Cards
                .Where(c => _ignitedCards.Contains(c) && c.Affliction is ThingsAflame)
                .ToArray() ?? [];

            _emberActive = false;
            _pendingExhaustCards.Clear();
            _ignitedCards.Clear();
            Refresh();

            if (burning.Length > 0)
            {
                Flash();
                if (TestMode.IsOff && CombatManager.Instance.IsInProgress)
                {
                    SfxCmd.Play(ThingsArsonist.FlamethrowerSfx);
                    NCombatRoom.Instance?.CombatVfxContainer.AddChildSafely(NFireBurstVfx.Create(Owner.Creature, 0.75f));
                }

                foreach (CardModel burningCard in burning)
                {
                    if (CombatManager.Instance.IsOverOrEnding || Owner.Creature.IsDead)
                        break;
                    if (burningCard.Pile?.Type != PileType.Hand || burningCard.Affliction is not ThingsAflame)
                        continue;

                    NAflameCardOverlay.PlayBurnUp(burningCard);
                    CardCmd.ClearAffliction(burningCard);
                    await CardCmd.Exhaust(choiceContext, burningCard);
                }
            }

            return;
        }

        if (_ticksRemaining > 0 && isLastPlay)
        {
            _ignitedCards.RemoveWhere(static c =>
                c.Pile?.Type != PileType.Hand || c.Affliction is not ThingsAflame);
            if (_ignitedCards.Count == 0)
            {
                _emberActive = false;
                _pendingExhaustCards.Clear();
                Refresh();
            }
        }
    }

    public override Task AfterCardChangedPiles(CardModel card, PileType oldPileType, AbstractModel? clonedBy)
    {
        if (!_emberActive || card.Owner != Owner || !_ignitedCards.Contains(card))
            return Task.CompletedTask;

        if (card.Pile?.Type is not (PileType.Hand or PileType.Play))
        {
            _ignitedCards.Remove(card);
            if (card.Affliction is ThingsAflame)
            {
                CardCmd.ClearAffliction(card);
            }
        }

        if (!CombatManager.Instance.IsOverOrEnding && !Owner.Creature.IsDead)
        {
            bool anyRemaining = _ignitedCards.Any(static c =>
                c.Affliction is ThingsAflame && c.Pile?.Type is PileType.Hand or PileType.Play);
            if (!anyRemaining)
            {
                _emberActive = false;
                _pendingExhaustCards.Clear();
                _ignitedCards.Clear();
                Refresh();
            }
        }

        return Task.CompletedTask;
    }

    public override Task AfterCombatEnd(CombatRoom room)
    {
        _emberActive = false;
        _ticksRemaining = 0;
        _pendingExhaustCards.Clear();
        _ignitedCards.Clear();

        if (AppliedThisCombat)
        {
            RemainingCombats--;
            AppliedThisCombat = false;
        }

        Refresh();
        return Task.CompletedTask;
    }

    private static List<CardModel> PickDeterministicCards(List<CardModel> pool, int count, Rng rng)
    {
        List<CardModel> remaining = [.. pool];
        List<CardModel> picked = new(Math.Min(count, remaining.Count));
        while (picked.Count < count && remaining.Count > 0)
        {
            int idx = rng.NextInt(0, remaining.Count);
            picked.Add(remaining[idx]);
            remaining.RemoveAt(idx);
        }

        return picked;
    }
}
