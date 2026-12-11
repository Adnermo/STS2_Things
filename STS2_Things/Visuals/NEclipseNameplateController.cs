using System;
using System.Collections.Generic;
using System.Text;
using Godot;
using MegaCrit.Sts2.addons.mega_text;
using MegaCrit.Sts2.Core.Entities.Creatures;
using MegaCrit.Sts2.Core.Localization;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Nodes.Combat;
using MegaCrit.Sts2.Core.Nodes.Rooms;
using STS2_Things.Monsters;
using STS2_Things.Platform;

namespace STS2_Things.Visuals;

/// <summary>
/// Six-state seamless choreography enum for <see cref="NEclipseNameplateController"/>
/// (<c>明 -&gt; 乱码 -&gt; 分裂为日与月 -&gt; 融合为明</c>, 6.50s loop, plus death dissolve).
/// </summary>
public enum EclipseNameplatePhase
{
    HoldMing = 0,
    GlitchOut = 1,
    SplitHold = 2,
    GlitchMerge = 3,
    Afterglow = 4,
    DeathDissolve = 5,
}

/// <summary>
/// Always-visible looping native nameplate controller mounted on <see cref="NCreatureStateDisplay"/>
/// strictly for Act 3 Journey Boss Phase 3 (<see cref="ThingsEclipseCelestial"/>,
/// <c>未竟之作 #A???? 明</c> / <c>Unfinished #A????: Solunar</c>).
///
/// Renders a curated celestial museum-archive 6.50s seamless loop cleanly ABOVE <c>%HealthBar</c>
/// (<c>-40..-12</c>, never overlapping <c>%PowerContainer</c>):
///   1. <see cref="EclipseNameplatePhase.HoldMing"/>    (<c>[0.00, 2.20]</c>): unified pearl-ivory Ming title.
///   2. <see cref="EclipseNameplatePhase.GlitchOut"/>   (<c>[2.20, 2.75]</c>): deterministic ASCII/code scramble with warm-gold &amp; cool-silver ghost echoes emerging behind the title.
///   3. <see cref="EclipseNameplatePhase.SplitHold"/>   (<c>[2.75, 4.55]</c>): physical slide apart (<c>0.40s</c>) into LEFT Sun (<c>日</c>, warm gold) and RIGHT Moon (<c>月</c>, cool silver) flanking <c>·</c>, followed by a calm <c>1.40s</c> hold.
///   4. <see cref="EclipseNameplatePhase.GlitchMerge"/> (<c>[4.55, 5.30]</c>): slide back together (<c>0.37s</c>) and chromatic glitch collapse (<c>0.38s</c>) locking back into Ming.
///   5. <see cref="EclipseNameplatePhase.Afterglow"/>   (<c>[5.30, 6.50]</c>): exponential champagne-gold brightness settle decaying smoothly into <see cref="EclipseNameplatePhase.HoldMing"/>.
///   6. <see cref="EclipseNameplatePhase.DeathDissolve"/> (<c>1.65s</c>): triggered by <see cref="NotifyBossDying"/>; intense Beat 1 glitch tremor (<c>0.55s</c>) then wide Sun/Moon drift &amp; fade (<c>1.10s</c>).
/// </summary>
[GlobalClass]
public partial class NEclipseNameplateController : Node
{
    public const string NodeName = "ThingsEclipseNameplateController";

    // Guaranteed universal ASCII glyph pool (zero tofu boxes in any font).
    private const string GlitchGlyphPool = "!@#%&*?$+=<>~^0123456789/\\:;[]";
    private const string SplitDividerGlyph = "·";
    private const string SerialPlaceholder = "#A????";

    private const string LeftSplitNodeName = "EclipseSplitLeft";
    private const string RightSplitNodeName = "EclipseSplitRight";

    private const string FallbackMingZhs = "未竟之作 #A???? 明";
    private const string FallbackSunZhs = "杰作 #A0002 日";
    private const string FallbackMoonZhs = "杰作 #A0003 月";
    private const string FallbackMingEng = "Unfinished #A????: Solunar";
    private const string FallbackSunEng = "Masterpiece #A0002: Sun";
    private const string FallbackMoonEng = "Masterpiece #A0003: Moon";

    private const string FontZhsBoldPath = "res://fonts/zhs/SourceHanSerifSC-Bold.otf";
    private const string FontZhsMediumPath = "res://fonts/zhs/SourceHanSerifSC-Medium.otf";
    private const string FontZhtBoldPath = "res://fonts/zht/SourceHanSerifTC-Bold.otf";
    private const string FontJpnBoldPath = "res://fonts/jpn/NotoSansCJKjp-Bold.otf";
    private const string FontKorBoldPath = "res://fonts/kor/GyeonggiCheonnyeonBatangBold.ttf";
    private const string FontRusBoldPath = "res://fonts/rus/FiraSansExtraCondensed-Bold.ttf";
    private const string FontThaPath = "res://fonts/tha/CSChatThaiUI.ttf";
    private const string FontSpectralBoldPath = "res://fonts/spectral_bold.ttf";
    private const string FontKreonBoldPath = "res://fonts/kreon_bold.ttf";

    // Exact 6.50s seamless loop timing constants.
    public const float HoldMingDuration = 2.20f;
    public const float GlitchOutDuration = 0.55f;
    public const float SplitHoldDuration = 1.80f;
    public const float GlitchMergeDuration = 0.75f;
    public const float AfterglowDuration = 1.20f;
    public const float TotalCycleDuration = 6.50f;

    public const float SplitSlideOutDuration = 0.40f;
    public const float MergeSlideInDuration = 0.37f;
    public const float MergeCollapseDuration = 0.38f;
    public const float DeathDissolveDuration = 1.65f;

    private const float GlitchOutEnd = HoldMingDuration + GlitchOutDuration;         // 2.75f
    private const float SplitHoldEnd = GlitchOutEnd + SplitHoldDuration;             // 4.55f
    private const float GlitchMergeEnd = SplitHoldEnd + GlitchMergeDuration;         // 5.30f

    private const float SplitCenterCrossfadeDuration = 0.18f;
    private const float DeathTremorDuration = 0.55f;
    private const float DeathSplitFadeDuration = DeathDissolveDuration - DeathTremorDuration; // 1.10f
    private const float AfterglowDecayRate = 4.5f;
    private const float GlitchOutGhostMaxOffset = 14f;
    private const float MergeCollisionGhostOffset = 12f;
    private const float DeathTremorGhostMaxOffset = 22f;

    // Position nameplate cleanly ABOVE %HealthBar without touching %PowerContainer.
    private const float AboveHpOffsetTop = -40f;
    private const float AboveHpOffsetBottom = -12f;
    private const float DefaultContainerWidth = 484f;
    private const float DefaultContainerHeight = 28f;
    private const float CenterDividerGapPx = 34f;
    private const float HalfDividerGapPx = CenterDividerGapPx * 0.5f;
    private const float SplitLabelHorizontalPadPx = 16f;
    private const float BackdropHorizontalPadPx = 56f;
    private const float MinBackdropHalfWidthPx = 148f;
    private const int DefaultFontSize = 18;

    private static readonly StringName ThemeFont = "font";
    private static readonly StringName ThemeFontSize = "font_size";
    private static readonly StringName ThemeFontColor = "font_color";
    private static readonly StringName ThemeFontOutlineColor = "font_outline_color";
    private static readonly StringName ThemeOutlineSize = "outline_size";
    private static readonly StringName ThemeFontShadowColor = "font_shadow_color";
    private static readonly StringName ThemeShadowOffsetX = "shadow_offset_x";
    private static readonly StringName ThemeShadowOffsetY = "shadow_offset_y";
    private static readonly StringName ThemeShadowOutlineSize = "shadow_outline_size";

    // Curated celestial museum-archive palette (no neon magenta).
    private static readonly Color MingPearlColor = new(0.98f, 0.95f, 0.89f, 1.0f);
    private static readonly Color MingChampagneColor = new(1.00f, 0.92f, 0.74f, 1.0f);
    private static readonly Color SunGoldColor = new(1.00f, 0.86f, 0.46f, 1.0f);
    private static readonly Color MoonSilverColor = new(0.80f, 0.91f, 1.00f, 1.0f);
    private static readonly Color DarkOutlineColor = new(0.025f, 0.022f, 0.036f, 0.94f);
    private static readonly Color DropShadowColor = new(0.015f, 0.014f, 0.024f, 0.62f);
    private static readonly Color BackdropTintColor = new(0.02f, 0.022f, 0.045f, 0.72f);

    // Strictly universal ASCII residual serial fragments.
    private static readonly string[] GlitchOutEarlySerials =
    [
        "#A?0?3",
        "#A0?02",
        "#A?002",
        "#A0?03",
    ];

    private static readonly string[] GlitchOutLateSerials =
    [
        "#A0002",
        "#A0003",
        "#A0?02",
        "#A?003",
        "#A0003",
        "#A0002",
    ];

    private static readonly string[] MergeCollapseSerials =
    [
        "#A0002",
        "#A0003",
        "#A?002",
        "#A0?03",
        "#A?0?3",
        "#A0??2",
        "#A????",
    ];

    private static readonly char[] TokenSeparators = [' ', ':', '：', '·'];

    private static readonly Dictionary<string, Font?> s_fontCache = new(StringComparer.Ordinal);
    private static readonly float s_afterglowTail = MathF.Exp(-AfterglowDecayRate);
    private static readonly float s_afterglowNorm = 1f / (1f - s_afterglowTail);

    private readonly StringBuilder _scratchSb = new(64);

    private NCreatureStateDisplay? _stateDisplay;
    private Control? _nameplateContainer;
    private TextureRect? _nameplateBg;
    private MegaLabel? _nameplateLabel;
    private Control? _powerContainer;
    private Creature? _creature;

    private Label? _splitLeftLabel;
    private Label? _splitRightLabel;

    private string _mingTitle = FallbackMingZhs;
    private string _sunTitle = FallbackSunZhs;
    private string _moonTitle = FallbackMoonZhs;
    private string _sunTrailToken = "日";
    private string _moonTrailToken = "月";
    private string _knownTwinGlyphs = "杰作日月";
    private int _serialStart = 5;
    private int _serialLength = 6;
    private bool _useZhs = true;
    private bool? _forcedZhs;
    private bool _titlesInitialized;

    private Font? _resolvedFont;
    private int _resolvedFontSize = DefaultFontSize;
    private float _mingWidth;
    private float _sunWidth;
    private float _moonWidth;
    private bool _widthsValid;
    private float _lastLayoutContainerWidth = -1f;

    private EclipseNameplatePhase _phase = EclipseNameplatePhase.HoldMing;
    private float _cycleTime;
    private float _deathTimer;
    private bool _deterministicMode;

    private string _currentMainText = FallbackMingZhs;
    private string _lastMainText = string.Empty;
    private float _leftSplitOffsetX;
    private float _rightSplitOffsetX;
    private float _splitVisibility;

    private EclipseNameplatePhase _cachedGlitchPhase = (EclipseNameplatePhase)(-1);
    private int _cachedGlitchTick = -1;
    private string _cachedGlitchText = string.Empty;
    private string _cachedSplitExitGlitchText = string.Empty;

    private Color _lastMainFontColor = new(-1f, -1f, -1f, -1f);
    private bool? _twinsInGhostStyle;
    private bool _clampedDividerFontSize;
    private bool _appliedMainOutlineOverrides;
    private bool _appliedLabelFontOverride;

    private bool _capturedLabelState;
    private float _baseLabelOffsetLeft = -5f;
    private float _baseLabelOffsetRight = 5f;
    private Color _baseLabelModulate = Colors.White;
    private bool _baseLabelVisible = true;
    private bool _baseLabelHadFontOverride;
    private Font? _baseLabelOriginalFont;

    private bool _capturedContainerState;
    private bool _baseContainerClipContents;

    private bool _capturedBgState;
    private float _baseBgOffsetLeft;
    private float _baseBgOffsetRight;
    private Color _baseBgModulate = Colors.White;

    private bool? _lastContainerVisible;
    private bool? _lastMainVisible;
    private Color _lastMainModulate = new(-1f, -1f, -1f, -1f);
    private float _lastMainJitterX = float.NaN;
    private bool? _lastSplitLeftVisible;
    private bool? _lastSplitRightVisible;
    private float _lastSplitLeftOffsetX = float.NaN;
    private float _lastSplitRightOffsetX = float.NaN;
    private float _lastSplitContainerW = float.NaN;
    private float _lastSplitContainerH = float.NaN;
    private Color _lastSplitModulate = new(-1f, -1f, -1f, -1f);
    private bool? _lastBgVisible;
    private Color _lastBgModulate = new(-1f, -1f, -1f, -1f);
    private float _lastBgOffsetLeft = float.NaN;
    private float _lastBgOffsetRight = float.NaN;

    public EclipseNameplatePhase CurrentPhase => _phase;
    public float CycleTime => _cycleTime;
    public string CurrentMainText => _currentMainText;
    public string LeftSplitText => _sunTitle;
    public string RightSplitText => _moonTitle;
    public float LeftSplitOffsetX => _leftSplitOffsetX;
    public float RightSplitOffsetX => _rightSplitOffsetX;
    public float SplitVisibility => _splitVisibility;

    public static NEclipseNameplateController? Find(NCreatureStateDisplay? stateDisplay)
    {
        if (stateDisplay == null || !GodotObject.IsInstanceValid(stateDisplay))
            return null;

        return stateDisplay.GetNodeOrNull<NEclipseNameplateController>(NodeName);
    }

    public static NEclipseNameplateController? FindOnCreature(Creature? creature)
    {
        if (creature == null)
            return null;

        NCreature? node = Sts2VersionSeam.GetCreatureNode(creature) ?? creature.GetCreatureNode();
        if ((node == null || !GodotObject.IsInstanceValid(node)) &&
            NCombatRoom.Instance is { } room &&
            GodotObject.IsInstanceValid(room))
        {
            foreach (NCreature removing in room.RemovingCreatureNodes)
            {
                if (GodotObject.IsInstanceValid(removing) && removing.Entity == creature)
                {
                    node = removing;
                    break;
                }
            }
        }
        if (node == null || !GodotObject.IsInstanceValid(node))
            return null;

        NCreatureStateDisplay? display = node.GetNodeOrNull<NCreatureStateDisplay>("%HealthBar")
            ?? node.GetNodeOrNull<NCreatureStateDisplay>("HealthBar")
            ?? node.GetNodeOrNull<NCreatureStateDisplay>("StateDisplay")
            ?? node.FindChild("HealthBar", recursive: true, owned: false) as NCreatureStateDisplay
            ?? node.FindChild("StateDisplay", recursive: true, owned: false) as NCreatureStateDisplay;
        return Find(display);
    }

    public static NEclipseNameplateController? EnsureAttached(
        NCreatureStateDisplay stateDisplay,
        Creature creature)
    {
        if (stateDisplay == null || !GodotObject.IsInstanceValid(stateDisplay))
            return null;
        if (creature?.Monster is not ThingsEclipseCelestial)
            return null;

        NEclipseNameplateController? existing = Find(stateDisplay);
        if (existing != null && GodotObject.IsInstanceValid(existing))
        {
            existing.Bind(stateDisplay, creature);
            return existing;
        }

        var controller = new NEclipseNameplateController
        {
            Name = NodeName,
        };
        stateDisplay.AddChild(controller);
        controller.Bind(stateDisplay, creature);
        return controller;
    }

    public static void NotifyBossDying(Creature? creature)
    {
        if (creature?.Monster is not ThingsEclipseCelestial)
            return;

        NEclipseNameplateController? ctrl = FindOnCreature(creature);
        if (ctrl != null && GodotObject.IsInstanceValid(ctrl))
        {
            ctrl.BeginDeathDissolve();
        }
    }

    private void Bind(NCreatureStateDisplay stateDisplay, Creature creature)
    {
        bool sameBinding = ReferenceEquals(_stateDisplay, stateDisplay) && ReferenceEquals(_creature, creature);

        _stateDisplay = stateDisplay;
        _creature = creature;

        _nameplateContainer = stateDisplay.GetNodeOrNull<Control>("%NameplateContainer")
            ?? stateDisplay.FindChild("NameplateContainer", recursive: true, owned: false) as Control;
        _nameplateLabel = stateDisplay.GetNodeOrNull<MegaLabel>("%NameplateLabel")
            ?? stateDisplay.FindChild("NameplateLabel", recursive: true, owned: false) as MegaLabel;
        _powerContainer = stateDisplay.GetNodeOrNull<Control>("%PowerContainer")
            ?? stateDisplay.FindChild("PowerContainer", recursive: true, owned: false) as Control;
        _nameplateBg = _nameplateContainer?.GetNodeOrNull<TextureRect>("Background");

        CaptureBaselineNodeState();
        EnsureSplitLabels();

        if (!sameBinding || !_titlesInitialized)
        {
            if (!sameBinding)
            {
                _phase = EclipseNameplatePhase.HoldMing;
                _cycleTime = 0f;
                _deathTimer = 0f;
            }
            RefreshLocalizedTitles(_forcedZhs);
        }
        else
        {
            SyncTypographyAndMetrics(forceRefreshFont: false);
        }

        ApplyPersistentLayout();
        RenderCurrentFrame(forceUpdate: !sameBinding);
    }

    private void CaptureBaselineNodeState()
    {
        if (!_capturedContainerState &&
            _nameplateContainer != null &&
            GodotObject.IsInstanceValid(_nameplateContainer))
        {
            _baseContainerClipContents = _nameplateContainer.ClipContents;
            _capturedContainerState = true;
        }

        if (!_capturedLabelState &&
            _nameplateLabel != null &&
            GodotObject.IsInstanceValid(_nameplateLabel))
        {
            _baseLabelOffsetLeft = _nameplateLabel.OffsetLeft;
            _baseLabelOffsetRight = _nameplateLabel.OffsetRight;
            _baseLabelModulate = _nameplateLabel.Modulate;
            _baseLabelVisible = _nameplateLabel.Visible;
            _baseLabelHadFontOverride = _nameplateLabel.HasThemeFontOverride(ThemeFont);
            _baseLabelOriginalFont = _baseLabelHadFontOverride
                ? _nameplateLabel.GetThemeFont(ThemeFont)
                : null;
            _capturedLabelState = true;
        }

        if (!_capturedBgState &&
            _nameplateBg != null &&
            GodotObject.IsInstanceValid(_nameplateBg))
        {
            _baseBgOffsetLeft = _nameplateBg.OffsetLeft;
            _baseBgOffsetRight = _nameplateBg.OffsetRight;
            _baseBgModulate = _nameplateBg.Modulate;
            _capturedBgState = true;
        }
    }

    private void EnsureSplitLabels()
    {
        if (_nameplateContainer == null || !GodotObject.IsInstanceValid(_nameplateContainer))
            return;

        if (_splitLeftLabel == null || !GodotObject.IsInstanceValid(_splitLeftLabel))
        {
            _splitLeftLabel = _nameplateContainer.GetNodeOrNull<Label>(LeftSplitNodeName)
                ?? CreateSplitLabel(LeftSplitNodeName);
            if (_splitLeftLabel.GetParent() == null)
            {
                _nameplateContainer.AddChild(_splitLeftLabel);
            }
        }

        if (_splitRightLabel == null || !GodotObject.IsInstanceValid(_splitRightLabel))
        {
            _splitRightLabel = _nameplateContainer.GetNodeOrNull<Label>(RightSplitNodeName)
                ?? CreateSplitLabel(RightSplitNodeName);
            if (_splitRightLabel.GetParent() == null)
            {
                _nameplateContainer.AddChild(_splitRightLabel);
            }
        }

        // Place twin labels behind %NameplateLabel (and above Background) so ghost echoes sit cleanly behind the main title.
        if (_nameplateLabel != null &&
            GodotObject.IsInstanceValid(_nameplateLabel) &&
            ReferenceEquals(_nameplateLabel.GetParent(), _nameplateContainer))
        {
            int mainIdx = _nameplateLabel.GetIndex();
            if (_splitLeftLabel.GetIndex() > mainIdx)
            {
                _nameplateContainer.MoveChild(_splitLeftLabel, mainIdx);
                mainIdx = _nameplateLabel.GetIndex();
            }
            if (_splitRightLabel.GetIndex() > mainIdx)
            {
                _nameplateContainer.MoveChild(_splitRightLabel, mainIdx);
            }
        }
    }

    private static Label CreateSplitLabel(string name)
    {
        return new Label
        {
            Name = name,
            Visible = false,
            MouseFilter = Control.MouseFilterEnum.Ignore,
            HorizontalAlignment = HorizontalAlignment.Center,
            VerticalAlignment = VerticalAlignment.Center,
            ClipText = false,
            AnchorLeft = 0f,
            AnchorRight = 0f,
            AnchorTop = 0f,
            AnchorBottom = 0f,
        };
    }

    public override void _ExitTree()
    {
        DisposeSplitLabel(ref _splitLeftLabel);
        DisposeSplitLabel(ref _splitRightLabel);

        if (_nameplateLabel != null && GodotObject.IsInstanceValid(_nameplateLabel))
        {
            if (_capturedLabelState)
            {
                _nameplateLabel.OffsetLeft = _baseLabelOffsetLeft;
                _nameplateLabel.OffsetRight = _baseLabelOffsetRight;
                _nameplateLabel.Modulate = _baseLabelModulate;
                _nameplateLabel.Visible = _baseLabelVisible;

                if (_appliedLabelFontOverride)
                {
                    if (_baseLabelHadFontOverride &&
                        _baseLabelOriginalFont != null &&
                        GodotObject.IsInstanceValid(_baseLabelOriginalFont))
                    {
                        _nameplateLabel.AddThemeFontOverride(ThemeFont, _baseLabelOriginalFont);
                    }
                    else
                    {
                        _nameplateLabel.RemoveThemeFontOverride(ThemeFont);
                    }
                }
            }

            if (_clampedDividerFontSize && _resolvedFontSize > 0)
            {
                _nameplateLabel.AddThemeFontSizeOverride(ThemeFontSize, _resolvedFontSize);
            }

            string restoreText = _creature?.Name is { } creatureName && !string.IsNullOrWhiteSpace(creatureName)
                ? creatureName
                : _mingTitle;
            if (!string.IsNullOrEmpty(restoreText))
            {
                _nameplateLabel.SetTextAutoSize(restoreText);
            }
        }

        if (_capturedBgState && _nameplateBg != null && GodotObject.IsInstanceValid(_nameplateBg))
        {
            _nameplateBg.OffsetLeft = _baseBgOffsetLeft;
            _nameplateBg.OffsetRight = _baseBgOffsetRight;
            _nameplateBg.Modulate = _baseBgModulate;
        }

        if (_capturedContainerState &&
            _nameplateContainer != null &&
            GodotObject.IsInstanceValid(_nameplateContainer))
        {
            _nameplateContainer.ClipContents = _baseContainerClipContents;
        }

        _appliedLabelFontOverride = false;
        _appliedMainOutlineOverrides = false;
        _clampedDividerFontSize = false;
        _twinsInGhostStyle = null;
        base._ExitTree();
    }

    private static void DisposeSplitLabel(ref Label? label)
    {
        if (label != null && GodotObject.IsInstanceValid(label))
        {
            Label target = label;
            target.Visible = false;
            target.QueueFree();
        }
        label = null;
    }

    internal void ApplyPersistentLayout()
    {
        if (_nameplateContainer != null && GodotObject.IsInstanceValid(_nameplateContainer))
        {
            _nameplateContainer.ClipContents = false;
            _nameplateContainer.MouseFilter = Control.MouseFilterEnum.Ignore;
            if (MathF.Abs(_nameplateContainer.OffsetTop - AboveHpOffsetTop) > 0.25f)
                _nameplateContainer.OffsetTop = AboveHpOffsetTop;
            if (MathF.Abs(_nameplateContainer.OffsetBottom - AboveHpOffsetBottom) > 0.25f)
                _nameplateContainer.OffsetBottom = AboveHpOffsetBottom;

            if (_phase != EclipseNameplatePhase.DeathDissolve)
            {
                _nameplateContainer.Visible = true;
                if (_nameplateContainer.Modulate != Colors.White)
                    _nameplateContainer.Modulate = Colors.White;
            }
        }

        if (_phase != EclipseNameplatePhase.DeathDissolve &&
            _powerContainer != null &&
            GodotObject.IsInstanceValid(_powerContainer))
        {
            Color pm = _powerContainer.Modulate;
            if (pm.A < 0.99f)
            {
                _powerContainer.Modulate = new Color(pm.R, pm.G, pm.B, 1.0f);
            }
        }

        if (!_appliedMainOutlineOverrides &&
            _nameplateLabel != null &&
            GodotObject.IsInstanceValid(_nameplateLabel))
        {
            _nameplateLabel.AddThemeConstantOverride(ThemeOutlineSize, 4);
            _nameplateLabel.AddThemeColorOverride(ThemeFontOutlineColor, DarkOutlineColor);
            _nameplateLabel.AddThemeColorOverride(ThemeFontShadowColor, DropShadowColor);
            _nameplateLabel.AddThemeConstantOverride(ThemeShadowOffsetX, 2);
            _nameplateLabel.AddThemeConstantOverride(ThemeShadowOffsetY, 2);
            _appliedMainOutlineOverrides = true;
        }

        float containerW = GetContainerWidth();
        if (MathF.Abs(containerW - _lastLayoutContainerWidth) > 0.5f)
        {
            _lastLayoutContainerWidth = containerW;
            SyncTypographyAndMetrics(forceRefreshFont: false);
            if (_titlesInitialized)
            {
                RenderCurrentFrame(forceUpdate: false);
            }
        }
    }

    public void RefreshLocalizedTitles(bool? forceZhs = null)
    {
        _forcedZhs = forceZhs;
        bool envIsZhs = IsChineseLocale();
        _useZhs = forceZhs ?? envIsZhs;
        bool honorModelDb = !forceZhs.HasValue || (LocManager.Instance != null && envIsZhs == forceZhs.Value);

        _mingTitle = ResolveMonsterTitle<ThingsEclipseCelestial>(
            FallbackMingZhs, FallbackMingEng, _useZhs, honorModelDb);
        _sunTitle = ResolveMonsterTitle<ThingsSunCelestial>(
            FallbackSunZhs, FallbackSunEng, _useZhs, honorModelDb);
        _moonTitle = ResolveMonsterTitle<ThingsMoonCelestial>(
            FallbackMoonZhs, FallbackMoonEng, _useZhs, honorModelDb);

        _serialStart = _mingTitle.IndexOf(SerialPlaceholder, StringComparison.Ordinal);
        _serialLength = _serialStart >= 0 ? SerialPlaceholder.Length : 0;

        _sunTrailToken = ExtractTrailingToken(_sunTitle, _useZhs ? "日" : "Sun");
        _moonTrailToken = ExtractTrailingToken(_moonTitle, _useZhs ? "月" : "Moon");
        _knownTwinGlyphs = BuildKnownGlyphPool(_mingTitle, _sunTitle, _moonTitle);
        _titlesInitialized = true;

        _cachedGlitchPhase = (EclipseNameplatePhase)(-1);
        _cachedGlitchTick = -1;
        _cachedGlitchText = string.Empty;
        _cachedSplitExitGlitchText = string.Empty;

        SyncTypographyAndMetrics(forceRefreshFont: true);

        if (_splitLeftLabel != null && GodotObject.IsInstanceValid(_splitLeftLabel) &&
            !string.Equals(_splitLeftLabel.Text, _sunTitle, StringComparison.Ordinal))
        {
            _splitLeftLabel.Text = _sunTitle;
        }

        if (_splitRightLabel != null && GodotObject.IsInstanceValid(_splitRightLabel) &&
            !string.Equals(_splitRightLabel.Text, _moonTitle, StringComparison.Ordinal))
        {
            _splitRightLabel.Text = _moonTitle;
        }

        RenderCurrentFrame(forceUpdate: true);
    }

    public void SetDeterministicCycleTime(float cycleSeconds, bool? forceZhs = null)
    {
        _deterministicMode = true;
        if (!_titlesInitialized || (forceZhs.HasValue && _forcedZhs != forceZhs))
        {
            RefreshLocalizedTitles(forceZhs);
        }

        float wrapped = float.IsFinite(cycleSeconds)
            ? cycleSeconds % TotalCycleDuration
            : 0f;
        if (wrapped < 0f)
            wrapped += TotalCycleDuration;

        _cycleTime = wrapped;
        _phase = EvaluateCyclePhase(_cycleTime);
        ApplyPersistentLayout();
        RenderCurrentFrame(forceUpdate: true);
    }

    public void SetDeterministicDeathProgress(float progress01, bool? forceZhs = null)
    {
        _deterministicMode = true;
        if (!_titlesInitialized || (forceZhs.HasValue && _forcedZhs != forceZhs))
        {
            RefreshLocalizedTitles(forceZhs);
        }

        float clamped = float.IsFinite(progress01) ? Mathf.Clamp(progress01, 0f, 1f) : 0f;
        _phase = EclipseNameplatePhase.DeathDissolve;
        _deathTimer = clamped * DeathDissolveDuration;
        ApplyPersistentLayout();
        RenderCurrentFrame(forceUpdate: true);
    }

    public void ClearDeterministicMode()
    {
        _deterministicMode = false;
        if (_forcedZhs.HasValue)
        {
            RefreshLocalizedTitles(forceZhs: null);
        }
    }

    internal void BeginDeathDissolve()
    {
        if (_phase == EclipseNameplatePhase.DeathDissolve)
            return;

        _phase = EclipseNameplatePhase.DeathDissolve;
        _deathTimer = 0f;
        _cachedGlitchPhase = (EclipseNameplatePhase)(-1);
        _cachedGlitchTick = -1;
        SetProcess(true);
        ApplyPersistentLayout();
        RenderCurrentFrame(forceUpdate: true);
    }

    public override void _Process(double delta)
    {
        if (_deterministicMode)
            return;

        float dt = (float)delta;
        if (!float.IsFinite(dt) || dt <= 0f)
            return;

        if (_phase == EclipseNameplatePhase.DeathDissolve)
        {
            if (_deathTimer < DeathDissolveDuration)
            {
                Advance(dt);
            }
            return;
        }

        if (_creature is { IsAlive: false })
            return;

        Advance(dt);
    }

    /// <summary>
    /// Advances the live cycle or active death dissolve by <paramref name="dt"/> seconds.
    /// </summary>
    public void Advance(float dt)
    {
        if (!float.IsFinite(dt) || dt <= 0f)
            return;

        if (!_titlesInitialized)
        {
            RefreshLocalizedTitles(_forcedZhs);
        }

        if (_phase == EclipseNameplatePhase.DeathDissolve)
        {
            _deathTimer = MathF.Min(_deathTimer + dt, DeathDissolveDuration);
            RenderCurrentFrame(forceUpdate: false);
            return;
        }

        _cycleTime = (_cycleTime + dt) % TotalCycleDuration;
        if (_cycleTime < 0f)
            _cycleTime += TotalCycleDuration;

        _phase = EvaluateCyclePhase(_cycleTime);
        RenderCurrentFrame(forceUpdate: false);
    }

    private static EclipseNameplatePhase EvaluateCyclePhase(float cycleTime)
    {
        if (cycleTime < HoldMingDuration)
            return EclipseNameplatePhase.HoldMing;
        if (cycleTime < GlitchOutEnd)
            return EclipseNameplatePhase.GlitchOut;
        if (cycleTime < SplitHoldEnd)
            return EclipseNameplatePhase.SplitHold;
        if (cycleTime < GlitchMergeEnd)
            return EclipseNameplatePhase.GlitchMerge;
        return EclipseNameplatePhase.Afterglow;
    }

    private void RenderCurrentFrame(bool forceUpdate)
    {
        if (!_widthsValid)
        {
            SyncTypographyAndMetrics(forceRefreshFont: false);
        }

        float targetLeftOffset = -(HalfDividerGapPx + _sunWidth * 0.5f);
        float targetRightOffset = +(HalfDividerGapPx + _moonWidth * 0.5f);

        string mainText;
        Color mainColor;
        float mainAlpha;
        float mainBoost = 1.0f;
        float mainJitterX = 0f;
        bool mainVisible = true;

        bool twinsGhost = false;
        float twinAlpha = 0f;
        float twinBoost = 1.0f;
        float leftOff = 0f;
        float rightOff = 0f;

        float backdropExpand = 0f;
        float backdropAlphaScale = 1f;
        bool containerVisible = true;

        switch (_phase)
        {
            case EclipseNameplatePhase.HoldMing:
            {
                mainText = _mingTitle;
                mainColor = MingPearlColor;
                mainAlpha = 1.0f;
                break;
            }

            case EclipseNameplatePhase.GlitchOut:
            {
                float u = Mathf.Clamp((_cycleTime - HoldMingDuration) / GlitchOutDuration, 0f, 1f);
                int tick = Math.Clamp((int)MathF.Floor(u * 12f), 0, 11);
                mainText = GetCachedGlitchText(EclipseNameplatePhase.GlitchOut, tick, u);
                _cachedSplitExitGlitchText = mainText;

                if (u < 0.35f)
                {
                    mainJitterX = HashSigned(tick * 19 + 5) * 1.4f;
                    Color tint = (tick & 1) == 0 ? SunGoldColor : MoonSilverColor;
                    mainColor = MingPearlColor.Lerp(tint, 0.18f);
                    mainAlpha = 0.98f;
                }
                else
                {
                    float lateU = (u - 0.35f) / 0.65f;
                    mainJitterX = HashSigned(tick * 29 + 11) * (1.8f + 1.2f * lateU);
                    mainColor = (tick % 3) switch
                    {
                        0 => MingPearlColor.Lerp(SunGoldColor, 0.38f),
                        1 => MingPearlColor.Lerp(MoonSilverColor, 0.38f),
                        _ => MingPearlColor,
                    };
                    float flicker = (tick % 5 == 2) ? 0.78f : 0.96f;
                    mainAlpha = flicker * Mathf.Lerp(1.0f, 0.84f, SmoothStep(0.72f, 1.0f, u));
                    mainBoost = 1.0f + 0.08f * lateU;
                }

                float ghostU = SmoothStep(0.08f, 1.0f, u);
                twinAlpha = Mathf.Lerp(0f, 0.42f, ghostU);
                float ghostOff = Mathf.Lerp(3f, GlitchOutGhostMaxOffset, EaseOutCubic(u));
                if (twinAlpha > 0.001f)
                {
                    twinsGhost = true;
                    leftOff = -ghostOff;
                    rightOff = ghostOff;
                }
                backdropExpand = SmoothStep(0.45f, 1.0f, u) * 0.16f;
                break;
            }

            case EclipseNameplatePhase.SplitHold:
            {
                float localT = Mathf.Clamp(_cycleTime - GlitchOutEnd, 0f, SplitHoldDuration);
                float slideT = Mathf.Clamp(localT / SplitSlideOutDuration, 0f, 1f);
                float slideEase = EaseOutBackSubtle(slideT);

                // Smooth handoff from GlitchOut's +-14px ghosts to exact symmetric split positions.
                leftOff = Mathf.Lerp(-GlitchOutGhostMaxOffset, targetLeftOffset, slideEase);
                rightOff = Mathf.Lerp(GlitchOutGhostMaxOffset, targetRightOffset, slideEase);

                float snapAlphaT = Mathf.Clamp(localT / 0.22f, 0f, 1f);
                twinAlpha = Mathf.Lerp(0.42f, 1.0f, EaseOutCubic(snapAlphaT));
                float snapFlash = slideT < 0.35f
                    ? MathF.Sin((slideT / 0.35f) * MathF.PI)
                    : 0f;
                twinBoost = 1.0f + 0.20f * snapFlash;
                twinsGhost = false;

                float halfCross = SplitCenterCrossfadeDuration * 0.5f;
                if (localT < halfCross)
                {
                    if (string.IsNullOrEmpty(_cachedSplitExitGlitchText))
                    {
                        _cachedSplitExitGlitchText = GetCachedGlitchText(EclipseNameplatePhase.GlitchOut, 11, 1f);
                    }
                    mainText = _cachedSplitExitGlitchText;
                    mainColor = MingChampagneColor;
                    mainAlpha = 0.84f * (1f - SmoothStep(0f, halfCross, localT));
                }
                else
                {
                    mainText = SplitDividerGlyph;
                    mainColor = MingChampagneColor;
                    float dotFadeIn = SmoothStep(halfCross, SplitCenterCrossfadeDuration + 0.06f, localT);
                    float breathPhase = MathF.Max(0f, localT - SplitCenterCrossfadeDuration) *
                        (MathF.Tau / (SplitHoldDuration - SplitCenterCrossfadeDuration));
                    float breath = 0.68f + 0.07f * MathF.Sin(breathPhase);
                    mainAlpha = dotFadeIn * breath;
                }

                backdropExpand = Mathf.Lerp(0.16f, 1.0f, Mathf.Clamp(slideEase, 0f, 1f));
                break;
            }

            case EclipseNameplatePhase.GlitchMerge:
            {
                float localT = Mathf.Clamp(_cycleTime - SplitHoldEnd, 0f, GlitchMergeDuration);
                if (localT < MergeSlideInDuration)
                {
                    float inT = localT / MergeSlideInDuration;
                    float inEase = EaseInCubic(inT);

                    leftOff = Mathf.Lerp(targetLeftOffset, -MergeCollisionGhostOffset, inEase);
                    rightOff = Mathf.Lerp(targetRightOffset, MergeCollisionGhostOffset, inEase);
                    twinAlpha = inT > 0.72f
                        ? Mathf.Lerp(1.0f, 0.62f, SmoothStep(0.72f, 1.0f, inT))
                        : 1.0f;
                    twinBoost = 1.0f + 0.18f * inEase;
                    twinsGhost = false;

                    mainText = SplitDividerGlyph;
                    mainColor = MingChampagneColor;
                    mainAlpha = 0.68f * (1f - SmoothStep(0f, 0.75f, inT));
                    backdropExpand = 1.0f - inEase;
                }
                else
                {
                    float colT = Mathf.Clamp((localT - MergeSlideInDuration) / MergeCollapseDuration, 0f, 1f);
                    int tick = Math.Clamp((int)MathF.Floor(colT * 10f), 0, 9);
                    mainText = GetCachedGlitchText(EclipseNameplatePhase.GlitchMerge, tick, colT);

                    float damp = 1f - colT;
                    mainJitterX = colT >= 0.88f
                        ? 0f
                        : HashSigned(tick * 37 + 13) * 3.0f * damp * damp;

                    float lockTint = SmoothStep(0.55f, 1.0f, colT);
                    Color activeGlitchCol = (tick % 3) switch
                    {
                        0 => MingPearlColor.Lerp(SunGoldColor, 0.40f),
                        1 => MingPearlColor.Lerp(MoonSilverColor, 0.40f),
                        _ => MingChampagneColor,
                    };
                    mainColor = activeGlitchCol.Lerp(MingChampagneColor, lockTint);

                    // Collision pulse peaks at 1.22x and hands off smoothly into Afterglow at 1.20x.
                    float collisionBurst = MathF.Exp(-colT * 4.2f) * 0.22f;
                    float lockPulse = SmoothStep(0.72f, 1.0f, colT) * 0.20f;
                    mainBoost = 1.0f + MathF.Min(0.22f, collisionBurst + lockPulse);
                    mainAlpha = Mathf.Lerp(0.58f, 1.0f, SmoothStep(0f, 0.14f, colT));

                    float ghostOff = Mathf.Lerp(MergeCollisionGhostOffset, 0f, EaseOutCubic(colT));
                    twinAlpha = 0.62f * (1f - SmoothStep(0f, 0.90f, colT));
                    twinsGhost = true;
                    twinBoost = 1.0f + 0.16f * (1f - colT);
                    leftOff = twinAlpha > 0.001f ? -ghostOff : 0f;
                    rightOff = twinAlpha > 0.001f ? ghostOff : 0f;
                    backdropExpand = 0f;
                }
                break;
            }

            case EclipseNameplatePhase.Afterglow:
            {
                float u = Mathf.Clamp((_cycleTime - GlitchMergeEnd) / AfterglowDuration, 0f, 1f);
                // Normalized exp(-4.5 * u) -> exact 1.0 at u=0 and exact 0.0 at u=1 for seamless 6.50s -> 0.00s wrap.
                float decay = Mathf.Clamp((MathF.Exp(-u * AfterglowDecayRate) - s_afterglowTail) * s_afterglowNorm, 0f, 1f);
                mainText = _mingTitle;
                mainColor = MingPearlColor.Lerp(MingChampagneColor, decay);
                mainBoost = 1.0f + 0.20f * decay;
                mainAlpha = 1.0f;
                break;
            }

            case EclipseNameplatePhase.DeathDissolve:
            default:
            {
                float dt = Mathf.Clamp(_deathTimer, 0f, DeathDissolveDuration);
                if (dt < DeathTremorDuration)
                {
                    // Beat 1 [0.00, 0.55s]: intense shutter glitch tremor on Ming title.
                    float u = dt / DeathTremorDuration;
                    int tick = Math.Clamp((int)MathF.Floor(u * 18f), 0, 17);
                    mainText = GetCachedGlitchText(EclipseNameplatePhase.DeathDissolve, tick, u);
                    _cachedSplitExitGlitchText = mainText;

                    mainJitterX = HashSigned(tick * 41 + 7) * Mathf.Lerp(2.2f, 5.2f, u);
                    mainColor = (tick % 3) switch
                    {
                        0 => MingPearlColor.Lerp(SunGoldColor, 0.45f),
                        1 => MingPearlColor.Lerp(MoonSilverColor, 0.45f),
                        _ => MingChampagneColor,
                    };
                    mainBoost = 1.0f + 0.18f * (0.4f + 0.6f * u);
                    mainAlpha = (tick % 4 == 1) ? 0.66f : 1.0f;

                    float ghostU = SmoothStep(0.10f, 1.0f, u);
                    twinAlpha = Mathf.Lerp(0f, 0.58f, ghostU);
                    float ghostOff = Mathf.Lerp(4f, DeathTremorGhostMaxOffset, EaseOutCubic(u));
                    twinsGhost = true;
                    twinBoost = 1.12f;
                    // Lead gently toward the sky unbinding directions: Moon (silver) drifts LEFT, Sun (gold) drifts RIGHT!
                    leftOff = twinAlpha > 0.001f ? ghostOff : 0f;
                    rightOff = twinAlpha > 0.001f ? -ghostOff : 0f;
                    backdropExpand = ghostU * 0.22f;
                    backdropAlphaScale = 1.0f;
                }
                else
                {
                    // Beat 2 [0.55, 1.65s]: split wide apart matching the sky orbs — Moon (silver) LEFT, Sun (gold) RIGHT — and fade to 0.
                    float u = Mathf.Clamp((dt - DeathTremorDuration) / DeathSplitFadeDuration, 0f, 1f);
                    float burst = EaseOutCubic(Mathf.Clamp(u / 0.26f, 0f, 1f));
                    float drift = EaseOutQuad(Mathf.Clamp((u - 0.20f) / 0.80f, 0f, 1f));
                    float distScale = burst + 0.65f * drift; // 0 -> ~1.0 at u=0.26 -> 1.65 at u=1.0
                    float frac = distScale / 1.65f;

                    leftOff = Mathf.Lerp(DeathTremorGhostMaxOffset, MathF.Abs(targetLeftOffset) * 1.65f, frac);
                    rightOff = Mathf.Lerp(-DeathTremorGhostMaxOffset, -MathF.Abs(targetRightOffset) * 1.65f, frac);

                    if (u < 0.16f)
                    {
                        twinAlpha = Mathf.Lerp(0.58f, 0.96f, EaseOutCubic(u / 0.16f));
                    }
                    else
                    {
                        float fadeU = (u - 0.16f) / 0.84f;
                        twinAlpha = 0.96f * (1f - EaseInOutSine(fadeU));
                    }
                    if (u >= 0.999f)
                        twinAlpha = 0f;

                    twinsGhost = false;
                    twinBoost = 1.0f + 0.18f * (1f - SmoothStep(0f, 0.45f, u));

                    if (u < 0.18f)
                    {
                        if (string.IsNullOrEmpty(_cachedSplitExitGlitchText))
                        {
                            _cachedSplitExitGlitchText = GetCachedGlitchText(EclipseNameplatePhase.DeathDissolve, 17, 1f);
                        }
                        mainText = _cachedSplitExitGlitchText;
                        mainColor = MingChampagneColor;
                        mainAlpha = 0.90f * (1f - SmoothStep(0f, 0.18f, u));
                        mainVisible = mainAlpha > 0.004f;
                    }
                    else
                    {
                        mainText = string.Empty;
                        mainColor = MingPearlColor;
                        mainAlpha = 0f;
                        mainVisible = false;
                    }

                    backdropExpand = Mathf.Lerp(0.22f, 1.0f, burst);
                    backdropAlphaScale = 1f - SmoothStep(0.05f, 0.82f, u);
                    containerVisible = mainVisible || twinAlpha > 0.003f || backdropAlphaScale > 0.003f;
                }
                break;
            }
        }

        _currentMainText = mainText;
        _leftSplitOffsetX = leftOff;
        _rightSplitOffsetX = rightOff;
        _splitVisibility = twinAlpha;

        if (_nameplateContainer != null && GodotObject.IsInstanceValid(_nameplateContainer))
        {
            if (forceUpdate || _lastContainerVisible != containerVisible)
            {
                _lastContainerVisible = containerVisible;
                _nameplateContainer.Visible = containerVisible;
            }
            if (_phase != EclipseNameplatePhase.DeathDissolve && _nameplateContainer.Modulate.A < 0.99f)
            {
                _nameplateContainer.Modulate = Colors.White;
            }
            if (MathF.Abs(_nameplateContainer.OffsetTop - AboveHpOffsetTop) > 0.25f)
            {
                _nameplateContainer.OffsetTop = AboveHpOffsetTop;
                _nameplateContainer.OffsetBottom = AboveHpOffsetBottom;
            }
        }

        ApplyMainLabelVisual(mainText, mainColor, mainBoost, mainAlpha, mainJitterX, mainVisible, forceUpdate);
        ApplySplitLabelVisuals(leftOff, rightOff, twinAlpha, twinBoost, twinsGhost, forceUpdate);
        ApplyBackdropVisual(MathF.Min(leftOff, rightOff), MathF.Max(leftOff, rightOff), backdropExpand, backdropAlphaScale, forceUpdate);
    }

    private void ApplyMainLabelVisual(
        string text,
        Color fontColor,
        float brightnessBoost,
        float alpha,
        float jitterX,
        bool visible,
        bool forceUpdate)
    {
        if (_nameplateLabel == null || !GodotObject.IsInstanceValid(_nameplateLabel))
            return;

        bool shouldShow = visible && alpha > 0.003f && text.Length > 0;
        if (forceUpdate || _lastMainVisible != shouldShow)
        {
            _lastMainVisible = shouldShow;
            _nameplateLabel.Visible = shouldShow;
        }

        if (shouldShow && (forceUpdate || !string.Equals(_lastMainText, text, StringComparison.Ordinal)))
        {
            _lastMainText = text;
            _nameplateLabel.SetTextAutoSize(text);

            bool isDivider = string.Equals(text, SplitDividerGlyph, StringComparison.Ordinal);
            if (isDivider)
            {
                int currentSize = _nameplateLabel.GetThemeFontSize(ThemeFontSize);
                if (currentSize > _resolvedFontSize + 4)
                {
                    _nameplateLabel.AddThemeFontSizeOverride(ThemeFontSize, _resolvedFontSize + 2);
                    _clampedDividerFontSize = true;
                }
            }
            else if (_clampedDividerFontSize)
            {
                _nameplateLabel.AddThemeFontSizeOverride(ThemeFontSize, _resolvedFontSize);
                _clampedDividerFontSize = false;
            }
        }
        else if (!shouldShow)
        {
            _lastMainText = text;
        }

        if (forceUpdate || !ColorsClose(_lastMainFontColor, fontColor))
        {
            _lastMainFontColor = fontColor;
            _nameplateLabel.AddThemeColorOverride(ThemeFontColor, fontColor);
        }

        Color nextModulate = new(brightnessBoost, brightnessBoost, brightnessBoost, alpha);
        if (forceUpdate || !ColorsClose(_lastMainModulate, nextModulate))
        {
            _lastMainModulate = nextModulate;
            _nameplateLabel.Modulate = nextModulate;
        }

        if (_capturedLabelState && (forceUpdate || float.IsNaN(_lastMainJitterX) || MathF.Abs(_lastMainJitterX - jitterX) > 1e-3f))
        {
            _lastMainJitterX = jitterX;
            _nameplateLabel.OffsetLeft = _baseLabelOffsetLeft + jitterX;
            _nameplateLabel.OffsetRight = _baseLabelOffsetRight + jitterX;
        }
    }

    private void ApplySplitLabelVisuals(
        float leftOffsetX,
        float rightOffsetX,
        float alpha,
        float brightnessBoost,
        bool ghostStyle,
        bool forceUpdate)
    {
        bool show = alpha > 0.003f;
        if (!show)
        {
            if ((forceUpdate || _lastSplitLeftVisible != false) && _splitLeftLabel != null && GodotObject.IsInstanceValid(_splitLeftLabel))
            {
                _splitLeftLabel.Visible = false;
            }
            if ((forceUpdate || _lastSplitRightVisible != false) && _splitRightLabel != null && GodotObject.IsInstanceValid(_splitRightLabel))
            {
                _splitRightLabel.Visible = false;
            }
            _lastSplitLeftVisible = false;
            _lastSplitRightVisible = false;
            return;
        }

        EnsureSplitLabels();
        SetTwinLabelsGhostStyle(ghostStyle);

        float containerW = GetContainerWidth();
        float containerH = GetContainerHeight();
        float cx = containerW * 0.5f;
        bool dimsChanged = forceUpdate
            || float.IsNaN(_lastSplitContainerW)
            || MathF.Abs(_lastSplitContainerW - containerW) > 0.05f
            || MathF.Abs(_lastSplitContainerH - containerH) > 0.05f;
        Color mod = new(brightnessBoost, brightnessBoost, brightnessBoost, alpha);
        bool modChanged = forceUpdate || !ColorsClose(_lastSplitModulate, mod);

        if (_splitLeftLabel != null && GodotObject.IsInstanceValid(_splitLeftLabel))
        {
            float boxW = _sunWidth + SplitLabelHorizontalPadPx;
            if (forceUpdate || _lastSplitLeftVisible != true)
            {
                _lastSplitLeftVisible = true;
                _splitLeftLabel.Visible = true;
            }
            if (!string.Equals(_splitLeftLabel.Text, _sunTitle, StringComparison.Ordinal))
                _splitLeftLabel.Text = _sunTitle;
            if (dimsChanged)
                _splitLeftLabel.Size = new Vector2(boxW, containerH);
            if (dimsChanged || float.IsNaN(_lastSplitLeftOffsetX) || MathF.Abs(_lastSplitLeftOffsetX - leftOffsetX) > 1e-3f)
            {
                _lastSplitLeftOffsetX = leftOffsetX;
                _splitLeftLabel.Position = new Vector2(cx + leftOffsetX - boxW * 0.5f, 0f);
            }
            if (modChanged)
                _splitLeftLabel.Modulate = mod;
        }

        if (_splitRightLabel != null && GodotObject.IsInstanceValid(_splitRightLabel))
        {
            float boxW = _moonWidth + SplitLabelHorizontalPadPx;
            if (forceUpdate || _lastSplitRightVisible != true)
            {
                _lastSplitRightVisible = true;
                _splitRightLabel.Visible = true;
            }
            if (!string.Equals(_splitRightLabel.Text, _moonTitle, StringComparison.Ordinal))
                _splitRightLabel.Text = _moonTitle;
            if (dimsChanged)
                _splitRightLabel.Size = new Vector2(boxW, containerH);
            if (dimsChanged || float.IsNaN(_lastSplitRightOffsetX) || MathF.Abs(_lastSplitRightOffsetX - rightOffsetX) > 1e-3f)
            {
                _lastSplitRightOffsetX = rightOffsetX;
                _splitRightLabel.Position = new Vector2(cx + rightOffsetX - boxW * 0.5f, 0f);
            }
            if (modChanged)
                _splitRightLabel.Modulate = mod;
        }

        if (dimsChanged)
        {
            _lastSplitContainerW = containerW;
            _lastSplitContainerH = containerH;
        }
        if (modChanged)
            _lastSplitModulate = mod;
    }

    private void SetTwinLabelsGhostStyle(bool ghost)
    {
        if (_twinsInGhostStyle == ghost)
            return;
        _twinsInGhostStyle = ghost;

        int outlineSize = ghost ? 0 : 4;
        int shadowOffset = ghost ? 0 : 2;
        int shadowOutline = ghost ? 0 : 4;

        ApplyTwinStyle(_splitLeftLabel, SunGoldColor, outlineSize, shadowOffset, shadowOutline);
        ApplyTwinStyle(_splitRightLabel, MoonSilverColor, outlineSize, shadowOffset, shadowOutline);
    }

    private static void ApplyTwinStyle(
        Label? label,
        Color fontColor,
        int outlineSize,
        int shadowOffset,
        int shadowOutline)
    {
        if (label == null || !GodotObject.IsInstanceValid(label))
            return;

        label.AddThemeColorOverride(ThemeFontColor, fontColor);
        label.AddThemeColorOverride(ThemeFontOutlineColor, DarkOutlineColor);
        label.AddThemeConstantOverride(ThemeOutlineSize, outlineSize);
        label.AddThemeColorOverride(ThemeFontShadowColor, DropShadowColor);
        label.AddThemeConstantOverride(ThemeShadowOffsetX, shadowOffset);
        label.AddThemeConstantOverride(ThemeShadowOffsetY, shadowOffset);
        label.AddThemeConstantOverride(ThemeShadowOutlineSize, shadowOutline);
    }

    private void ApplyBackdropVisual(
        float leftOffsetX,
        float rightOffsetX,
        float expandWeight,
        float alphaScale,
        bool forceUpdate)
    {
        if (_nameplateBg == null || !GodotObject.IsInstanceValid(_nameplateBg))
            return;

        float bgAlpha = BackdropTintColor.A * Mathf.Clamp(alphaScale, 0f, 1f);
        bool showBg = bgAlpha > 0.003f;
        if (forceUpdate || _lastBgVisible != showBg)
        {
            _lastBgVisible = showBg;
            _nameplateBg.Visible = showBg;
        }
        if (!showBg)
            return;

        Color nextBgMod = new(BackdropTintColor.R, BackdropTintColor.G, BackdropTintColor.B, bgAlpha);
        if (forceUpdate || !ColorsClose(_lastBgModulate, nextBgMod))
        {
            _lastBgModulate = nextBgMod;
            _nameplateBg.Modulate = nextBgMod;
        }

        float containerW = GetContainerWidth();
        float cx = containerW * 0.5f;
        float baseHalfW = MathF.Max(_mingWidth * 0.5f + BackdropHorizontalPadPx, MinBackdropHalfWidthPx);
        float activeSplitHalf = MathF.Max(
            MathF.Abs(leftOffsetX) + _sunWidth * 0.5f,
            MathF.Abs(rightOffsetX) + _moonWidth * 0.5f) + BackdropHorizontalPadPx;
        float desiredHalfW = Mathf.Lerp(baseHalfW, MathF.Max(baseHalfW, activeSplitHalf), Mathf.Clamp(expandWeight, 0f, 1f));

        // Works accurately regardless of whether Background uses full-width (0..1) or centered anchors.
        float nextLeft = (cx - desiredHalfW) - _nameplateBg.AnchorLeft * containerW;
        float nextRight = (cx + desiredHalfW) - _nameplateBg.AnchorRight * containerW;
        if (forceUpdate || float.IsNaN(_lastBgOffsetLeft) || MathF.Abs(_lastBgOffsetLeft - nextLeft) > 1e-3f || MathF.Abs(_lastBgOffsetRight - nextRight) > 1e-3f)
        {
            _lastBgOffsetLeft = nextLeft;
            _lastBgOffsetRight = nextRight;
            _nameplateBg.OffsetLeft = nextLeft;
            _nameplateBg.OffsetRight = nextRight;
        }
    }

    private void SyncTypographyAndMetrics(bool forceRefreshFont)
    {
        bool needsCjk = _useZhs || ContainsCjk(_mingTitle) || ContainsCjk(_sunTitle) || ContainsCjk(_moonTitle);
        bool forceCrossLocaleFont = _forcedZhs.HasValue && (LocManager.Instance == null || IsChineseLocale() != _forcedZhs.Value);

        if (forceRefreshFont || _resolvedFont == null || !GodotObject.IsInstanceValid(_resolvedFont))
        {
            _resolvedFont = ResolveEffectiveFont(needsCjk, forceCrossLocaleFont);

            if (_nameplateLabel != null &&
                GodotObject.IsInstanceValid(_nameplateLabel) &&
                _resolvedFont != null &&
                GodotObject.IsInstanceValid(_resolvedFont))
            {
                Font? currentLabelFont = _nameplateLabel.LabelSettings?.Font ?? _nameplateLabel.GetThemeFont(ThemeFont);
                bool missingCjk = needsCjk && (currentLabelFont == null ||
                    ReferenceEquals(currentLabelFont, ThemeDB.FallbackFont) ||
                    !FontSupportsSample(currentLabelFont, _mingTitle));
                if (forceCrossLocaleFont || missingCjk)
                {
                    _nameplateLabel.AddThemeFontOverride(ThemeFont, _resolvedFont);
                    _appliedLabelFontOverride = true;
                }
            }
        }

        int resolvedSize = _resolvedFontSize > 0 ? _resolvedFontSize : DefaultFontSize;
        if (_nameplateLabel != null && GodotObject.IsInstanceValid(_nameplateLabel))
        {
            // Sample baseline font size only from the full title, never the single-character divider.
            bool showingDivider = string.Equals(_lastMainText, SplitDividerGlyph, StringComparison.Ordinal);
            if (forceRefreshFont || !showingDivider)
            {
                if (forceRefreshFont && _nameplateLabel.Size.X > 20f)
                {
                    _nameplateLabel.SetTextAutoSize(_mingTitle);
                    _lastMainText = _mingTitle;
                    _clampedDividerFontSize = false;
                }

                int labelSize = _nameplateLabel.LabelSettings?.FontSize
                    ?? _nameplateLabel.GetThemeFontSize(ThemeFontSize);
                if (labelSize > 0)
                {
                    resolvedSize = Math.Clamp(labelSize, 13, 24);
                }
            }
        }
        _resolvedFontSize = resolvedSize;

        ApplyFontToSplitLabel(_splitLeftLabel, _resolvedFont, _resolvedFontSize);
        ApplyFontToSplitLabel(_splitRightLabel, _resolvedFont, _resolvedFontSize);

        _mingWidth = MeasureTextWidth(_resolvedFont, _mingTitle, _resolvedFontSize);
        _sunWidth = MeasureTextWidth(_resolvedFont, _sunTitle, _resolvedFontSize);
        _moonWidth = MeasureTextWidth(_resolvedFont, _moonTitle, _resolvedFontSize);
        _widthsValid = true;
    }

    private static void ApplyFontToSplitLabel(Label? label, Font? font, int fontSize)
    {
        if (label == null || !GodotObject.IsInstanceValid(label))
            return;

        if (font != null && GodotObject.IsInstanceValid(font))
        {
            label.AddThemeFontOverride(ThemeFont, font);
        }
        label.AddThemeFontSizeOverride(ThemeFontSize, fontSize);
    }

    private Font? ResolveEffectiveFont(bool needsCjk, bool forceCrossLocaleFont)
    {
        Font? labelFont = null;
        if (_nameplateLabel != null && GodotObject.IsInstanceValid(_nameplateLabel))
        {
            labelFont = _nameplateLabel.LabelSettings?.Font ?? _nameplateLabel.GetThemeFont(ThemeFont);
        }

        if (needsCjk)
        {
            if (!forceCrossLocaleFont &&
                labelFont != null &&
                GodotObject.IsInstanceValid(labelFont) &&
                !ReferenceEquals(labelFont, ThemeDB.FallbackFont) &&
                FontSupportsSample(labelFont, _mingTitle) &&
                FontSupportsSample(labelFont, _sunTitle) &&
                FontSupportsSample(labelFont, _moonTitle))
            {
                return labelFont;
            }

            string? lang = forceCrossLocaleFont ? "zhs" : LocManager.Instance?.Language;
            string primary = string.Equals(lang, "zht", StringComparison.OrdinalIgnoreCase)
                ? FontZhtBoldPath
                : FontZhsBoldPath;
            return TryLoadFontCached(primary)
                ?? TryLoadFontCached(FontZhsBoldPath)
                ?? TryLoadFontCached(FontZhsMediumPath)
                ?? labelFont
                ?? TryLoadFontCached(FontSpectralBoldPath)
                ?? TryLoadFontCached(FontKreonBoldPath)
                ?? ThemeDB.FallbackFont;
        }

        if (!forceCrossLocaleFont &&
            labelFont != null &&
            GodotObject.IsInstanceValid(labelFont) &&
            !ReferenceEquals(labelFont, ThemeDB.FallbackFont))
        {
            return labelFont;
        }

        string activeLang = forceCrossLocaleFont ? "eng" : (LocManager.Instance?.Language ?? "eng");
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
            ?? labelFont
            ?? ThemeDB.FallbackFont;
    }

    private static bool FontSupportsSample(Font font, string text)
    {
        for (int i = 0; i < text.Length; i++)
        {
            char ch = text[i];
            if (ch <= 0x7F)
                continue;
            if (!font.HasChar(ch))
                return false;
        }
        return true;
    }

    private static bool ContainsCjk(string text)
    {
        for (int i = 0; i < text.Length; i++)
        {
            char ch = text[i];
            if (ch >= 0x4E00 && ch <= 0x9FFF)
                return true;
        }
        return false;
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

    private static float MeasureTextWidth(Font? font, string text, int fontSize)
    {
        if (string.IsNullOrEmpty(text))
            return 0f;

        if (font != null && GodotObject.IsInstanceValid(font))
        {
            Vector2 measured = font.GetStringSize(text, HorizontalAlignment.Left, -1f, fontSize);
            if (float.IsFinite(measured.X) && measured.X > 1f)
                return measured.X;
        }

        // Safe headless fallback estimate when text server returns zero width.
        float estimate = 0f;
        for (int i = 0; i < text.Length; i++)
        {
            char ch = text[i];
            if (ch == ' ')
                estimate += fontSize * 0.34f;
            else if (ch <= 0x7F)
                estimate += fontSize * 0.60f;
            else
                estimate += fontSize * 1.02f;
        }
        return estimate;
    }

    private float GetContainerWidth()
    {
        if (_nameplateContainer != null && GodotObject.IsInstanceValid(_nameplateContainer))
        {
            float w = _nameplateContainer.Size.X;
            if (float.IsFinite(w) && w > 1f)
                return w;
        }
        return DefaultContainerWidth;
    }

    private float GetContainerHeight()
    {
        if (_nameplateContainer != null && GodotObject.IsInstanceValid(_nameplateContainer))
        {
            float h = _nameplateContainer.Size.Y;
            if (float.IsFinite(h) && h > 1f)
                return h;
        }
        return DefaultContainerHeight;
    }

    private string GetCachedGlitchText(EclipseNameplatePhase phase, int tick, float u)
    {
        if (phase == EclipseNameplatePhase.GlitchMerge && u >= 0.88f)
            return _mingTitle;

        // Combine phase sub-region into cache key so transitions across u=0.35 / u=0.68 never reuse stale text.
        int subBucket = phase switch
        {
            EclipseNameplatePhase.GlitchOut => u < 0.35f ? 0 : 1,
            EclipseNameplatePhase.GlitchMerge => u < 0.40f ? 0 : (u < 0.68f ? 1 : 2),
            EclipseNameplatePhase.DeathDissolve => u < 0.25f ? 0 : 1,
            _ => 0,
        };
        int keyTick = (subBucket << 8) | tick;

        if (_cachedGlitchPhase == phase && _cachedGlitchTick == keyTick && _cachedGlitchText.Length > 0)
            return _cachedGlitchText;

        _cachedGlitchPhase = phase;
        _cachedGlitchTick = keyTick;
        _cachedGlitchText = phase switch
        {
            EclipseNameplatePhase.GlitchOut => BuildGlitchOutText(u, tick),
            EclipseNameplatePhase.GlitchMerge => BuildMergeCollapseText(u, tick),
            EclipseNameplatePhase.DeathDissolve => BuildDeathTremorText(u, tick),
            _ => _mingTitle,
        };
        return _cachedGlitchText;
    }

    private string BuildGlitchOutText(float u, int tick)
    {
        int len = _mingTitle.Length;
        if (len == 0)
            return string.Empty;

        _scratchSb.Clear();
        bool hasSerial = _serialStart >= 0 && _serialLength == SerialPlaceholder.Length;

        if (u < 0.35f)
        {
            if (hasSerial)
            {
                string serial = GlitchOutEarlySerials[tick % GlitchOutEarlySerials.Length];
                _scratchSb.Append(_mingTitle, 0, _serialStart);
                _scratchSb.Append(serial);
                int after = _serialStart + _serialLength;
                if (after < len)
                    _scratchSb.Append(_mingTitle, after, len - after);
                return _scratchSb.ToString();
            }

            int midStart = len / 3;
            int midEnd = Math.Min(len, midStart + 4);
            for (int i = 0; i < len; i++)
            {
                char ch = _mingTitle[i];
                if (ch == ' ' || i < midStart || i >= midEnd)
                    _scratchSb.Append(ch);
                else
                    _scratchSb.Append(PickAsciiGlitchChar(tick, i, 17));
            }
            return _scratchSb.ToString();
        }

        float lateU = Mathf.Clamp((u - 0.35f) / 0.65f, 0f, 1f);
        string lateSerial = GlitchOutLateSerials[tick % GlitchOutLateSerials.Length];
        int suffixStart = hasSerial ? _serialStart + _serialLength : len;
        int tailCharStart = SkipLeadingSeparators(_mingTitle, suffixStart);
        uint corruptThreshold = (uint)(Mathf.Lerp(0.45f, 0.92f, lateU) * 100f);

        for (int i = 0; i < len; i++)
        {
            char ch = _mingTitle[i];
            if (ch == ' ' || ch == ':')
            {
                _scratchSb.Append(ch);
                continue;
            }

            if (hasSerial && i >= _serialStart && i < suffixStart)
            {
                int rel = i - _serialStart;
                uint sh = HashUInt32(tick, i, 31);
                _scratchSb.Append(rel >= 2 && (sh % 7u == 0u)
                    ? PickAsciiGlitchChar(tick, i, 37)
                    : lateSerial[rel]);
                continue;
            }

            if (hasSerial && i >= tailCharStart)
            {
                int tailRel = i - tailCharStart;
                if (lateU > 0.42f && tick % 3 == 0)
                {
                    string flashToken = ((tick / 3) & 1) == 0 ? _sunTrailToken : _moonTrailToken;
                    _scratchSb.Append(PickTokenChar(flashToken, tailRel, tick, i));
                }
                else
                {
                    _scratchSb.Append(PickAsciiGlitchChar(tick, i, 43));
                }
                continue;
            }

            uint h = HashUInt32(tick, i, 23);
            if ((h % 100u) < corruptThreshold)
            {
                _scratchSb.Append((h % 5u == 0u)
                    ? PickKnownTitleChar(tick, i, 59)
                    : PickAsciiGlitchChar(tick, i, 29));
            }
            else
            {
                _scratchSb.Append(ch);
            }
        }

        return _scratchSb.ToString();
    }

    private string BuildMergeCollapseText(float colT, int tick)
    {
        if (colT >= 0.88f)
            return _mingTitle;

        int len = _mingTitle.Length;
        if (len == 0)
            return string.Empty;

        _scratchSb.Clear();
        bool hasSerial = _serialStart >= 0 && _serialLength == SerialPlaceholder.Length;

        if (!hasSerial)
        {
            int resolved = Math.Clamp((int)MathF.Floor((colT / 0.88f) * (len + 0.5f)), 0, len);
            for (int i = 0; i < len; i++)
            {
                char ch = _mingTitle[i];
                _scratchSb.Append(ch == ' ' || i < resolved ? ch : PickAsciiGlitchChar(tick, i, 79));
            }
            return _scratchSb.ToString();
        }

        int serialIdx = SelectMergeSerialIndex(colT, tick);
        string serial = MergeCollapseSerials[serialIdx];
        int suffixStart = _serialStart + _serialLength;
        int tailCharStart = SkipLeadingSeparators(_mingTitle, suffixStart);

        float prefixU = Mathf.Clamp((colT - 0.16f) / 0.56f, 0f, 1f);
        int prefixResolved = Math.Clamp((int)MathF.Floor(prefixU * (_serialStart + 0.45f)), 0, _serialStart);
        bool snapSuffix = colT >= 0.68f;

        for (int i = 0; i < len; i++)
        {
            char ch = _mingTitle[i];
            if (ch == ' ' || ch == ':')
            {
                _scratchSb.Append(ch);
                continue;
            }

            if (i < _serialStart)
            {
                if (i < prefixResolved)
                {
                    _scratchSb.Append(ch);
                }
                else
                {
                    uint h = HashUInt32(tick, i, 67);
                    _scratchSb.Append((h % 4u == 0u)
                        ? PickKnownTitleChar(tick, i, 71)
                        : PickAsciiGlitchChar(tick, i, 73));
                }
                continue;
            }

            if (i < suffixStart)
            {
                _scratchSb.Append(serial[i - _serialStart]);
                continue;
            }

            if (snapSuffix || i < tailCharStart)
            {
                _scratchSb.Append(ch);
                continue;
            }

            int tailRel = i - tailCharStart;
            if (colT < 0.40f)
            {
                string flashToken = (tick & 1) == 0 ? _sunTrailToken : _moonTrailToken;
                _scratchSb.Append(HashUInt32(tick, i, 83) % 3u == 0u
                    ? PickAsciiGlitchChar(tick, i, 89)
                    : PickTokenChar(flashToken, tailRel, tick, i));
            }
            else
            {
                float tailU = (colT - 0.40f) / 0.28f;
                int suffixChars = Math.Max(1, len - tailCharStart);
                int tailResolved = (int)MathF.Floor(tailU * suffixChars);
                _scratchSb.Append(tailRel < tailResolved
                    ? ch
                    : PickAsciiGlitchChar(tick, i, 97));
            }
        }

        return _scratchSb.ToString();
    }

    private string BuildDeathTremorText(float u, int tick)
    {
        int len = _mingTitle.Length;
        if (len == 0)
            return string.Empty;

        _scratchSb.Clear();
        bool hasSerial = _serialStart >= 0 && _serialLength == SerialPlaceholder.Length;
        int suffixStart = hasSerial ? _serialStart + _serialLength : len;
        string serial = GlitchOutLateSerials[tick % GlitchOutLateSerials.Length];
        uint corruptThreshold = (uint)(Mathf.Lerp(0.45f, 0.96f, u) * 100f);

        for (int i = 0; i < len; i++)
        {
            char ch = _mingTitle[i];
            if (ch == ' ')
            {
                _scratchSb.Append(' ');
                continue;
            }

            if (hasSerial && i >= _serialStart && i < suffixStart)
            {
                int rel = i - _serialStart;
                uint sh = HashUInt32(tick, i, 107);
                _scratchSb.Append(u >= 0.40f && (sh % 3u == 0u)
                    ? PickAsciiGlitchChar(tick, i, 109)
                    : serial[rel]);
                continue;
            }

            uint h = HashUInt32(tick, i, 113);
            if ((h % 100u) < corruptThreshold)
            {
                _scratchSb.Append((h % 5u == 0u)
                    ? PickKnownTitleChar(tick, i, 127)
                    : PickAsciiGlitchChar(tick, i, 131));
            }
            else
            {
                _scratchSb.Append(ch);
            }
        }

        return _scratchSb.ToString();
    }

    private static int SelectMergeSerialIndex(float colT, int tick)
    {
        if (colT >= 0.82f)
            return MergeCollapseSerials.Length - 1; // "#A????"

        if (colT < 0.22f)
            return (tick & 1) == 0 ? 0 : 1; // Rapid #A0002 <-> #A0003 collision

        float progress = Mathf.Lerp(1.0f, MergeCollapseSerials.Length - 1.0f, (colT - 0.22f) / 0.60f);
        int jitter = (tick % 3) switch
        {
            0 => -1,
            1 => 1,
            _ => 0,
        };
        return Math.Clamp((int)MathF.Round(progress) + jitter, 0, MergeCollapseSerials.Length - 1);
    }

    private static int SkipLeadingSeparators(string text, int startIdx)
    {
        int i = Math.Max(0, startIdx);
        while (i < text.Length && Array.IndexOf(TokenSeparators, text[i]) >= 0)
        {
            i++;
        }
        return i;
    }

    private char PickTokenChar(string token, int relIdx, int tick, int slot)
    {
        if (relIdx >= 0 && relIdx < token.Length)
        {
            char c = token[relIdx];
            if (c != ' ')
                return c;
        }
        return PickAsciiGlitchChar(tick, slot, 53);
    }

    private char PickKnownTitleChar(int tick, int slot, int salt)
    {
        if (_knownTwinGlyphs.Length == 0)
            return PickAsciiGlitchChar(tick, slot, salt);

        uint h = HashUInt32(tick, slot, salt);
        return _knownTwinGlyphs[(int)(h % (uint)_knownTwinGlyphs.Length)];
    }

    private static char PickAsciiGlitchChar(int tick, int slot, int salt)
    {
        uint h = HashUInt32(tick, slot, salt);
        return GlitchGlyphPool[(int)(h % (uint)GlitchGlyphPool.Length)];
    }

    private static uint HashUInt32(int tick, int slot, int salt)
    {
        unchecked
        {
            uint h = (uint)(tick * 2654435761L ^ (slot + 1) * 2246822519L ^ salt * 3266489917L);
            h ^= h >> 15;
            h *= 2246822519U;
            h ^= h >> 13;
            return h;
        }
    }

    private static float HashSigned(int seed)
    {
        unchecked
        {
            uint x = (uint)seed;
            x ^= x >> 16;
            x *= 0x7FEB352Du;
            x ^= x >> 15;
            x *= 0x846CA68Bu;
            x ^= x >> 16;
            return (x & 0xFFFFu) / 32767.5f - 1.0f;
        }
    }

    private static string ExtractTrailingToken(string title, string fallback)
    {
        string trimmed = title.Trim();
        if (trimmed.Length == 0)
            return fallback;

        int sep = trimmed.LastIndexOfAny(TokenSeparators);
        string token = sep >= 0 && sep + 1 < trimmed.Length
            ? trimmed[(sep + 1)..]
            : trimmed;
        return token.Length > 0 ? token : fallback;
    }

    private static string BuildKnownGlyphPool(string a, string b, string c)
    {
        var sb = new StringBuilder(a.Length + b.Length + c.Length);
        AppendUniqueNonSpace(sb, a);
        AppendUniqueNonSpace(sb, b);
        AppendUniqueNonSpace(sb, c);
        return sb.ToString();
    }

    private static void AppendUniqueNonSpace(StringBuilder sb, string source)
    {
        for (int i = 0; i < source.Length; i++)
        {
            char ch = source[i];
            if (char.IsWhiteSpace(ch))
                continue;

            bool exists = false;
            for (int j = 0; j < sb.Length; j++)
            {
                if (sb[j] == ch)
                {
                    exists = true;
                    break;
                }
            }
            if (!exists)
                sb.Append(ch);
        }
    }

    private static bool IsChineseLocale()
    {
        string lang = LocManager.Instance?.Language ?? "eng";
        return lang.StartsWith("zh", StringComparison.OrdinalIgnoreCase);
    }

    private static string ResolveMonsterTitle<TMonster>(
        string fallbackZhs,
        string fallbackEng,
        bool useZhs,
        bool honorModelDb)
        where TMonster : MonsterModel
    {
        if (honorModelDb && LocManager.Instance != null)
        {
            try
            {
                string formatted = ModelDb.Monster<TMonster>().Title.GetFormattedText();
                if (!string.IsNullOrWhiteSpace(formatted) &&
                    !formatted.EndsWith(".name", StringComparison.Ordinal))
                {
                    return formatted;
                }
            }
            catch (Exception ex) when (ex is InvalidOperationException or KeyNotFoundException or ArgumentException or NullReferenceException)
            {
                // Safe fallback when ModelDb or LocManager tables are uninitialized in isolated probes/tests.
            }
        }

        return useZhs ? fallbackZhs : fallbackEng;
    }

    private static bool ColorsClose(Color a, Color b) =>
        MathF.Abs(a.R - b.R) < 0.0005f &&
        MathF.Abs(a.G - b.G) < 0.0005f &&
        MathF.Abs(a.B - b.B) < 0.0005f &&
        MathF.Abs(a.A - b.A) < 0.0005f;

    private static float SmoothStep(float edge0, float edge1, float x)
    {
        if (MathF.Abs(edge1 - edge0) < 1e-6f)
            return x >= edge1 ? 1f : 0f;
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

    private static float EaseOutQuad(float t)
    {
        float inv = 1f - Mathf.Clamp(t, 0f, 1f);
        return 1f - inv * inv;
    }

    private static float EaseInOutSine(float t)
    {
        float c = Mathf.Clamp(t, 0f, 1f);
        return -0.5f * (MathF.Cos(MathF.PI * c) - 1f);
    }

    private static float EaseOutBackSubtle(float t)
    {
        const float c1 = 0.85f; // ~2.7% crisp outward settle landing exactly on 1.0 at t=1.
        const float c3 = c1 + 1f;
        float d = Mathf.Clamp(t, 0f, 1f) - 1f;
        return 1f + c3 * d * d * d + c1 * d * d;
    }
}
