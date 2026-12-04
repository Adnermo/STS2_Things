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
using MegaCrit.Sts2.Core.HoverTips;
using MegaCrit.Sts2.Core.Localization.DynamicVars;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Nodes.CommonUi;
using MegaCrit.Sts2.Core.Random;
using MegaCrit.Sts2.Core.Rooms;
using MegaCrit.Sts2.Core.Saves.Runs;
using STS2_Things.Afflictions;
using STS2_Things.Core.Models;
using STS2_Things.Powers;
using STS2_Things.Visuals;

namespace STS2_Things.Relics;

/// <summary>
/// Event relic from 半幅星夜 (Half-Finished Starry Night):
/// At the start of Turn 1 of your next combat, 2 random cards in your Hand become Scribbled (涂鸦).
/// Handles clean wash-off on play, pile change, or turn end when Imagination Beast is absent.
/// </summary>
public sealed class ThingsWetOilPaint : ThingsRelicModel
{
    public const int Duration = 1;
    public const int ScribbleCardCount = 2;

    private int _remainingCombats = Duration;
    private bool _appliedThisCombat;

    public override RelicRarity Rarity => RelicRarity.Event;
    public override bool ShowCounter => true;
    public override int DisplayAmount => RemainingCombats;
    public override bool IsUsedUp => RemainingCombats <= 0;

    protected override IEnumerable<DynamicVar> CanonicalVars =>
    [
        new IntVar("Combats", Duration),
        new CardsVar(ScribbleCardCount),
    ];

    protected override IEnumerable<IHoverTip> ExtraHoverTips =>
        HoverTipFactory.FromAffliction<ThingsScribbled>();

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
            : AppliedThisCombat ? RelicStatus.Active : RelicStatus.Normal;
        InvokeDisplayAmountChanged();
    }

    internal void Extend() => RemainingCombats += Duration;

    private bool HasLivingBeastScribblesPower()
    {
        ICombatState? combatState = Owner.Creature.CombatState;
        return combatState != null &&
               combatState.Enemies.Any(static e => e.IsAlive && e.HasPower<ThingsFlowingScribblesPower>());
    }

    public override async Task AfterPlayerTurnStartLate(PlayerChoiceContext choiceContext, Player player)
    {
        if (player != Owner || IsUsedUp || AppliedThisCombat || CombatManager.Instance.IsOverOrEnding || player.Creature.IsDead)
            return;

        PlayerCombatState? pcs = player.PlayerCombatState;
        if (pcs == null || pcs.TurnNumber != 1)
            return;

        AppliedThisCombat = true;

        AfflictionModel scribbledModel = ModelDb.Affliction<ThingsScribbled>();
        List<CardModel> candidates = pcs.Hand.Cards
            .Where(card => card.Affliction == null && scribbledModel.CanAfflict(card))
            .ToList();

        if (candidates.Count == 0)
            return;

        List<CardModel> preferred = [];
        List<CardModel> fallback = [];
        foreach (CardModel candidate in candidates)
        {
            if (ThingsScribbled.HasReducibleNumbers(candidate))
                preferred.Add(candidate);
            else
                fallback.Add(candidate);
        }

        Rng selectRng = player.RunState.Rng.CombatCardSelection;
        List<CardModel> chosen = preferred.Count > ScribbleCardCount
            ? PickDeterministicCards(preferred, ScribbleCardCount, selectRng)
            : [.. preferred];

        int remainingSlots = ScribbleCardCount - chosen.Count;
        if (remainingSlots > 0 && fallback.Count > 0)
        {
            chosen.AddRange(fallback.Count > remainingSlots
                ? PickDeterministicCards(fallback, remainingSlots, selectRng)
                : fallback);
        }

        await CardCmd.AfflictAndPreview<ThingsScribbled>(chosen, 1, CardPreviewStyle.None);

        bool anyScribbled = false;
        foreach (CardModel card in chosen)
        {
            if (card.Affliction is ThingsScribbled scribbled)
            {
                anyScribbled = true;
                if (!card.EnergyCost.CostsX && card.EnergyCost.Canonical >= 0)
                {
                    int rolledCost = selectRng.NextInt(
                        ThingsScribbled.MinScrambledCost,
                        ThingsScribbled.MaxScrambledCostInclusive + 1);
                    scribbled.ApplyScrambledCost(card, rolledCost);
                }

                scribbled.InitializeScribbledNumbers(card, selectRng);
            }
        }

        if (anyScribbled)
        {
            pcs.RecalculateCardValues();
            Flash();
        }
    }

    public override Task AfterCardPlayed(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        if (!AppliedThisCombat || CombatManager.Instance.IsOverOrEnding || HasLivingBeastScribblesPower())
            return Task.CompletedTask;

        CardModel card = cardPlay.Card;
        bool isLastPlay = cardPlay.PlayIndex >= cardPlay.PlayCount - 1;
        if (isLastPlay && card.Owner == Owner && card.Affliction is ThingsScribbled)
        {
            NScribbledCardOverlay.PlayWashOff(card);
            CardCmd.ClearAffliction(card);
        }

        return Task.CompletedTask;
    }

    public override Task AfterCardChangedPiles(CardModel card, PileType oldPileType, AbstractModel? clonedBy)
    {
        if (!AppliedThisCombat || HasLivingBeastScribblesPower())
            return Task.CompletedTask;

        if (card.Owner == Owner &&
            card.Affliction is ThingsScribbled &&
            card.Pile?.Type is not (PileType.Hand or PileType.Play))
        {
            CardCmd.ClearAffliction(card);
        }

        return Task.CompletedTask;
    }

    public override Task BeforeFlush(PlayerChoiceContext choiceContext, Player player)
    {
        if (!AppliedThisCombat || player != Owner || CombatManager.Instance.IsOverOrEnding || HasLivingBeastScribblesPower())
            return Task.CompletedTask;

        PlayerCombatState? pcs = player.PlayerCombatState;
        if (pcs == null)
            return Task.CompletedTask;

        foreach (CardModel card in pcs.Hand.Cards.ToArray())
        {
            if (card.Affliction is ThingsScribbled)
            {
                NScribbledCardOverlay.PlayWashOff(card);
                CardCmd.ClearAffliction(card);
            }
        }

        return Task.CompletedTask;
    }

    public override Task AfterCombatEnd(CombatRoom room)
    {
        if (AppliedThisCombat)
        {
            RemainingCombats--;
            AppliedThisCombat = false;
        }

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
