using System;
using System.Collections.Generic;
using Godot;
using MegaCrit.Sts2.Core.Helpers;
using MegaCrit.Sts2.Core.Localization;
using MegaCrit.Sts2.Core.Nodes.Rooms;
using MegaCrit.Sts2.Core.TestSupport;

namespace STS2_Things.Visuals;

/// <summary>
/// Display choreography mode for <see cref="NSunAndMoonArchiveBanner"/>.
/// </summary>
public enum SunAndMoonBannerMode
{
    Moon = 0,
    Sun = 1,
    EclipseFusion = 2,
}

/// <summary>
/// Museum-archive exhibition nameplate reveal matching the Sun &amp; Moon serial aesthetic
/// (<c>杰作 #A0003 月</c>, <c>杰作 #A0002 日</c>, <c>未竟之作 #A???? 明</c>).
/// Strictly non-blocking (<see cref="Control.MouseFilterEnum.Ignore"/>), rendered via crisp
/// <c>_Draw()</c> geometry and lightweight <see cref="Label"/> nodes with zero custom shaders
/// and full deterministic progress stepping for offscreen preview capture.
/// </summary>
[GlobalClass]
public partial class NSunAndMoonArchiveBanner : Control
{
    public const float StandardDuration = 1.85f;
    public const float EclipseFusionDuration = 2.55f;

    private const float NominalViewportWidth = 1920f;
    private const float NominalViewportHeight = 1080f;
    private const float ViewportCenterYRatio = 0.145f;

    private const float BannerWidth = 720f;
    private const float BannerHeight = 124f;
    private const float RuleCenterY = 56f;
    private const float RuleNominalHalfWidth = 180f; // 360px total width
    private const float BandHalfWidth = 336f;
    private const int BandHorizontalSegments = 16;
    private const int RuleHalfSegments = 12;

    private const float CodeBoxY = 18f;
    private const float CodeBoxHeight = 30f;
    private const float TitleBoxY = 63f;
    private const float TitleBoxHeight = 46f;

    private const float StandardEnterEnd = 0.28f;
    private const float StandardHoldEnd = 0.76f;

    private const float EclipseSlideEnd = 0.24f;
    private const float EclipseGlitchEnd = 0.44f;
    private const float EclipseHoldEnd = 0.82f;
    private const float EclipseSlideOffsetX = 120f;

    private const string FontZhsBoldPath = "res://fonts/zhs/SourceHanSerifSC-Bold.otf";
    private const string FontZhsMediumPath = "res://fonts/zhs/SourceHanSerifSC-Medium.otf";
    private const string FontZhtBoldPath = "res://fonts/zht/SourceHanSerifTC-Bold.otf";
    private const string FontJpnBoldPath = "res://fonts/jpn/NotoSansCJKjp-Bold.otf";
    private const string FontKorBoldPath = "res://fonts/kor/GyeonggiCheonnyeonBatangBold.ttf";
    private const string FontRusBoldPath = "res://fonts/rus/FiraSansExtraCondensed-Bold.ttf";
    private const string FontThaPath = "res://fonts/tha/CSChatThaiUI.ttf";
    private const string FontSpectralBoldPath = "res://fonts/spectral_bold.ttf";
    private const string FontKreonBoldPath = "res://fonts/kreon_bold.ttf";

    private static readonly StringName ThemeFont = "font";
    private static readonly StringName ThemeFontSize = "font_size";
    private static readonly StringName ThemeFontColor = "font_color";
    private static readonly StringName ThemeFontOutlineColor = "font_outline_color";
    private static readonly StringName ThemeOutlineSize = "outline_size";
    private static readonly StringName ThemeFontShadowColor = "font_shadow_color";
    private static readonly StringName ThemeShadowOffsetX = "shadow_offset_x";
    private static readonly StringName ThemeShadowOffsetY = "shadow_offset_y";
    private static readonly StringName ThemeShadowOutlineSize = "shadow_outline_size";

    // Strictly ASCII glyphs so ZERO tofu boxes can appear in any font during glitch collapse.
    private static readonly string[] GlitchSerialSequence =
    [
        "#A0002",
        "#A0003",
        "#A?002",
        "#A0?03",
        "#A?0?3",
        "#A0??2",
        "#A????",
    ];

    // Curated museum-archive palettes (no neon magenta).
    private static readonly Color MoonBandTint = new(0.022f, 0.038f, 0.078f, 0.50f);
    private static readonly Color MoonAccentWash = new(0.46f, 0.64f, 0.90f, 0.085f);
    private static readonly Color MoonRuleColor = new(0.78f, 0.87f, 0.98f, 0.90f);
    private static readonly Color MoonPipCore = new(0.96f, 0.98f, 1.00f, 0.98f);
    private static readonly Color MoonCodeColor = new(0.82f, 0.90f, 0.99f, 1.00f);
    private static readonly Color MoonTitleColor = new(0.94f, 0.96f, 1.00f, 1.00f);
    private static readonly Color MoonOutlineColor = new(0.02f, 0.035f, 0.07f, 0.88f);

    private static readonly Color SunBandTint = new(0.078f, 0.044f, 0.016f, 0.46f);
    private static readonly Color SunAccentWash = new(0.96f, 0.72f, 0.28f, 0.095f);
    private static readonly Color SunRuleColor = new(0.99f, 0.83f, 0.42f, 0.92f);
    private static readonly Color SunPipCore = new(1.00f, 0.97f, 0.86f, 0.98f);
    private static readonly Color SunCodeColor = new(1.00f, 0.85f, 0.44f, 1.00f);
    private static readonly Color SunTitleColor = new(1.00f, 0.96f, 0.87f, 1.00f);
    private static readonly Color SunOutlineColor = new(0.09f, 0.045f, 0.012f, 0.88f);

    private static readonly Color EclipseBandTint = new(0.026f, 0.021f, 0.024f, 0.56f);
    private static readonly Color EclipseAccentWash = new(0.92f, 0.80f, 0.54f, 0.090f);
    private static readonly Color EclipseRuleColor = new(0.94f, 0.86f, 0.68f, 0.92f);
    private static readonly Color EclipseFlashColor = new(1.00f, 0.95f, 0.80f, 1.00f);
    private static readonly Color EclipseCodeColor = new(0.97f, 0.92f, 0.80f, 1.00f);
    private static readonly Color EclipseTitleColor = new(0.97f, 0.94f, 0.88f, 1.00f);
    private static readonly Color EclipseGhostWarm = new(0.99f, 0.76f, 0.32f, 1.00f);
    private static readonly Color EclipseGhostCool = new(0.76f, 0.87f, 0.99f, 1.00f);
    private static readonly Color EclipseEmberColor = new(0.99f, 0.82f, 0.46f, 0.92f);
    private static readonly Color EclipseOutlineColor = new(0.025f, 0.020f, 0.022f, 0.92f);

    private static readonly Dictionary<string, Font?> s_fontCache = new(StringComparer.Ordinal);
    private static readonly Dictionary<(Font BaseFont, int Spacing), FontVariation> s_variationCache = new();

    private Vector2[] _batchPts = new Vector2[1536];
    private Color[] _batchCols = new Color[1536];
    private int[] _batchIndices = CreateSequentialIndices(1536);
    private int _batchCount;

    private SunAndMoonBannerMode _mode;
    private bool _deterministic;
    private bool _useZhs;
    private bool _honorLocTable = true;
    private bool _uiBuilt;
    private bool _sideLabelsInGhostMode;

    private float _elapsed;
    private float _normalizedProgress;
    private Vector2 _basePosition;

    private string _primaryCode = "#A0003";
    private string _sunCode = "#A0002";
    private string _moonCode = "#A0003";
    private string _titleText = string.Empty;

    private Label? _codeLabel;
    private Label? _codeLeftLabel;
    private Label? _codeRightLabel;
    private Label? _titleLabel;

    // Frame-evaluated draw state populated by ApplyProgress().
    private float _bandAlpha;
    private float _ruleAlpha;
    private float _ruleHalfWidth;
    private float _ruleFlash;
    private float _ruleJitterY;
    private float _sheenNormX = -2f;
    private float _sheenStrength;
    private float _pipScale;
    private float _pipAlpha;
    private float _emberVisibility;
    private float _emberPhase;
    private float _verticalOffset;

    public float TotalDuration =>
        _mode == SunAndMoonBannerMode.EclipseFusion ? EclipseFusionDuration : StandardDuration;

    public SunAndMoonBannerMode Mode => _mode;

    /// <summary>Displays the Phase 1 Moon archive banner (<c>#A0003 · 杰作 · 月</c>).</summary>
    public static void ShowMoonReveal() => ShowLive(SunAndMoonBannerMode.Moon);

    /// <summary>Displays the Phase 2 Sun archive banner (<c>#A0002 · 杰作 · 日</c>).</summary>
    public static void ShowSunReveal() => ShowLive(SunAndMoonBannerMode.Sun);

    /// <summary>Displays the Phase 3 Eclipse serial-fusion archive banner (<c>#A???? · 未竟之作 · 明</c>).</summary>
    public static void ShowEclipseFusionReveal() => ShowLive(SunAndMoonBannerMode.EclipseFusion);

    /// <summary>
    /// Creates and mounts a deterministic preview banner inside <paramref name="parent"/>, jumped
    /// immediately to <paramref name="normalizedProgress"/> (<c>0..1</c>). Never auto-frees.
    /// </summary>
    public static NSunAndMoonArchiveBanner CreateDeterministicPreview(
        Control parent,
        SunAndMoonBannerMode mode,
        float normalizedProgress,
        Vector2 viewportSize,
        bool? forceZhs = null)
    {
        ArgumentNullException.ThrowIfNull(parent);

        RemoveExistingBanners(parent);

        Vector2 safeViewport = SanitizeViewportSize(viewportSize);
        Vector2 centerLocal = new(safeViewport.X * 0.5f, safeViewport.Y * ViewportCenterYRatio);

        var banner = new NSunAndMoonArchiveBanner();
        banner.Configure(mode, deterministic: true, safeViewport, centerLocal, forceZhs);
        parent.AddChild(banner);
        banner.SetDeterministicProgress(normalizedProgress);
        return banner;
    }

    /// <summary>
    /// Jumps the banner directly to <paramref name="normalizedProgress"/> (<c>0..1</c>) and queues redraw.
    /// Intended for deterministic preview frames and GIF capture loops.
    /// </summary>
    public void SetDeterministicProgress(float normalizedProgress)
    {
        _deterministic = true;
        _normalizedProgress = Mathf.Clamp(normalizedProgress, 0f, 1f);
        _elapsed = _normalizedProgress * TotalDuration;
        EnsureUiBuilt();
        ApplyProgress(_normalizedProgress);
        QueueRedraw();
    }

    public override void _Ready()
    {
        EnsureUiBuilt();
        ApplyProgress(_normalizedProgress);
        QueueRedraw();
    }

    public override void _Process(double delta)
    {
        if (_deterministic)
            return;

        float dt = (float)delta;
        if (!float.IsFinite(dt) || dt < 0f)
            return;

        _elapsed += dt;
        float duration = TotalDuration;
        if (_elapsed >= duration)
        {
            QueueFree();
            return;
        }

        _normalizedProgress = Mathf.Clamp(_elapsed / duration, 0f, 1f);
        ApplyProgress(_normalizedProgress);
        QueueRedraw();
    }

    public override void _Draw()
    {
        float cx = BannerWidth * 0.5f;
        float ry = RuleCenterY + _ruleJitterY;
        _batchCount = 0;

        if (_bandAlpha > 0.003f)
        {
            DrawFeatheredBackingBand(cx, ry);
        }

        if (_ruleAlpha > 0.003f && _ruleHalfWidth > 1f)
        {
            DrawTaperedHairlineRule(cx, ry);
        }

        if (_ruleFlash > 0.004f)
        {
            DrawEclipseRuleFlash(cx, ry);
        }

        if (_pipAlpha > 0.004f && _pipScale > 0.05f)
        {
            DrawCenterDiamondPip(cx, ry);
        }

        if (_emberVisibility > 0.004f)
        {
            DrawRuleEmbers(cx, ry);
        }

        FlushTriBatch();
    }

    private static void ShowLive(SunAndMoonBannerMode mode)
    {
        if (TestMode.IsOn)
            return;

        Control? container = NCombatRoom.Instance?.CombatVfxContainer;
        if (container == null || !GodotObject.IsInstanceValid(container) || !container.IsInsideTree())
            return;

        RemoveExistingBanners(container);

        Vector2 viewportSize = SanitizeViewportSize(container.GetViewportRect().Size);
        Vector2 targetGlobal = new(viewportSize.X * 0.5f, viewportSize.Y * ViewportCenterYRatio);
        Vector2 centerLocal = container.GetGlobalTransform().AffineInverse() * targetGlobal;
        if (!float.IsFinite(centerLocal.X) || !float.IsFinite(centerLocal.Y))
        {
            centerLocal = targetGlobal;
        }

        var banner = new NSunAndMoonArchiveBanner();
        banner.Configure(mode, deterministic: false, viewportSize, centerLocal, forceZhs: null);
        container.AddChildSafely(banner);
    }

    private static void RemoveExistingBanners(Node parent)
    {
        int count = parent.GetChildCount();
        for (int i = count - 1; i >= 0; i--)
        {
            if (parent.GetChild(i) is NSunAndMoonArchiveBanner existing && GodotObject.IsInstanceValid(existing))
            {
                parent.RemoveChild(existing);
                existing.QueueFree();
            }
        }
    }

    private static Vector2 SanitizeViewportSize(Vector2 size)
    {
        bool valid = float.IsFinite(size.X) && float.IsFinite(size.Y) && size.X >= 64f && size.Y >= 64f;
        return valid ? size : new Vector2(NominalViewportWidth, NominalViewportHeight);
    }

    private void Configure(
        SunAndMoonBannerMode mode,
        bool deterministic,
        Vector2 viewportSize,
        Vector2 centerLocal,
        bool? forceZhs)
    {
        _mode = mode;
        _deterministic = deterministic;
        _elapsed = 0f;
        _normalizedProgress = 0f;

        bool envIsZhs = IsChineseLocale();
        _useZhs = forceZhs ?? envIsZhs;
        _honorLocTable = !forceZhs.HasValue || (LocManager.Instance != null && envIsZhs == forceZhs.Value);

        Name = mode switch
        {
            SunAndMoonBannerMode.Moon => "SunAndMoonArchiveBanner_Moon",
            SunAndMoonBannerMode.Sun => "SunAndMoonArchiveBanner_Sun",
            _ => "SunAndMoonArchiveBanner_Eclipse",
        };

        MouseFilter = MouseFilterEnum.Ignore;
        ZAsRelative = false;
        ZIndex = -1;
        ProcessMode = ProcessModeEnum.Inherit;
        ClipContents = false;

        float uiScale = Mathf.Clamp(
            Mathf.Min(viewportSize.X / NominalViewportWidth, viewportSize.Y / NominalViewportHeight),
            0.72f,
            1.35f);
        Size = new Vector2(BannerWidth, BannerHeight);
        CustomMinimumSize = Size;
        PivotOffset = Size * 0.5f;
        Scale = new Vector2(uiScale, uiScale);
        _basePosition = centerLocal - PivotOffset;
        Position = _basePosition;

        _moonCode = ResolveLocOrFallback("THINGS_MOON_CELESTIAL.bannerCode", "#A0003", "#A0003", _useZhs, _honorLocTable);
        _sunCode = ResolveLocOrFallback("THINGS_SUN_CELESTIAL.bannerCode", "#A0002", "#A0002", _useZhs, _honorLocTable);

        switch (_mode)
        {
            case SunAndMoonBannerMode.Moon:
                _primaryCode = _moonCode;
                _titleText = ResolveLocOrFallback(
                    "THINGS_MOON_CELESTIAL.bannerTitle",
                    "杰作 · 月",
                    "Masterpiece · Moon",
                    _useZhs,
                    _honorLocTable);
                break;

            case SunAndMoonBannerMode.Sun:
                _primaryCode = _sunCode;
                _titleText = ResolveLocOrFallback(
                    "THINGS_SUN_CELESTIAL.bannerTitle",
                    "杰作 · 日",
                    "Masterpiece · Sun",
                    _useZhs,
                    _honorLocTable);
                break;

            default:
                _primaryCode = ResolveLocOrFallback(
                    "THINGS_ECLIPSE_CELESTIAL.bannerCode",
                    "#A????",
                    "#A????",
                    _useZhs,
                    _honorLocTable);
                _titleText = ResolveLocOrFallback(
                    "THINGS_ECLIPSE_CELESTIAL.bannerTitle",
                    "未竟之作 · 明",
                    "Unfinished · Solunar",
                    _useZhs,
                    _honorLocTable);
                break;
        }

        EnsureUiBuilt();
        ApplyProgress(0f);
    }

    private void EnsureUiBuilt()
    {
        if (_uiBuilt)
            return;

        _uiBuilt = true;

        Font codeFont = GetTrackedFont(GetSerialBaseFont(), spacingGlyph: 8);
        Font titleFont = GetTrackedFont(GetTitleBaseFont(_useZhs, _honorLocTable), spacingGlyph: _useZhs ? 6 : 3);
        int titleFontSize = _useZhs ? 30 : 27;

        Color outlineCol = _mode switch
        {
            SunAndMoonBannerMode.Moon => MoonOutlineColor,
            SunAndMoonBannerMode.Sun => SunOutlineColor,
            _ => EclipseOutlineColor,
        };
        Color shadowCol = new(outlineCol.R, outlineCol.G, outlineCol.B, 0.55f);

        Color codeCol = _mode switch
        {
            SunAndMoonBannerMode.Moon => MoonCodeColor,
            SunAndMoonBannerMode.Sun => SunCodeColor,
            _ => EclipseCodeColor,
        };
        Color titleCol = _mode switch
        {
            SunAndMoonBannerMode.Moon => MoonTitleColor,
            SunAndMoonBannerMode.Sun => SunTitleColor,
            _ => EclipseTitleColor,
        };

        if (_mode == SunAndMoonBannerMode.EclipseFusion)
        {
            _codeLeftLabel = CreateBannerLabel("SerialLeft", codeFont, 17, SunCodeColor, outlineCol, shadowCol, outlineSize: 3, shadowY: 2);
            _codeLeftLabel.Position = new Vector2(0f, CodeBoxY);
            _codeLeftLabel.Size = new Vector2(BannerWidth, CodeBoxHeight);
            _codeLeftLabel.Text = _sunCode;
            AddChild(_codeLeftLabel);

            _codeRightLabel = CreateBannerLabel("SerialRight", codeFont, 17, MoonCodeColor, outlineCol, shadowCol, outlineSize: 3, shadowY: 2);
            _codeRightLabel.Position = new Vector2(0f, CodeBoxY);
            _codeRightLabel.Size = new Vector2(BannerWidth, CodeBoxHeight);
            _codeRightLabel.Text = _moonCode;
            AddChild(_codeRightLabel);
        }

        _codeLabel = CreateBannerLabel("SerialCode", codeFont, 17, codeCol, outlineCol, shadowCol, outlineSize: 3, shadowY: 2);
        _codeLabel.Position = new Vector2(0f, CodeBoxY);
        _codeLabel.Size = new Vector2(BannerWidth, CodeBoxHeight);
        _codeLabel.Text = _primaryCode;
        AddChild(_codeLabel);

        _titleLabel = CreateBannerLabel("ExhibitionTitle", titleFont, titleFontSize, titleCol, outlineCol, shadowCol, outlineSize: 4, shadowY: 2);
        _titleLabel.Position = new Vector2(0f, TitleBoxY);
        _titleLabel.Size = new Vector2(BannerWidth, TitleBoxHeight);
        _titleLabel.Text = _titleText;
        AddChild(_titleLabel);
    }

    private static Label CreateBannerLabel(
        string name,
        Font font,
        int fontSize,
        Color textColor,
        Color outlineColor,
        Color shadowColor,
        int outlineSize,
        int shadowY)
    {
        var label = new Label
        {
            Name = name,
            MouseFilter = MouseFilterEnum.Ignore,
            HorizontalAlignment = HorizontalAlignment.Center,
            VerticalAlignment = VerticalAlignment.Center,
            ClipText = false,
        };

        label.AddThemeFontOverride(ThemeFont, font);
        label.AddThemeFontSizeOverride(ThemeFontSize, fontSize);
        label.AddThemeColorOverride(ThemeFontColor, textColor);
        label.AddThemeColorOverride(ThemeFontOutlineColor, outlineColor);
        label.AddThemeConstantOverride(ThemeOutlineSize, outlineSize);
        label.AddThemeColorOverride(ThemeFontShadowColor, shadowColor);
        label.AddThemeConstantOverride(ThemeShadowOffsetX, 0);
        label.AddThemeConstantOverride(ThemeShadowOffsetY, shadowY);
        label.AddThemeConstantOverride(ThemeShadowOutlineSize, outlineSize + 2);
        return label;
    }

    private void SetSideLabelsGhostStyle(bool ghost)
    {
        if (_sideLabelsInGhostMode == ghost)
            return;

        _sideLabelsInGhostMode = ghost;
        if (_codeLeftLabel != null)
        {
            _codeLeftLabel.AddThemeColorOverride(ThemeFontColor, ghost ? EclipseGhostWarm : SunCodeColor);
            _codeLeftLabel.AddThemeConstantOverride(ThemeOutlineSize, ghost ? 0 : 3);
            _codeLeftLabel.AddThemeConstantOverride(ThemeShadowOffsetY, ghost ? 0 : 2);
            _codeLeftLabel.AddThemeConstantOverride(ThemeShadowOutlineSize, ghost ? 0 : 5);
        }

        if (_codeRightLabel != null)
        {
            _codeRightLabel.AddThemeColorOverride(ThemeFontColor, ghost ? EclipseGhostCool : MoonCodeColor);
            _codeRightLabel.AddThemeConstantOverride(ThemeOutlineSize, ghost ? 0 : 3);
            _codeRightLabel.AddThemeConstantOverride(ThemeShadowOffsetY, ghost ? 0 : 2);
            _codeRightLabel.AddThemeConstantOverride(ThemeShadowOutlineSize, ghost ? 0 : 5);
        }
    }

    private void ApplyProgress(float p)
    {
        if (_mode == SunAndMoonBannerMode.EclipseFusion)
        {
            ApplyEclipseProgress(p);
        }
        else
        {
            ApplyStandardProgress(p);
        }

        Position = _basePosition + new Vector2(0f, _verticalOffset * Scale.Y);
    }

    private void ApplyStandardProgress(float p)
    {
        _ruleFlash = 0f;
        _ruleJitterY = 0f;
        _emberVisibility = 0f;
        _emberPhase = 0f;

        float alpha;
        float ruleExpand;
        if (p < StandardEnterEnd)
        {
            float t = p / StandardEnterEnd;
            float ease = EaseOutCubic(t);
            alpha = SmoothStep(0f, 1f, t);
            ruleExpand = Mathf.Lerp(0.10f, 1.0f, ease);
            _verticalOffset = Mathf.Lerp(6f, 0f, ease);
            _sheenStrength = 0.25f * MathF.Sin(t * MathF.PI);
            _sheenNormX = Mathf.Lerp(-0.15f, 0.15f, t);
            _pipScale = Mathf.Lerp(0.35f, 1.0f, ease);
        }
        else if (p < StandardHoldEnd)
        {
            float t = (p - StandardEnterEnd) / (StandardHoldEnd - StandardEnterEnd);
            alpha = 1f;
            ruleExpand = 1f;
            _verticalOffset = 0f;
            _sheenNormX = Mathf.Lerp(-1.15f, 1.15f, t);
            _sheenStrength = 0.65f * MathF.Sin(t * MathF.PI);
            _pipScale = 1f + 0.08f * MathF.Sin(t * MathF.PI * 2f);
        }
        else
        {
            float t = (p - StandardHoldEnd) / (1f - StandardHoldEnd);
            float ease = EaseInCubic(t);
            alpha = 1f - ease;
            ruleExpand = Mathf.Lerp(1.0f, 0.88f, ease);
            _verticalOffset = Mathf.Lerp(0f, -3.5f, ease);
            _sheenStrength = 0f;
            _sheenNormX = -2f;
            _pipScale = Mathf.Lerp(1.0f, 0.65f, ease);
        }

        _bandAlpha = alpha;
        _ruleAlpha = alpha;
        _ruleHalfWidth = RuleNominalHalfWidth * ruleExpand;
        _pipAlpha = alpha;

        float textBoost = 1f + 0.05f * _sheenStrength;
        if (_codeLabel != null)
        {
            _codeLabel.Visible = alpha > 0.004f;
            _codeLabel.Position = new Vector2(0f, CodeBoxY);
            _codeLabel.Modulate = new Color(textBoost, textBoost, textBoost, alpha * 0.96f);
        }

        if (_titleLabel != null)
        {
            float titleAlpha = p < StandardEnterEnd
                ? SmoothStep(0.10f, 1.0f, p / StandardEnterEnd)
                : alpha;
            _titleLabel.Visible = titleAlpha > 0.004f;
            _titleLabel.Position = new Vector2(0f, TitleBoxY);
            _titleLabel.Modulate = new Color(1f, 1f, 1f, titleAlpha);
        }
    }

    private void ApplyEclipseProgress(float p)
    {
        if (p < EclipseSlideEnd)
        {
            // Phase A [0.00..0.24]: #A0002 (warm gold, left) & #A0003 (cool silver, right) glide inward.
            float t = p / EclipseSlideEnd;
            float slideEase = EaseInOutQuart(t);
            float fadeIn = SmoothStep(0f, 0.55f, t);
            float offsetX = Mathf.Lerp(EclipseSlideOffsetX, 0f, slideEase);

            _bandAlpha = fadeIn * 0.86f;
            _ruleAlpha = fadeIn * 0.82f;
            _ruleHalfWidth = RuleNominalHalfWidth * Mathf.Lerp(0.32f, 0.96f, EaseOutCubic(t));
            _ruleFlash = t > 0.78f ? SmoothStep(0.78f, 1.0f, t) * 0.28f : 0f;
            _ruleJitterY = 0f;
            _sheenStrength = 0.28f * fadeIn;
            _sheenNormX = 0f;
            _pipScale = Mathf.Lerp(0.45f, 0.92f, EaseOutCubic(t));
            _pipAlpha = fadeIn * 0.80f;
            _emberVisibility = 0f;
            _emberPhase = 0f;
            _verticalOffset = Mathf.Lerp(4f, 0f, EaseOutCubic(t));

            SetSideLabelsGhostStyle(ghost: false);

            if (_codeLabel != null)
            {
                _codeLabel.Visible = false;
            }

            if (_codeLeftLabel != null)
            {
                _codeLeftLabel.Visible = fadeIn > 0.004f;
                _codeLeftLabel.Text = _sunCode;
                _codeLeftLabel.Position = new Vector2(-offsetX, CodeBoxY);
                _codeLeftLabel.Modulate = new Color(1f, 1f, 1f, fadeIn * 0.96f);
            }

            if (_codeRightLabel != null)
            {
                _codeRightLabel.Visible = fadeIn > 0.004f;
                _codeRightLabel.Text = _moonCode;
                _codeRightLabel.Position = new Vector2(offsetX, CodeBoxY);
                _codeRightLabel.Modulate = new Color(1f, 1f, 1f, fadeIn * 0.96f);
            }

            if (_titleLabel != null)
            {
                // Subtly dim & breathe while the two serial codes converge.
                float preTitleAlpha = fadeIn * Mathf.Lerp(0.34f, 0.16f, t * t);
                _titleLabel.Visible = preTitleAlpha > 0.004f;
                _titleLabel.Position = new Vector2(0f, TitleBoxY + Mathf.Lerp(2f, 0f, t));
                _titleLabel.Modulate = new Color(0.88f, 0.85f, 0.80f, preTitleAlpha);
            }
        }
        else if (p < EclipseGlitchEnd)
        {
            // Phase B [0.24..0.44]: Deterministic ASCII serial glitch collapse + chromatic ghosts + razor hairline flash.
            float t = (p - EclipseSlideEnd) / (EclipseGlitchEnd - EclipseSlideEnd);
            float bell = MathF.Sin(t * MathF.PI);
            int tick = Math.Clamp((int)(t * 24f), 0, 23);

            float jx = HashSigned(tick * 17 + 3) * 5.0f * (0.35f + 0.65f * bell);
            float jy = HashSigned(tick * 31 + 11) * 1.5f * (0.30f + 0.70f * bell);
            float splitX = (2.2f + 5.8f * bell) * (0.72f + 0.28f * MathF.Abs(HashSigned(tick * 13 + 7)));
            float splitY = HashSigned(tick * 23 + 5) * 1.1f * bell;

            int glitchIdx = SelectGlitchSequenceIndex(t, tick);
            string activeSerial = GlitchSerialSequence[glitchIdx];
            string warmEcho = GlitchSerialSequence[Math.Max(0, glitchIdx - 1)];
            string coolEcho = GlitchSerialSequence[Math.Min(GlitchSerialSequence.Length - 1, glitchIdx + 1)];

            float flashBurst = MathF.Pow(MathF.Max(0f, MathF.Sin(MathF.Pow(t, 0.72f) * MathF.PI)), 1.35f);
            float lockSnap = t > 0.82f ? SmoothStep(0.82f, 1.0f, t) * 0.55f : 0f;

            _bandAlpha = Mathf.Lerp(0.86f, 1.0f, t);
            _ruleAlpha = 1.0f;
            _ruleHalfWidth = RuleNominalHalfWidth * (0.98f + 0.24f * flashBurst);
            _ruleFlash = Mathf.Clamp(flashBurst * 0.96f + lockSnap, 0f, 1f);
            _ruleJitterY = jy * 0.45f;
            _sheenStrength = 0.90f * bell;
            _sheenNormX = HashSigned(tick * 19 + 2) * 0.35f;
            _pipScale = 1.0f + 0.55f * flashBurst;
            _pipAlpha = 1.0f;
            _emberVisibility = SmoothStep(0.45f, 1.0f, t) * 0.55f;
            _emberPhase = t * 0.25f;
            _verticalOffset = 0f;

            SetSideLabelsGhostStyle(ghost: true);

            if (_codeLabel != null)
            {
                float coreAlpha = (tick % 7 == 4) ? 0.72f : 0.98f;
                float boost = 1.0f + 0.14f * flashBurst;
                _codeLabel.Visible = true;
                _codeLabel.Text = activeSerial;
                _codeLabel.Position = new Vector2(jx, CodeBoxY + jy);
                _codeLabel.Modulate = new Color(boost, boost, boost, coreAlpha);
            }

            float ghostAlpha = (0.18f + 0.16f * bell) * (1f - SmoothStep(0.82f, 1.0f, t));
            if (_codeLeftLabel != null)
            {
                _codeLeftLabel.Visible = ghostAlpha > 0.004f;
                _codeLeftLabel.Text = warmEcho;
                _codeLeftLabel.Position = new Vector2(jx - splitX * 1.45f, CodeBoxY + jy - splitY);
                _codeLeftLabel.Modulate = new Color(1.08f, 1.04f, 0.96f, ghostAlpha);
            }

            if (_codeRightLabel != null)
            {
                _codeRightLabel.Visible = ghostAlpha > 0.004f;
                _codeRightLabel.Text = coolEcho;
                _codeRightLabel.Position = new Vector2(jx + splitX * 1.45f, CodeBoxY + jy + splitY);
                _codeRightLabel.Modulate = new Color(0.98f, 1.04f, 1.10f, ghostAlpha);
            }

            if (_titleLabel != null)
            {
                float titleFlicker = (tick % 5 == 2) ? 0.62f : 1.0f;
                float titleAlpha = Mathf.Lerp(0.18f, 0.98f, SmoothStep(0.20f, 0.96f, t)) * titleFlicker;
                float titleJx = jx * 0.35f * (1f - t);
                _titleLabel.Visible = titleAlpha > 0.004f;
                _titleLabel.Position = new Vector2(titleJx, TitleBoxY);
                _titleLabel.Modulate = new Color(1f, 1f, 1f, titleAlpha);
            }
        }
        else if (p < EclipseHoldEnd)
        {
            // Phase C [0.44..0.82]: Locked cleanly into #A???? above 未竟之作 · 明 with glowing embers.
            float t = (p - EclipseGlitchEnd) / (EclipseHoldEnd - EclipseGlitchEnd);
            float settleFlash = MathF.Exp(-t * 14f) * 0.42f;

            // Subtle deterministic 1-frame archive dim pulse (twice during hold).
            bool dimPulseA = p is >= 0.585f and <= 0.600f;
            bool dimPulseB = p is >= 0.734f and <= 0.746f;
            bool inDimPulse = dimPulseA || dimPulseB;

            _bandAlpha = 1.0f;
            _ruleAlpha = inDimPulse ? 0.86f : 1.0f;
            _ruleHalfWidth = RuleNominalHalfWidth * (1.0f + 0.06f * settleFlash);
            _ruleFlash = settleFlash;
            _ruleJitterY = 0f;
            _sheenNormX = Mathf.Lerp(-1.10f, 1.10f, t);
            _sheenStrength = 0.52f * MathF.Sin(t * MathF.PI);
            _pipScale = 1.0f + 0.22f * settleFlash + 0.06f * MathF.Sin(t * MathF.PI * 2f);
            _pipAlpha = inDimPulse ? 0.84f : 1.0f;
            _emberVisibility = 1.0f;
            _emberPhase = 0.25f + t * 0.75f;
            _verticalOffset = 0f;

            SetSideLabelsGhostStyle(ghost: true);

            if (_codeLabel != null)
            {
                _codeLabel.Visible = true;
                _codeLabel.Text = _primaryCode;
                _codeLabel.Position = new Vector2(0f, CodeBoxY);
                float codeAlpha = inDimPulse ? 0.68f : 0.98f;
                float codeBoost = 1.0f + 0.12f * settleFlash;
                _codeLabel.Modulate = new Color(codeBoost, codeBoost, codeBoost, codeAlpha);
            }

            if (_codeLeftLabel != null)
            {
                _codeLeftLabel.Visible = inDimPulse;
                if (inDimPulse)
                {
                    _codeLeftLabel.Text = _primaryCode;
                    _codeLeftLabel.Position = new Vector2(-1.4f, CodeBoxY);
                    _codeLeftLabel.Modulate = new Color(1f, 1f, 1f, 0.20f);
                }
            }

            if (_codeRightLabel != null)
            {
                _codeRightLabel.Visible = inDimPulse;
                if (inDimPulse)
                {
                    _codeRightLabel.Text = _primaryCode;
                    _codeRightLabel.Position = new Vector2(1.4f, CodeBoxY);
                    _codeRightLabel.Modulate = new Color(1f, 1f, 1f, 0.22f);
                }
            }

            if (_titleLabel != null)
            {
                _titleLabel.Visible = true;
                _titleLabel.Position = new Vector2(0f, TitleBoxY);
                _titleLabel.Modulate = new Color(1f, 1f, 1f, inDimPulse ? 0.92f : 1.0f);
            }
        }
        else
        {
            // Phase D [0.82..1.00]: Smooth ethereal upward drift & fade-out.
            float t = (p - EclipseHoldEnd) / (1f - EclipseHoldEnd);
            float ease = EaseInCubic(t);
            float alpha = 1f - ease;

            _bandAlpha = alpha;
            _ruleAlpha = alpha;
            _ruleHalfWidth = RuleNominalHalfWidth * Mathf.Lerp(1.0f, 0.86f, ease);
            _ruleFlash = 0f;
            _ruleJitterY = 0f;
            _sheenStrength = 0f;
            _sheenNormX = -2f;
            _pipScale = Mathf.Lerp(1.0f, 0.60f, ease);
            _pipAlpha = alpha;
            _emberVisibility = alpha * 0.85f;
            _emberPhase = 1.0f + t * 0.35f;
            _verticalOffset = Mathf.Lerp(0f, -10f, EaseOutCubic(t));

            if (_codeLeftLabel != null) _codeLeftLabel.Visible = false;
            if (_codeRightLabel != null) _codeRightLabel.Visible = false;

            if (_codeLabel != null)
            {
                _codeLabel.Visible = alpha > 0.004f;
                _codeLabel.Text = _primaryCode;
                _codeLabel.Position = new Vector2(0f, CodeBoxY);
                _codeLabel.Modulate = new Color(1f, 1f, 1f, alpha * 0.98f);
            }

            if (_titleLabel != null)
            {
                _titleLabel.Visible = alpha > 0.004f;
                _titleLabel.Position = new Vector2(0f, TitleBoxY);
                _titleLabel.Modulate = new Color(1f, 1f, 1f, alpha);
            }
        }
    }

    private void DrawFeatheredBackingBand(float cx, float ry)
    {
        Color bandBase = _mode switch
        {
            SunAndMoonBannerMode.Moon => MoonBandTint,
            SunAndMoonBannerMode.Sun => SunBandTint,
            _ => EclipseBandTint,
        };

        // 5 vertical stations (4 non-degenerate feathered bands) so top, bottom, left, and right
        // all dissolve smoothly to alpha = 0 with zero boxy rectangle silhouette.
        ReadOnlySpan<float> yOffsets = [-54f, -26f, 2f, 30f, 58f];
        ReadOnlySpan<float> yWeights = [0.00f, 0.78f, 1.00f, 0.80f, 0.00f];

        float baseAlpha = bandBase.A * _bandAlpha;
        for (int ix = 0; ix < BandHorizontalSegments; ix++)
        {
            float u0 = (float)ix / BandHorizontalSegments * 2f - 1f;
            float u1 = (float)(ix + 1) / BandHorizontalSegments * 2f - 1f;
            float x0 = cx + u0 * BandHalfWidth;
            float x1 = cx + u1 * BandHalfWidth;
            float wx0 = HorizontalFeatherWeight(MathF.Abs(u0));
            float wx1 = HorizontalFeatherWeight(MathF.Abs(u1));
            if (wx0 <= 0.0005f && wx1 <= 0.0005f)
                continue;

            for (int iy = 0; iy < 4; iy++)
            {
                float y0 = ry + yOffsets[iy];
                float y1 = ry + yOffsets[iy + 1];
                float a00 = baseAlpha * wx0 * yWeights[iy];
                float a10 = baseAlpha * wx1 * yWeights[iy];
                float a11 = baseAlpha * wx1 * yWeights[iy + 1];
                float a01 = baseAlpha * wx0 * yWeights[iy + 1];

                DrawVertexQuad(
                    new Vector2(x0, y0),
                    new Vector2(x1, y0),
                    new Vector2(x1, y1),
                    new Vector2(x0, y1),
                    new Color(bandBase.R, bandBase.G, bandBase.B, a00),
                    new Color(bandBase.R, bandBase.G, bandBase.B, a10),
                    new Color(bandBase.R, bandBase.G, bandBase.B, a11),
                    new Color(bandBase.R, bandBase.G, bandBase.B, a01));
            }
        }

        // Subtle archival accent sheen hugging the hairline rule.
        Color wash = _mode switch
        {
            SunAndMoonBannerMode.Moon => MoonAccentWash,
            SunAndMoonBannerMode.Sun => SunAccentWash,
            _ => EclipseAccentWash,
        };
        float washAlpha = wash.A * _bandAlpha * (1f + 0.55f * _ruleFlash);
        float washHalfW = MathF.Max(_ruleHalfWidth * 1.10f, 80f);
        const float washHalfH = 14f;
        const int washSegs = 8;
        for (int ix = 0; ix < washSegs; ix++)
        {
            float u0 = (float)ix / washSegs * 2f - 1f;
            float u1 = (float)(ix + 1) / washSegs * 2f - 1f;
            float x0 = cx + u0 * washHalfW;
            float x1 = cx + u1 * washHalfW;
            float wx0 = HorizontalFeatherWeight(MathF.Abs(u0));
            float wx1 = HorizontalFeatherWeight(MathF.Abs(u1));
            Color zero = new(wash.R, wash.G, wash.B, 0f);
            Color c0 = new(wash.R, wash.G, wash.B, washAlpha * wx0);
            Color c1 = new(wash.R, wash.G, wash.B, washAlpha * wx1);

            DrawVertexQuad(new Vector2(x0, ry - washHalfH), new Vector2(x1, ry - washHalfH), new Vector2(x1, ry), new Vector2(x0, ry), zero, zero, c1, c0);
            DrawVertexQuad(new Vector2(x0, ry), new Vector2(x1, ry), new Vector2(x1, ry + washHalfH), new Vector2(x0, ry + washHalfH), c0, c1, zero, zero);
        }
    }

    private void DrawTaperedHairlineRule(float cx, float ry)
    {
        Color ruleColor = _mode switch
        {
            SunAndMoonBannerMode.Moon => MoonRuleColor,
            SunAndMoonBannerMode.Sun => SunRuleColor,
            _ => EclipseRuleColor,
        };

        // Leave a graceful clean micro-gap around the center diamond pip.
        float pipGap = 8.5f * MathF.Max(_pipScale, 0.5f);
        if (_ruleHalfWidth <= pipGap + 2f)
            return;

        float shadowBaseAlpha = 0.42f * _ruleAlpha;
        Color shadowRgb = new(0.015f, 0.015f, 0.022f, 1f);

        for (int side = -1; side <= 1; side += 2)
        {
            for (int i = 0; i < RuleHalfSegments; i++)
            {
                float t0 = (float)i / RuleHalfSegments;
                float t1 = (float)(i + 1) / RuleHalfSegments;
                float d0 = Mathf.Lerp(pipGap, _ruleHalfWidth, t0);
                float d1 = Mathf.Lerp(pipGap, _ruleHalfWidth, t1);
                float x0 = cx + side * d0;
                float x1 = cx + side * d1;
                if (x0 > x1)
                {
                    (x0, x1) = (x1, x0);
                    (t0, t1) = (t1, t0);
                }

                float w0 = RuleTaperWeight(t0);
                float w1 = RuleTaperWeight(t1);

                float nx0 = (x0 - cx) / MathF.Max(_ruleHalfWidth, 1f);
                float nx1 = (x1 - cx) / MathF.Max(_ruleHalfWidth, 1f);
                float s0 = _sheenStrength * MathF.Exp(-MathF.Pow((nx0 - _sheenNormX) / 0.24f, 2f));
                float s1 = _sheenStrength * MathF.Exp(-MathF.Pow((nx1 - _sheenNormX) / 0.24f, 2f));

                // Soft dark hairline shadow 1.5px below for readability against daylight sky.
                float sy = ry + 1.5f;
                const float shHalf = 1.05f;
                DrawVertexQuad(
                    new Vector2(x0, sy - shHalf),
                    new Vector2(x1, sy - shHalf),
                    new Vector2(x1, sy + shHalf),
                    new Vector2(x0, sy + shHalf),
                    new Color(shadowRgb.R, shadowRgb.G, shadowRgb.B, shadowBaseAlpha * w0),
                    new Color(shadowRgb.R, shadowRgb.G, shadowRgb.B, shadowBaseAlpha * w1),
                    new Color(shadowRgb.R, shadowRgb.G, shadowRgb.B, shadowBaseAlpha * w1),
                    new Color(shadowRgb.R, shadowRgb.G, shadowRgb.B, shadowBaseAlpha * w0));

                // Crisp luminous hairline rule (slightly fuller near center pip, hair-fine toward tips).
                float h0 = Mathf.Lerp(0.95f, 0.35f, t0) + 0.35f * s0;
                float h1 = Mathf.Lerp(0.95f, 0.35f, t1) + 0.35f * s1;
                Color c0 = new(
                    Mathf.Min(1f, ruleColor.R + 0.22f * s0),
                    Mathf.Min(1f, ruleColor.G + 0.20f * s0),
                    Mathf.Min(1f, ruleColor.B + 0.18f * s0),
                    Mathf.Clamp(ruleColor.A * _ruleAlpha * w0 + 0.16f * s0 * w0, 0f, 1f));
                Color c1 = new(
                    Mathf.Min(1f, ruleColor.R + 0.22f * s1),
                    Mathf.Min(1f, ruleColor.G + 0.20f * s1),
                    Mathf.Min(1f, ruleColor.B + 0.18f * s1),
                    Mathf.Clamp(ruleColor.A * _ruleAlpha * w1 + 0.16f * s1 * w1, 0f, 1f));

                DrawVertexQuad(
                    new Vector2(x0, ry - h0),
                    new Vector2(x1, ry - h1),
                    new Vector2(x1, ry + h1),
                    new Vector2(x0, ry + h0),
                    c0, c1, c1, c0);
            }

            // Tiny archival framing ticks flanking the center diamond pip (batched quad).
            float tickX = cx + side * (pipGap + 14f);
            if (_ruleHalfWidth > pipGap + 36f)
            {
                Color tickCol = new(ruleColor.R, ruleColor.G, ruleColor.B, ruleColor.A * _ruleAlpha * 0.48f);
                DrawVertexQuad(
                    new Vector2(tickX - 0.5f, ry - 2.4f),
                    new Vector2(tickX + 0.5f, ry - 2.4f),
                    new Vector2(tickX + 0.5f, ry + 2.4f),
                    new Vector2(tickX - 0.5f, ry + 2.4f),
                    tickCol, tickCol, tickCol, tickCol);
            }
        }
    }

    private void DrawEclipseRuleFlash(float cx, float ry)
    {
        float flashHalfW = _ruleHalfWidth * (1.08f + 0.26f * _ruleFlash);
        float glowHalfH = 7.5f * _ruleFlash + 1.5f;
        float coreHalfH = 1.6f * _ruleFlash + 0.5f;

        const int segs = 10;
        for (int ix = 0; ix < segs; ix++)
        {
            float u0 = (float)ix / segs * 2f - 1f;
            float u1 = (float)(ix + 1) / segs * 2f - 1f;
            float x0 = cx + u0 * flashHalfW;
            float x1 = cx + u1 * flashHalfW;
            float w0 = MathF.Pow(MathF.Max(0f, 1f - MathF.Abs(u0)), 1.65f);
            float w1 = MathF.Pow(MathF.Max(0f, 1f - MathF.Abs(u1)), 1.65f);

            Color gZero = new(EclipseFlashColor.R, EclipseFlashColor.G, EclipseFlashColor.B, 0f);
            Color g0 = new(EclipseFlashColor.R, EclipseFlashColor.G, EclipseFlashColor.B, 0.36f * _ruleFlash * w0);
            Color g1 = new(EclipseFlashColor.R, EclipseFlashColor.G, EclipseFlashColor.B, 0.36f * _ruleFlash * w1);
            DrawVertexQuad(new Vector2(x0, ry - glowHalfH), new Vector2(x1, ry - glowHalfH), new Vector2(x1, ry), new Vector2(x0, ry), gZero, gZero, g1, g0);
            DrawVertexQuad(new Vector2(x0, ry), new Vector2(x1, ry), new Vector2(x1, ry + glowHalfH), new Vector2(x0, ry + glowHalfH), g0, g1, gZero, gZero);

            Color c0 = new(1f, 0.99f, 0.93f, 0.88f * _ruleFlash * w0);
            Color c1 = new(1f, 0.99f, 0.93f, 0.88f * _ruleFlash * w1);
            DrawVertexQuad(new Vector2(x0, ry - coreHalfH), new Vector2(x1, ry - coreHalfH), new Vector2(x1, ry + coreHalfH), new Vector2(x0, ry + coreHalfH), c0, c1, c1, c0);
        }
    }

    private void DrawCenterDiamondPip(float cx, float ry)
    {
        Color rimColor = _mode switch
        {
            SunAndMoonBannerMode.Moon => MoonRuleColor,
            SunAndMoonBannerMode.Sun => SunRuleColor,
            _ => EclipseRuleColor,
        };
        Color coreColor = _mode switch
        {
            SunAndMoonBannerMode.Moon => MoonPipCore,
            SunAndMoonBannerMode.Sun => SunPipCore,
            _ => EclipseFlashColor,
        };

        float centerSheen = _sheenStrength * MathF.Exp(-MathF.Pow(_sheenNormX / 0.28f, 2f));
        float r = 4.4f * _pipScale;
        Vector2 center = new(cx, ry);

        // Soft circular pip halo behind the diamond.
        DrawFeatheredDot(
            center,
            r * (2.6f + 1.2f * _ruleFlash + 0.6f * centerSheen),
            new Color(rimColor.R, rimColor.G, rimColor.B, (0.24f + 0.28f * _ruleFlash + 0.14f * centerSheen) * _pipAlpha));

        // Subtle drop-shadow for crisp contrast.
        DrawDiamond(center + new Vector2(0f, 1.4f), r + 0.6f, new Color(0.015f, 0.015f, 0.022f, 0.50f * _pipAlpha));

        // Outer rotated diamond.
        DrawDiamond(center, r, new Color(rimColor.R, rimColor.G, rimColor.B, 0.94f * _pipAlpha));

        if (_mode == SunAndMoonBannerMode.EclipseFusion)
        {
            // Dark eclipse occluder inner diamond framed by bright ivory pinpoint.
            DrawDiamond(center, r * 0.56f, new Color(0.04f, 0.03f, 0.035f, 0.92f * _pipAlpha));
            DrawDiamond(center, r * 0.26f, new Color(coreColor.R, coreColor.G, coreColor.B, 0.98f * _pipAlpha));
        }
        else
        {
            DrawDiamond(center, r * 0.44f, new Color(coreColor.R, coreColor.G, coreColor.B, 0.98f * _pipAlpha));
        }
    }

    private void DrawRuleEmbers(float cx, float ry)
    {
        // 7 deterministic floating champagne-amber ember motes along the hairline rule.
        const int emberCount = 7;
        for (int i = 0; i < emberCount; i++)
        {
            float baseNorm = (i - (emberCount - 1) * 0.5f) / ((emberCount - 1) * 0.5f);
            float seed = HashSigned(i * 43 + 9);
            float driftX = baseNorm * _ruleHalfWidth * 0.82f + seed * 14f + MathF.Sign(baseNorm + 0.01f) * _emberPhase * 12f;
            float cycle = (_emberPhase * (0.95f + 0.35f * MathF.Abs(seed)) + i * 0.19f) % 1.0f;
            float riseY = -Mathf.Lerp(1.5f, 15.0f + 7.0f * MathF.Abs(seed), cycle);
            float swayX = MathF.Sin((cycle * MathF.PI * 2f) + i * 1.7f) * 3.5f;
            float lifeAlpha = MathF.Sin(cycle * MathF.PI) * (0.55f + 0.45f * MathF.Cos(cycle * MathF.PI * 4f + i));
            float a = _emberVisibility * Mathf.Clamp(lifeAlpha, 0f, 1f) * 0.80f;
            if (a <= 0.01f)
                continue;

            Vector2 pos = new(cx + driftX + swayX, ry + riseY);
            float radius = 1.15f + 0.65f * (1f - cycle);
            DrawFeatheredDot(pos, radius * 3.2f, new Color(EclipseEmberColor.R, EclipseEmberColor.G, EclipseEmberColor.B, a * 0.38f));
            DrawSolidCircle(pos, radius, new Color(1.00f, 0.95f, 0.80f, a));
        }
    }

    private static int[] CreateSequentialIndices(int capacity)
    {
        int[] indices = new int[capacity];
        for (int i = 0; i < capacity; i++)
            indices[i] = i;
        return indices;
    }

    private void EnsureBatchCapacity(int additional)
    {
        int needed = _batchCount + additional;
        if (needed <= _batchPts.Length)
            return;

        int nextCap = _batchPts.Length;
        while (nextCap < needed)
            nextCap *= 2;

        Array.Resize(ref _batchPts, nextCap);
        Array.Resize(ref _batchCols, nextCap);
        int oldLen = _batchIndices.Length;
        Array.Resize(ref _batchIndices, nextCap);
        for (int i = oldLen; i < nextCap; i++)
            _batchIndices[i] = i;
    }

    private void AddTri(Vector2 p0, Vector2 p1, Vector2 p2, Color c0, Color c1, Color c2)
    {
        if (!float.IsFinite(p0.X) || !float.IsFinite(p0.Y) ||
            !float.IsFinite(p1.X) || !float.IsFinite(p1.Y) ||
            !float.IsFinite(p2.X) || !float.IsFinite(p2.Y))
        {
            return;
        }

        float area2 = MathF.Abs((p1 - p0).Cross(p2 - p0));
        if (!float.IsFinite(area2) || area2 < 0.002f)
            return;

        EnsureBatchCapacity(3);
        int idx = _batchCount;
        _batchPts[idx] = p0;
        _batchPts[idx + 1] = p1;
        _batchPts[idx + 2] = p2;
        _batchCols[idx] = c0;
        _batchCols[idx + 1] = c1;
        _batchCols[idx + 2] = c2;
        _batchCount = idx + 3;
    }

    private void FlushTriBatch()
    {
        if (_batchCount < 3)
        {
            _batchCount = 0;
            return;
        }

        RenderingServer.CanvasItemAddTriangleArray(
            GetCanvasItem(),
            _batchIndices.AsSpan(0, _batchCount),
            _batchPts.AsSpan(0, _batchCount),
            _batchCols.AsSpan(0, _batchCount),
            ReadOnlySpan<Vector2>.Empty,
            ReadOnlySpan<int>.Empty,
            ReadOnlySpan<float>.Empty,
            default,
            -1);
        _batchCount = 0;
    }

    private void DrawDiamond(Vector2 center, float radius, Color color)
    {
        if (radius <= 0.1f || color.A <= 0.002f)
            return;

        DrawVertexQuad(
            new Vector2(center.X, center.Y - radius),
            new Vector2(center.X + radius, center.Y),
            new Vector2(center.X, center.Y + radius),
            new Vector2(center.X - radius, center.Y),
            color, color, color, color);
    }

    private void DrawSolidCircle(Vector2 center, float radius, Color color, int segments = 8)
    {
        if (radius <= 0.1f || color.A <= 0.002f)
            return;

        float step = MathF.Tau / segments;
        for (int i = 0; i < segments; i++)
        {
            float a0 = i * step;
            float a1 = (i + 1) * step;
            AddTri(
                center,
                center + new Vector2(MathF.Cos(a0), MathF.Sin(a0)) * radius,
                center + new Vector2(MathF.Cos(a1), MathF.Sin(a1)) * radius,
                color, color, color);
        }
    }

    private void DrawFeatheredDot(Vector2 center, float radius, Color centerColor)
    {
        if (radius <= 0.25f || centerColor.A <= 0.002f)
            return;

        const int segments = 10;
        Color edgeColor = new(centerColor.R, centerColor.G, centerColor.B, 0f);
        float step = MathF.Tau / segments;
        for (int i = 0; i < segments; i++)
        {
            float a0 = i * step;
            float a1 = (i + 1) * step;
            AddTri(
                center,
                center + new Vector2(MathF.Cos(a0), MathF.Sin(a0)) * radius,
                center + new Vector2(MathF.Cos(a1), MathF.Sin(a1)) * radius,
                centerColor, edgeColor, edgeColor);
        }
    }

    private void DrawVertexQuad(
        Vector2 p0,
        Vector2 p1,
        Vector2 p2,
        Vector2 p3,
        Color c0,
        Color c1,
        Color c2,
        Color c3)
    {
        AddTri(p0, p1, p2, c0, c1, c2);
        AddTri(p0, p2, p3, c0, c2, c3);
    }

    private static int SelectGlitchSequenceIndex(float t, int tick)
    {
        if (t >= 0.88f)
            return GlitchSerialSequence.Length - 1; // "#A????"

        if (t < 0.22f)
            return (tick & 1) == 0 ? 0 : 1; // Rapid #A0002 <-> #A0003 collision

        float progressIdx = Mathf.Lerp(1.0f, GlitchSerialSequence.Length - 1.0f, (t - 0.22f) / 0.66f);
        int jitter = (tick % 3) switch
        {
            0 => -1,
            1 => 1,
            _ => 0,
        };
        return Math.Clamp((int)MathF.Round(progressIdx) + jitter, 0, GlitchSerialSequence.Length - 1);
    }

    private static float HorizontalFeatherWeight(float absNormX)
    {
        float clamped = Mathf.Clamp(1f - absNormX, 0f, 1f);
        float s = clamped * clamped * (3f - 2f * clamped);
        return s * (0.45f + 0.55f * s);
    }

    private static float RuleTaperWeight(float distNorm01)
    {
        float inv = Mathf.Clamp(1f - distNorm01, 0f, 1f);
        return MathF.Pow(inv, 1.35f);
    }

    private static float HashSigned(int seed)
    {
        uint x = unchecked((uint)seed);
        x ^= x >> 16;
        x *= 0x7FEB352Du;
        x ^= x >> 15;
        x *= 0x846CA68Bu;
        x ^= x >> 16;
        return (x & 0xFFFFu) / 32767.5f - 1.0f;
    }

    private static float SmoothStep(float edge0, float edge1, float x)
    {
        float t = Mathf.Clamp((x - edge0) / (edge1 - edge0), 0f, 1f);
        return t * t * (3f - 2f * t);
    }

    private static float EaseOutCubic(float t)
    {
        float inv = 1f - Mathf.Clamp(t, 0f, 1f);
        return 1f - inv * inv * inv;
    }

    private static float EaseInCubic(float t)
    {
        float c = Mathf.Clamp(t, 0f, 1f);
        return c * c * c;
    }

    private static float EaseInOutQuart(float t)
    {
        float c = Mathf.Clamp(t, 0f, 1f);
        if (c < 0.5f)
            return 8f * c * c * c * c;
        float inv = -2f * c + 2f;
        return 1f - inv * inv * inv * inv * 0.5f;
    }

    private static bool IsChineseLocale()
    {
        string lang = LocManager.Instance?.Language ?? "eng";
        return lang.StartsWith("zh", StringComparison.OrdinalIgnoreCase);
    }

    private static string ResolveLocOrFallback(
        string key,
        string fallbackZhs,
        string fallbackEng,
        bool useZhs,
        bool honorLocTable)
    {
        if (honorLocTable)
        {
            try
            {
                if (LocManager.Instance != null && LocString.Exists("monsters", key))
                {
                    var loc = new LocString("monsters", key);
                    string raw = loc.GetRawText();
                    if (!string.IsNullOrWhiteSpace(raw))
                    {
                        return raw.Contains('{') ? loc.GetFormattedText() : raw;
                    }
                }
            }
            catch (Exception)
            {
                // Safely fall back when localization tables are uninitialized (e.g. offscreen probes).
            }
        }

        return useZhs ? fallbackZhs : fallbackEng;
    }

    private static Font GetTitleBaseFont(bool useZhs, bool honorLocTable)
    {
        if (useZhs)
        {
            string? lang = honorLocTable ? LocManager.Instance?.Language : "zhs";
            string primary = string.Equals(lang, "zht", StringComparison.OrdinalIgnoreCase)
                ? FontZhtBoldPath
                : FontZhsBoldPath;
            return TryLoadFontCached(primary)
                ?? TryLoadFontCached(FontZhsBoldPath)
                ?? TryLoadFontCached(FontZhsMediumPath)
                ?? TryLoadFontCached(FontSpectralBoldPath)
                ?? TryLoadFontCached(FontKreonBoldPath)
                ?? ThemeDB.FallbackFont;
        }

        string activeLang = honorLocTable ? (LocManager.Instance?.Language ?? "eng") : "eng";
        string localizedPrimary = activeLang switch
        {
            "jpn" => FontJpnBoldPath,
            "kor" => FontKorBoldPath,
            "rus" => FontRusBoldPath,
            "tha" => FontThaPath,
            _ => FontSpectralBoldPath,
        };

        return TryLoadFontCached(localizedPrimary)
            ?? TryLoadFontCached(FontSpectralBoldPath)
            ?? TryLoadFontCached(FontKreonBoldPath)
            ?? ThemeDB.FallbackFont;
    }

    private static Font GetSerialBaseFont()
    {
        return TryLoadFontCached(FontKreonBoldPath)
            ?? TryLoadFontCached(FontSpectralBoldPath)
            ?? TryLoadFontCached(FontZhsMediumPath)
            ?? ThemeDB.FallbackFont;
    }

    private static Font? TryLoadFontCached(string resPath)
    {
        if (s_fontCache.TryGetValue(resPath, out Font? cached))
        {
            if (cached == null || GodotObject.IsInstanceValid(cached))
                return cached;
        }

        Font? loaded = ResourceLoader.Exists(resPath)
            ? ResourceLoader.Load<Font>(resPath, null, ResourceLoader.CacheMode.Reuse)
            : null;
        s_fontCache[resPath] = loaded;
        return loaded;
    }

    private static Font GetTrackedFont(Font baseFont, int spacingGlyph)
    {
        if (spacingGlyph == 0)
            return baseFont;

        var key = (baseFont, spacingGlyph);
        if (s_variationCache.TryGetValue(key, out FontVariation? cached) &&
            GodotObject.IsInstanceValid(cached) &&
            cached.BaseFont != null &&
            GodotObject.IsInstanceValid(cached.BaseFont))
        {
            return cached;
        }

        var variation = new FontVariation
        {
            BaseFont = baseFont,
            SpacingGlyph = spacingGlyph,
        };
        s_variationCache[key] = variation;
        return variation;
    }
}
