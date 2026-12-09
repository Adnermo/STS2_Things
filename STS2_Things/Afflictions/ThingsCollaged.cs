using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using HarmonyLib;
using MegaCrit.Sts2.Core.Combat;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.Entities.Creatures;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.Hooks;
using MegaCrit.Sts2.Core.HoverTips;
using MegaCrit.Sts2.Core.Localization;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Models.Powers;
using MegaCrit.Sts2.Core.Random;
using MegaCrit.Sts2.Core.ValueProps;
using STS2_Things.Powers;

namespace STS2_Things.Afflictions;

/// <summary>
/// Pasted collage effect variants for <see cref="ThingsCollaged"/>.
/// Temporarily replaces a card's playable description &amp; execution until the paper scraps
/// peel off upon play or turn end.
/// </summary>
public enum CollageScrapKind
{
    Block6 = 0,
    RandomDamage8 = 1,
    Draw1 = 2,
    Block4Draw1 = 3,
    AllDamage5 = 4,
    RandomDamage5Weak1 = 5,
    DoubleHit4 = 6,
    RandomTripleHit3 = 7,
    Damage5Block5 = 8,
    Damage6Vuln1 = 9,
    Damage5Draw1 = 10,
    Damage7NextTurnDraw1 = 11,
    AllDamage4Weak1 = 12,
    Poison5 = 13,
    Block5Blur1 = 14,
    Block4NextTurn4 = 15,
    Plating3 = 16,
    Block3Vigor5 = 17,
    Block4Thorns2 = 18,
    Block4NextTurnEnergy1 = 19,
    Energy1NextTurnDraw1 = 20,
    Draw2Discard1 = 21,
    Artifact1Draw1 = 22,
    Block3Regen2 = 23,
}

/// <summary>
/// Native card affliction applied by 想象之兽 (Beast of Imagination)'s Collage Form (【拼贴形态】): 【拼贴】 (Collaged).
/// Auto-resolves its card overlay to <c>res://scenes/cards/overlays/afflictions/things_collaged.tscn</c>.
///
/// Gameplay semantics:
/// - Pastes a torn antique paper scrap directly over the card's text box, temporarily replacing the
///   card's effect &amp; targeting with one of 24 distinct pasted collage descriptions (live-scaled by
///   Strength / Dexterity / Weak / Frail / Vulnerable / Vigor / relic hooks, dealt from a per-player
///   deterministic Shuffle Bag so scraps never repeat in the same hand and cycle fully before repeating).
/// - Pastes a ransom-note energy cost cutout (randomized in 0..2, skipping X-cost / unplayable-cost cards).
/// - Playing a Collaged Power or Exhaust card redirects its result pile to Discard so the original card
///   is never lost when its effect was overridden.
/// - Upon play, the paper scraps loosen and flutter downward off the card, restoring the original card cleanly;
///   if left unplayed in Hand at Turn End, feeds the Beast Block &amp; Strength like <see cref="ThingsScribbled"/>.
/// </summary>
public sealed class ThingsCollaged : AfflictionModel
{
    public const int MinCollageCost = 0;
    public const int MaxCollageCostInclusive = 2;
    public const int ScrapKindCount = 24;

    private static readonly AccessTools.FieldRef<CardEnergyCost, List<LocalCostModifier>?> GetLocalModifiersRef =
        AccessTools.FieldRefAccess<CardEnergyCost, List<LocalCostModifier>?>("_localModifiers");

    private CollageScrapKind _scrapKind = CollageScrapKind.Block6;
    private int _visualVariant;
    private float _descTiltDeg;
    private float _costTiltDeg;
    private List<LocalCostModifier>? _preCollageModifiers;
    private LocalCostModifier? _scrambledCostModifier;
    private int _scrambledCostAmount;
    private LocalCostModifierExpiration _scrambledCostExpiration;
    private bool _hasScrambledCost;
    private bool _initialized;

    public override bool HasExtraCardText => false;

    public override bool CanAfflictUnplayableCards => false;

    public bool IsInitialized => _initialized;

    public CollageScrapKind ScrapKind => _scrapKind;

    public int VisualVariant => _visualVariant;

    public float DescTiltDeg => _descTiltDeg;

    public float CostTiltDeg => _costTiltDeg;

    public bool HasScrambledCost => _hasScrambledCost;

    public TargetType TargetType => _scrapKind switch
    {
        CollageScrapKind.Block6 => TargetType.Self,
        CollageScrapKind.RandomDamage8 => TargetType.RandomEnemy,
        CollageScrapKind.Draw1 => TargetType.Self,
        CollageScrapKind.Block4Draw1 => TargetType.Self,
        CollageScrapKind.AllDamage5 => TargetType.AllEnemies,
        CollageScrapKind.RandomDamage5Weak1 => TargetType.RandomEnemy,
        CollageScrapKind.DoubleHit4 => TargetType.AnyEnemy,
        CollageScrapKind.RandomTripleHit3 => TargetType.RandomEnemy,
        CollageScrapKind.Damage5Block5 => TargetType.AnyEnemy,
        CollageScrapKind.Damage6Vuln1 => TargetType.AnyEnemy,
        CollageScrapKind.Damage5Draw1 => TargetType.AnyEnemy,
        CollageScrapKind.Damage7NextTurnDraw1 => TargetType.AnyEnemy,
        CollageScrapKind.AllDamage4Weak1 => TargetType.AllEnemies,
        CollageScrapKind.Poison5 => TargetType.AnyEnemy,
        CollageScrapKind.Block5Blur1 => TargetType.Self,
        CollageScrapKind.Block4NextTurn4 => TargetType.Self,
        CollageScrapKind.Plating3 => TargetType.Self,
        CollageScrapKind.Block3Vigor5 => TargetType.Self,
        CollageScrapKind.Block4Thorns2 => TargetType.Self,
        CollageScrapKind.Block4NextTurnEnergy1 => TargetType.Self,
        CollageScrapKind.Energy1NextTurnDraw1 => TargetType.Self,
        CollageScrapKind.Draw2Discard1 => TargetType.Self,
        CollageScrapKind.Artifact1Draw1 => TargetType.Self,
        CollageScrapKind.Block3Regen2 => TargetType.Self,
        _ => TargetType.Self,
    };

    protected override IEnumerable<IHoverTip> ExtraHoverTips
    {
        get
        {
            if (!_initialized)
            {
                return
                [
                    HoverTipFactory.Static(StaticHoverTip.Block),
                    HoverTipFactory.FromPower<StrengthPower>(),
                ];
            }

            List<IHoverTip> tips =
            [
                HoverTipFactory.Static(StaticHoverTip.Block),
                HoverTipFactory.FromPower<StrengthPower>(),
            ];

            switch (_scrapKind)
            {
                case CollageScrapKind.RandomDamage5Weak1:
                case CollageScrapKind.AllDamage4Weak1:
                    tips.Add(HoverTipFactory.FromPower<WeakPower>());
                    break;
                case CollageScrapKind.Damage6Vuln1:
                    tips.Add(HoverTipFactory.FromPower<VulnerablePower>());
                    break;
                case CollageScrapKind.Poison5:
                    tips.Add(HoverTipFactory.FromPower<PoisonPower>());
                    break;
                case CollageScrapKind.Block5Blur1:
                    tips.Add(HoverTipFactory.FromPower<BlurPower>());
                    break;
                case CollageScrapKind.Plating3:
                    tips.Add(HoverTipFactory.FromPower<PlatingPower>());
                    break;
                case CollageScrapKind.Block3Vigor5:
                    tips.Add(HoverTipFactory.FromPower<VigorPower>());
                    break;
                case CollageScrapKind.Block4Thorns2:
                    tips.Add(HoverTipFactory.FromPower<ThornsPower>());
                    break;
                case CollageScrapKind.Artifact1Draw1:
                    tips.Add(HoverTipFactory.FromPower<ArtifactPower>());
                    break;
                case CollageScrapKind.Block3Regen2:
                    tips.Add(HoverTipFactory.FromPower<RegenPower>());
                    break;
            }

            return tips;
        }
    }

    public static string GetScrapLocKey(CollageScrapKind kind) => kind switch
    {
        CollageScrapKind.Block6 => "THINGS_COLLAGED.scrap.block6",
        CollageScrapKind.RandomDamage8 => "THINGS_COLLAGED.scrap.randomDamage8",
        CollageScrapKind.Draw1 => "THINGS_COLLAGED.scrap.draw1",
        CollageScrapKind.Block4Draw1 => "THINGS_COLLAGED.scrap.block4Draw1",
        CollageScrapKind.AllDamage5 => "THINGS_COLLAGED.scrap.allDamage5",
        CollageScrapKind.RandomDamage5Weak1 => "THINGS_COLLAGED.scrap.randomDamage5Weak1",
        CollageScrapKind.DoubleHit4 => "THINGS_COLLAGED.scrap.doubleHit4",
        CollageScrapKind.RandomTripleHit3 => "THINGS_COLLAGED.scrap.randomTripleHit3",
        CollageScrapKind.Damage5Block5 => "THINGS_COLLAGED.scrap.damage5Block5",
        CollageScrapKind.Damage6Vuln1 => "THINGS_COLLAGED.scrap.damage6Vuln1",
        CollageScrapKind.Damage5Draw1 => "THINGS_COLLAGED.scrap.damage5Draw1",
        CollageScrapKind.Damage7NextTurnDraw1 => "THINGS_COLLAGED.scrap.damage7NextTurnDraw1",
        CollageScrapKind.AllDamage4Weak1 => "THINGS_COLLAGED.scrap.allDamage4Weak1",
        CollageScrapKind.Poison5 => "THINGS_COLLAGED.scrap.poison5",
        CollageScrapKind.Block5Blur1 => "THINGS_COLLAGED.scrap.block5Blur1",
        CollageScrapKind.Block4NextTurn4 => "THINGS_COLLAGED.scrap.block4NextTurn4",
        CollageScrapKind.Plating3 => "THINGS_COLLAGED.scrap.plating3",
        CollageScrapKind.Block3Vigor5 => "THINGS_COLLAGED.scrap.block3Vigor5",
        CollageScrapKind.Block4Thorns2 => "THINGS_COLLAGED.scrap.block4Thorns2",
        CollageScrapKind.Block4NextTurnEnergy1 => "THINGS_COLLAGED.scrap.block4NextTurnEnergy1",
        CollageScrapKind.Energy1NextTurnDraw1 => "THINGS_COLLAGED.scrap.energy1NextTurnDraw1",
        CollageScrapKind.Draw2Discard1 => "THINGS_COLLAGED.scrap.draw2Discard1",
        CollageScrapKind.Artifact1Draw1 => "THINGS_COLLAGED.scrap.artifact1Draw1",
        CollageScrapKind.Block3Regen2 => "THINGS_COLLAGED.scrap.block3Regen2",
        _ => "THINGS_COLLAGED.scrap.block6",
    };

    public override bool CanAfflictCardType(CardType type) => true;

    public override bool CanAfflict(CardModel card)
    {
        if (card is Cards.ThingsDoodleCard)
            return false;

        if (ThingsFlowingScribblesPower.HasAnyStyleAffliction(card))
            return false;

        return base.CanAfflict(card);
    }

    protected override void DeepCloneFields()
    {
        base.DeepCloneFields();
        _preCollageModifiers = null;
        if (_scrambledCostModifier != null)
        {
            _scrambledCostAmount = _scrambledCostModifier.Amount;
            _scrambledCostExpiration = _scrambledCostModifier.Expiration;
            _hasScrambledCost = true;
            _scrambledCostModifier = null;
        }
    }

    protected override void AfterCloned()
    {
        base.AfterCloned();
        if (!_initialized)
        {
            _scrapKind = CollageScrapKind.Block6;
            _visualVariant = 0;
            _descTiltDeg = 0f;
            _costTiltDeg = 0f;
            _preCollageModifiers = null;
            _scrambledCostModifier = null;
            _scrambledCostAmount = 0;
            _scrambledCostExpiration = default;
            _hasScrambledCost = false;
        }
    }

    public override void AfterApplied()
    {
        base.AfterApplied();
        if (HasCard)
        {
            List<LocalCostModifier>? modifiers = GetLocalModifiersRef(Card.EnergyCost);
            _preCollageModifiers = modifiers is { Count: > 0 } ? [.. modifiers] : [];
        }
    }

    /// <summary>
    /// Deterministically assigns a pasted collage scrap effect &amp; subtle paper angle from <paramref name="rng"/>.
    /// Safe for multiplayer determinism.
    /// </summary>
    public void InitializeCollage(CardModel card, Rng rng, CollageScrapKind? forcedKind = null)
    {
        AssertMutable();
        if (_initialized)
            return;

        _initialized = true;
        CapturePendingScrambledCostModifier(card);
        _scrapKind = forcedKind ?? (CollageScrapKind)rng.NextInt(0, ScrapKindCount);
        _visualVariant = rng.NextInt(0, 2);
        // Purely cosmetic deterministic tilt in [-2.6, +2.6] deg for description scrap & [-7.0, +7.0] deg for cost scrap
        int tiltSlotA = rng.NextInt(0, 11) - 5;
        int tiltSlotB = rng.NextInt(0, 11) - 5;
        _descTiltDeg = tiltSlotA * 0.52f;
        _costTiltDeg = tiltSlotB * 1.35f;
        if (MathF.Abs(_costTiltDeg) < 1.8f)
        {
            _costTiltDeg = _costTiltDeg >= 0f ? 3.2f : -3.2f;
        }
    }

    /// <summary>
    /// Applies and tracks a pasted energy cost cutout modifier (0..2) on <paramref name="card"/> so removing
    /// <see cref="ThingsCollaged"/> restores the card's true cost on the same turn.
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

        _preCollageModifiers = null;
        card.InvokeEnergyCostChanged();
    }

    public override void BeforeRemoved()
    {
        if (HasCard)
        {
            RestoreScrambledCost(Card);
        }

        _preCollageModifiers = null;
        _scrambledCostModifier = null;
        _scrambledCostAmount = 0;
        _scrambledCostExpiration = default;
        _hasScrambledCost = false;
        _initialized = false;
    }

    internal void RestoreForDetachedPreview(CardModel card)
    {
        if (!IsMutable || !card.IsMutable || card.Pile != null)
            return;

        if (_hasScrambledCost || _scrambledCostModifier != null)
        {
            RestoreScrambledCost(card, allowUpgradeLoweredAmount: card.EnergyCost.WasJustUpgraded);
            _scrambledCostModifier = null;
            _scrambledCostAmount = 0;
            _scrambledCostExpiration = default;
            _hasScrambledCost = false;
        }

        _initialized = false;
    }

    public int ComputeEffectiveBlock(CardModel card, int baseBlock)
    {
        if (card.CombatState is { } combatState && card.Owner?.Creature is { } owner)
        {
            decimal modified = Hook.ModifyBlock(
                combatState,
                owner,
                baseBlock,
                ValueProp.Move,
                card,
                null,
                out _);
            return (int)Math.Max(0m, modified);
        }

        return baseBlock;
    }

    public int ComputeEffectiveDamage(CardModel card, int baseDamage, Creature? target = null)
    {
        if (card.CombatState is { } combatState && card.Owner is { } owner)
        {
            decimal modified = Hook.ModifyDamage(
                owner.RunState,
                combatState,
                target,
                owner.Creature,
                baseDamage,
                ValueProp.Move,
                card,
                null,
                ModifyDamageHookType.All,
                CardPreviewMode.Normal,
                out _);
            return (int)Math.Max(0m, modified);
        }

        return baseDamage;
    }

    /// <summary>
    /// Formats the pasted collage effect text for standard STS2 description queries
    /// (logs, inspect text, headless probes) and dark-ink parchment overlays.
    /// </summary>
    public string GetFormattedScrapDescription(CardModel card, bool darkInkStyle = false, Creature? target = null)
    {
        Creature? effectiveTarget = TargetType == TargetType.AnyEnemy ? target : null;
        return _scrapKind switch
        {
            CollageScrapKind.Block6 => FormatScrapLoc(
                GetScrapLocKey(_scrapKind),
                ("Block", FormatNumber(ComputeEffectiveBlock(card, 6), 6, darkInkStyle))),

            CollageScrapKind.RandomDamage8 => FormatScrapLoc(
                GetScrapLocKey(_scrapKind),
                ("Damage", FormatNumber(ComputeEffectiveDamage(card, 8), 8, darkInkStyle))),

            CollageScrapKind.Draw1 => FormatScrapLoc(
                GetScrapLocKey(_scrapKind),
                ("Cards", FormatNumber(1, 1, darkInkStyle))),

            CollageScrapKind.Block4Draw1 => FormatScrapLoc(
                GetScrapLocKey(_scrapKind),
                ("Block", FormatNumber(ComputeEffectiveBlock(card, 4), 4, darkInkStyle)),
                ("Cards", FormatNumber(1, 1, darkInkStyle))),

            CollageScrapKind.AllDamage5 => FormatScrapLoc(
                GetScrapLocKey(_scrapKind),
                ("Damage", FormatNumber(ComputeEffectiveDamage(card, 5), 5, darkInkStyle))),

            CollageScrapKind.RandomDamage5Weak1 => FormatScrapLoc(
                GetScrapLocKey(_scrapKind),
                ("Damage", FormatNumber(ComputeEffectiveDamage(card, 5), 5, darkInkStyle)),
                ("Weak", FormatNumber(1, 1, darkInkStyle))),

            CollageScrapKind.DoubleHit4 => FormatScrapLoc(
                GetScrapLocKey(_scrapKind),
                ("Damage", FormatNumber(ComputeEffectiveDamage(card, 4, effectiveTarget), 4, darkInkStyle)),
                ("Hits", FormatNumber(2, 2, darkInkStyle))),

            CollageScrapKind.RandomTripleHit3 => FormatScrapLoc(
                GetScrapLocKey(_scrapKind),
                ("Damage", FormatNumber(ComputeEffectiveDamage(card, 3), 3, darkInkStyle)),
                ("Hits", FormatNumber(3, 3, darkInkStyle))),

            CollageScrapKind.Damage5Block5 => FormatScrapLoc(
                GetScrapLocKey(_scrapKind),
                ("Damage", FormatNumber(ComputeEffectiveDamage(card, 5, effectiveTarget), 5, darkInkStyle)),
                ("Block", FormatNumber(ComputeEffectiveBlock(card, 5), 5, darkInkStyle))),

            CollageScrapKind.Damage6Vuln1 => FormatScrapLoc(
                GetScrapLocKey(_scrapKind),
                ("Damage", FormatNumber(ComputeEffectiveDamage(card, 6, effectiveTarget), 6, darkInkStyle)),
                ("Vulnerable", FormatNumber(1, 1, darkInkStyle))),

            CollageScrapKind.Damage5Draw1 => FormatScrapLoc(
                GetScrapLocKey(_scrapKind),
                ("Damage", FormatNumber(ComputeEffectiveDamage(card, 5, effectiveTarget), 5, darkInkStyle)),
                ("Cards", FormatNumber(1, 1, darkInkStyle))),

            CollageScrapKind.Damage7NextTurnDraw1 => FormatScrapLoc(
                GetScrapLocKey(_scrapKind),
                ("Damage", FormatNumber(ComputeEffectiveDamage(card, 7, effectiveTarget), 7, darkInkStyle)),
                ("Cards", FormatNumber(1, 1, darkInkStyle))),

            CollageScrapKind.AllDamage4Weak1 => FormatScrapLoc(
                GetScrapLocKey(_scrapKind),
                ("Damage", FormatNumber(ComputeEffectiveDamage(card, 4), 4, darkInkStyle)),
                ("Weak", FormatNumber(1, 1, darkInkStyle))),

            CollageScrapKind.Poison5 => FormatScrapLoc(
                GetScrapLocKey(_scrapKind),
                ("Poison", FormatNumber(5, 5, darkInkStyle))),

            CollageScrapKind.Block5Blur1 => FormatScrapLoc(
                GetScrapLocKey(_scrapKind),
                ("Block", FormatNumber(ComputeEffectiveBlock(card, 5), 5, darkInkStyle)),
                ("Blur", FormatNumber(1, 1, darkInkStyle))),

            CollageScrapKind.Block4NextTurn4 => FormatScrapLoc(
                GetScrapLocKey(_scrapKind),
                ("Block", FormatNumber(ComputeEffectiveBlock(card, 4), 4, darkInkStyle)),
                ("NextBlock", FormatNumber(4, 4, darkInkStyle))),

            CollageScrapKind.Plating3 => FormatScrapLoc(
                GetScrapLocKey(_scrapKind),
                ("Plating", FormatNumber(3, 3, darkInkStyle))),

            CollageScrapKind.Block3Vigor5 => FormatScrapLoc(
                GetScrapLocKey(_scrapKind),
                ("Block", FormatNumber(ComputeEffectiveBlock(card, 3), 3, darkInkStyle)),
                ("Vigor", FormatNumber(5, 5, darkInkStyle))),

            CollageScrapKind.Block4Thorns2 => FormatScrapLoc(
                GetScrapLocKey(_scrapKind),
                ("Block", FormatNumber(ComputeEffectiveBlock(card, 4), 4, darkInkStyle)),
                ("Thorns", FormatNumber(2, 2, darkInkStyle))),

            CollageScrapKind.Block4NextTurnEnergy1 => FormatScrapLoc(
                GetScrapLocKey(_scrapKind),
                ("Block", FormatNumber(ComputeEffectiveBlock(card, 4), 4, darkInkStyle)),
                ("Energy", FormatNumber(1, 1, darkInkStyle))),

            CollageScrapKind.Energy1NextTurnDraw1 => FormatScrapLoc(
                GetScrapLocKey(_scrapKind),
                ("Energy", FormatNumber(1, 1, darkInkStyle)),
                ("Cards", FormatNumber(1, 1, darkInkStyle))),

            CollageScrapKind.Draw2Discard1 => FormatScrapLoc(
                GetScrapLocKey(_scrapKind),
                ("Draw", FormatNumber(2, 2, darkInkStyle)),
                ("Discard", FormatNumber(1, 1, darkInkStyle))),

            CollageScrapKind.Artifact1Draw1 => FormatScrapLoc(
                GetScrapLocKey(_scrapKind),
                ("Artifact", FormatNumber(1, 1, darkInkStyle)),
                ("Cards", FormatNumber(1, 1, darkInkStyle))),

            CollageScrapKind.Block3Regen2 => FormatScrapLoc(
                GetScrapLocKey(_scrapKind),
                ("Block", FormatNumber(ComputeEffectiveBlock(card, 3), 3, darkInkStyle)),
                ("Regen", FormatNumber(2, 2, darkInkStyle))),

            _ => FormatScrapLoc(
                "THINGS_COLLAGED.scrap.block6",
                ("Block", FormatNumber(ComputeEffectiveBlock(card, 6), 6, darkInkStyle))),
        };
    }

    public string? GetDisplayCostText(CardModel card)
    {
        if (card.EnergyCost.CostsX || card.EnergyCost.Canonical < 0)
            return null;

        int cost = Math.Max(0, card.EnergyCost.GetWithModifiers(CostModifiers.All));
        return cost.ToString();
    }

    /// <summary>
    /// Executes the pasted collage effect in place of the card's original <c>OnPlay</c>.
    /// Uses native <see cref="CreatureCmd"/>, <see cref="DamageCmd"/>, <see cref="CardPileCmd"/>,
    /// <see cref="CardCmd"/>, <see cref="PlayerCmd"/>, and <see cref="PowerCmd"/> so Strength, Dexterity,
    /// Vulnerable, Weak, Frail, Vigor, and relics all apply naturally.
    /// </summary>
    public async Task ExecuteCollageEffectAsync(CardModel card, PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        ICombatState? combatState = card.CombatState;
        if (combatState == null || card.Owner?.Creature is not { } owner || owner.IsDead)
            return;

        switch (_scrapKind)
        {
            case CollageScrapKind.Block6:
                await CreatureCmd.GainBlock(owner, 6m, ValueProp.Move, cardPlay);
                break;

            case CollageScrapKind.RandomDamage8:
            {
                Creature? target = PickRandomEnemy(card, combatState);
                if (target != null)
                {
                    await DamageCmd.Attack(8m)
                        .FromCard(card, cardPlay)
                        .Targeting(target)
                        .WithHitFx("vfx/vfx_attack_blunt")
                        .Execute(choiceContext);
                }
                break;
            }

            case CollageScrapKind.Draw1:
                await CardPileCmd.Draw(choiceContext, 1m, card.Owner);
                break;

            case CollageScrapKind.Block4Draw1:
                await CreatureCmd.GainBlock(owner, 4m, ValueProp.Move, cardPlay);
                if (CanContinueEffect(owner))
                {
                    await CardPileCmd.Draw(choiceContext, 1m, card.Owner);
                }
                break;

            case CollageScrapKind.AllDamage5:
                if (combatState.HittableEnemies.Any())
                {
                    await DamageCmd.Attack(5m)
                        .FromCard(card, cardPlay)
                        .TargetingAllOpponents(combatState)
                        .WithHitFx("vfx/vfx_attack_blunt")
                        .Execute(choiceContext);
                }
                break;

            case CollageScrapKind.RandomDamage5Weak1:
            {
                Creature? target = PickRandomEnemy(card, combatState);
                if (target != null)
                {
                    await DamageCmd.Attack(5m)
                        .FromCard(card, cardPlay)
                        .Targeting(target)
                        .WithHitFx("vfx/vfx_attack_blunt")
                        .Execute(choiceContext);
                    if (target.IsAlive && !CombatManager.Instance.IsOverOrEnding)
                    {
                        await PowerCmd.Apply<WeakPower>(choiceContext, target, 1m, owner, card);
                    }
                }
                break;
            }

            case CollageScrapKind.DoubleHit4:
            {
                Creature? target = ResolveTargetEnemy(card, combatState, cardPlay);
                if (target != null)
                {
                    await DamageCmd.Attack(4m)
                        .WithHitCount(2)
                        .FromCard(card, cardPlay)
                        .Targeting(target)
                        .WithHitFx("vfx/vfx_attack_slash")
                        .Execute(choiceContext);
                }
                break;
            }

            case CollageScrapKind.RandomTripleHit3:
                if (combatState.HittableEnemies.Any())
                {
                    await DamageCmd.Attack(3m)
                        .WithHitCount(3)
                        .FromCard(card, cardPlay)
                        .TargetingRandomOpponents(combatState)
                        .WithHitFx("vfx/vfx_attack_slash")
                        .Execute(choiceContext);
                }
                break;

            case CollageScrapKind.Damage5Block5:
            {
                Creature? target = ResolveTargetEnemy(card, combatState, cardPlay);
                if (target != null)
                {
                    await DamageCmd.Attack(5m)
                        .FromCard(card, cardPlay)
                        .Targeting(target)
                        .WithHitFx("vfx/vfx_attack_blunt")
                        .Execute(choiceContext);
                }
                if (CanContinueEffect(owner))
                {
                    await CreatureCmd.GainBlock(owner, 5m, ValueProp.Move, cardPlay);
                }
                break;
            }

            case CollageScrapKind.Damage6Vuln1:
            {
                Creature? target = ResolveTargetEnemy(card, combatState, cardPlay);
                if (target != null)
                {
                    await DamageCmd.Attack(6m)
                        .FromCard(card, cardPlay)
                        .Targeting(target)
                        .WithHitFx("vfx/vfx_attack_blunt")
                        .Execute(choiceContext);
                    if (target.IsAlive && !CombatManager.Instance.IsOverOrEnding)
                    {
                        await PowerCmd.Apply<VulnerablePower>(choiceContext, target, 1m, owner, card);
                    }
                }
                break;
            }

            case CollageScrapKind.Damage5Draw1:
            {
                Creature? target = ResolveTargetEnemy(card, combatState, cardPlay);
                if (target != null)
                {
                    await DamageCmd.Attack(5m)
                        .FromCard(card, cardPlay)
                        .Targeting(target)
                        .WithHitFx("vfx/vfx_attack_slash")
                        .Execute(choiceContext);
                }
                if (CanContinueEffect(owner))
                {
                    await CardPileCmd.Draw(choiceContext, 1m, card.Owner);
                }
                break;
            }

            case CollageScrapKind.Damage7NextTurnDraw1:
            {
                Creature? target = ResolveTargetEnemy(card, combatState, cardPlay);
                if (target != null)
                {
                    await DamageCmd.Attack(7m)
                        .FromCard(card, cardPlay)
                        .Targeting(target)
                        .WithHitFx("vfx/vfx_attack_slash")
                        .Execute(choiceContext);
                }
                if (CanContinueEffect(owner))
                {
                    await PowerCmd.Apply<DrawCardsNextTurnPower>(choiceContext, owner, 1m, owner, card);
                }
                break;
            }

            case CollageScrapKind.AllDamage4Weak1:
                if (combatState.HittableEnemies.Any())
                {
                    await DamageCmd.Attack(4m)
                        .FromCard(card, cardPlay)
                        .TargetingAllOpponents(combatState)
                        .WithHitFx("vfx/vfx_attack_blunt")
                        .Execute(choiceContext);
                    if (!CombatManager.Instance.IsOverOrEnding)
                    {
                        foreach (Creature enemy in combatState.HittableEnemies.ToList())
                        {
                            if (enemy.IsAlive && !CombatManager.Instance.IsOverOrEnding)
                            {
                                await PowerCmd.Apply<WeakPower>(choiceContext, enemy, 1m, owner, card);
                            }
                        }
                    }
                }
                break;

            case CollageScrapKind.Poison5:
            {
                Creature? target = ResolveTargetEnemy(card, combatState, cardPlay);
                if (target != null)
                {
                    await PowerCmd.Apply<PoisonPower>(choiceContext, target, 5m, owner, card);
                }
                break;
            }

            case CollageScrapKind.Block5Blur1:
                await CreatureCmd.GainBlock(owner, 5m, ValueProp.Move, cardPlay);
                if (CanContinueEffect(owner))
                {
                    await PowerCmd.Apply<BlurPower>(choiceContext, owner, 1m, owner, card);
                }
                break;

            case CollageScrapKind.Block4NextTurn4:
                await CreatureCmd.GainBlock(owner, 4m, ValueProp.Move, cardPlay);
                if (CanContinueEffect(owner))
                {
                    await PowerCmd.Apply<BlockNextTurnPower>(choiceContext, owner, 4m, owner, card);
                }
                break;

            case CollageScrapKind.Plating3:
                await PowerCmd.Apply<PlatingPower>(choiceContext, owner, 3m, owner, card);
                break;

            case CollageScrapKind.Block3Vigor5:
                await CreatureCmd.GainBlock(owner, 3m, ValueProp.Move, cardPlay);
                if (CanContinueEffect(owner))
                {
                    await PowerCmd.Apply<VigorPower>(choiceContext, owner, 5m, owner, card);
                }
                break;

            case CollageScrapKind.Block4Thorns2:
                await CreatureCmd.GainBlock(owner, 4m, ValueProp.Move, cardPlay);
                if (CanContinueEffect(owner))
                {
                    await PowerCmd.Apply<ThornsPower>(choiceContext, owner, 2m, owner, card);
                }
                break;

            case CollageScrapKind.Block4NextTurnEnergy1:
                await CreatureCmd.GainBlock(owner, 4m, ValueProp.Move, cardPlay);
                if (CanContinueEffect(owner))
                {
                    await PowerCmd.Apply<EnergyNextTurnPower>(choiceContext, owner, 1m, owner, card);
                }
                break;

            case CollageScrapKind.Energy1NextTurnDraw1:
                await PlayerCmd.GainEnergy(1m, card.Owner);
                if (CanContinueEffect(owner))
                {
                    await PowerCmd.Apply<DrawCardsNextTurnPower>(choiceContext, owner, 1m, owner, card);
                }
                break;

            case CollageScrapKind.Draw2Discard1:
                await CardPileCmd.Draw(choiceContext, 2m, card.Owner);
                if (CanContinueEffect(owner))
                {
                    List<CardModel> handCandidates = PileType.Hand.GetPile(card.Owner).Cards
                        .Where(c => c != card)
                        .ToList();
                    if (handCandidates.Count > 0)
                    {
                        CardModel? discarded = card.Owner.RunState.Rng.CombatCardSelection.NextItem(handCandidates);
                        if (discarded != null)
                        {
                            await CardCmd.Discard(choiceContext, [discarded]);
                        }
                    }
                }
                break;

            case CollageScrapKind.Artifact1Draw1:
                await PowerCmd.Apply<ArtifactPower>(choiceContext, owner, 1m, owner, card);
                if (CanContinueEffect(owner))
                {
                    await CardPileCmd.Draw(choiceContext, 1m, card.Owner);
                }
                break;

            case CollageScrapKind.Block3Regen2:
                await CreatureCmd.GainBlock(owner, 3m, ValueProp.Move, cardPlay);
                if (CanContinueEffect(owner))
                {
                    await PowerCmd.Apply<RegenPower>(choiceContext, owner, 2m, owner, card);
                }
                break;
        }
    }

    private static bool CanContinueEffect(Creature owner) =>
        !CombatManager.Instance.IsOverOrEnding && owner.IsAlive;

    private static Creature? PickRandomEnemy(CardModel card, ICombatState combatState)
    {
        List<Creature> enemies = combatState.HittableEnemies.ToList();
        return enemies.Count > 0
            ? card.Owner.RunState.Rng.CombatTargets.NextItem(enemies)
            : null;
    }

    private static Creature? ResolveTargetEnemy(CardModel card, ICombatState combatState, CardPlay cardPlay)
    {
        if (cardPlay.Target is { IsAlive: true } explicitTarget)
            return explicitTarget;

        return PickRandomEnemy(card, combatState);
    }

    private static string FormatNumber(int currentValue, int baseValue, bool darkInkStyle)
    {
        if (darkInkStyle)
        {
            if (currentValue > baseValue)
                return $"[color=#19643B][b]{currentValue}[/b][/color]";
            if (currentValue < baseValue)
                return $"[color=#9B1E26][b]{currentValue}[/b][/color]";
            return $"[color=#231811][b]{currentValue}[/b][/color]";
        }

        if (currentValue > baseValue)
            return $"[green]{currentValue}[/green]";
        if (currentValue < baseValue)
            return $"[red]{currentValue}[/red]";
        return currentValue.ToString();
    }

    private static string FormatScrapLoc(string entryKey, params (string Name, string Value)[] tokens)
    {
        LocString loc = new("afflictions", entryKey);
        string raw = loc.GetRawText();
        if (string.IsNullOrEmpty(raw))
        {
            raw = GetFallbackTemplate(entryKey);
        }

        foreach ((string name, string value) in tokens)
        {
            raw = raw.Replace($"{{{name}}}", value, StringComparison.Ordinal);
        }

        return raw;
    }

    private static string GetFallbackTemplate(string entryKey) => entryKey switch
    {
        "THINGS_COLLAGED.scrap.block6" => "获得{Block}点格挡。",
        "THINGS_COLLAGED.scrap.randomDamage8" => "对一名随机敌人造成{Damage}点伤害。",
        "THINGS_COLLAGED.scrap.draw1" => "抽{Cards}张牌。",
        "THINGS_COLLAGED.scrap.block4Draw1" => "获得{Block}点格挡。\n抽{Cards}张牌。",
        "THINGS_COLLAGED.scrap.allDamage5" => "对所有敌人造成{Damage}点伤害。",
        "THINGS_COLLAGED.scrap.randomDamage5Weak1" => "对一名随机敌人造成{Damage}点伤害。\n给予{Weak}层虚弱。",
        "THINGS_COLLAGED.scrap.doubleHit4" => "造成{Damage}点伤害{Hits}次。",
        "THINGS_COLLAGED.scrap.randomTripleHit3" => "对随机敌人造成{Damage}点伤害{Hits}次。",
        "THINGS_COLLAGED.scrap.damage5Block5" => "造成{Damage}点伤害。\n获得{Block}点格挡。",
        "THINGS_COLLAGED.scrap.damage6Vuln1" => "造成{Damage}点伤害。\n给予{Vulnerable}层易伤。",
        "THINGS_COLLAGED.scrap.damage5Draw1" => "造成{Damage}点伤害。\n抽{Cards}张牌。",
        "THINGS_COLLAGED.scrap.damage7NextTurnDraw1" => "造成{Damage}点伤害。\n下回合抽{Cards}张牌。",
        "THINGS_COLLAGED.scrap.allDamage4Weak1" => "对所有敌人造成{Damage}点伤害。\n给予{Weak}层虚弱。",
        "THINGS_COLLAGED.scrap.poison5" => "给予{Poison}层中毒。",
        "THINGS_COLLAGED.scrap.block5Blur1" => "获得{Block}点格挡。\n获得{Blur}层残影。",
        "THINGS_COLLAGED.scrap.block4NextTurn4" => "获得{Block}点格挡。\n下回合获得{NextBlock}点格挡。",
        "THINGS_COLLAGED.scrap.plating3" => "获得{Plating}层覆甲。",
        "THINGS_COLLAGED.scrap.block3Vigor5" => "获得{Block}点格挡。\n获得{Vigor}点活力。",
        "THINGS_COLLAGED.scrap.block4Thorns2" => "获得{Block}点格挡。\n获得{Thorns}点荆棘。",
        "THINGS_COLLAGED.scrap.block4NextTurnEnergy1" => "获得{Block}点格挡。\n下回合获得{Energy}点能量。",
        "THINGS_COLLAGED.scrap.energy1NextTurnDraw1" => "获得{Energy}点能量。\n下回合抽{Cards}张牌。",
        "THINGS_COLLAGED.scrap.draw2Discard1" => "抽{Draw}张牌。\n随机丢弃{Discard}张牌。",
        "THINGS_COLLAGED.scrap.artifact1Draw1" => "获得{Artifact}层人工制品。\n抽{Cards}张牌。",
        "THINGS_COLLAGED.scrap.block3Regen2" => "获得{Block}点格挡。\n获得{Regen}层再生。",
        _ => "获得{Block}点格挡。",
    };

    private void CapturePendingScrambledCostModifier(CardModel card)
    {
        if (_hasScrambledCost)
        {
            _preCollageModifiers = null;
            return;
        }

        List<LocalCostModifier>? modifiers = GetLocalModifiersRef(card.EnergyCost);
        if (modifiers is { Count: > 0 } && _preCollageModifiers != null)
        {
            for (int i = modifiers.Count - 1; i >= 0; i--)
            {
                LocalCostModifier candidate = modifiers[i];
                bool existedBefore = false;
                for (int j = 0; j < _preCollageModifiers.Count; j++)
                {
                    if (ReferenceEquals(_preCollageModifiers[j], candidate))
                    {
                        existedBefore = true;
                        break;
                    }
                }

                if (!existedBefore &&
                    candidate.Type == LocalCostType.Absolute &&
                    !candidate.IsReduceOnly &&
                    candidate.Expiration.HasFlag(LocalCostModifierExpiration.EndOfTurn) &&
                    candidate.Amount is >= MinCollageCost and <= MaxCollageCostInclusive)
                {
                    _scrambledCostModifier = candidate;
                    _scrambledCostAmount = candidate.Amount;
                    _scrambledCostExpiration = candidate.Expiration;
                    _hasScrambledCost = true;
                    break;
                }
            }
        }

        _preCollageModifiers = null;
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
}
