using System;
using System.Collections.Generic;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.HoverTips;
using MegaCrit.Sts2.Core.Localization;
using MegaCrit.Sts2.Core.Models;
using STS2_Things.Powers;

namespace STS2_Things.Afflictions;

/// <summary>
/// Which half of a deconstructed card a <see cref="ThingsDeconstructed"/> fragment carries.
/// </summary>
public enum DeconstructedFragmentKind
{
    /// <summary>
    /// Retains the original card's portrait artwork; description text box is emptied into a Cubist void canvas.
    /// </summary>
    Portrait = 0,

    /// <summary>
    /// Retains the original card's live description text; portrait artwork window is emptied into a Cubist easel void.
    /// </summary>
    Description = 1,
}

/// <summary>
/// Native card affliction applied by 想象之兽 (Beast of Imagination)'s Picasso Cubism Form (【立体主义形态】):
/// 【解构】 (Deconstructed).
/// Auto-resolves its card overlay to <c>res://scenes/cards/overlays/afflictions/things_deconstructed.tscn</c>.
///
/// Gameplay semantics:
/// - Splits 1 playable card in Hand into two paired 1-cost Retain fragments:
///     1. Portrait Half (卡面片): keeps the original artwork, empties the description box.
///     2. Description Half (描述片): keeps the original description text, empties the portrait artwork.
/// - Both fragments cost 1 Energy, have <see cref="CardKeyword.Retain"/>, target Self freely,
///   and produce NO effect when played (vanishing cleanly to <see cref="PileType.None"/> without triggering Exhaust).
/// - Once BOTH halves of a pair have been played, the exact original <see cref="CardModel"/> (preserving
///   upgrades, enchantments, runtime state, and master-deck link) is restored directly back into Hand!
/// </summary>
public sealed class ThingsDeconstructed : AfflictionModel
{
    public const int FragmentEnergyCost = 1;

    private int _pairId;
    private DeconstructedFragmentKind _fragmentKind = DeconstructedFragmentKind.Portrait;
    private bool _initialized;
    private bool _consumed;

    public override bool HasExtraCardText => false;

    public override bool CanAfflictUnplayableCards => false;

    public bool IsInitialized => _initialized;

    public int PairId => _pairId;

    public DeconstructedFragmentKind FragmentKind => _fragmentKind;

    public bool IsConsumed => _consumed;

    public TargetType TargetType => TargetType.Self;

    protected override IEnumerable<IHoverTip> ExtraHoverTips =>
    [
        HoverTipFactory.FromKeyword(CardKeyword.Retain),
    ];

    public override bool CanAfflictCardType(CardType type) => true;

    public override bool CanAfflict(CardModel card)
    {
        if (ThingsFlowingScribblesPower.HasAnyStyleAffliction(card))
            return false;
        if (!base.CanAfflict(card))
            return false;

        // Skip X-cost, negative/unplayable cost, X-star-cost, turn-end-in-hand statuses/curses, and dupes
        if (card.EnergyCost.CostsX || card.EnergyCost.Canonical < 0)
            return false;
        if (card.HasStarCostX)
            return false;
        if (card.HasTurnEndInHandEffect)
            return false;
        if (card.IsDupe)
            return false;

        return true;
    }

    protected override void DeepCloneFields()
    {
        base.DeepCloneFields();
        // Primitive fields (_pairId, _fragmentKind, _initialized, _consumed) are copied by MemberwiseClone.
    }

    protected override void AfterCloned()
    {
        base.AfterCloned();
        if (!_initialized)
        {
            _pairId = 0;
            _fragmentKind = DeconstructedFragmentKind.Portrait;
            _consumed = false;
        }
    }

    public void InitializeFragment(int pairId, DeconstructedFragmentKind fragmentKind)
    {
        AssertMutable();
        _pairId = pairId;
        _fragmentKind = fragmentKind;
        _initialized = true;
        _consumed = false;
    }

    /// <summary>
    /// Idempotency guard against replay effects (Echo Form / Double Tap / Burst) so a fragment is
    /// only counted once when played.
    /// </summary>
    public bool TryMarkConsumed()
    {
        if (_consumed)
            return false;

        _consumed = true;
        return true;
    }

    public override void BeforeRemoved()
    {
        base.BeforeRemoved();
        _initialized = false;
        _consumed = false;
    }

    public override CardLocation ModifyCardPlayResultLocation(
        CardModel card,
        bool isAutoPlay,
        ResourceInfo resources,
        CardLocation cardLocation)
    {
        // AfflictionModel hooks run AFTER all PowerModels (Corruption, Rebound, Feral, etc.),
        // so redirecting played fragments to PileType.None cleanly removes them without triggering Exhaust!
        if (HasCard && card == Card && _initialized)
        {
            return new CardLocation(cardLocation.player, PileType.None, CardPilePosition.Bottom);
        }

        return cardLocation;
    }

    public string GetBadgeText()
    {
        string key = _fragmentKind == DeconstructedFragmentKind.Portrait
            ? "THINGS_DECONSTRUCTED.badge.portrait"
            : "THINGS_DECONSTRUCTED.badge.description";
        if (LocString.Exists("afflictions", key))
        {
            return new LocString("afflictions", key).GetFormattedText();
        }

        return _fragmentKind == DeconstructedFragmentKind.Portrait
            ? "解构 · 卡面片"
            : "解构 · 描述片";
    }

    public string GetDisplayCostText(CardModel card)
    {
        if (card.EnergyCost.CostsX || card.EnergyCost.Canonical < 0)
            return FragmentEnergyCost.ToString();

        int cost = Math.Max(0, card.EnergyCost.GetWithModifiers(CostModifiers.All));
        return cost.ToString();
    }
}
