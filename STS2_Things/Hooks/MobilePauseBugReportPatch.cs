using System;
using System.Collections.Generic;
using System.Runtime.CompilerServices;
using System.Threading.Tasks;
using Godot;
using HarmonyLib;
using MegaCrit.Sts2.addons.mega_text;
using MegaCrit.Sts2.Core.Helpers;
using MegaCrit.Sts2.Core.Localization;
using MegaCrit.Sts2.Core.Logging;
using MegaCrit.Sts2.Core.Nodes;
using MegaCrit.Sts2.Core.Nodes.GodotExtensions;
using MegaCrit.Sts2.Core.Nodes.Screens;
using MegaCrit.Sts2.Core.Nodes.Screens.Capstones;
using MegaCrit.Sts2.Core.Nodes.Screens.FeedbackScreen;
using MegaCrit.Sts2.Core.Nodes.Screens.PauseMenu;
using MegaCrit.Sts2.Core.Runs;
using STS2_Things.Config;
using STS2_Things.Diagnostics;

namespace STS2_Things.Hooks;

/// <summary>
/// Adds a touch-accessible Things bug-report button to <see cref="NPauseMenu"/> when Mobile Mode is enabled.
/// Uses <see cref="CanvasItem.Visible"/> exclusively (never <c>Disable()</c>/<c>Enable()</c>) to avoid the
/// vanilla v111.1 <c>NPauseMenuButton.OnEnable()</c> typo.
/// </summary>
internal static class MobilePauseBugReportPatch
{
    private const string ButtonNodeName = "ThingsMobileBugReportButton";
    private const string PauseButtonScenePath = "res://scenes/pause_menu/pause_menu_button.tscn";

    private static readonly ConditionalWeakTable<NPauseMenu, Action> ConfigSubscriptions = new();
    private static bool _isOpeningFeedback;

    [HarmonyPatch(typeof(NPauseMenu), nameof(NPauseMenu._Ready))]
    private static class PauseMenuReadyPatch
    {
        private static void Postfix(NPauseMenu __instance)
        {
            EnsureButtonAndSubscribe(__instance);
            RefreshButtonState(__instance);
        }
    }

    [HarmonyPatch(typeof(NPauseMenu), nameof(NPauseMenu.OnSubmenuOpened))]
    private static class PauseMenuOpenedPatch
    {
        private static void Postfix(NPauseMenu __instance)
        {
            EnsureButtonAndSubscribe(__instance);
            RefreshButtonState(__instance);
        }
    }

    [HarmonyPatch(typeof(NPauseMenu), "RefreshLabels")]
    private static class PauseMenuRefreshLabelsPatch
    {
        private static void Postfix(NPauseMenu __instance)
        {
            if (!GodotObject.IsInstanceValid(__instance))
                return;

            Control? buttonContainer = __instance.GetNodeOrNull<Control>("%ButtonContainer");
            if (buttonContainer is null || !GodotObject.IsInstanceValid(buttonContainer))
                return;

            if (buttonContainer.GetNodeOrNull<NPauseMenuButton>(ButtonNodeName) is { } button &&
                GodotObject.IsInstanceValid(button))
            {
                RefreshButtonLabel(button);
            }
        }
    }

    private static void EnsureButtonAndSubscribe(NPauseMenu pauseMenu)
    {
        if (!GodotObject.IsInstanceValid(pauseMenu))
            return;

        Control? buttonContainer = pauseMenu.GetNodeOrNull<Control>("%ButtonContainer");
        if (buttonContainer is null || !GodotObject.IsInstanceValid(buttonContainer))
            return;

        if (buttonContainer.GetNodeOrNull<NPauseMenuButton>(ButtonNodeName) is null)
        {
            PackedScene? scene = ResourceLoader.Load<PackedScene>(PauseButtonScenePath);
            if (scene is null)
            {
                Log.Warn($"STS2_Things: Could not load pause menu button scene '{PauseButtonScenePath}'.");
                return;
            }

            NPauseMenuButton button = scene.Instantiate<NPauseMenuButton>(PackedScene.GenEditState.Disabled);
            button.Name = ButtonNodeName;

            // Duplicate ButtonImage.Material before AddChild so NPauseMenuButton._Ready caches an isolated ShaderMaterial.
            if (button.GetNodeOrNull<TextureRect>("ButtonImage") is { Material: ShaderMaterial shaderMaterial } buttonImage)
            {
                var isolatedMaterial = (ShaderMaterial)shaderMaterial.Duplicate();
                isolatedMaterial.ResourceLocalToScene = true;
                buttonImage.Material = isolatedMaterial;
            }

            button.SizeFlagsHorizontal = Control.SizeFlags.ShrinkCenter;
            button.FocusMode = Control.FocusModeEnum.All;
            button.Visible = ThingsModConfig.IsMobileModeEnabled;

            buttonContainer.AddChild(button);
            Node? compendium = buttonContainer.GetNodeOrNull<Node>("Compendium");
            if (compendium is not null && GodotObject.IsInstanceValid(compendium))
            {
                int targetIndex = compendium.GetIndex() + 1;
                if (targetIndex < buttonContainer.GetChildCount())
                {
                    buttonContainer.MoveChild(button, targetIndex);
                }
            }

            button.Connect(
                NClickableControl.SignalName.Released,
                Callable.From<NButton>(_ => OnBugReportButtonReleased(pauseMenu)));
        }

        if (!ConfigSubscriptions.TryGetValue(pauseMenu, out _))
        {
            Action onConfigChanged = () =>
            {
                if (GodotObject.IsInstanceValid(pauseMenu) && pauseMenu.IsInsideTree())
                {
                    RefreshButtonState(pauseMenu);
                }
            };
            ConfigSubscriptions.Add(pauseMenu, onConfigChanged);
            ThingsModConfig.Changed += onConfigChanged;
            Action? onTreeExited = null;
            onTreeExited = () =>
            {
                ThingsModConfig.Changed -= onConfigChanged;
                ConfigSubscriptions.Remove(pauseMenu);
                if (onTreeExited is not null && GodotObject.IsInstanceValid(pauseMenu))
                {
                    pauseMenu.TreeExited -= onTreeExited;
                }
            };
            pauseMenu.TreeExited += onTreeExited;
        }
    }

    private static void RefreshButtonState(NPauseMenu pauseMenu)
    {
        if (!GodotObject.IsInstanceValid(pauseMenu))
            return;

        Control? buttonContainer = pauseMenu.GetNodeOrNull<Control>("%ButtonContainer");
        if (buttonContainer is null || !GodotObject.IsInstanceValid(buttonContainer))
            return;

        if (buttonContainer.GetNodeOrNull<NPauseMenuButton>(ButtonNodeName) is { } button &&
            GodotObject.IsInstanceValid(button))
        {
            button.Visible = ThingsModConfig.IsMobileModeEnabled;
            RefreshButtonLabel(button);
        }

        RewireFocusNeighbors(buttonContainer);
    }

    private static void RefreshButtonLabel(NPauseMenuButton button)
    {
        MegaLabel? label = button.GetNodeOrNull<MegaLabel>("Label");
        if (label is null || !GodotObject.IsInstanceValid(label))
            return;

        bool hasPending = ThingsFeedbackMobileHelper.HasPendingOutboxEntries();
        string key = hasPending ? "THINGS_PAUSE_BUG_REPORT_RETRY_BTN" : "THINGS_PAUSE_BUG_REPORT_BTN";
        label.SetTextAutoSize(ResolveLocalizedLabel(key, hasPending));
    }

    private static string ResolveLocalizedLabel(string key, bool hasPending)
    {
        try
        {
            if (LocManager.Instance is not null && LocString.Exists("settings_ui", key))
            {
                string formatted = new LocString("settings_ui", key).GetFormattedText();
                if (!string.IsNullOrWhiteSpace(formatted))
                    return formatted;
            }
        }
        catch (Exception)
        {
            // Fall back to static labels if localization tables are unavailable.
        }

        bool chinese = LocManager.Instance?.Language is "zhs" or "zht";
        if (hasPending)
            return chinese ? "琐事·重试反馈" : "Things: Retry Bug";
        return chinese ? "琐事·反馈 Bug" : "Things: Report Bug";
    }

    private static void RewireFocusNeighbors(Control buttonContainer)
    {
        List<NPauseMenuButton> visibleButtons = [];
        foreach (Node child in buttonContainer.GetChildren())
        {
            if (child is NPauseMenuButton button && GodotObject.IsInstanceValid(button) && button.Visible)
            {
                visibleButtons.Add(button);
            }
        }

        if (visibleButtons.Count == 0)
            return;

        for (int i = 0; i < visibleButtons.Count; i++)
        {
            NPauseMenuButton current = visibleButtons[i];
            NPauseMenuButton prev = visibleButtons[i > 0 ? i - 1 : visibleButtons.Count - 1];
            NPauseMenuButton next = visibleButtons[i < visibleButtons.Count - 1 ? i + 1 : 0];
            NodePath selfPath = current.GetPath();
            current.FocusNeighborLeft = selfPath;
            current.FocusNeighborRight = selfPath;
            current.FocusNeighborTop = prev.GetPath();
            current.FocusNeighborBottom = next.GetPath();
        }
    }

    private static void OnBugReportButtonReleased(NPauseMenu pauseMenu)
    {
        if (_isOpeningFeedback || !GodotObject.IsInstanceValid(pauseMenu))
            return;

        TaskHelper.RunSafely(OpenThingsFeedbackScreenAsync(pauseMenu));
    }

    private static async Task OpenThingsFeedbackScreenAsync(NPauseMenu pauseMenu)
    {
        if (_isOpeningFeedback || !GodotObject.IsInstanceValid(pauseMenu))
            return;

        _isOpeningFeedback = true;
        bool hidPauseMenu = false;
        try
        {
            Log.Info("STS2_Things: Opening feedback screen from mobile pause menu.");
            pauseMenu.Visible = false;
            hidPauseMenu = true;
            NGame.Instance?.MainMenu?.DisableBackstopInstantly();
            NRun.Instance?.GlobalUi?.CapstoneContainer?.DisableBackstopInstantly();
            NRun.Instance?.GlobalUi?.RelicInventory?.ShowImmediately();
            NRun.Instance?.GlobalUi?.MultiplayerPlayerContainer?.ShowImmediately();

            for (int frame = 0; frame < 3; frame++)
            {
                if (!GodotObject.IsInstanceValid(pauseMenu) || !pauseMenu.IsInsideTree())
                {
                    hidPauseMenu = false;
                    return;
                }

                await pauseMenu.AwaitProcessFrame();
            }

            if (!IsPauseMenuStillActive(pauseMenu) || !pauseMenu.IsInsideTree())
            {
                hidPauseMenu = false;
                return;
            }

            Image? image = pauseMenu.GetViewport()?.GetTexture()?.GetImage();

            RestorePauseMenuChrome(pauseMenu);
            hidPauseMenu = false;

            if (NGame.Instance is not { } game)
                return;

            NSendFeedbackScreen screen = game.GetOrCreateFeedbackScreen();
            if (!GodotObject.IsInstanceValid(screen))
                return;

            if (image is not null)
            {
                screen.SetScreenshot(image);
            }

            screen.Open();
            ThingsFeedbackMobileHelper.TrySelectThingsBugCategory(screen);
        }
        catch (Exception ex)
        {
            Log.Warn($"STS2_Things: Failed to open feedback screen from pause menu: {ex.Message}");
            if (hidPauseMenu)
            {
                RestorePauseMenuChrome(pauseMenu);
            }
        }
        finally
        {
            _isOpeningFeedback = false;
        }
    }

    private static bool IsPauseMenuStillActive(NPauseMenu pauseMenu)
    {
        if (!GodotObject.IsInstanceValid(pauseMenu) || !pauseMenu.IsInsideTree())
            return false;

        if (RunManager.Instance?.IsPaused != true)
            return false;

        NCapstoneContainer? capstoneContainer = NRun.Instance?.GlobalUi?.CapstoneContainer;
        if (capstoneContainer is null || !GodotObject.IsInstanceValid(capstoneContainer))
            return false;

        return capstoneContainer.CurrentCapstoneScreen is NCapstoneSubmenuStack submenuStack
            && GodotObject.IsInstanceValid(submenuStack)
            && ReferenceEquals(submenuStack.Stack?.Peek(), pauseMenu);
    }

    private static void RestorePauseMenuChrome(NPauseMenu pauseMenu)
    {
        if (!IsPauseMenuStillActive(pauseMenu))
            return;

        pauseMenu.Visible = true;
        NRun.Instance?.GlobalUi?.RelicInventory?.HideImmediately();
        NRun.Instance?.GlobalUi?.MultiplayerPlayerContainer?.HideImmediately();
        NGame.Instance?.MainMenu?.EnableBackstopInstantly();
        NRun.Instance?.GlobalUi?.CapstoneContainer?.EnableBackstopInstantly();
    }
}
