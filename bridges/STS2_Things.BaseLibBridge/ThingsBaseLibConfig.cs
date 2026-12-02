using System.Reflection;
using BaseLib.Config;
using BaseLib.Config.UI;
using Godot;
using MegaCrit.Sts2.Core.Localization;

namespace STS2_Things.BaseLibBridge;

/// <summary>
/// BaseLib 左侧模组列表中的《尖塔：琐事》启动器页（可选集成，非前置依赖）。
///
/// 直接继承 <see cref="ModConfig"/> 且不声明任何 static 配置属性：
///   - BaseLib 不持有重复配置字段，也不会覆盖写入 <c>user://mod_configs/STS2_Things.cfg</c>；
///   - RitsuLib 的 BaseLibMirrorSource 因 0 属性（外加主模组 DisableSources 元数据）自动跳过镜像；
///   - 在 BaseLib 左侧列表显式点击本项时，由 <see cref="BridgeEntry"/> 的 Harmony Postfix 直接跳转到
///     主模组统一可视化配置页；此处的原生启动卡片用于返回回退与状态概览展示。
/// </summary>
public sealed class ThingsBaseLibConfig : ModConfig
{
    private const string Table = "settings_ui";
    private const string MainAssemblyName = "STS2_Things";
    private const string ConfigTypeName = "STS2_Things.Config.ThingsModConfig";
    private const string HoverTipTexPath = "res://images/ui/hover_tip.png";
    private const string TinyNinePatchTexPath = "res://images/ui/tiny_nine_patch.png";

    private static EventInfo? _configChangedEvent;
    private static bool _configChangedEventResolved;

    public override bool VisibleInModList() => true;

    public override void SetupConfigUI(Control optionContainer)
    {
        var card = new PanelContainer
        {
            Name = "ThingsVisualConfigLauncherCard",
            SizeFlagsHorizontal = Control.SizeFlags.ExpandFill,
            MouseFilter = Control.MouseFilterEnum.Pass,
        };
        card.AddThemeStyleboxOverride("panel", CreateHoverTipPanelStyle(padH: 32f, padV: 26f));

        var layout = new VBoxContainer
        {
            Name = "LauncherLayout",
            SizeFlagsHorizontal = Control.SizeFlags.ExpandFill,
            MouseFilter = Control.MouseFilterEnum.Pass,
        };
        layout.AddThemeConstantOverride("separation", 16);
        card.AddChild(layout);

        RichTextLabel titleLabel = CreatePlainLabel(
            Localize("THINGS_CFG_LAUNCHER_TITLE", "STS2 Things Visual Config"),
            fontSize: 32,
            color: new Color(0.96f, 0.86f, 0.56f, 1f),
            bold: true);
        layout.AddChild(titleLabel);

        layout.AddChild(CreateDividerControl());

        RichTextLabel descLabel = CreatePlainLabel(
            Localize(
                "THINGS_CFG_LAUNCHER_DESC",
                "All STS2 Things toggles, boss map icon grid, encounter spawn-weight & stat tuning, relic/potion toggles, and event art probability bars live in the dedicated visual config screen."),
            fontSize: 22,
            color: new Color(0.92f, 0.89f, 0.82f, 1f),
            bold: false);
        layout.AddChild(descLabel);

        string summaryText = BridgeEntry.GetSummaryText();
        var summaryBox = new PanelContainer
        {
            Name = "SummaryPanel",
            Visible = !string.IsNullOrWhiteSpace(summaryText),
            SizeFlagsHorizontal = Control.SizeFlags.ExpandFill,
            MouseFilter = Control.MouseFilterEnum.Ignore,
        };
        summaryBox.AddThemeStyleboxOverride("panel", CreateTinyNinePatchStyle(
            tint: new Color(0.08f, 0.14f, 0.18f, 0.90f),
            padH: 18f,
            padV: 10f,
            margin: 12f));

        RichTextLabel summaryLabel = CreatePlainLabel(
            summaryText,
            fontSize: 20,
            color: new Color(0.76f, 0.90f, 0.92f, 1f),
            bold: false);
        summaryBox.AddChild(summaryLabel);
        layout.AddChild(summaryBox);

        void RefreshSummary()
        {
            if (!GodotObject.IsInstanceValid(summaryBox) || !GodotObject.IsInstanceValid(summaryLabel))
                return;

            string latest = BridgeEntry.GetSummaryText();
            summaryBox.Visible = !string.IsNullOrWhiteSpace(latest);
            if (summaryBox.Visible)
                summaryLabel.Text = latest;
        }

        card.VisibilityChanged += () =>
        {
            if (GodotObject.IsInstanceValid(card) && card.IsVisibleInTree())
                RefreshSummary();
        };

        EventInfo? changedEvent = ResolveConfigChangedEvent();
        Action? onConfigChanged = null;
        if (changedEvent is not null)
        {
            onConfigChanged = () =>
            {
                if (GodotObject.IsInstanceValid(card) && card.IsInsideTree())
                    Callable.From(RefreshSummary).CallDeferred();
            };
            try
            {
                changedEvent.AddEventHandler(null, onConfigChanged);
            }
            catch (Exception)
            {
                onConfigChanged = null;
            }
        }

        card.TreeExiting += () =>
        {
            if (changedEvent is not null && onConfigChanged is not null)
            {
                try
                {
                    changedEvent.RemoveEventHandler(null, onConfigChanged);
                }
                catch (Exception)
                {
                    // Ignore teardown errors cleanly.
                }
                onConfigChanged = null;
            }
        };

        var buttonHolder = new MarginContainer
        {
            Name = "LaunchButtonHolder",
            SizeFlagsHorizontal = Control.SizeFlags.ExpandFill,
            MouseFilter = Control.MouseFilterEnum.Pass,
        };
        buttonHolder.AddThemeConstantOverride("margin_top", 8);
        buttonHolder.AddThemeConstantOverride("margin_bottom", 8);

        NConfigButton launchButton = CreateRawButtonControl(
            Localize("THINGS_CFG_LAUNCHER_BUTTON", "Open STS2 Things Config"),
            () => BridgeEntry.OpenVisualConfig());
        launchButton.Name = "OpenVisualConfigButton";
        launchButton.CustomMinimumSize = new Vector2(420f, 68f);
        launchButton.SizeFlagsHorizontal = Control.SizeFlags.ShrinkCenter;
        buttonHolder.AddChild(launchButton);
        layout.AddChild(buttonHolder);

        layout.AddChild(CreateDividerControl());

        RichTextLabel policyLabel = CreatePlainLabel(
            Localize(
                "STS2_THINGS-MULTIPLAYER_POLICY",
                "Multiplayer settings follow the host. Gameplay locks when the run starts; the host can still change music. Leaving restores your preferences."),
            fontSize: 19,
            color: new Color(0.84f, 0.80f, 0.72f, 0.90f),
            bold: false);
        layout.AddChild(policyLabel);

        optionContainer.AddChild(card);
    }

    private static RichTextLabel CreatePlainLabel(string text, int fontSize, Color color, bool bold)
    {
        RichTextLabel label = CreateRawLabelControl(text, fontSize);
        label.BbcodeEnabled = false;
        label.FitContent = true;
        label.AutowrapMode = TextServer.AutowrapMode.WordSmart;
        label.SizeFlagsHorizontal = Control.SizeFlags.ExpandFill;
        label.AddThemeColorOverride("default_color", color);
        if (bold)
        {
            Font? boldFont = label.GetThemeFont("bold_font");
            if (boldFont is not null)
                label.AddThemeFontOverride("normal_font", boldFont);
        }

        return label;
    }

    private static StyleBoxTexture CreateHoverTipPanelStyle(float padH, float padV)
    {
        return new StyleBoxTexture
        {
            Texture = TryLoadTexture(HoverTipTexPath),
            TextureMarginLeft = 48f,
            TextureMarginTop = 36f,
            TextureMarginRight = 64f,
            TextureMarginBottom = 28f,
            AxisStretchHorizontal = StyleBoxTexture.AxisStretchMode.Tile,
            AxisStretchVertical = StyleBoxTexture.AxisStretchMode.Tile,
            ContentMarginLeft = padH,
            ContentMarginRight = padH,
            ContentMarginTop = padV,
            ContentMarginBottom = padV,
            ModulateColor = Colors.White,
        };
    }

    private static StyleBoxTexture CreateTinyNinePatchStyle(Color tint, float padH, float padV, float margin)
    {
        return new StyleBoxTexture
        {
            Texture = TryLoadTexture(TinyNinePatchTexPath),
            TextureMarginLeft = margin,
            TextureMarginTop = margin,
            TextureMarginRight = margin,
            TextureMarginBottom = margin,
            ContentMarginLeft = padH,
            ContentMarginRight = padH,
            ContentMarginTop = padV,
            ContentMarginBottom = padV,
            ModulateColor = tint,
        };
    }

    private static Texture2D? TryLoadTexture(string path)
    {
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

    private static EventInfo? ResolveConfigChangedEvent()
    {
        if (_configChangedEventResolved)
            return _configChangedEvent;

        try
        {
            Type? configType = AppDomain.CurrentDomain.GetAssemblies()
                .Where(assembly => assembly.GetName().Name == MainAssemblyName)
                .Select(assembly => assembly.GetType(ConfigTypeName, throwOnError: false))
                .FirstOrDefault(type => type is not null);
            _configChangedEvent = configType?.GetEvent("Changed", BindingFlags.Public | BindingFlags.Static);
            if (_configChangedEvent is not null)
                _configChangedEventResolved = true;
        }
        catch (Exception)
        {
            // Best-effort reflection subscription; VisibilityChanged refresh still runs.
        }

        return _configChangedEvent;
    }

    private static string Localize(string key, string fallback)
    {
        LocString? loc = LocString.GetIfExists(Table, key);
        return loc?.GetFormattedText() ?? fallback;
    }
}
