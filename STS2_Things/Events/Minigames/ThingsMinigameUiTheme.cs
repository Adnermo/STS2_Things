using System;
using System.Collections.Generic;
using System.Globalization;
using Godot;
using MegaCrit.Sts2.Core.Assets;
using MegaCrit.Sts2.Core.ControllerInput;
using MegaCrit.Sts2.Core.HoverTips;
using MegaCrit.Sts2.Core.Localization;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Nodes;
using MegaCrit.Sts2.Core.Nodes.CommonUi;
using MegaCrit.Sts2.Core.Nodes.HoverTips;
using STS2_Things.Audio;
using STS2_Things.Config;

namespace STS2_Things.Events.Minigames;

/// <summary>
/// Shared native STS2 visual components modeled directly after vanilla CrystalSphereScreen
/// and NProceedButton:
/// - Authentic hand-painted Proceed button (proceed_button.tres + proceed_button_outline.tres)
/// - Narrow Crystal-Sphere octagonal instructions plaque (tiny_nine_patch.png, cream body text, no web dividers)
/// - Restrained hand-painted tool buttons (divine_button.png + subtle warm-gold outline)
/// - Compact non-zero-only loot icon strip
/// - In-world floating feedback popups (replaces console log panels)
/// - Safe native NHoverTipSet wrapper for stone/bowl/cell tooltips
/// </summary>
internal static partial class ThingsMinigameUiTheme
{
    public const string DivineButtonPath = "res://images/events/crystal_sphere/divine_button.png";
    public const string DivineButtonOutlinePath = "res://images/events/crystal_sphere/divine_button_outline.png";
    public const string ProceedButtonPath = "res://images/atlases/ui_atlas.sprites/proceed_button.tres";
    public const string ProceedButtonOutlinePath = "res://images/atlases/compressed_atlas.sprites/proceed_button_outline.tres";
    public const string ProceedButtonOutlineLegacyPath = "res://images/atlases/compressed.sprites/proceed_button_outline.tres";
    public const string TinyNinePatchPath = "res://images/ui/tiny_nine_patch.png";

    internal static string ResolveProceedButtonOutlinePath()
    {
        if ((AtlasManager.IsAtlasLoaded("compressed_atlas")
                || Godot.FileAccess.FileExists("res://images/atlases/compressed_atlas.tpsheet"))
            && ResourceLoader.Exists(ProceedButtonOutlinePath))
        {
            return ProceedButtonOutlinePath;
        }

        if ((AtlasManager.IsAtlasLoaded("compressed")
                || Godot.FileAccess.FileExists("res://images/atlases/compressed.tpsheet"))
            && ResourceLoader.Exists(ProceedButtonOutlineLegacyPath))
        {
            return ProceedButtonOutlineLegacyPath;
        }

        if (ResourceLoader.Exists(ProceedButtonOutlinePath))
            return ProceedButtonOutlinePath;

        if (ResourceLoader.Exists(ProceedButtonOutlineLegacyPath))
            return ProceedButtonOutlineLegacyPath;

        return ProceedButtonOutlinePath;
    }

    public static readonly Color VanillaCream = new(1f, 0.9647f, 0.8863f, 1f);
    public static readonly Color VanillaGold = new(0.9961f, 0.8196f, 0f, 1f);
    public static readonly Color VanillaWarmOutline = new(0.92f, 0.66f, 0.14f, 0.82f);
    public static readonly Color FocusHighlightColor = new(1f, 0.93f, 0.58f, 0.96f);

    internal static readonly StringName UiAcceptAction = new("ui_accept");
    internal static readonly StringName UiCancelAction = new("ui_cancel");
    internal static readonly StringName UiLeftAction = new("ui_left");
    internal static readonly StringName UiRightAction = new("ui_right");
    internal static readonly StringName UiUpAction = new("ui_up");
    internal static readonly StringName UiDownAction = new("ui_down");

    /// <summary>
    /// Deduplicates a raw key/joypad press paired with STS2's synthetic <see cref="InputEventAction"/>
    /// forwarded on the same process frame, without suppressing consecutive mouse clicks or same-kind events.
    /// </summary>
    internal struct CrossKindInputDeduper
    {
        private ulong _lastFrame;
        private byte _lastKind;

        public bool IsDuplicate(InputEvent ev)
        {
            byte kind = ev is InputEventAction ? (byte)2 : (byte)1;
            ulong frame = Engine.GetProcessFrames();
            if (frame != 0 && frame == _lastFrame && _lastKind != 0 && _lastKind != kind)
                return true;
            _lastFrame = frame;
            _lastKind = kind;
            return false;
        }

        public void Reset()
        {
            _lastFrame = 0;
            _lastKind = 0;
        }
    }

    internal static bool IsActionPressedSafe(InputEvent ev, StringName action) =>
        InputMap.HasAction(action) && ev.IsActionPressed(action);

    internal static bool IsActionReleasedSafe(InputEvent ev, StringName action) =>
        InputMap.HasAction(action) && ev.IsActionReleased(action);

    internal static bool IsInputActionPressedSafe(StringName action) =>
        InputMap.HasAction(action) && Input.IsActionPressed(action);

    internal static bool IsDirectionalNavigationActive() =>
        NControllerManager.Instance?.IsUsingDirectionalNavigation == true;

    internal static bool IsAnyJoyButtonPressed(JoyButton button)
    {
        foreach (int device in Input.GetConnectedJoypads())
        {
            if (Input.IsJoyButtonPressed(device, button))
                return true;
        }
        return false;
    }

    internal static Vector2 ReadLeftStick(float deadzone = 0.22f)
    {
        Vector2 best = NControllerManager.Instance?.GetLeftAnalogStickDirection() ?? Vector2.Zero;
        foreach (int device in Input.GetConnectedJoypads())
        {
            float x = Input.GetJoyAxis(device, JoyAxis.LeftX);
            float y = Input.GetJoyAxis(device, JoyAxis.LeftY);
            if (x * x + y * y > best.LengthSquared())
                best = new Vector2(x, y);
        }

        float outX = MathF.Abs(best.X) >= deadzone ? Math.Clamp(best.X, -1f, 1f) : 0f;
        float outY = MathF.Abs(best.Y) >= deadzone ? Math.Clamp(best.Y, -1f, 1f) : 0f;
        return new Vector2(outX, outY);
    }

    internal static bool IsKeyboardConfirmKey(InputEvent ev) =>
        ev is InputEventKey { Pressed: true, Echo: false, Keycode: Key.Space or Key.Enter or Key.KpEnter };

    internal static bool IsAcceptPressed(InputEvent ev)
    {
        if (ev is InputEventMouseButton || ev is InputEventMouseMotion || ev.IsEcho())
            return false;
        return IsActionPressedSafe(ev, UiAcceptAction)
            || IsActionPressedSafe(ev, MegaInput.select)
            || ev is InputEventJoypadButton { Pressed: true, ButtonIndex: JoyButton.A };
    }

    internal static bool IsAcceptReleased(InputEvent ev)
    {
        if (ev is InputEventMouseButton || ev is InputEventMouseMotion)
            return false;
        return IsActionReleasedSafe(ev, UiAcceptAction)
            || IsActionReleasedSafe(ev, MegaInput.select)
            || ev is InputEventJoypadButton { Pressed: false, ButtonIndex: JoyButton.A };
    }

    internal static bool IsPauseOrEscapeEvent(InputEvent ev)
    {
        if (ev is InputEventMouseButton || ev is InputEventMouseMotion)
            return false;
        if (ev is InputEventKey key && (key.Keycode == Key.Escape || key.PhysicalKeycode == Key.Escape))
            return true;
        return IsActionPressedSafe(ev, MegaInput.pauseAndBack)
            || IsActionReleasedSafe(ev, MegaInput.pauseAndBack);
    }

    internal static bool IsCancelPressed(InputEvent ev)
    {
        if (ev is InputEventMouseButton || ev is InputEventMouseMotion || ev.IsEcho())
            return false;
        if (IsPauseOrEscapeEvent(ev))
            return false;
        if (ev is InputEventAction && (Input.IsKeyPressed(Key.Escape) || Input.IsPhysicalKeyPressed(Key.Escape)))
            return false;
        return IsActionPressedSafe(ev, UiCancelAction)
            || IsActionPressedSafe(ev, MegaInput.cancel)
            || ev is InputEventJoypadButton { Pressed: true, ButtonIndex: JoyButton.B };
    }

    internal static bool IsJoyXPressed(InputEvent ev) =>
        !ev.IsEcho() && (ev is InputEventJoypadButton { Pressed: true, ButtonIndex: JoyButton.X }
            || IsActionPressedSafe(ev, Controller.faceButtonWest));

    internal static bool IsJoyYPressed(InputEvent ev) =>
        !ev.IsEcho() && (ev is InputEventJoypadButton { Pressed: true, ButtonIndex: JoyButton.Y }
            || IsActionPressedSafe(ev, Controller.faceButtonNorth));

    internal static bool IsStartPressed(InputEvent ev) =>
        !ev.IsEcho() && (ev is InputEventJoypadButton { Pressed: true, ButtonIndex: JoyButton.Start }
            || IsActionPressedSafe(ev, Controller.startButton));

    internal static bool TryGetDirectionalStep(InputEvent ev, out int dx, out int dy)
    {
        dx = 0;
        dy = 0;
        if (ev is InputEventMouseButton || ev is InputEventMouseMotion || ev.IsEcho())
            return false;
        if (IsActionPressedSafe(ev, UiLeftAction) || ev is InputEventJoypadButton { Pressed: true, ButtonIndex: JoyButton.DpadLeft })
        {
            dx = -1;
            return true;
        }
        if (IsActionPressedSafe(ev, UiRightAction) || ev is InputEventJoypadButton { Pressed: true, ButtonIndex: JoyButton.DpadRight })
        {
            dx = 1;
            return true;
        }
        if (IsActionPressedSafe(ev, UiUpAction) || ev is InputEventJoypadButton { Pressed: true, ButtonIndex: JoyButton.DpadUp })
        {
            dy = -1;
            return true;
        }
        if (IsActionPressedSafe(ev, UiDownAction) || ev is InputEventJoypadButton { Pressed: true, ButtonIndex: JoyButton.DpadDown })
        {
            dy = 1;
            return true;
        }
        return false;
    }

    internal static void DrawFocusBrackets(CanvasItem canvas, Vector2 size, float pad, float armLen, Color color, float width = 2.6f)
    {
        float left = -pad;
        float top = -pad;
        float right = size.X + pad;
        float bottom = size.Y + pad;
        float ax = MathF.Min(armLen, (right - left) * 0.35f);
        float ay = MathF.Min(armLen, (bottom - top) * 0.42f);

        canvas.DrawLine(new Vector2(left, top), new Vector2(left + ax, top), color, width, true);
        canvas.DrawLine(new Vector2(left, top), new Vector2(left, top + ay), color, width, true);

        canvas.DrawLine(new Vector2(right, top), new Vector2(right - ax, top), color, width, true);
        canvas.DrawLine(new Vector2(right, top), new Vector2(right, top + ay), color, width, true);

        canvas.DrawLine(new Vector2(left, bottom), new Vector2(left + ax, bottom), color, width, true);
        canvas.DrawLine(new Vector2(left, bottom), new Vector2(left, bottom - ay), color, width, true);

        canvas.DrawLine(new Vector2(right, bottom), new Vector2(right - ax, bottom), color, width, true);
        canvas.DrawLine(new Vector2(right, bottom), new Vector2(right, bottom - ay), color, width, true);
    }

    public static Font? GetTitleFont()
    {
        string lang = LocManager.Instance?.Language ?? "eng";
        string primary = lang switch
        {
            "zhs" => "res://fonts/zhs/SourceHanSerifSC-Bold.otf",
            "zht" => "res://fonts/zht/SourceHanSerifTC-Bold.otf",
            "jpn" => "res://fonts/jpn/NotoSansCJKjp-Bold.otf",
            "kor" => "res://fonts/kor/GyeonggiCheonnyeonBatangBold.ttf",
            "rus" => "res://fonts/rus/FiraSansExtraCondensed-Bold.ttf",
            "tha" => "res://fonts/tha/CSChatThaiUI.ttf",
            _ => "res://fonts/spectral_bold.ttf",
        };
        return TryLoadFont(primary) ?? TryLoadFont("res://fonts/spectral_bold.ttf");
    }

    public static Font? GetBodyFont()
    {
        string lang = LocManager.Instance?.Language ?? "eng";
        string primary = lang switch
        {
            "zhs" => "res://fonts/zhs/SourceHanSerifSC-Medium.otf",
            "zht" => "res://fonts/zht/SourceHanSerifTC-Medium.otf",
            "jpn" => "res://fonts/jpn/NotoSansCJKjp-Medium.otf",
            "kor" => "res://fonts/kor/GyeonggiCheonnyeonBatangBold.ttf",
            "rus" => "res://fonts/rus/FiraSansExtraCondensed-Regular.ttf",
            "tha" => "res://fonts/tha/CSChatThaiUI.ttf",
            _ => "res://fonts/kreon_regular.ttf",
        };
        return TryLoadFont(primary) ?? TryLoadFont("res://fonts/kreon_regular.ttf");
    }

    public static Font? GetNumberFont()
    {
        return TryLoadFont("res://fonts/kreon_bold.ttf")
            ?? TryLoadFont("res://fonts/spectral_bold.ttf")
            ?? GetTitleFont();
    }

    public static Font? TryLoadFont(string resPath)
    {
        if (!ResourceLoader.Exists(resPath))
            return null;
        return ResourceLoader.Load<Font>(resPath, null, ResourceLoader.CacheMode.Reuse);
    }

    public static bool IsValidTexture(Texture2D? tex) =>
        tex != null && GodotObject.IsInstanceValid(tex);

    public static Texture2D? FirstValidTexture(Texture2D? primary, Texture2D? fallback = null) =>
        IsValidTexture(primary) ? primary : (IsValidTexture(fallback) ? fallback : null);

    public static Texture2D? FirstValidTexture(Texture2D? first, Texture2D? second, Texture2D? third) =>
        IsValidTexture(first) ? first : FirstValidTexture(second, third);

    public static Texture2D? TryLoadTexture(string resPath)
    {
        if (string.IsNullOrWhiteSpace(resPath) || !ResourceLoader.Exists(resPath))
            return null;
        Texture2D? tex = ResourceLoader.Load<Texture2D>(resPath, null, ResourceLoader.CacheMode.Reuse);
        if (IsValidTexture(tex))
            return tex;
        tex = ResourceLoader.Load<Texture2D>(resPath, null, ResourceLoader.CacheMode.Ignore);
        return IsValidTexture(tex) ? tex : null;
    }

    public static Texture2D? TryEnsureValidTexture(ref Texture2D? slot, string resPath, string? fallbackResPath = null)
    {
        if (IsValidTexture(slot))
            return slot;
        Texture2D? reloaded = TryLoadTexture(resPath);
        if (!IsValidTexture(reloaded) && !string.IsNullOrWhiteSpace(fallbackResPath))
            reloaded = TryLoadTexture(fallbackResPath);
        slot = IsValidTexture(reloaded) ? reloaded : null;
        return slot;
    }

    public static Shader? TryLoadShader(string resPath)
    {
        if (string.IsNullOrWhiteSpace(resPath) || !ResourceLoader.Exists(resPath))
            return null;
        return ResourceLoader.Load<Shader>(resPath, null, ResourceLoader.CacheMode.Reuse);
    }

    public static CanvasItemMaterial CreateAdditiveMaterial()
    {
        return new CanvasItemMaterial { BlendMode = CanvasItemMaterial.BlendModeEnum.Add };
    }

    public static string Tr(string key, params (string Name, object Value)[] vars)
    {
        var loc = new LocString("events", key);
        foreach (var (name, value) in vars)
        {
            switch (value)
            {
                case int i:
                    loc.Add(name, i);
                    break;
                case decimal d:
                    loc.Add(name, d);
                    break;
                case bool b:
                    loc.Add(name, b);
                    break;
                default:
                    loc.Add(name, value?.ToString() ?? string.Empty);
                    break;
            }
        }
        return loc.GetFormattedText();
    }

    public static bool IsChineseLocale()
    {
        string lang = LocManager.Instance?.Language ?? "eng";
        return lang.StartsWith("zh", StringComparison.OrdinalIgnoreCase);
    }

    public static string TrOrFallback(string key, string fallbackZhs, string fallbackEng, params (string Name, object Value)[] vars)
    {
        try
        {
            if (LocManager.Instance != null && LocString.Exists("events", key))
            {
                var loc = new LocString("events", key);
                if (vars.Length == 0)
                {
                    string raw = loc.GetRawText();
                    if (!string.IsNullOrEmpty(raw))
                        return raw.Contains('{') ? loc.GetFormattedText() : raw;
                }
                else
                {
                    foreach (var (name, value) in vars)
                    {
                        switch (value)
                        {
                            case int i:
                                loc.Add(name, i);
                                break;
                            case decimal d:
                                loc.Add(name, d);
                                break;
                            case bool b:
                                loc.Add(name, b);
                                break;
                            default:
                                loc.Add(name, value?.ToString() ?? string.Empty);
                                break;
                        }
                    }
                    string formatted = loc.GetFormattedText();
                    if (!string.IsNullOrEmpty(formatted))
                        return formatted;
                }
            }
        }
        catch (Exception)
        {
            // Safe fallback for standalone/headless previews without full LocManager tables.
        }

        string fallback = IsChineseLocale() ? fallbackZhs : fallbackEng;
        foreach (var (name, value) in vars)
            fallback = fallback.Replace($"{{{name}}}", value?.ToString() ?? string.Empty, StringComparison.Ordinal);
        return fallback;
    }

    public static string TrFormatOrFallback(string key, string fallbackZhs, string fallbackEng, params object[] args)
    {
        string template = IsChineseLocale() ? fallbackZhs : fallbackEng;
        try
        {
            if (LocManager.Instance != null && LocString.Exists("events", key))
            {
                string raw = new LocString("events", key).GetRawText();
                if (!string.IsNullOrEmpty(raw))
                    template = raw;
            }
        }
        catch (Exception)
        {
            // Keep inline fallback template.
        }

        if (args.Length == 0)
            return template;
        try
        {
            return string.Format(CultureInfo.InvariantCulture, template, args);
        }
        catch (FormatException)
        {
            return template;
        }
    }

    public static void ShowHoverTip(Control owner, IHoverTip tip, HoverTipAlignment alignment = HoverTipAlignment.Right)
    {
        try
        {
            if (NGame.Instance == null || !GodotObject.IsInstanceValid(owner) || !owner.IsInsideTree())
                return;
            NHoverTipSet.Remove(owner);
            NHoverTipSet.CreateAndShow(owner, tip, alignment);
        }
        catch (Exception)
        {
            // Never disrupt minigame interaction if HoverTip layer is unavailable in headless probes.
        }
    }

    public static void ShowHoverTips(Control owner, IEnumerable<IHoverTip> tips, HoverTipAlignment alignment = HoverTipAlignment.Right)
    {
        try
        {
            if (NGame.Instance == null || !GodotObject.IsInstanceValid(owner) || !owner.IsInsideTree())
                return;
            NHoverTipSet.Remove(owner);
            NHoverTipSet.CreateAndShow(owner, tips, alignment);
        }
        catch (Exception)
        {
            // Safe headless fallback.
        }
    }

    public static void ShowLocalizedHoverTip(Control owner, string titleKey, string description, Texture2D? icon = null, HoverTipAlignment alignment = HoverTipAlignment.Right)
    {
        if (string.IsNullOrWhiteSpace(titleKey))
            return;
        ShowHoverTip(owner, new HoverTip(new LocString("events", titleKey), description, IsValidTexture(icon) ? icon : null), alignment);
    }

    public static void ShowEnchantmentHoverTip(Control owner, EnchantmentModel enchantment, int amount = 1, HoverTipAlignment alignment = HoverTipAlignment.Right)
    {
        try
        {
            if (NGame.Instance == null || !GodotObject.IsInstanceValid(owner) || !owner.IsInsideTree())
                return;
            EnchantmentModel mutable = enchantment.ToMutable();
            mutable.Amount = amount;
            mutable.RecalculateValues();
            NHoverTipSet.Remove(owner);
            NHoverTipSet.CreateAndShow(owner, mutable.HoverTips, alignment);
        }
        catch (Exception)
        {
            // Safe headless fallback.
        }
    }

    public static void HideHoverTip(Control owner)
    {
        try
        {
            if (NGame.Instance == null || !GodotObject.IsInstanceValid(owner))
                return;
            NHoverTipSet.Remove(owner);
        }
        catch (Exception)
        {
            // Safe headless fallback.
        }
    }

    public static NinePatchRect CreateChamferOutline(Color modulate, bool visible = false)
    {
        return new NinePatchRect
        {
            Texture = TryLoadTexture(DivineButtonOutlinePath),
            RegionRect = new Rect2(3f, 6f, 389f, 142f),
            PatchMarginLeft = 28,
            PatchMarginTop = 28,
            PatchMarginRight = 28,
            PatchMarginBottom = 28,
            Material = CreateAdditiveMaterial(),
            Modulate = modulate,
            Visible = visible,
            MouseFilter = Control.MouseFilterEnum.Ignore,
        };
    }

    /// <summary>
    /// Creates an authentic narrow vanilla Crystal-Sphere octagonal plaque (tiny_nine_patch.png)
    /// with NO 1px web dividers and clean breathing padding.
    /// </summary>
    public static PanelContainer CreateCrystalPlaquePanel(Color tint, int padH = 26, int padV = 22)
    {
        var style = new StyleBoxTexture
        {
            Texture = TryLoadTexture(TinyNinePatchPath),
            RegionRect = new Rect2(0f, 0f, 48f, 48f),
            TextureMarginLeft = 14f,
            TextureMarginTop = 14f,
            TextureMarginRight = 13f,
            TextureMarginBottom = 14f,
            ContentMarginLeft = padH,
            ContentMarginRight = padH,
            ContentMarginTop = padV,
            ContentMarginBottom = padV,
            ModulateColor = tint,
        };
        var panel = new PanelContainer
        {
            MouseFilter = Control.MouseFilterEnum.Ignore,
        };
        panel.AddThemeStyleboxOverride("panel", style);
        return panel;
    }

    /// <summary>
    /// Creates vanilla CrystalSphere-style gold plaque header (soft drop shadow, ZERO heavy black outline).
    /// </summary>
    public static Label MakeVanillaPlaqueHeader(
        string text,
        Font? font,
        int fontSize = 23,
        Color? color = null,
        HorizontalAlignment align = HorizontalAlignment.Center)
    {
        var label = new Label
        {
            Text = text,
            HorizontalAlignment = align,
            VerticalAlignment = VerticalAlignment.Center,
            AutowrapMode = TextServer.AutowrapMode.Off,
            MouseFilter = Control.MouseFilterEnum.Ignore,
        };
        label.AddThemeFontSizeOverride("font_size", fontSize);
        label.AddThemeColorOverride("font_color", color ?? VanillaGold);
        label.AddThemeColorOverride("font_shadow_color", new Color(0f, 0f, 0f, 0.50f));
        label.AddThemeConstantOverride("outline_size", 0);
        label.AddThemeConstantOverride("shadow_offset_x", 3);
        label.AddThemeConstantOverride("shadow_offset_y", 3);
        if (font != null)
            label.AddThemeFontOverride("font", font);
        return label;
    }

    /// <summary>
    /// Creates vanilla CrystalSphere-style clean cream instructions text (soft drop shadow, ZERO heavy black outline).
    /// </summary>
    public static RichTextLabel MakeVanillaPlaqueBody(
        string bbcode,
        Font? font,
        int fontSize = 19,
        HorizontalAlignment align = HorizontalAlignment.Left)
    {
        var rtl = new RichTextLabel
        {
            BbcodeEnabled = true,
            FitContent = true,
            ScrollActive = false,
            ClipContents = false,
            AutowrapMode = TextServer.AutowrapMode.WordSmart,
            HorizontalAlignment = align,
            MouseFilter = Control.MouseFilterEnum.Ignore,
            Text = bbcode,
        };
        rtl.AddThemeColorOverride("default_color", VanillaCream);
        rtl.AddThemeColorOverride("font_shadow_color", new Color(0f, 0f, 0f, 0.52f));
        rtl.AddThemeConstantOverride("outline_size", 0);
        rtl.AddThemeConstantOverride("shadow_offset_x", 3);
        rtl.AddThemeConstantOverride("shadow_offset_y", 3);
        rtl.AddThemeFontSizeOverride("normal_font_size", fontSize);
        rtl.AddThemeFontSizeOverride("bold_font_size", fontSize);
        if (font != null)
        {
            rtl.AddThemeFontOverride("normal_font", font);
            rtl.AddThemeFontOverride("bold_font", font);
        }
        return rtl;
    }

    /// <summary>
    /// Creates a floating outlined RichTextLabel matching vanilla CrystalSphere's DivinationsLeft style.
    /// </summary>
    public static RichTextLabel MakeOutlinedRichText(
        string bbcode,
        int fontSize,
        Color textColor,
        Color outlineColor,
        Font? font,
        int outlineSize = 10,
        int shadowX = 5,
        int shadowY = 4,
        HorizontalAlignment align = HorizontalAlignment.Left,
        bool wrap = true)
    {
        var rtl = new RichTextLabel
        {
            BbcodeEnabled = true,
            FitContent = true,
            ScrollActive = false,
            ClipContents = false,
            AutowrapMode = wrap ? TextServer.AutowrapMode.WordSmart : TextServer.AutowrapMode.Off,
            HorizontalAlignment = align,
            MouseFilter = Control.MouseFilterEnum.Ignore,
            Text = bbcode,
        };
        rtl.AddThemeColorOverride("default_color", textColor);
        rtl.AddThemeColorOverride("font_outline_color", outlineColor);
        rtl.AddThemeColorOverride("font_shadow_color", new Color(0f, 0f, 0f, 0.54f));
        rtl.AddThemeConstantOverride("outline_size", outlineSize);
        rtl.AddThemeConstantOverride("shadow_offset_x", shadowX);
        rtl.AddThemeConstantOverride("shadow_offset_y", shadowY);
        rtl.AddThemeFontSizeOverride("normal_font_size", fontSize);
        rtl.AddThemeFontSizeOverride("bold_font_size", fontSize);
        if (font != null)
        {
            rtl.AddThemeFontOverride("normal_font", font);
            rtl.AddThemeFontOverride("bold_font", font);
        }
        return rtl;
    }

    public static Label MakeLabel(
        string text,
        int fontSize,
        Color color,
        Font? font,
        HorizontalAlignment align = HorizontalAlignment.Left,
        bool wrap = true,
        int outlineSize = 4,
        Color? outlineColor = null)
    {
        var label = new Label
        {
            Text = text,
            HorizontalAlignment = align,
            VerticalAlignment = VerticalAlignment.Center,
            AutowrapMode = wrap ? TextServer.AutowrapMode.WordSmart : TextServer.AutowrapMode.Off,
            MouseFilter = Control.MouseFilterEnum.Ignore,
        };
        label.AddThemeFontSizeOverride("font_size", fontSize);
        label.AddThemeColorOverride("font_color", color);
        label.AddThemeColorOverride("font_outline_color", outlineColor ?? new Color(0.02f, 0.04f, 0.05f, 0.90f));
        label.AddThemeColorOverride("font_shadow_color", new Color(0f, 0f, 0f, 0.65f));
        label.AddThemeConstantOverride("outline_size", outlineSize);
        label.AddThemeConstantOverride("shadow_offset_x", 2);
        label.AddThemeConstantOverride("shadow_offset_y", 2);
        if (font != null)
            label.AddThemeFontOverride("font", font);
        return label;
    }

    /// <summary>
    /// Compact non-zero-only loot display strip (shows real vanilla icons + counts ONLY for items earned > 0).
    /// Eliminates "Potions: 0 / Relics: 0" SaaS dashboard clutter.
    /// </summary>
    public sealed partial class CompactLootStrip : HFlowContainer
    {
        private Font? _numberFont;

        public static CompactLootStrip Create(Font? numberFont)
        {
            var strip = new CompactLootStrip
            {
                _numberFont = numberFont,
                MouseFilter = MouseFilterEnum.Ignore,
                Visible = false,
            };
            strip.AddThemeConstantOverride("h_separation", 14);
            strip.AddThemeConstantOverride("v_separation", 8);
            return strip;
        }

        public void SetEntries(params (Texture2D? Icon, string Text, Color Color)[] entries)
        {
            foreach (Node child in GetChildren())
                child.QueueFree();

            int shown = 0;
            foreach (var (icon, text, color) in entries)
            {
                if (string.IsNullOrEmpty(text))
                    continue;
                shown++;
                var chip = new HBoxContainer { MouseFilter = MouseFilterEnum.Ignore };
                chip.AddThemeConstantOverride("separation", 6);
                if (IsValidTexture(icon))
                {
                    var tex = new TextureRect
                    {
                        Texture = icon,
                        CustomMinimumSize = new Vector2(30f, 30f),
                        ExpandMode = TextureRect.ExpandModeEnum.IgnoreSize,
                        StretchMode = TextureRect.StretchModeEnum.KeepAspectCentered,
                        MouseFilter = MouseFilterEnum.Ignore,
                    };
                    chip.AddChild(tex);
                }
                Label lbl = MakeLabel(text, 20, color, _numberFont, HorizontalAlignment.Left, wrap: false, outlineSize: 6);
                chip.AddChild(lbl);
                AddChild(chip);
            }
            Visible = shown > 0;
        }
    }

    /// <summary>
    /// Lightweight in-world floating pop text layer (replaces right-panel console status logs).
    /// </summary>
    public sealed partial class FloatingPopLayer : Control
    {
        private Font? _font;

        public static FloatingPopLayer Create(Font? font)
        {
            var layer = new FloatingPopLayer
            {
                Name = "FloatingPopLayer",
                _font = font,
                MouseFilter = MouseFilterEnum.Ignore,
            };
            layer.SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
            return layer;
        }

        public void Pop(Vector2 pos, string text, Color color, int fontSize = 24)
        {
            if (string.IsNullOrWhiteSpace(text) || !IsInsideTree())
                return;

            Label lbl = MakeLabel(
                text,
                fontSize,
                color,
                _font,
                HorizontalAlignment.Center,
                wrap: false,
                outlineSize: 7,
                outlineColor: new Color(0.02f, 0.04f, 0.06f, 0.94f));
            lbl.CustomMinimumSize = new Vector2(240f, 36f);
            lbl.Position = pos - new Vector2(120f, 18f);
            AddChild(lbl);

            Tween tw = lbl.CreateTween().SetParallel();
            tw.TweenProperty(lbl, "position:y", lbl.Position.Y - 42f, 1.05f)
                .SetTrans(Tween.TransitionType.Cubic)
                .SetEase(Tween.EaseType.Out);
            tw.TweenProperty(lbl, "modulate:a", 0f, 0.45f)
                .SetDelay(0.60f)
                .SetTrans(Tween.TransitionType.Quad)
                .SetEase(Tween.EaseType.In);
            tw.Chain().TweenCallback(Callable.From(() =>
            {
                if (GodotObject.IsInstanceValid(lbl))
                    lbl.QueueFree();
            }));
        }
    }

    /// <summary>
    /// Authentic bottom-right vanilla STS2 Proceed button backed directly by
    /// <c>proceed_button.tres</c> and <c>proceed_button_outline.tres</c> (matching proceed_button.tscn).
    /// Safe in both live gameplay and headless probes without requiring NGame.Instance.
    /// </summary>
    public sealed partial class NativeProceedButton : Control
    {
        private TextureRect _image = null!;
        private TextureRect _shadow = null!;
        private TextureRect _outline = null!;
        private Label _label = null!;
        private Font? _font;
        private int _maxFontSize = 28;
        private bool _isDisabled;
        private bool _isActive;
        private bool _isHovered;
        private bool _isPressedDown;
        private CrossKindInputDeduper _acceptDeduper;
        private Tween? _scaleTween;
        private Tween? _pulseTween;

        public event Action? Pressed;

        public bool PlayDefaultClickSfx { get; set; } = true;

        public string Text
        {
            get => _label.Text;
            set
            {
                _label.Text = value;
                FitLabelFontSize(value);
            }
        }

        public bool Disabled
        {
            get => _isDisabled;
            set
            {
                if (_isDisabled == value)
                    return;
                _isDisabled = value;
                if (value && _isPressedDown)
                {
                    _isPressedDown = false;
                    _isHovered = false;
                    AnimateScale(1.0f);
                }
                MouseDefaultCursorShape = value ? CursorShape.Arrow : CursorShape.PointingHand;
                UpdateFocusMode();
                RefreshVisual();
                QueueRedraw();
            }
        }

        private void UpdateFocusMode()
        {
            bool focusable = !_isDisabled && (IsInsideTree() ? IsVisibleInTree() : Visible);
            FocusMode = focusable ? FocusModeEnum.All : FocusModeEnum.None;
            if (!focusable && IsInsideTree() && HasFocus())
                ReleaseFocus();
        }

        public bool Active
        {
            get => _isActive;
            set
            {
                if (_isActive == value)
                    return;
                _isActive = value;
                RefreshVisual();
            }
        }

        public static NativeProceedButton Create(string text, Font? font, int fontSize = 28)
        {
            var btn = new NativeProceedButton
            {
                Name = "ProceedButton",
                _font = font,
                _maxFontSize = fontSize,
                CustomMinimumSize = new Vector2(269f, 108f),
                PivotOffset = new Vector2(134.5f, 54f),
                MouseFilter = MouseFilterEnum.Stop,
                FocusMode = FocusModeEnum.All,
                MouseDefaultCursorShape = CursorShape.PointingHand,
            };

            Texture2D? mainTex = TryLoadTexture(ProceedButtonPath) ?? TryLoadTexture(DivineButtonPath);
            Texture2D? outlineTex = TryLoadTexture(ResolveProceedButtonOutlinePath());

            btn._image = new TextureRect
            {
                Texture = mainTex,
                ExpandMode = TextureRect.ExpandModeEnum.IgnoreSize,
                StretchMode = TextureRect.StretchModeEnum.KeepAspectCentered,
                MouseFilter = MouseFilterEnum.Ignore,
            };
            btn.AddChild(btn._image);
            btn._image.SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
            btn._image.OffsetLeft = -11f;
            btn._image.OffsetTop = -22f;
            btn._image.OffsetRight = 16f;
            btn._image.OffsetBottom = 25f;

            btn._shadow = new TextureRect
            {
                Texture = mainTex,
                ExpandMode = TextureRect.ExpandModeEnum.IgnoreSize,
                StretchMode = TextureRect.StretchModeEnum.KeepAspectCentered,
                Modulate = new Color(0f, 0f, 0f, 0.28f),
                ShowBehindParent = true,
                MouseFilter = MouseFilterEnum.Ignore,
            };
            btn._image.AddChild(btn._shadow);
            btn._shadow.SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
            btn._shadow.OffsetLeft = 10f;
            btn._shadow.OffsetTop = 10f;
            btn._shadow.OffsetRight = 10f;
            btn._shadow.OffsetBottom = 10f;

            btn._outline = new TextureRect
            {
                Texture = outlineTex,
                ExpandMode = TextureRect.ExpandModeEnum.IgnoreSize,
                StretchMode = TextureRect.StretchModeEnum.KeepAspectCentered,
                Material = CreateAdditiveMaterial(),
                SelfModulate = new Color(1f, 0.80f, 0f, 0f),
                ShowBehindParent = true,
                MouseFilter = MouseFilterEnum.Ignore,
            };
            btn._image.AddChild(btn._outline);
            btn._outline.SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);

            btn._label = MakeLabel(
                text,
                fontSize,
                VanillaCream,
                font,
                HorizontalAlignment.Center,
                wrap: false,
                outlineSize: 10,
                outlineColor: new Color(0.34f, 0.06f, 0.03f, 1f));
            btn._image.AddChild(btn._label);
            btn._label.SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
            btn._label.OffsetLeft = 48f;
            btn._label.OffsetRight = -30f;
            btn._label.OffsetTop = 10f;
            btn._label.OffsetBottom = -10f;
            btn.FitLabelFontSize(text);

            btn.MouseEntered += () =>
            {
                btn._isHovered = true;
                btn.RefreshVisual();
                if (!btn._isDisabled)
                    btn.AnimateScale(btn._isPressedDown ? 0.95f : 1.05f);
            };
            btn.MouseExited += () =>
            {
                btn._isHovered = false;
                btn.RefreshVisual();
                btn.AnimateScale(btn.IsInsideTree() && btn.HasFocus() && !btn._isDisabled ? 1.05f : 1.0f);
            };
            btn.FocusEntered += () =>
            {
                btn.RefreshVisual();
                btn.QueueRedraw();
                if (!btn._isDisabled)
                    btn.AnimateScale(btn._isPressedDown ? 0.95f : 1.05f);
            };
            btn.FocusExited += () =>
            {
                btn.RefreshVisual();
                btn.QueueRedraw();
                if (!btn._isHovered)
                    btn.AnimateScale(1.0f);
            };
            btn.Resized += () =>
            {
                btn.PivotOffset = btn.Size * 0.5f;
                btn.QueueRedraw();
            };
            btn.VisibilityChanged += () =>
            {
                btn.UpdateFocusMode();
                if (!btn.IsVisibleInTree())
                    btn.ResetInteractionState();
                else
                    btn.RefreshVisual();
            };

            btn.UpdateFocusMode();
            btn.RefreshVisual();
            return btn;
        }

        public override void _Ready()
        {
            UpdateFocusMode();
            RefreshVisual();
        }

        public override void _Draw()
        {
            if (!_isDisabled && IsInsideTree() && HasFocus())
                DrawFocusBrackets(this, Size, pad: 4f, armLen: 22f, FocusHighlightColor, width: 2.8f);
        }

        public override void _ExitTree()
        {
            _isPressedDown = false;
            _isHovered = false;
            _acceptDeduper.Reset();
            _scaleTween?.Kill();
            _pulseTween?.Kill();
        }

        public void ResetInteractionState()
        {
            _isPressedDown = false;
            _isHovered = false;
            _acceptDeduper.Reset();
            _scaleTween?.Kill();
            _pulseTween?.Kill();
            Scale = Vector2.One;
            if (_image != null && GodotObject.IsInstanceValid(_image))
                RefreshVisual();
            QueueRedraw();
        }

        private void FitLabelFontSize(string text)
        {
            if (_label == null)
                return;
            int chosen = _maxFontSize;
            if (_font != null && !string.IsNullOrEmpty(text))
            {
                while (chosen > 17 && _font.GetStringSize(text, HorizontalAlignment.Left, -1f, chosen).X > 186f)
                    chosen -= 2;
            }
            _label.AddThemeFontSizeOverride("font_size", chosen);
        }

        public void AnchorBottomRight(float rightInset = 54f, float bottomInset = 54f)
        {
            AnchorLeft = 1f;
            AnchorRight = 1f;
            AnchorTop = 1f;
            AnchorBottom = 1f;
            OffsetLeft = -(rightInset + 269f);
            OffsetRight = -rightInset;
            OffsetTop = -(bottomInset + 108f);
            OffsetBottom = -bottomInset;
        }

        public override void _GuiInput(InputEvent ev)
        {
            if (_isDisabled)
            {
                if (_isPressedDown)
                {
                    _isPressedDown = false;
                    _isHovered = false;
                    RefreshVisual();
                    AnimateScale(1.0f);
                }
                return;
            }
            if (ev is InputEventMouseButton mb && mb.ButtonIndex == MouseButton.Left)
            {
                if (ThingsModConfig.IsMobileModeEnabled)
                {
                    if (mb.Pressed)
                    {
                        _isPressedDown = true;
                        AnimateScale(0.95f);
                        AcceptEvent();
                    }
                    else
                    {
                        bool wasPressed = _isPressedDown;
                        bool inside = wasPressed && new Rect2(Vector2.Zero, Size).HasPoint(mb.Position);
                        _isPressedDown = false;
                        _isHovered = false;
                        RefreshVisual();
                        AnimateScale(1.0f);
                        if (inside)
                        {
                            if (PlayDefaultClickSfx)
                                ThingsSfx.PlayUi(ThingsSfx.UiClick, 3.5f);
                            Pressed?.Invoke();
                        }
                        if (GodotObject.IsInstanceValid(this) && IsInsideTree() && HasFocus())
                            ReleaseFocus();
                        if (wasPressed)
                            AcceptEvent();
                    }
                    return;
                }

                if (mb.Pressed)
                {
                    if (PlayDefaultClickSfx)
                        ThingsSfx.PlayUi(ThingsSfx.UiClick, 3.5f);
                    AnimateScale(0.95f);
                    Pressed?.Invoke();
                    if (GodotObject.IsInstanceValid(this) && IsInsideTree() && HasFocus())
                        ReleaseFocus();
                    AcceptEvent();
                }
                else
                {
                    AnimateScale(_isHovered ? 1.05f : 1.0f);
                }
                return;
            }

            if (IsAcceptPressed(ev))
            {
                if (_acceptDeduper.IsDuplicate(ev))
                {
                    AcceptEvent();
                    return;
                }
                if (PlayDefaultClickSfx)
                    ThingsSfx.PlayUi(ThingsSfx.UiClick, 3.5f);
                AnimateScale(0.95f);
                Pressed?.Invoke();
                AcceptEvent();
            }
            else if (IsAcceptReleased(ev))
            {
                bool highlighted = _isHovered || (IsInsideTree() && HasFocus());
                AnimateScale(highlighted ? 1.05f : 1.0f);
                AcceptEvent();
            }
        }

        private void AnimateScale(float target)
        {
            if (!IsInsideTree())
                return;
            _scaleTween?.Kill();
            _scaleTween = CreateTween();
            _scaleTween.TweenProperty(this, "scale", new Vector2(target, target), 0.12f)
                .SetTrans(Tween.TransitionType.Expo)
                .SetEase(Tween.EaseType.Out);
        }

        private void RefreshVisual()
        {
            _pulseTween?.Kill();
            if (_isDisabled)
            {
                _image.SelfModulate = new Color(0.55f, 0.55f, 0.55f, 0.85f);
                _outline.SelfModulate = new Color(1f, 0.80f, 0f, 0f);
                _label.Modulate = new Color(0.75f, 0.72f, 0.68f, 0.72f);
                return;
            }

            bool focused = IsInsideTree() && HasFocus();
            _image.SelfModulate = (_isHovered || focused) ? new Color(1.12f, 1.08f, 1.04f, 1f) : Colors.White;
            _label.Modulate = Colors.White;

            if (focused)
            {
                _outline.SelfModulate = new Color(1f, 0.88f, 0.24f, 0.96f);
            }
            else if (_isHovered)
            {
                _outline.SelfModulate = new Color(1f, 0.80f, 0f, 0.92f);
            }
            else if (_isActive)
            {
                _outline.SelfModulate = new Color(1f, 0.80f, 0f, 0.55f);
                if (IsInsideTree() && IsVisibleInTree())
                {
                    _pulseTween = CreateTween().SetLoops();
                    _pulseTween.TweenProperty(_outline, "self_modulate:a", 0.22f, 0.55f);
                    _pulseTween.TweenProperty(_outline, "self_modulate:a", 0.72f, 0.55f);
                }
            }
            else
            {
                _outline.SelfModulate = new Color(1f, 0.80f, 0f, 0f);
            }
        }
    }

    /// <summary>
    /// Hand-painted tool button styled after vanilla CrystalSphere's NDivinationButton
    /// (divine_button.png + restrained warm outline + shadowed gold text + optional icon).
    /// Reserved for genuine action/mode switches rather than stretched footer bars.
    /// </summary>
    public sealed partial class PaintedActionButton : Control
    {
        private NinePatchRect _bg = null!;
        private NinePatchRect _outline = null!;
        private TextureRect? _iconRect;
        private Label _label = null!;
        private Color _baseTint = Colors.White;
        private Color _activeTint = Colors.White;
        private Color _outlineColor = VanillaWarmOutline;
        private bool _isActive;
        private bool _isDisabled;
        private bool _isHovered;
        private bool _isPressedDown;
        private bool _isHeldDown;
        private CrossKindInputDeduper _acceptDeduper;
        private Tween? _scaleTween;

        public event Action? Pressed;
        public event Action<bool>? HoldStateChanged;

        public bool IsHeldDown => _isHeldDown;

        public bool PlayDefaultClickSfx { get; set; } = true;

        public string Text
        {
            get => _label.Text;
            set => _label.Text = value;
        }

        public bool Disabled
        {
            get => _isDisabled;
            set
            {
                _isDisabled = value;
                if (value)
                {
                    _isPressedDown = false;
                    SetHeldDown(false);
                    if (ThingsModConfig.IsMobileModeEnabled)
                    {
                        _isHovered = false;
                        AnimateScale(1.0f);
                    }
                }
                MouseDefaultCursorShape = value ? CursorShape.Arrow : CursorShape.PointingHand;
                UpdateFocusMode();
                RefreshVisual();
                QueueRedraw();
            }
        }

        private void UpdateFocusMode()
        {
            bool focusable = !_isDisabled && (IsInsideTree() ? IsVisibleInTree() : Visible);
            FocusMode = focusable ? FocusModeEnum.All : FocusModeEnum.None;
            if (!focusable && IsInsideTree() && HasFocus())
                ReleaseFocus();
        }

        public bool Active
        {
            get => _isActive;
            set
            {
                _isActive = value;
                RefreshVisual();
            }
        }

        public static PaintedActionButton Create(
            string text,
            Vector2 size,
            Color baseTint,
            Color activeTint,
            Color outlineColor,
            Font? font,
            int fontSize = 22,
            Texture2D? icon = null,
            Color? textColor = null)
        {
            var btn = new PaintedActionButton
            {
                CustomMinimumSize = size,
                PivotOffset = size * 0.5f,
                MouseFilter = MouseFilterEnum.Stop,
                FocusMode = FocusModeEnum.All,
                MouseDefaultCursorShape = CursorShape.PointingHand,
                _baseTint = baseTint,
                _activeTint = activeTint,
                _outlineColor = outlineColor,
            };

            Texture2D? divineTex = TryLoadTexture(DivineButtonPath);
            var shadow = new NinePatchRect
            {
                Texture = divineTex,
                RegionRect = new Rect2(12f, 13f, 372f, 128f),
                PatchMarginLeft = 28,
                PatchMarginTop = 26,
                PatchMarginRight = 28,
                PatchMarginBottom = 26,
                Modulate = new Color(0f, 0f, 0f, 0.42f),
                MouseFilter = MouseFilterEnum.Ignore,
            };
            btn.AddChild(shadow);
            shadow.SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
            shadow.OffsetLeft = 5f;
            shadow.OffsetTop = 6f;
            shadow.OffsetRight = 5f;
            shadow.OffsetBottom = 6f;

            btn._bg = new NinePatchRect
            {
                Texture = divineTex,
                RegionRect = new Rect2(12f, 13f, 372f, 128f),
                PatchMarginLeft = 28,
                PatchMarginTop = 26,
                PatchMarginRight = 28,
                PatchMarginBottom = 26,
                MouseFilter = MouseFilterEnum.Ignore,
            };
            btn.AddChild(btn._bg);
            btn._bg.SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);

            btn._outline = CreateChamferOutline(outlineColor, visible: false);
            btn.AddChild(btn._outline);
            btn._outline.SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
            btn._outline.OffsetLeft = -5f;
            btn._outline.OffsetTop = -5f;
            btn._outline.OffsetRight = 5f;
            btn._outline.OffsetBottom = 5f;

            Texture2D? validIcon = IsValidTexture(icon) ? icon : null;
            float textLeft = 18f;
            if (validIcon != null)
            {
                float iconDim = Math.Min(48f, size.Y - 24f);
                btn._iconRect = new TextureRect
                {
                    Texture = validIcon,
                    ExpandMode = TextureRect.ExpandModeEnum.IgnoreSize,
                    StretchMode = TextureRect.StretchModeEnum.KeepAspectCentered,
                    MouseFilter = MouseFilterEnum.Ignore,
                };
                btn.AddChild(btn._iconRect);
                btn._iconRect.AnchorTop = 0.5f;
                btn._iconRect.AnchorBottom = 0.5f;
                btn._iconRect.OffsetLeft = 26f;
                btn._iconRect.OffsetRight = 26f + iconDim;
                btn._iconRect.OffsetTop = -iconDim * 0.5f;
                btn._iconRect.OffsetBottom = iconDim * 0.5f;
                textLeft = 26f + iconDim + 14f;
            }

            btn._label = MakeLabel(
                text,
                fontSize,
                textColor ?? new Color(0.937f, 0.784f, 0.318f, 1f),
                font,
                validIcon != null ? HorizontalAlignment.Left : HorizontalAlignment.Center,
                wrap: false,
                outlineSize: 0);
            btn._label.AddThemeColorOverride("font_shadow_color", new Color(0f, 0f, 0f, 0.42f));
            btn._label.AddThemeConstantOverride("shadow_offset_x", 3);
            btn._label.AddThemeConstantOverride("shadow_offset_y", 2);
            btn.AddChild(btn._label);
            btn._label.SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
            btn._label.OffsetLeft = textLeft;
            btn._label.OffsetRight = -18f;

            btn.MouseEntered += () =>
            {
                btn._isHovered = true;
                btn.RefreshVisual();
                if (!btn._isDisabled)
                    btn.AnimateScale(btn._isPressedDown ? 0.97f : 1.035f);
            };
            btn.MouseExited += () =>
            {
                btn._isHovered = false;
                btn.SetHeldDown(false);
                btn.RefreshVisual();
                btn.AnimateScale(btn.IsInsideTree() && btn.HasFocus() && !btn._isDisabled ? 1.035f : 1.0f);
            };
            btn.FocusEntered += () =>
            {
                btn.RefreshVisual();
                btn.QueueRedraw();
                if (!btn._isDisabled)
                    btn.AnimateScale(btn._isPressedDown ? 0.97f : 1.035f);
            };
            btn.FocusExited += () =>
            {
                btn.SetHeldDown(false);
                btn.RefreshVisual();
                btn.QueueRedraw();
                if (!btn._isHovered)
                    btn.AnimateScale(1.0f);
            };
            btn.Resized += () =>
            {
                btn.PivotOffset = btn.Size * 0.5f;
                btn.QueueRedraw();
            };
            btn.VisibilityChanged += () =>
            {
                btn.UpdateFocusMode();
                if (!btn.IsVisibleInTree())
                    btn.ResetInteractionState();
                else
                    btn.RefreshVisual();
            };

            btn.UpdateFocusMode();
            btn.RefreshVisual();
            return btn;
        }

        public override void _Ready()
        {
            UpdateFocusMode();
            RefreshVisual();
        }

        public override void _Draw()
        {
            if (!_isDisabled && IsInsideTree() && HasFocus())
                DrawRect(new Rect2(-6f, -6f, Size.X + 12f, Size.Y + 12f), FocusHighlightColor, false, 2.5f, true);
        }

        public override void _ExitTree()
        {
            _isPressedDown = false;
            _isHovered = false;
            _acceptDeduper.Reset();
            SetHeldDown(false);
            _scaleTween?.Kill();
        }

        public void ResetInteractionState()
        {
            _isPressedDown = false;
            _isHovered = false;
            _acceptDeduper.Reset();
            SetHeldDown(false);
            _scaleTween?.Kill();
            Scale = Vector2.One;
            if (_bg != null && GodotObject.IsInstanceValid(_bg))
                RefreshVisual();
            QueueRedraw();
        }

        private void SetHeldDown(bool held)
        {
            if (_isHeldDown == held)
                return;
            _isHeldDown = held;
            HoldStateChanged?.Invoke(held);
        }

        public void SetColors(Color baseTint, Color activeTint, Color outlineColor)
        {
            _baseTint = baseTint;
            _activeTint = activeTint;
            _outlineColor = outlineColor;
            RefreshVisual();
        }

        public override void _GuiInput(InputEvent ev)
        {
            if (_isDisabled)
            {
                if (_isPressedDown || _isHeldDown)
                {
                    _isPressedDown = false;
                    SetHeldDown(false);
                    if (ThingsModConfig.IsMobileModeEnabled)
                    {
                        _isHovered = false;
                        RefreshVisual();
                        AnimateScale(1.0f);
                    }
                }
                return;
            }
            if (ev is InputEventMouseButton mb && mb.ButtonIndex == MouseButton.Left)
            {
                if (ThingsModConfig.IsMobileModeEnabled)
                {
                    if (mb.Pressed)
                    {
                        _isPressedDown = true;
                        SetHeldDown(true);
                        AnimateScale(0.97f);
                        AcceptEvent();
                    }
                    else
                    {
                        bool wasPressed = _isPressedDown;
                        bool inside = wasPressed && new Rect2(Vector2.Zero, Size).HasPoint(mb.Position);
                        _isPressedDown = false;
                        SetHeldDown(false);
                        _isHovered = false;
                        RefreshVisual();
                        AnimateScale(1.0f);
                        if (inside)
                        {
                            if (PlayDefaultClickSfx)
                                ThingsSfx.PlayUi(ThingsSfx.UiClick, 3.5f);
                            Pressed?.Invoke();
                        }
                        if (GodotObject.IsInstanceValid(this) && IsInsideTree() && HasFocus())
                            ReleaseFocus();
                        if (wasPressed)
                            AcceptEvent();
                    }
                    return;
                }

                if (mb.Pressed)
                {
                    SetHeldDown(true);
                    if (PlayDefaultClickSfx)
                        ThingsSfx.PlayUi(ThingsSfx.UiClick, 3.5f);
                    AnimateScale(0.97f);
                    Pressed?.Invoke();
                    if (GodotObject.IsInstanceValid(this) && IsInsideTree() && HasFocus())
                        ReleaseFocus();
                    AcceptEvent();
                }
                else
                {
                    SetHeldDown(false);
                    AnimateScale(_isHovered ? 1.035f : 1.0f);
                }
                return;
            }

            if (IsAcceptPressed(ev))
            {
                if (_acceptDeduper.IsDuplicate(ev))
                {
                    AcceptEvent();
                    return;
                }
                SetHeldDown(true);
                if (PlayDefaultClickSfx)
                    ThingsSfx.PlayUi(ThingsSfx.UiClick, 3.5f);
                AnimateScale(0.97f);
                Pressed?.Invoke();
                AcceptEvent();
            }
            else if (IsAcceptReleased(ev))
            {
                SetHeldDown(false);
                bool highlighted = _isHovered || (IsInsideTree() && HasFocus());
                AnimateScale(highlighted ? 1.035f : 1.0f);
                AcceptEvent();
            }
        }

        private void AnimateScale(float target)
        {
            if (!IsInsideTree())
                return;
            _scaleTween?.Kill();
            _scaleTween = CreateTween();
            _scaleTween.TweenProperty(this, "scale", new Vector2(target, target), 0.11f)
                .SetTrans(Tween.TransitionType.Cubic)
                .SetEase(Tween.EaseType.Out);
        }

        private void RefreshVisual()
        {
            if (_isDisabled)
            {
                _bg.SelfModulate = _baseTint.Darkened(0.45f);
                _outline.Visible = false;
                _label.Modulate = new Color(0.65f, 0.66f, 0.64f, 0.72f);
                if (_iconRect != null)
                    _iconRect.Modulate = new Color(0.6f, 0.6f, 0.6f, 0.62f);
                return;
            }

            bool focused = IsInsideTree() && HasFocus();
            Color tint = _isActive ? _activeTint : _baseTint;
            if (_isHovered || focused)
                tint = tint.Lightened(0.14f);
            _bg.SelfModulate = tint;

            _outline.Visible = _isActive || _isHovered || focused;
            _outline.Modulate = focused
                ? FocusHighlightColor
                : (_isActive
                    ? new Color(_outlineColor.R, _outlineColor.G, _outlineColor.B, 0.76f)
                    : new Color(_outlineColor.R, _outlineColor.G, _outlineColor.B, 0.45f));
            _label.Modulate = (_isActive || _isHovered || focused) ? Colors.White : new Color(0.94f, 0.90f, 0.80f, 1f);
            if (_iconRect != null)
                _iconRect.Modulate = Colors.White;
        }
    }
}
