using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using MegaCrit.Sts2.Core.Combat;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.Entities.Players;
using MegaCrit.Sts2.Core.Entities.Relics;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.HoverTips;
using MegaCrit.Sts2.Core.Localization.DynamicVars;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Nodes.CommonUi;
using MegaCrit.Sts2.Core.Rooms;
using MegaCrit.Sts2.Core.TestSupport;
using MegaCrit.Sts2.Core.ValueProps;
using STS2_Things.Afflictions;
using STS2_Things.Core.Models;
using STS2_Things.Enchantments;
using STS2_Things.Monsters;
using STS2_Things.Platform;
using STS2_Things.Powers;
using STS2_Things.Visuals;

namespace STS2_Things.Relics;

/// <summary>
/// Event relic from 晨昏分界线 (Line of Dawn and Dusk) Option 2:
/// At the start of each even-numbered turn, gain 10 Block and 1 Energy.
/// Downside: the first 2 cards you draw each even-numbered turn become Frozen (<see cref="ThingsFrozen"/>).
/// </summary>
public sealed class ThingsLunarMark : ThingsRelicModel
{
    public const int BlockGain = 10;
    public const int EnergyGain = 1;
    public const int FreezeDrawCount = 2;
    public const int ThawPlays = ThingsMoonTotem.FrozenThawPlays;

    private int _lastDrawTurn;
    private int _drawnThisTurn;
    private HashSet<CardModel> _frozenCards = [];

    public override RelicRarity Rarity => RelicRarity.Event;

    protected override IEnumerable<DynamicVar> CanonicalVars =>
    [
        new BlockVar(BlockGain, ValueProp.Unpowered),
        new EnergyVar(EnergyGain),
        new CardsVar("FreezeCount", FreezeDrawCount),
        new IntVar("ThawPlays", ThawPlays),
    ];

    protected override IEnumerable<IHoverTip> ExtraHoverTips =>
        new IHoverTip[]
            {
                HoverTipFactory.Static(StaticHoverTip.Block),
                HoverTipFactory.ForEnergy(this),
            }
            .Concat(HoverTipFactory.FromAffliction<ThingsFrozen>())
            .Append(HoverTipFactory.FromKeyword(CardKeyword.Retain))
            .DistinctBy(static tip => tip.Id);

    private bool IsEvenTurn =>
        Owner.PlayerCombatState is { TurnNumber: > 0 and var turn } && (turn % 2 == 0);

    private bool HasActiveEnemyFrostController() =>
        Owner.Creature.GetPower<ThingsFrostBindPower>() is { Active: true, Pending: false }
        || Owner.Creature.GetPower<ThingsLunarFrostPower>() is { Active: true, Pending: false };

    protected override void DeepCloneFields()
    {
        base.DeepCloneFields();
        _frozenCards = [.. _frozenCards];
    }

    protected override void AfterCloned()
    {
        base.AfterCloned();
        _lastDrawTurn = 0;
        _drawnThisTurn = 0;
        _frozenCards = [];
    }

    private void ClearCombatState()
    {
        _lastDrawTurn = 0;
        _drawnThisTurn = 0;
        _frozenCards.Clear();
        Status = RelicStatus.Normal;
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
        Status = IsEvenTurn ? RelicStatus.Active : RelicStatus.Normal;
        return Task.CompletedTask;
    }

    public override async Task AfterPlayerTurnStart(PlayerChoiceContext choiceContext, Player player)
    {
        if (player != Owner || CombatManager.Instance.IsOverOrEnding || Owner.Creature.IsDead)
            return;

        Status = IsEvenTurn ? RelicStatus.Active : RelicStatus.Normal;
        if (!IsEvenTurn)
            return;

        Flash();
        await CreatureCmd.GainBlock(Owner.Creature, DynamicVars.Block, null);
        await PlayerCmd.GainEnergy(DynamicVars.Energy.BaseValue, Owner);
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

        if (turn <= 0 || turn % 2 != 0)
            return;

        _drawnThisTurn++;
        if (_drawnThisTurn > DynamicVars["FreezeCount"].IntValue)
            return;

        // Avoid double-managing cards that already carry ThingsPermafrost or another affliction.
        if (card.Pile?.Type != PileType.Hand || card.Affliction != null || card.Enchantment is ThingsPermafrost)
            return;

        AfflictionModel frozenModel = ModelDb.Affliction<ThingsFrozen>();
        if (!frozenModel.CanAfflict(card))
            return;

        await CardCmd.AfflictAndPreview<ThingsFrozen>([card], ThawPlays, CardPreviewStyle.None);
        if (card.Affliction is ThingsFrozen)
        {
            _frozenCards.Add(card);
            NFrozenCardOverlay.RefreshBadge(card);
            Flash();
        }
    }

    public override Task BeforeFlush(PlayerChoiceContext choiceContext, Player player)
    {
        if (player != Owner || CombatManager.Instance.IsOverOrEnding || Owner.Creature.IsDead || _frozenCards.Count == 0)
            return Task.CompletedTask;

        foreach (CardModel card in _frozenCards.ToArray())
        {
            if (card.Pile?.Type == PileType.Hand && card.Affliction is ThingsFrozen { Amount: > 0 })
            {
                card.GiveSingleTurnRetain();
            }
            else if (card.Pile?.Type is not (PileType.Hand or PileType.Play))
            {
                _frozenCards.Remove(card);
            }
        }

        return Task.CompletedTask;
    }

    public override Task AfterCardPlayed(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        if (_frozenCards.Count == 0 || CombatManager.Instance.IsOverOrEnding || Owner.Creature.IsDead)
            return Task.CompletedTask;

        if (cardPlay.PlayIndex != 0 || Sts2VersionSeam.GetCardPlayActor(cardPlay) != Owner)
            return Task.CompletedTask;

        // Moon Totem's ThingsFrostBindPower & Sun-and-Moon's ThingsLunarFrostPower already decrement
        // every ThingsFrozen card in Hand while actively running (Active && !Pending); skip so we
        // never double-decrement without blocking during a Pending setup turn.
        if (HasActiveEnemyFrostController())
            return Task.CompletedTask;

        bool anyShattered = false;
        foreach (CardModel card in _frozenCards.ToArray())
        {
            if (ReferenceEquals(card, cardPlay.Card))
                continue;

            if (card.Pile?.Type != PileType.Hand || card.Affliction is not ThingsFrozen frozen)
            {
                _frozenCards.Remove(card);
                continue;
            }

            // Skip cards with ThingsPermafrost (they manage their own thaw countdown).
            if (card.Enchantment is ThingsPermafrost)
            {
                _frozenCards.Remove(card);
                continue;
            }

            int remaining = frozen.Amount - 1;
            if (remaining > 0)
            {
                frozen.Amount = remaining;
                NFrozenCardOverlay.PlayCrack(card);
                NFrozenCardOverlay.RefreshBadge(card);
            }
            else
            {
                NFrozenCardOverlay.PlayShatter(card);
                CardCmd.ClearAffliction(card);
                _frozenCards.Remove(card);
                anyShattered = true;
            }
        }

        if (anyShattered && TestMode.IsOff && CombatManager.Instance.IsInProgress)
        {
            SfxCmd.Play(ThingsMoonTotem.ShatterSfx);
        }

        return Task.CompletedTask;
    }

    public override Task AfterCardChangedPiles(CardModel card, PileType oldPileType, AbstractModel? clonedBy)
    {
        if (card.Owner != Owner || !_frozenCards.Contains(card))
            return Task.CompletedTask;

        if (card.Pile?.Type is not (PileType.Hand or PileType.Play))
        {
            _frozenCards.Remove(card);
            if (card.Affliction is ThingsFrozen)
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
