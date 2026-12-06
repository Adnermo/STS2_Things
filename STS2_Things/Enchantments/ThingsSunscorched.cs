using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using MegaCrit.Sts2.Core.Combat;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.Entities.Players;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.Helpers;
using MegaCrit.Sts2.Core.HoverTips;
using MegaCrit.Sts2.Core.Localization.DynamicVars;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Nodes.CommonUi;
using MegaCrit.Sts2.Core.Nodes.Rooms;
using MegaCrit.Sts2.Core.Nodes.Vfx;
using MegaCrit.Sts2.Core.Rooms;
using MegaCrit.Sts2.Core.TestSupport;
using STS2_Things.Afflictions;
using STS2_Things.Monsters;
using STS2_Things.Platform;
using STS2_Things.Powers;
using STS2_Things.Visuals;

namespace STS2_Things.Enchantments;

/// <summary>
/// Permanent Sunscorched enchantment ("日炙 / Sunscorched") applied by the Journey event 晒干的月光 (Sun-Dried Moonlight).
/// Permanently reduces the enchanted card's cost by 1 (min 0). When the card enters Hand without
/// <see cref="ThingsAflame"/> during combat, it catches fire via <see cref="ThingsAflame"/> (extinguishes on play
/// or Exhaust, counts down only while in Hand and Exhausts after <see cref="Ticks"/> other cards are played,
/// and persists with its remaining count across turns and Draw/Discard piles without forcing Retain).
/// </summary>
public sealed class ThingsSunscorched : EnchantmentModel
{
    public const int CostReduction = 1;
    public const int DefaultTicks = ThingsArsonist.EmberTickCount;

    private bool _burning;
    private int _ticksRemaining;
    private HashSet<CardModel> _pendingExhaustCards = [];

    public override bool HasExtraCardText => true;

    public int Ticks => Amount > 0 ? Amount : DefaultTicks;

    public int TicksRemaining =>
        HasCard && _burning && Card.Affliction is ThingsAflame aflame
            ? aflame.Amount
            : 0;

    protected override IEnumerable<DynamicVar> CanonicalVars =>
    [
        new IntVar("CostReduction", CostReduction),
        new IntVar("Ticks", DefaultTicks),
    ];

    protected override IEnumerable<IHoverTip> ExtraHoverTips =>
        HoverTipFactory.FromAffliction<ThingsAflame>(Ticks)
            .Append(HoverTipFactory.FromKeyword(CardKeyword.Exhaust))
            .DistinctBy(static tip => tip.Id);

    protected override void DeepCloneFields()
    {
        base.DeepCloneFields();
        _pendingExhaustCards = [.. _pendingExhaustCards];
    }

    protected override void AfterCloned()
    {
        base.AfterCloned();
        _burning = false;
        _ticksRemaining = 0;
        _pendingExhaustCards = [];
    }

    public override void RecalculateValues()
    {
        DynamicVars["Ticks"].BaseValue = Ticks;
    }

    public override bool CanEnchant(CardModel card) =>
        base.CanEnchant(card)
        && !card.EnergyCost.CostsX
        && card.EnergyCost.GetWithModifiers(CostModifiers.None) >= 1;

    protected override void OnEnchant()
    {
        Card.EnergyCost.UpgradeBy(-CostReduction);
    }

    private bool HasActiveEnemyAflameController(Player owner) =>
        HasCard && (owner.Creature.GetPower<ThingsArsonistEmberPower>()?.OwnsCard(Card) == true
            || owner.Creature.GetPower<ThingsSolarScorchPower>()?.OwnsCard(Card) == true);

    private void ResetBurnState()
    {
        _burning = false;
        _ticksRemaining = 0;
        _pendingExhaustCards.Clear();
    }

    private async Task ApplyAflameIfNeededAsync()
    {
        if (!HasCard || CombatManager.Instance.IsOverOrEnding)
            return;

        if (Card.Owner?.Creature.IsDead != false)
            return;

        if (Card.Pile?.Type != PileType.Hand || Card.Affliction != null)
            return;

        AfflictionModel aflameModel = ModelDb.Affliction<ThingsAflame>();
        if (!aflameModel.CanAfflict(Card))
            return;

        await CardCmd.AfflictAndPreview<ThingsAflame>([Card], Ticks, CardPreviewStyle.None);
        if (Card.Affliction is ThingsAflame aflame)
        {
            _burning = true;
            _ticksRemaining = aflame.Amount;
            _pendingExhaustCards.Clear();
            NAflameCardOverlay.RefreshUrgency(Card, ThingsAflame.GetUrgency(aflame.Amount));
        }
    }

    public override async Task AfterCardDrawn(PlayerChoiceContext choiceContext, CardModel card, bool fromHandDraw)
    {
        if (!HasCard || !ReferenceEquals(card, Card))
            return;

        if (card.Affliction is ThingsAflame aflame)
        {
            _burning = true;
            _ticksRemaining = aflame.Amount;
            _pendingExhaustCards.Clear();
            NAflameCardOverlay.RefreshUrgency(card, ThingsAflame.GetUrgency(aflame.Amount));
            return;
        }

        await ApplyAflameIfNeededAsync();
    }

    public override async Task AfterCardChangedPiles(CardModel card, PileType oldPileType, AbstractModel? clonedBy)
    {
        if (!HasCard || !ReferenceEquals(card, Card))
            return;

        if (card.Pile?.Type == PileType.Hand && oldPileType is not (PileType.Hand or PileType.Play))
        {
            if (card.Affliction is ThingsAflame aflame)
            {
                _burning = true;
                _ticksRemaining = aflame.Amount;
                _pendingExhaustCards.Clear();
                NAflameCardOverlay.RefreshUrgency(card, ThingsAflame.GetUrgency(aflame.Amount));
            }
            else
            {
                await ApplyAflameIfNeededAsync();
            }
            return;
        }

        if (!ThingsAflame.IsInCombatCycle(card))
        {
            ResetBurnState();
            if (card.Affliction is ThingsAflame)
            {
                CardCmd.ClearAffliction(card);
            }
            return;
        }

        if (card.Pile?.Type is not (PileType.Hand or PileType.Play))
        {
            _pendingExhaustCards.Clear();
            if (card.Affliction is ThingsAflame aflame)
                _ticksRemaining = aflame.Amount;
        }
    }

    public override async Task AfterCardPlayed(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        if (!HasCard || CombatManager.Instance.IsOverOrEnding)
            return;

        Player? owner = Card.Owner;
        if (owner == null || owner.Creature.IsDead)
            return;

        if (Sts2VersionSeam.GetCardPlayActor(cardPlay) != owner)
            return;

        bool isFirstPlay = cardPlay.PlayIndex == 0;
        bool isLastPlay = cardPlay.PlayIndex >= cardPlay.PlayCount - 1
            || ThingsGreedyTome.HasPendingTransformAfterPlay(cardPlay.Card);

        if (ReferenceEquals(cardPlay.Card, Card))
        {
            if (isLastPlay)
            {
                if (Card.Affliction is ThingsAflame)
                {
                    NAflameCardOverlay.PlayExtinguish(Card);
                    CardCmd.ClearAffliction(Card);
                }
                ResetBurnState();
            }
            return;
        }

        if (!_burning || Card.Pile?.Type != PileType.Hand || Card.Affliction is not ThingsAflame aflame)
            return;

        // While Arsonist/Sun Totem's ThingsArsonistEmberPower or Sun-and-Moon's ThingsSolarScorchPower
        // owns this specific Aflame card, yield so we never double-decrement.
        if (HasActiveEnemyAflameController(owner))
            return;

        bool shouldExhaustNow = false;
        if (isFirstPlay)
        {
            int next = Math.Max(0, aflame.Amount - 1);
            if (next > 0)
            {
                aflame.Amount = next;
                _ticksRemaining = next;
                NAflameCardOverlay.RefreshUrgency(Card, ThingsAflame.GetUrgency(next));
            }
            else
            {
                // Keep Amount at 1 while waiting for isLastPlay on multi-play cards so card text never flashes 0.
                if (aflame.Amount != 1)
                    aflame.Amount = 1;
                _ticksRemaining = 0;
                NAflameCardOverlay.RefreshUrgency(Card, ThingsAflame.GetUrgency(1));

                if (isLastPlay)
                    shouldExhaustNow = true;
                else
                    _pendingExhaustCards.Add(cardPlay.Card);
            }
        }
        else if (isLastPlay && (_pendingExhaustCards.Remove(cardPlay.Card) || _ticksRemaining <= 0))
        {
            shouldExhaustNow = true;
        }

        if (shouldExhaustNow)
        {
            ResetBurnState();
            if (Card.Pile?.Type == PileType.Hand && Card.Affliction is ThingsAflame)
            {
                if (TestMode.IsOff && CombatManager.Instance.IsInProgress)
                {
                    SfxCmd.Play(ThingsArsonist.FlamethrowerSfx);
                    NCombatRoom.Instance?.CombatVfxContainer.AddChildSafely(NFireBurstVfx.Create(owner.Creature, 0.75f));
                }

                NAflameCardOverlay.PlayBurnUp(Card);
                CardCmd.ClearAffliction(Card);
                await CardCmd.Exhaust(choiceContext, Card);
            }
        }
    }

    public override Task AfterCombatEnd(CombatRoom room)
    {
        ResetBurnState();
        return Task.CompletedTask;
    }
}
