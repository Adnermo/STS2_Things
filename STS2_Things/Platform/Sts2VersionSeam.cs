using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using System.Threading.Tasks;
using Godot;
using HarmonyLib;
using MegaCrit.Sts2.Core.Bindings.MegaSpine;
using MegaCrit.Sts2.Core.Combat;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Commands.Builders;
using MegaCrit.Sts2.Core.Context;
using MegaCrit.Sts2.Core.Entities.Ascension;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.Entities.Creatures;
using MegaCrit.Sts2.Core.Entities.Merchant;
#if STS2_V113_1
using MegaCrit.Sts2.Core.Entities.FoolArrows;
#else
using MegaCrit.Sts2.Core.Entities.Multiplayer;
#endif
using MegaCrit.Sts2.Core.Entities.Players;
using MegaCrit.Sts2.Core.Factories;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.Helpers;
using MegaCrit.Sts2.Core.Hooks;
using MegaCrit.Sts2.Core.Localization;
using MegaCrit.Sts2.Core.Localization.DynamicVars;
using MegaCrit.Sts2.Core.Map;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Models.Relics;
#if STS2_V113_1
using MegaCrit.Sts2.Core.Models.Powers;
#endif
using MegaCrit.Sts2.Core.Nodes;
using MegaCrit.Sts2.Core.Nodes.Cards;
using MegaCrit.Sts2.Core.Nodes.Cards.Holders;
using MegaCrit.Sts2.Core.Nodes.Combat;
using MegaCrit.Sts2.Core.Nodes.Multiplayer;
using MegaCrit.Sts2.Core.Nodes.Rooms;
using MegaCrit.Sts2.Core.Nodes.Screens;
using MegaCrit.Sts2.Core.Nodes.Screens.Capstones;
using MegaCrit.Sts2.Core.Nodes.Screens.Shops;
using MegaCrit.Sts2.Core.Nodes.Vfx;
using MegaCrit.Sts2.Core.Nodes.Vfx.Utilities;
using MegaCrit.Sts2.Core.Platform;
using MegaCrit.Sts2.Core.Rooms;
using MegaCrit.Sts2.Core.Runs;
using MegaCrit.Sts2.Core.TestSupport;
using MegaCrit.Sts2.Core.ValueProps;
using MegaCrit.Sts2.addons.mega_text;
using STS2_Things.Afflictions;
using STS2_Things.Monsters;

namespace STS2_Things.Platform;

/// <summary>
/// Single authoritative compatibility seam between STS2 v0.111.1 (main) and v0.115.0 (beta).
/// Content models (Cards, Events, Monsters, Powers, Relics, Enchantments, Acts) call through
/// this seam or <c>STS2_Things.Core.Models</c> base classes and never embed <c>#if</c> directives.
/// </summary>
public static class Sts2VersionSeam
{
    public static readonly HashSet<Type> SplitKnownNumericVarTypes =
    [
        typeof(BlockVar),
        typeof(CalculationBaseVar),
        typeof(CalculationExtraVar),
        typeof(CardsVar),
        typeof(DamageVar),
        typeof(EnergyVar),
        typeof(ExtraDamageVar),
        typeof(ForgeVar),
        typeof(GoldVar),
        typeof(HealVar),
#if STS2_V113_1
        typeof(HitCountVar),
#endif
        typeof(HpLossVar),
        typeof(IntVar),
        typeof(MaxHpVar),
        typeof(OstyDamageVar),
        typeof(RepeatVar),
        typeof(StarsVar),
        typeof(SummonVar),
    ];

    public static string TargetTag =>
#if STS2_V115_0
        "v115.0";
#elif STS2_V114_0
        "v114.0";
#else
        "v111.1";
#endif

    public static void InitializeBeforeModelDatabase()
    {
    }

    public static void EnsureSavedPropertyTypeRegistered(Type owner)
    {
        _ = owner;
    }

    public static IDisposable? TrackEntryScope(MegaTrackEntry? entry, out MegaTrackEntry? track)
    {
        if (entry?.BoundObject == null || !GodotObject.IsInstanceValid(entry.BoundObject))
        {
            track = null;
            return null;
        }
        track = entry;
        return (object?)entry as IDisposable;
    }

#if STS2_V113_1
    public static void ToggleIsInteractable(this NCreature node, bool on)
        => node.SetIsInteractable(on, changeVisibilityImmediately: true);

    public static void AnimEnableUi(this NCreature node)
        => node.GetNodeOrNull<NCreatureStateDisplay>("%HealthBar")
            ?.AnimateIn(MegaCrit.Sts2.Core.Entities.UI.HealthBarAnimMode.FromHidden);
#endif

    public static AttackCommand AttackFromCard(decimal damage, CardModel card, CardPlay cardPlay)
    {
        return DamageCmd.Attack(damage).FromCard(card, cardPlay);
    }

    public static Player GetCardPlayActor(CardPlay play)
    {
        return play.Player;
    }

    public static Task LoseMaxHp(PlayerChoiceContext context, Creature creature, decimal amount)
    {
#if STS2_V113_1
        return CreatureCmd.LoseMaxHp(context, creature, amount, (CardModel?)null);
#else
        return CreatureCmd.LoseMaxHp(context, creature, amount, isFromCard: false);
#endif
    }

    public static decimal GetEffectiveDamageHittingBlock(
        IRunState runState,
        ICombatState? combatState,
        Creature target,
        decimal modifiedAmount,
        ValueProp props,
        Creature? dealer,
        CardModel? cardSource)
    {
#if STS2_V115_0 || STS2_V114_0
        if (combatState != null)
        {
            Creature? preBlockTarget = Hook.ModifyPreBlockDamageTarget(combatState, target, modifiedAmount, props, dealer);
            if (preBlockTarget != null)
            {
#if STS2_V115_0
                decimal wuppyDamage = Hook.ModifyHpLost(
                    runState,
                    combatState,
                    target,
                    modifiedAmount,
                    props,
                    dealer,
                    cardSource,
                    DamagePreviewTiming.None,
                    HpLossHookPhase.BeforeWuppy,
                    out _);
#elif STS2_V114_0
                decimal wuppyDamage = Hook.ModifyHpLost(
                    runState,
                    combatState,
                    target,
                    modifiedAmount,
                    props,
                    dealer,
                    cardSource,
                    HpLossHookPhase.BeforeWuppy,
                    out _);
#endif
                return preBlockTarget.LoseHpInternal(wuppyDamage, dryRun: true).overkillAmount;
            }
        }
#else
        _ = runState;
        _ = combatState;
        _ = target;
        _ = props;
        _ = dealer;
        _ = cardSource;
#endif
        return modifiedAmount;
    }

    /// <summary>
    /// Evaluates <c>Hook.ModifyDamage(..., CardPreviewMode.None, out _)</c> directly through
    /// <see cref="IRunState.IterateHookListeners"/> without re-entering the Harmony-patched
    /// <see cref="Hook.ModifyDamage"/> wrapper (safe on Android ARM64 Mono interpreter where
    /// re-entrant <c>decimal</c> + <c>out</c> DMD trampolines can fault natively).
    /// </summary>
    public static decimal EvaluateDamageWithoutHookReentry(
        IRunState runState,
        ICombatState? combatState,
        Creature? target,
        Creature? dealer,
        decimal damage,
        ValueProp props,
        CardModel? cardSource,
        CardPlay? cardPlay,
        ModifyDamageHookType modifyDamageHookType)
    {
        decimal num = damage;
        if (cardSource?.Enchantment != null)
        {
            if (modifyDamageHookType.HasFlag(ModifyDamageHookType.Additive))
                num += cardSource.Enchantment.EnchantDamageAdditive(num, props);
            if (modifyDamageHookType.HasFlag(ModifyDamageHookType.Multiplicative))
                num *= cardSource.Enchantment.EnchantDamageMultiplicative(num, props);
        }

        decimal postEnchantDamage = num;
        if (modifyDamageHookType.HasFlag(ModifyDamageHookType.Additive))
        {
            foreach (AbstractModel item in runState.IterateHookListeners(combatState))
                num += item.ModifyDamageAdditive(target, num, props, dealer, cardSource, cardPlay);
        }

        if (modifyDamageHookType.HasFlag(ModifyDamageHookType.Multiplicative))
        {
            foreach (AbstractModel item in runState.IterateHookListeners(combatState))
                num *= item.ModifyDamageMultiplicative(target, num, props, dealer, cardSource, cardPlay);
#if STS2_V113_1
            foreach (AbstractModel item in runState.IterateHookListeners(combatState))
                num *= item.ModifyDamageMultiplicativeLate(target, num, props, dealer, cardSource, cardPlay);
#endif
            num = ApplyPostMultiplicativeAfflictionDamageScaling(
                target, postEnchantDamage, num, props, cardSource);
        }

        if (modifyDamageHookType.HasFlag(ModifyDamageHookType.Cap))
        {
            num = ApplyDamageCapWithoutHookReentry(
                runState, combatState, target, dealer, num, props, cardSource, cardPlay, modifiers: null);
        }

        return Math.Max(0m, num);
    }

    /// <summary>
    /// Evaluates late multiplicative damage modifiers (<c>ModifyDamageMultiplicativeLate</c>, introduced
    /// in v0.113.1) while skipping <paramref name="skipListener"/>, keeping content-layer powers free of
    /// version-specific preprocessor directives.
    /// </summary>
    public static decimal ApplyDamageMultiplicativeLate(
        IRunState runState,
        ICombatState? combatState,
        AbstractModel? skipListener,
        Creature? target,
        decimal amount,
        ValueProp props,
        Creature? dealer,
        CardModel? cardSource,
        CardPlay? cardPlay)
    {
#if STS2_V113_1
        decimal projected = amount;
        foreach (AbstractModel listener in runState.IterateHookListeners(combatState))
        {
            if (skipListener != null && ReferenceEquals(listener, skipListener))
                continue;
            projected *= listener.ModifyDamageMultiplicativeLate(target, projected, props, dealer, cardSource, cardPlay);
        }

        return projected;
#else
        return amount;
#endif
    }

    /// <summary>
    /// Evaluates <see cref="ModifyDamageHookType.Cap"/> listeners directly without re-entering
    /// Harmony-patched <c>Hook.ModifyDamageInternal</c> (matching vanilla <c>Hook.ModifyDamageInternal</c>
    /// cap and <paramref name="modifiers"/> semantics across v0.111.1 and v0.114.0 while avoiding
    /// re-entrant <c>decimal</c> + <c>out</c> DMD trampolines on Android ARM64 Mono interpreter).
    /// </summary>
    public static decimal ApplyDamageCapWithoutHookReentry(
        IRunState? runState,
        ICombatState? combatState,
        Creature? target,
        Creature? dealer,
        decimal damage,
        ValueProp props,
        CardModel? cardSource,
        CardPlay? cardPlay,
        List<AbstractModel>? modifiers)
    {
        IEnumerable<AbstractModel>? listeners = runState != null
            ? runState.IterateHookListeners(combatState)
            : combatState?.IterateHookListeners();
        if (listeners == null)
            return damage;

        decimal num = damage;
        decimal minCap = decimal.MaxValue;
        foreach (AbstractModel item in listeners)
        {
            decimal cap = item.ModifyDamageCap(target, props, dealer, cardSource, cardPlay);
            if (cap < minCap)
            {
                minCap = cap;
                if (num > cap)
                {
                    num = cap;
                    modifiers?.Add(item);
                }
            }
        }

        return num;
    }

    private static decimal ApplyPostMultiplicativeAfflictionDamageScaling(
        Creature? target,
        decimal postEnchantDamage,
        decimal currentDamage,
        ValueProp props,
        CardModel? cardSource)
    {
        switch (cardSource?.Affliction)
        {
            case ThingsAsciiEncoded encoded
                when !encoded.SuppressHooks &&
                     encoded.IsInitialized &&
                     encoded.TryGetDamageMode(cardSource, postEnchantDamage, props, target, out AsciiScaleMode mode):
            {
                int pre = (int)Math.Clamp(currentDamage, 0m, int.MaxValue);
                return pre > 0 ? ThingsAsciiEncoded.ComputeScaledValue(pre, mode) : currentDamage;
            }
            case ThingsScribbled scribble
                when !scribble.SuppressHooks &&
                     scribble.IsInitialized &&
                     scribble.TryGetDamageRatio(cardSource, postEnchantDamage, props, target, out decimal ratio):
            {
                int pre = (int)Math.Clamp(currentDamage, 0m, int.MaxValue);
                return pre > 1 ? ThingsScribbled.ComputeScribbledValue(pre, ratio) : currentDamage;
            }
            default:
                return currentDamage;
        }
    }

    public static Task DrawWithoutBlockingOnOtherPlayers(
        PlayerChoiceContext choiceContext,
        decimal count,
        Player player,
        AbstractModel source)
    {
        ulong localNetId = LocalContext.NetId ?? player.NetId;
#if STS2_V113_1
        var branching = new BranchingPlayerChoiceContext(source, localNetId, choiceContext);
#else
        var branching = new BranchingPlayerChoiceContext(source, localNetId, GameActionType.Combat, choiceContext);
#endif
        Task<IEnumerable<CardModel>> task = CardPileCmd.Draw(branching, count, player);
        return branching.AssignTaskAndWaitForPauseOrCompletion(task);
    }

    public static NCreature? GetCreatureNode(Creature creature)
    {
        return NCombatRoom.Instance?.GetCreatureNode(creature);
    }

    public static void SetCreatureNodeVisible(Creature creature, bool visible)
    {
        creature.SetNodeVisible(visible);
    }

    /// <summary>
    /// Hides a dead phase-transitioning creature's UI/hitbox immediately, while delaying
    /// <c>node.Visible = false</c> until any active impaled-arrow retrieval VFX exits the tree.
    /// </summary>
    public static void HideDeadCreatureNodeAfterArrowVfx(Creature creature)
        => SetTowerFaceNodeActive(creature, active: false);

    public static void SetTowerFaceNodeActive(Creature creature, bool active)
    {
        var node = GetCreatureNode(creature);
        if (active)
        {
            SetCreatureNodeVisible(creature, true);
            if (node != null && GodotObject.IsInstanceValid(node))
            {
                if (node.IntentContainer != null)
                    node.IntentContainer.Visible = true;
                node.ToggleIsInteractable(true);
                node.Visible = true;
            }
            return;
        }

        if (node != null && GodotObject.IsInstanceValid(node))
        {
            node.ToggleIsInteractable(false);
            if (node.IntentContainer != null)
                node.IntentContainer.Visible = false;

            Node[] activeArrowVfx = GetActiveArrowVfxNodes(node);
            if (activeArrowVfx.Length > 0)
            {
                // Keep NCreature visible until NImpaledArrowVfx finishes its 0.5s RetrieveAndFree() arc,
                // while %HealthBar, %Intents, and %Hitbox are already hidden above.
                node.Visible = true;
                foreach (Node vfx in activeArrowVfx)
                {
                    Creature capturedCreature = creature;
                    NCreature capturedNode = node;
                    vfx.TreeExited += () =>
                    {
                        if (!GodotObject.IsInstanceValid(capturedNode))
                            return;
                        bool shouldRemainHidden = capturedCreature.IsDead ||
                            capturedCreature.Monster is ThingsHumanFaceTowerFace { IsActiveFace: false };
                        if (shouldRemainHidden && GetActiveArrowVfxNodes(capturedNode).Length == 0)
                        {
                            SetCreatureNodeVisible(capturedCreature, false);
                            capturedNode.Visible = false;
                        }
                    };
                }
                return;
            }

            node.Visible = false;
        }

        SetCreatureNodeVisible(creature, false);
    }

    private static Node[] GetActiveArrowVfxNodes(NCreature node)
    {
        var list = new List<Node>();
        void Collect(Node? parent)
        {
            if (parent == null || !GodotObject.IsInstanceValid(parent))
                return;
            foreach (Node child in parent.GetChildren())
            {
                if (!GodotObject.IsInstanceValid(child) || child.IsQueuedForDeletion())
                    continue;
#if STS2_V113_1
                if (child is NImpaledArrowVfx)
                {
                    list.Add(child);
                    continue;
                }
#endif
                if (child.Name.ToString().Contains("ImpaledArrowVfx", StringComparison.Ordinal))
                    list.Add(child);
            }
        }

        Collect(node.Visuals);
        Collect(node);
        return list.ToArray();
    }

    public static bool IsImpaledPower(PowerModel power)
    {
#if STS2_V113_1
        return power is ImpaledPower;
#else
        _ = power;
        return false;
#endif
    }

    public static void ReleaseDeadApplierImpaledArrows(Creature creature)
    {
#if STS2_V113_1
        foreach (ImpaledPower impaled in creature.GetPowerInstances<ImpaledPower>().ToList())
        {
            if (impaled.Applier is not { IsDead: true })
                continue;

            while (impaled.Arrows.Count > 0)
            {
                ArrowSlot arrow = impaled.RemoveFirstArrow();
                if (arrow.Status == ArrowStatus.Away)
                    arrow.Status = ArrowStatus.Retrieved;
            }
        }
#else
        _ = creature;
#endif
    }

    public static async Task DislodgeImpaledArrowsAsync(
        Creature creature,
        PlayerChoiceContext? choiceContext = null,
        CardModel? source = null)
    {
#if STS2_V113_1
        if (CombatManager.Instance.IsEnding)
            return;

        PlayerChoiceContext ctx = choiceContext ?? new BlockingPlayerChoiceContext();
        foreach (ImpaledPower impaled in creature.GetPowerInstances<ImpaledPower>().ToList())
        {
            if (impaled.Applier is { IsDead: true })
                continue;
            await impaled.DislodgeAllArrows(ctx, source);
            if (creature.Powers.Contains(impaled))
                await PowerCmd.Remove(impaled);
        }
#else
        _ = creature;
        _ = choiceContext;
        _ = source;
        await Task.CompletedTask;
#endif
    }

    public static async Task DislodgeAndCleanupImpaledArrowsAsync(
        Creature creature,
        bool removeStragglerPowers = true,
        PlayerChoiceContext? choiceContext = null,
        CardModel? source = null)
    {
        await DislodgeImpaledArrowsAsync(creature, choiceContext, source);
#if STS2_V113_1
        foreach (ImpaledPower impaled in creature.GetPowerInstances<ImpaledPower>().ToList())
        {
            while (impaled.Arrows.Count > 0)
            {
                ArrowSlot arrow = impaled.RemoveFirstArrow();
                if (arrow.Status == ArrowStatus.Away)
                    arrow.Status = ArrowStatus.Retrieved;
            }

            if (removeStragglerPowers && creature.Powers.Contains(impaled))
                await PowerCmd.Remove(impaled);
        }
#else
        _ = removeStragglerPowers;
#endif
    }

    public static void RefreshMonsterIntentsUi(Creature creature)
    {
        var node = GetCreatureNode(creature);
        if (node != null && GodotObject.IsInstanceValid(node) && creature.CombatState?.IsLiveCombat() == true)
        {
            _ = MegaCrit.Sts2.Core.Helpers.TaskHelper.RunSafely(node.RefreshIntents());
        }
    }

    public static void RemoveCreatureWithoutDeathOrEscape(Creature creature)
    {
        if (creature.IsDead)
            return;

        var combatState = creature.CombatState;
        if (combatState == null || !combatState.IsLiveCombat() || !combatState.ContainsCreature(creature))
            return;

#if STS2_V113_1
        foreach (ImpaledPower impaled in creature.GetPowerInstances<ImpaledPower>().ToList())
        {
            while (impaled.Arrows.Count > 0)
            {
                ArrowSlot arrow = impaled.RemoveFirstArrow();
                if (arrow.Status == ArrowStatus.Away)
                {
                    arrow.Status = ArrowStatus.Retrieved;
                }
            }
        }
#endif

        creature.RemoveAllPowersInternalExcept();

        var node = GetCreatureNode(creature);
        if (node != null && GodotObject.IsInstanceValid(node))
        {
            NCombatRoom.Instance?.RemoveCreatureNode(node);
            node.ToggleIsInteractable(on: false);
            node.Visible = false;
        }

        CombatManager.Instance.RemoveCreature(creature);
        combatState.RemoveCreature(creature);
    }

    public static bool GetPlayerCanModifyPotions(Player player)
    {
        return player.CanUseOrRemovePotions;
    }

    public static void SetPlayerCanModifyPotions(Player player, bool allowed)
    {
        player.CanUseOrRemovePotions = allowed;
    }

    public static IEnumerable<PotionModel> GetPlayerPotionOptions(Player player)
    {
        return PotionFactory.GetPotionOptions(player);
    }

    public static void AimThiefSpineBone(Creature thief, IReadOnlyList<Creature> targets)
    {
        NCreature? creatureNode = NCombatRoom.Instance?.GetCreatureNode(thief);
        if (creatureNode == null || targets.Count == 0)
            return;

        Creature target = LocalContext.GetMe(targets) ?? targets[0];
        NCreature? targetNode = GetCreatureNode(target);
        Node2D? spineBone = creatureNode.GetSpecialNode<Node2D>("Visuals/SpineBoneNode");
        if (spineBone == null || targetNode == null)
            return;

        float targetOffset = 900f * creatureNode.Visuals.Scale.X;
        spineBone.GlobalPosition = new Vector2(targetNode.GlobalPosition.X + targetOffset, spineBone.GlobalPosition.Y);
    }

    public static string ResolveMigratedSplitVarName(
        CardModel card,
        DynamicVar value,
        IReadOnlyDictionary<string, decimal> savedUnsplitValues)
    {
        string savedName = value.Name;
#if STS2_V113_1
        if (value is HitCountVar && value.Name == HitCountVar.defaultName &&
            !card.DynamicVars.ContainsKey("Repeat") &&
            !savedUnsplitValues.ContainsKey(savedName) &&
            savedUnsplitValues.ContainsKey("Repeat"))
        {
            savedName = "Repeat";
        }
#endif
        return savedName;
    }

    public static Task LoseBlock(
        PlayerChoiceContext choiceContext,
        Creature target,
        decimal amount,
        Creature? remover)
    {
        return CreatureCmd.LoseBlock(choiceContext, target, amount, remover);
    }

    public static Task LoseUnblockableHpFromCardAsync(
        PlayerChoiceContext choiceContext,
        Creature target,
        decimal amount,
        CardModel? cardSource,
        CardPlay? cardPlay)
    {
        return CreatureCmd.Damage(
            choiceContext,
            target,
            amount,
            ValueProp.Unblockable | ValueProp.Unpowered | ValueProp.Move,
            cardSource,
            cardPlay);
    }

    public static void PlayCardCostFeedback(CardModel card)
    {
        NCard.FindOnTable(card)?.PlayRandomizeCostAnim();
    }

    public static void InvokeCardKeywordsChanged(CardModel card)
    {
#if STS2_V114_0
        card.InvokeKeywordsChanged();
#else
        _ = card;
#endif
    }

    private static readonly Func<CardModel, string?>? CardPortraitPngPathGetter =
        CreateCardPortraitPngPathGetter();

    private static Func<CardModel, string?>? CreateCardPortraitPngPathGetter()
    {
        MethodInfo? getter = AccessTools.PropertyGetter(typeof(CardModel), "PortraitPngPath");
        if (getter == null || getter.ReturnType != typeof(string))
            return null;
        return (Func<CardModel, string?>)Delegate.CreateDelegate(typeof(Func<CardModel, string?>), getter);
    }

    /// <summary>
    /// Loads a card's standalone portrait PNG directly via <see cref="ResourceLoader"/> on both
    /// v111.1 and v113.1. Intentionally avoids <c>CardModel.BigPortrait</c> and
    /// <c>PreloadManager.Cache.GetTexture2D</c> so unpreloaded portraits are never registered in
    /// <c>_missedCacheAssets</c> and disposed on room transitions.
    /// </summary>
    public static Texture2D? TryGetBigCardPortrait(CardModel? card)
    {
        if (card == null || !card.HasPortrait)
            return null;

        string? pngPath = CardPortraitPngPathGetter?.Invoke(card);
        if (string.IsNullOrWhiteSpace(pngPath) || !ResourceLoader.Exists(pngPath))
            return null;

        Texture2D? texture = ResourceLoader.Load<Texture2D>(pngPath, null, ResourceLoader.CacheMode.Reuse);
        return texture != null && GodotObject.IsInstanceValid(texture) ? texture : null;
    }

    public static bool IsDread()
    {
#if STS2_V113_1
        return AscensionHelper.IsDread();
#else
        return false;
#endif
    }

    public static bool IsBlitz(IRunState? runState)
    {
#if STS2_V113_1
        return runState?.GameMode == GameMode.Blitz;
#else
        _ = runState;
        return false;
#endif
    }

    public static bool IsCustomGame(IRunState? runState)
    {
#if STS2_V113_1
        return runState?.IsCustomGame == true;
#else
        return runState?.GameMode == GameMode.Custom;
#endif
    }

    public static bool HasDoubleBossAscension(IRunState? runState)
    {
        if (runState == null)
            return false;
#if STS2_V113_1
        return runState.GameMode != GameMode.Blitz && runState.AscensionLevel >= (int)AscensionLevel.DoubleBoss;
#else
        return runState.AscensionLevel >= (int)AscensionLevel.DoubleBoss;
#endif
    }

    public static string? GetActiveDominionId(IRunState? runState)
    {
#if STS2_V113_1
        return runState?.Dominion?.Id.ToString();
#else
        _ = runState;
        return null;
#endif
    }

    public static string[] GetRunModelIds(IRunState? runState)
    {
#if STS2_V113_1
        return runState?.RunModels?.Select(m => m.Id.ToString()).ToArray() ?? [];
#else
        _ = runState;
        return [];
#endif
    }

    public static void ResetCardExtraReplayThisTurn(CardModel card)
    {
#if STS2_V113_1
        card.ExtraReplayThisTurn = 0;
#else
        _ = card;
#endif
    }

    private static readonly FieldInfo? CombatCardPileCurrentCountField =
        AccessTools.Field(typeof(NCombatCardPile), "_currentCount");

    private static readonly FieldInfo? CombatCardPileCountLabelField =
        AccessTools.Field(typeof(NCombatCardPile), "_countLabel");

    public static void CloseOpenCombatCardPileScreen()
    {
        try
        {
            if (NCapstoneContainer.Instance is { InUse: true, CurrentCapstoneScreen: NCardPileScreen } capstone &&
                GodotObject.IsInstanceValid(capstone))
            {
                capstone.Close();
            }
        }
        catch (Exception)
        {
            // Safe no-op outside live UI.
        }
    }

    /// <summary>
    /// Synchronizes local player pile count badges, Exhaust pile button visibility, NPlayerHand card holders,
    /// and End Turn button state immediately after a silent combat pile swap.
    /// </summary>
    public static void SyncLocalCombatPilesAndHandUi(Player player)
    {
        if (!LocalContext.IsMe(player) || player.PlayerCombatState is not { } pcs)
            return;

        NCombatUi? ui = NCombatRoom.Instance?.Ui;
        if (ui == null || !GodotObject.IsInstanceValid(ui))
            return;

        try
        {
            SyncCombatPileButtonCount(ui.DrawPile, pcs.DrawPile.Cards.Count);
            SyncCombatPileButtonCount(ui.DiscardPile, pcs.DiscardPile.Cards.Count);
            SyncCombatPileButtonCount(ui.ExhaustPile, pcs.ExhaustPile.Cards.Count);

            if (ui.ExhaustPile != null && GodotObject.IsInstanceValid(ui.ExhaustPile) &&
                pcs.ExhaustPile.Cards.Count > 0 && !ui.ExhaustPile.Visible)
            {
                ui.ExhaustPile.AnimIn();
                ui.ExhaustPile.Enable();
            }

            NPlayerHand? handNode = ui.Hand;
            if (handNode != null && GodotObject.IsInstanceValid(handNode))
            {
                handNode.CancelAllCardPlay();
                HashSet<CardModel> targetHandCards = pcs.Hand.Cards.ToHashSet();

                List<NHandCardHolder> existingHolders = handNode.CardHolderContainer
                    .GetChildren()
                    .OfType<NHandCardHolder>()
                    .ToList();
                foreach (NHandCardHolder holder in existingHolders)
                {
                    if (!GodotObject.IsInstanceValid(holder))
                        continue;

                    CardModel? model = holder.CardNode?.Model;
                    if (model == null || !targetHandCards.Contains(model))
                    {
                        handNode.RemoveCardHolder(holder);
                    }
                }

                foreach (CardModel card in pcs.Hand.Cards)
                {
                    if (handNode.GetCardHolder(card) != null)
                        continue;

                    NCard? cardNode = NCard.Create(card);
                    if (cardNode == null)
                        continue;

                    ui.AddChildSafely(cardNode);
                    cardNode.UpdateVisuals(PileType.Hand, CardPreviewMode.Normal);
                    cardNode.Position = PileType.Hand.GetTargetPosition(cardNode);
                    handNode.Add(cardNode);
                }
            }

            if (ui.EndTurnButton != null && GodotObject.IsInstanceValid(ui.EndTurnButton))
            {
                ui.EndTurnButton.RefreshEnabled();
            }
        }
        catch (Exception)
        {
            // Safe no-op in headless/non-visual contexts.
        }
    }

    private static readonly MethodInfo? EndTurnButtonSetStateMethod =
        AccessTools.Method(typeof(NEndTurnButton), "SetState");

    private static readonly MethodInfo? EndTurnButtonStartOrStopPulseMethod =
        AccessTools.Method(typeof(NEndTurnButton), "StartOrStopPulseVfx");

    private static readonly Type? EndTurnButtonStateEnumType =
        typeof(NEndTurnButton).GetNestedType("State", BindingFlags.NonPublic);

    public static void RefreshEndTurnButtonUi()
    {
        NEndTurnButton? btn = NCombatRoom.Instance?.Ui?.EndTurnButton;
        if (btn != null && GodotObject.IsInstanceValid(btn))
        {
            btn.RefreshEnabled();
        }
    }

    /// <summary>
    /// Re-enables the local <see cref="NEndTurnButton"/> after an intercepted <c>EndPlayerTurnAction</c>
    /// transitions the player from their real play phase into the Monster Command phase (or blocks premature end turn).
    /// </summary>
    public static void ResetEndTurnButtonForPhaseTransition(Player player)
    {
        if (!LocalContext.IsMe(player))
            return;

        NEndTurnButton? btn = NCombatRoom.Instance?.Ui?.EndTurnButton;
        if (btn == null || !GodotObject.IsInstanceValid(btn))
            return;

        try
        {
            if (EndTurnButtonSetStateMethod != null && EndTurnButtonStateEnumType != null)
            {
                object enabledState = Enum.ToObject(EndTurnButtonStateEnumType, 0); // State.Enabled
                EndTurnButtonSetStateMethod.Invoke(btn, [enabledState]);
            }

            btn.RefreshEnabled();
            EndTurnButtonStartOrStopPulseMethod?.Invoke(btn, null);
        }
        catch (Exception)
        {
            // Safe no-op in headless/non-visual contexts.
        }
    }

    private static readonly AccessTools.FieldRef<ActModel, RoomSet>? ActRoomsRef =
        AccessTools.FieldRefAccess<ActModel, RoomSet>("_rooms");

    private static readonly FieldInfo? MapPointTypeCountsShopsField =
        AccessTools.Field(typeof(MapPointTypeCounts), "<NumOfShops>k__BackingField");

    /// <summary>
    /// Overrides the read-only <see cref="MapPointTypeCounts.NumOfShops"/> auto-property backing field
    /// on both STS2 v0.111.1 and v0.114.0 when constructing custom-width Act map counts.
    /// </summary>
    public static void SetMapPointShopCount(MapPointTypeCounts counts, int shopCount)
    {
        if (counts is null || MapPointTypeCountsShopsField is null)
            return;

        MapPointTypeCountsShopsField.SetValue(counts, shopCount);
    }

    /// <summary>
    /// Replaces the very next Elite encounter slot in <paramref name="act"/>'s native <see cref="RoomSet"/>
    /// with <typeparamref name="TEncounter"/>. Persists natively through <c>SerializableRoomSet</c>
    /// across Save/Load and is idempotent when invoked for multiple players in a shared event.
    /// </summary>
    public static bool ForceNextEliteEncounter<TEncounter>(ActModel? act)
        where TEncounter : EncounterModel
    {
        if (act == null || ActRoomsRef == null)
            return false;

        RoomSet? rooms = ActRoomsRef(act);
        if (rooms == null)
            return false;

        EncounterModel canonical = ModelDb.Encounter<TEncounter>();
        if (rooms.eliteEncounters.Count == 0)
        {
            rooms.eliteEncounters.Add(canonical);
            rooms.eliteEncountersVisited = 0;
            return true;
        }

        int nextIndex = rooms.eliteEncountersVisited % rooms.eliteEncounters.Count;
        rooms.eliteEncounters[nextIndex] = canonical;
        return true;
    }

    private static void SyncCombatPileButtonCount(NCombatCardPile? pileButton, int exactCount)
    {
        if (pileButton == null || !GodotObject.IsInstanceValid(pileButton))
            return;

        CombatCardPileCurrentCountField?.SetValue(pileButton, exactCount);
        if (CombatCardPileCountLabelField?.GetValue(pileButton) is MegaLabel label &&
            GodotObject.IsInstanceValid(label))
        {
            label.SetTextAutoSize(exactCount.ToString());
        }
    }

#if STS2_V113_1
    public static Control.FocusBehaviorRecursiveEnum MerchantTargetingFocusBehavior =>
        Control.FocusBehaviorRecursiveEnum.Inherited;
#else
    public static Control.FocusBehaviorRecursiveEnum MerchantTargetingFocusBehavior =>
        Control.FocusBehaviorRecursiveEnum.Enabled;
#endif

    public static (NMerchantButton? Button, Control? ScreenContext) GetMerchantButtonAndContext()
    {
        if (NMerchantRoom.Instance is not { } roomNode || !GodotObject.IsInstanceValid(roomNode))
            return (null, null);

        if (roomNode.Inventory is not { IsOpen: false })
            return (null, null);

        NMerchantButton? button = roomNode.MerchantButton;
        return button != null && GodotObject.IsInstanceValid(button)
            ? (button, roomNode)
            : (null, null);
    }

    public static bool HasClosedMerchantTarget() => GetMerchantButtonAndContext().Button != null;

    private static readonly FieldInfo? MerchantEntryPlayerField =
        typeof(MerchantEntry).GetField("_player", BindingFlags.Instance | BindingFlags.NonPublic);

    public static Player? GetMerchantEntryPlayer(MerchantEntry? entry)
    {
        if (entry is null)
            return null;
#if STS2_V113_1
        return entry.Player;
#else
        return MerchantEntryPlayerField?.GetValue(entry) as Player;
#endif
    }

    public static MerchantInventory? GetMerchantInventoryFor(Player? player, MerchantRoom? merchantRoom)
    {
        if (player is null)
            return null;

#if STS2_V113_1
        try
        {
            if (RunManager.Instance?.MerchantSynchronizer is { } sync)
                return sync.GetInventoryFor(player);
        }
        catch (ArgumentOutOfRangeException)
        {
            // Headless probes can instantiate MerchantRoom before MerchantSynchronizer initializes inventories.
        }
        return LocalContext.IsMe(player) ? NMerchantRoom.Instance?.Inventory?.Inventory : null;
#else
        if (merchantRoom != null)
        {
            int slotIndex = player.RunState.GetPlayerSlotIndex(player);
            if ((uint)slotIndex < (uint)merchantRoom.Inventories.Count)
                return merchantRoom.Inventories[slotIndex];
        }
        return LocalContext.IsMe(player) ? NMerchantRoom.Instance?.Inventory?.Inventory : null;
#endif
    }

    public static void PlayMerchantRebateFeedbackAndRefresh(Player owner, MerchantRoom merchantRoom)
    {
        if (LocalContext.IsMe(owner))
        {
            if (GetMerchantInventoryFor(owner, merchantRoom) is { } inventory)
            {
                foreach (MerchantEntry entry in inventory.AllEntries)
                    entry.OnMerchantInventoryUpdated();
            }
        }

        if (TestMode.IsOn || NMerchantRoom.Instance is not { } roomNode || !GodotObject.IsInstanceValid(roomNode))
            return;

        if (roomNode.MerchantButton is { } merchantButton && GodotObject.IsInstanceValid(merchantButton))
        {
            try
            {
                if (NGaseousImpactVfx.Create(merchantButton.GlobalPosition, new Color("f7c442")) is { } splashVfx)
                    merchantButton.GetParent()?.AddChildSafely(splashVfx);
            }
            catch (Exception)
            {
                // PreloadManager may omit the VFX in minimal headless scenes; skip smoothly.
            }

            SfxCmd.Play("event:/sfx/npcs/merchant/merchant_thank_yous");
            LocString line = new("merchant_room", "MERCHANT.things_rebate_potion_thrown.line");
            if (merchantButton.PlayDialogue(line) != null)
                NGame.Instance?.ScreenRumble(ShakeStrength.Weak, ShakeDuration.Short, RumbleStyle.Rumble);
        }
    }

#if STS2_V113_1
    private static readonly FieldInfo? MerchantInventoryPurchaseInFlightField =
        AccessTools.Field(typeof(MerchantInventory), "_purchaseInFlight");
#endif

    public static bool IsChangingRooms(RunManager? runManager) =>
#if STS2_V113_1
        runManager?.IsChangingRooms == true;
#else
        false;
#endif

    public static bool IsPotionUseLocked(RunManager? runManager) =>
#if STS2_V113_1
        runManager?.IsPotionUseLocked == true;
#else
        CombatManager.Instance?.IsStarting == true;
#endif

    public static bool IsMerchantPurchaseInFlight(Player? player, MerchantRoom? merchantRoom = null)
    {
#if STS2_V113_1
        if (player is null || MerchantInventoryPurchaseInFlightField is null)
            return false;

        MerchantInventory? inventory = GetMerchantInventoryFor(player, merchantRoom);
        if (inventory is not null &&
            MerchantInventoryPurchaseInFlightField.GetValue(inventory) is true)
        {
            return true;
        }

        if (LocalContext.IsMe(player) &&
            NMerchantRoom.Instance?.Inventory?.Inventory is { } uiInventory &&
            !ReferenceEquals(uiInventory, inventory) &&
            MerchantInventoryPurchaseInFlightField.GetValue(uiInventory) is true)
        {
            return true;
        }

        return false;
#else
        _ = player;
        _ = merchantRoom;
        return false;
#endif
    }

    public static bool HasActiveLordsParasolPurchase(Player? player)
    {
#if STS2_V113_1
        if (player is null)
            return false;

        foreach (RelicModel relic in player.Relics)
        {
            if (relic is LordsParasol { LastPurchaseEverythingTask: { IsCompleted: false } })
                return true;
        }

        return false;
#else
        _ = player;
        return false;
#endif
    }
}
