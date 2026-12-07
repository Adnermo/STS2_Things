using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Godot;
using MegaCrit.Sts2.Core.Combat;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Context;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.Entities.Creatures;
using MegaCrit.Sts2.Core.Entities.Players;
using MegaCrit.Sts2.Core.Entities.Powers;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.HoverTips;
using MegaCrit.Sts2.Core.Localization.DynamicVars;
using MegaCrit.Sts2.Core.Logging;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Nodes.Cards;
using MegaCrit.Sts2.Core.Nodes.Rooms;
using MegaCrit.Sts2.Core.ValueProps;
using STS2_Things.Compatibility;
using STS2_Things.Core.Models;
using STS2_Things.Monsters;

namespace STS2_Things.Powers;

/// <summary>
/// 衔牌窃贼 (Beak Snatcher) — Innate power on <see cref="ThingsSootSeagull"/>.
/// - Snatches at most 1 card per living player from their combat Hand (preferring playable non-Status /
///   non-Curse cards) and clamps it visibly inside the Seagull's beak (<c>beak_card</c> -> <c>%StolenCardPos</c>),
///   leaving the permanent Deck completely untouched.
/// - When <c>SNATCH_SWOOP_MOVE</c> strikes while a player's Hand is empty (normal end-of-turn), arms a
///   deferred snatch that executes live at <see cref="AfterPlayerTurnStartLate"/> right after they draw.
/// - While holding at least 1 card, <see cref="DisplayAmount"/> shows the remaining Attack hits needed
///   to knock the card loose (starts at <see cref="RequiredHitsToDrop"/> = <c>max(2, livingPlayers)</c>).
///   Dealing those Attack hits (or killing the Seagull) immediately returns every held card straight back
///   into its owner's Hand.
/// </summary>
public sealed class ThingsBeakSnatchPower : ThingsPowerModel
{
    public const int HitsToDropCard = 2;

    public int RequiredHitsToDrop
    {
        get
        {
            if (!IsMutable || Owner == null || CombatState == null)
                return HitsToDropCard;
            int livingPlayers = Math.Max(1, CombatState.Players.Count(p => p.Creature.IsAlive));
            return Math.Max(HitsToDropCard, livingPlayers);
        }
    }

    private HashSet<ulong> _pendingSnatchPlayerNetIds = [];
    private List<CardModel> _heldCards = [];
    private int _hitsToDrop;
    private bool _isPulsing;

    public override PowerType Type => PowerType.Buff;

    public override PowerStackType StackType => PowerStackType.Counter;

    public override bool AllowNegative => false;

    public override bool ShouldScaleInMultiplayer => false;

    public IReadOnlyList<CardModel> HeldCards => _heldCards;

    public bool HasHeldCards => _heldCards.Count > 0;

    public int HitsRemaining => HasHeldCards ? Math.Max(0, _hitsToDrop) : 0;

    public int PendingSnatchCount => _pendingSnatchPlayerNetIds.Count;

    public override int DisplayAmount => IsMutable && HasHeldCards ? Math.Max(1, _hitsToDrop) : 0;

    protected override IEnumerable<DynamicVar> CanonicalVars =>
    [
        new IntVar("HitsToDrop", HitsToDropCard),
        new IntVar("HitsRemaining", HitsToDropCard),
        new IntVar("HeldCount", 0),
    ];

    protected override string SmartDescriptionLocKey
    {
        get
        {
            if (IsMutable)
            {
                UpdateDynamicVars();
                if (HasHeldCards)
                    return $"{Id.Entry}.holdingDescription";
                if (_pendingSnatchPlayerNetIds.Count > 0)
                    return $"{Id.Entry}.armedDescription";
            }

            return base.SmartDescriptionLocKey;
        }
    }

    protected override IEnumerable<IHoverTip> ExtraHoverTips
    {
        get
        {
            if (!IsMutable || _heldCards.Count == 0)
                return Array.Empty<IHoverTip>();

            var tips = new List<IHoverTip>(_heldCards.Count);
            foreach (CardModel card in _heldCards.OrderByDescending(c => c.Owner != null && LocalContext.IsMe(c.Owner)))
            {
                tips.Add(HoverTipFactory.FromCard(card));
            }

            return tips;
        }
    }

    protected override void DeepCloneFields()
    {
        base.DeepCloneFields();
        _pendingSnatchPlayerNetIds = [.. _pendingSnatchPlayerNetIds];
        _heldCards = [.. _heldCards];
    }

    protected override void AfterCloned()
    {
        base.AfterCloned();
        _pendingSnatchPlayerNetIds.Clear();
        _heldCards.Clear();
        _hitsToDrop = 0;
        _isPulsing = false;
    }

    public bool HasHeldCardForPlayer(Player player)
        => _heldCards.Any(c => c.Owner == player);

    public bool HasPendingSnatchForPlayer(Player player)
        => _pendingSnatchPlayerNetIds.Contains(player.NetId);

    public bool HasHeldCardForAllAlivePlayers(ICombatState? combatState)
    {
        if (combatState == null)
            return false;

        List<Player> alivePlayers = combatState.Players
            .Where(p => p.Creature.IsAlive)
            .ToList();
        return alivePlayers.Count > 0 && alivePlayers.All(HasHeldCardForPlayer);
    }

    public override Task AfterApplied(Creature? applier, CardModel? cardSource)
    {
        UpdateDynamicVars();
        InvokeDisplayAmountChanged();
        return Task.CompletedTask;
    }

    public override async Task AfterRemoved(Creature oldOwner)
    {
        StopHeldPulse();
        _pendingSnatchPlayerNetIds.Clear();
        if (_heldCards.Count > 0)
        {
            await ReleaseHeldCardsAsync(playDropAnim: false, ownerOverride: oldOwner);
        }
        else if (oldOwner.Monster is ThingsSootSeagull seagull)
        {
            seagull.IsHoldingCard = false;
            seagull.ClearHeldCardVisual();
        }
    }

    /// <summary>
    /// Marks <paramref name="player"/> for a deferred Turn-Start Hand snatch once they draw their cards.
    /// </summary>
    public bool ArmPendingSnatch(Player player)
    {
        AssertMutable();
        if (Owner == null || Owner.IsDead || player.Creature.IsDead || HasHeldCardForPlayer(player))
            return false;

        bool added = _pendingSnatchPlayerNetIds.Add(player.NetId);
        UpdateDynamicVars();
        InvokeDisplayAmountChanged();
        return added;
    }

    /// <summary>
    /// Snatches 1 card from <paramref name="player"/>'s combat Hand (preferring playable non-Status /
    /// non-Curse cards), removes it cleanly via native <see cref="CardPileCmd.RemoveFromCombat(CardModel, bool)"/>,
    /// and clamps a live <c>NCard</c> preview into the Seagull's beak (<c>%StolenCardPos</c>).
    /// When <paramref name="playFlightAnim"/> is <c>true</c>, performs the full live cross-carriage swoop,
    /// chomp right in front of <paramref name="player"/>, 180-degree bank-turn, and return flight.
    /// </summary>
    public async Task<bool> SnatchFromPlayerHandAsync(Player player, bool playFlightAnim)
    {
        AssertMutable();
        if (Owner == null || Owner.IsDead || player.Creature.IsDead || CombatManager.Instance.IsOverOrEnding)
            return false;

        if (HasHeldCardForPlayer(player))
            return false;

        IReadOnlyList<CardModel> handCards = PileType.Hand.GetPile(player).Cards;
        if (handCards.Count == 0)
            return false;

        List<CardModel> pool = handCards
            .Where(card => card.Type is not CardType.Status and not CardType.Curse)
            .ToList();
        if (pool.Count == 0)
        {
            pool = handCards.ToList();
        }

        CardModel? picked = Owner.Monster?.RunRng?.CombatCardSelection.NextItem(pool)
            ?? player.RunState.Rng.CombatCardSelection.NextItem(pool)
            ?? pool[0];
        if (picked == null)
            return false;

        _pendingSnatchPlayerNetIds.Remove(player.NetId);

        bool snatched = false;
        async Task ExecuteChompAsync()
        {
            if (Owner == null || Owner.IsDead || player.Creature.IsDead ||
                CombatManager.Instance.IsOverOrEnding ||
                picked.Pile is not { IsCombatPile: true })
            {
                UpdateDynamicVars();
                return;
            }

            SfxCmd.Play(ThingsSootSeagull.SnatchSfx);
            // Detach the live hand NCard directly and skip NCardExhaustVfx so we never keep two live
            // NCard nodes simultaneously bound to the same removed-from-state CardModel (F2 27775660).
            ThingsFlowingScribblesPower.RemoveTableCardVisualWithoutExhaustVfx(picked, out NCard? deferredQueueCard);
            await CardPileCmd.RemoveFromCombat(picked, skipVisuals: true);
            if (deferredQueueCard != null &&
                GodotObject.IsInstanceValid(deferredQueueCard) &&
                NCombatRoom.Instance?.Ui?.PlayQueue is { } playQueue &&
                GodotObject.IsInstanceValid(playQueue))
            {
                playQueue.RemoveCardFromQueueForCancellation(deferredQueueCard);
            }

            bool wasHolding = _heldCards.Count > 0;
            _heldCards.Add(picked);
            if (!wasHolding || _hitsToDrop <= 0)
            {
                _hitsToDrop = RequiredHitsToDrop;
            }

            Flash();
            SyncHoldingStateAndVisuals();
            snatched = true;
        }

        if (playFlightAnim && Owner.Monster is ThingsSootSeagull seagull)
        {
            await seagull.ExecuteSnatchFlightAsync(player, ExecuteChompAsync);
        }
        else
        {
            await ExecuteChompAsync();
        }

        return snatched;
    }

    public override async Task AfterPlayerTurnStartLate(PlayerChoiceContext choiceContext, Player player)
    {
        if (!IsMutable || Owner == null || Owner.IsDead || CombatManager.Instance.IsOverOrEnding)
            return;

        if (!_pendingSnatchPlayerNetIds.Remove(player.NetId))
            return;

        if (!player.Creature.IsAlive || HasHeldCardForPlayer(player))
        {
            UpdateDynamicVars();
            return;
        }

        await SnatchFromPlayerHandAsync(player, playFlightAnim: true);
    }

    public override async Task AfterDamageReceived(
        PlayerChoiceContext choiceContext,
        Creature target,
        DamageResult result,
        ValueProp props,
        Creature? dealer,
        CardModel? cardSource)
    {
        if (!IsMutable || target != Owner || Owner == null || Owner.IsDead || !HasHeldCards ||
            ExternalCombatSimulationGuard.IsActive(Owner))
            return;

        if (!props.IsPoweredAttack() || (result.TotalDamage <= 0 && result.BlockedDamage <= 0))
            return;

        if (CombatManager.Instance.IsOverOrEnding)
            return;

        _hitsToDrop = Math.Max(0, _hitsToDrop - 1);
        Flash();
        UpdateDynamicVars();
        InvokeDisplayAmountChanged();

        if (_hitsToDrop <= 0)
        {
            await ReleaseHeldCardsAsync(playDropAnim: true);
        }
    }

    public override async Task BeforeDeath(Creature creature)
    {
        if (!IsMutable || creature != Owner || ExternalCombatSimulationGuard.IsActive(Owner))
            return;

        _pendingSnatchPlayerNetIds.Clear();
        await ReleaseHeldCardsAsync(playDropAnim: false);
    }

    /// <summary>
    /// Drops all cards currently clamped in the Seagull's beak, clears the live <c>%StolenCardPos</c>
    /// preview, and returns every card cleanly back to its owning player's Hand (falling back to Discard
    /// only if Hand add fails).
    /// </summary>
    public async Task ReleaseHeldCardsAsync(bool playDropAnim, Creature? ownerOverride = null)
    {
        Creature? owner = ownerOverride ?? Owner;
        List<CardModel> cardsToReturn = [.. _heldCards];
        _heldCards.Clear();
        _hitsToDrop = 0;

        StopHeldPulse();
        UpdateDynamicVars();
        InvokeDisplayAmountChanged();

        if (owner?.Monster is ThingsSootSeagull seagull)
        {
            seagull.IsHoldingCard = false;
            seagull.ClearHeldCardVisual();
        }

        if (playDropAnim && owner is { IsAlive: true } && !CombatManager.Instance.IsOverOrEnding)
        {
            SfxCmd.Play(ThingsSootSeagull.DropSfx);
            await CreatureCmd.TriggerAnim(owner, ThingsSootSeagull.DropTrigger, 0.0f);
        }

        foreach (CardModel card in cardsToReturn)
        {
            card.HasBeenRemovedFromState = false;
            if (card.Owner?.Creature is not { IsAlive: true } || CombatManager.Instance.IsEnding)
            {
                continue;
            }

            try
            {
                CardPile? handPile = card.Owner.PlayerCombatState?.Hand;
                CardPileAddResult result = handPile != null
                    ? (await CardPileCmd.Add([card], handPile, CardPilePosition.Bottom, clonedBy: null, skipVisuals: false, isChangingOwners: true)).FirstOrDefault()
                    : await CardPileCmd.Add(card, PileType.Hand);
                if (!result.success && card.Pile == null)
                {
                    card.HasBeenRemovedFromState = false;
                    CardPile? discardPile = card.Owner.PlayerCombatState?.DiscardPile;
                    if (discardPile != null)
                        await CardPileCmd.Add([card], discardPile, CardPilePosition.Bottom, clonedBy: null, skipVisuals: false, isChangingOwners: true);
                    else
                        await CardPileCmd.Add(card, PileType.Discard);
                }
            }
            catch (Exception ex)
            {
                Log.Warn($"[ThingsBeakSnatchPower] Failed to return held card '{card.Id}' to Hand ({ex.Message}); falling back to Discard.");
                try
                {
                    card.HasBeenRemovedFromState = false;
                    await CardPileCmd.Add(card, PileType.Discard);
                }
                catch (Exception ex2)
                {
                    Log.Error($"[ThingsBeakSnatchPower] Failed to return held card '{card.Id}' to Discard ({ex2.Message}).");
                }
            }
        }
    }

    private void SyncHoldingStateAndVisuals()
    {
        if (HasHeldCards && !_isPulsing)
        {
            _isPulsing = true;
            StartPulsing();
        }
        else if (!HasHeldCards)
        {
            StopHeldPulse();
        }

        if (Owner?.Monster is ThingsSootSeagull seagull)
        {
            seagull.IsHoldingCard = HasHeldCards;
            if (HasHeldCards)
            {
                seagull.RefreshHeldCardVisual(_heldCards);
            }
            else
            {
                seagull.ClearHeldCardVisual();
            }
        }

        UpdateDynamicVars();
        InvokeDisplayAmountChanged();
    }

    private void StopHeldPulse()
    {
        if (_isPulsing)
        {
            _isPulsing = false;
            StopPulsing();
        }
    }

    private void UpdateDynamicVars()
    {
        if (!IsMutable)
            return;

        DynamicVars["HitsToDrop"].BaseValue = RequiredHitsToDrop;
        DynamicVars["HitsRemaining"].BaseValue = HitsRemaining;
        DynamicVars["HeldCount"].BaseValue = _heldCards.Count;
    }
}
