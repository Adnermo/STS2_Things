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

    private int _lastDrawTurn;
    private int _drawnThisTurn;
    private Dictionary<CardModel, int> _ignitedTicks = [];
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
            .Concat(HoverTipFactory.FromAffliction<ThingsAflame>())
            .Append(HoverTipFactory.FromKeyword(CardKeyword.Exhaust))
            .Append(HoverTipFactory.FromKeyword(CardKeyword.Retain))
            .DistinctBy(static tip => tip.Id);

    private bool IsOddTurn =>
        Owner.PlayerCombatState is { TurnNumber: > 0 and var turn } && (turn % 2 == 1);

    private bool HasActiveEnemyAflameController(CardModel card) =>
        Owner.Creature.GetPower<ThingsArsonistEmberPower>() is { Active: true, Pending: false }
        || (Owner.Creature.GetPower<ThingsSolarScorchPower>() is { } scorch && scorch.OwnsCard(card));

    protected override void DeepCloneFields()
    {
        base.DeepCloneFields();
        _ignitedTicks = new Dictionary<CardModel, int>(_ignitedTicks);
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
        _pendingExhaustByPlayed = [];
    }

    private void ClearCombatState()
    {
        _lastDrawTurn = 0;
        _drawnThisTurn = 0;
        _ignitedTicks.Clear();
        _pendingExhaustByPlayed.Clear();
        Status = RelicStatus.Normal;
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

        await CardCmd.AfflictAndPreview<ThingsAflame>([card], 1, CardPreviewStyle.None);
        if (card.Affliction is ThingsAflame)
        {
            _ignitedTicks[card] = EmberTicks;
            NAflameCardOverlay.RefreshUrgency(card, 0f);
            Flash();
        }
    }

    public override Task BeforeFlush(PlayerChoiceContext choiceContext, Player player)
    {
        if (player != Owner || CombatManager.Instance.IsOverOrEnding || Owner.Creature.IsDead || _ignitedTicks.Count == 0)
            return Task.CompletedTask;

        foreach (CardModel card in _ignitedTicks.Keys.ToArray())
        {
            if (card.Pile?.Type == PileType.Hand && card.Affliction is ThingsAflame)
            {
                card.GiveSingleTurnRetain();
            }
            else if (card.Pile?.Type is not (PileType.Hand or PileType.Play))
            {
                _ignitedTicks.Remove(card);
            }
        }

        return Task.CompletedTask;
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
            _ignitedTicks.Remove(played);
        }

        if (Owner.Creature.GetPower<ThingsArsonistEmberPower>() is { Active: true, Pending: false })
            return;

        foreach (CardModel tracked in _ignitedTicks.Keys.ToArray())
        {
            if (ReferenceEquals(tracked, played))
                continue;
            if (tracked.Pile?.Type != PileType.Hand || tracked.Affliction is not ThingsAflame)
                _ignitedTicks.Remove(tracked);
        }

        IReadOnlyList<CardModel> handCards = Owner.PlayerCombatState?.Hand.Cards ?? [];
        List<CardModel> toExhaustNow = [];
        if (isFirstPlay)
        {
            foreach (CardModel burning in handCards)
            {
                if (ReferenceEquals(burning, played) || HasActiveEnemyAflameController(burning) || !_ignitedTicks.TryGetValue(burning, out int current))
                    continue;
                if (burning.Affliction is not ThingsAflame)
                {
                    _ignitedTicks.Remove(burning);
                    continue;
                }

                int next = Math.Max(0, current - 1);
                _ignitedTicks[burning] = next;
                float urgency = next <= 1 ? 1.0f : (next == 2 ? 0.45f : 0.0f);
                NAflameCardOverlay.RefreshUrgency(burning, urgency);

                if (next <= 0)
                {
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
            _ignitedTicks.Remove(burning);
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
        if (card.Owner != Owner || !_ignitedTicks.ContainsKey(card))
            return Task.CompletedTask;

        if (card.Pile?.Type is not (PileType.Hand or PileType.Play))
        {
            _ignitedTicks.Remove(card);
            if (card.Affliction is ThingsAflame)
            {
                CardCmd.ClearAffliction(card);
            }
        }

        return Task.CompletedTask;
    }

    public override Task AfterCombatEnd(CombatRoom room)
    {
        ClearCombatState();
        return Task.CompletedTask;
    }
}
