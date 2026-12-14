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
/// Scoped Harmony hooks for the Act 3 Elite 「我（瓦库之余孽）」 (Me (Remnant of Vakuu)) (Scheme 1A):
/// - Two-phase player turn order: after all <c>Hook.AfterAutoPrePlayPhaseEntered</c> hooks complete on the real deck,
///   each player automatically enters Phase 1 (Monster Command deck) once per combat round; pressing the
///   <see cref="NEndTurnButton"/> (<see cref="EndPlayerTurnAction"/>) once Monster Energy is spent commits Instinctive
///   Backlash and restores their real deck/energy for Phase 2; the second <see cref="EndPlayerTurnAction"/> ends the turn.
/// - Context-aware <see cref="NEndTurnButton"/> label/tooltip ("开始出牌 / Play Hand" with mandatory Monster Energy
///   spending lock in Phase 1; vanilla "结束回合 / End Turn" in Phase 2).
/// - Distinct violet/magenta tinting on <see cref="NIntent"/> for <see cref="ThingsVakuuRemnant.InstinctiveBacklashIntent"/>.
/// - Universal Monster Phase (Phase 1) player relic/power/history isolation for Monster Command cards and Monster Energy:
///   - Core card &amp; play hooks: <c>Hook.BeforeCardPlayed</c>, <c>AfterCardPlayed</c>, <c>AfterCardExhausted</c>,
///     <c>AfterCardDrawn</c>, <c>AfterCardDiscarded</c>, <c>ModifyCardPlayCount</c>, <c>ShouldPlay</c>,
///     <c>ModifyCardPlayResultLocation</c>, <c>AfterShuffle</c>, <c>AfterHandEmptied</c>, plus <see cref="GremlinHorn.AfterDeath"/>.
///   - Energy &amp; cost isolation: <c>Hook.AfterEnergySpent</c>, <c>Hook.ModifyEnergyCostInCombat</c>,
///     <c>CardCostHelper.TryModifyEnergyCostWithHooks</c> / <c>TryModifyStarCostWithHooks</c>,
///     <c>Hook.ModifyEnergyGain</c> (exempting scoped command-card Monster Energy gains), and
///     <c>PlayerCmd.GainEnergy</c> redirection into <c>_stashedPlayerEnergy</c> for external gains during Monster Phase.
///   - <see cref="CombatHistory"/> isolation: <c>CardPlayStarted</c>, <c>CardPlayFinished</c>, <c>CardDrawn</c>,
///     <c>CardDiscarded</c>, <c>CardExhausted</c>, <c>CardGenerated</c>, <c>CardAfflicted</c>, and <c>EnergySpent</c>.
///   - Defense-in-depth hooks: <c>AfterCardChangedPiles</c>, <c>AfterCardEnteredCombat</c>,
///     <c>AfterCardGeneratedForCombat</c>, <c>BeforeCardAutoPlayed</c>, <c>ShouldAfflict</c>,
///     <c>ModifyKeywordsInCombat</c>, <c>ModifyStarCost</c>, <c>ShouldPayExcessEnergyCostWithStars</c>,
///     <c>ModifyShuffleOrder</c>, and <c>ModifyXValue</c>.
///   - Direct compatibility exemptions (<see cref="ConfusedPower"/>, <see cref="VelvetChoker"/>,
///     <see cref="CorruptionPower"/>, <see cref="BurningSticks"/>).
/// - Self+ally targeting permission for <see cref="ThingsVakuuFeedVakuu"/> and <see cref="ThingsVakuuLendEnergy"/> in multiplayer.
/// - Pre-turn-end real pile restoration safety net before <c>Hook.AfterAutoPostPlayPhaseEntered</c>
///   (<c>Priority.First</c>), plus direct <c>PlayerCmd.EndTurn</c> Phase 1 handoff and <c>CardCmd.AutoPlay</c>
///   command-card isolation guards.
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

    private static readonly FieldInfo? IntentField =
        AccessTools.Field(typeof(NIntent), "_intent");

    private static readonly FieldInfo? IntentSpriteField =
        AccessTools.Field(typeof(NIntent), "_intentSprite");

    private static readonly Vector2 LockedHoverTipOffset = new(-76f, -302f);

    private static Player? GetLocalPlayerFromEndTurnButton(NEndTurnButton button)
    {
        if (EndTurnCombatStateField?.GetValue(button) is CombatState state)
            return LocalContext.GetMe(state);

        CombatState? fallback = CombatManager.Instance.DebugOnlyGetState();
        return fallback != null ? LocalContext.GetMe(fallback) : null;
    }

    private static string ResolveExitMonsterPhaseLabel()
    {
        try
        {
            if (LocManager.Instance != null && LocString.Exists("powers", "THINGS_VAKUU_PROXY_POWER.exitMonsterPhaseBtn"))
            {
                string text = new LocString("powers", "THINGS_VAKUU_PROXY_POWER.exitMonsterPhaseBtn").GetFormattedText();
                if (!string.IsNullOrWhiteSpace(text))
                    return text;
            }
        }
        catch (Exception)
        {
            // Fall back cleanly if localization tables are unavailable.
        }

        return LocManager.Instance?.Language is "zhs" or "zht" ? "开始出牌" : "Play Hand";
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

    [HarmonyPatch(typeof(CombatManager), nameof(CombatManager.Reset))]
    private static class CombatResetCleanupPatch
    {
        private static void Postfix()
        {
            ThingsVakuuProxyPower.ResetCommandEnergyGainScopes();
        }
    }

    [HarmonyPatch(typeof(Hook), nameof(Hook.AfterAutoPrePlayPhaseEntered))]
    private static class EnterMonsterPhaseAfterAutoPrePlayPatch
    {
        private static void Postfix(
            HookPlayerChoiceContext playerChoiceContext,
            Player? player,
            ref Task __result)
        {
            if (player == null || __result == null)
                return;

            if (!ThingsVakuuProxyPower.IsVakuuRemnantCombatActive())
                return;

            if (player.Creature.GetPower<ThingsVakuuProxyPower>() is not { } proxy)
                return;

            __result = CompleteAutoPrePlayAndEnterMonsterPhaseAsync(__result, playerChoiceContext, player, proxy);
        }

        private static async Task CompleteAutoPrePlayAndEnterMonsterPhaseAsync(
            Task originalTask,
            HookPlayerChoiceContext playerChoiceContext,
            Player player,
            ThingsVakuuProxyPower proxy)
        {
            await originalTask;

            if (ThingsVakuuProxyPower.NeedsMonsterPhaseTransition(player) &&
                player.Creature.GetPower<ThingsVakuuProxyPower>() == proxy)
            {
                await proxy.EnterMonsterPhaseAsync(playerChoiceContext, player);
            }
        }
    }

    [HarmonyPatch(typeof(NIntent), "UpdateVisuals")]
    private static class TintVakuuBacklashIntentPatch
    {
        private static void Postfix(NIntent __instance)
        {
            if (!GodotObject.IsInstanceValid(__instance))
                return;

            if (IntentSpriteField?.GetValue(__instance) is not Sprite2D sprite ||
                !GodotObject.IsInstanceValid(sprite))
            {
                return;
            }

            // Always reset modulate first because NCreature reuses NIntent child nodes across moves.
            sprite.Modulate = Colors.White;

            if (IntentField?.GetValue(__instance) is ThingsVakuuRemnant.InstinctiveBacklashIntent backlash)
            {
                sprite.Modulate = backlash.IsPendingPreview
                    ? new Color(0.76f, 0.50f, 1.0f, 0.90f)
                    : new Color(0.96f, 0.44f, 0.84f, 1.0f);
            }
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

            bool isInMonsterPhase = ThingsVakuuProxyPower.IsPlayerInMonsterPhase(localPlayer);
            bool isBlocked = ThingsVakuuProxyPower.IsMonsterPhaseBlockingEndTurn(localPlayer);

            if (EndTurnLabelField?.GetValue(__instance) is MegaLabel label && GodotObject.IsInstanceValid(label))
            {
                if (!CombatManager.Instance.IsPlayerReadyToEndTurn(localPlayer))
                {
                    if (isInMonsterPhase)
                    {
                        label.SetTextAutoSize(ResolveExitMonsterPhaseLabel());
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

    [HarmonyPatch(typeof(NEndTurnButton), "OnTurnStarted")]
    private static class EndTurnButtonTurnStartedSyncPatch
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
            if (localPlayer == null || !ThingsVakuuProxyPower.IsPlayerInMonsterPhase(localPlayer))
                return;

            LocString title = LocString.Exists("powers", "THINGS_VAKUU_PROXY_POWER.exitMonsterPhaseTipTitle")
                ? new LocString("powers", "THINGS_VAKUU_PROXY_POWER.exitMonsterPhaseTipTitle")
                : new LocString("static_hover_tips", "END_TURN.title");
            string hotkey = ThingsModConfig.IsMobileModeEnabled
                ? "None"
                : NInputManager.Instance?.GetCurrentHotkey(MegaInput.endTurn).ToString() ?? "None";
            title.Add("Hotkey", hotkey);

            if (ThingsVakuuProxyPower.IsMonsterPhaseBlockingEndTurn(localPlayer))
            {
                if (EndTurnLabelField?.GetValue(__instance) is MegaLabel label && GodotObject.IsInstanceValid(label))
                {
                    label.Modulate = StsColors.red;
                }

                NHoverTipSet.Remove(__instance);
                LocString lockedDesc = new("powers", "THINGS_VAKUU_PROXY_POWER.endTurnLockedHint");
                NHoverTipSet.CreateAndShow(__instance, new HoverTip(title, lockedDesc))
                    ?.SetGlobalPosition(__instance.GlobalPosition + LockedHoverTipOffset);
                return;
            }

            NHoverTipSet.Remove(__instance);
            LocString desc = LocString.Exists("powers", "THINGS_VAKUU_PROXY_POWER.exitMonsterPhaseHint")
                ? new LocString("powers", "THINGS_VAKUU_PROXY_POWER.exitMonsterPhaseHint")
                : new LocString("static_hover_tips", "END_TURN.description");
            NHoverTipSet.CreateAndShow(__instance, new HoverTip(title, desc))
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
        [HarmonyPriority(Priority.Last)]
        private static bool Prefix(NEndTurnButton __instance, bool __runOriginal)
        {
            if (!__runOriginal)
                return false;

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
        [HarmonyPriority(Priority.Last)]
        private static bool Prefix(NEndTurnButton __instance, bool __runOriginal)
        {
            if (!__runOriginal)
                return false;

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
        [HarmonyPriority(Priority.Last)]
        private static bool Prefix(EndPlayerTurnAction __instance, bool __runOriginal, ref Task __result)
        {
            if (!__runOriginal)
                return false;

            if (EndTurnActionPlayerField?.GetValue(__instance) is not Player player)
                return true;

            if (EndTurnActionTurnNumberField?.GetValue(__instance) is int actionTurnNumber &&
                player.PlayerCombatState is { } pcs &&
                pcs.TurnNumber != actionTurnNumber)
            {
                return true;
            }

            if (ThingsVakuuProxyPower.IsMonsterPhaseBlockingEndTurn(player))
            {
                Sts2VersionSeam.ResetEndTurnButtonForPhaseTransition(player);
                __result = Task.CompletedTask;
                return false;
            }

            if (player.Creature.GetPower<ThingsVakuuProxyPower>() is { IsInMonsterPhase: true } proxy)
            {
                proxy.ExitMonsterPhaseAndRestoreVakuuPiles(player, commitBacklash: true);
                Sts2VersionSeam.ResetEndTurnButtonForPhaseTransition(player);
                __result = Task.CompletedTask;
                return false;
            }

            return true;
        }
    }

    [HarmonyPatch(typeof(PlayerCmd), nameof(PlayerCmd.EndTurn))]
    private static class PlayerCmdEndTurnGuardPatch
    {
        [HarmonyPriority(Priority.Last)]
        private static bool Prefix(Player? player, bool canBackOut, bool __runOriginal)
        {
            if (!__runOriginal)
                return false;

            if (player == null || player.Creature.IsDead || !canBackOut)
                return true;

            if (!ThingsVakuuProxyPower.IsPlayerInMonsterPhase(player))
                return true;

            if (ThingsVakuuProxyPower.IsMonsterPhaseBlockingEndTurn(player))
            {
                Sts2VersionSeam.ResetEndTurnButtonForPhaseTransition(player);
                return false;
            }

            if (player.Creature.GetPower<ThingsVakuuProxyPower>() is { IsInMonsterPhase: true } proxy)
            {
                proxy.ExitMonsterPhaseAndRestoreVakuuPiles(player, commitBacklash: true);
                Sts2VersionSeam.ResetEndTurnButtonForPhaseTransition(player);
                return false;
            }

            return true;
        }
    }

    [HarmonyPatch(typeof(ConfusedPower), nameof(ConfusedPower.AfterCardDrawn))]
    private static class ConfusedPowerExemptCommandCardsPatch
    {
        [HarmonyPriority(Priority.Last)]
        private static bool Prefix(CardModel card, bool __runOriginal, ref Task __result)
        {
            if (!__runOriginal)
                return false;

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
        [HarmonyPriority(Priority.Last)]
        private static bool Prefix(CardModel card, bool __runOriginal, ref bool __result)
        {
            if (!__runOriginal)
                return false;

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
        [HarmonyPriority(Priority.Last)]
        private static bool Prefix(VelvetChoker __instance, bool __runOriginal, ref int __result)
        {
            if (!__runOriginal)
                return false;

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
        [HarmonyPriority(Priority.Last)]
        private static bool Prefix(CardPlay cardPlay, bool __runOriginal, ref Task __result)
        {
            if (!__runOriginal)
                return false;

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
        [HarmonyPriority(Priority.Last)]
        private static bool Prefix(CardModel card, decimal originalCost, ref decimal modifiedCost, bool __runOriginal, ref bool __result)
        {
            if (!__runOriginal)
                return false;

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
        [HarmonyPriority(Priority.Last)]
        private static bool Prefix(CardModel card, CardLocation location, bool __runOriginal, ref CardLocation __result)
        {
            if (!__runOriginal)
                return false;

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
        [HarmonyPriority(Priority.First)]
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
        [HarmonyPriority(Priority.Last)]
        private static bool Prefix(CardModel card, bool __runOriginal, ref Task __result)
        {
            if (!__runOriginal)
                return false;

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
        [HarmonyPriority(Priority.Last)]
        private static bool Prefix(CardPlay cardPlay, bool __runOriginal, ref Task __result)
        {
            if (!__runOriginal)
                return false;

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
        [HarmonyPriority(Priority.Last)]
        private static bool Prefix(CardPlay cardPlay, bool __runOriginal, ref Task __result)
        {
            if (!__runOriginal)
                return false;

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
        [HarmonyPriority(Priority.Last)]
        private static bool Prefix(CardModel card, bool __runOriginal, ref Task __result)
        {
            if (!__runOriginal)
                return false;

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
        [HarmonyPriority(Priority.Last)]
        private static bool Prefix(CardModel card, bool __runOriginal, ref Task __result)
        {
            if (!__runOriginal)
                return false;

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
        [HarmonyPriority(Priority.Last)]
        private static bool Prefix(
            CardModel card,
            int playCount,
            ref List<AbstractModel> modifyingModels,
            bool __runOriginal,
            ref int __result)
        {
            if (!__runOriginal)
                return false;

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
        [HarmonyPriority(Priority.Last)]
        private static bool Prefix(CardModel card, bool __runOriginal, ref Task __result)
        {
            if (!__runOriginal)
                return false;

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
        [HarmonyPriority(Priority.Last)]
        private static bool Prefix(CardModel card, decimal originalCost, bool __runOriginal, ref decimal __result)
        {
            if (!__runOriginal)
                return false;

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
        [HarmonyPriority(Priority.Last)]
        private static bool Prefix(CardModel card, ref decimal hookModifiedCost, bool __runOriginal, ref bool __result)
        {
            if (!__runOriginal)
                return false;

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
        [HarmonyPriority(Priority.Last)]
        private static bool Prefix(CardModel card, ref decimal hookModifiedCost, bool __runOriginal, ref bool __result)
        {
            if (!__runOriginal)
                return false;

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
        [HarmonyPriority(Priority.Last)]
        private static bool Prefix(CardModel card, ref AbstractModel? preventer, bool __runOriginal, ref bool __result)
        {
            if (!__runOriginal)
                return false;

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
        [HarmonyPriority(Priority.Last)]
        private static bool Prefix(
            Player player,
            decimal originalAmount,
            ref IEnumerable<AbstractModel> modifiers,
            bool __runOriginal,
            ref decimal __result)
        {
            if (!__runOriginal)
                return false;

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
        [HarmonyPriority(Priority.Last)]
        private static bool Prefix(decimal amount, Player player, bool __runOriginal, ref Task __result)
        {
            if (!__runOriginal)
                return false;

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
        [HarmonyPriority(Priority.Last)]
        private static bool Prefix(GremlinHorn __instance, bool __runOriginal, ref Task __result)
        {
            if (!__runOriginal)
                return false;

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
        [HarmonyPriority(Priority.Last)]
        private static bool Prefix(
            CardModel card,
            CardLocation cardLocation,
            ref IEnumerable<AbstractModel> modifiers,
            bool __runOriginal,
            ref CardLocation __result)
        {
            if (!__runOriginal)
                return false;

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
        [HarmonyPriority(Priority.Last)]
        private static bool Prefix(Player shuffler, bool __runOriginal, ref Task __result)
        {
            if (!__runOriginal)
                return false;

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
        [HarmonyPriority(Priority.Last)]
        private static bool Prefix(Player player, bool __runOriginal, ref Task __result)
        {
            if (!__runOriginal)
                return false;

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
        [HarmonyPriority(Priority.Last)]
        private static bool Prefix(CardModel card, bool __runOriginal, ref Task __result)
        {
            if (!__runOriginal)
                return false;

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
        [HarmonyPriority(Priority.Last)]
        private static bool Prefix(CardPlay cardPlay, bool __runOriginal)
        {
            if (!__runOriginal)
                return false;

            return cardPlay.Card is not ThingsVakuuCommandCard;
        }
    }

    [HarmonyPatch(typeof(CombatHistory), nameof(CombatHistory.CardPlayFinished))]
    private static class IsolateHistoryCardPlayFinishedPatch
    {
        [HarmonyPriority(Priority.Last)]
        private static bool Prefix(CardPlay cardPlay, bool __runOriginal)
        {
            if (!__runOriginal)
                return false;

            return cardPlay.Card is not ThingsVakuuCommandCard;
        }
    }

    [HarmonyPatch(typeof(CombatHistory), nameof(CombatHistory.CardDrawn))]
    private static class IsolateHistoryCardDrawnPatch
    {
        [HarmonyPriority(Priority.Last)]
        private static bool Prefix(CardModel card, bool __runOriginal)
        {
            if (!__runOriginal)
                return false;

            return card is not ThingsVakuuCommandCard;
        }
    }

    [HarmonyPatch(typeof(CombatHistory), nameof(CombatHistory.CardDiscarded))]
    private static class IsolateHistoryCardDiscardedPatch
    {
        [HarmonyPriority(Priority.Last)]
        private static bool Prefix(CardModel card, bool __runOriginal)
        {
            if (!__runOriginal)
                return false;

            return card is not ThingsVakuuCommandCard;
        }
    }

    [HarmonyPatch(typeof(CombatHistory), nameof(CombatHistory.CardExhausted))]
    private static class IsolateHistoryCardExhaustedPatch
    {
        [HarmonyPriority(Priority.Last)]
        private static bool Prefix(CardModel card, bool __runOriginal)
        {
            if (!__runOriginal)
                return false;

            return card is not ThingsVakuuCommandCard;
        }
    }

    [HarmonyPatch(typeof(CombatHistory), nameof(CombatHistory.CardGenerated))]
    private static class IsolateHistoryCardGeneratedPatch
    {
        [HarmonyPriority(Priority.Last)]
        private static bool Prefix(CardModel card, bool __runOriginal)
        {
            if (!__runOriginal)
                return false;

            return card is not ThingsVakuuCommandCard;
        }
    }

    [HarmonyPatch(typeof(CombatHistory), nameof(CombatHistory.CardAfflicted))]
    private static class IsolateHistoryCardAfflictedPatch
    {
        [HarmonyPriority(Priority.Last)]
        private static bool Prefix(CardModel card, bool __runOriginal)
        {
            if (!__runOriginal)
                return false;

            return card is not ThingsVakuuCommandCard;
        }
    }

    [HarmonyPatch(typeof(CombatHistory), nameof(CombatHistory.EnergySpent))]
    private static class IsolateHistoryEnergySpentPatch
    {
        [HarmonyPriority(Priority.Last)]
        private static bool Prefix(Player player, bool __runOriginal)
        {
            if (!__runOriginal)
                return false;

            return !ThingsVakuuProxyPower.IsPlayerInMonsterPhase(player);
        }
    }

    // P2: Defense-in-depth Hook isolation for command cards and Monster Phase deck/resource queries.
    [HarmonyPatch(typeof(Hook), nameof(Hook.AfterCardChangedPiles))]
    private static class IsolateCommandCardsAfterCardChangedPilesPatch
    {
        [HarmonyPriority(Priority.Last)]
        private static bool Prefix(CardModel card, bool __runOriginal, ref Task __result)
        {
            if (!__runOriginal)
                return false;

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
        [HarmonyPriority(Priority.Last)]
        private static bool Prefix(CardModel card, bool __runOriginal, ref Task __result)
        {
            if (!__runOriginal)
                return false;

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
        [HarmonyPriority(Priority.Last)]
        private static bool Prefix(CardModel card, bool __runOriginal, ref Task __result)
        {
            if (!__runOriginal)
                return false;

            if (card is ThingsVakuuCommandCard)
            {
                __result = Task.CompletedTask;
                return false;
            }

            return true;
        }
    }

    [HarmonyPatch(typeof(CardCmd), nameof(CardCmd.AutoPlay))]
    private static class BlockCommandCardsAutoPlayPatch
    {
        [HarmonyPriority(Priority.Last)]
        private static bool Prefix(CardModel? card, bool __runOriginal, ref Task __result)
        {
            if (!__runOriginal)
                return false;

            if (card is ThingsVakuuCommandCard)
            {
                if (card.Pile?.Type == PileType.Play && card.Owner != null)
                {
                    card.ExhaustOnNextPlay = false;
                    __result = CardPileCmd.Add(card, PileType.Discard);
                }
                else
                {
                    __result = Task.CompletedTask;
                }

                return false;
            }

            return true;
        }
    }

    [HarmonyPatch(typeof(Hook), nameof(Hook.BeforeCardAutoPlayed))]
    private static class IsolateCommandCardsBeforeCardAutoPlayedPatch
    {
        [HarmonyPriority(Priority.Last)]
        private static bool Prefix(CardModel card, bool __runOriginal, ref Task __result)
        {
            if (!__runOriginal)
                return false;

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
        [HarmonyPriority(Priority.Last)]
        private static bool Prefix(CardModel card, bool __runOriginal, ref bool __result)
        {
            if (!__runOriginal)
                return false;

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
        [HarmonyPriority(Priority.Last)]
        private static bool Prefix(CardModel card, bool __runOriginal)
        {
            if (!__runOriginal)
                return false;

            return card is not ThingsVakuuCommandCard;
        }
    }

    [HarmonyPatch(typeof(Hook), nameof(Hook.ModifyStarCost))]
    private static class IsolateCommandCardsModifyStarCostPatch
    {
        [HarmonyPriority(Priority.Last)]
        private static bool Prefix(CardModel card, decimal originalCost, bool __runOriginal, ref decimal __result)
        {
            if (!__runOriginal)
                return false;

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
        [HarmonyPriority(Priority.Last)]
        private static bool Prefix(Player player, bool __runOriginal, ref bool __result)
        {
            if (!__runOriginal)
                return false;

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
        [HarmonyPriority(Priority.Last)]
        private static bool Prefix(Player player, bool __runOriginal)
        {
            if (!__runOriginal)
                return false;

            return !ThingsVakuuProxyPower.IsPlayerInMonsterPhase(player);
        }
    }

    [HarmonyPatch(typeof(Hook), nameof(Hook.ModifyXValue))]
    private static class IsolateCommandCardsModifyXValuePatch
    {
        [HarmonyPriority(Priority.Last)]
        private static bool Prefix(CardModel card, int originalValue, bool __runOriginal, ref int __result)
        {
            if (!__runOriginal)
                return false;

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
