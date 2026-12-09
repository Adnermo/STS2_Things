using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using MegaCrit.Sts2.Core.Combat;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.Entities.Creatures;
using MegaCrit.Sts2.Core.Entities.Players;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.Localization.DynamicVars;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Nodes.Cards;
using MegaCrit.Sts2.Core.ValueProps;
using STS2_Things.Hooks;
using STS2_Things.Powers;
using STS2_Things.Visuals;

namespace STS2_Things.Afflictions;

/// <summary>
/// Active scaling lane for a <see cref="ThingsAsciiEncoded"/> card in Hand.
/// </summary>
public enum AsciiScaleMode
{
    None = 0,
    HeadDouble = 1,
    TailHalf = 2,
}

/// <summary>
/// Native card affliction applied by 想象之兽 / 字符之兽 (Beast of Imagination / Beast of ASCII)
/// during its Multi-Color ANSI BBS Ascii Form (【纯字符形态】): 【字符化】 (Encoded).
/// Auto-resolves its card overlay to <c>res://scenes/cards/overlays/afflictions/things_ascii_encoded.tscn</c>.
///
/// Gameplay semantics (Whole-Hand Position-Bitshift Rule):
/// - While Pure ASCII form is active, every playable card in Hand receives <see cref="ThingsAsciiEncoded"/>
///   (at turn start, on form entry, and immediately when drawn or created in Hand).
/// - The leftmost <see cref="ThingsAsciiEncoded"/> card in Hand (<see cref="AsciiScaleMode.HeadDouble"/>)
///   has ALL eligible positive numeric values doubled (<c>×2</c>), INCLUDING Energy/Star Cost capped at
///   <see cref="MaxDoubledCost"/> (<c>3</c>; cards already costing <c>&gt;= 3</c>, <c>0</c>, or <c>X</c>
///   are never discounted or corrupted).
/// - Every other <see cref="ThingsAsciiEncoded"/> card in Hand (<see cref="AsciiScaleMode.TailHalf"/>)
///   has ALL eligible positive numeric values halved (<c>÷2</c>, rounded down with minimum <c>1</c> so
///   cards never emit broken 0-stack powers or empty icons), EXCLUDING Cost.
/// - As cards are played, drawn, discarded, or exhausted, the Hand re-evaluates dynamically and losslessly
///   so the new leftmost card immediately promotes to <c>×2</c>.
/// - Clears cleanly after play, when leaving Hand, at player turn end, on form exit, and on Boss death.
/// </summary>
public sealed class ThingsAsciiEncoded : AfflictionModel
{
    public const int MaxDoubledCost = 3;

    // Preserved legacy constants so older diagnostics/tests referencing them still compile cleanly.
    public const int SyntaxErrorBossBlockBase = 0;
    public const int SyntaxErrorBossBlockA19 = 0;

    internal enum AsciiVarKind
    {
        Ignored,
        DamageHook,
        BlockHook,
        PowerHook,
        DirectValue,
    }

    internal readonly record struct DirectAsciiEntry(int OriginalBase, decimal AppliedDelta);

    private readonly record struct DynamicVarShapeInfo(bool IsPowerVar, Type? PowerType);

    private readonly record struct CachedVarSlot(string Name, AsciiVarKind KindIgnoringBaseValue);

    private sealed class CardTypeVarLayout(
        CachedVarSlot[] slots,
        bool baseHasCalculatedVar,
        bool baseHasHookedOrHitCountCalculated,
        bool baseHasDamageVar)
    {
        public CachedVarSlot[] Slots { get; } = slots;
        public bool BaseHasCalculatedVar { get; } = baseHasCalculatedVar;
        public bool BaseHasHookedOrHitCountCalculated { get; } = baseHasHookedOrHitCountCalculated;
        public bool BaseHasDamageVar { get; } = baseHasDamageVar;
    }

    internal readonly struct PlayerBatchScope : IDisposable
    {
        private readonly Player? _player;

        internal PlayerBatchScope(Player? player)
        {
            _player = player;
            EnterPlayerBatch(player);
        }

        public void Dispose()
        {
            ExitPlayerBatch(_player);
        }
    }

    private static readonly ConcurrentDictionary<Type, DynamicVarShapeInfo> s_varShapeCache = new();
    private static readonly ConcurrentDictionary<Type, CardTypeVarLayout> s_cardTypeLayoutCache = new();
    private static readonly object s_batchLock = new();
    private static readonly Dictionary<Player, int> s_batchingPlayers = new(ReferenceEqualityComparer.Instance);

    [ThreadStatic]
    private static bool _syncingHand;

    internal static PlayerBatchScope BeginPlayerBatch(Player? player) => new(player);

    private static void EnterPlayerBatch(Player? player)
    {
        if (player == null)
            return;

        lock (s_batchLock)
        {
            s_batchingPlayers.TryGetValue(player, out int count);
            s_batchingPlayers[player] = count + 1;
        }
    }

    private static void ExitPlayerBatch(Player? player)
    {
        if (player == null)
            return;

        lock (s_batchLock)
        {
            if (s_batchingPlayers.TryGetValue(player, out int count))
            {
                if (count <= 1)
                    s_batchingPlayers.Remove(player);
                else
                    s_batchingPlayers[player] = count - 1;
            }
        }
    }

    private static bool IsBatchingPlayer(Player? player)
    {
        if (player == null)
            return false;

        lock (s_batchLock)
        {
            return s_batchingPlayers.ContainsKey(player);
        }
    }

    private Dictionary<string, AsciiVarKind> _kinds = new(StringComparer.Ordinal);
    private Dictionary<string, DirectAsciiEntry> _directEntries = new(StringComparer.Ordinal);
    private List<string> _directKeys = new();
    private AsciiScaleMode _appliedMode = AsciiScaleMode.None;
    private AsciiScaleMode _previewSyncedMode = AsciiScaleMode.None;
    private AsciiScaleMode _visualSyncedMode = AsciiScaleMode.None;
    private int _previewSyncedHandCount = -1;
    private bool _hasCalculatedVar;
    private AsciiScaleMode _lockedMode = AsciiScaleMode.None;
    private bool _hasPlaySnapshot;
    private bool _initialized;
    private bool _suppressHooks;

    public override bool CanAfflictUnplayableCards => false;

    public override bool HasExtraCardText => false;

    internal bool IsInitialized => _initialized;

    internal bool SuppressHooks
    {
        get => _suppressHooks;
        set => _suppressHooks = value;
    }

    public AsciiScaleMode AppliedMode => _appliedMode;

    public AsciiScaleMode LockedMode => _lockedMode;

    public bool HasPlaySnapshot => _hasPlaySnapshot;

    public bool IsOutOfOrderLocked => _hasPlaySnapshot && _lockedMode == AsciiScaleMode.TailHalf;

    public override bool CanAfflictCardType(CardType type) => true;

    public override bool CanAfflict(CardModel card)
    {
        if (ThingsFlowingScribblesPower.HasAnyStyleAffliction(card))
            return false;

        return base.CanAfflict(card);
    }

    public static int ComputeScaledValue(int value, AsciiScaleMode mode)
    {
        if (value <= 0)
            return value;

        return mode switch
        {
            AsciiScaleMode.HeadDouble => value * 2,
            AsciiScaleMode.TailHalf => Math.Max(1, value / 2),
            _ => value,
        };
    }

    public static decimal ComputeDoubledCost(decimal originalCost)
    {
        if (originalCost <= 0m)
            return originalCost;

        decimal cappedDouble = Math.Min(MaxDoubledCost, originalCost * 2m);
        return Math.Max(originalCost, cappedDouble);
    }

    /// <summary>
    /// Returns all cards in <paramref name="owner"/>'s Hand currently afflicted with
    /// <see cref="ThingsAsciiEncoded"/> in exact left-to-right Hand order (<c>index 0</c> = leftmost HEAD).
    /// </summary>
    public static IReadOnlyList<CardModel> GetEncodedCardsInHand(Player? owner)
    {
        IReadOnlyList<CardModel>? handCards = owner?.PlayerCombatState?.Hand?.Cards;
        if (handCards == null || handCards.Count == 0)
            return Array.Empty<CardModel>();

        var result = new List<CardModel>(handCards.Count);
        for (int i = 0; i < handCards.Count; i++)
        {
            CardModel card = handCards[i];
            if (card.Affliction is ThingsAsciiEncoded)
            {
                result.Add(card);
            }
        }

        return result;
    }

    /// <summary>
    /// Returns this card's 1-based left-to-right position among all <see cref="ThingsAsciiEncoded"/>
    /// cards currently in Hand (<c>1</c> = leftmost <c>[首位 ×2]</c>, <c>2+</c> = <c>[其余 ÷2]</c>),
    /// or <c>0</c> when the card is not currently in Hand.
    /// </summary>
    public int GetSyntaxOrderIndex()
    {
        if (!HasCard || Card.Pile?.Type != PileType.Hand)
            return 0;

        IReadOnlyList<CardModel>? handCards = Card.Owner?.PlayerCombatState?.Hand?.Cards;
        if (handCards == null || handCards.Count == 0)
            return 0;

        int order = 0;
        for (int i = 0; i < handCards.Count; i++)
        {
            CardModel candidate = handCards[i];
            if (candidate.Affliction is ThingsAsciiEncoded)
            {
                order++;
                if (ReferenceEquals(candidate, Card))
                    return order;
            }
        }

        return 0;
    }

    /// <summary>
    /// Resolves the live <see cref="AsciiScaleMode"/> for this card (preferring the locked play snapshot
    /// once the card is mid-play, otherwise querying its real-time left-to-right position in Hand).
    /// </summary>
    public AsciiScaleMode ResolveActiveMode()
    {
        if (!HasCard)
            return AsciiScaleMode.None;

        if (_hasPlaySnapshot || Card.Pile?.Type == PileType.Play)
            return _lockedMode;

        int index = GetSyntaxOrderIndex();
        if (index <= 0)
            return AsciiScaleMode.None;

        return index == 1 ? AsciiScaleMode.HeadDouble : AsciiScaleMode.TailHalf;
    }

    public bool IsLeftmostInHand() => ResolveActiveMode() == AsciiScaleMode.HeadDouble;

    public bool IsOutOfOrderInHand() => ResolveActiveMode() == AsciiScaleMode.TailHalf;

    /// <summary>
    /// Synchronizes DirectValue scaling, cost-change notifications, dynamic var previews, and visual overlays
    /// for EVERY <see cref="ThingsAsciiEncoded"/> card in <paramref name="owner"/>'s Hand.
    /// </summary>
    public static void SyncHandScaling(Player? owner, bool refreshVisuals = true) =>
        SyncHandScalingInternal(owner, refreshVisuals, updatePreviews: true);

    internal static void SyncHandScalingModesOnly(Player? owner) =>
        SyncHandScalingInternal(owner, refreshVisuals: false, updatePreviews: false);

    internal static bool HasCalculatedEncodedCardInHand(Player? owner)
    {
        IReadOnlyList<CardModel>? handCards = owner?.PlayerCombatState?.Hand?.Cards;
        if (handCards == null)
            return false;

        for (int i = 0; i < handCards.Count; i++)
        {
            if (handCards[i].Affliction is ThingsAsciiEncoded { IsMutable: true, _hasCalculatedVar: true })
                return true;
        }

        return false;
    }

    internal void MarkSyncedForHand(int handCount, bool visualsUpdated)
    {
        _previewSyncedMode = _appliedMode;
        _previewSyncedHandCount = handCount;
        if (visualsUpdated)
        {
            _visualSyncedMode = _appliedMode;
        }
    }

    private static void SyncHandScalingInternal(Player? owner, bool refreshVisuals, bool updatePreviews)
    {
        if (owner == null || _syncingHand)
            return;

        IReadOnlyList<CardModel>? handCards = owner.PlayerCombatState?.Hand?.Cards;
        if (handCards == null || handCards.Count == 0)
            return;

        _syncingHand = true;
        try
        {
            int handCount = handCards.Count;
            int order = 0;
            for (int i = 0; i < handCount; i++)
            {
                CardModel card = handCards[i];
                if (card.Affliction is not ThingsAsciiEncoded encoded || !encoded.IsMutable)
                    continue;

                order++;
                AsciiScaleMode desiredMode = order == 1
                    ? AsciiScaleMode.HeadDouble
                    : AsciiScaleMode.TailHalf;

                bool wasInitialized = encoded._initialized;
                bool changed = encoded.EnsureInitializedAndApplyMode(card, desiredMode);
                if (changed)
                {
                    card.InvokeEnergyCostChanged();
                }

                bool calcHandChanged = encoded._hasCalculatedVar && encoded._previewSyncedHandCount != handCount;
                bool needsPreview = updatePreviews &&
                                    (!wasInitialized || changed || encoded._previewSyncedMode != desiredMode || calcHandChanged);
                bool needsVisual = refreshVisuals && (needsPreview || changed || encoded._visualSyncedMode != desiredMode);
                NCard? cardNode = needsVisual ? NCard.FindOnTable(card) : null;
                bool canUpdateVisualsNow = needsVisual &&
                                           cardNode != null &&
                                           Godot.GodotObject.IsInstanceValid(cardNode) &&
                                           cardNode.IsNodeReady();

                // NCard.UpdateVisuals already performs ClearPreview + UpdateDynamicVarPreview internally;
                // only invoke manual preview recomputation when no visual update will run for this card.
                if (canUpdateVisualsNow)
                {
                    cardNode!.UpdateVisuals(PileType.Hand, CardPreviewMode.Normal);
                    encoded._visualSyncedMode = desiredMode;
                    if (needsPreview)
                    {
                        encoded._previewSyncedMode = desiredMode;
                        encoded._previewSyncedHandCount = handCount;
                    }
                }
                else if (needsPreview)
                {
                    card.DynamicVars.ClearPreview();
                    card.UpdateDynamicVarPreview(CardPreviewMode.Normal, null, card.DynamicVars);
                    encoded._previewSyncedMode = desiredMode;
                    encoded._previewSyncedHandCount = handCount;
                }
            }
        }
        finally
        {
            _syncingHand = false;
        }
    }

    internal void SnapshotModeForPlay(CardModel card)
    {
        if (!IsMutable || !HasCard || !ReferenceEquals(card, Card))
            return;
        if (card.Pile?.Type != PileType.Hand)
            return;

        AsciiScaleMode mode = GetSyntaxOrderIndex() == 1
            ? AsciiScaleMode.HeadDouble
            : AsciiScaleMode.TailHalf;
        EnsureInitializedAndApplyMode(card, mode);
        _lockedMode = mode;
        _hasPlaySnapshot = true;
    }

    protected override void DeepCloneFields()
    {
        base.DeepCloneFields();
        _kinds = new Dictionary<string, AsciiVarKind>(_kinds, StringComparer.Ordinal);
        _directEntries = new Dictionary<string, DirectAsciiEntry>(_directEntries, StringComparer.Ordinal);
        _directKeys = new List<string>(_directKeys);
        _suppressHooks = false;
    }

    protected override void AfterCloned()
    {
        base.AfterCloned();
        if (!_initialized)
        {
            _kinds.Clear();
            _directEntries.Clear();
            _directKeys.Clear();
            _appliedMode = AsciiScaleMode.None;
            _previewSyncedMode = AsciiScaleMode.None;
            _visualSyncedMode = AsciiScaleMode.None;
            _previewSyncedHandCount = -1;
            _hasCalculatedVar = false;
            _lockedMode = AsciiScaleMode.None;
            _hasPlaySnapshot = false;
        }
        else
        {
            _previewSyncedMode = AsciiScaleMode.None;
            _visualSyncedMode = AsciiScaleMode.None;
            _previewSyncedHandCount = -1;
        }

        _suppressHooks = false;
    }

    public override void AfterApplied()
    {
        base.AfterApplied();
        _hasPlaySnapshot = false;
        _lockedMode = AsciiScaleMode.None;
        _previewSyncedMode = AsciiScaleMode.None;
        _visualSyncedMode = AsciiScaleMode.None;
        _previewSyncedHandCount = -1;
        if (HasCard)
        {
            EnsureVarClassification(Card);
            if (Card.Pile?.Type == PileType.Hand && !IsBatchingPlayer(Card.Owner))
            {
                AsciiScaleMode initialMode = GetSyntaxOrderIndex() == 1
                    ? AsciiScaleMode.HeadDouble
                    : AsciiScaleMode.TailHalf;
                EnsureInitializedAndApplyMode(Card, initialMode);
                Card.InvokeEnergyCostChanged();
            }
        }
    }

    public override void BeforeRemoved()
    {
        if (HasCard)
        {
            CardModel card = Card;
            bool skipHandPreviewRefresh = card.Pile?.Type == PileType.Hand && IsBatchingPlayer(card.Owner);
            RestoreDirectVars(card);
            _appliedMode = AsciiScaleMode.None;
            _previewSyncedMode = AsciiScaleMode.None;
            _visualSyncedMode = AsciiScaleMode.None;
            _previewSyncedHandCount = -1;
            _hasCalculatedVar = false;
            _lockedMode = AsciiScaleMode.None;
            _hasPlaySnapshot = false;
            _initialized = false;
            _suppressHooks = false;
            card.InvokeEnergyCostChanged();
            if (!skipHandPreviewRefresh)
            {
                card.DynamicVars.ClearPreview();
                card.UpdateDynamicVarPreview(CardPreviewMode.Normal, null, card.DynamicVars);
            }
        }

        _kinds.Clear();
        _directEntries.Clear();
        _directKeys.Clear();
        _appliedMode = AsciiScaleMode.None;
        _previewSyncedMode = AsciiScaleMode.None;
        _visualSyncedMode = AsciiScaleMode.None;
        _previewSyncedHandCount = -1;
        _hasCalculatedVar = false;
        _lockedMode = AsciiScaleMode.None;
        _hasPlaySnapshot = false;
        _initialized = false;
        _suppressHooks = false;
        base.BeforeRemoved();
    }

    /// <summary>
    /// Restores all DirectValue deltas on a detached preview clone (<c>card.Pile == null</c>) before
    /// Upgrade/Downgrade preview calculations so upgrade previews never inherit ASCII scaling.
    /// </summary>
    internal void RestoreUnscaledStateForPreview(CardModel card)
    {
        if (!IsMutable || !card.IsMutable || card.Pile != null)
            return;

        RestoreDirectVars(card);
        _appliedMode = AsciiScaleMode.None;
        _previewSyncedMode = AsciiScaleMode.None;
        _visualSyncedMode = AsciiScaleMode.None;
        _previewSyncedHandCount = -1;
    }

    internal void DisableForDetachedPreview(CardModel card)
    {
        if (!IsMutable || !card.IsMutable || card.Pile != null)
            return;

        RestoreDirectVars(card);
        _kinds.Clear();
        _directEntries.Clear();
        _directKeys.Clear();
        _appliedMode = AsciiScaleMode.None;
        _previewSyncedMode = AsciiScaleMode.None;
        _visualSyncedMode = AsciiScaleMode.None;
        _previewSyncedHandCount = -1;
        _hasCalculatedVar = false;
        _lockedMode = AsciiScaleMode.None;
        _hasPlaySnapshot = false;
        _initialized = false;
        _suppressHooks = false;
    }

    private static DynamicVarShapeInfo GetVarShape(DynamicVar dv) =>
        s_varShapeCache.GetOrAdd(dv.GetType(), static t =>
        {
            bool isPower = t.IsGenericType && t.GetGenericTypeDefinition() == typeof(PowerVar<>);
            return new DynamicVarShapeInfo(isPower, isPower ? t.GetGenericArguments()[0] : null);
        });

    private static bool IsHookedOrHitCountCalculatedVar(DynamicVar dv) =>
        dv is CalculatedDamageVar or CalculatedBlockVar ||
        (dv is CalculatedVar &&
         (string.Equals(dv.GetType().Name, "CalculatedHitCountVar", StringComparison.Ordinal) ||
          string.Equals(dv.Name, "CalculatedHits", StringComparison.Ordinal)));

    private static bool IsHitCountVar(DynamicVar dv) =>
        string.Equals(dv.GetType().Name, "HitCountVar", StringComparison.Ordinal);

    private static bool IsIntegralPositiveBaseValue(decimal baseValue) =>
        baseValue > 0m &&
        baseValue <= int.MaxValue &&
        baseValue == decimal.Truncate(baseValue);

    /// <summary>
    /// Identifies cards whose <see cref="PowerVar{T}"/>, <see cref="DamageVar"/>, or <see cref="BlockVar"/>
    /// is passed verbatim into a differently-typed wrapper power (e.g. <c>PowerVar&lt;StrengthPower&gt;</c>
    /// applied to <c>DemonFormPower</c> or <c>TemporaryStrengthPower</c>, or <c>BlockVar</c>/<c>DamageVar</c>
    /// applied to <c>ShroudPower</c>/<c>CacophonyPower</c>/<c>GodByrdPower</c>) or negated into a negative
    /// power stack (<c>Friendship</c>). Scaling these via <see cref="AsciiVarKind.DirectValue"/> keeps
    /// preview and execution aligned and prevents permanent stat leaks on temporary-stat powers whose
    /// <c>BeforeApplied</c> re-applies the inner stat power with the same <c>cardSource</c>.
    /// </summary>
    private static bool ShouldUseDirectValueInsteadOfHook(CardModel card, DynamicVar dv)
    {
        string entry = card.Id.Entry;
        string name = dv.Name;

        return entry switch
        {
            "DEMON_FORM" or "RUPTURE" or "SETUP_STRIKE" or "COORDINATE" or "FEEDING_FRENZY"
                or "FRIENDSHIP" or "THINGS_COAL_FIRED_SKEWER"
                => string.Equals(name, "StrengthPower", StringComparison.Ordinal),

            "ANTICIPATE" or "FADE" or "THINGS_COASTAL_OYSTERS"
                => string.Equals(name, "DexterityPower", StringComparison.Ordinal),

            "FOCUSED_STRIKE" or "HOTFIX" or "HYPERBEAM"
                => string.Equals(name, "FocusPower", StringComparison.Ordinal),

            "OBLIVION"
                => string.Equals(name, "DoomPower", StringComparison.Ordinal),

            "ARCHERY"
                => string.Equals(name, "AimPower", StringComparison.Ordinal),

            "SHROUD" or "PILLAR_OF_CREATION"
                => string.Equals(name, "Block", StringComparison.Ordinal),

            "CACOPHONY" or "GOD_BYRD"
                => string.Equals(name, "Damage", StringComparison.Ordinal),

            _ => false,
        };
    }

    internal static bool ShouldExcludeDirectVar(CardModel card, DynamicVar dv)
    {
        bool hasDamageVar = false;
        foreach (DynamicVar v in card.DynamicVars.Values)
        {
            if (v is DamageVar or OstyDamageVar or CalculatedDamageVar)
            {
                hasDamageVar = true;
                break;
            }
        }

        return ShouldExcludeDirectVar(card, dv, hasDamageVar);
    }

    private static bool ShouldExcludeDirectVar(CardModel card, DynamicVar dv, bool hasDamageVar)
    {
        // v114.0 refactored multi-hit attacks (TwinStrike, DaggerSpray, etc.) to carry HitCountVar
        // alongside DamageVar; scaling both would ×4 / ÷4 on v114.0 while v111.1 scales ×2 / ÷2.
        if (hasDamageVar && IsHitCountVar(dv))
            return true;

        string entry = card.Id.Entry;
        string name = dv.Name;

        // Inverted-polarity divisors, thresholds, requirements, countdowns, and unread/display-only constants.
        return entry switch
        {
            "NO_ESCAPE" => string.Equals(name, "DoomThreshold", StringComparison.Ordinal),
            "MY_SHINIES" => string.Equals(name, "Gold", StringComparison.Ordinal),
            "HEAVENLY_DRILL" => string.Equals(name, "Energy", StringComparison.Ordinal),
            "PACTS_END" => string.Equals(name, "Cards", StringComparison.Ordinal),
            "MAKE_IT_SO" => string.Equals(name, "Cards", StringComparison.Ordinal),
            "RIGHT_HAND_HAND" => string.Equals(name, "Energy", StringComparison.Ordinal),
            "THE_BOMB" => string.Equals(name, "Turns", StringComparison.Ordinal),
            "PANIC_BUTTON" => string.Equals(name, "Turns", StringComparison.Ordinal),
            "THINGS_ICED_CITRUS_FIZZ" => string.Equals(name, "TargetCost", StringComparison.Ordinal),
            "THINGS_BOUND_FOLIO" => string.Equals(name, "VolleyTrigger", StringComparison.Ordinal),
            "DOMINATE" => string.Equals(name, "StrengthPerVulnerable", StringComparison.Ordinal),
            "PALE_BLUE_DOT" => string.Equals(name, "CardPlay", StringComparison.Ordinal),
            "ROLLING_BOULDER" => string.Equals(name, "IncrementAmount", StringComparison.Ordinal),
            "RADIATE" => string.Equals(name, "Stars", StringComparison.Ordinal),
            "TEAR_ASUNDER" => string.Equals(name, "Repeat", StringComparison.Ordinal),
            "CACOPHONY" => string.Equals(name, "Cards", StringComparison.Ordinal),
            "KNIFE_TRAP" => string.Equals(name, "CalculationBase", StringComparison.Ordinal) ||
                            string.Equals(name, "CalculationExtra", StringComparison.Ordinal),
            "NORMALITY" => string.Equals(name, "CalculationBase", StringComparison.Ordinal) ||
                           string.Equals(name, "CalculationExtra", StringComparison.Ordinal),
            "TANK" => string.Equals(name, "DamageIncrease", StringComparison.Ordinal) ||
                      string.Equals(name, "DamageDecrease", StringComparison.Ordinal),
            _ => false,
        };
    }

    private static CardTypeVarLayout GetOrBuildCardLayout(CardModel card) =>
        s_cardTypeLayoutCache.GetOrAdd(card.GetType(), _ =>
        {
            List<DynamicVar> ordered = card.DynamicVars.Values
                .OrderBy(static v => v.Name, StringComparer.Ordinal)
                .ToList();
            bool hasCalculated = false;
            bool hasHookedOrHitCountCalculated = false;
            bool hasDamageVar = false;
            for (int i = 0; i < ordered.Count; i++)
            {
                DynamicVar v = ordered[i];
                if (v is CalculatedVar)
                {
                    hasCalculated = true;
                    if (IsHookedOrHitCountCalculatedVar(v))
                        hasHookedOrHitCountCalculated = true;
                }

                if (v is DamageVar or OstyDamageVar or CalculatedDamageVar)
                {
                    hasDamageVar = true;
                }
            }

            var slots = new CachedVarSlot[ordered.Count];
            for (int i = 0; i < ordered.Count; i++)
            {
                DynamicVar dv = ordered[i];
                slots[i] = new CachedVarSlot(
                    dv.Name,
                    ClassifyVarTemplate(card, dv, hasHookedOrHitCountCalculated, hasDamageVar));
            }

            return new CardTypeVarLayout(slots, hasCalculated, hasHookedOrHitCountCalculated, hasDamageVar);
        });

    private static AsciiVarKind ClassifyVarTemplate(
        CardModel card,
        DynamicVar dv,
        bool hasHookedOrHitCountCalculated,
        bool hasDamageVar)
    {
        if (dv is BoolVar or StringVar or IfUpgradedVar)
            return AsciiVarKind.Ignored;

        if (ShouldUseDirectValueInsteadOfHook(card, dv))
            return AsciiVarKind.DirectValue;

        if (dv is DamageVar or OstyDamageVar or CalculatedDamageVar)
            return AsciiVarKind.DamageHook;

        if (dv is BlockVar or CalculatedBlockVar)
            return AsciiVarKind.BlockHook;

        if (GetVarShape(dv).IsPowerVar)
            return AsciiVarKind.PowerHook;

        // Avoid double-scaling sub-components of CalculatedDamageVar / CalculatedBlockVar / CalculatedHits,
        // while allowing plain CalculatedVar cards (NoEscape, BeatIntoShape, CompileDriver, SteadyCadence,
        // Synchronize, Voltaic) to scale their CalculationBase / CalculationExtra cleanly.
        if (hasHookedOrHitCountCalculated && dv is CalculationBaseVar or CalculationExtraVar or ExtraDamageVar)
            return AsciiVarKind.Ignored;

        if (dv is CalculatedVar)
            return AsciiVarKind.Ignored;

        if (ShouldExcludeDirectVar(card, dv, hasDamageVar))
            return AsciiVarKind.Ignored;

        return AsciiVarKind.DirectValue;
    }

    private void EnsureVarClassification(CardModel card)
    {
        if (_initialized)
            return;

        _initialized = true;
        _kinds.Clear();
        _directEntries.Clear();
        _directKeys.Clear();
        _hasCalculatedVar = false;

        CardTypeVarLayout layout = GetOrBuildCardLayout(card);
        CachedVarSlot[] slots = layout.Slots;
        if (card.DynamicVars.Count == slots.Length)
        {
            bool matched = true;
            bool anyCalculatedNow = false;
            bool anyHookedCalcNow = false;
            bool anyDamageNow = false;
            for (int i = 0; i < slots.Length; i++)
            {
                CachedVarSlot slot = slots[i];
                if (!card.DynamicVars.TryGetValue(slot.Name, out DynamicVar? dv))
                {
                    matched = false;
                    break;
                }

                if (dv is CalculatedVar)
                {
                    anyCalculatedNow = true;
                    if (IsHookedOrHitCountCalculatedVar(dv))
                        anyHookedCalcNow = true;
                }

                if (dv is DamageVar or OstyDamageVar or CalculatedDamageVar)
                    anyDamageNow = true;

                AsciiVarKind kind = slot.KindIgnoringBaseValue;
                if (kind == AsciiVarKind.Ignored)
                    continue;

                if (kind == AsciiVarKind.DirectValue && !IsIntegralPositiveBaseValue(dv.BaseValue))
                    continue;

                _kinds[slot.Name] = kind;
                if (kind == AsciiVarKind.DirectValue)
                {
                    int origBase = (int)dv.BaseValue;
                    _directEntries[slot.Name] = new DirectAsciiEntry(origBase, 0m);
                    _directKeys.Add(slot.Name);
                }
            }

            if (matched &&
                anyCalculatedNow == layout.BaseHasCalculatedVar &&
                anyHookedCalcNow == layout.BaseHasHookedOrHitCountCalculated &&
                anyDamageNow == layout.BaseHasDamageVar)
            {
                _hasCalculatedVar = anyCalculatedNow;
                return;
            }

            _kinds.Clear();
            _directEntries.Clear();
            _directKeys.Clear();
            _hasCalculatedVar = false;
        }

        EnsureVarClassificationFallback(card);
    }

    private void EnsureVarClassificationFallback(CardModel card)
    {
        foreach (DynamicVar dv in card.DynamicVars.Values.OrderBy(static v => v.Name, StringComparer.Ordinal))
        {
            if (dv is CalculatedVar)
            {
                _hasCalculatedVar = true;
            }

            AsciiVarKind kind = ClassifyVar(card, dv);
            if (kind == AsciiVarKind.Ignored)
                continue;

            _kinds[dv.Name] = kind;
            if (kind == AsciiVarKind.DirectValue)
            {
                int origBase = (int)dv.BaseValue;
                if (origBase > 0)
                {
                    _directEntries[dv.Name] = new DirectAsciiEntry(origBase, 0m);
                    _directKeys.Add(dv.Name);
                }
            }
        }
    }

    internal bool EnsureInitializedAndApplyMode(CardModel card, AsciiScaleMode targetMode)
    {
        AssertMutable();
        bool wasInitialized = _initialized;
        EnsureVarClassification(card);

        bool modeChanged = _appliedMode != targetMode;
        if (wasInitialized && !modeChanged)
            return false;

        if (_directKeys.Count > 0)
        {
            for (int i = 0; i < _directKeys.Count; i++)
            {
                string varName = _directKeys[i];
                if (!_directEntries.TryGetValue(varName, out DirectAsciiEntry entry))
                    continue;
                if (!card.DynamicVars.TryGetValue(varName, out DynamicVar? dv))
                    continue;

                int desiredBase = targetMode == AsciiScaleMode.None
                    ? entry.OriginalBase
                    : ComputeScaledValue(entry.OriginalBase, targetMode);
                decimal desiredDelta = desiredBase - entry.OriginalBase;
                decimal adjustment = desiredDelta - entry.AppliedDelta;
                if (adjustment != 0m)
                {
                    dv.BaseValue += adjustment;
                    _directEntries[varName] = new DirectAsciiEntry(entry.OriginalBase, desiredDelta);
                }

                // Preserve OriginalBase as EnchantedValue so vanilla {Var:diff()} highlights doubled GREEN / halved RED!
                dv.EnchantedValue = entry.OriginalBase;
                dv.PreviewValue = dv.BaseValue;
            }
        }

        _appliedMode = targetMode;
        return modeChanged;
    }

    private void RestoreDirectVars(CardModel card)
    {
        if (_directKeys.Count == 0)
            return;

        for (int i = 0; i < _directKeys.Count; i++)
        {
            string varName = _directKeys[i];
            if (!_directEntries.TryGetValue(varName, out DirectAsciiEntry entry))
                continue;
            if (entry.AppliedDelta != 0m && card.DynamicVars.TryGetValue(varName, out DynamicVar? dv))
            {
                dv.BaseValue -= entry.AppliedDelta;
            }

            _directEntries[varName] = new DirectAsciiEntry(entry.OriginalBase, 0m);
        }
    }

    internal static AsciiVarKind ClassifyVar(CardModel card, DynamicVar dv)
    {
        bool hasHookedOrHitCountCalculated = false;
        bool hasDamageVar = false;
        foreach (DynamicVar v in card.DynamicVars.Values)
        {
            if (IsHookedOrHitCountCalculatedVar(v))
                hasHookedOrHitCountCalculated = true;
            if (v is DamageVar or OstyDamageVar or CalculatedDamageVar)
                hasDamageVar = true;
        }

        AsciiVarKind kind = ClassifyVarTemplate(card, dv, hasHookedOrHitCountCalculated, hasDamageVar);
        if (kind == AsciiVarKind.DirectValue && !IsIntegralPositiveBaseValue(dv.BaseValue))
            return AsciiVarKind.Ignored;

        return kind;
    }

    private static Type? GetPowerVarPowerType(DynamicVar dv) => GetVarShape(dv).PowerType;

    private static bool TryGetDamageVarProps(DynamicVar dv, out ValueProp props)
    {
        switch (dv)
        {
            case DamageVar d:
                props = d.Props;
                return true;
            case OstyDamageVar o:
                props = o.Props;
                return true;
            case CalculatedDamageVar c:
                props = c.Props;
                return true;
            default:
                props = default;
                return false;
        }
    }

    internal bool TryGetDamageMode(
        CardModel card,
        decimal inputDamage,
        ValueProp props,
        Creature? target,
        out AsciiScaleMode mode)
    {
        mode = ResolveActiveMode();
        if (!_initialized || mode == AsciiScaleMode.None)
            return false;

        // Self-HP-loss on card.Owner.Creature is handled cleanly via DirectValue (HpLossVar) so it never double-scales!
        if (target != null &&
            card.Owner?.Creature is { } ownerCreature &&
            ReferenceEquals(target, ownerCreature) &&
            (props.HasFlag(ValueProp.Unblockable) || !props.IsPoweredAttack()))
        {
            mode = AsciiScaleMode.None;
            return false;
        }

        foreach ((string name, AsciiVarKind kind) in _kinds)
        {
            if (kind == AsciiVarKind.DamageHook &&
                card.DynamicVars.TryGetValue(name, out DynamicVar? dv) &&
                TryGetDamageVarProps(dv, out ValueProp varProps) &&
                (varProps == props || (props.IsPoweredAttack() && varProps.IsPoweredAttack())))
            {
                _ = inputDamage;
                return true;
            }
        }

        mode = AsciiScaleMode.None;
        return false;
    }

    internal bool TryGetBlockMode(CardModel card, out AsciiScaleMode mode)
    {
        mode = ResolveActiveMode();
        if (!_initialized || mode == AsciiScaleMode.None)
            return false;

        foreach ((string _, AsciiVarKind kind) in _kinds)
        {
            if (kind == AsciiVarKind.BlockHook)
                return true;
        }

        mode = AsciiScaleMode.None;
        return false;
    }

    internal bool TryGetPowerMode(CardModel card, PowerModel power, out AsciiScaleMode mode)
    {
        mode = ResolveActiveMode();
        if (!_initialized || mode == AsciiScaleMode.None)
            return false;

        Type powerType = power.GetType();
        foreach ((string name, AsciiVarKind kind) in _kinds)
        {
            if (kind == AsciiVarKind.PowerHook &&
                card.DynamicVars.TryGetValue(name, out DynamicVar? dv) &&
                GetPowerVarPowerType(dv) == powerType)
            {
                return true;
            }
        }

        mode = AsciiScaleMode.None;
        return false;
    }

    internal void ApplyPreviewPassResults(
        CardModel card,
        CardPreviewMode previewMode,
        Creature? target,
        DynamicVarSet dynamicVarSet)
    {
        if (!_initialized)
            return;

        AsciiScaleMode mode = ResolveActiveMode();
        if (mode == AsciiScaleMode.None)
            return;

        bool runGlobalHooks = card.CombatState != null &&
            card.Owner != null &&
            (card.Pile?.Type is PileType.Hand or PileType.Play ||
             card.UpgradePreviewType == CardUpgradePreviewType.Combat);

        foreach (DynamicVar dv in dynamicVarSet.Values)
        {
            if (!_kinds.TryGetValue(dv.Name, out AsciiVarKind kind))
                continue;

            if (kind == AsciiVarKind.DirectValue)
            {
                if (_directEntries.TryGetValue(dv.Name, out DirectAsciiEntry entry))
                {
                    dv.EnchantedValue = entry.OriginalBase;
                    dv.PreviewValue = dv.BaseValue;
                }

                continue;
            }

            if (kind == AsciiVarKind.DamageHook && runGlobalHooks && AsciiDamageHookPatch.IsInstalled)
            {
                dv.UpdateCardPreview(card, previewMode, target, runGlobalHooks: true);
                continue;
            }

            int pre = (int)Math.Max(0m, dv.PreviewValue);
            if (pre > 0)
            {
                dv.PreviewValue = ComputeScaledValue(pre, mode);
            }
        }
    }

    public override bool TryModifyEnergyCostInCombat(CardModel card, decimal originalCost, out decimal modifiedCost)
    {
        if (!HasCard || !ReferenceEquals(card, Card) || card.EnergyCost.CostsX || originalCost <= 0m)
        {
            modifiedCost = originalCost;
            return false;
        }

        if (ResolveActiveMode() != AsciiScaleMode.HeadDouble)
        {
            modifiedCost = originalCost;
            return false;
        }

        modifiedCost = ComputeDoubledCost(originalCost);
        return modifiedCost != originalCost;
    }

    public override bool TryModifyStarCost(CardModel card, decimal originalCost, out decimal modifiedCost)
    {
        if (!HasCard || !ReferenceEquals(card, Card) || originalCost <= 0m)
        {
            modifiedCost = originalCost;
            return false;
        }

        if (ResolveActiveMode() != AsciiScaleMode.HeadDouble)
        {
            modifiedCost = originalCost;
            return false;
        }

        modifiedCost = ComputeDoubledCost(originalCost);
        return modifiedCost != originalCost;
    }

    public override Task BeforeCardAutoPlayed(CardModel card, Creature? target, AutoPlayType type)
    {
        if (HasCard && ReferenceEquals(card, Card) && !_hasPlaySnapshot && card.Pile?.Type == PileType.Hand)
        {
            SnapshotModeForPlay(card);
        }

        return Task.CompletedTask;
    }

    public override Task AfterCardChangedPiles(CardModel card, PileType oldPileType, AbstractModel? clonedBy)
    {
        if (!HasCard)
            return Task.CompletedTask;

        if (ReferenceEquals(card, Card))
        {
            if (card.Pile?.Type is not (PileType.Hand or PileType.Play))
            {
                _lockedMode = AsciiScaleMode.None;
                _hasPlaySnapshot = false;
                SyncHandScaling(card.Owner);
            }
            else if (oldPileType == PileType.Hand && card.Pile?.Type == PileType.Play)
            {
                SyncHandScaling(card.Owner);
            }
            else if (card.Pile?.Type == PileType.Hand)
            {
                // A pre-afflicted card entering or reordering to index 0 suppresses later
                // IsFirstMutableAsciiInHand() siblings, so it must sync hand scaling itself.
                SyncHandScaling(card.Owner);
            }
        }
        else if (Card.Pile?.Type == PileType.Hand &&
                 ReferenceEquals(card.Owner, Card.Owner) &&
                 (oldPileType == PileType.Hand || card.Pile?.Type == PileType.Hand) &&
                 !(card.Affliction is ThingsAsciiEncoded { IsMutable: true } && card.Pile?.Type is PileType.Hand or PileType.Play) &&
                 IsFirstMutableAsciiInHand())
        {
            SyncHandScaling(Card.Owner);
        }

        return Task.CompletedTask;
    }

    private bool IsFirstMutableAsciiInHand()
    {
        IReadOnlyList<CardModel>? handCards = Card.Owner?.PlayerCombatState?.Hand?.Cards;
        if (handCards == null)
            return false;

        for (int i = 0; i < handCards.Count; i++)
        {
            if (handCards[i].Affliction is ThingsAsciiEncoded encoded && encoded.IsMutable)
                return ReferenceEquals(encoded, this);
        }

        return false;
    }

    public override Task AfterCardPlayed(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        if (!HasCard || !ReferenceEquals(cardPlay.Card, Card))
            return Task.CompletedTask;

        CardModel playedCard = Card;
        Player? owner = playedCard.Owner;
        bool wasHeadDouble = _lockedMode == AsciiScaleMode.HeadDouble;

        if (cardPlay.PlayIndex >= cardPlay.PlayCount - 1)
        {
            _lockedMode = AsciiScaleMode.None;
            _hasPlaySnapshot = false;

            if (!CombatManager.Instance.IsOverOrEnding)
            {
                NAsciiCardOverlay.PlayCompileClearVfx(playedCard, isHeadDouble: wasHeadDouble);
            }

            if (ReferenceEquals(playedCard.Affliction, this))
            {
                CardCmd.ClearAffliction(playedCard);
            }

            SyncHandScaling(owner);
        }

        return Task.CompletedTask;
    }
}
