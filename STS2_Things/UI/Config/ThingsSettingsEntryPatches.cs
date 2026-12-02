using System;
using System.Reflection;
using Godot;
using HarmonyLib;
using MegaCrit.Sts2.addons.mega_text;
using MegaCrit.Sts2.Core.Helpers;
using MegaCrit.Sts2.Core.HoverTips;
using MegaCrit.Sts2.Core.Localization;
using MegaCrit.Sts2.Core.Logging;
using MegaCrit.Sts2.Core.Nodes.GodotExtensions;
using MegaCrit.Sts2.Core.Nodes.Screens.Settings;
using STS2_Things.Config;

namespace STS2_Things.UI.Config;

/// <summary>
/// Injects a native STS2 settings entry row into vanilla <see cref="NSettingsScreen"/>'s
/// General tab (<c>%GeneralSettings</c>), styled identically to <c>%ModdingButton</c> and
/// kept enabled in-run so players can inspect settings or toggle custom music anytime.
/// </summary>
[HarmonyPatch(typeof(NSettingsScreen), nameof(NSettingsScreen._Ready))]
internal static class ThingsSettingsEntryPatches
{
    private const string DividerNodeName = "ThingsModSettingsDivider";
    private const string RowNodeName = "ThingsModSettings";
    private const string ButtonNodeName = "ThingsModSettingsButton";

    private static readonly MethodInfo? RefreshSizeMethod =
        typeof(NSettingsPanel).GetMethod("RefreshSize", BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public);

    private static readonly MethodInfo? UpdateNavigationMethod =
        typeof(NSettingsPanel).GetMethod("UpdateNavigation", BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public);

    [HarmonyPostfix]
    private static void Postfix(NSettingsScreen __instance)
    {
        if (__instance == null || !GodotObject.IsInstanceValid(__instance))
            return;

        try
        {
            NSettingsPanel? generalPanel = __instance.GetNodeOrNull<NSettingsPanel>("%GeneralSettings");
            VBoxContainer? content = generalPanel?.Content;
            if (generalPanel == null || content == null || !GodotObject.IsInstanceValid(content))
                return;

            // Guard against duplicate injection.
            if (content.GetNodeOrNull(RowNodeName) != null)
                return;

            ColorRect divider = ThingsConfigUiHelpers.CreateDivider(2f);
            divider.Name = DividerNodeName;

            var row = new MarginContainer
            {
                Name = RowNodeName,
                CustomMinimumSize = new Vector2(0f, 64f),
                MouseFilter = Control.MouseFilterEnum.Pass,
            };
            row.AddThemeConstantOverride(ThemeConstants.MarginContainer.MarginLeft, 0);
            row.AddThemeConstantOverride(ThemeConstants.MarginContainer.MarginTop, 0);
            row.AddThemeConstantOverride(ThemeConstants.MarginContainer.MarginRight, 0);
            row.AddThemeConstantOverride(ThemeConstants.MarginContainer.MarginBottom, 0);

            var hbox = new HBoxContainer
            {
                Name = "RowLayout",
                MouseFilter = Control.MouseFilterEnum.Pass,
            };
            hbox.AddThemeConstantOverride(ThemeConstants.BoxContainer.Separation, 16);
            row.AddChild(hbox);

            string entryTitle = ThingsConfigUiHelpers.Loc(
                "THINGS_CFG_ENTRY_TITLE",
                "尖塔：琐事（模组配置）",
                "STS2: Things (Mod Settings)");
            MegaRichTextLabel titleLabel = ThingsConfigUiHelpers.CreateMegaRichText(
                entryTitle,
                28,
                StsColors.cream,
                useLineHeaderTheme: true,
                minFontSize: 18);
            titleLabel.Name = "Label";
            titleLabel.SizeFlagsHorizontal = Control.SizeFlags.ExpandFill;
            titleLabel.SizeFlagsVertical = Control.SizeFlags.ShrinkCenter;
            hbox.AddChild(titleLabel);

            string buttonText = ThingsConfigUiHelpers.Loc(
                "THINGS_CFG_ENTRY_BUTTON",
                "打开配置",
                "Open Settings");
            NSettingsScreen capturedScreen = __instance;
            NButton? openButtonRef = null;
            NButton openButton = ThingsConfigUiHelpers.CreateVanillaSettingsButton(
                buttonText,
                new Vector2(320f, 64f),
                () =>
                {
                    if (openButtonRef != null)
                        ThingsConfigUiHelpers.HideHoverTips(openButtonRef);
                    ThingsSettingsNavigator.OpenFromSettingsScreen(capturedScreen);
                },
                hsvH: 0.82f,
                hsvS: 1.4f,
                hsvV: 0.8f,
                fontSize: 28);
            openButtonRef = openButton;
            openButton.Name = ButtonNodeName;
            hbox.AddChild(openButton);

            // Hover tip for the entry button (never references v111-only settingTipsOffset).
            string entryDesc = ThingsConfigUiHelpers.Loc(
                "THINGS_CFG_ENTRY_DESC",
                "打开「尖塔：琐事」可视化模组配置界面：管理 Boss、遭遇战、遗物、药水、卡牌、事件权重与数值倍率。",
                "Open the visual STS2: Things configuration screen to manage bosses, encounters, relics, potions, cards, event weights, and stat multipliers.");
            var titleLoc = new LocString(ThingsConfigUiHelpers.SettingsUiTable, "THINGS_CFG_ENTRY_TITLE");

            openButton.Connect(NClickableControl.SignalName.Focused, Callable.From<NClickableControl>(_ =>
            {
                if (ThingsModConfig.IsMobileModeEnabled || !openButton.IsVisibleInTree())
                    return;
                HoverTip? tip = ThingsConfigUiHelpers.TryCreateHoverTip(titleLoc, entryDesc);
                if (tip.HasValue)
                    ThingsConfigUiHelpers.ShowHoverTip(openButton, tip.Value);
            }));
            openButton.Connect(NClickableControl.SignalName.Unfocused, Callable.From<NClickableControl>(_ =>
            {
                ThingsConfigUiHelpers.HideHoverTips(openButton);
            }));
            openButton.VisibilityChanged += () =>
            {
                if (!openButton.IsVisibleInTree())
                    ThingsConfigUiHelpers.HideHoverTips(openButton);
            };
            openButton.TreeExiting += () => ThingsConfigUiHelpers.HideHoverTips(openButton);

            content.AddChild(divider);
            content.AddChild(row);

            Node? moddingRow = content.GetNodeOrNull("Modding");
            if (moddingRow != null && GodotObject.IsInstanceValid(moddingRow))
            {
                int targetIndex = moddingRow.GetIndex() + 1;
                content.MoveChild(divider, targetIndex);
                content.MoveChild(row, targetIndex + 1);
            }

            RefreshPanel(generalPanel);
            Callable.From(() => RefreshPanel(generalPanel)).CallDeferred();
        }
        catch (Exception ex)
        {
            Log.Warn($"STS2_Things: failed to inject native settings entry row: {ex.Message}");
        }
    }

    private static void RefreshPanel(NSettingsPanel panel)
    {
        if (!GodotObject.IsInstanceValid(panel) || !panel.IsInsideTree())
            return;

        try
        {
            RefreshSizeMethod?.Invoke(panel, null);
        }
        catch (Exception ex)
        {
            Log.Debug($"STS2_Things: NSettingsPanel.RefreshSize invoke skipped: {ex.Message}");
        }

        try
        {
            UpdateNavigationMethod?.Invoke(panel, null);
        }
        catch (Exception ex)
        {
            Log.Debug($"STS2_Things: NSettingsPanel.UpdateNavigation invoke skipped: {ex.Message}");
        }
    }
}
