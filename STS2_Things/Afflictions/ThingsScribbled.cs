using System;
using System.Collections.Generic;
using System.Linq;
using HarmonyLib;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.Entities.Creatures;
using MegaCrit.Sts2.Core.HoverTips;
using MegaCrit.Sts2.Core.Localization.DynamicVars;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Models.Powers;
using MegaCrit.Sts2.Core.Random;
using MegaCrit.Sts2.Core.ValueProps;
using STS2_Things.Hooks;
using STS2_Things.Powers;

namespace STS2_Things.Afflictions;

/// <summary>
/// Native card affliction applied by 想象之兽 (Beast of Imagination)'s 【流笔星潮】: 【涂鸦】 (Scribbled).
/// Auto-resolves its card overlay to <c>res://scenes/cards/overlays/afflictions/things_scribbled.tscn</c>.
///
/// Gameplay semantics:
/// - Randomizes the card's energy cost in 1..3 for this turn (skipping X-cost and unplayable/negative-cost cards).
/// - Deterministically slashes every eligible positive numeric value on the card down to ~60%–70% of its
///   final post-modifier value (after Strength / Dexterity / Vulnerable / Weak / Frail / relic hooks),
///   strictly capped at <c>original - 1</c> for every value &gt; 1 (values of 1 remain 1 and are not slashed).
/// - Renders each slashed original digit with a painted diagonal brushstroke slash and the new scribbled
///   number beside it directly in the card's description.
/// - Washes off cleanly (restoring all modified values) when played or when leaving Hand; if left unplayed
///   in Hand at Turn End, feeds the Beast Block &amp; Strength.
/// </summary>
public sealed class ThingsScribbled : AfflictionModel
{
    public const int MinScrambledCost = 1;
    public const int MaxScrambledCostInclusive = 3;

    // 11 deterministic steps spanning [0.60, 0.70] inclusive.
    private const decimal RatioMin = 0.60m;
    private const int RatioStepCount = 11;
    private const decimal RatioStep = 0.01m;

    internal enum ScribbleVarKind
    {
        Ignored,
        DamageHook,
        BlockHook,
        PowerHook,
        DirectValue,
    }

    internal readonly record struct DirectScribbleEntry(decimal Delta, int OriginalBase, int ScribbledBase);

    internal readonly record struct PreviewPair(int OriginalValue, int ScribbledValue);

    private static readonly AccessTools.FieldRef<CardEnergyCost, List<LocalCostModifier>?> GetLocalModifiersRef =
        AccessTools.FieldRefAccess<CardEnergyCost, List<LocalCostModifier>?>("_localModifiers");

    private Dictionary<string, decimal> _ratios = new(StringComparer.Ordinal);
    private Dictionary<string, ScribbleVarKind> _kinds = new(StringComparer.Ordinal);
    private Dictionary<string, DirectScribbleEntry> _directEntries = new(StringComparer.Ordinal);
    private Dictionary<string, PreviewPair> _previewPairs = new(StringComparer.Ordinal);
    private List<LocalCostModifier>? _preScribbleModifiers;
    private LocalCostModifier? _scrambledCostModifier;
    private int _scrambledCostAmount;
    private LocalCostModifierExpiration _scrambledCostExpiration;
    private bool _hasScrambledCost;
    private bool _initialized;
    private bool _suppressHooks;

    public override bool HasExtraCardText => true;

    public override bool CanAfflictUnplayableCards => false;

    internal bool IsInitialized => _initialized;

    internal bool SuppressHooks
    {
        get => _suppressHooks;
        set => _suppressHooks = value;
    }

    protected override IEnumerable<IHoverTip> ExtraHoverTips =>
    [
        HoverTipFactory.Static(StaticHoverTip.Block),
        HoverTipFactory.FromPower<StrengthPower>(),
    ];

    public override bool CanAfflictCardType(CardType type) => true;

    public override bool CanAfflict(CardModel card)
    {
        if (ThingsFlowingScribblesPower.HasAnyStyleAffliction(card))
            return false;

        return base.CanAfflict(card);
    }

    protected override void DeepCloneFields()
    {
        base.DeepCloneFields();
        _ratios = new Dictionary<string, decimal>(_ratios, StringComparer.Ordinal);
        _kinds = new Dictionary<string, ScribbleVarKind>(_kinds, StringComparer.Ordinal);
        _directEntries = new Dictionary<string, DirectScribbleEntry>(_directEntries, StringComparer.Ordinal);
        _previewPairs = new Dictionary<string, PreviewPair>(_previewPairs, StringComparer.Ordinal);
        _preScribbleModifiers = null;
        if (_scrambledCostModifier != null)
        {
            // Snapshot current amount (in case UpgradeBy lowered it before cloning) and drop the source-card ref,
            // since CardEnergyCost.Clone constructs fresh LocalCostModifier instances on the cloned card.
            _scrambledCostAmount = _scrambledCostModifier.Amount;
            _scrambledCostExpiration = _scrambledCostModifier.Expiration;
            _hasScrambledCost = true;
            _scrambledCostModifier = null;
        }
        _suppressHooks = false;
    }

    protected override void AfterCloned()
    {
        base.AfterCloned();
        // Canonical -> mutable (ToMutable) always starts uninitialized; mutable -> mutable
        // (ClonePreservingMutability during CardModel.DeepCloneFields) preserves deep-cloned scribble state.
        if (!_initialized)
        {
            _ratios.Clear();
            _kinds.Clear();
            _directEntries.Clear();
            _previewPairs.Clear();
            _preScribbleModifiers = null;
            _scrambledCostModifier = null;
            _scrambledCostAmount = 0;
            _scrambledCostExpiration = default;
            _hasScrambledCost = false;
        }
        _suppressHooks = false;
    }

    public override void AfterApplied()
    {
        base.AfterApplied();
        if (HasCard)
        {
            List<LocalCostModifier>? modifiers = GetLocalModifiersRef(Card.EnergyCost);
            _preScribbleModifiers = modifiers is { Count: > 0 } ? [.. modifiers] : [];
        }
    }

    /// <summary>
    /// Applies and tracks a scrambled energy cost modifier on <paramref name="card"/> so removing
    /// <see cref="ThingsScribbled"/> restores the card's true cost on the same turn.
    /// </summary>
    internal void ApplyScrambledCost(CardModel card, int rolledCost)
    {
        AssertMutable();
        if (card.EnergyCost.CostsX || card.EnergyCost.Canonical < 0)
            return;

        List<LocalCostModifier>? modifiers = GetLocalModifiersRef(card.EnergyCost);
        int countBefore = modifiers?.Count ?? 0;
        card.EnergyCost.SetThisTurnOrUntilPlayed(rolledCost);
        if (modifiers != null && modifiers.Count > countBefore)
        {
            LocalCostModifier added = modifiers[^1];
            _scrambledCostModifier = added;
            _scrambledCostAmount = added.Amount;
            _scrambledCostExpiration = added.Expiration;
            _hasScrambledCost = true;
        }

        _preScribbleModifiers = null;
        card.InvokeEnergyCostChanged();
    }

    /// <summary>
    /// Computes the scribbled replacement number for <paramref name="originalValue"/> using
    /// a locked ratio in [0.60, 0.70]. Values &lt;= 1 remain untouched; values &gt;= 2 are
    /// guaranteed to stay in [1, originalValue - 1] (never exceeding original, at least -1).
    /// </summary>
    public static int ComputeScribbledValue(int originalValue, decimal ratio)
    {
        if (originalValue <= 1)
            return originalValue;

        int scaled = (int)Math.Round(originalValue * ratio, MidpointRounding.AwayFromZero);
        return Math.Clamp(scaled, 1, originalValue - 1);
    }

    /// <summary>
    /// Returns true when <paramref name="card"/> currently has at least one eligible positive
    /// dynamic numeric value &gt; 1 (taking active Strength/Dexterity/Vulnerable/etc. previews
    /// into account when in combat). Used to prioritize scribbling impactful cards first.
    /// </summary>
    public static bool HasReducibleNumbers(CardModel card)
    {
        if (card.DynamicVars.Count == 0)
            return false;

        card.DynamicVars.ClearPreview();
        card.UpdateDynamicVarPreview(CardPreviewMode.Normal, null, card.DynamicVars);

        foreach (DynamicVar dv in card.DynamicVars.Values)
        {
            ScribbleVarKind kind = ClassifyVar(card, dv);
            if (kind == ScribbleVarKind.Ignored)
                continue;

            int effective = kind == ScribbleVarKind.DirectValue
                ? (int)dv.BaseValue
                : (int)Math.Max(0m, dv.PreviewValue);

            if (effective > 1)
                return true;
        }

        return false;
    }

    /// <summary>
    /// Deterministically rolls per-variable 60%–70% scribble ratios for <paramref name="card"/>
    /// and applies direct base-value reductions for non-hook positive variables (draw count,
    /// repeat count, heal, forge, summon, etc.). Safe for multiplayer determinism.
    /// </summary>
    public void InitializeScribbledNumbers(CardModel card, Rng rng)
    {
        AssertMutable();
        if (_initialized)
            return;

        _initialized = true;
        CapturePendingScrambledCostModifier(card);
        _ratios.Clear();
        _kinds.Clear();
        _directEntries.Clear();
        _previewPairs.Clear();

        List<DynamicVar> orderedVars = card.DynamicVars.Values
            .OrderBy(static v => v.Name, StringComparer.Ordinal)
            .ToList();

        foreach (DynamicVar dv in orderedVars)
        {
            ScribbleVarKind kind = ClassifyVar(card, dv);
            if (kind == ScribbleVarKind.Ignored)
                continue;

            decimal ratio = RatioMin + rng.NextInt(0, RatioStepCount) * RatioStep;
            _ratios[dv.Name] = ratio;
            _kinds[dv.Name] = kind;

            if (kind == ScribbleVarKind.DirectValue)
            {
                int origBase = (int)dv.BaseValue;
                if (origBase > 1)
                {
                    int scribbled = ComputeScribbledValue(origBase, ratio);
                    decimal delta = scribbled - origBase;
                    dv.BaseValue += delta;
                    _directEntries[dv.Name] = new DirectScribbleEntry(delta, origBase, scribbled);
                    _previewPairs[dv.Name] = new PreviewPair(origBase, scribbled);
                }
            }
        }

        // Immediately seed preview pairs so text queries & headless probes see accurate values before next UI refresh.
        RefreshPreviewPairs(card, CardPreviewMode.Normal, null);
    }

    public override void BeforeRemoved()
    {
        if (HasCard)
        {
            CardModel card = Card;
            if (_directEntries.Count > 0)
            {
                foreach ((string varName, DirectScribbleEntry entry) in _directEntries)
                {
                    if (card.DynamicVars.TryGetValue(varName, out DynamicVar? dv))
                    {
                        dv.BaseValue -= entry.Delta;
                    }
                }
            }

            RestoreScrambledCost(card);
        }

        _directEntries.Clear();
        _previewPairs.Clear();
        _ratios.Clear();
        _kinds.Clear();
        _preScribbleModifiers = null;
        _scrambledCostModifier = null;
        _scrambledCostAmount = 0;
        _scrambledCostExpiration = default;
        _hasScrambledCost = false;
        _initialized = false;
        _suppressHooks = false;
    }

    private void CapturePendingScrambledCostModifier(CardModel card)
    {
        if (_hasScrambledCost)
        {
            _preScribbleModifiers = null;
            return;
        }

        List<LocalCostModifier>? modifiers = GetLocalModifiersRef(card.EnergyCost);
        if (modifiers is { Count: > 0 } && _preScribbleModifiers != null)
        {
            for (int i = modifiers.Count - 1; i >= 0; i--)
            {
                LocalCostModifier candidate = modifiers[i];
                bool existedBefore = false;
                for (int j = 0; j < _preScribbleModifiers.Count; j++)
                {
                    if (ReferenceEquals(_preScribbleModifiers[j], candidate))
                    {
                        existedBefore = true;
                        break;
                    }
                }

                if (!existedBefore &&
                    candidate.Type == LocalCostType.Absolute &&
                    !candidate.IsReduceOnly &&
                    candidate.Expiration.HasFlag(LocalCostModifierExpiration.EndOfTurn) &&
                    candidate.Amount is >= MinScrambledCost and <= MaxScrambledCostInclusive)
                {
                    _scrambledCostModifier = candidate;
                    _scrambledCostAmount = candidate.Amount;
                    _scrambledCostExpiration = candidate.Expiration;
                    _hasScrambledCost = true;
                    break;
                }
            }
        }

        _preScribbleModifiers = null;
    }

    /// <summary>
    /// Restores original un-scribbled <see cref="ScribbleVarKind.DirectValue"/> base values and removes
    /// the scrambled energy cost modifier on a detached preview clone (such as Upgrade Preview in
    /// <c>NInspectCardScreen</c>, <c>NUpgradePreview</c>, or <c>NGridCardHolder</c>).
    /// Idempotent and strictly restricted to detached clones (<c>card.Pile == null</c>) so live
    /// combat cards are never mutated.
    /// </summary>
    internal void RestoreUnscribbledStateForPreview(CardModel card)
    {
        if (!IsMutable || !card.IsMutable || card.Pile != null)
            return;

        if (_directEntries.Count > 0)
        {
            foreach ((string varName, DirectScribbleEntry entry) in _directEntries)
            {
                if (card.DynamicVars.TryGetValue(varName, out DynamicVar? dv))
                {
                    dv.BaseValue -= entry.Delta;
                }
            }
            _directEntries.Clear();
        }

        if (_hasScrambledCost || _scrambledCostModifier != null)
        {
            RestoreScrambledCost(card, allowUpgradeLoweredAmount: card.EnergyCost.WasJustUpgraded);
            _scrambledCostModifier = null;
            _scrambledCostAmount = 0;
            _scrambledCostExpiration = default;
            _hasScrambledCost = false;
        }

        _previewPairs.Clear();
    }

    /// <summary>
    /// Disables scribble preview state on a detached preview clone after downgrading (e.g. un-ticking
    /// "Show Upgrade" on an already-upgraded card in <c>NInspectCardScreen</c>), so reset canonical vars
    /// are not paired with stale scribble ratios.
    /// </summary>
    internal void DisableForDetachedPreview(CardModel card)
    {
        if (!IsMutable || !card.IsMutable || card.Pile != null)
            return;

        RestoreUnscribbledStateForPreview(card);
        _ratios.Clear();
        _kinds.Clear();
        _initialized = false;
        _suppressHooks = false;
    }

    private void RestoreScrambledCost(CardModel card, bool allowUpgradeLoweredAmount = false)
    {
        if (!_hasScrambledCost && _scrambledCostModifier == null)
            return;

        List<LocalCostModifier>? modifiers = GetLocalModifiersRef(card.EnergyCost);
        if (modifiers is not { Count: > 0 })
            return;

        bool removed = false;
        if (_scrambledCostModifier != null)
        {
            removed = modifiers.Remove(_scrambledCostModifier);
        }
        else if (_hasScrambledCost)
        {
            for (int i = modifiers.Count - 1; i >= 0; i--)
            {
                LocalCostModifier candidate = modifiers[i];
                if (candidate.Type == LocalCostType.Absolute &&
                    !candidate.IsReduceOnly &&
                    candidate.Amount == _scrambledCostAmount &&
                    candidate.Expiration == _scrambledCostExpiration)
                {
                    modifiers.RemoveAt(i);
                    removed = true;
                    break;
                }
            }

            if (!removed && allowUpgradeLoweredAmount)
            {
                for (int i = modifiers.Count - 1; i >= 0; i--)
                {
                    LocalCostModifier candidate = modifiers[i];
                    if (candidate.Type == LocalCostType.Absolute &&
                        !candidate.IsReduceOnly &&
                        candidate.Amount <= _scrambledCostAmount &&
                        candidate.Expiration == _scrambledCostExpiration)
                    {
                        modifiers.RemoveAt(i);
                        removed = true;
                        break;
                    }
                }
            }
        }

        if (removed)
        {
            card.InvokeEnergyCostChanged();
        }
    }

    internal static ScribbleVarKind ClassifyVar(CardModel card, DynamicVar dv)
    {
        // Exclude negative costs and non-numeric metadata variables.
        if (dv is HpLossVar or BoolVar or StringVar or IfUpgradedVar)
            return ScribbleVarKind.Ignored;

        if (dv is DamageVar or OstyDamageVar or CalculatedDamageVar)
            return ScribbleVarKind.DamageHook;

        if (dv is BlockVar or CalculatedBlockVar)
            return ScribbleVarKind.BlockHook;

        if (IsPowerVar(dv))
            return ScribbleVarKind.PowerHook;

        // Avoid double-discounting sub-components of CalculatedDamageVar / CalculatedBlockVar.
        if (dv is CalculationBaseVar or CalculationExtraVar or ExtraDamageVar)
        {
            bool hasCalculatedMaster = card.DynamicVars.Values.Any(static v => v is CalculatedVar);
            if (hasCalculatedMaster)
                return ScribbleVarKind.Ignored;
        }

        // Avoid silently nerfing icon-only Energy/Star gains (<5 renders sprite icons rather than digits).
        if (dv is EnergyVar or StarsVar)
        {
            if ((int)dv.BaseValue < 5)
                return ScribbleVarKind.Ignored;
            return ScribbleVarKind.DirectValue;
        }

        // Skip generic non-damage/non-block CalculatedVar helpers whose values depend on live state without hooks.
        if (dv is CalculatedVar)
            return ScribbleVarKind.Ignored;

        // Only positive direct values (Cards, Repeat, Heal, Forge, Summon, Gold, MaxHp, IntVar, etc.) are eligible.
        if (dv.BaseValue <= 0m)
            return ScribbleVarKind.Ignored;

        return ScribbleVarKind.DirectValue;
    }

    private static bool IsPowerVar(DynamicVar dv)
    {
        Type t = dv.GetType();
        return t.IsGenericType && t.GetGenericTypeDefinition() == typeof(PowerVar<>);
    }

    private static Type? GetPowerVarPowerType(DynamicVar dv)
    {
        Type t = dv.GetType();
        if (t.IsGenericType && t.GetGenericTypeDefinition() == typeof(PowerVar<>))
            return t.GetGenericArguments()[0];
        return null;
    }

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

    internal bool TryGetDamageRatio(
        CardModel card,
        decimal inputDamage,
        ValueProp props,
        Creature? target,
        out decimal ratio)
    {
        if (!_initialized || _ratios.Count == 0)
        {
            ratio = 1m;
            return false;
        }

        // Mirror ClassifyVar's exclusion of HpLossVar: never slash self-HP-loss on the card's owner
        // (e.g., Hemokinesis / Breakthrough calling CreatureCmd.Damage on Owner.Creature with
        // ValueProp.Unblockable | ValueProp.Unpowered | ValueProp.Move).
        if (target != null &&
            card.Owner?.Creature is { } ownerCreature &&
            ReferenceEquals(target, ownerCreature) &&
            (props.HasFlag(ValueProp.Unblockable) || !props.IsPoweredAttack()))
        {
            ratio = 1m;
            return false;
        }

        // Pass 1: exact Props + BaseValue match (disambiguates multi-damage cards).
        foreach ((string name, ScribbleVarKind kind) in _kinds)
        {
            if (kind == ScribbleVarKind.DamageHook &&
                card.DynamicVars.TryGetValue(name, out DynamicVar? dv) &&
                TryGetDamageVarProps(dv, out ValueProp varProps) &&
                varProps == props &&
                dv.BaseValue == inputDamage &&
                _ratios.TryGetValue(name, out ratio))
            {
                return true;
            }
        }

        // Pass 2: exact Props match (covers CalculatedDamageVar and enchanted damage inputs).
        foreach ((string name, ScribbleVarKind kind) in _kinds)
        {
            if (kind == ScribbleVarKind.DamageHook &&
                card.DynamicVars.TryGetValue(name, out DynamicVar? dv) &&
                TryGetDamageVarProps(dv, out ValueProp varProps) &&
                varProps == props &&
                _ratios.TryGetValue(name, out ratio))
            {
                return true;
            }
        }

        // Pass 3: fallback for powered attacks whose runtime props add extra flags (e.g. Unblockable)
        // beyond the DamageVar's canonical Move flag — still rejects Unpowered self-HP-loss.
        if (props.IsPoweredAttack())
        {
            foreach ((string name, ScribbleVarKind kind) in _kinds)
            {
                if (kind == ScribbleVarKind.DamageHook &&
                    card.DynamicVars.TryGetValue(name, out DynamicVar? dv) &&
                    TryGetDamageVarProps(dv, out ValueProp varProps) &&
                    varProps.IsPoweredAttack() &&
                    _ratios.TryGetValue(name, out ratio))
                {
                    return true;
                }
            }
        }

        ratio = 1m;
        return false;
    }

    internal bool TryGetBlockRatio(CardModel card, decimal inputBlock, out decimal ratio)
    {
        if (!_initialized || _ratios.Count == 0)
        {
            ratio = 1m;
            return false;
        }

        foreach ((string name, ScribbleVarKind kind) in _kinds)
        {
            if (kind == ScribbleVarKind.BlockHook &&
                card.DynamicVars.TryGetValue(name, out DynamicVar? dv) &&
                dv.BaseValue == inputBlock &&
                _ratios.TryGetValue(name, out ratio))
            {
                return true;
            }
        }

        foreach ((string name, ScribbleVarKind kind) in _kinds)
        {
            if (kind == ScribbleVarKind.BlockHook && _ratios.TryGetValue(name, out ratio))
                return true;
        }

        ratio = 1m;
        return false;
    }

    internal bool TryGetPowerRatio(CardModel card, PowerModel power, out decimal ratio)
    {
        if (!_initialized || _ratios.Count == 0)
        {
            ratio = 1m;
            return false;
        }

        Type powerType = power.GetType();
        if (_ratios.TryGetValue(powerType.Name, out ratio) &&
            _kinds.TryGetValue(powerType.Name, out ScribbleVarKind exactKind) &&
            exactKind == ScribbleVarKind.PowerHook)
        {
            return true;
        }

        foreach ((string name, ScribbleVarKind kind) in _kinds)
        {
            if (kind == ScribbleVarKind.PowerHook &&
                card.DynamicVars.TryGetValue(name, out DynamicVar? dv) &&
                GetPowerVarPowerType(dv) == powerType &&
                _ratios.TryGetValue(name, out ratio))
            {
                return true;
            }
        }

        ratio = 1m;
        return false;
    }

    internal bool TryGetRatio(string varName, out decimal ratio) =>
        _ratios.TryGetValue(varName, out ratio);

    internal bool TryGetKind(string varName, out ScribbleVarKind kind) =>
        _kinds.TryGetValue(varName, out kind);

    internal bool TryGetDirectEntry(string varName, out DirectScribbleEntry entry) =>
        _directEntries.TryGetValue(varName, out entry);

    internal void SetPreviewPair(string varName, int originalValue, int scribbledValue)
    {
        if (originalValue > 1 && scribbledValue < originalValue)
        {
            _previewPairs[varName] = new PreviewPair(originalValue, scribbledValue);
        }
        else
        {
            _previewPairs.Remove(varName);
        }
    }

    internal void ClearPreviewPairs() => _previewPairs.Clear();

    public bool TryGetDisplayPair(string varName, out int originalValue, out int scribbledValue)
    {
        if (_previewPairs.TryGetValue(varName, out PreviewPair pair) &&
            pair.OriginalValue > 1 &&
            pair.ScribbledValue < pair.OriginalValue)
        {
            originalValue = pair.OriginalValue;
            scribbledValue = pair.ScribbledValue;
            return true;
        }

        originalValue = 0;
        scribbledValue = 0;
        return false;
    }

    public bool HasAnySlashedNumbers => _previewPairs.Count > 0;

    internal IReadOnlyDictionary<string, PreviewPair> PreviewPairs => _previewPairs;

    /// <summary>
    /// Synchronizes all <see cref="DynamicVar.PreviewValue"/> entries and recorded (original, scribbled) pairs
    /// from the clean unscribbled values produced during <see cref="CardModel.UpdateDynamicVarPreview"/>.
    /// When combat hooks are active and <see cref="ScribbledDamageHookPatch"/> is installed, Damage vars are
    /// re-evaluated through the live pre-Cap damage pipeline so displayed and dealt damage match identically
    /// even against damage-capped targets (Intangible, Prism Refraction, Tower Pivot, etc.).
    /// </summary>
    internal void ApplyPreviewPassResults(
        CardModel card,
        CardPreviewMode previewMode,
        Creature? target,
        DynamicVarSet dynamicVarSet)
    {
        _previewPairs.Clear();
        if (!_initialized)
            return;

        bool runGlobalHooks = card.CombatState != null &&
            card.Owner != null &&
            (card.Pile?.Type is PileType.Hand or PileType.Play ||
             card.UpgradePreviewType == CardUpgradePreviewType.Combat);

        foreach (DynamicVar dv in dynamicVarSet.Values)
        {
            if (!_kinds.TryGetValue(dv.Name, out ScribbleVarKind kind))
                continue;

            if (kind == ScribbleVarKind.DirectValue)
            {
                if (_directEntries.TryGetValue(dv.Name, out DirectScribbleEntry entry))
                {
                    int post = (int)Math.Max(0m, dv.PreviewValue);
                    int pre = post - (int)entry.Delta;
                    SetPreviewPair(dv.Name, pre, post);
                }

                continue;
            }

            if (kind == ScribbleVarKind.DamageHook && runGlobalHooks && ScribbledDamageHookPatch.IsInstalled)
            {
                int pre = (int)Math.Max(0m, dv.PreviewValue);
                dv.UpdateCardPreview(card, previewMode, target, runGlobalHooks: true);
                int post = (int)Math.Max(0m, dv.PreviewValue);
                SetPreviewPair(dv.Name, pre, post);
                continue;
            }

            if (_ratios.TryGetValue(dv.Name, out decimal ratio))
            {
                int pre = (int)Math.Max(0m, dv.PreviewValue);
                if (pre > 1)
                {
                    int post = ComputeScribbledValue(pre, ratio);
                    dv.PreviewValue = post;
                    SetPreviewPair(dv.Name, pre, post);
                }
            }
        }
    }

    internal void RefreshPreviewPairs(CardModel card, CardPreviewMode previewMode, Creature? target)
    {
        card.DynamicVars.ClearPreview();
        card.UpdateDynamicVarPreview(previewMode, target, card.DynamicVars);
    }
}
