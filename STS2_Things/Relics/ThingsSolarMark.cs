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
using MegaCrit.Sts2.Core.Models.Powers;
using MegaCrit.Sts2.Core.Nodes.CommonUi;
using MegaCrit.Sts2.Core.Nodes.Rooms;
using MegaCrit.Sts2.Core.Nodes.Vfx;
using MegaCrit.Sts2.Core.Rooms;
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
/// Event relic from 晨昏分界线 (Line of Dawn and Dusk) Option 1:
/// At the start of each odd-numbered turn, gain 3 temporary Strength and draw 1 additional card.
/// Downside: the first 2 cards you draw each odd-numbered turn become Aflame (<see cref="ThingsAflame"/>).
/// </summary>
public sealed class ThingsSolarMark : ThingsRelicModel
{
    public const int TempStrengthGain = 3;
    public const int ExtraDraw = 1;
    public const int IgniteDrawCount = 2;
    public const int EmberTicks = ThingsArsonist.EmberTickCount;

    private const int MaxCloneChainDepth = 16;

    private int _lastDrawTurn;
    private int _drawnThisTurn;
    private Dictionary<CardModel, int> _ignitedTicks = [];
    private HashSet<CardModel> _retiredIgnitedCards = [];
    private Dictionary<CardModel, HashSet<CardModel>> _pendingExhaustByPlayed = [];

    public override RelicRarity Rarity => RelicRarity.Event;

    protected override IEnumerable<DynamicVar> CanonicalVars =>
    [
        new PowerVar<StrengthPower>(TempStrengthGain),
        new CardsVar("ExtraDraw", ExtraDraw),
        new CardsVar("IgniteCount", IgniteDrawCount),
        new IntVar("Ticks", EmberTicks),
    ];

    protected override IEnumerable<IHoverTip> ExtraHoverTips =>
        new[] { HoverTipFactory.FromPower<StrengthPower>() }
            .Concat(HoverTipFactory.FromAffliction<ThingsAflame>(EmberTicks))
            .Append(HoverTipFactory.FromKeyword(CardKeyword.Exhaust))
            .DistinctBy(static tip => tip.Id);

    private bool IsOddTurn =>
        Owner.PlayerCombatState is { TurnNumber: > 0 and var turn } && (turn % 2 == 1);

    internal bool TracksCard(CardModel card) => _ignitedTicks.ContainsKey(card);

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
            && ((r is ThingsEmberLampOil oil && oil.TracksCard(card))
                || (r is ThingsSolarMark mark && mark.TracksCard(card))));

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

    protected override void DeepCloneFields()
    {
        base.DeepCloneFields();
        _ignitedTicks = new Dictionary<CardModel, int>(_ignitedTicks);
        _retiredIgnitedCards = [.. _retiredIgnitedCards];
        _pendingExhaustByPlayed = _pendingExhaustByPlayed.ToDictionary(
            static kv => kv.Key,
            static kv => new HashSet<CardModel>(kv.Value));
    }

    protected override void AfterCloned()
    {
        base.AfterCloned();
        _lastDrawTurn = 0;
        _drawnThisTurn = 0;
        _ignitedTicks = [];
        _retiredIgnitedCards = [];
        _pendingExhaustByPlayed = [];
    }

    private void ClearCombatState()
    {
        _lastDrawTurn = 0;
        _drawnThisTurn = 0;
        _ignitedTicks.Clear();
        _retiredIgnitedCards.Clear();
        _pendingExhaustByPlayed.Clear();
        Status = RelicStatus.Normal;
    }

    private void RetireIgnitedCard(CardModel card)
    {
        if (_ignitedTicks.Remove(card))
            _retiredIgnitedCards.Add(card);
        RemovePendingExhaustCard(card);
    }

    public override decimal ModifyHandDraw(Player player, decimal count)
    {
        if (player != Owner || !IsOddTurn)
            return count;

        return count + DynamicVars["ExtraDraw"].BaseValue;
    }

    public override Task AfterModifyingHandDraw()
    {
        Flash();
        return Task.CompletedTask;
    }

    public override Task BeforeHandDraw(Player player, PlayerChoiceContext choiceContext, ICombatState combatState)
    {
        if (player != Owner)
            return Task.CompletedTask;

        int turn = Owner.PlayerCombatState?.TurnNumber ?? 0;
        if (turn != _lastDrawTurn)
        {
            _lastDrawTurn = turn;
            _drawnThisTurn = 0;
        }
        Status = IsOddTurn ? RelicStatus.Active : RelicStatus.Normal;
        return Task.CompletedTask;
    }

    public override async Task AfterPlayerTurnStart(PlayerChoiceContext choiceContext, Player player)
    {
        if (player != Owner || CombatManager.Instance.IsOverOrEnding || Owner.Creature.IsDead)
            return;

        Status = IsOddTurn ? RelicStatus.Active : RelicStatus.Normal;
        if (!IsOddTurn)
            return;

        Flash();
        await PowerCmd.Apply<ThingsSolarMarkPower>(
            choiceContext,
            Owner.Creature,
            DynamicVars.Strength.BaseValue,
            Owner.Creature,
            null);
    }

    public override async Task AfterCardDrawn(PlayerChoiceContext choiceContext, CardModel card, bool fromHandDraw)
    {
        if (card.Owner != Owner || CombatManager.Instance.IsOverOrEnding || Owner.Creature.IsDead)
            return;

        int turn = Owner.PlayerCombatState?.TurnNumber ?? 0;
        if (turn != _lastDrawTurn)
        {
            _lastDrawTurn = turn;
            _drawnThisTurn = 0;
        }

        if (turn <= 0 || turn % 2 != 1)
            return;

        _drawnThisTurn++;
        if (_drawnThisTurn > DynamicVars["IgniteCount"].IntValue)
            return;

        // Avoid double-managing cards that already carry Sunscorched (日炙) or another affliction.
        if (card.Pile?.Type != PileType.Hand || card.Affliction != null || card.Enchantment is ThingsSunscorched)
            return;

        AfflictionModel aflameModel = ModelDb.Affliction<ThingsAflame>();
        if (!aflameModel.CanAfflict(card))
            return;

        await CardCmd.AfflictAndPreview<ThingsAflame>([card], EmberTicks, CardPreviewStyle.None);
        if (card.Affliction is ThingsAflame aflame)
        {
            _ignitedTicks[card] = aflame.Amount;
            _retiredIgnitedCards.Remove(card);
            NAflameCardOverlay.RefreshUrgency(card, ThingsAflame.GetUrgency(aflame.Amount));
            Flash();
        }
    }

    private void RemovePendingExhaustCard(CardModel card)
    {
        foreach (HashSet<CardModel> queued in _pendingExhaustByPlayed.Values)
            queued.Remove(card);
    }

    public override async Task AfterCardPlayed(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        if (_ignitedTicks.Count == 0 || CombatManager.Instance.IsOverOrEnding || Owner.Creature.IsDead)
            return;

        if (Sts2VersionSeam.GetCardPlayActor(cardPlay) != Owner)
            return;

        CardModel played = cardPlay.Card;
        bool isFirstPlay = cardPlay.PlayIndex == 0;
        bool isLastPlay = cardPlay.PlayIndex >= cardPlay.PlayCount - 1
            || ThingsGreedyTome.HasPendingTransformAfterPlay(played);

        if (_ignitedTicks.ContainsKey(played) && isLastPlay)
        {
            if (played.Affliction is ThingsAflame)
            {
                NAflameCardOverlay.PlayExtinguish(played);
                CardCmd.ClearAffliction(played);
            }
            RetireIgnitedCard(played);
        }

        foreach (CardModel tracked in _ignitedTicks.Keys.ToArray())
        {
            if (ReferenceEquals(tracked, played))
                continue;
            if (tracked.Affliction is not ThingsAflame || !ThingsAflame.IsInCombatCycle(tracked))
            {
                RetireIgnitedCard(tracked);
            }
        }

        IReadOnlyList<CardModel> handCards = Owner.PlayerCombatState?.Hand.Cards ?? [];
        List<CardModel> toExhaustNow = [];
        if (isFirstPlay)
        {
            foreach (CardModel burning in handCards)
            {
                if (ReferenceEquals(burning, played) || HasActiveEnemyAflameController(burning) || !_ignitedTicks.ContainsKey(burning))
                    continue;
                if (burning.Affliction is not ThingsAflame aflame)
                {
                    RetireIgnitedCard(burning);
                    continue;
                }

                int next = Math.Max(0, aflame.Amount - 1);
                if (next > 0)
                {
                    aflame.Amount = next;
                    _ignitedTicks[burning] = next;
                    NAflameCardOverlay.RefreshUrgency(burning, ThingsAflame.GetUrgency(next));
                }
                else
                {
                    // Keep Amount at 1 while waiting for isLastPlay on multi-play cards so card text never flashes 0.
                    if (aflame.Amount != 1)
                        aflame.Amount = 1;
                    _ignitedTicks[burning] = 0;
                    NAflameCardOverlay.RefreshUrgency(burning, ThingsAflame.GetUrgency(1));

                    if (isLastPlay)
                    {
                        toExhaustNow.Add(burning);
                    }
                    else
                    {
                        if (!_pendingExhaustByPlayed.TryGetValue(played, out HashSet<CardModel>? queued))
                        {
                            queued = [];
                            _pendingExhaustByPlayed[played] = queued;
                        }
                        queued.Add(burning);
                    }
                }
            }
        }
        else if (isLastPlay && _pendingExhaustByPlayed.Remove(played, out HashSet<CardModel>? deferred))
        {
            foreach (CardModel burning in handCards)
            {
                if (deferred.Contains(burning) &&
                    _ignitedTicks.ContainsKey(burning) &&
                    burning.Affliction is ThingsAflame)
                {
                    toExhaustNow.Add(burning);
                }
            }
        }

        if (toExhaustNow.Count == 0)
            return;

        Flash();
        if (TestMode.IsOff && CombatManager.Instance.IsInProgress)
        {
            SfxCmd.Play(ThingsArsonist.FlamethrowerSfx);
            NCombatRoom.Instance?.CombatVfxContainer.AddChildSafely(NFireBurstVfx.Create(Owner.Creature, 0.75f));
        }

        foreach (CardModel burning in toExhaustNow)
        {
            RetireIgnitedCard(burning);
            if (CombatManager.Instance.IsOverOrEnding || Owner.Creature.IsDead)
                break;
            if (burning.Pile?.Type != PileType.Hand || burning.Affliction is not ThingsAflame)
                continue;

            NAflameCardOverlay.PlayBurnUp(burning);
            CardCmd.ClearAffliction(burning);
            await CardCmd.Exhaust(choiceContext, burning);
        }
    }

    public override Task AfterCardChangedPiles(CardModel card, PileType oldPileType, AbstractModel? clonedBy)
    {
        if (card.Owner != Owner)
            return Task.CompletedTask;

        if (!_ignitedTicks.ContainsKey(card))
        {
            TryHandleClonedAflameCard(card, oldPileType, clonedBy);
            return Task.CompletedTask;
        }

        if (card.Pile?.Type == PileType.Hand && card.Affliction is ThingsAflame aflame)
        {
            _ignitedTicks[card] = aflame.Amount;
            NAflameCardOverlay.RefreshUrgency(card, ThingsAflame.GetUrgency(aflame.Amount));
            return Task.CompletedTask;
        }

        if (!ThingsAflame.IsInCombatCycle(card))
        {
            RetireIgnitedCard(card);
            if (card.Affliction is ThingsAflame)
            {
                CardCmd.ClearAffliction(card);
            }
            return Task.CompletedTask;
        }

        if (card.Pile?.Type is not (PileType.Hand or PileType.Play))
        {
            RemovePendingExhaustCard(card);
            if (card.Affliction is ThingsAflame remainingAflame)
                _ignitedTicks[card] = remainingAflame.Amount;
        }

        return Task.CompletedTask;
    }

    /// <summary>
    /// Adopts cloned cards carrying a deep-cloned <see cref="ThingsAflame"/> affliction that originated
    /// from this relic (preserving the clone's remaining countdown so clones never become permanently
    /// burning orphans). Clears the affliction instead if the clone lands outside the combat cycle (e.g.
    /// Exhaust, Deck, or Limbo) or combat is ending, and never hijacks <see cref="ThingsSunscorched"/>,
    /// sibling <see cref="ThingsEmberLampOil"/> cards, or enemy-applied aflame afflictions.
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
            if (_ignitedTicks.ContainsKey(ancestor))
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
            && (_ignitedTicks.Keys.Any(c => c.Id == card.Id)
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

        _ignitedTicks[card] = aflame.Amount;
        _retiredIgnitedCards.Remove(card);
        if (card.Pile?.Type == PileType.Hand)
        {
            NAflameCardOverlay.RefreshUrgency(card, ThingsAflame.GetUrgency(aflame.Amount));
        }
    }

    public override Task AfterCombatEnd(CombatRoom room)
    {
        ClearCombatState();
        return Task.CompletedTask;
    }
}
