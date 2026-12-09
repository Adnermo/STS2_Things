using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Godot;
using MegaCrit.Sts2.Core.Combat;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Ascension;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.Entities.Creatures;
using MegaCrit.Sts2.Core.Entities.Players;
using MegaCrit.Sts2.Core.Entities.Powers;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.Helpers;
using MegaCrit.Sts2.Core.HoverTips;
using MegaCrit.Sts2.Core.Localization.DynamicVars;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Nodes.Cards;
using MegaCrit.Sts2.Core.Nodes.CommonUi;
using MegaCrit.Sts2.Core.Rooms;
using MegaCrit.Sts2.Core.TestSupport;
using MegaCrit.Sts2.Core.ValueProps;
using STS2_Things.Afflictions;
using STS2_Things.Core.Models;
using STS2_Things.Monsters;
using STS2_Things.Visuals;

namespace STS2_Things.Powers;

/// <summary>
/// 【合朔蚀冠】 (Syzygy Corona) — Innate Phase-3 Boss passive on “日与月” ("Sun and Moon") — Eclipse Phase.
/// Combines two tightly linked Total Solar Eclipse mechanics:
///   1. Coronal Charge (1..3 stacks): Each stack increases 【钻石环蚀】 (Diamond Ring) damage by
///      <see cref="ActiveDamagePerCoronaStack"/> (<see cref="DamagePerCoronaStack"/> A0 / <see cref="ThingsEclipseCelestial.AscensionDiamondRingDamagePerSyzygy"/> A9+)
///      per hit and widens the background pearlescent eclipse corona streamers.
///   2. Hand-Melting Warning &amp; Liquefaction (<see cref="ThingsMelting"/>):
///      - At the start of EVERY player turn after drawing (<see cref="AfterPlayerTurnStartLate"/>), deterministically
///        warns <see cref="BaseMeltCountPerTurn"/> card (plus any bonus queued by 【日冕熔蚀】) in each player's Hand
///        that it will melt at turn end, prioritizing playable non-Status / non-Curse cards.
///      - Playing or moving the warned card out of Hand rescues it cleanly (<see cref="NMeltingCardOverlay.PlayStabilize"/>).
///      - At turn end (<see cref="BeforeFlush"/>), any warned card still remaining in Hand melts away and Exhausts
///        (<see cref="NMeltingCardOverlay.PlayMeltAway"/>), empowering the Eclipse Boss (+1 Syzygy stack up to 3 and
///        +<see cref="MeltEmpowerBlock"/> unscaled Block per card melted).
/// </summary>
public sealed class ThingsSyzygyCoronaPower : ThingsPowerModel
{
    public const int DamagePerCoronaStack = ThingsEclipseCelestial.DiamondRingDamagePerSyzygy;
    public const int MaxCoronaStacks = ThingsEclipseCelestial.MaxSyzygyStacks;
    public const int BaseMeltCountPerTurn = 1;

    private const string MeltWarningSfx = "event:/sfx/characters/attack_fire";
    private const string MeltDissolveSfx = "event:/sfx/enemy/enemy_attacks/torch_head_amalgam/torch_head_amalgam_beam";

    private int _pendingBonusMeltCount;
    private int _activeBonusMeltCount;
    private int _pendingMeltBlock;
    private bool _awardedSyzygyThisRound;
    private HashSet<CardModel> _meltingCards = [];

    public override PowerType Type => PowerType.Buff;
    public override PowerStackType StackType => PowerStackType.Counter;
    public override bool ShouldScaleInMultiplayer => false;

    public int PendingBonusMeltCount => _pendingBonusMeltCount;
    public int ActiveBonusMeltCount => _activeBonusMeltCount;
    public int PendingMeltBlock => _pendingMeltBlock;
    public int CurrentTurnMeltTargetCount => BaseMeltCountPerTurn + _activeBonusMeltCount;
    public int NextTurnMeltTargetCount => BaseMeltCountPerTurn + _pendingBonusMeltCount;
    public int ActiveDamagePerCoronaStack => ThingsEclipseCelestial.GetDiamondRingDamagePerSyzygy();
    public int CurrentBonusDamage => Math.Max(0, Amount) * ActiveDamagePerCoronaStack;

    public int MeltEmpowerBlock => AscensionHelper.GetValueIfAscension(
        AscensionLevel.ToughEnemies, 6, 4);

    protected override string SmartDescriptionLocKey
    {
        get
        {
            if (IsMutable)
                SyncDynamicVars();
            return base.SmartDescriptionLocKey;
        }
    }

    protected override IEnumerable<DynamicVar> CanonicalVars =>
    [
        new IntVar("DamagePerStack", DamagePerCoronaStack),
        new IntVar("BonusDamage", DamagePerCoronaStack),
        new IntVar("MeltCount", BaseMeltCountPerTurn),
        new IntVar("MeltBlock", 4),
    ];

    protected override IEnumerable<IHoverTip> ExtraHoverTips =>
        HoverTipFactory.FromAffliction<ThingsMelting>()
            .Append(HoverTipFactory.FromKeyword(CardKeyword.Exhaust))
            .Append(HoverTipFactory.Static(StaticHoverTip.Block))
            .DistinctBy(static tip => tip.Id);

    protected override void DeepCloneFields()
    {
        base.DeepCloneFields();
        _meltingCards = [.. _meltingCards];
    }

    protected override void AfterCloned()
    {
        base.AfterCloned();
        _pendingBonusMeltCount = 0;
        _activeBonusMeltCount = 0;
        _pendingMeltBlock = 0;
        _awardedSyzygyThisRound = false;
        _meltingCards = [];
    }

    public override Task AfterApplied(Creature? applier, CardModel? cardSource)
    {
        _pendingBonusMeltCount = 0;
        _activeBonusMeltCount = 0;
        _pendingMeltBlock = 0;
        _awardedSyzygyThisRound = false;
        _meltingCards.Clear();
        ClampAndSync();
        return Task.CompletedTask;
    }

    public override Task AfterPowerAmountChanged(
        PlayerChoiceContext choiceContext,
        PowerModel power,
        decimal amount,
        Creature? applier,
        CardModel? cardSource)
    {
        if (ReferenceEquals(power, this))
            ClampAndSync();
        return Task.CompletedTask;
    }

    public void SetSyzygyStacks(int targetStacks, bool flash = true)
    {
        AssertMutable();
        int clamped = Math.Clamp(targetStacks, 1, MaxCoronaStacks);
        if (Amount != clamped)
            SetAmount(clamped, silent: true);
        SyncDynamicVarsAndBackdrop();
        if (flash)
            Flash();
    }

    /// <summary>
    /// Queues additional hand cards to be warned for melting at the start of the upcoming Player Turn
    /// (applied evenly across all 1–4+ players in multiplayer).
    /// </summary>
    public void QueueBonusMelt(int bonusCount)
    {
        AssertMutable();
        _pendingBonusMeltCount = Math.Max(_pendingBonusMeltCount, Math.Max(0, bonusCount));
        SyncDynamicVarsAndBackdrop();
        Flash();
    }

    public bool IsOwnedMeltingCard(CardModel card) => _meltingCards.Contains(card);

    protected override decimal OnModifyDamageAdditive(
        Creature? target,
        decimal amount,
        ValueProp props,
        Creature? dealer,
        CardModel? cardSource,
        CardPlay? cardPlay)
    {
        if (dealer != Owner || !props.IsPoweredAttack())
            return 0m;
        if (Owner.Monster is ThingsEclipseCelestial eclipse && eclipse.IsDiamondRingIntentOrActive)
            return CurrentBonusDamage;
        return 0m;
    }

    public override Task BeforeSideTurnStart(
        PlayerChoiceContext choiceContext,
        CombatSide side,
        IReadOnlyList<Creature> participants,
        ICombatState combatState)
    {
        if (!Owner.IsAlive || CombatManager.Instance.IsOverOrEnding)
            return Task.CompletedTask;

        if (side == CombatSide.Player)
        {
            // Latch queued bonus once for the shared Player Turn so EVERY player in multiplayer gets the same count!
            _activeBonusMeltCount = _pendingBonusMeltCount;
            _pendingBonusMeltCount = 0;
            _pendingMeltBlock = 0;
            _awardedSyzygyThisRound = false;
            SyncDynamicVarsAndBackdrop();
        }
        else if (side == CombatSide.Enemy)
        {
            _activeBonusMeltCount = 0;
            SyncDynamicVarsAndBackdrop();
        }

        return Task.CompletedTask;
    }

    public override async Task AfterSideTurnStart(
        CombatSide side,
        IReadOnlyList<Creature> participants,
        ICombatState combatState)
    {
        if (side != CombatSide.Enemy || _pendingMeltBlock <= 0)
            return;

        int pending = _pendingMeltBlock;
        _pendingMeltBlock = 0;
        if (!Owner.IsAlive || CombatManager.Instance.IsOverOrEnding)
            return;

        // Deferred from BeforeFlush so enemy-turn ClearBlock() does not immediately wipe melted Block.
        Flash();
        await CreatureCmd.GainBlock(Owner, pending, ValueProp.Unpowered, null);
    }

    public override async Task AfterPlayerTurnStartLate(PlayerChoiceContext choiceContext, Player player)
    {
        if (!Owner.IsAlive || CombatManager.Instance.IsOverOrEnding || player.Creature.IsDead)
            return;

        int targetCount = Math.Max(1, BaseMeltCountPerTurn + _activeBonusMeltCount);
        IReadOnlyList<CardModel> hand = player.PlayerCombatState?.Hand.Cards ?? [];
        if (hand.Count == 0)
            return;

        AfflictionModel meltingModel = ModelDb.Affliction<ThingsMelting>();
        List<CardModel> allCandidates = hand
            .Where(card => card.Affliction is not ThingsMelting && meltingModel.CanAfflict(card))
            .ToList();

        if (allCandidates.Count == 0)
            return;

        // Prioritize real playable non-Status / non-Curse cards so the warning demands a real tactical choice!
        List<CardModel> priority = allCandidates
            .Where(card =>
                card.Type is not (CardType.Status or CardType.Curse) &&
                !card.Keywords.Contains(CardKeyword.Unplayable))
            .ToList();
        List<CardModel> fallback = allCandidates
            .Where(card => !priority.Contains(card))
            .ToList();

        var selected = new List<CardModel>(targetCount);
        PickDeterministic(priority, player, targetCount, selected);
        if (selected.Count < targetCount)
            PickDeterministic(fallback, player, targetCount - selected.Count, selected);

        if (selected.Count == 0)
            return;

        await CardCmd.AfflictAndPreview<ThingsMelting>(selected, 1, CardPreviewStyle.None);
        bool isLiveVisual = TestMode.IsOff && CombatState.IsLiveCombat();
        float initialUrgency = (player.PlayerCombatState?.Energy ?? 1) <= 0 ? 0.85f : 0.35f;
        foreach (CardModel card in selected)
        {
            if (card.Affliction is ThingsMelting)
            {
                _meltingCards.Add(card);
                if (isLiveVisual)
                {
                    NSunAndMoonCelestialVfx.SpawnMeltSparkToCard(card);
                    NMeltingCardOverlay.RefreshUrgency(card, initialUrgency);
                }
            }
        }

        if (isLiveVisual)
            SfxCmd.Play(MeltWarningSfx);

        Flash();
    }

    public override Task AfterCardPlayed(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        CardModel card = cardPlay.Card;
        bool isLastPlay = cardPlay.PlayIndex >= cardPlay.PlayCount - 1 ||
            ThingsGreedyTome.HasPendingTransformAfterPlay(card);
        if (!isLastPlay)
            return Task.CompletedTask;

        if (_meltingCards.Remove(card) && card.Affliction is ThingsMelting)
        {
            NMeltingCardOverlay.PlayStabilize(card);
            CardCmd.ClearAffliction(card);
        }

        if (_meltingCards.Count > 0 &&
            TestMode.IsOff &&
            CombatState.IsLiveCombat() &&
            card.Owner?.PlayerCombatState is { } pcs)
        {
            float urgency = pcs.Energy <= 0 ? 0.85f : 0.35f;
            foreach (CardModel handCard in pcs.Hand.Cards)
            {
                if (handCard.Affliction is ThingsMelting && _meltingCards.Contains(handCard))
                    NMeltingCardOverlay.RefreshUrgency(handCard, urgency);
            }
        }

        return Task.CompletedTask;
    }

    public override Task AfterCardChangedPiles(CardModel card, PileType oldPileType, AbstractModel? clonedBy)
    {
        if (card.Pile?.Type is not (PileType.Hand or PileType.Play) && _meltingCards.Remove(card))
        {
            if (card.Affliction is ThingsMelting)
                CardCmd.ClearAffliction(card);
        }

        return Task.CompletedTask;
    }

    public override async Task BeforeFlush(PlayerChoiceContext choiceContext, Player player)
    {
        if (!Owner.IsAlive || CombatManager.Instance.IsOverOrEnding || player.Creature.IsDead)
            return;

        PlayerCombatState? pcs = player.PlayerCombatState;
        if (pcs == null || _meltingCards.Count == 0)
            return;

        CardModel[] toMelt = pcs.Hand.Cards
            .Where(c => c.Affliction is ThingsMelting && _meltingCards.Contains(c))
            .ToArray();

        if (toMelt.Length == 0)
            return;

        int meltedCount = 0;
        if (TestMode.IsOff && CombatState.IsLiveCombat())
            SfxCmd.Play(MeltDissolveSfx);

        foreach (CardModel card in toMelt)
        {
            if (!Owner.IsAlive || CombatManager.Instance.IsOverOrEnding || player.Creature.IsDead)
                break;

            _meltingCards.Remove(card);
            if (card.Pile?.Type != PileType.Hand || card.Affliction is not ThingsMelting)
                continue;

            Vector2? ashOrigin = null;
            if (TestMode.IsOff && CombatState.IsLiveCombat())
            {
                ashOrigin = NMeltingCardOverlay.GetBurnHoleGlobalPosition(card)
                    ?? (NCard.FindOnTable(card) is { } cardNode && GodotObject.IsInstanceValid(cardNode)
                        ? cardNode.GlobalPosition
                        : null);
            }

            NMeltingCardOverlay.PlayMeltAway(card);
            if (ashOrigin.HasValue)
                NSunAndMoonCelestialVfx.SpawnAshFeedbackToEclipse(ashOrigin.Value);
            CardCmd.ClearAffliction(card);
            await CardCmd.Exhaust(choiceContext, card);
            meltedCount++;
        }

        if (meltedCount > 0 && Owner.IsAlive && !CombatManager.Instance.IsOverOrEnding)
        {
            // Cap melt-sourced Syzygy gain to at most +1 stack per round across all players (prevents instant MP lock).
            if (!_awardedSyzygyThisRound)
            {
                _awardedSyzygyThisRound = true;
                SetSyzygyStacks(Amount + 1, flash: true);
            }
            else
            {
                Flash();
            }

            // Defer actual GainBlock to AfterSideTurnStart(CombatSide.Enemy) right after vanilla Creature.ClearBlock().
            _pendingMeltBlock += meltedCount * MeltEmpowerBlock;
        }
    }

    protected override Task OnCreatureDeathAsync(
        PlayerChoiceContext choiceContext,
        Creature creature,
        CardModel? source,
        bool wasRemovalPrevented,
        float deathAnimLength)
    {
        if (wasRemovalPrevented)
            return Task.CompletedTask;

        if (creature == Owner)
        {
            _pendingMeltBlock = 0;
            _awardedSyzygyThisRound = false;
            ClearOwnedMeltingCards(playStabilize: true);
        }
        else if (creature.Player is { } deadPlayer)
        {
            ClearPlayerMeltingCards(deadPlayer);
        }

        return Task.CompletedTask;
    }

    public override Task AfterRemoved(Creature oldOwner)
    {
        _pendingMeltBlock = 0;
        _awardedSyzygyThisRound = false;
        ClearOwnedMeltingCards(playStabilize: false);
        return Task.CompletedTask;
    }

    public override Task AfterCombatEnd(CombatRoom room)
    {
        _pendingMeltBlock = 0;
        _awardedSyzygyThisRound = false;
        ClearOwnedMeltingCards(playStabilize: false);
        return Task.CompletedTask;
    }

    private static void PickDeterministic(List<CardModel> pool, Player player, int count, List<CardModel> destination)
    {
        int toTake = Math.Min(count, pool.Count);
        for (int i = 0; i < toTake; i++)
        {
            int idx = player.RunState.Rng.CombatCardSelection.NextInt(pool.Count);
            destination.Add(pool[idx]);
            pool.RemoveAt(idx);
        }
    }

    private void ClearPlayerMeltingCards(Player player)
    {
        foreach (CardModel card in _meltingCards.Where(c => c.Owner == player).ToArray())
        {
            _meltingCards.Remove(card);
            if (card.Affliction is ThingsMelting)
                CardCmd.ClearAffliction(card);
        }
    }

    private void ClearOwnedMeltingCards(bool playStabilize)
    {
        if (_meltingCards.Count == 0)
            return;

        foreach (CardModel card in _meltingCards.ToArray())
        {
            if (card.Affliction is not ThingsMelting)
                continue;
            if (playStabilize && card.Pile?.Type == PileType.Hand)
                NMeltingCardOverlay.PlayStabilize(card);
            CardCmd.ClearAffliction(card);
        }

        _meltingCards.Clear();
    }

    private void ClampAndSync()
    {
        if (!IsMutable)
            return;
        if (Amount > MaxCoronaStacks)
            SetAmount(MaxCoronaStacks, silent: true);
        else if (Amount < 1)
            SetAmount(1, silent: true);
        SyncDynamicVarsAndBackdrop();
    }

    private void SyncDynamicVars()
    {
        if (!IsMutable)
            return;
        DynamicVars["DamagePerStack"].BaseValue = ActiveDamagePerCoronaStack;
        DynamicVars["BonusDamage"].BaseValue = CurrentBonusDamage;
        DynamicVars["MeltCount"].BaseValue = _activeBonusMeltCount > 0 ? CurrentTurnMeltTargetCount : NextTurnMeltTargetCount;
        DynamicVars["MeltBlock"].BaseValue = MeltEmpowerBlock;
    }

    private void SyncDynamicVarsAndBackdrop()
    {
        if (!IsMutable)
            return;
        SyncDynamicVars();
        InvokeDisplayAmountChanged();
        NSunAndMoonBossBackground.Current?.SetSyzygyCoronaStacks(Amount);
    }
}
