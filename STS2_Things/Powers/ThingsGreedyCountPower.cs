using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Godot;
using HarmonyLib;
using MegaCrit.Sts2.Core.Combat;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.Entities.Creatures;
using MegaCrit.Sts2.Core.Entities.Players;
using MegaCrit.Sts2.Core.Entities.Powers;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.HoverTips;
using MegaCrit.Sts2.Core.Localization.DynamicVars;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Models.Powers;
using MegaCrit.Sts2.Core.Nodes.CommonUi;
using MegaCrit.Sts2.Core.Rooms;
using STS2_Things.Core.Models;
using STS2_Things.Monsters;
using STS2_Things.Visuals;

namespace STS2_Things.Powers;

/// <summary>
/// Per-player independent card counter for 贪婪巨著 (Greedy Tome): 【书页印记】.
/// Uses <see cref="PowerType.None"/> (like vanilla ImpaledPower) so Artifact neither blocks
/// nor wastes charges on it, and debuff-cleansing effects never purge it.
/// Tracks cards played across turns (0..12); after the 13th card resolves, triggers Greedy Tome's
/// devour snap (combat-only removal via CardPileCmd.RemoveFromCombat) and grants +3/+4 Strength.
/// </summary>
public sealed class ThingsGreedyCountPower : ThingsPowerModel
{
    private int _cardsPlayed;
    private Dictionary<CardModel, PlayerChoiceContext> _pendingDevourCards = [];
    private HashSet<CardModel> _devouredCards = [];
    private bool _isPulsing;

    public override PowerType Type => PowerType.None;

    public override PowerStackType StackType => PowerStackType.Counter;

    public override bool ShouldScaleInMultiplayer => false;

    public int CardsPlayed => _cardsPlayed;

    public bool IsHungryWarning => CardsPlayed >= ThingsGreedyTome.DevourCardThreshold - 1;

    public override int DisplayAmount => CardsPlayed;

    public override Color AmountLabelColor =>
        IsHungryWarning ? _debuffAmountLabelColor : _normalAmountLabelColor;

    protected override IEnumerable<DynamicVar> CanonicalVars =>
    [
        new IntVar("Amount", 0),
        new IntVar("Remaining", ThingsGreedyTome.DevourCardThreshold),
        new IntVar("Threshold", ThingsGreedyTome.DevourCardThreshold),
        new IntVar("StrengthGain", ThingsGreedyTome.BaseDevourStrengthGain),
    ];

    protected override IEnumerable<IHoverTip> ExtraHoverTips =>
        [HoverTipFactory.FromPower<StrengthPower>()];

    protected override string SmartDescriptionLocKey
    {
        get
        {
            if (IsMutable)
            {
                UpdateDynamicVars();
            }
            return base.SmartDescriptionLocKey;
        }
    }

    internal static bool IsDevouredCard(CardModel card)
    {
        if (card.Owner?.Creature.GetPower<ThingsGreedyCountPower>() is { } ownerPower &&
            ownerPower._devouredCards.Contains(card))
        {
            return true;
        }

        if (card.Owner?.Creature.CombatState is { } combatState)
        {
            foreach (Player player in combatState.Players)
            {
                if (player.Creature.GetPower<ThingsGreedyCountPower>() is { } power &&
                    power._devouredCards.Contains(card))
                {
                    return true;
                }
            }
        }

        return false;
    }

    internal bool TryConsumePendingDevour(CardModel card, out PlayerChoiceContext? choiceContext)
    {
        if (CombatManager.Instance.IsOverOrEnding || Owner.IsDead)
        {
            _pendingDevourCards.Remove(card);
            choiceContext = null;
            return false;
        }

        if (GetLivingGreedyTomes().Length == 0)
        {
            _pendingDevourCards.Clear();
            _devouredCards.Clear();
            choiceContext = null;
            return false;
        }

        if (_pendingDevourCards.Remove(card, out PlayerChoiceContext? stored))
        {
            choiceContext = stored;
            return true;
        }

        choiceContext = null;
        return false;
    }

    protected override void DeepCloneFields()
    {
        base.DeepCloneFields();
        _pendingDevourCards = new Dictionary<CardModel, PlayerChoiceContext>(_pendingDevourCards);
        _devouredCards = [.. _devouredCards];
    }

    protected override void AfterCloned()
    {
        base.AfterCloned();
        _cardsPlayed = 0;
        _pendingDevourCards = [];
        _devouredCards = [];
        _isPulsing = false;
    }

    public override Task AfterApplied(Creature? applier, CardModel? cardSource)
    {
        UpdateDynamicVars();
        InvokeDisplayAmountChanged();
        return Task.CompletedTask;
    }

    public override async Task AfterCardPlayed(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        if (CombatManager.Instance.IsOverOrEnding || Owner.IsDead)
            return;

        if (GetCardPlayActor(cardPlay) != Owner.Player)
            return;

        ThingsGreedyTome[] livingTomes = GetLivingGreedyTomes();
        if (livingTomes.Length == 0)
        {
            _pendingDevourCards.Clear();
            _devouredCards.Clear();
            return;
        }

        CardModel card = cardPlay.Card;
        bool isFirstPlay = cardPlay.PlayIndex == 0;
        // Only devour in AfterCardPlayed on the true final iteration of OnPlayWrapper's loop.
        // If PlayIndex < PlayCount - 1 and TransformIntoAfterPlay was set during OnPlay, keep
        // card in _pendingDevourCards so GreedyTomePendingTransformDevourPatch intercepts the
        // CardCmd.Transform call, devours the card, and returns a result that breaks the loop
        // without re-executing PlayIndex + 1 on a removed card.
        bool isLastPlay = cardPlay.PlayIndex >= cardPlay.PlayCount - 1;
        bool shouldDevourNow = false;

        if (isFirstPlay)
        {
            _cardsPlayed++;
            if (_cardsPlayed >= ThingsGreedyTome.DevourCardThreshold)
            {
                _cardsPlayed = 0;
                if (isLastPlay)
                {
                    shouldDevourNow = true;
                }
                else
                {
                    _pendingDevourCards[card] = choiceContext;
                }
            }

            UpdateDynamicVars();
            SyncWarningPulse();
            InvokeDisplayAmountChanged();

            if (IsHungryWarning)
            {
                foreach (ThingsGreedyTome tome in livingTomes)
                {
                    await tome.EnterHungryLoopIfIdleAsync();
                }
            }
        }
        else if (isLastPlay && _pendingDevourCards.Remove(card))
        {
            shouldDevourNow = true;
        }

        if (!shouldDevourNow)
            return;

        await ExecuteDevourAsync(choiceContext, card);
    }

    internal async Task ExecuteDevourAsync(PlayerChoiceContext choiceContext, CardModel card)
    {
        if (CombatManager.Instance.IsOverOrEnding || Owner.IsDead)
            return;

        ThingsGreedyTome[] livingTomes = GetLivingGreedyTomes();
        if (livingTomes.Length == 0)
            return;

        Flash();
        Vector2 cardOrigin = NGreedyTomeDevourVfx.GetCardOrigin(card);
        bool cardRemoved = false;
        for (int i = 0; i < livingTomes.Length; i++)
        {
            if (CombatManager.Instance.IsOverOrEnding)
                break;

            await livingTomes[i].DevourCardAsync(choiceContext, card, cardOrigin, shouldRemoveCard: !cardRemoved);
            if (!cardRemoved && card.HasBeenRemovedFromState)
            {
                cardRemoved = true;
                _devouredCards.Add(card);
            }
        }
    }

    protected override async Task OnCreatureDeathAsync(
        PlayerChoiceContext choiceContext,
        Creature creature,
        CardModel? source,
        bool wasRemovalPrevented,
        float deathAnimLength)
    {
        if (wasRemovalPrevented)
            return;

        if (creature == Owner)
        {
            _pendingDevourCards.Clear();
            _devouredCards.Clear();
            return;
        }

        if (creature.Monster is ThingsGreedyTome &&
            GetLivingGreedyTomes(exclude: creature).Length == 0 &&
            Owner.Powers.Contains(this))
        {
            _pendingDevourCards.Clear();
            _devouredCards.Clear();
            await PowerCmd.Remove(this);
        }
    }

    public override Task AfterRemoved(Creature oldOwner)
    {
        _pendingDevourCards.Clear();
        _devouredCards.Clear();
        if (_isPulsing)
        {
            _isPulsing = false;
            StopPulsing();
        }
        return Task.CompletedTask;
    }

    public override Task AfterCombatEnd(CombatRoom room)
    {
        _pendingDevourCards.Clear();
        _devouredCards.Clear();
        if (_isPulsing)
        {
            _isPulsing = false;
            StopPulsing();
        }
        return Task.CompletedTask;
    }

    private ThingsGreedyTome[] GetLivingGreedyTomes(Creature? exclude = null)
    {
        if (CombatState is not { } combatState)
            return [];

        return combatState.Enemies
            .Where(e => e != exclude && e.IsAlive && e.Monster is ThingsGreedyTome)
            .Select(static e => (ThingsGreedyTome)e.Monster!)
            .ToArray();
    }

    private void SyncWarningPulse()
    {
        if (IsHungryWarning && !_isPulsing)
        {
            _isPulsing = true;
            StartPulsing();
        }
        else if (!IsHungryWarning && _isPulsing)
        {
            _isPulsing = false;
            StopPulsing();
        }
    }

    private void UpdateDynamicVars()
    {
        if (!IsMutable)
            return;

        DynamicVars["Amount"].BaseValue = _cardsPlayed;
        DynamicVars["Remaining"].BaseValue = ThingsGreedyTome.DevourCardThreshold - _cardsPlayed;
        DynamicVars["Threshold"].BaseValue = ThingsGreedyTome.DevourCardThreshold;
        DynamicVars["StrengthGain"].BaseValue = ThingsGreedyTome.DevourStrengthGain;
    }
}

/// <summary>
/// Intercepts <c>CardModel.OnPlayWrapper</c>'s <c>TransformIntoAfterPlay</c> step when the 13th card
/// triggered multi-play (<c>PlayCount &gt; 1</c>) and requested a transform on an earlier play index.
/// Devours the card cleanly and returns a non-null <see cref="CardPileAddResult"/> so vanilla
/// <c>OnPlayWrapper</c> breaks out of its multi-play loop instead of replaying a removed card.
/// </summary>
[HarmonyPatch(
    typeof(CardCmd),
    nameof(CardCmd.Transform),
    typeof(CardModel),
    typeof(CardModel),
    typeof(CardPreviewStyle))]
internal static class GreedyTomePendingTransformDevourPatch
{
    private static bool Prefix(
        CardModel original,
        CardModel replacement,
        ref Task<CardPileAddResult?> __result)
    {
        if (original == null || replacement == null)
            return true;

        if (!ReferenceEquals(ThingsGreedyTome.GetPendingTransformAfterPlay(original), replacement))
            return true;

        ThingsGreedyCountPower? power = original.Owner?.Creature.GetPower<ThingsGreedyCountPower>();
        if (power == null || !power.TryConsumePendingDevour(original, out PlayerChoiceContext? choiceContext))
            return true;

        __result = DevourInsteadOfTransformAsync(power, choiceContext!, original, replacement);
        return false;
    }

    private static async Task<CardPileAddResult?> DevourInsteadOfTransformAsync(
        ThingsGreedyCountPower power,
        PlayerChoiceContext choiceContext,
        CardModel original,
        CardModel replacement)
    {
        await power.ExecuteDevourAsync(choiceContext, original);
        if (replacement.Pile == null && !replacement.HasBeenRemovedFromState)
        {
            replacement.RemoveFromState();
        }

        return new CardPileAddResult
        {
            success = true,
            cardAdded = original,
            oldPile = null,
            targetPile = PileType.None,
            modifyingModels = null,
        };
    }
}

/// <summary>
/// Prevents multiplayer pass-card effects (<c>CardModel.OnPlayWrapper</c> calling
/// <see cref="CardPileCmd.GiveToAnotherPlayer"/>) from resurrecting a card that Greedy Tome
/// already devoured / removed from combat state.
/// </summary>
[HarmonyPatch(
    typeof(CardPileCmd),
    nameof(CardPileCmd.GiveToAnotherPlayer),
    typeof(CardModel),
    typeof(Player),
    typeof(PileType),
    typeof(CardPilePosition),
    typeof(AbstractModel))]
internal static class GreedyTomeGiveToAnotherPlayerPatch
{
    private static bool Prefix(CardModel card, ref Task __result)
    {
        if (card != null && (card.HasBeenRemovedFromState || ThingsGreedyCountPower.IsDevouredCard(card)))
        {
            __result = Task.CompletedTask;
            return false;
        }

        return true;
    }
}
