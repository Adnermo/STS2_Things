using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using System.Threading.Tasks;
using MegaCrit.Sts2.Core.Combat;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.Entities.Creatures;
using MegaCrit.Sts2.Core.Entities.Players;
using MegaCrit.Sts2.Core.Entities.Relics;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.HoverTips;
using MegaCrit.Sts2.Core.Localization.DynamicVars;
using MegaCrit.Sts2.Core.Logging;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Rooms;
using MegaCrit.Sts2.Core.Saves.Runs;
using STS2_Things.Core.Models;

namespace STS2_Things.Relics;

/// <summary>
/// Event relic from 「余香蒸馏器 / The Lingering Alembic」 (<see cref="Events.ThingsLingeringAlembic"/>).
/// Captures the essence of 1 discarded combat-usable Potion for 3 combats.
/// At Turn 1 start of each of the next 3 combats, flashes, decrements its counter, constructs a transient
/// mutable clone of the stored potion, resolves a valid target, and triggers its <c>OnUse</c> effect
/// without modifying the player's real potion belt.
/// </summary>
public sealed class ThingsLingeringStopper : ThingsRelicModel
{
    public const int DefaultCharges = 3;

    private static readonly MethodInfo? PotionOnUseMethod = typeof(PotionModel).GetMethod(
        "OnUse",
        BindingFlags.Instance | BindingFlags.NonPublic,
        binder: null,
        types: [typeof(PlayerChoiceContext), typeof(Creature)],
        modifiers: null);

    private string _storedPotionEntry = string.Empty;
    private int _remainingCombats = DefaultCharges;
    private ICombatState? _triggeredCombat;

    public override RelicRarity Rarity => RelicRarity.Event;

    public override bool ShowCounter => true;

    public override int DisplayAmount => RemainingCombats;

    public override bool IsUsedUp => RemainingCombats <= 0;

    protected override IEnumerable<DynamicVar> CanonicalVars =>
    [
        new IntVar("Combats", DefaultCharges),
        new StringVar("Potion", "—"),
    ];

    [SavedProperty(SerializationCondition.SaveIfNotTypeDefault)]
    public string StoredPotionEntry
    {
        get => _storedPotionEntry;
        private set
        {
            AssertMutable();
            _storedPotionEntry = value ?? string.Empty;
            RefreshVars();
        }
    }

    [SavedProperty]
    public int RemainingCombats
    {
        get => _remainingCombats;
        private set
        {
            AssertMutable();
            _remainingCombats = Math.Max(0, value);
            RefreshVars();
        }
    }

    protected override IEnumerable<IHoverTip> ExtraHoverTips
    {
        get
        {
            PotionModel? canonical = ResolveCanonicalPotion();
            if (canonical != null)
                yield return HoverTipFactory.FromPotion(canonical);
        }
    }

    protected override void AfterCloned()
    {
        base.AfterCloned();
        _triggeredCombat = null;
        RefreshVars();
    }

    internal void RecordPotion(PotionModel potion, int charges = DefaultCharges)
    {
        AssertMutable();
        StoredPotionEntry = potion.Id.Entry;
        RemainingCombats = charges;
    }

    public PotionModel? ResolveCanonicalPotion()
    {
        if (string.IsNullOrEmpty(_storedPotionEntry))
            return null;

        return ModelDb.AllPotions.FirstOrDefault(
            p => string.Equals(p.Id.Entry, _storedPotionEntry, StringComparison.Ordinal));
    }

    private void RefreshVars()
    {
        DynamicVars["Combats"].BaseValue = _remainingCombats;
        PotionModel? canonical = ResolveCanonicalPotion();
        ((StringVar)DynamicVars["Potion"]).StringValue =
            canonical?.Title.GetFormattedText()
            ?? (string.IsNullOrEmpty(_storedPotionEntry) ? "—" : _storedPotionEntry);
        Status = IsUsedUp ? RelicStatus.Disabled : RelicStatus.Normal;
        InvokeDisplayAmountChanged();
    }

    public override Task AfterCombatEnd(CombatRoom room)
    {
        _triggeredCombat = null;
        return Task.CompletedTask;
    }

    public override async Task AfterPlayerTurnStart(PlayerChoiceContext choiceContext, Player player)
    {
        if (player != Owner || player.Creature.IsDead || IsUsedUp)
            return;

        ICombatState? combat = player.Creature.CombatState;
        PlayerCombatState? pcs = player.PlayerCombatState;
        if (combat == null || pcs == null || pcs.TurnNumber != 1)
            return;

        if (CombatManager.Instance.IsOverOrEnding || ReferenceEquals(combat, _triggeredCombat))
            return;

        PotionModel? canonical = ResolveCanonicalPotion();
        if (canonical == null || PotionOnUseMethod == null)
            return;

        Creature? target = ResolveTarget(canonical.TargetType, combat, out bool hasValidTarget);
        if (!hasValidTarget)
            return;

        _triggeredCombat = combat;
        RemainingCombats--;
        Flash();

        PotionModel transient = (PotionModel)canonical.ToMutable();
        transient.Owner = Owner;
        choiceContext.PushModel(transient);
        CombatId? effectCombatId = CombatManager.Instance.BeginCardOrPotionEffect(Owner);
        try
        {
            if (PotionOnUseMethod.Invoke(transient, [choiceContext, target]) is Task task)
                await task;
        }
        catch (Exception ex)
        {
            Log.Warn($"STS2_Things - ThingsLingeringStopper failed executing transient potion {_storedPotionEntry}: {ex.Message}");
        }
        finally
        {
            // Fire ExecutionFinished before EndCardOrPotionEffect so NPlayerHand returns any
            // selected card holders from _selectedHandCardContainer back to hand (and detaches
            // its event subscription) before dead-player card cleanup can run.
            try
            {
                transient.InvokeExecutionFinished();
            }
            finally
            {
                try
                {
                    await CombatManager.Instance.EndCardOrPotionEffect(effectCombatId, Owner);
                }
                finally
                {
                    choiceContext.PopModel(transient);
                }
            }
        }
    }

    private Creature? ResolveTarget(TargetType targetType, ICombatState combat, out bool hasValidTarget)
    {
        switch (targetType)
        {
            case TargetType.Self:
            case TargetType.AnyPlayer:
            case TargetType.AnyAlly:
                hasValidTarget = Owner.Creature.IsAlive;
                return Owner.Creature;

            case TargetType.AnyEnemy:
            {
                List<Creature> aliveEnemies = combat.Enemies
                    .Where(static e => e.IsAlive && e.IsHittable)
                    .ToList();
                if (aliveEnemies.Count == 0)
                {
                    aliveEnemies = combat.Enemies.Where(static e => e.IsAlive).ToList();
                }

                if (aliveEnemies.Count == 0)
                {
                    hasValidTarget = false;
                    return null;
                }

                hasValidTarget = true;
                return Owner.RunState.Rng.CombatTargets.NextItem(aliveEnemies);
            }

            default:
                hasValidTarget = true;
                return null;
        }
    }
}
