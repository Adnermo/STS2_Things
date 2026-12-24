using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Godot;
using MegaCrit.Sts2.Core.Combat;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.Entities.Creatures;
using MegaCrit.Sts2.Core.Entities.Powers;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.Helpers;
using MegaCrit.Sts2.Core.HoverTips;
using MegaCrit.Sts2.Core.Localization.DynamicVars;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Models.Powers;
using MegaCrit.Sts2.Core.ValueProps;
using STS2_Things.Core.Models;
using STS2_Things.Monsters;
using STS2_Things.Platform;
using STS2_Things.Visuals;

namespace STS2_Things.Powers;

/// <summary>Chromatic strain determining the color, moveset, and role of spawned Chromatic Slimes.</summary>
public enum ChromaticStrain
{
    Crimson,
    Amber,
    Azure,
}

/// <summary>
/// Death-triggered fission for Large and Medium Chromatic Slimes.
/// <para>
/// Reaching half HP never interrupts intent or triggers a split. Splitting occurs exclusively on death,
/// spawning 2 smaller Chromatic Slimes whose Max HP and Current HP are fixed to one-third of the dying parent's
/// Max HP (<c>Math.Max(1, Owner.MaxHp / 3)</c>):
/// </para>
/// <list type="bullet">
///   <item><description>Large killed by Powered Attack with <c>OverkillDamage &gt;= 5</c> -&gt; Crimson + Azure</description></item>
///   <item><description>Large killed by Powered Attack with <c>OverkillDamage &lt; 5</c> -&gt; Amber + Crimson</description></item>
///   <item><description>Large killed by any non-Attack source (Skill, Power, Poison, Doom, Thorns, unknown) -&gt; Azure + Amber</description></item>
///   <item><description>Medium killed by any source -&gt; 2 same-color terminal Smalls (no fission power)</description></item>
/// </list>
/// </summary>
public sealed class ThingsChromaticFissionPower : ThingsPowerModel
{
    public const int OverkillThreshold = 5;
    public const int SplitHpDivisor = 3;

    private static readonly string[] MediumSlotOrder = ["med_1", "med_2", "small_1", "small_2", "small_3", "small_4"];
    private static readonly string[] LeftSmallSlotOrder = ["small_1", "small_2", "small_3", "small_4"];
    private static readonly string[] RightSmallSlotOrder = ["small_3", "small_4", "small_1", "small_2"];

    private bool _splitExecuted;
    private bool _splitCompleted;
    private bool _hasDeathBlowInfo;
    private int _deathOverkill;
    private ValueProp _deathProps;
    private CardModel? _deathCardSource;
    private Vector2? _cachedSplitOrigin;
    private Action<int, int>? _maxHpChangedHandler;

    public override PowerType Type => PowerType.Buff;
    public override PowerStackType StackType => PowerStackType.Counter;

    /// <summary>
    /// Displays <c>Math.Max(1, Owner.MaxHp / 3)</c>, which is already derived from multiplayer-scaled Max HP.
    /// Must never scale a second time.
    /// </summary>
    public override bool ShouldScaleInMultiplayer => false;

    /// <summary>
    /// Tracks the live HP each split child will spawn with (<c>Math.Max(1, Owner.MaxHp / 3)</c>).
    /// </summary>
    public override int DisplayAmount =>
        IsMutable && Owner != null
            ? ComputeSplitHp(Owner.MaxHp)
            : Amount;

    /// <summary>Exposed for deterministic test probes without mutating combat state.</summary>
    internal bool IsSplitExecuted => _splitExecuted;
    internal bool IsSplitCompleted => _splitCompleted;

    internal static int ComputeSplitHp(int maxHp) => Math.Max(1, maxHp / SplitHpDivisor);

    protected override IEnumerable<DynamicVar> CanonicalVars =>
    [
        new IntVar("SplitHp", 1),
        new IntVar("ExcessThreshold", OverkillThreshold),
        new StringVar("Child1", string.Empty),
    ];

    protected override IEnumerable<IHoverTip> ExtraHoverTips
    {
        get
        {
            yield return HoverTipFactory.Static(StaticHoverTip.Block);
            yield return HoverTipFactory.FromCard<MegaCrit.Sts2.Core.Models.Cards.Slimed>();
            yield return HoverTipFactory.FromPower<WeakPower>();
        }
    }

    protected override string SmartDescriptionLocKey
    {
        get
        {
            if (!IsMutable || Owner == null)
                return base.SmartDescriptionLocKey;

            RefreshPreviewVars();

            if (Owner.Monster is ThingsChromaticSlimeLarge)
                return "THINGS_CHROMATIC_FISSION_POWER.largeDescription";

            if (Owner.Monster is ThingsChromaticSlimeMediumBase)
                return "THINGS_CHROMATIC_FISSION_POWER.mediumDescription";

            return base.SmartDescriptionLocKey;
        }
    }

    public override bool ShouldStopCombatFromEnding()
    {
        return IsMutable
            && !_splitCompleted
            && Owner is { Side: CombatSide.Enemy, CombatState: { } combatState, Monster: ThingsChromaticSlimeLarge or ThingsChromaticSlimeMediumBase }
            && combatState.Enemies.Contains(Owner);
    }

    protected override void AfterCloned()
    {
        base.AfterCloned();
        _splitExecuted = false;
        _splitCompleted = false;
        ClearDeathBlowInfo();
        _cachedSplitOrigin = null;
        _maxHpChangedHandler = null;
    }

    public override Task AfterApplied(Creature? applier, CardModel? cardSource)
    {
        if (IsMutable && Owner != null)
        {
            _maxHpChangedHandler = (_, _) =>
            {
                RefreshPreviewVars();
                InvokeDisplayAmountChanged();
            };
            Owner.MaxHpChanged += _maxHpChangedHandler;
            RefreshPreviewVars();
            InvokeDisplayAmountChanged();
        }
        return Task.CompletedTask;
    }

    public override Task AfterRemoved(Creature oldOwner)
    {
        if (_maxHpChangedHandler != null)
        {
            oldOwner.MaxHpChanged -= _maxHpChangedHandler;
            _maxHpChangedHandler = null;
        }
        return Task.CompletedTask;
    }

    /// <summary>
    /// Records killing-blow metadata on lethal damage. Uses <c>AfterDamageGiven</c> because native
    /// <c>CreatureCmd.Damage</c> skips <c>AfterDamageReceived</c> whenever the target is killed.
    /// </summary>
    public override Task AfterDamageGiven(
        PlayerChoiceContext choiceContext,
        Creature? dealer,
        DamageResult result,
        ValueProp props,
        Creature target,
        CardModel? cardSource)
    {
        if (target != Owner)
            return Task.CompletedTask;

        if (result.WasTargetKilled || Owner.IsDead || Owner.CurrentHp <= 0)
        {
            _hasDeathBlowInfo = true;
            _deathOverkill = result.OverkillDamage;
            _deathProps = props;
            _deathCardSource = cardSource;
        }
        else
        {
            ClearDeathBlowInfo();
        }

        return Task.CompletedTask;
    }

    public override Task BeforeDeath(Creature creature)
    {
        if (creature == Owner)
            _cachedSplitOrigin = CaptureCenterPosition(Owner);
        return Task.CompletedTask;
    }

    protected override async Task OnCreatureDeathAsync(
        PlayerChoiceContext choiceContext,
        Creature creature,
        CardModel? source,
        bool wasRemovalPrevented,
        float deathAnimLength)
    {
        if (creature != Owner)
            return;

        if (wasRemovalPrevented)
        {
            ClearDeathBlowInfo();
            _cachedSplitOrigin = null;
            return;
        }

        if (_splitExecuted)
            return;

        if (!CombatManager.Instance.IsInProgress
            || CombatManager.Instance.IsOverOrEnding
            || CombatState == null
            || !CombatState.Players.Any(p => p.Creature.IsAlive))
        {
            _splitExecuted = true;
            _splitCompleted = true;
            ClearDeathBlowInfo();
            _cachedSplitOrigin = null;
            return;
        }

        bool spawnMediums = Owner.Monster is ThingsChromaticSlimeLarge;
        bool spawnSmalls = Owner.Monster is ThingsChromaticSlimeMediumBase;
        if (!spawnMediums && !spawnSmalls)
        {
            _splitExecuted = true;
            _splitCompleted = true;
            return;
        }

        _splitExecuted = true;

        try
        {
            int splitHp = ComputeSplitHp(Owner.MaxHp);
            (ChromaticStrain primary, ChromaticStrain secondary) = spawnMediums
                ? ResolveKillingBlowLargePair(source)
                : ResolveMediumPair(Owner.Monster as ThingsChromaticSlimeBase);
            ChromaticStrain[] childStrains = [primary, secondary];
            string[] candidateSlots = ResolveCandidateSlots(spawnMediums, Owner.SlotName);

            Vector2? parentOrigin = _cachedSplitOrigin ?? CaptureCenterPosition(Owner);
            SfxCmd.Play("event:/sfx/enemy/enemy_attacks/slimed_berserker/slimed_berserker_slime");

            var spawnedEntries = new List<(Creature Child, string StrainKey)>(2);
            int spawnedIndex = 0;

            foreach (string slotName in candidateSlots)
            {
                if (spawnedIndex >= childStrains.Length)
                    break;

                string? validSlot = CombatState.Encounter?.Slots.Contains(slotName) == true ? slotName : null;
                if (validSlot != null && CombatState.Enemies.Any(c => c.IsAlive && c.SlotName == validSlot))
                    continue;

                ChromaticStrain childStrain = childStrains[spawnedIndex];
                ThingsChromaticSlimeBase childTemplate = CreateChildTemplate(spawnMediums, childStrain);
                childTemplate.StartMovePhase = spawnedIndex % 2;
                childTemplate.StartHiddenUntilReveal = deathAnimLength > 0f;

                if (!CombatManager.Instance.IsInProgress
                    || CombatManager.Instance.IsOverOrEnding
                    || !CombatState.Players.Any(p => p.Creature.IsAlive))
                {
                    break;
                }

                Creature child = CombatState.CreateCreature(childTemplate, Owner.Side, validSlot);
                child.SetMaxHpInternal(splitHp);
                child.SetCurrentHpInternal(splitHp);
                await CreatureCmd.Add(child);

                if (child.MaxHp != splitHp)
                {
                    child.SetMaxHpInternal(splitHp);
                }
                // Preserve FurCoat (or other AfterCreatureAddedToCombat) reductions below splitHp;
                // only clamp downward if CreatureCmd.Add scaled CurrentHp above splitHp.
                if (child.CurrentHp > splitHp)
                {
                    child.SetCurrentHpInternal(splitHp);
                }

                if (deathAnimLength > 0f)
                    Sts2VersionSeam.SetCreatureNodeVisible(child, visible: false);

                if (child.Monster is ThingsChromaticSlimeMediumBase medium)
                    await medium.EnsureChromaticFissionPowerAsync(choiceContext, silent: true);

                if (child.Monster is ThingsChromaticSlimeBase slime && slime.OpeningBlock > 0)
                    await CreatureCmd.GainBlock(child, slime.OpeningBlock, ValueProp.Move, null, fast: true);

                // Match vanilla InfestedPower / ThingsBowlbugProgenitor turn fairness:
                // splits triggered during the enemy turn already skip that turn via SpawnedThisTurn,
                // whereas player-turn kills clear SpawnedThisTurn on side switch and must Stun for 1 turn
                // so newborn Medium/Small slimes never ambush the player on the same round.
                if (CombatState.CurrentSide != CombatSide.Enemy && child.IsAlive)
                    await CreatureCmd.Stun(child, child.Monster?.NextMove?.Id);

                spawnedEntries.Add((child, childStrain.ToString().ToLowerInvariant()));
                spawnedIndex++;
            }

            if (spawnedEntries.Count > 0)
            {
                if (deathAnimLength > 0f)
                {
                    float revealDelay = MathF.Min(deathAnimLength, 0.35f);
                    _ = TaskHelper.RunSafely(RevealChildrenAfterDeathAnimAsync(parentOrigin, spawnedEntries, revealDelay));
                }
                else
                {
                    if (parentOrigin is { } origin)
                        NChromaticSlimeSplitVfx.PlaySplitArcs(origin, spawnedEntries);

                    foreach ((Creature child, _) in spawnedEntries)
                    {
                        if (child.IsAlive)
                            await CreatureCmd.TriggerAnim(child, "Spawn", 0f);
                    }
                }
            }
        }
        finally
        {
            _splitCompleted = true;
            ClearDeathBlowInfo();
            _cachedSplitOrigin = null;
        }
    }

    internal static (ChromaticStrain Primary, ChromaticStrain Secondary) ResolveLargePair(
        int overkillDamage,
        ValueProp props,
        CardModel? cardSource)
    {
        if (props.IsPoweredAttack() && (cardSource == null || cardSource.Type == CardType.Attack))
        {
            return overkillDamage >= OverkillThreshold
                ? (ChromaticStrain.Crimson, ChromaticStrain.Azure)
                : (ChromaticStrain.Amber, ChromaticStrain.Crimson);
        }

        return (ChromaticStrain.Azure, ChromaticStrain.Amber);
    }

    private (ChromaticStrain Primary, ChromaticStrain Secondary) ResolveKillingBlowLargePair(CardModel? deathSource)
    {
        if (!_hasDeathBlowInfo)
            return (ChromaticStrain.Azure, ChromaticStrain.Amber);

        return ResolveLargePair(_deathOverkill, _deathProps, _deathCardSource ?? deathSource);
    }

    private static (ChromaticStrain Primary, ChromaticStrain Secondary) ResolveMediumPair(
        ThingsChromaticSlimeBase? slime)
    {
        ChromaticStrain own = slime?.OwnStrain ?? ChromaticStrain.Azure;
        return (own, own);
    }

    private void ClearDeathBlowInfo()
    {
        _hasDeathBlowInfo = false;
        _deathOverkill = 0;
        _deathProps = default;
        _deathCardSource = null;
    }

    private void RefreshPreviewVars()
    {
        if (!IsMutable || Owner == null)
            return;

        DynamicVars["SplitHp"].BaseValue = ComputeSplitHp(Owner.MaxHp);
        DynamicVars["ExcessThreshold"].BaseValue = OverkillThreshold;

        if (Owner.Monster is ThingsChromaticSlimeMediumBase medium
            && DynamicVars["Child1"] is StringVar child1Var)
        {
            ChromaticStrain own = medium.OwnStrain ?? ChromaticStrain.Azure;
            child1Var.StringValue = GetSmallMonsterTitle(own);
        }
    }

    private static string GetSmallMonsterTitle(ChromaticStrain strain)
    {
        MonsterModel model = strain switch
        {
            ChromaticStrain.Crimson => ModelDb.Monster<ThingsChromaticSlimeSmallCrimson>(),
            ChromaticStrain.Amber => ModelDb.Monster<ThingsChromaticSlimeSmallAmber>(),
            _ => ModelDb.Monster<ThingsChromaticSlimeSmallAzure>(),
        };
        return model.Title.Exists() ? model.Title.GetFormattedText() : model.Id.Entry;
    }

    private static string[] ResolveCandidateSlots(bool spawnMediums, string? parentSlot)
    {
        if (spawnMediums)
            return MediumSlotOrder;
        return string.Equals(parentSlot, "med_1", StringComparison.Ordinal)
            ? LeftSmallSlotOrder
            : RightSmallSlotOrder;
    }

    private static ThingsChromaticSlimeBase CreateChildTemplate(bool spawnMediums, ChromaticStrain strain)
    {
        if (spawnMediums)
        {
            MonsterModel model = strain switch
            {
                ChromaticStrain.Crimson => ModelDb.Monster<ThingsChromaticSlimeMediumCrimson>(),
                ChromaticStrain.Amber => ModelDb.Monster<ThingsChromaticSlimeMediumAmber>(),
                _ => ModelDb.Monster<ThingsChromaticSlimeMediumAzure>(),
            };
            return (ThingsChromaticSlimeBase)model.ToMutable();
        }

        MonsterModel smallModel = strain switch
        {
            ChromaticStrain.Crimson => ModelDb.Monster<ThingsChromaticSlimeSmallCrimson>(),
            ChromaticStrain.Amber => ModelDb.Monster<ThingsChromaticSlimeSmallAmber>(),
            _ => ModelDb.Monster<ThingsChromaticSlimeSmallAzure>(),
        };
        return (ThingsChromaticSlimeBase)smallModel.ToMutable();
    }

    private static async Task RevealChildrenAfterDeathAnimAsync(
        Vector2? origin,
        IReadOnlyList<(Creature Child, string StrainKey)> spawnedEntries,
        float delaySeconds)
    {
        await Cmd.CustomScaledWait(delaySeconds, delaySeconds);

        var aliveEntries = new List<(Creature Child, string StrainKey)>(spawnedEntries.Count);
        foreach ((Creature child, string strainKey) in spawnedEntries)
        {
            if (!child.IsAlive || child.CombatState == null || !child.CombatState.ContainsCreature(child))
                continue;

            Sts2VersionSeam.SetCreatureNodeVisible(child, visible: true);
            aliveEntries.Add((child, strainKey));
        }

        if (aliveEntries.Count == 0)
            return;

        if (origin is { } splitOrigin)
            NChromaticSlimeSplitVfx.PlaySplitArcs(splitOrigin, aliveEntries);

        foreach ((Creature child, _) in aliveEntries)
        {
            if (child.IsAlive)
                await CreatureCmd.TriggerAnim(child, "Spawn", 0f);
        }
    }

    private static Vector2? CaptureCenterPosition(Creature creature)
    {
        var node = Sts2VersionSeam.GetCreatureNode(creature);
        if (node == null || !GodotObject.IsInstanceValid(node))
            return null;
        return node.Visuals?.GetNodeOrNull<Marker2D>("%CenterPos")?.GlobalPosition ?? node.VfxSpawnPosition;
    }
}
