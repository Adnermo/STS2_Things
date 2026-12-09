using System;
using System.Collections.Generic;
using System.Reflection;
using System.Runtime.CompilerServices;
using System.Text.RegularExpressions;
using Godot;
using HarmonyLib;
using MegaCrit.Sts2.addons.mega_text;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.ControllerInput;
using MegaCrit.Sts2.Core.Helpers;
using MegaCrit.Sts2.Core.HoverTips;
using MegaCrit.Sts2.Core.Localization;
using MegaCrit.Sts2.Core.Logging;
using MegaCrit.Sts2.Core.Nodes;
using MegaCrit.Sts2.Core.Nodes.Combat;
using MegaCrit.Sts2.Core.Nodes.CommonUi;
using MegaCrit.Sts2.Core.Nodes.GodotExtensions;
using MegaCrit.Sts2.Core.Nodes.HoverTips;
using MegaCrit.Sts2.Core.Nodes.Screens;
using MegaCrit.Sts2.Core.Nodes.Screens.Capstones;
using MegaCrit.Sts2.Core.Nodes.Screens.MainMenu;
using MegaCrit.Sts2.Core.Nodes.Screens.ScreenContext;
using MegaCrit.Sts2.Core.Nodes.Screens.Settings;
using STS2_Things.Config;

namespace STS2_Things.UI.Config;

/// <summary>
/// Opens the native full-screen STS2_Things configuration submenu on either the main-menu
/// or in-run submenu stack, caching one instance per stack and preventing duplicate pushes.
/// </summary>
public static class ThingsSettingsNavigator
{
    private static readonly FieldInfo? SubmenuStackField =
        typeof(NSubmenu).GetField("_stack", BindingFlags.Instance | BindingFlags.NonPublic);

    private static readonly Action<NCapstoneSubmenuStack, CapstoneSubmenuType>? CapstoneSubmenuTypeSetter =
        AccessTools.PropertySetter(typeof(NCapstoneSubmenuStack), nameof(NCapstoneSubmenuStack.Type))
            ?.CreateDelegate<Action<NCapstoneSubmenuStack, CapstoneSubmenuType>>();

    private static readonly ConditionalWeakTable<NSubmenuStack, NThingsSettingsSubmenu> SubmenuCache = new();

    public static bool OpenFromSettingsScreen(NSettingsScreen settingsScreen)
    {
        if (settingsScreen == null || !GodotObject.IsInstanceValid(settingsScreen))
            return false;

        NSubmenuStack? stack = SubmenuStackField?.GetValue(settingsScreen) as NSubmenuStack
            ?? settingsScreen.GetParent() as NSubmenuStack;

        if (stack != null && GodotObject.IsInstanceValid(stack))
            return OpenOnStack(stack);

        return OpenActive();
    }

    public static bool OpenActive()
    {
        // Dismiss any active high-layer overlay submenu stack (e.g. third-party mod settings
        // hosted on a CanvasLayer with Layer > 0) so our native Layer 0 settings submenu is
        // immediately visible on top and receives input/modal popups without requiring manual Back.
        bool dismissedOverlay = DismissOverlaySubmenuStacks();

        bool opened = false;
        NRun? run = NRun.Instance;
        if (run != null && GodotObject.IsInstanceValid(run) && run.IsInsideTree() && run.Visible)
        {
            NCapstoneSubmenuStack? capstoneSubmenu = run.GlobalUi?.SubmenuStack;
            NRunSubmenuStack? runStack = capstoneSubmenu?.Stack;
            if (capstoneSubmenu != null && GodotObject.IsInstanceValid(capstoneSubmenu) &&
                runStack != null && GodotObject.IsInstanceValid(runStack))
            {
                if (capstoneSubmenu.Type == CapstoneSubmenuType.None)
                    CapstoneSubmenuTypeSetter?.Invoke(capstoneSubmenu, CapstoneSubmenuType.Settings);

                bool pushed = OpenOnStack(runStack);
                if (pushed)
                {
                    NCapstoneContainer? capstoneContainer = NCapstoneContainer.Instance;
                    bool needsOpen = capstoneContainer != null &&
                        GodotObject.IsInstanceValid(capstoneContainer) &&
                        !ReferenceEquals(capstoneContainer.CurrentCapstoneScreen, capstoneSubmenu);
                    if (needsOpen || capstoneSubmenu.Type == CapstoneSubmenuType.None)
                        CapstoneSubmenuTypeSetter?.Invoke(capstoneSubmenu, CapstoneSubmenuType.Settings);

                    if (needsOpen && capstoneContainer != null)
                        capstoneContainer.Open(capstoneSubmenu);

                    ActiveScreenContext.Instance?.Update();
                }
                opened = pushed;
            }
        }

        if (!opened)
        {
            NSubmenuStack? mainMenuStack = NGame.Instance?.MainMenu?.SubmenuStack;
            if (mainMenuStack != null && GodotObject.IsInstanceValid(mainMenuStack))
                opened = OpenOnStack(mainMenuStack);
        }

        if (opened && dismissedOverlay)
        {
            ActiveScreenContext.Instance?.Update();
            // Runs after any CallDeferred background-focus restore queued when the overlay popped.
            Callable.From(static () =>
            {
                ActiveScreenContext.Instance?.Update();
                ActiveScreenContext.Instance?.FocusOnDefaultControl();
            }).CallDeferred();
        }

        return opened;
    }

    /// <summary>
    /// Pops any open <see cref="NSubmenuStack"/> hosted under a <see cref="CanvasLayer"/> with
    /// <c>Layer &gt; 0</c> attached to <see cref="NGame"/> (outside <c>RootSceneContainer</c>),
    /// so external overlay settings shells uncover the native submenu stack cleanly.
    /// </summary>
    internal static bool DismissOverlaySubmenuStacks()
    {
        NGame? game = NGame.Instance;
        if (game == null || !GodotObject.IsInstanceValid(game) || !game.IsInsideTree())
            return false;

        return DismissOverlaySubmenuStacksInRoot(game, game.RootSceneContainer);
    }

    internal static bool DismissOverlaySubmenuStacksInRoot(Node root, Node? skipChild)
    {
        if (root == null || !GodotObject.IsInstanceValid(root))
            return false;

        bool dismissedAny = false;
        foreach (Node child in root.GetChildren())
        {
            if (!GodotObject.IsInstanceValid(child) || ReferenceEquals(child, skipChild))
                continue;

            if (DismissHighLayerSubmenuStacks(child, inHighCanvasLayer: false))
                dismissedAny = true;
        }

        return dismissedAny;
    }

    private static bool DismissHighLayerSubmenuStacks(Node node, bool inHighCanvasLayer)
    {
        bool highLayer = inHighCanvasLayer;
        if (node is CanvasLayer canvasLayer)
        {
            if (canvasLayer.Layer <= 0)
                return false;
            highLayer = true;
        }

        bool dismissedAny = false;
        if (highLayer && node is NSubmenuStack stack && stack.SubmenusOpen)
        {
            int guard = 0;
            while (GodotObject.IsInstanceValid(stack) && stack.SubmenusOpen && guard++ < 16)
            {
                stack.Pop();
                dismissedAny = true;
            }

            return dismissedAny;
        }

        foreach (Node child in node.GetChildren())
        {
            if (GodotObject.IsInstanceValid(child) &&
                DismissHighLayerSubmenuStacks(child, highLayer))
            {
                dismissedAny = true;
            }
        }

        return dismissedAny;
    }

    public static bool OpenOnStack(NSubmenuStack? stack)
    {
        if (stack == null || !GodotObject.IsInstanceValid(stack) || !stack.IsInsideTree())
            return false;

        try
        {
            if (SubmenuCache.TryGetValue(stack, out NThingsSettingsSubmenu? cached) &&
                GodotObject.IsInstanceValid(cached) &&
                !cached.IsQueuedForDeletion() &&
                ReferenceEquals(cached.GetParent(), stack))
            {
                if (ReferenceEquals(stack.Peek(), cached) || stack.Peek() is NThingsSettingsSubmenu)
                    return true;

                stack.Push(cached);
                return true;
            }

            if (stack.Peek() is NThingsSettingsSubmenu)
                return true;

            var submenu = new NThingsSettingsSubmenu
            {
                Name = "ThingsSettingsSubmenu",
                Visible = false,
            };
            submenu.SetAnchorsAndOffsetsPreset(Control.LayoutPreset.FullRect);
            stack.AddChildSafely(submenu);
            SubmenuCache.AddOrUpdate(stack, submenu);
            stack.Push(submenu);
            return true;
        }
        catch (Exception ex)
        {
            Log.Error($"STS2_Things: failed to open settings submenu: {ex}");
            return false;
        }
    }
}

/// <summary>
/// Shared native STS2 UI construction, styling, localization, shader, SFX, and HoverTip helpers
/// compatible with both STS2 v111.1 and v114.0.
/// </summary>
internal static class ThingsConfigUiHelpers
{
    public const string SettingsUiTable = "settings_ui";

    public const string KreonBoldPath = "res://themes/kreon_bold_shared.tres";
    public const string KreonBoldSpacedPath = "res://themes/kreon_bold_glyph_space_two.tres";
    public const string KreonRegularPath = "res://themes/kreon_regular_shared.tres";
    public const string LineHeaderThemePath = "res://themes/settings_screen_line_header.tres";
    public const string HsvShaderPath = "res://shaders/hsv.gdshader";
    public const string RewardSkipButtonTexPath = "res://images/ui/reward_screen/reward_skip_button.png";
    public const string NoiseMaskLinesTexPath = "res://images/ui/noise_mask_for_lines.tres";
    public const string SettingsGearIconTexPath = "res://images/atlases/ui_atlas.sprites/top_bar/top_bar_settings.tres";
    public const string TickboxScenePath = "res://scenes/ui/tickbox.tscn";
    public const string VolumeSliderScenePath = "res://scenes/ui/volume_slider.tscn";
    public const string SettingsTabScenePath = "res://scenes/screens/settings_tab.tscn";
    public const string ScrollbarScenePath = "res://scenes/ui/scrollbar.tscn";
    public const string BackButtonScenePath = "res://scenes/ui/back_button.tscn";
    public const string SelectionReticleScenePath = "res://scenes/ui/selection_reticle.tscn";

    public static readonly Color DividerColor = new(0.909804f, 0.862745f, 0.745098f, 0.25098f);
    public static readonly Color CardBgOn = new(0.105f, 0.130f, 0.165f, 0.92f);
    public static readonly Color CardBgOff = new(0.065f, 0.075f, 0.095f, 0.84f);
    public static readonly Color CardBgHover = new(0.145f, 0.180f, 0.228f, 0.96f);
    public static readonly Color CardBorderOn = new(0.79f, 0.65f, 0.33f, 0.58f);
    public static readonly Color CardBorderForced = new(0.95f, 0.78f, 0.30f, 0.95f);
    public static readonly Color CardBorderOff = new(0.32f, 0.35f, 0.42f, 0.40f);
    public static readonly Color CardBorderHover = new(0.94f, 0.80f, 0.36f, 0.92f);
    public static readonly Color MutedText = new(0.60f, 0.62f, 0.66f, 0.88f);
    public static readonly Color DimSubText = new(0.75f, 0.77f, 0.80f, 0.90f);
    public static readonly Color OffPillBg = new(0.30f, 0.12f, 0.14f, 0.92f);
    public static readonly Color OffPillBorder = new(0.78f, 0.34f, 0.34f, 0.78f);
    public static readonly Color OffPillText = new(0.96f, 0.62f, 0.62f, 1.0f);

    private static readonly Regex PlaceholderRegex = new(@"\{[^{}]+\}", RegexOptions.Compiled);
    private static readonly StringName UiAcceptAction = new("ui_accept");
    private static readonly StringName ParamH = new("h");
    private static readonly StringName ParamS = new("s");
    private static readonly StringName ParamV = new("v");

    public static bool IsChinese()
    {
        try
        {
            string? lang = LocManager.Instance?.Language;
            return string.Equals(lang, "zhs", StringComparison.OrdinalIgnoreCase)
                || string.Equals(lang, "zht", StringComparison.OrdinalIgnoreCase);
        }
        catch (Exception)
        {
            return false;
        }
    }

    public static string Loc(string key, string fallbackZh, string fallbackEn)
    {
        try
        {
            if (LocManager.Instance != null && LocString.Exists(SettingsUiTable, key))
            {
                var loc = new LocString(SettingsUiTable, key);
                string raw = loc.GetRawText();
                if (!string.IsNullOrEmpty(raw))
                    return raw.Contains('{') ? loc.GetFormattedText() : raw;
            }
        }
        catch (Exception)
        {
            // Fall through to safe inline fallback in stripped probes or missing-table states.
        }

        return IsChinese() ? fallbackZh : fallbackEn;
    }

    public static string LocFormatted(string key, string fallbackZh, string fallbackEn, string valueText)
    {
        string template = IsChinese() ? fallbackZh : fallbackEn;
        try
        {
            if (LocManager.Instance != null && LocString.Exists(SettingsUiTable, key))
            {
                string raw = new LocString(SettingsUiTable, key).GetRawText();
                if (!string.IsNullOrEmpty(raw))
                    template = raw;
            }
        }
        catch (Exception)
        {
            // Keep inline fallback template.
        }

        if (PlaceholderRegex.IsMatch(template))
            return PlaceholderRegex.Replace(template, _ => valueText, 1);

        return $"{template} {valueText}";
    }

    public static string LocFormatted(
        string key,
        string fallbackZh,
        string fallbackEn,
        string value0,
        string value1)
    {
        string template = IsChinese() ? fallbackZh : fallbackEn;
        try
        {
            if (LocManager.Instance != null && LocString.Exists(SettingsUiTable, key))
            {
                string raw = new LocString(SettingsUiTable, key).GetRawText();
                if (!string.IsNullOrEmpty(raw))
                    template = raw;
            }
        }
        catch (Exception)
        {
            // Keep inline fallback template.
        }

        int index = 0;
        string[] values = [value0, value1];
        return PlaceholderRegex.Replace(template, match => index < values.Length ? values[index++] : match.Value);
    }

    public static LocString CreateLocStringOrFallback(string key, string fallbackTable, string fallbackKey)
    {
        try
        {
            if (LocManager.Instance != null && LocString.Exists(SettingsUiTable, key))
                return new LocString(SettingsUiTable, key);
        }
        catch (Exception)
        {
            // Fall through to vanilla fallback key.
        }

        return new LocString(fallbackTable, fallbackKey);
    }

    public static string SafeGetLocText(LocString? locString, string fallback)
    {
        if (locString == null || locString.IsEmpty)
            return fallback;

        try
        {
            if (LocManager.Instance != null && locString.Exists())
            {
                string formatted = locString.GetFormattedText();
                if (!string.IsNullOrWhiteSpace(formatted))
                    return formatted;
            }
        }
        catch (Exception)
        {
            // Fall back cleanly if localization table is not loaded.
        }

        return fallback;
    }

    public static string GetActScopeDisplayName(string actScopeKey)
    {
        return actScopeKey.ToLowerInvariant() switch
        {
            "overgrowth" => Loc("THINGS_CFG_ACT_OVERGROWTH", "密林", "Overgrowth"),
            "underdocks" => Loc("THINGS_CFG_ACT_UNDERDOCKS", "暗港", "Underdocks"),
            "hive" => Loc("THINGS_CFG_ACT_HIVE", "巢穴", "Hive"),
            "depths" => Loc("THINGS_CFG_ACT_DEPTHS", "深处", "The Depths"),
            "glory" => Loc("THINGS_CFG_ACT_GLORY", "荣耀", "Glory"),
            "journey" => Loc("THINGS_CFG_ACT_JOURNEY", "征程", "The Journey"),
            "journey_train" => Loc("THINGS_CFG_ACT_JOURNEY_TRAIN", "征程 · 列车专属", "The Journey · Railway"),
            _ => actScopeKey,
        };
    }

    public static string GetGroupOrRoleDisplayName(string key)
    {
        return key switch
        {
            "THINGS_CFG_ACT_ACT1_SHARED" => Loc(key, "第一幕通用", "Act 1 Shared"),
            "THINGS_CFG_ACT_OVERGROWTH" => Loc(key, "密林", "Overgrowth"),
            "THINGS_CFG_ACT_UNDERDOCKS" => Loc(key, "暗港", "Underdocks"),
            "THINGS_CFG_ACT_HIVE" => Loc(key, "巢穴", "Hive"),
            "THINGS_CFG_ACT_DEPTHS" => Loc(key, "深处", "The Depths"),
            "THINGS_CFG_ACT_GLORY" => Loc(key, "荣耀", "Glory"),
            "THINGS_CFG_ACT_JOURNEY" => Loc(key, "征程", "The Journey"),
            "THINGS_CFG_ACT_JOURNEY_TRAIN" => Loc(key, "征程 · 列车专属", "The Journey · Railway"),
            "THINGS_CFG_ACT_COOP_SHARED" => Loc(key, "多人共享", "Co-op Shared"),
            "THINGS_CFG_ACT_ALL_SHARED" => Loc(key, "全幕通用", "All Acts Shared"),
            "THINGS_CFG_SEC_BOSSES" => Loc(key, "Boss", "Bosses"),
            "THINGS_CFG_SEC_VANILLA_ENCOUNTERS" => Loc(key, "原版章节新增遭遇", "Vanilla Act Encounters"),
            "THINGS_CFG_SEC_DEPTHS_WEAK" => Loc(key, "深处 · 弱敌遭遇", "Depths · Weak Encounters"),
            "THINGS_CFG_SEC_DEPTHS_REGULAR" => Loc(key, "深处 · 常规遭遇", "Depths · Regular Encounters"),
            "THINGS_CFG_SEC_DEPTHS_ELITE" => Loc(key, "深处 · 精英遭遇", "Depths · Elite Encounters"),
            "THINGS_CFG_SEC_JOURNEY_WEAK" => Loc(key, "征程 · 弱敌遭遇", "Journey · Weak Encounters"),
            "THINGS_CFG_SEC_JOURNEY_REGULAR" => Loc(key, "征程 · 长廊常规遭遇", "Journey · Corridor Regular Encounters"),
            "THINGS_CFG_SEC_JOURNEY_TRAIN" => Loc(key, "征程 · 列车专属遭遇", "Journey · Railway Encounters"),
            "THINGS_CFG_SEC_JOURNEY_ELITE" => Loc(key, "征程 · 长廊精英遭遇", "The Journey · Corridor Elite Encounters"),
            "THINGS_CFG_ROLE_WEAK" => Loc(key, "弱敌", "Weak"),
            "THINGS_CFG_ROLE_REGULAR" => Loc(key, "常规", "Regular"),
            "THINGS_CFG_ROLE_ELITE" => Loc(key, "精英", "Elite"),
            _ => Loc(key, key, key),
        };
    }

    public static (string Label, Color Accent) GetPotionPoolStyle(string poolGroupKey)
    {
        bool zh = IsChinese();
        return poolGroupKey.ToLowerInvariant() switch
        {
            "ironclad" => (zh ? "铁甲" : "Ironclad", new Color(0.86f, 0.34f, 0.28f, 1f)),
            "silent" => (zh ? "静默" : "Silent", new Color(0.32f, 0.78f, 0.44f, 1f)),
            "defect" => (zh ? "故障" : "Defect", new Color(0.34f, 0.74f, 0.94f, 1f)),
            "necrobinder" => (zh ? "亡灵" : "Necro", new Color(0.76f, 0.44f, 0.88f, 1f)),
            "regent" => (zh ? "储君" : "Regent", new Color(0.95f, 0.78f, 0.34f, 1f)),
            _ => (zh ? "通用" : "Shared", new Color(0.70f, 0.78f, 0.82f, 1f)),
        };
    }

    public static Font LoadFont(string path)
    {
        try
        {
            if (ResourceLoader.Exists(path))
            {
                Font? font = ResourceLoader.Load<Font>(path, null, ResourceLoader.CacheMode.Reuse);
                if (font != null)
                    return font;
            }
        }
        catch (Exception)
        {
            // Fallback below.
        }

        return ThemeDB.FallbackFont;
    }

    public static Texture2D? TryLoadTexture(string? path)
    {
        if (string.IsNullOrEmpty(path))
            return null;

        try
        {
            if (ResourceLoader.Exists(path))
                return ResourceLoader.Load<Texture2D>(path, null, ResourceLoader.CacheMode.Reuse);
        }
        catch (Exception)
        {
            // Ignore missing resources cleanly.
        }

        return null;
    }

    public static ShaderMaterial? CreateHsvMaterial(float h = 1.0f, float s = 1.0f, float v = 1.0f)
    {
        try
        {
            if (!ResourceLoader.Exists(HsvShaderPath))
                return null;

            Shader? shader = ResourceLoader.Load<Shader>(HsvShaderPath, null, ResourceLoader.CacheMode.Reuse);
            if (shader == null)
                return null;

            var mat = new ShaderMaterial { Shader = shader };
            mat.SetShaderParameter(ParamH, h);
            mat.SetShaderParameter(ParamS, s);
            mat.SetShaderParameter(ParamV, v);
            return mat;
        }
        catch (Exception)
        {
            return null;
        }
    }

    public static MegaLabel CreateMegaLabel(
        string text,
        int fontSize,
        Color color,
        bool bold = true,
        int minFontSize = 12,
        HorizontalAlignment hAlign = HorizontalAlignment.Left,
        VerticalAlignment vAlign = VerticalAlignment.Center,
        bool outline = true,
        int outlineSize = 4,
        bool spacedBold = false)
    {
        string fontPath = bold
            ? (spacedBold ? KreonBoldSpacedPath : KreonBoldPath)
            : KreonRegularPath;

        var label = new MegaLabel
        {
            Text = text,
            HorizontalAlignment = hAlign,
            VerticalAlignment = vAlign,
            AutoSizeEnabled = true,
            MinFontSize = Math.Min(minFontSize, fontSize),
            MaxFontSize = fontSize,
            MouseFilter = Control.MouseFilterEnum.Ignore,
        };

        label.AddThemeFontOverride(ThemeConstants.Label.Font, LoadFont(fontPath));
        label.AddThemeFontSizeOverride(ThemeConstants.Label.FontSize, fontSize);
        label.AddThemeColorOverride(ThemeConstants.Label.FontColor, color);
        label.AddThemeColorOverride(ThemeConstants.Label.FontShadowColor, new Color(0f, 0f, 0f, 0.55f));
        label.AddThemeConstantOverride("shadow_offset_x", 2);
        label.AddThemeConstantOverride("shadow_offset_y", 2);

        if (outline && outlineSize > 0)
        {
            label.AddThemeColorOverride(ThemeConstants.Label.FontOutlineColor, new Color(0.05f, 0.06f, 0.09f, 0.90f));
            label.AddThemeConstantOverride(ThemeConstants.Label.OutlineSize, outlineSize);
        }

        return label;
    }

    public static MegaRichTextLabel CreateMegaRichText(
        string text,
        int fontSize,
        Color color,
        bool useLineHeaderTheme = false,
        int minFontSize = 14)
    {
        var label = new MegaRichTextLabel
        {
            BbcodeEnabled = true,
            ScrollActive = false,
            FitContent = true,
            AutoSizeEnabled = false,
            MinFontSize = Math.Min(minFontSize, fontSize),
            MaxFontSize = fontSize,
            MouseFilter = Control.MouseFilterEnum.Ignore,
            VerticalAlignment = VerticalAlignment.Center,
        };

        if (useLineHeaderTheme && ResourceLoader.Exists(LineHeaderThemePath))
        {
            Theme? theme = ResourceLoader.Load<Theme>(LineHeaderThemePath, null, ResourceLoader.CacheMode.Reuse);
            if (theme != null)
                label.Theme = theme;
        }

        Font regular = LoadFont(KreonRegularPath);
        Font bold = LoadFont(KreonBoldPath);
        label.AddThemeFontOverride(ThemeConstants.RichTextLabel.NormalFont, regular);
        label.AddThemeFontOverride(ThemeConstants.RichTextLabel.BoldFont, bold);
        label.AddThemeFontOverride(ThemeConstants.RichTextLabel.ItalicsFont, regular);
        foreach (StringName sizeProp in ThemeConstants.RichTextLabel.AllFontSizes)
            label.AddThemeFontSizeOverride(sizeProp, fontSize);
        label.AddThemeColorOverride(ThemeConstants.RichTextLabel.DefaultColor, color);
        label.AddThemeColorOverride(ThemeConstants.RichTextLabel.FontShadowColor, new Color(0f, 0f, 0f, 0.50f));
        label.AddThemeConstantOverride("shadow_offset_x", 2);
        label.AddThemeConstantOverride("shadow_offset_y", 2);
        label.Text = text;
        return label;
    }

    public static ColorRect CreateDivider(float height = 2f)
    {
        return new ColorRect
        {
            CustomMinimumSize = new Vector2(0f, height),
            Color = DividerColor,
            MouseFilter = Control.MouseFilterEnum.Ignore,
            SizeFlagsHorizontal = Control.SizeFlags.ExpandFill,
        };
    }

    public static StyleBoxFlat CreatePanelStyle(
        Color bgColor,
        Color borderColor,
        int borderWidth = 1,
        int cornerRadius = 8,
        int padH = 12,
        int padV = 8,
        int shadowSize = 0,
        Color? shadowColor = null,
        Vector2? shadowOffset = null)
    {
        var style = new StyleBoxFlat
        {
            BgColor = bgColor,
            BorderColor = borderColor,
            BorderWidthLeft = borderWidth,
            BorderWidthTop = borderWidth,
            BorderWidthRight = borderWidth,
            BorderWidthBottom = borderWidth,
            CornerRadiusTopLeft = cornerRadius,
            CornerRadiusTopRight = cornerRadius,
            CornerRadiusBottomLeft = cornerRadius,
            CornerRadiusBottomRight = cornerRadius,
            ContentMarginLeft = padH,
            ContentMarginRight = padH,
            ContentMarginTop = padV,
            ContentMarginBottom = padV,
        };

        if (shadowSize > 0)
        {
            style.ShadowSize = shadowSize;
            style.ShadowColor = shadowColor ?? new Color(0f, 0f, 0f, 0.55f);
            style.ShadowOffset = shadowOffset ?? new Vector2(0f, 6f);
        }

        return style;
    }

    public static NSelectionReticle? AttachSelectionReticle(Control host, float expandPx = 6f)
    {
        if (host == null || !GodotObject.IsInstanceValid(host))
            return null;

        try
        {
            if (!ResourceLoader.Exists(SelectionReticleScenePath))
                return null;

            PackedScene? scene = ResourceLoader.Load<PackedScene>(
                SelectionReticleScenePath,
                null,
                ResourceLoader.CacheMode.Reuse);
            if (scene == null)
                return null;

            NSelectionReticle reticle = scene.Instantiate<NSelectionReticle>(PackedScene.GenEditState.Disabled);
            reticle.Name = "SelectionReticle";
            reticle.MouseFilter = Control.MouseFilterEnum.Ignore;
            host.AddChild(reticle);
            host.MoveChild(reticle, host.GetChildCount() - 1);

            reticle.SetAnchorsAndOffsetsPreset(Control.LayoutPreset.FullRect);
            reticle.OffsetLeft = -expandPx;
            reticle.OffsetTop = -expandPx;
            reticle.OffsetRight = expandPx;
            reticle.OffsetBottom = expandPx;

            void SyncPivot()
            {
                if (GodotObject.IsInstanceValid(reticle))
                    reticle.PivotOffset = reticle.Size * 0.5f;
            }

            reticle.Ready += SyncPivot;
            reticle.Resized += SyncPivot;
            host.Resized += SyncPivot;

            if (host is Container container)
            {
                container.SortChildren += () =>
                {
                    if (!GodotObject.IsInstanceValid(reticle) || !GodotObject.IsInstanceValid(container))
                        return;

                    reticle.Position = new Vector2(-expandPx, -expandPx);
                    reticle.Size = container.Size + new Vector2(expandPx * 2f, expandPx * 2f);
                    reticle.PivotOffset = reticle.Size * 0.5f;
                };
            }

            return reticle;
        }
        catch (Exception ex)
        {
            Log.Debug($"STS2_Things: failed to attach selection reticle: {ex.Message}");
            return null;
        }
    }

    public static Control CreateFeatheredGoldDivider(float height = 4f)
    {
        Texture2D? maskTex = TryLoadTexture(NoiseMaskLinesTexPath);
        if (maskTex == null)
            return CreateDivider(2f);

        var maskRect = new TextureRect
        {
            Name = "FeatheredGoldDivider",
            Texture = maskTex,
            ClipChildren = CanvasItem.ClipChildrenMode.Only,
            CustomMinimumSize = new Vector2(0f, height),
            SizeFlagsHorizontal = Control.SizeFlags.ExpandFill,
            MouseFilter = Control.MouseFilterEnum.Ignore,
            ExpandMode = TextureRect.ExpandModeEnum.IgnoreSize,
            StretchMode = TextureRect.StretchModeEnum.KeepAspectCovered,
        };

        var gradient = new Gradient
        {
            Offsets = [0.0f, 0.14f, 0.86f, 1.0f],
            Colors =
            [
                new Color(0.937f, 0.784f, 0.318f, 0.0f),
                new Color(0.937f, 0.784f, 0.318f, 0.78f),
                new Color(0.937f, 0.784f, 0.318f, 0.78f),
                new Color(0.937f, 0.784f, 0.318f, 0.0f),
            ],
        };
        var gradTex = new GradientTexture1D
        {
            Gradient = gradient,
            Width = 256,
        };

        var goldFill = new TextureRect
        {
            Name = "GoldGradient",
            Texture = gradTex,
            MouseFilter = Control.MouseFilterEnum.Ignore,
            ExpandMode = TextureRect.ExpandModeEnum.IgnoreSize,
            StretchMode = TextureRect.StretchModeEnum.Scale,
        };
        goldFill.SetAnchorsAndOffsetsPreset(Control.LayoutPreset.FullRect);
        maskRect.AddChild(goldFill);

        return maskRect;
    }

    public static PanelContainer CreateBadgePill(
        string text,
        Color bgColor,
        Color borderColor,
        Color textColor,
        int fontSize,
        out MegaLabel label)
    {
        var pill = new PanelContainer
        {
            MouseFilter = Control.MouseFilterEnum.Ignore,
            SizeFlagsVertical = Control.SizeFlags.ShrinkCenter,
            SizeFlagsHorizontal = Control.SizeFlags.ShrinkBegin,
        };
        pill.AddThemeStyleboxOverride(
            "panel",
            CreatePanelStyle(bgColor, borderColor, borderWidth: 1, cornerRadius: 6, padH: 8, padV: 2));

        label = CreateMegaLabel(
            text,
            fontSize,
            textColor,
            bold: true,
            minFontSize: Math.Max(10, fontSize - 3),
            hAlign: HorizontalAlignment.Center,
            outline: true,
            outlineSize: 2);
        label.AutoSizeEnabled = false;
        pill.AddChild(label);
        return pill;
    }

    public static PanelContainer CreateBadgePill(
        string text,
        Color bgColor,
        Color textColor,
        int fontSize,
        out MegaLabel label)
    {
        Color derivedBorder = new(textColor.R, textColor.G, textColor.B, 0.52f);
        return CreateBadgePill(text, bgColor, derivedBorder, textColor, fontSize, out label);
    }

    public static NButton CreateVanillaRibbonButton(
        string text,
        float width,
        float height,
        float hue,
        float saturation,
        float value,
        Action onPressed)
    {
        var minSize = new Vector2(width, height);
        int fontSize = Math.Clamp((int)Math.Round(height * 0.44f), 18, 28);
        var button = new NButton
        {
            CustomMinimumSize = minSize,
            SizeFlagsHorizontal = Control.SizeFlags.ShrinkCenter,
            SizeFlagsVertical = Control.SizeFlags.ShrinkCenter,
            FocusMode = Control.FocusModeEnum.All,
            PivotOffset = minSize * 0.5f,
        };

        var image = new TextureRect
        {
            Name = "Image",
            MouseFilter = Control.MouseFilterEnum.Ignore,
            ExpandMode = TextureRect.ExpandModeEnum.IgnoreSize,
            StretchMode = TextureRect.StretchModeEnum.KeepAspectCentered,
            Texture = TryLoadTexture(RewardSkipButtonTexPath),
            Material = CreateHsvMaterial(hue, saturation, value),
        };
        image.SetAnchorsAndOffsetsPreset(Control.LayoutPreset.FullRect);
        button.AddChild(image);

        var label = CreateMegaLabel(
            text,
            fontSize,
            new Color(0.91f, 0.86359f, 0.7462f, 1f),
            bold: true,
            minFontSize: 14,
            hAlign: HorizontalAlignment.Center,
            vAlign: VerticalAlignment.Center,
            outline: true,
            outlineSize: 10,
            spacedBold: true);
        label.Name = "Label";
        label.AddThemeColorOverride(ThemeConstants.Label.FontOutlineColor, new Color(0.08f, 0.14f, 0.18f, 1f));
        label.AddThemeColorOverride(ThemeConstants.Label.FontShadowColor, new Color(0f, 0f, 0f, 0.28f));
        label.AddThemeConstantOverride("shadow_offset_x", 4);
        label.AddThemeConstantOverride("shadow_offset_y", 3);
        label.SetAnchorsAndOffsetsPreset(Control.LayoutPreset.FullRect);
        button.AddChild(label);

        NSelectionReticle? reticle = AttachSelectionReticle(button, 4f);

        Tween? scaleTween = null;
        void TweenScale(Vector2 target, double duration)
        {
            if (!GodotObject.IsInstanceValid(button) || !button.IsInsideTree())
                return;
            scaleTween?.Kill();
            scaleTween = button.CreateTween();
            scaleTween.TweenProperty(button, "scale", target, duration)
                .SetEase(Tween.EaseType.Out)
                .SetTrans(Tween.TransitionType.Expo);
        }

        bool isFocused = false;
        button.Resized += () => button.PivotOffset = button.Size * 0.5f;
        button.Connect(NClickableControl.SignalName.Focused, Callable.From<NClickableControl>(_ =>
        {
            if (!button.IsEnabled)
                return;
            isFocused = true;
            TweenScale(Vector2.One * 1.05f, 0.06);
            reticle?.OnSelect();
        }));
        button.Connect(NClickableControl.SignalName.Unfocused, Callable.From<NClickableControl>(_ =>
        {
            isFocused = false;
            TweenScale(Vector2.One, 0.25);
            reticle?.OnDeselect();
        }));
        button.TreeExiting += () => reticle?.OnDeselect();
        button.Connect(NClickableControl.SignalName.MousePressed, Callable.From<InputEvent>(ev =>
        {
            if (ev is InputEventMouseButton { ButtonIndex: MouseButton.Left })
                TweenScale(Vector2.One * 0.95f, 0.12);
        }));
        button.Connect(NClickableControl.SignalName.MouseReleased, Callable.From<InputEvent>(ev =>
        {
            if (ev is InputEventMouseButton { ButtonIndex: MouseButton.Left })
                TweenScale(isFocused ? Vector2.One * 1.05f : Vector2.One, 0.08);
        }));
        button.Connect(NClickableControl.SignalName.Released, Callable.From<NClickableControl>(_ => onPressed()));
        return button;
    }

    public static NButton CreateVanillaSettingsButton(
        string text,
        Vector2 minSize,
        Action onPressed,
        float hsvH = 0.82f,
        float hsvS = 1.4f,
        float hsvV = 0.8f,
        int fontSize = 26)
    {
        var button = new NButton
        {
            CustomMinimumSize = minSize,
            SizeFlagsHorizontal = Control.SizeFlags.ShrinkEnd,
            SizeFlagsVertical = Control.SizeFlags.ShrinkCenter,
            FocusMode = Control.FocusModeEnum.All,
            PivotOffset = minSize * 0.5f,
        };

        var image = new TextureRect
        {
            Name = "Image",
            MouseFilter = Control.MouseFilterEnum.Ignore,
            ExpandMode = TextureRect.ExpandModeEnum.IgnoreSize,
            StretchMode = TextureRect.StretchModeEnum.KeepAspectCentered,
            Texture = TryLoadTexture(RewardSkipButtonTexPath),
            Material = CreateHsvMaterial(hsvH, hsvS, hsvV),
        };
        image.SetAnchorsAndOffsetsPreset(Control.LayoutPreset.FullRect);
        button.AddChild(image);

        var label = CreateMegaLabel(
            text,
            fontSize,
            new Color(0.91f, 0.86359f, 0.7462f, 1f),
            bold: true,
            minFontSize: 15,
            hAlign: HorizontalAlignment.Center,
            vAlign: VerticalAlignment.Center,
            outline: true,
            outlineSize: 10,
            spacedBold: true);
        label.Name = "Label";
        label.AddThemeColorOverride(ThemeConstants.Label.FontOutlineColor, new Color(0.1274f, 0.26f, 0.14066f, 1f));
        label.AddThemeColorOverride(ThemeConstants.Label.FontShadowColor, new Color(0f, 0f, 0f, 0.28f));
        label.AddThemeConstantOverride("shadow_offset_x", 4);
        label.AddThemeConstantOverride("shadow_offset_y", 3);
        label.SetAnchorsAndOffsetsPreset(Control.LayoutPreset.FullRect);
        button.AddChild(label);

        NSelectionReticle? reticle = AttachSelectionReticle(button, 4f);

        Tween? scaleTween = null;
        void TweenScale(Vector2 target, double duration)
        {
            if (!GodotObject.IsInstanceValid(button) || !button.IsInsideTree())
                return;
            scaleTween?.Kill();
            scaleTween = button.CreateTween();
            scaleTween.TweenProperty(button, "scale", target, duration)
                .SetEase(Tween.EaseType.Out)
                .SetTrans(Tween.TransitionType.Expo);
        }

        bool isFocused = false;
        button.Resized += () => button.PivotOffset = button.Size * 0.5f;
        button.Connect(NClickableControl.SignalName.Focused, Callable.From<NClickableControl>(_ =>
        {
            if (!button.IsEnabled)
                return;
            isFocused = true;
            TweenScale(Vector2.One * 1.05f, 0.06);
            reticle?.OnSelect();
        }));
        button.Connect(NClickableControl.SignalName.Unfocused, Callable.From<NClickableControl>(_ =>
        {
            isFocused = false;
            TweenScale(Vector2.One, 0.25);
            reticle?.OnDeselect();
        }));
        button.TreeExiting += () => reticle?.OnDeselect();
        button.Connect(NClickableControl.SignalName.MousePressed, Callable.From<InputEvent>(ev =>
        {
            if (ev is InputEventMouseButton { ButtonIndex: MouseButton.Left })
                TweenScale(Vector2.One * 0.95f, 0.12);
        }));
        button.Connect(NClickableControl.SignalName.MouseReleased, Callable.From<InputEvent>(ev =>
        {
            if (ev is InputEventMouseButton { ButtonIndex: MouseButton.Left })
                TweenScale(isFocused ? Vector2.One * 1.05f : Vector2.One, 0.08);
        }));
        button.Connect(NClickableControl.SignalName.Released, Callable.From<NClickableControl>(_ => onPressed()));
        return button;
    }

    public static NTickbox CreateVanillaTickbox(
        bool initialValue,
        Action<bool> onToggled,
        out Action<bool> setValueSilent)
    {
        var tickbox = new NTickbox
        {
            CustomMinimumSize = new Vector2(80f, 56f),
            SizeFlagsHorizontal = Control.SizeFlags.ShrinkEnd,
            SizeFlagsVertical = Control.SizeFlags.ShrinkCenter,
            FocusMode = Control.FocusModeEnum.All,
            MouseFilter = Control.MouseFilterEnum.Stop,
        };

        Control visuals;
        PackedScene? tickboxScene = ResourceLoader.Exists(TickboxScenePath)
            ? ResourceLoader.Load<PackedScene>(TickboxScenePath, null, ResourceLoader.CacheMode.Reuse)
            : null;

        if (tickboxScene != null)
        {
            visuals = tickboxScene.Instantiate<Control>(PackedScene.GenEditState.Disabled);
            if (visuals.Material is ShaderMaterial existingMat)
                visuals.Material = (ShaderMaterial)existingMat.Duplicate();
        }
        else
        {
            // Minimal fallback hierarchy if tickbox.tscn is unavailable in stripped probes.
            visuals = new Control
            {
                CustomMinimumSize = new Vector2(64f, 64f),
                Material = CreateHsvMaterial(1f, 1f, 1f),
                MouseFilter = Control.MouseFilterEnum.Ignore,
            };
            var ticked = new ColorRect { Name = "Ticked", Color = StsColors.gold, MouseFilter = Control.MouseFilterEnum.Ignore };
            ticked.SetAnchorsAndOffsetsPreset(Control.LayoutPreset.FullRect);
            var unticked = new ColorRect { Name = "NotTicked", Color = new Color(0.25f, 0.28f, 0.34f, 0.9f), MouseFilter = Control.MouseFilterEnum.Ignore };
            unticked.SetAnchorsAndOffsetsPreset(Control.LayoutPreset.FullRect);
            visuals.AddChild(ticked);
            visuals.AddChild(unticked);
        }

        visuals.Name = "TickboxVisuals";
        visuals.SetAnchorsPreset(Control.LayoutPreset.Center);
        visuals.OffsetLeft = -32f;
        visuals.OffsetTop = -32f;
        visuals.OffsetRight = 32f;
        visuals.OffsetBottom = 32f;
        tickbox.AddChild(visuals);
        visuals.Owner = tickbox;
        visuals.UniqueNameInOwner = true;

        NSelectionReticle? reticle = AttachSelectionReticle(tickbox, 2f);
        tickbox.Connect(NClickableControl.SignalName.Focused, Callable.From<NClickableControl>(_ =>
        {
            if (tickbox.IsEnabled)
                reticle?.OnSelect();
        }));
        tickbox.Connect(NClickableControl.SignalName.Unfocused, Callable.From<NClickableControl>(_ =>
        {
            reticle?.OnDeselect();
        }));
        tickbox.TreeExiting += () => reticle?.OnDeselect();

        bool desiredValue = initialValue;
        bool suppress = false;

        tickbox.Ready += () =>
        {
            suppress = true;
            try
            {
                tickbox.IsTicked = desiredValue;
            }
            finally
            {
                suppress = false;
            }
        };

        tickbox.Connect(NTickbox.SignalName.Toggled, Callable.From<NTickbox>(tb =>
        {
            desiredValue = tb.IsTicked;
            if (!suppress)
                onToggled(tb.IsTicked);
        }));

        setValueSilent = value =>
        {
            desiredValue = value;
            if (!GodotObject.IsInstanceValid(tickbox) || !tickbox.IsNodeReady())
                return;

            suppress = true;
            try
            {
                if (tickbox.IsTicked != value)
                    tickbox.IsTicked = value;
            }
            finally
            {
                suppress = false;
            }
        };

        return tickbox;
    }

    public static bool TrySetClipboard(string text)
    {
        if (text == null)
            return false;

        try
        {
            if (string.Equals(DisplayServer.GetName(), "headless", StringComparison.OrdinalIgnoreCase))
                return false;

            DisplayServer.ClipboardSet(text);
            return true;
        }
        catch (Exception)
        {
            return false;
        }
    }

    public static string? TryGetClipboard()
    {
        try
        {
            if (string.Equals(DisplayServer.GetName(), "headless", StringComparison.OrdinalIgnoreCase))
                return null;

            string text = DisplayServer.ClipboardGet();
            return string.IsNullOrWhiteSpace(text) ? null : text;
        }
        catch (Exception)
        {
            return null;
        }
    }

    public static NSlider CreateVanillaSlider(double maxValue, double step, float width)
        => CreateVanillaSlider(maxValue, step, width, out _);

    public static NSlider CreateVanillaSlider(
        double maxValue,
        double step,
        float width,
        out NSelectionReticle? reticle)
    {
        NSlider slider;
        PackedScene? sliderScene = ResourceLoader.Exists(VolumeSliderScenePath)
            ? ResourceLoader.Load<PackedScene>(VolumeSliderScenePath, null, ResourceLoader.CacheMode.Reuse)
            : null;

        if (sliderScene != null)
        {
            slider = sliderScene.Instantiate<NSlider>(PackedScene.GenEditState.Disabled);
        }
        else
        {
            slider = new NSlider();
            var handle = new ColorRect
            {
                Name = "Handle",
                CustomMinimumSize = new Vector2(24f, 24f),
                Color = StsColors.gold,
                MouseFilter = Control.MouseFilterEnum.Ignore,
            };
            slider.AddChild(handle);
            handle.Owner = slider;
            handle.UniqueNameInOwner = true;
        }

        slider.MinValue = 0.0;
        slider.MaxValue = maxValue;
        slider.Step = step;
        slider.Rounded = true;
        slider.CustomMinimumSize = new Vector2(width, 32f);
        slider.SizeFlagsVertical = Control.SizeFlags.ShrinkCenter;
        slider.ClipContents = false;
        slider.MouseFilter = Control.MouseFilterEnum.Stop;
        slider.FocusMode = Control.FocusModeEnum.All;

        reticle = AttachSelectionReticle(slider, 2f);
        NSelectionReticle? capturedReticle = reticle;
        slider.MouseEntered += () =>
        {
            if (slider.FocusMode != Control.FocusModeEnum.None)
                capturedReticle?.OnSelect();
        };
        slider.MouseExited += () =>
        {
            if (!slider.HasFocus())
                capturedReticle?.OnDeselect();
        };
        slider.FocusEntered += () =>
        {
            if (slider.FocusMode != Control.FocusModeEnum.None)
                capturedReticle?.OnSelect();
        };
        slider.FocusExited += () => capturedReticle?.OnDeselect();
        slider.TreeExiting += () => capturedReticle?.OnDeselect();

        // Support keyboard / gamepad directional stepping (NSlider inherits Godot.Range directly).
        slider.GuiInput += ev =>
        {
            if (slider.FocusMode == Control.FocusModeEnum.None)
                return;

            if (ev.IsActionPressed(MegaInput.left))
            {
                slider.Value = Math.Max(slider.MinValue, slider.Value - slider.Step);
                slider.AcceptEvent();
            }
            else if (ev.IsActionPressed(MegaInput.right))
            {
                slider.Value = Math.Min(slider.MaxValue, slider.Value + slider.Step);
                slider.AcceptEvent();
            }
        };

        return slider;
    }

    public static NMegaLineEdit CreateStyledLineEdit(string placeholder, float minWidth, float height = 46f)
        => CreateStyledLineEdit(placeholder, minWidth, height, out _);

    public static NMegaLineEdit CreateStyledLineEdit(
        string placeholder,
        float minWidth,
        float height,
        out NSelectionReticle? reticle)
    {
        var edit = new NMegaLineEdit
        {
            PlaceholderText = placeholder,
            CustomMinimumSize = new Vector2(minWidth, height),
            SizeFlagsVertical = Control.SizeFlags.ShrinkCenter,
            SelectAllOnFocus = true,
            ClearButtonEnabled = true,
            CaretBlink = true,
            FocusMode = Control.FocusModeEnum.All,
            MouseFilter = Control.MouseFilterEnum.Stop,
        };

        edit.AddThemeStyleboxOverride(
            "normal",
            CreatePanelStyle(
                new Color(0.055f, 0.072f, 0.098f, 0.96f),
                new Color(0.46f, 0.54f, 0.64f, 0.52f),
                borderWidth: 2,
                cornerRadius: 8,
                padH: 14,
                padV: 6));
        edit.AddThemeStyleboxOverride(
            "focus",
            CreatePanelStyle(
                new Color(0.072f, 0.094f, 0.128f, 0.98f),
                CardBorderHover,
                borderWidth: 2,
                cornerRadius: 8,
                padH: 14,
                padV: 6));
        edit.AddThemeStyleboxOverride(
            "read_only",
            CreatePanelStyle(
                new Color(0.048f, 0.058f, 0.078f, 0.88f),
                CardBorderOff,
                borderWidth: 2,
                cornerRadius: 8,
                padH: 14,
                padV: 6));

        edit.AddThemeFontOverride(ThemeConstants.LineEdit.Font, LoadFont(KreonRegularPath));
        edit.AddThemeFontSizeOverride("font_size", 18);
        edit.AddThemeColorOverride("font_color", StsColors.cream);
        edit.AddThemeColorOverride("font_uneditable_color", new Color(0.74f, 0.78f, 0.84f, 0.88f));
        edit.AddThemeColorOverride("font_placeholder_color", new Color(0.56f, 0.62f, 0.70f, 0.78f));
        edit.AddThemeColorOverride("caret_color", StsColors.gold);
        edit.AddThemeColorOverride("selection_color", new Color(0.79f, 0.65f, 0.33f, 0.36f));
        edit.AddThemeColorOverride("clear_button_color", new Color(0.72f, 0.76f, 0.82f, 0.80f));
        edit.AddThemeColorOverride("clear_button_color_pressed", StsColors.gold);

        reticle = AttachSelectionReticle(edit, 3f);
        NSelectionReticle? capturedReticle = reticle;
        edit.MouseEntered += () =>
        {
            if (edit.FocusMode != Control.FocusModeEnum.None)
                capturedReticle?.OnSelect();
        };
        edit.MouseExited += () =>
        {
            if (!edit.HasFocus())
                capturedReticle?.OnDeselect();
        };
        edit.FocusEntered += () =>
        {
            if (edit.FocusMode != Control.FocusModeEnum.None)
                capturedReticle?.OnSelect();
        };
        edit.FocusExited += () => capturedReticle?.OnDeselect();
        edit.TreeExiting += () => capturedReticle?.OnDeselect();

        return edit;
    }

    public static NButton CreateCompactPresetPill(
        string text,
        Action onClick,
        float minWidth = 66f,
        float height = 34f)
        => CreateCompactPresetPill(text, onClick, out _, out _, minWidth, height);

    public static NButton CreateCompactPresetPill(
        string text,
        Action onClick,
        out Action<bool> setActive,
        out NSelectionReticle? reticle,
        float minWidth = 66f,
        float height = 34f)
    {
        var minSize = new Vector2(minWidth, height);
        var button = new NButton
        {
            CustomMinimumSize = minSize,
            SizeFlagsHorizontal = Control.SizeFlags.ShrinkCenter,
            SizeFlagsVertical = Control.SizeFlags.ShrinkCenter,
            FocusMode = Control.FocusModeEnum.All,
            MouseFilter = Control.MouseFilterEnum.Stop,
            PivotOffset = minSize * 0.5f,
        };

        StyleBoxFlat normalStyle = CreatePanelStyle(
            new Color(0.092f, 0.118f, 0.154f, 0.94f),
            new Color(0.44f, 0.50f, 0.58f, 0.50f),
            borderWidth: 2,
            cornerRadius: 7,
            padH: 8,
            padV: 2);
        StyleBoxFlat hoverStyle = CreatePanelStyle(
            new Color(0.145f, 0.185f, 0.240f, 0.98f),
            CardBorderHover,
            borderWidth: 2,
            cornerRadius: 7,
            padH: 8,
            padV: 2);
        StyleBoxFlat activeStyle = CreatePanelStyle(
            new Color(0.200f, 0.165f, 0.088f, 0.96f),
            CardBorderForced,
            borderWidth: 2,
            cornerRadius: 7,
            padH: 8,
            padV: 2);
        StyleBoxFlat activeHoverStyle = CreatePanelStyle(
            new Color(0.250f, 0.205f, 0.110f, 0.98f),
            new Color(1.0f, 0.88f, 0.44f, 1.0f),
            borderWidth: 2,
            cornerRadius: 7,
            padH: 8,
            padV: 2);

        var bgPanel = new Panel
        {
            Name = "PillBackground",
            MouseFilter = Control.MouseFilterEnum.Ignore,
        };
        bgPanel.SetAnchorsAndOffsetsPreset(Control.LayoutPreset.FullRect);
        bgPanel.AddThemeStyleboxOverride("panel", normalStyle);
        button.AddChild(bgPanel);

        MegaLabel label = CreateMegaLabel(
            text,
            15,
            StsColors.cream,
            bold: true,
            minFontSize: 12,
            hAlign: HorizontalAlignment.Center,
            vAlign: VerticalAlignment.Center,
            outline: true,
            outlineSize: 3);
        label.Name = "Label";
        label.AutoSizeEnabled = false;
        label.SetAnchorsAndOffsetsPreset(Control.LayoutPreset.FullRect);
        button.AddChild(label);

        reticle = AttachSelectionReticle(button, 3f);
        NSelectionReticle? capturedReticle = reticle;

        bool isActive = false;
        bool isFocused = false;
        Tween? scaleTween = null;

        void ApplyStyle()
        {
            if (!GodotObject.IsInstanceValid(bgPanel) || !GodotObject.IsInstanceValid(label))
                return;

            StyleBoxFlat style = isActive
                ? (isFocused ? activeHoverStyle : activeStyle)
                : (isFocused ? hoverStyle : normalStyle);
            bgPanel.AddThemeStyleboxOverride("panel", style);
            label.AddThemeColorOverride(ThemeConstants.Label.FontColor, isActive ? StsColors.gold : StsColors.cream);
        }

        void TweenScale(Vector2 target, double duration)
        {
            if (!GodotObject.IsInstanceValid(button) || !button.IsInsideTree())
                return;
            scaleTween?.Kill();
            scaleTween = button.CreateTween();
            scaleTween.TweenProperty(button, "scale", target, duration)
                .SetEase(Tween.EaseType.Out)
                .SetTrans(Tween.TransitionType.Expo);
        }

        setActive = active =>
        {
            if (isActive == active)
                return;
            isActive = active;
            ApplyStyle();
        };

        button.Resized += () => button.PivotOffset = button.Size * 0.5f;
        button.Connect(NClickableControl.SignalName.Focused, Callable.From<NClickableControl>(_ =>
        {
            if (!button.IsEnabled)
                return;
            isFocused = true;
            ApplyStyle();
            TweenScale(Vector2.One * 1.04f, 0.06);
            capturedReticle?.OnSelect();
        }));
        button.Connect(NClickableControl.SignalName.Unfocused, Callable.From<NClickableControl>(_ =>
        {
            isFocused = false;
            ApplyStyle();
            TweenScale(Vector2.One, 0.20);
            capturedReticle?.OnDeselect();
        }));
        button.TreeExiting += () => capturedReticle?.OnDeselect();
        button.Connect(NClickableControl.SignalName.MousePressed, Callable.From<InputEvent>(ev =>
        {
            if (button.IsEnabled && ev is InputEventMouseButton { ButtonIndex: MouseButton.Left })
                TweenScale(Vector2.One * 0.95f, 0.10);
        }));
        button.Connect(NClickableControl.SignalName.MouseReleased, Callable.From<InputEvent>(ev =>
        {
            if (ev is InputEventMouseButton { ButtonIndex: MouseButton.Left })
                TweenScale(isFocused && button.IsEnabled ? Vector2.One * 1.04f : Vector2.One, 0.08);
        }));
        button.Connect(NClickableControl.SignalName.Released, Callable.From<NClickableControl>(_ =>
        {
            if (button.IsEnabled)
                onClick();
        }));

        return button;
    }

    public static void PlayUiClick()
    {
        try
        {
            SfxCmd.Play("event:/sfx/ui/clicks/ui_click");
        }
        catch (Exception)
        {
            // Ignore in headless/non-audio environments.
        }
    }

    public static void PlayUiHover()
    {
        try
        {
            SfxCmd.Play("event:/sfx/ui/clicks/ui_hover");
        }
        catch (Exception)
        {
            // Ignore in headless/non-audio environments.
        }
    }

    public static void PlayUiBack()
    {
        try
        {
            SfxCmd.Play("event:/sfx/ui/clicks/ui_back");
        }
        catch (Exception)
        {
            // Ignore in headless/non-audio environments.
        }
    }

    private static Control? _pinnedHoverTipOwner;

    public static Control? PinnedHoverTipOwner => _pinnedHoverTipOwner;

    public static void PinHoverTip(Control owner, Action showTip)
    {
        DismissPinnedHoverTip();
        if (!GodotObject.IsInstanceValid(owner) || !owner.IsInsideTree())
            return;

        showTip();
        _pinnedHoverTipOwner = owner;
    }

    public static void DismissPinnedHoverTip(Control? exceptOwner = null)
    {
        Control? pinned = _pinnedHoverTipOwner;
        if (pinned == null || ReferenceEquals(pinned, exceptOwner))
            return;

        _pinnedHoverTipOwner = null;
        if (GodotObject.IsInstanceValid(pinned))
            HideHoverTips(pinned);
    }

    public static void ShowHoverTip(Control owner, IHoverTip tip)
    {
        ShowHoverTips(owner, [tip]);
    }

    public static void ShowHoverTips(Control owner, IEnumerable<IHoverTip> tips)
    {
        try
        {
            if (NGame.Instance == null || !GodotObject.IsInstanceValid(owner) || !owner.IsInsideTree())
                return;

            HoverTipAlignment alignment = HoverTip.GetHoverTipAlignment(owner);
            NHoverTipSet.CreateAndShow(owner, tips, alignment);
        }
        catch (Exception)
        {
            // Hover tips are purely presentational; never break interaction if unavailable.
        }
    }

    public static void HideHoverTips(Control owner)
    {
        if (ReferenceEquals(_pinnedHoverTipOwner, owner))
            _pinnedHoverTipOwner = null;

        try
        {
            if (GodotObject.IsInstanceValid(owner))
                NHoverTipSet.Remove(owner);
        }
        catch (Exception)
        {
            // Ignore cleanup errors during tree teardown.
        }
    }

    public static HoverTip? TryCreateHoverTip(LocString? titleLoc, string description, Texture2D? icon = null)
    {
        try
        {
            if (titleLoc != null && !titleLoc.IsEmpty && LocManager.Instance != null && titleLoc.Exists())
                return new HoverTip(titleLoc, description, icon);
        }
        catch (Exception)
        {
            // Fall through.
        }

        try
        {
            if (LocManager.Instance != null && LocString.Exists(SettingsUiTable, "THINGS_CFG_PAGE_TITLE"))
                return new HoverTip(new LocString(SettingsUiTable, "THINGS_CFG_PAGE_TITLE"), description, icon);
        }
        catch (Exception)
        {
            // Fall through.
        }

        return null;
    }

    public static void AttachClickAndHoverHandlers(
        Control target,
        Func<bool>? isInteractiveForHover,
        Action<bool> onHoverVisualChanged,
        Action? onShowHoverTip,
        Action? onLeftClick,
        Action? onRightClick = null)
    {
        Vector2? leftPressPos = null;
        Vector2? leftPressCanvasMousePos = null;
        Vector2? leftPressTargetPos = null;
        Vector2? rightPressPos = null;
        const float dragThresholdSq = 144f; // 12px drag threshold so vertical drag-scrolling never misfires a click.
        const double longPressSeconds = 0.45;

        int longPressGen = 0;
        bool longPressHandled = false;

        void CancelLongPress()
        {
            unchecked { longPressGen++; }
        }

        target.MouseEntered += () =>
        {
            if (isInteractiveForHover == null || isInteractiveForHover())
            {
                onHoverVisualChanged(true);
                PlayUiHover();
            }
            if (!ThingsModConfig.IsMobileModeEnabled)
                onShowHoverTip?.Invoke();
        };

        target.MouseExited += () =>
        {
            CancelLongPress();
            leftPressPos = null;
            leftPressCanvasMousePos = null;
            leftPressTargetPos = null;
            rightPressPos = null;
            longPressHandled = false;
            onHoverVisualChanged(false);
            HideHoverTips(target);
        };

        target.FocusEntered += () =>
        {
            if (ThingsModConfig.IsMobileModeEnabled)
                return;

            if (isInteractiveForHover == null || isInteractiveForHover())
                onHoverVisualChanged(true);
            onShowHoverTip?.Invoke();
        };

        target.FocusExited += () =>
        {
            CancelLongPress();
            onHoverVisualChanged(false);
            HideHoverTips(target);
        };

        target.TreeExiting += () =>
        {
            CancelLongPress();
            leftPressPos = null;
            leftPressCanvasMousePos = null;
            leftPressTargetPos = null;
            rightPressPos = null;
            longPressHandled = false;
            HideHoverTips(target);
        };

        target.GuiInput += ev =>
        {
            if (ev is InputEventMouseMotion mm)
            {
                if (ThingsModConfig.IsMobileModeEnabled &&
                    leftPressPos is { } pressStart &&
                    pressStart.DistanceSquaredTo(mm.GlobalPosition) > dragThresholdSq)
                {
                    CancelLongPress();
                    leftPressPos = null;
                    leftPressCanvasMousePos = null;
                    leftPressTargetPos = null;
                    onHoverVisualChanged(false);
                }
                return;
            }

            if (ev is InputEventMouseButton mb)
            {
                if (mb.ButtonIndex == MouseButton.Left)
                {
                    if (mb.Pressed)
                    {
                        leftPressPos = mb.GlobalPosition;
                        longPressHandled = false;

                        if (ThingsModConfig.IsMobileModeEnabled)
                        {
                            DismissPinnedHoverTip(exceptOwner: target);
                            leftPressCanvasMousePos = target.GetGlobalMousePosition();
                            leftPressTargetPos = target.GlobalPosition;
                            CancelLongPress();

                            if (onRightClick != null || onShowHoverTip != null)
                            {
                                int gen = longPressGen;
                                SceneTreeTimer? timer = target.GetTree()?.CreateTimer(longPressSeconds, processAlways: true);
                                if (timer != null)
                                {
                                    timer.Timeout += () =>
                                    {
                                        if (gen != longPressGen || !leftPressPos.HasValue)
                                            return;
                                        if (!ThingsModConfig.IsMobileModeEnabled)
                                            return;
                                        if (!GodotObject.IsInstanceValid(target) ||
                                            !target.IsInsideTree() ||
                                            !target.IsVisibleInTree())
                                            return;

                                        bool pointerDragged = leftPressCanvasMousePos is { } startCanvas &&
                                            startCanvas.DistanceSquaredTo(target.GetGlobalMousePosition()) > dragThresholdSq;
                                        bool scrollMoved = leftPressTargetPos is { } startTarget &&
                                            startTarget.DistanceSquaredTo(target.GlobalPosition) > dragThresholdSq;
                                        if (pointerDragged || scrollMoved)
                                        {
                                            CancelLongPress();
                                            leftPressPos = null;
                                            leftPressCanvasMousePos = null;
                                            leftPressTargetPos = null;
                                            onHoverVisualChanged(false);
                                            return;
                                        }

                                        longPressHandled = true;
                                        leftPressPos = null;
                                        leftPressCanvasMousePos = null;
                                        leftPressTargetPos = null;

                                        if (onRightClick != null)
                                        {
                                            DismissPinnedHoverTip();
                                            onHoverVisualChanged(false);
                                            HideHoverTips(target);
                                            PlayUiClick();
                                            onRightClick();
                                        }
                                        else if (onShowHoverTip != null)
                                        {
                                            onHoverVisualChanged(false);
                                            PlayUiHover();
                                            PinHoverTip(target, onShowHoverTip);
                                        }
                                    };
                                }
                            }
                        }
                    }
                    else
                    {
                        CancelLongPress();
                        bool wasLongPress = longPressHandled;
                        longPressHandled = false;
                        Vector2? startPos = leftPressPos;
                        Vector2? startTargetPos = leftPressTargetPos;
                        leftPressPos = null;
                        leftPressCanvasMousePos = null;
                        leftPressTargetPos = null;

                        if (wasLongPress)
                        {
                            // Long-press already opened tuning or pinned tooltip; do not toggle on finger-up,
                            // and let release propagate so NScrollableContainer clears its drag state cleanly.
                            return;
                        }

                        bool mobile = ThingsModConfig.IsMobileModeEnabled;
                        bool withinDrag = startPos is { } start &&
                            start.DistanceSquaredTo(mb.GlobalPosition) <= dragThresholdSq;
                        bool withinScroll = !mobile ||
                            startTargetPos is not { } targetStart ||
                            targetStart.DistanceSquaredTo(target.GlobalPosition) <= dragThresholdSq;

                        if (withinDrag && withinScroll)
                        {
                            if (mobile)
                            {
                                DismissPinnedHoverTip();
                                onHoverVisualChanged(false);
                                HideHoverTips(target);
                            }

                            if (onLeftClick != null && (isInteractiveForHover == null || isInteractiveForHover()))
                            {
                                PlayUiClick();
                                onLeftClick();
                                // Never accept left-button release here: left-button press was left
                                // unhandled so NScrollableContainer could start drag-scrolling, so
                                // release must always bubble up to clear NScrollableContainer._isDragging.
                            }

                            if (mobile)
                                onHoverVisualChanged(false);
                        }
                        else if (mobile)
                        {
                            onHoverVisualChanged(false);
                        }
                    }
                }
                else if (mb.ButtonIndex == MouseButton.Right && onRightClick != null)
                {
                    if (mb.Pressed)
                    {
                        rightPressPos = mb.GlobalPosition;
                    }
                    else if (rightPressPos is { } start &&
                             start.DistanceSquaredTo(mb.GlobalPosition) <= dragThresholdSq)
                    {
                        rightPressPos = null;
                        PlayUiClick();
                        onRightClick();
                        target.AcceptEvent();
                    }
                    else
                    {
                        rightPressPos = null;
                    }
                }
                return;
            }

            if (ev.IsEcho())
                return;

            if (onLeftClick != null &&
                (ev.IsActionPressed(MegaInput.select) || ev.IsActionPressed(UiAcceptAction)))
            {
                if (isInteractiveForHover == null || isInteractiveForHover())
                {
                    PlayUiClick();
                    onLeftClick();
                    target.AcceptEvent();
                }
                return;
            }

            if (onRightClick != null &&
                (ev.IsActionPressed(MegaInput.peek) ||
                 ev is InputEventKey { Pressed: true, Echo: false, Keycode: Key.Menu }))
            {
                PlayUiClick();
                onRightClick();
                target.AcceptEvent();
            }
        };
    }
}
