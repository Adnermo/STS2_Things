using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using System.Threading.Tasks;
using Godot;
using HarmonyLib;
using MegaCrit.Sts2.Core.Combat;
using MegaCrit.Sts2.Core.Combat.History;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Context;
using MegaCrit.Sts2.Core.ControllerInput;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.Entities.Creatures;
using MegaCrit.Sts2.Core.Entities.Players;
using MegaCrit.Sts2.Core.GameActions;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.Helpers;
using MegaCrit.Sts2.Core.Helpers.Models;
using MegaCrit.Sts2.Core.Hooks;
using MegaCrit.Sts2.Core.HoverTips;
using MegaCrit.Sts2.Core.Localization;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Models.Cards;
using MegaCrit.Sts2.Core.Models.Powers;
using MegaCrit.Sts2.Core.Models.Relics;
using MegaCrit.Sts2.Core.Nodes.Combat;
using MegaCrit.Sts2.Core.Nodes.CommonUi;
using MegaCrit.Sts2.Core.Nodes.HoverTips;
using MegaCrit.Sts2.Core.Nodes.Rooms;
using MegaCrit.Sts2.Core.Nodes.Vfx;
using MegaCrit.Sts2.Core.Runs;
using MegaCrit.Sts2.Core.ValueProps;
using MegaCrit.Sts2.addons.mega_text;
using STS2_Things.Cards;
using STS2_Things.Config;
using STS2_Things.Monsters;
using STS2_Things.Platform;
using STS2_Things.Powers;

namespace STS2_Things.Hooks;

/// <summary>
/// Scoped Harmony hooks for the Act 3 Elite 「我（瓦库之余孽）」 (Me (Remnant of Vakuu)):
/// - Two-phase player turn transition: first <see cref="EndPlayerTurnAction"/> (or <see cref="VoidForm"/>)
///   switches from the player's own real deck into the Monster Command deck; the second ends the turn.
/// - Context-aware <see cref="NEndTurnButton"/> label/tooltip ("操控鬼手 / Command Hand" in Phase 1,
///   mandatory Monster Energy spending lock in Phase 2).
/// - Universal Phase 2 player relic/power/history isolation for Monster Command cards and Monster Energy:
///   - Core card &amp; play hooks: <c>Hook.BeforeCardPlayed</c>, <c>AfterCardPlayed</c>, <c>AfterCardExhausted</c>,
///     <c>AfterCardDrawn</c>, <c>AfterCardDiscarded</c>, <c>ModifyCardPlayCount</c>, <c>ShouldPlay</c>,
///     <c>ModifyCardPlayResultLocation</c>, <c>AfterShuffle</c>, <c>AfterHandEmptied</c>, plus <see cref="GremlinHorn.AfterDeath"/>.
///   - Energy &amp; cost isolation: <c>Hook.AfterEnergySpent</c>, <c>Hook.ModifyEnergyCostInCombat</c>,
///     <c>CardCostHelper.TryModifyEnergyCostWithHooks</c> / <c>TryModifyStarCostWithHooks</c>,
///     <c>Hook.ModifyEnergyGain</c> (exempting scoped command-card Monster Energy gains), and
///     <c>PlayerCmd.GainEnergy</c> redirection into <c>_stashedPlayerEnergy</c> for external gains during Phase 2.
///   - <see cref="CombatHistory"/> isolation: <c>CardPlayStarted</c>, <c>CardPlayFinished</c>, <c>CardDrawn</c>,
///     <c>CardDiscarded</c>, <c>CardExhausted</c>, <c>CardGenerated</c>, <c>CardAfflicted</c>, and <c>EnergySpent</c>.
///   - Defense-in-depth hooks: <c>AfterCardChangedPiles</c>, <c>AfterCardEnteredCombat</c>,
///     <c>AfterCardGeneratedForCombat</c>, <c>BeforeCardAutoPlayed</c>, <c>ShouldAfflict</c>,
///     <c>ModifyKeywordsInCombat</c>, <c>ModifyStarCost</c>, <c>ShouldPayExcessEnergyCostWithStars</c>,
///     <c>ModifyShuffleOrder</c>, and <c>ModifyXValue</c>.
///   - Direct compatibility exemptions (<see cref="ConfusedPower"/>, <see cref="VelvetChoker"/>,
///     <see cref="CorruptionPower"/>, <see cref="BurningSticks"/>).
/// - Self+ally targeting permission for <see cref="ThingsVakuuFeedVakuu"/> and <see cref="ThingsVakuuLendEnergy"/> in multiplayer.
/// - Pre-turn-end real pile restoration before <c>Hook.AfterAutoPostPlayPhaseEntered</c>.
/// - Unscaled Instinctive Backlash <c>Hook.ModifyDamageInternal</c> filter (preserves <see cref="ValueProp.Move"/>
///   for Osty / defensive attack-interception powers while stripping Additive &amp; Multiplicative modifiers and retaining Cap).
/// </summary>
internal static class VakuuRemnantPatches
{
    private static readonly FieldInfo? EndTurnCombatStateField =
        AccessTools.Field(typeof(NEndTurnButton), "_combatState");

    private static readonly FieldInfo? EndTurnImageField =
        AccessTools.Field(typeof(NEndTurnButton), "_image");

    private static readonly FieldInfo? EndTurnLabelField =
        AccessTools.Field(typeof(NEndTurnButton), "_label");

    private static readonly FieldInfo? EndTurnCombatUiField =
        AccessTools.Field(typeof(NEndTurnButton), "_combatUi");

    private static readonly FieldInfo? EndTurnHoverTweenField =
        AccessTools.Field(typeof(NEndTurnButton), "_hoverTween");

    private static readonly FieldInfo? EndTurnVisualsField =
        AccessTools.Field(typeof(NEndTurnButton), "_visuals");

    private static readonly FieldInfo? EndTurnHsvField =
        AccessTools.Field(typeof(NEndTurnButton), "_hsv");

    private static readonly StringName EndTurnShaderVParam = new("v");

    private static readonly FieldInfo? EndTurnActionPlayerField =
        AccessTools.Field(typeof(EndPlayerTurnAction), "_player");

    private static readonly FieldInfo? EndTurnActionTurnNumberField =
        AccessTools.Field(typeof(EndPlayerTurnAction), "_turnNumber");

    private static readonly FieldInfo? HandCurrentCardPlayField =
        AccessTools.Field(typeof(NPlayerHand), "_currentCardPlay");

    private static readonly Vector2 LockedHoverTipOffset = new(-76f, -302f);

    private static readonly object VoidFormLock = new();
    private static readonly Dictionary<ulong, int> VoidFormSuppressRefCounts = new();
    private static readonly HashSet<ulong> VoidFormInterceptedEndTurn = new();

    private static Player? GetLocalPlayerFromEndTurnButton(NEndTurnButton button)
    {
        if (EndTurnCombatStateField?.GetValue(button) is CombatState state)
            return LocalContext.GetMe(state);

        CombatState? fallback = CombatManager.Instance.DebugOnlyGetState();
        return fallback != null ? LocalContext.GetMe(fallback) : null;
    }

    private static string ResolveEnterMonsterPhaseLabel()
    {
        try
        {
            if (LocManager.Instance != null && LocString.Exists("powers", "THINGS_VAKUU_PROXY_POWER.enterMonsterPhaseBtn"))
            {
                string text = new LocString("powers", "THINGS_VAKUU_PROXY_POWER.enterMonsterPhaseBtn").GetFormattedText();
                if (!string.IsNullOrWhiteSpace(text))
                    return text;
            }
        }
        catch (Exception)
        {
            // Fall back cleanly if localization tables are unavailable.
        }

        return LocManager.Instance?.Language is "zhs" or "zht" ? "操控鬼手" : "Command Hand";
    }

    private static string ResolveVanillaEndTurnLabel(Player player)
    {
        try
        {
            LocString loc = new("gameplay_ui", "END_TURN_BUTTON");
            loc.Add("turnNumber", player.PlayerCombatState?.TurnNumber ?? 1);
            string text = loc.GetFormattedText();
            if (!string.IsNullOrWhiteSpace(text))
                return text;
        }
        catch (Exception)
        {
            // Fall back cleanly if localization tables are unavailable.
        }

        return LocManager.Instance?.Language is "zhs" or "zht" ? "结束回合" : "End Turn";
    }

    private static void ShowEndTurnLockedFeedback(NEndTurnButton button, Player player)
    {
        if (EndTurnCombatUiField?.GetValue(button) is NCombatUi ui &&
            GodotObject.IsInstanceValid(ui) &&
            ui.Hand != null &&
            GodotObject.IsInstanceValid(ui.Hand))
        {
            ui.Hand.FlashPlayableHolders();
        }

        try
        {
            NCombatRoom? room = NCombatRoom.Instance;
            if (room != null && GodotObject.IsInstanceValid(room))
            {
                string hint = new LocString("powers", "THINGS_VAKUU_PROXY_POWER.endTurnLockedHint").GetFormattedText();
                NThoughtBubbleVfx? bubble = NThoughtBubbleVfx.Create(hint, player.Creature, 1.5);
                if (bubble != null)
                {
                    room.CombatVfxContainer.AddChildSafely(bubble);
                }
            }
        }
        catch (Exception)
        {
            // Ignore VFX failures in headless/non-visual contexts.
        }
    }

    private static void ResetVoidFormTransitionState()
    {
        lock (VoidFormLock)
        {
            VoidFormSuppressRefCounts.Clear();
            VoidFormInterceptedEndTurn.Clear();
        }
    }

    private static bool IsVoidFormSuppressActive(ulong netId)
    {
        lock (VoidFormLock)
        {
            return VoidFormSuppressRefCounts.TryGetValue(netId, out int count) && count > 0;
        }
    }

    [HarmonyPatch(typeof(CombatManager), nameof(CombatManager.Reset))]
    private static class CombatResetCleanupPatch
    {
        private static void Postfix()
        {
            ResetVoidFormTransitionState();
            ThingsVakuuProxyPower.ResetCommandEnergyGainScopes();
        }
    }

    [HarmonyPatch(typeof(NEndTurnButton), "CanTurnBeEnded", MethodType.Getter)]
    private static class EndTurnButtonCanTurnBeEndedPatch
    {
        private static void Postfix(NEndTurnButton __instance, ref bool __result)
        {
            if (!__result)
                return;

            Player? localPlayer = GetLocalPlayerFromEndTurnButton(__instance);
            if (ThingsVakuuProxyPower.IsMonsterPhaseBlockingEndTurn(localPlayer))
            {
                __result = false;
            }
        }
    }

    [HarmonyPatch(typeof(NEndTurnButton), nameof(NEndTurnButton.RefreshEnabled))]
    private static class EndTurnButtonRefreshVisualPatch
    {
        private static void Postfix(NEndTurnButton __instance)
        {
            if (!GodotObject.IsInstanceValid(__instance))
                return;

            Player? localPlayer = GetLocalPlayerFromEndTurnButton(__instance);
            if (localPlayer == null)
                return;

            bool needsMonsterPhase = ThingsVakuuProxyPower.NeedsMonsterPhaseTransition(localPlayer);
            bool isBlocked = ThingsVakuuProxyPower.IsMonsterPhaseBlockingEndTurn(localPlayer);

            if (EndTurnLabelField?.GetValue(__instance) is MegaLabel label && GodotObject.IsInstanceValid(label))
            {
                if (!CombatManager.Instance.IsPlayerReadyToEndTurn(localPlayer))
                {
                    if (needsMonsterPhase)
                    {
                        label.SetTextAutoSize(ResolveEnterMonsterPhaseLabel());
                    }
                    else if (ThingsVakuuProxyPower.IsVakuuRemnantCombatActive())
                    {
                        label.SetTextAutoSize(ResolveVanillaEndTurnLabel(localPlayer));
                    }
                }

                if (EndTurnImageField?.GetValue(__instance) is TextureRect image && GodotObject.IsInstanceValid(image))
                {
                    if (isBlocked)
                    {
                        image.Modulate = StsColors.gray;
                        label.Modulate = StsColors.gray;
                    }
                    else if (__instance.IsEnabled)
                    {
                        image.Modulate = Colors.White;
                        label.Modulate = StsColors.cream;
                    }
                }
            }
        }
    }

    [HarmonyPatch(typeof(NEndTurnButton), "OnCombatStateChanged")]
    private static class EndTurnButtonCombatStateSyncPatch
    {
        private static void Postfix(NEndTurnButton __instance)
        {
            if (GodotObject.IsInstanceValid(__instance) && ThingsVakuuProxyPower.IsVakuuRemnantCombatActive())
            {
                __instance.RefreshEnabled();
            }
        }
    }

    [HarmonyPatch(typeof(NEndTurnButton), "OnFocus")]
    private static class EndTurnButtonFocusTooltipPatch
    {
        private static void Postfix(NEndTurnButton __instance)
        {
            if (!GodotObject.IsInstanceValid(__instance))
                return;

            Player? localPlayer = GetLocalPlayerFromEndTurnButton(__instance);
            if (localPlayer == null)
                return;

            if (ThingsVakuuProxyPower.NeedsMonsterPhaseTransition(localPlayer))
            {
                NHoverTipSet.Remove(__instance);
                LocString title = LocString.Exists("powers", "THINGS_VAKUU_PROXY_POWER.enterMonsterPhaseTipTitle")
                    ? new LocString("powers", "THINGS_VAKUU_PROXY_POWER.enterMonsterPhaseTipTitle")
                    : new LocString("static_hover_tips", "END_TURN.title");
                string hotkey = ThingsModConfig.IsMobileModeEnabled
                    ? "None"
                    : NInputManager.Instance?.GetCurrentHotkey(MegaInput.endTurn).ToString() ?? "None";
                title.Add("Hotkey", hotkey);
                LocString desc = LocString.Exists("powers", "THINGS_VAKUU_PROXY_POWER.enterMonsterPhaseHint")
                    ? new LocString("powers", "THINGS_VAKUU_PROXY_POWER.enterMonsterPhaseHint")
                    : new LocString("static_hover_tips", "END_TURN.description");
                NHoverTipSet.CreateAndShow(__instance, new HoverTip(title, desc))
                    ?.SetGlobalPosition(__instance.GlobalPosition + LockedHoverTipOffset);
                return;
            }

            if (!ThingsVakuuProxyPower.IsMonsterPhaseBlockingEndTurn(localPlayer))
                return;

            if (EndTurnLabelField?.GetValue(__instance) is MegaLabel label && GodotObject.IsInstanceValid(label))
            {
                label.Modulate = StsColors.red;
            }

            NHoverTipSet.Remove(__instance);
            LocString lockedTitle = new("static_hover_tips", "END_TURN.title");
            string lockedHotkey = ThingsModConfig.IsMobileModeEnabled
                ? "None"
                : NInputManager.Instance?.GetCurrentHotkey(MegaInput.endTurn).ToString() ?? "None";
            lockedTitle.Add("Hotkey", lockedHotkey);
            LocString lockedDesc = new("powers", "THINGS_VAKUU_PROXY_POWER.endTurnLockedHint");
            NHoverTipSet.CreateAndShow(__instance, new HoverTip(lockedTitle, lockedDesc))
                ?.SetGlobalPosition(__instance.GlobalPosition + LockedHoverTipOffset);
        }
    }

    [HarmonyPatch(typeof(NEndTurnButton), "OnUnfocus")]
    private static class EndTurnButtonUnfocusVisualPatch
    {
        private static void Postfix(NEndTurnButton __instance)
        {
            if (!GodotObject.IsInstanceValid(__instance))
                return;

            Player? localPlayer = GetLocalPlayerFromEndTurnButton(__instance);
            if (!ThingsVakuuProxyPower.IsMonsterPhaseBlockingEndTurn(localPlayer))
                return;

            if (EndTurnHoverTweenField?.GetValue(__instance) is Tween oldTween &&
                GodotObject.IsInstanceValid(oldTween))
            {
                oldTween.Kill();
            }

            Tween newTween = __instance.CreateTween().SetParallel();
            if (EndTurnHsvField?.GetValue(__instance) is ShaderMaterial hsv &&
                GodotObject.IsInstanceValid(hsv))
            {
                newTween.TweenMethod(
                    Callable.From<float>(v =>
                    {
                        if (GodotObject.IsInstanceValid(hsv))
                            hsv.SetShaderParameter(EndTurnShaderVParam, v);
                    }),
                    hsv.GetShaderParameter(EndTurnShaderVParam),
                    1f,
                    0.5).SetEase(Tween.EaseType.Out).SetTrans(Tween.TransitionType.Expo);
            }

            if (EndTurnVisualsField?.GetValue(__instance) is Control visuals &&
                GodotObject.IsInstanceValid(visuals))
            {
                newTween.TweenProperty(visuals, "position", Vector2.Zero, 0.5)
                    .SetEase(Tween.EaseType.Out).SetTrans(Tween.TransitionType.Expo);
            }

            if (EndTurnLabelField?.GetValue(__instance) is MegaLabel label &&
                GodotObject.IsInstanceValid(label))
            {
                newTween.TweenProperty(label, "modulate", StsColors.gray, 0.5)
                    .SetEase(Tween.EaseType.Out).SetTrans(Tween.TransitionType.Expo);
            }

            if (EndTurnImageField?.GetValue(__instance) is TextureRect image &&
                GodotObject.IsInstanceValid(image))
            {
                image.Modulate = StsColors.gray;
            }

            EndTurnHoverTweenField?.SetValue(__instance, newTween);
        }
    }

    [HarmonyPatch(typeof(NEndTurnButton), "OnRelease")]
    private static class EndTurnButtonReleaseBlockPatch
    {
        private static bool Prefix(NEndTurnButton __instance)
        {
            if (ThingsModConfig.IsMobileModeEnabled && GodotObject.IsInstanceValid(__instance))
            {
                NHoverTipSet.Remove(__instance);
            }

            Player? localPlayer = GetLocalPlayerFromEndTurnButton(__instance);
            if (localPlayer != null && ThingsVakuuProxyPower.IsMonsterPhaseBlockingEndTurn(localPlayer))
            {
                ShowEndTurnLockedFeedback(__instance, localPlayer);
                return false;
            }

            return true;
        }
    }

    [HarmonyPatch(typeof(NEndTurnButton), nameof(NEndTurnButton.CallReleaseLogic))]
    private static class EndTurnButtonCallReleaseBlockPatch
    {
        private static bool Prefix(NEndTurnButton __instance)
        {
            if (ThingsModConfig.IsMobileModeEnabled && GodotObject.IsInstanceValid(__instance))
            {
                NHoverTipSet.Remove(__instance);
            }

            Player? localPlayer = GetLocalPlayerFromEndTurnButton(__instance);
            if (localPlayer != null && ThingsVakuuProxyPower.IsMonsterPhaseBlockingEndTurn(localPlayer))
            {
                ShowEndTurnLockedFeedback(__instance, localPlayer);
                return false;
            }

            return true;
        }
    }

    [HarmonyPatch(typeof(EndPlayerTurnAction), "ExecuteAction")]
    private static class EndPlayerTurnActionGuardPatch
    {
        private static bool Prefix(EndPlayerTurnAction __instance, ref Task __result)
        {
            if (EndTurnActionPlayerField?.GetValue(__instance) is not Player player)
                return true;

            if (EndTurnActionTurnNumberField?.GetValue(__instance) is int actionTurnNumber &&
                player.PlayerCombatState is { } pcs &&
                pcs.TurnNumber != actionTurnNumber)
            {
                return true;
            }

            if (ThingsVakuuProxyPower.NeedsMonsterPhaseTransition(player) &&
                player.Creature.GetPower<ThingsVakuuProxyPower>() is { } proxy)
            {
                PlayerChoiceContext choiceContext = new GameActionPlayerChoiceContext(__instance);
                __result = proxy.EnterMonsterPhaseAsync(choiceContext, player);
                return false;
            }

            if (ThingsVakuuProxyPower.IsMonsterPhaseBlockingEndTurn(player))
            {
                Sts2VersionSeam.ResetEndTurnButtonForPhaseTransition(player);
                __result = Task.CompletedTask;
                return false;
            }

            return true;
        }
    }

    [HarmonyPatch(typeof(PlayerCmd), nameof(PlayerCmd.EndTurn))]
    private static class VoidFormSuppressDirectEndTurnPatch
    {
        private static bool Prefix(Player player, bool canBackOut)
        {
            if (!canBackOut &&
                player != null &&
                IsVoidFormSuppressActive(player.NetId) &&
                ThingsVakuuProxyPower.NeedsMonsterPhaseTransition(player))
            {
                lock (VoidFormLock)
                {
                    VoidFormInterceptedEndTurn.Add(player.NetId);
                }

                return false;
            }

            return true;
        }
    }

    [HarmonyPatch(typeof(VoidForm), "OnPlay")]
    private static class VoidFormEnterMonsterPhasePatch
    {
        private static void Prefix(VoidForm __instance, out ulong? __state)
        {
            __state = null;
            Player? owner = __instance.Owner;
            if (owner == null || !ThingsVakuuProxyPower.NeedsMonsterPhaseTransition(owner))
                return;

            lock (VoidFormLock)
            {
                VoidFormSuppressRefCounts.TryGetValue(owner.NetId, out int count);
                VoidFormSuppressRefCounts[owner.NetId] = count + 1;
                VoidFormInterceptedEndTurn.Remove(owner.NetId);
            }

            __state = owner.NetId;
        }

        private static void Postfix(VoidForm __instance, PlayerChoiceContext choiceContext, ref ulong? __state, ref Task __result)
        {
            if (__state is not { } netId)
                return;

            if (__instance.Owner is not { } owner || __result == null)
            {
                DecrementVoidFormSuppress(netId);
                __state = null;
                return;
            }

            __result = CompleteVoidFormTransitionAsync(__result, owner, netId, choiceContext);
            __state = null;
        }

        [HarmonyFinalizer]
        private static void Finalizer(ulong? __state, Exception? __exception)
        {
            if (__exception != null && __state is { } netId)
            {
                DecrementVoidFormSuppress(netId);
            }
        }

        private static bool DecrementVoidFormSuppress(ulong netId)
        {
            lock (VoidFormLock)
            {
                if (VoidFormSuppressRefCounts.TryGetValue(netId, out int count))
                {
                    if (count <= 1)
                        VoidFormSuppressRefCounts.Remove(netId);
                    else
                        VoidFormSuppressRefCounts[netId] = count - 1;
                }

                return VoidFormInterceptedEndTurn.Remove(netId);
            }
        }

        private static async Task CompleteVoidFormTransitionAsync(Task originalTask, Player owner, ulong netId, PlayerChoiceContext choiceContext)
        {
            bool intercepted;
            try
            {
                await originalTask;
            }
            finally
            {
                intercepted = DecrementVoidFormSuppress(netId);
            }

            if (intercepted &&
                ThingsVakuuProxyPower.NeedsMonsterPhaseTransition(owner) &&
                owner.Creature.GetPower<ThingsVakuuProxyPower>() is { } proxy)
            {
                await proxy.EnterMonsterPhaseAsync(choiceContext, owner);
            }
        }
    }

    [HarmonyPatch(typeof(ConfusedPower), nameof(ConfusedPower.AfterCardDrawn))]
    private static class ConfusedPowerExemptCommandCardsPatch
    {
        private static bool Prefix(CardModel card, ref Task __result)
        {
            if (card is ThingsVakuuCommandCard)
            {
                __result = Task.CompletedTask;
                return false;
            }

            return true;
        }
    }

    [HarmonyPatch(typeof(VelvetChoker), nameof(VelvetChoker.ShouldPlay))]
    private static class VelvetChokerExemptCommandCardsShouldPlayPatch
    {
        private static bool Prefix(CardModel card, ref bool __result)
        {
            if (card is ThingsVakuuCommandCard)
            {
                __result = true;
                return false;
            }

            return true;
        }
    }

#if STS2_V113_1
    [HarmonyPatch(typeof(VelvetChoker), "GetCardsPlayedThisTurn")]
    private static class VelvetChokerExemptCommandCardsCountPatch
    {
        private static bool Prefix(VelvetChoker __instance, ref int __result)
        {
            if (!ThingsVakuuProxyPower.IsVakuuRemnantCombatActive())
                return true;

            if (!CombatManager.Instance.IsInProgress || __instance.Owner?.Creature.CombatState is not { } combatState)
            {
                __result = 0;
                return false;
            }

            __result = CombatManager.Instance.History.CardPlaysStarted.Count(e =>
                e.HappenedThisTurn(combatState) &&
                e.CardPlay.Player == __instance.Owner &&
                e.CardPlay.Card is not ThingsVakuuCommandCard);
            return false;
        }
    }
#else
    [HarmonyPatch(typeof(VelvetChoker), nameof(VelvetChoker.AfterCardPlayed))]
    private static class VelvetChokerExemptCommandCardsAfterPlayPatch
    {
        private static bool Prefix(CardPlay cardPlay, ref Task __result)
        {
            if (cardPlay.Card is ThingsVakuuCommandCard)
            {
                __result = Task.CompletedTask;
                return false;
            }

            return true;
        }
    }
#endif

    [HarmonyPatch(typeof(CorruptionPower), nameof(CorruptionPower.TryModifyEnergyCostInCombatLate))]
    private static class CorruptionExemptCommandCardCostPatch
    {
        private static bool Prefix(CardModel card, decimal originalCost, ref decimal modifiedCost, ref bool __result)
        {
            if (card is ThingsVakuuCommandCard)
            {
                modifiedCost = originalCost;
                __result = false;
                return false;
            }

            return true;
        }
    }

    [HarmonyPatch(typeof(CorruptionPower), nameof(CorruptionPower.ModifyCardPlayResultLocation))]
    private static class CorruptionExemptCommandCardExhaustPatch
    {
        private static bool Prefix(CardModel card, CardLocation location, ref CardLocation __result)
        {
            if (card is ThingsVakuuCommandCard)
            {
                __result = location;
                return false;
            }

            return true;
        }
    }

    [HarmonyPatch(typeof(NTargetManager), "AllowedToTargetCreature")]
    private static class FeedVakuuSelfAndAllyTargetingPatch
    {
        private static void Postfix(Creature creature, ref bool __result)
        {
            NPlayerHand? hand = NPlayerHand.Instance;
            if (hand == null || !GodotObject.IsInstanceValid(hand))
                return;

            if (HandCurrentCardPlayField?.GetValue(hand) is not NCardPlay cardPlay ||
                !GodotObject.IsInstanceValid(cardPlay))
                return;

            CardModel? card = cardPlay.Holder?.CardModel;
            if (!__result)
            {
                if (creature.IsPlayer && !creature.IsDead && card is ThingsVakuuFeedVakuu or ThingsVakuuLendEnergy)
                {
                    __result = true;
                }

                return;
            }

            // In multiplayer fallback targeting (own hand dead), prevent aiming enemy-targeted
            // command cards at a surrendered/stunned Ghost Hand when controllable hands exist.
            if (creature.Side == CombatSide.Enemy &&
                creature.Monster is ThingsVakuuRemnant targetHand &&
                targetHand.IsControlSkippedThisTurn &&
                card is ThingsVakuuCommandCard cmdCard &&
                cmdCard.TargetType == TargetType.AnyEnemy)
            {
                __result = false;
            }
        }
    }

    [HarmonyPatch(typeof(Hook), nameof(Hook.AfterAutoPostPlayPhaseEntered))]
    private static class RestoreVakuuPilesBeforeAutoPostPlayPatch
    {
        private static void Prefix(Player? player)
        {
            if (player == null)
                return;

            if (player.Creature.GetPower<ThingsVakuuProxyPower>() is { IsInMonsterPhase: true } proxy)
            {
                proxy.ExitMonsterPhaseAndRestoreVakuuPiles(player);
            }
        }
    }

    [HarmonyPatch(typeof(BurningSticks), nameof(BurningSticks.AfterCardExhausted))]
    private static class BurningSticksExemptCommandCardsPatch
    {
        private static bool Prefix(CardModel card, ref Task __result)
        {
            if (card is ThingsVakuuCommandCard)
            {
                __result = Task.CompletedTask;
                return false;
            }

            return true;
        }
    }

    [HarmonyPatch(typeof(Hook), nameof(Hook.BeforeCardPlayed))]
    private static class IsolateCommandCardsBeforeCardPlayedPatch
    {
        private static bool Prefix(CardPlay cardPlay, ref Task __result)
        {
            if (cardPlay.Card is ThingsVakuuCommandCard)
            {
                __result = Task.CompletedTask;
                return false;
            }

            return true;
        }
    }

    [HarmonyPatch(typeof(Hook), nameof(Hook.AfterCardPlayed))]
    private static class IsolateCommandCardsAfterCardPlayedPatch
    {
        private static bool Prefix(CardPlay cardPlay, ref Task __result)
        {
            if (cardPlay.Card is ThingsVakuuCommandCard)
            {
                __result = Task.CompletedTask;
                return false;
            }

            return true;
        }
    }

    [HarmonyPatch(typeof(Hook), nameof(Hook.AfterCardExhausted))]
    private static class IsolateCommandCardsAfterCardExhaustedPatch
    {
        private static bool Prefix(CardModel card, ref Task __result)
        {
            if (card is ThingsVakuuCommandCard)
            {
                __result = Task.CompletedTask;
                return false;
            }

            return true;
        }
    }

    [HarmonyPatch(typeof(Hook), nameof(Hook.AfterCardDrawn))]
    private static class IsolateCommandCardsAfterCardDrawnPatch
    {
        private static bool Prefix(CardModel card, ref Task __result)
        {
            if (card is ThingsVakuuCommandCard)
            {
                __result = Task.CompletedTask;
                return false;
            }

            return true;
        }
    }

    [HarmonyPatch(typeof(Hook), nameof(Hook.ModifyCardPlayCount))]
    private static class IsolateCommandCardsModifyCardPlayCountPatch
    {
        private static bool Prefix(
            CardModel card,
            int playCount,
            ref List<AbstractModel> modifyingModels,
            ref int __result)
        {
            if (card is ThingsVakuuCommandCard)
            {
                modifyingModels = new List<AbstractModel>();
                __result = playCount;
                return false;
            }

            return true;
        }
    }

    // P0: Prevent OrbitPower (and any energy-spent listener) from counting Monster Energy spent during Phase 2.
    [HarmonyPatch(typeof(Hook), nameof(Hook.AfterEnergySpent))]
    private static class IsolateCommandCardsAfterEnergySpentPatch
    {
        private static bool Prefix(CardModel card, ref Task __result)
        {
            if (card is ThingsVakuuCommandCard || ThingsVakuuProxyPower.IsPlayerInMonsterPhase(card?.Owner))
            {
                __result = Task.CompletedTask;
                return false;
            }

            return true;
        }
    }

    // P0: Keep command card energy costs immune to player powers/relics (BorrowedTime, FreeAttack, VoidForm, Corruption, etc.).
    [HarmonyPatch(typeof(Hook), nameof(Hook.ModifyEnergyCostInCombat))]
    private static class IsolateCommandCardsModifyEnergyCostPatch
    {
        private static bool Prefix(CardModel card, decimal originalCost, ref decimal __result)
        {
            if (card is ThingsVakuuCommandCard)
            {
                __result = originalCost;
                return false;
            }

            return true;
        }
    }

    // P0: Keep UI energy/star cost coloring unmodified for command cards.
    [HarmonyPatch(typeof(CardCostHelper), "TryModifyEnergyCostWithHooks")]
    private static class IsolateCommandCardsEnergyCostColorPatch
    {
        private static bool Prefix(CardModel card, ref decimal hookModifiedCost, ref bool __result)
        {
            if (card is ThingsVakuuCommandCard)
            {
                hookModifiedCost = card.EnergyCost.GetWithModifiers(CostModifiers.None);
                __result = false;
                return false;
            }

            return true;
        }
    }

    [HarmonyPatch(typeof(CardCostHelper), "TryModifyStarCostWithHooks")]
    private static class IsolateCommandCardsStarCostColorPatch
    {
        private static bool Prefix(CardModel card, ref decimal hookModifiedCost, ref bool __result)
        {
            if (card is ThingsVakuuCommandCard)
            {
                hookModifiedCost = card.BaseStarCost;
                __result = false;
                return false;
            }

            return true;
        }
    }

    // P0: Prevent player card-play blockers (Encore, Sloth, VelvetChoker, Normality, etc.) from locking out command cards.
    [HarmonyPatch(typeof(Hook), nameof(Hook.ShouldPlay))]
    private static class IsolateCommandCardsShouldPlayPatch
    {
        private static bool Prefix(CardModel card, ref AbstractModel? preventer, ref bool __result)
        {
            if (card is ThingsVakuuCommandCard)
            {
                preventer = null;
                __result = true;
                return false;
            }

            return true;
        }
    }

    // P1: Protect legitimate command-card Monster Energy gains from NoEnergyGainPower and similar modifiers.
    [HarmonyPatch(typeof(Hook), nameof(Hook.ModifyEnergyGain))]
    private static class IsolateCommandEnergyGainModifyPatch
    {
        private static bool Prefix(
            Player player,
            decimal originalAmount,
            ref IEnumerable<AbstractModel> modifiers,
            ref decimal __result)
        {
            if (ThingsVakuuProxyPower.IsInCommandEnergyGainScope(player))
            {
                modifiers = Array.Empty<AbstractModel>();
                __result = originalAmount;
                return false;
            }

            return true;
        }
    }

    // P1: Redirect external Phase 2 PlayerCmd.GainEnergy into _stashedPlayerEnergy instead of inflating Monster Energy.
    [HarmonyPatch(typeof(PlayerCmd), nameof(PlayerCmd.GainEnergy))]
    private static class RedirectExternalEnergyGainInMonsterPhasePatch
    {
        private static bool Prefix(decimal amount, Player player, ref Task __result)
        {
            if (player == null ||
                !ThingsVakuuProxyPower.IsPlayerInMonsterPhase(player) ||
                ThingsVakuuProxyPower.IsInCommandEnergyGainScope(player))
            {
                return true;
            }

            if (amount <= 0m || CombatManager.Instance.IsEnding)
            {
                __result = Task.CompletedTask;
                return false;
            }

            __result = RedirectExternalEnergyGainAsync(amount, player);
            return false;
        }

        private static async Task RedirectExternalEnergyGainAsync(decimal amount, Player player)
        {
            ICombatState? combatState = player.Creature.CombatState;
            if (combatState == null)
                return;

            decimal finalAmount = Hook.ModifyEnergyGain(combatState, player, amount, out IEnumerable<AbstractModel> modifiers);
            await Hook.AfterModifyingEnergyGain(combatState, modifiers);
            if (finalAmount <= 0m || CombatManager.Instance.IsEnding)
                return;

            if (player.Creature.GetPower<ThingsVakuuProxyPower>() is { IsInMonsterPhase: true } proxy)
            {
                int stashedDelta = (int)Math.Clamp(finalAmount, 0m, 999999999m);
                if (stashedDelta > 0)
                {
                    proxy.AddStashedPlayerEnergy(stashedDelta);
                }
            }
            else if (player.PlayerCombatState is { } pcs)
            {
                SfxCmd.Play("event:/sfx/ui/gain_energy");
                pcs.GainEnergy(finalAmount);
            }
        }
    }

    // P1: Prevent GremlinHorn from drawing extra Monster Command cards when an enemy dies during Phase 2.
    [HarmonyPatch(typeof(GremlinHorn), nameof(GremlinHorn.AfterDeath))]
    private static class GremlinHornExemptMonsterPhasePatch
    {
        private static bool Prefix(GremlinHorn __instance, ref Task __result)
        {
            if (ThingsVakuuProxyPower.IsPlayerInMonsterPhase(__instance.Owner))
            {
                __result = Task.CompletedTask;
                return false;
            }

            return true;
        }
    }

    // P1: Keep command card play destination immune to Rebound, Nostalgia, Feral, Corruption, etc.
    [HarmonyPatch(typeof(Hook), nameof(Hook.ModifyCardPlayResultLocation))]
    private static class IsolateCommandCardsModifyResultLocationPatch
    {
        private static bool Prefix(
            CardModel card,
            CardLocation cardLocation,
            ref IEnumerable<AbstractModel> modifiers,
            ref CardLocation __result)
        {
            if (card is ThingsVakuuCommandCard)
            {
                modifiers = Array.Empty<AbstractModel>();
                __result = cardLocation;
                return false;
            }

            return true;
        }
    }

    // P1: Prevent shuffle, empty-hand, and discard listeners from firing on Phase 2 command deck churn.
    [HarmonyPatch(typeof(Hook), nameof(Hook.AfterShuffle))]
    private static class IsolateMonsterPhaseAfterShufflePatch
    {
        private static bool Prefix(Player shuffler, ref Task __result)
        {
            if (ThingsVakuuProxyPower.IsPlayerInMonsterPhase(shuffler))
            {
                __result = Task.CompletedTask;
                return false;
            }

            return true;
        }
    }

    [HarmonyPatch(typeof(Hook), nameof(Hook.AfterHandEmptied))]
    private static class IsolateMonsterPhaseAfterHandEmptiedPatch
    {
        private static bool Prefix(Player player, ref Task __result)
        {
            if (ThingsVakuuProxyPower.IsPlayerInMonsterPhase(player))
            {
                __result = Task.CompletedTask;
                return false;
            }

            return true;
        }
    }

    [HarmonyPatch(typeof(Hook), nameof(Hook.AfterCardDiscarded))]
    private static class IsolateCommandCardsAfterCardDiscardedPatch
    {
        private static bool Prefix(CardModel card, ref Task __result)
        {
            if (card is ThingsVakuuCommandCard)
            {
                __result = Task.CompletedTask;
                return false;
            }

            return true;
        }
    }

    // P1: CombatHistory isolation so HistoryCourse, RippleBasin, PaelsEye, GoldAxe, Finisher, etc. ignore Phase 2.
    [HarmonyPatch(typeof(CombatHistory), nameof(CombatHistory.CardPlayStarted))]
    private static class IsolateHistoryCardPlayStartedPatch
    {
        private static bool Prefix(CardPlay cardPlay) =>
            cardPlay.Card is not ThingsVakuuCommandCard;
    }

    [HarmonyPatch(typeof(CombatHistory), nameof(CombatHistory.CardPlayFinished))]
    private static class IsolateHistoryCardPlayFinishedPatch
    {
        private static bool Prefix(CardPlay cardPlay) =>
            cardPlay.Card is not ThingsVakuuCommandCard;
    }

    [HarmonyPatch(typeof(CombatHistory), nameof(CombatHistory.CardDrawn))]
    private static class IsolateHistoryCardDrawnPatch
    {
        private static bool Prefix(CardModel card) =>
            card is not ThingsVakuuCommandCard;
    }

    [HarmonyPatch(typeof(CombatHistory), nameof(CombatHistory.CardDiscarded))]
    private static class IsolateHistoryCardDiscardedPatch
    {
        private static bool Prefix(CardModel card) =>
            card is not ThingsVakuuCommandCard;
    }

    [HarmonyPatch(typeof(CombatHistory), nameof(CombatHistory.CardExhausted))]
    private static class IsolateHistoryCardExhaustedPatch
    {
        private static bool Prefix(CardModel card) =>
            card is not ThingsVakuuCommandCard;
    }

    [HarmonyPatch(typeof(CombatHistory), nameof(CombatHistory.CardGenerated))]
    private static class IsolateHistoryCardGeneratedPatch
    {
        private static bool Prefix(CardModel card) =>
            card is not ThingsVakuuCommandCard;
    }

    [HarmonyPatch(typeof(CombatHistory), nameof(CombatHistory.CardAfflicted))]
    private static class IsolateHistoryCardAfflictedPatch
    {
        private static bool Prefix(CardModel card) =>
            card is not ThingsVakuuCommandCard;
    }

    [HarmonyPatch(typeof(CombatHistory), nameof(CombatHistory.EnergySpent))]
    private static class IsolateHistoryEnergySpentPatch
    {
        private static bool Prefix(Player player) =>
            !ThingsVakuuProxyPower.IsPlayerInMonsterPhase(player);
    }

    // P2: Defense-in-depth Hook isolation for command cards and Monster Phase deck/resource queries.
    [HarmonyPatch(typeof(Hook), nameof(Hook.AfterCardChangedPiles))]
    private static class IsolateCommandCardsAfterCardChangedPilesPatch
    {
        private static bool Prefix(CardModel card, ref Task __result)
        {
            if (card is ThingsVakuuCommandCard)
            {
                __result = Task.CompletedTask;
                return false;
            }

            return true;
        }
    }

    [HarmonyPatch(typeof(Hook), nameof(Hook.AfterCardEnteredCombat))]
    private static class IsolateCommandCardsAfterCardEnteredCombatPatch
    {
        private static bool Prefix(CardModel card, ref Task __result)
        {
            if (card is ThingsVakuuCommandCard)
            {
                __result = Task.CompletedTask;
                return false;
            }

            return true;
        }
    }

    [HarmonyPatch(typeof(Hook), nameof(Hook.AfterCardGeneratedForCombat))]
    private static class IsolateCommandCardsAfterCardGeneratedForCombatPatch
    {
        private static bool Prefix(CardModel card, ref Task __result)
        {
            if (card is ThingsVakuuCommandCard)
            {
                __result = Task.CompletedTask;
                return false;
            }

            return true;
        }
    }

    [HarmonyPatch(typeof(Hook), nameof(Hook.BeforeCardAutoPlayed))]
    private static class IsolateCommandCardsBeforeCardAutoPlayedPatch
    {
        private static bool Prefix(CardModel card, ref Task __result)
        {
            if (card is ThingsVakuuCommandCard)
            {
                __result = Task.CompletedTask;
                return false;
            }

            return true;
        }
    }

    [HarmonyPatch(typeof(Hook), nameof(Hook.ShouldAfflict))]
    private static class IsolateCommandCardsShouldAfflictPatch
    {
        private static bool Prefix(CardModel card, ref bool __result)
        {
            if (card is ThingsVakuuCommandCard)
            {
                __result = false;
                return false;
            }

            return true;
        }
    }

    [HarmonyPatch(typeof(Hook), nameof(Hook.ModifyKeywordsInCombat))]
    private static class IsolateCommandCardsModifyKeywordsInCombatPatch
    {
        private static bool Prefix(CardModel card) =>
            card is not ThingsVakuuCommandCard;
    }

    [HarmonyPatch(typeof(Hook), nameof(Hook.ModifyStarCost))]
    private static class IsolateCommandCardsModifyStarCostPatch
    {
        private static bool Prefix(CardModel card, decimal originalCost, ref decimal __result)
        {
            if (card is ThingsVakuuCommandCard)
            {
                __result = originalCost;
                return false;
            }

            return true;
        }
    }

    [HarmonyPatch(typeof(Hook), nameof(Hook.ShouldPayExcessEnergyCostWithStars))]
    private static class IsolateMonsterPhasePayExcessEnergyWithStarsPatch
    {
        private static bool Prefix(Player player, ref bool __result)
        {
            if (ThingsVakuuProxyPower.IsPlayerInMonsterPhase(player))
            {
                __result = false;
                return false;
            }

            return true;
        }
    }

    [HarmonyPatch(typeof(Hook), nameof(Hook.ModifyShuffleOrder))]
    private static class IsolateMonsterPhaseModifyShuffleOrderPatch
    {
        private static bool Prefix(Player player) =>
            !ThingsVakuuProxyPower.IsPlayerInMonsterPhase(player);
    }

    [HarmonyPatch(typeof(Hook), nameof(Hook.ModifyXValue))]
    private static class IsolateCommandCardsModifyXValuePatch
    {
        private static bool Prefix(CardModel card, int originalValue, ref int __result)
        {
            if (card is ThingsVakuuCommandCard)
            {
                __result = originalValue;
                return false;
            }

            return true;
        }
    }

    // Keep Instinctive Backlash on ValueProp.Move so Osty (DieForYouPower), Wuppy, FlameBarrier,
    // Thorns, Intercept, Guarded, and Tank intercept/trigger normally, while masking damage hooks
    // to Cap-only (stripping Strength/Weak/Vulnerable while honoring Intangible, HardToKill, etc.).
    [HarmonyPatch]
    private static class UnscaledBacklashDamageHookPatch
    {
        private static readonly MethodInfo ModifyDamageInternalMethod = AccessTools.DeclaredMethod(
            typeof(Hook),
            "ModifyDamageInternal",
            [
                typeof(IRunState),
                typeof(ICombatState),
                typeof(Creature),
                typeof(Creature),
                typeof(decimal),
                typeof(ValueProp),
                typeof(CardModel),
                typeof(CardPlay),
                typeof(ModifyDamageHookType),
                typeof(List<AbstractModel>).MakeByRefType(),
            ])!;

        private static MethodBase TargetMethod() => ModifyDamageInternalMethod;

        [HarmonyPriority(Priority.First)]
        private static void Prefix(
            Creature? dealer,
            ValueProp props,
            CardModel? cardSource,
            ref ModifyDamageHookType modifyDamageHookType)
        {
            if (dealer != null &&
                ThingsVakuuRemnant.IsActiveUnscaledBacklashDealer(dealer) &&
                props == ValueProp.Move &&
                cardSource == null)
            {
                modifyDamageHookType &= ModifyDamageHookType.Cap;
            }
        }
    }
}
