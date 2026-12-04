using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using MegaCrit.Sts2.Core.Combat;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Commands.Builders;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.Entities.Creatures;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.Hooks;
using MegaCrit.Sts2.Core.HoverTips;
using MegaCrit.Sts2.Core.Localization;
using MegaCrit.Sts2.Core.Localization.DynamicVars;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.ValueProps;
using STS2_Things.Platform;
using STS2_Things.Powers;

namespace STS2_Things.Afflictions;

/// <summary>
/// Pure single-effect mode retained by a <see cref="ThingsBlankSpace"/> (【留白】) afflicted card
/// after all secondary text and keywords are washed clean into Xuan rice-paper blank space.
/// </summary>
public enum BlankSpaceMode
{
    PureAttack = 0,
    PureDefense = 1,
}

/// <summary>
/// Native card affliction applied by 想象之兽 (Beast of Imagination)'s Song-Yuan Splash-Ink Form
/// (【宋元泼墨形态】): 【留白】 (Blank Space).
/// Auto-resolves its card overlay to <c>res://scenes/cards/overlays/afflictions/things_blank_space.tscn</c>.
///
/// Gameplay semantics:
/// - Eligible on non-X, non-dupe Attack/Skill cards with a primary Damage or Block value, excluding
///   already plain-only Strikes, Defends, and vanilla single-stat cards.
/// - Washes away all secondary effects, AoE/multi-hit clauses, and debuffs/buffs, leaving only
///   pure single-target Damage (for Attacks) or pure Block (for Skills), live-scaled by Strength,
///   Dexterity, Weak, Frail, Vulnerable, Vigor, Enchantments, and relics.
/// - Suppresses <see cref="CardKeyword.Exhaust"/> while active (both in keyword hover tips and play
///   result pile resolution) so washed cards cycle back into Discard cleanly.
/// - Persists across turns and pile transitions (Draw/Discard) until played ONCE, upon which the
///   rice-paper mist evaporates upward and restores the original card intact.
/// </summary>
public sealed class ThingsBlankSpace : AfflictionModel
{
    private static readonly HashSet<string> PlainOnlyCardEntries = new(StringComparer.Ordinal)
    {
        "BLUDGEON",
        "BURY",
        "BYRD_SWOOP",
        "DEVASTATE",
        "DINGY_DAGGER",
        "GIANT_ROCK",
        "SLICE",
        "ULTIMATE_STRIKE",
        "CLOAK_OF_STARS",
        "DEFLECT",
        "LEAP",
        "ULTIMATE_DEFEND",
    };

    private BlankSpaceMode _mode = BlankSpaceMode.PureAttack;
    private string _primaryVarName = string.Empty;
    private int _baseAmount;
    private bool _initialized;

    public override bool HasExtraCardText => false;

    public override bool CanAfflictUnplayableCards => false;

    public bool IsInitialized => _initialized;

    public BlankSpaceMode Mode => _mode;

    public string PrimaryVarName => _primaryVarName;

    public int BaseAmount => _baseAmount;

    public TargetType TargetType => _mode == BlankSpaceMode.PureAttack
        ? TargetType.AnyEnemy
        : TargetType.Self;

    protected override IEnumerable<IHoverTip> ExtraHoverTips =>
        _initialized && _mode == BlankSpaceMode.PureDefense
            ? [HoverTipFactory.FromKeyword(CardKeyword.Exhaust), HoverTipFactory.Static(StaticHoverTip.Block)]
            : [HoverTipFactory.FromKeyword(CardKeyword.Exhaust)];

    public override bool CanAfflictCardType(CardType type) =>
        type is CardType.Attack or CardType.Skill;

    public override bool CanAfflict(CardModel card)
    {
        if (ThingsFlowingScribblesPower.HasAnyStyleAffliction(card))
            return false;
        if (!base.CanAfflict(card))
            return false;

        if (card.EnergyCost.CostsX || card.EnergyCost.Canonical < 0 || card.HasStarCostX || card.IsDupe)
            return false;

        if (!TryResolveBlankSpaceSpec(card, out BlankSpaceMode mode, out _, out _))
            return false;

        // Always skip starter plain Attacks/Defends (keeps Bash, Survivor, etc.)
        if (card.Rarity == CardRarity.Basic &&
            (card.Tags.Contains(CardTag.Strike) || card.Tags.Contains(CardTag.Defend)))
        {
            return false;
        }

        // Skip vanilla plain-only single-stat cards with no keywords or alternate targeting
        if (card.DynamicVars.Count == 1 &&
            card.Keywords.Count == 0 &&
            ((mode == BlankSpaceMode.PureAttack && card.TargetType == TargetType.AnyEnemy) ||
             (mode == BlankSpaceMode.PureDefense && card.TargetType == TargetType.Self)) &&
            PlainOnlyCardEntries.Contains(card.Id.Entry))
        {
            return false;
        }

        return true;
    }

    /// <summary>
    /// Resolves whether <paramref name="card"/> carries an eligible primary Damage or Block dynamic
    /// variable that can be isolated into pure Blank Space execution.
    /// </summary>
    public static bool TryResolveBlankSpaceSpec(
        CardModel card,
        out BlankSpaceMode mode,
        out string primaryVarName,
        out int baseAmount)
    {
        mode = BlankSpaceMode.PureAttack;
        primaryVarName = string.Empty;
        baseAmount = 0;

        if (card.Type == CardType.Attack)
        {
            if (card.DynamicVars.TryGetValue(DamageVar.defaultName, out DynamicVar? defaultDmg) &&
                defaultDmg is DamageVar { BaseValue: > 0m })
            {
                mode = BlankSpaceMode.PureAttack;
                primaryVarName = defaultDmg.Name;
                baseAmount = (int)defaultDmg.BaseValue;
                return true;
            }

            foreach (DynamicVar dv in card.DynamicVars.Values)
            {
                if (dv is DamageVar { BaseValue: > 0m })
                {
                    mode = BlankSpaceMode.PureAttack;
                    primaryVarName = dv.Name;
                    baseAmount = (int)dv.BaseValue;
                    return true;
                }
            }

            if (card.DynamicVars.TryGetValue(OstyDamageVar.defaultName, out DynamicVar? defaultOsty) &&
                defaultOsty is OstyDamageVar { BaseValue: > 0m })
            {
                mode = BlankSpaceMode.PureAttack;
                primaryVarName = defaultOsty.Name;
                baseAmount = (int)defaultOsty.BaseValue;
                return true;
            }

            foreach (DynamicVar dv in card.DynamicVars.Values)
            {
                if (dv is OstyDamageVar { BaseValue: > 0m })
                {
                    mode = BlankSpaceMode.PureAttack;
                    primaryVarName = dv.Name;
                    baseAmount = (int)dv.BaseValue;
                    return true;
                }
            }

            if (card.DynamicVars.TryGetValue(CalculatedDamageVar.defaultName, out DynamicVar? defaultCalcDmg) &&
                defaultCalcDmg is CalculatedDamageVar)
            {
                mode = BlankSpaceMode.PureAttack;
                primaryVarName = defaultCalcDmg.Name;
                baseAmount = (int)Math.Max(0m, defaultCalcDmg.BaseValue);
                return true;
            }

            foreach (DynamicVar dv in card.DynamicVars.Values)
            {
                if (dv is CalculatedDamageVar)
                {
                    mode = BlankSpaceMode.PureAttack;
                    primaryVarName = dv.Name;
                    baseAmount = (int)Math.Max(0m, dv.BaseValue);
                    return true;
                }
            }

            return false;
        }

        if (card.Type == CardType.Skill)
        {
            if (card.DynamicVars.TryGetValue(BlockVar.defaultName, out DynamicVar? defaultBlk) &&
                defaultBlk is BlockVar { BaseValue: > 0m })
            {
                mode = BlankSpaceMode.PureDefense;
                primaryVarName = defaultBlk.Name;
                baseAmount = (int)defaultBlk.BaseValue;
                return true;
            }

            foreach (DynamicVar dv in card.DynamicVars.Values)
            {
                if (dv is BlockVar { BaseValue: > 0m })
                {
                    mode = BlankSpaceMode.PureDefense;
                    primaryVarName = dv.Name;
                    baseAmount = (int)dv.BaseValue;
                    return true;
                }
            }

            if (card.DynamicVars.TryGetValue(CalculatedBlockVar.defaultName, out DynamicVar? defaultCalcBlk) &&
                defaultCalcBlk is CalculatedBlockVar)
            {
                mode = BlankSpaceMode.PureDefense;
                primaryVarName = defaultCalcBlk.Name;
                baseAmount = (int)Math.Max(0m, defaultCalcBlk.BaseValue);
                return true;
            }

            foreach (DynamicVar dv in card.DynamicVars.Values)
            {
                if (dv is CalculatedBlockVar)
                {
                    mode = BlankSpaceMode.PureDefense;
                    primaryVarName = dv.Name;
                    baseAmount = (int)Math.Max(0m, dv.BaseValue);
                    return true;
                }
            }

            return false;
        }

        return false;
    }

    protected override void DeepCloneFields()
    {
        base.DeepCloneFields();
        // Primitive fields (_mode, _baseAmount, _initialized) and immutable string (_primaryVarName)
        // are copied cleanly by MemberwiseClone.
    }

    protected override void AfterCloned()
    {
        base.AfterCloned();
        if (!_initialized)
        {
            _mode = BlankSpaceMode.PureAttack;
            _primaryVarName = string.Empty;
            _baseAmount = 0;
        }
    }

    public void InitializeBlankSpace(CardModel card)
    {
        AssertMutable();
        if (_initialized)
            return;

        if (TryResolveBlankSpaceSpec(card, out BlankSpaceMode mode, out string primaryVarName, out int baseAmount))
        {
            _mode = mode;
            _primaryVarName = primaryVarName;
            _baseAmount = baseAmount;
        }
        else
        {
            _mode = card.Type == CardType.Skill ? BlankSpaceMode.PureDefense : BlankSpaceMode.PureAttack;
            _primaryVarName = _mode == BlankSpaceMode.PureAttack ? DamageVar.defaultName : BlockVar.defaultName;
            _baseAmount = 0;
        }

        _initialized = true;
        Sts2VersionSeam.InvokeCardKeywordsChanged(card);
    }

    public override void BeforeRemoved()
    {
        CardModel? prevCard = HasCard ? Card : null;
        base.BeforeRemoved();
        _initialized = false;
        _primaryVarName = string.Empty;
        _baseAmount = 0;
        if (prevCard != null)
        {
            Sts2VersionSeam.InvokeCardKeywordsChanged(prevCard);
        }
    }

    internal void RestoreForDetachedPreview(CardModel card)
    {
        if (!IsMutable || !card.IsMutable || card.Pile != null)
            return;

        _initialized = false;
        Sts2VersionSeam.InvokeCardKeywordsChanged(card);
    }

    public override bool TryModifyKeywordsInCombat(CardModel card, ISet<CardKeyword> keywords)
    {
        if (_initialized && HasCard && card == Card)
        {
            return keywords.Remove(CardKeyword.Exhaust);
        }

        return false;
    }

    public override CardLocation ModifyCardPlayResultLocation(
        CardModel card,
        bool isAutoPlay,
        ResourceInfo resources,
        CardLocation cardLocation)
    {
        if (_initialized && HasCard && card == Card && cardLocation.pileType == PileType.Exhaust)
        {
            return new CardLocation(cardLocation.player, PileType.Discard, CardPilePosition.Bottom);
        }

        return cardLocation;
    }

    /// <summary>
    /// Computes the live scaled Damage or Block amount for <paramref name="card"/>, respecting
    /// Strength, Dexterity, Weak, Frail, Vulnerable, Vigor, Enchantments, relics, and enemy aiming.
    /// </summary>
    public int ComputeLiveAmount(CardModel card, Creature? target, out int baseDisplayAmount)
    {
        Creature? effectiveTarget = _mode == BlankSpaceMode.PureAttack ? target : null;
        bool runGlobalHooks = card.Owner != null &&
                              card.CombatState != null &&
                              card.Pile?.Type is PileType.Hand or PileType.Play;

        if (!string.IsNullOrEmpty(_primaryVarName) &&
            card.DynamicVars.TryGetValue(_primaryVarName, out DynamicVar? dv) &&
            !(dv is CalculatedVar && card.Owner == null))
        {
            dv.UpdateCardPreview(card, CardPreviewMode.Normal, effectiveTarget, runGlobalHooks);
            baseDisplayAmount = (int)Math.Max(
                0m,
                dv is CalculatedDamageVar or CalculatedBlockVar ? dv.BaseValue : dv.EnchantedValue);
            return (int)Math.Max(0m, dv.PreviewValue);
        }

        baseDisplayAmount = Math.Max(0, _baseAmount);
        if (!runGlobalHooks || card.CombatState is not { } combatState || card.Owner is not { } owner)
            return baseDisplayAmount;

        if (_mode == BlankSpaceMode.PureAttack)
        {
            decimal modified = Hook.ModifyDamage(
                owner.RunState,
                combatState,
                effectiveTarget,
                owner.Creature,
                baseDisplayAmount,
                ValueProp.Move,
                card,
                null,
                ModifyDamageHookType.All,
                CardPreviewMode.Normal,
                out _);
            return (int)Math.Max(0m, modified);
        }

        decimal blockModified = Hook.ModifyBlock(
            combatState,
            owner.Creature,
            baseDisplayAmount,
            ValueProp.Move,
            card,
            null,
            out _);
        return (int)Math.Max(0m, blockModified);
    }

    /// <summary>
    /// Formats the stripped single-clause Blank Space description for standard STS2 queries
    /// (logs, inspect views, headless probes) and dark sumi-ink Xuan rice-paper overlays.
    /// </summary>
    public string GetFormattedBlankSpaceDescription(
        CardModel card,
        bool darkInkStyle = false,
        Creature? target = null)
    {
        int live = ComputeLiveAmount(card, target, out int baseDisplay);
        string entryKey = _mode == BlankSpaceMode.PureAttack
            ? "THINGS_BLANK_SPACE.effect.attack"
            : "THINGS_BLANK_SPACE.effect.defense";
        string tokenName = _mode == BlankSpaceMode.PureAttack ? "Damage" : "Block";
        string formattedNum = FormatNumber(live, baseDisplay, darkInkStyle);
        return FormatEffectLoc(entryKey, tokenName, formattedNum);
    }

    /// <summary>
    /// Executes ONLY the card's pure primary Damage or pure primary Block in place of its original
    /// <c>OnPlay</c>, stripping all secondary effects, debuffs, draws, multi-hits, and AoE clauses.
    /// </summary>
    public async Task ExecuteBlankSpaceEffectAsync(
        CardModel card,
        PlayerChoiceContext choiceContext,
        CardPlay cardPlay)
    {
        ICombatState? combatState = card.CombatState;
        if (combatState == null || card.Owner?.Creature is not { } owner || owner.IsDead)
            return;

        card.DynamicVars.TryGetValue(_primaryVarName, out DynamicVar? dv);

        if (_mode == BlankSpaceMode.PureAttack)
        {
            Creature? target = ResolveTargetEnemy(card, combatState, cardPlay);
            if (target == null)
                return;

            AttackCommand attack;
            if (dv is CalculatedDamageVar calcDmg)
            {
                attack = calcDmg.IsFromOsty && card.Owner.Osty is { IsAlive: true } osty
                    ? DamageCmd.Attack(calcDmg).FromOsty(osty, card, cardPlay)
                    : DamageCmd.Attack(calcDmg).FromCard(card, cardPlay);
                if (calcDmg.Props.HasFlag(ValueProp.Unpowered))
                    attack.Unpowered();
            }
            else if (dv is OstyDamageVar ostyDmg)
            {
                attack = card.Owner.Osty is { IsAlive: true } osty
                    ? DamageCmd.Attack(ostyDmg.BaseValue).FromOsty(osty, card, cardPlay)
                    : DamageCmd.Attack(ostyDmg.BaseValue).FromCard(card, cardPlay);
                if (ostyDmg.Props.HasFlag(ValueProp.Unpowered))
                    attack.Unpowered();
            }
            else if (dv is DamageVar dmgVar)
            {
                attack = DamageCmd.Attack(dmgVar.BaseValue).FromCard(card, cardPlay);
                if (dmgVar.Props.HasFlag(ValueProp.Unpowered))
                    attack.Unpowered();
            }
            else
            {
                attack = DamageCmd.Attack(_baseAmount).FromCard(card, cardPlay);
            }

            await attack
                .Targeting(target)
                .WithHitFx("vfx/vfx_attack_slash")
                .Execute(choiceContext);
            return;
        }

        if (dv is BlockVar blockVar)
        {
            await CreatureCmd.GainBlock(owner, blockVar, cardPlay);
        }
        else if (dv is CalculatedBlockVar calcBlk)
        {
            await CreatureCmd.GainBlock(owner, calcBlk.Calculate(null), calcBlk.Props, cardPlay);
        }
        else
        {
            await CreatureCmd.GainBlock(owner, _baseAmount, ValueProp.Move, cardPlay);
        }
    }

    private static Creature? ResolveTargetEnemy(CardModel card, ICombatState combatState, CardPlay cardPlay)
    {
        if (cardPlay.Target is { IsAlive: true } explicitTarget)
            return explicitTarget;

        foreach (Creature enemy in combatState.HittableEnemies)
        {
            if (enemy.IsAlive)
                return enemy;
        }

        return null;
    }

    private static string FormatNumber(int currentValue, int baseValue, bool darkInkStyle)
    {
        if (darkInkStyle)
        {
            if (currentValue > baseValue)
                return $"[b][color=#1F6E3A]{currentValue}[/color][/b]";
            if (currentValue < baseValue)
                return $"[b][color=#B82B20]{currentValue}[/color][/b]";
            return $"[b]{currentValue}[/b]";
        }

        if (currentValue > baseValue)
            return $"[green]{currentValue}[/green]";
        if (currentValue < baseValue)
            return $"[red]{currentValue}[/red]";
        return currentValue.ToString();
    }

    private static string FormatEffectLoc(string entryKey, string tokenName, string value)
    {
        string raw = LocString.Exists("afflictions", entryKey)
            ? new LocString("afflictions", entryKey).GetRawText()
            : string.Empty;
        if (string.IsNullOrEmpty(raw))
        {
            raw = entryKey == "THINGS_BLANK_SPACE.effect.defense"
                ? "获得{Block}点格挡。"
                : "造成{Damage}点伤害。";
        }

        return raw.Replace($"{{{tokenName}}}", value, StringComparison.Ordinal);
    }
}
