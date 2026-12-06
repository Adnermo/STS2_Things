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
/// each card keeps its own countdown (3 plays while in Hand) across turns and Draw/Discard piles without
/// forcing Retain, extinguishes when played or Exhausted, and Exhausts if still Aflame in Hand upon hitting 0.
/// </summary>
public sealed class ThingsEmberLampOil : ThingsRelicModel
{
    public const int Duration = 1;
    public const int IgniteCardCount = 2;
    public const int EmberTicks = ThingsArsonist.EmberTickCount;

    private const int MaxCloneChainDepth = 16;

    private int _remainingCombats = Duration;
    private bool _appliedThisCombat;
    private bool _emberActive;
    private Dictionary<CardModel, HashSet<CardModel>> _pendingExhaustByPlayed = [];
    private HashSet<CardModel> _ignitedCards = [];
    private HashSet<CardModel> _retiredIgnitedCards = [];

    public override RelicRarity Rarity => RelicRarity.Event;
    public override bool ShowCounter => true;
    public override int DisplayAmount => _emberActive ? ComputeActiveDisplayAmount() : RemainingCombats;
    public override bool IsUsedUp => RemainingCombats <= 0;

    protected override IEnumerable<DynamicVar> CanonicalVars =>
    [
        new IntVar("Combats", Duration),
        new CardsVar(IgniteCardCount),
        new IntVar("Ticks", EmberTicks),
    ];

    protected override IEnumerable<IHoverTip> ExtraHoverTips =>
        HoverTipFactory.FromAffliction<ThingsAflame>(EmberTicks);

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
        _pendingExhaustByPlayed = _pendingExhaustByPlayed.ToDictionary(
            static kv => kv.Key,
            static kv => new HashSet<CardModel>(kv.Value));
        _ignitedCards = [.. _ignitedCards];
        _retiredIgnitedCards = [.. _retiredIgnitedCards];
    }

    protected override void AfterCloned()
    {
        base.AfterCloned();
        _emberActive = false;
        _pendingExhaustByPlayed = [];
        _ignitedCards = [];
        _retiredIgnitedCards = [];
    }

    private int ComputeActiveDisplayAmount()
    {
        int minInHand = int.MaxValue;
        int minInCycle = int.MaxValue;
        foreach (CardModel card in _ignitedCards)
        {
            if (card.Affliction is not ThingsAflame aflame || !ThingsAflame.IsInCombatCycle(card))
                continue;

            int amount = Math.Max(1, aflame.Amount);
            if (card.Pile?.Type == PileType.Hand)
            {
                if (amount < minInHand)
                    minInHand = amount;
            }
            else if (amount < minInCycle)
            {
                minInCycle = amount;
            }
        }

        if (minInHand != int.MaxValue)
            return minInHand;
        if (minInCycle != int.MaxValue)
            return minInCycle;
        return 0;
    }

    internal bool TracksCard(CardModel card) => _ignitedCards.Contains(card);

    private void DeactivateEmber()
    {
        _emberActive = false;
        _pendingExhaustByPlayed.Clear();
        _retiredIgnitedCards.UnionWith(_ignitedCards);
        _ignitedCards.Clear();
        Refresh();
    }

    private void RemovePendingExhaustCard(CardModel card)
    {
        foreach (HashSet<CardModel> queued in _pendingExhaustByPlayed.Values)
            queued.Remove(card);
    }

    private bool RetireIgnitedCard(CardModel card)
    {
        RemovePendingExhaustCard(card);
        if (!_ignitedCards.Remove(card))
            return false;

        _retiredIgnitedCards.Add(card);
        return true;
    }

    private void PruneInactiveIgnitedCards(CardModel? skipCard)
    {
        foreach (CardModel card in _ignitedCards.ToArray())
        {
            if (skipCard != null && ReferenceEquals(card, skipCard))
                continue;

            if (card.Affliction is not ThingsAflame || !ThingsAflame.IsInCombatCycle(card))
            {
                RetireIgnitedCard(card);
            }
        }
    }

    private bool HasActiveEnemyAflameController(CardModel card) =>
        Owner.Creature.GetPower<ThingsArsonistEmberPower>()?.OwnsCard(card) == true
        || Owner.Creature.GetPower<ThingsSolarScorchPower>()?.OwnsCard(card) == true;

    private bool HasAnyEnemyAflameSource() =>
        Owner.Creature.GetPower<ThingsArsonistEmberPower>() != null
        || Owner.Creature.GetPower<ThingsSolarScorchPower>() != null
        || Owner.Creature.CombatState?.Enemies.Any(static e => e.IsAlive && e.Monster is ThingsTwinAstrolabe) == true;

    private bool IsTrackedByOtherAflameRelic(CardModel card) =>
        Owner.Relics.Any(r =>
            !ReferenceEquals(r, this)
            && ((r is ThingsSolarMark mark && mark.TracksCard(card))
                || (r is ThingsEmberLampOil oil && oil.TracksCard(card))));

    private bool IsAncestorTrackedByOtherAflameRelic(CardModel card)
    {
        CardModel? ancestor = card.CloneOf;
        for (int depth = 0; depth < MaxCloneChainDepth && ancestor != null; depth++)
        {
            if (IsTrackedByOtherAflameRelic(ancestor))
                return true;
            ancestor = ancestor.CloneOf;
        }

        return false;
    }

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
        _retiredIgnitedCards.Clear();
        if (chosen.Count > 0)
        {
            await CardCmd.AfflictAndPreview<ThingsAflame>(chosen, EmberTicks, CardPreviewStyle.None);
            foreach (CardModel card in chosen)
            {
                if (card.Affliction is ThingsAflame aflame && card.Pile?.Type == PileType.Hand)
                {
                    _ignitedCards.Add(card);
                    _retiredIgnitedCards.Remove(card);
                    NAflameCardOverlay.RefreshUrgency(card, ThingsAflame.GetUrgency(aflame.Amount));
                }
            }
        }

        if (_ignitedCards.Count > 0)
        {
            _emberActive = true;
            _pendingExhaustByPlayed.Clear();
            Flash();
            Refresh();
        }
    }

    public override async Task AfterCardPlayed(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        if (!_emberActive || CombatManager.Instance.IsOverOrEnding || Owner.Creature.IsDead)
            return;

        if (Sts2VersionSeam.GetCardPlayActor(cardPlay) != Owner)
            return;

        CardModel played = cardPlay.Card;
        bool isFirstPlay = cardPlay.PlayIndex == 0;
        bool isLastPlay = cardPlay.PlayIndex >= cardPlay.PlayCount - 1
            || ThingsGreedyTome.HasPendingTransformAfterPlay(played);

        if (isLastPlay && RetireIgnitedCard(played))
        {
            if (played.Affliction is ThingsAflame)
            {
                NAflameCardOverlay.PlayExtinguish(played);
                CardCmd.ClearAffliction(played);
            }
        }

        PruneInactiveIgnitedCards(played);

        if (_ignitedCards.Count == 0)
        {
            DeactivateEmber();
            return;
        }

        IReadOnlyList<CardModel> handCards = Owner.PlayerCombatState?.Hand.Cards ?? [];
        List<CardModel> toExhaustNow = [];
        if (isFirstPlay)
        {
            foreach (CardModel burningCard in handCards)
            {
                if (ReferenceEquals(burningCard, played) ||
                    HasActiveEnemyAflameController(burningCard) ||
                    !_ignitedCards.Contains(burningCard))
                {
                    continue;
                }

                if (burningCard.Affliction is not ThingsAflame aflame)
                {
                    RetireIgnitedCard(burningCard);
                    continue;
                }

                int next = Math.Max(0, aflame.Amount - 1);
                if (next > 0)
                {
                    aflame.Amount = next;
                    NAflameCardOverlay.RefreshUrgency(burningCard, ThingsAflame.GetUrgency(next));
                }
                else
                {
                    // Keep Amount at 1 while waiting for isLastPlay on multi-play cards so card text never flashes 0.
                    if (aflame.Amount != 1)
                        aflame.Amount = 1;
                    NAflameCardOverlay.RefreshUrgency(burningCard, ThingsAflame.GetUrgency(1));

                    if (isLastPlay)
                    {
                        toExhaustNow.Add(burningCard);
                    }
                    else
                    {
                        if (!_pendingExhaustByPlayed.TryGetValue(played, out HashSet<CardModel>? queued))
                        {
                            queued = [];
                            _pendingExhaustByPlayed[played] = queued;
                        }
                        queued.Add(burningCard);
                    }
                }
            }
        }
        else if (isLastPlay && _pendingExhaustByPlayed.Remove(played, out HashSet<CardModel>? deferred))
        {
            foreach (CardModel burningCard in handCards)
            {
                if (deferred.Contains(burningCard) &&
                    _ignitedCards.Contains(burningCard) &&
                    burningCard.Affliction is ThingsAflame)
                {
                    toExhaustNow.Add(burningCard);
                }
            }
        }

        if (toExhaustNow.Count > 0)
        {
            Flash();
            if (TestMode.IsOff && CombatManager.Instance.IsInProgress)
            {
                SfxCmd.Play(ThingsArsonist.FlamethrowerSfx);
                NCombatRoom.Instance?.CombatVfxContainer.AddChildSafely(NFireBurstVfx.Create(Owner.Creature, 0.75f));
            }

            foreach (CardModel burningCard in toExhaustNow)
            {
                RetireIgnitedCard(burningCard);
                if (CombatManager.Instance.IsOverOrEnding || Owner.Creature.IsDead)
                    break;
                if (burningCard.Pile?.Type != PileType.Hand || burningCard.Affliction is not ThingsAflame)
                    continue;

                NAflameCardOverlay.PlayBurnUp(burningCard);
                CardCmd.ClearAffliction(burningCard);
                await CardCmd.Exhaust(choiceContext, burningCard);
            }
        }

        PruneInactiveIgnitedCards(isLastPlay ? null : played);

        if (_ignitedCards.Count == 0)
        {
            DeactivateEmber();
        }
        else
        {
            InvokeDisplayAmountChanged();
        }
    }

    public override Task AfterCardChangedPiles(CardModel card, PileType oldPileType, AbstractModel? clonedBy)
    {
        if (card.Owner != Owner)
            return Task.CompletedTask;

        if (!_ignitedCards.Contains(card))
        {
            TryHandleClonedAflameCard(card, oldPileType, clonedBy);
            return Task.CompletedTask;
        }

        if (!_emberActive)
            return Task.CompletedTask;

        if (card.Pile?.Type == PileType.Hand && card.Affliction is ThingsAflame aflame)
        {
            NAflameCardOverlay.RefreshUrgency(card, ThingsAflame.GetUrgency(aflame.Amount));
            InvokeDisplayAmountChanged();
            return Task.CompletedTask;
        }

        if (card.Pile?.Type is not (PileType.Hand or PileType.Play))
        {
            RemovePendingExhaustCard(card);
        }

        if (!ThingsAflame.IsInCombatCycle(card))
        {
            RetireIgnitedCard(card);
            if (card.Affliction is ThingsAflame)
            {
                CardCmd.ClearAffliction(card);
            }
        }

        if (!CombatManager.Instance.IsOverOrEnding && !Owner.Creature.IsDead)
        {
            bool anyRemaining = _ignitedCards.Any(static c =>
                c.Affliction is ThingsAflame && ThingsAflame.IsInCombatCycle(c));
            if (!anyRemaining)
            {
                DeactivateEmber();
            }
            else
            {
                InvokeDisplayAmountChanged();
            }
        }

        return Task.CompletedTask;
    }

    /// <summary>
    /// Adopts cloned cards carrying a deep-cloned <see cref="ThingsAflame"/> affliction that originated
    /// from this relic (preserving the clone's remaining countdown and re-enabling <see cref="_emberActive"/>
    /// if the source card was already retired before the clone entered combat, so clones never become
    /// permanently burning orphans). Clears the affliction instead if the clone lands outside the combat
    /// cycle (e.g. Exhaust, Deck, or Limbo) or combat is ending, and never hijacks <see cref="ThingsSunscorched"/>,
    /// sibling <see cref="ThingsSolarMark"/> cards, or enemy-applied aflame afflictions.
    /// Note: vanilla combat clone paths (<c>DualWield</c>, <c>Anger</c>, <c>Growth</c>, <c>ThingsPrismPhial</c>)
    /// pass <c>clonedBy: null</c> with <see cref="CardModel.CloneOf"/> populated; gating on
    /// <c>clonedBy != null</c>, <c>oldPileType == PileType.None</c> (new add), or
    /// <c>oldPileType == card.Pile?.Type</c> (in-place <c>CardCmd.Transform</c>) prevents re-adopting
    /// an extinguished clone on later pile transitions if an enemy re-ignites it.
    /// </summary>
    private void TryHandleClonedAflameCard(CardModel card, PileType oldPileType, AbstractModel? clonedBy)
    {
        if (card.Affliction is not ThingsAflame aflame || card.Enchantment is ThingsSunscorched)
            return;

        bool isCloneEntry = clonedBy != null
            || (card.IsClone && (oldPileType == PileType.None || oldPileType == card.Pile?.Type));
        if (!isCloneEntry || HasActiveEnemyAflameController(card) || IsTrackedByOtherAflameRelic(card))
            return;

        bool matchesActive = false;
        bool matchesRetired = false;
        CardModel? ancestor = card.CloneOf;
        for (int depth = 0; depth < MaxCloneChainDepth && ancestor != null; depth++)
        {
            if (_ignitedCards.Contains(ancestor))
            {
                matchesActive = true;
                break;
            }

            if (_retiredIgnitedCards.Contains(ancestor) && ancestor.Affliction is not ThingsAflame)
            {
                matchesRetired = true;
            }

            ancestor = ancestor.CloneOf;
        }

        bool matchesUnlinkedClone = clonedBy != null
            && card.CloneOf == null
            && (_ignitedCards.Any(c => c.Id == card.Id)
                || _retiredIgnitedCards.Any(c => c.Id == card.Id && c.Affliction is not ThingsAflame));

        if (!matchesActive
            && !((matchesRetired || matchesUnlinkedClone)
                && !HasAnyEnemyAflameSource()
                && !IsAncestorTrackedByOtherAflameRelic(card)))
        {
            return;
        }

        if (CombatManager.Instance.IsOverOrEnding || Owner.Creature.IsDead || !ThingsAflame.IsInCombatCycle(card))
        {
            CardCmd.ClearAffliction(card);
            return;
        }

        _ignitedCards.Add(card);
        _retiredIgnitedCards.Remove(card);
        if (!_emberActive)
        {
            _emberActive = true;
            Refresh();
        }
        else
        {
            InvokeDisplayAmountChanged();
        }

        if (card.Pile?.Type == PileType.Hand)
        {
            NAflameCardOverlay.RefreshUrgency(card, ThingsAflame.GetUrgency(aflame.Amount));
        }
    }

    public override Task AfterCombatEnd(CombatRoom room)
    {
        _emberActive = false;
        _pendingExhaustByPlayed.Clear();
        _ignitedCards.Clear();
        _retiredIgnitedCards.Clear();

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
