using System;
using System.Globalization;
using Godot;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.Entities.Players;
using MegaCrit.Sts2.Core.Localization;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Nodes.Cards;
using MegaCrit.Sts2.Core.Nodes.Rooms;
using STS2_Things.Afflictions;
using STS2_Things.Config;

namespace STS2_Things.Visuals;

internal enum AsciiOrderVisualState
{
    ReadyOk = 0,
    WaitOutOfOrder = 1,
    SyntaxError = 2,
}

/// <summary>
/// Ultra-clean, high-readability ANSI terminal overlay for <see cref="ThingsAsciiEncoded"/> ("字符化" / "Encoded").
/// Leaves the card's original portrait artwork, title, energy orb, and description text 100% untouched;
/// draws crisp glowing monospace CP437 corner characters (<c>╔ ╗ ╚ ╝</c>) with stepped-dash phosphor rim ticks
/// (<c>═ ─ ·</c>) around the outer card edge, a sleek floating top-right compile-order badge pill with live
/// blinking monospace terminal cursor (<c>_</c>) and gliding top-border phosphor scan highlight, plus glowing
/// monospace character sparks on <c>[SYNTAX ERR]</c> and compile clear:
///   - <c>[01 · OK_]</c> (phosphor emerald-cyan): next card in compile order, 100% full power.
///   - <c>[02 · WAIT_]</c> / <c>[03 · WAIT_]</c> (warm terminal amber + BBS magenta): out of order,
///     50% Attack/Block preview + grants Boss Block if played early.
///   - <c>[SYNTAX ERR_]</c> (terminal crimson flash): triggered briefly when played out of order.
/// </summary>
[GlobalClass]
public partial class NAsciiCardOverlay : Control
{
    public const string EffectScenePath = "res://scenes/cards/overlays/afflictions/things_ascii_encoded.tscn";

    private const float CardWidth = 300f;
    private const float CardHeight = 422f;
    private const float TerminalFps = 10.0f;
    private const float PillScanFps = 10.0f;

    internal static readonly StringName ThemePanel = "panel";
    internal static readonly StringName ThemeFont = "font";
    internal static readonly StringName ThemeFontSize = "font_size";
    internal static readonly StringName ThemeFontColor = "font_color";
    internal static readonly StringName ThemeFontOutlineColor = "font_outline_color";
    internal static readonly StringName ThemeOutlineSize = "outline_size";

    private static string? _cachedBadgeLang;
    private static string? _cachedHeadBadge;
    private static string? _cachedTailBadge;

    internal static readonly Color OkPrimary = new(0.165f, 0.949f, 0.573f, 1.0f);       // #2AF292 phosphor emerald
    internal static readonly Color OkSecondary = new(0.086f, 0.933f, 1.000f, 1.0f);     // #16EEFF electric cyan
    internal static readonly Color OkText = new(0.56f, 1.00f, 0.84f, 1.0f);

    internal static readonly Color WaitPrimary = new(1.000f, 0.824f, 0.298f, 1.0f);     // #FFD24C warm amber-gold
    internal static readonly Color WaitSecondary = new(1.000f, 0.267f, 0.800f, 1.0f);   // #FF44CC vivid BBS magenta
    internal static readonly Color WaitText = new(1.00f, 0.90f, 0.48f, 1.0f);

    internal static readonly Color ErrPrimary = new(1.000f, 0.180f, 0.329f, 1.0f);      // #FF2E54 terminal crimson
    internal static readonly Color ErrSecondary = new(1.000f, 0.580f, 0.720f, 1.0f);    // #FF94B8 hot glitch pink
    internal static readonly Color ErrText = new(1.00f, 0.62f, 0.72f, 1.0f);

    internal static readonly Color PillBg = new(0.024f, 0.039f, 0.094f, 0.94f);         // #060A18 deep CRT obsidian

    [ThreadStatic]
    private static bool _refreshingHand;

    private Control? _effectRoot;
    private Control? _foregroundHost;
    private NAsciiCardFrameDraw? _frameDraw;
    private PanelContainer? _badgePill;
    private NAsciiPillScanOverlay? _pillScanOverlay;
    private StyleBoxFlat? _badgeStyle;
    private Label? _badgeLabel;
    private NCard? _boundCard;

    private float _phaseOffset;
    private float _elapsed;
    private float? _deterministicTime;
    private float _syntaxErrorFlashTimer;
    private float _syntaxErrorFlashDuration = 0.55f;
    private AsciiOrderVisualState _baseState = AsciiOrderVisualState.ReadyOk;
    private string _baseBadgeText = "[01 · OK]";
    private Font? _cachedFont;
    private Font? _appliedBadgeFont;
    private bool _visibilityHooked;
    private bool _foregroundMountQueued;
    private bool _perfSubscribed;
    private bool _isLowPerf;

    // Pre-built badge cursor strings & measured widths (updated only on SyncFromCard / state / font change).
    private string _metricsCanonicalBadge = string.Empty;
    private AsciiOrderVisualState _metricsState = (AsciiOrderVisualState)(-1);
    private Font? _metricsFont;
    private string _cachedBadgeCursorOn = string.Empty;
    private string _cachedBadgeCursorOff = string.Empty;
    private float _cachedPillWidth = 114f;

    // Quantized visual cache to eliminate per-frame theme overrides, HarfBuzz sizing, relayouts, and redraws.
    private bool _hasAppliedVisualState;
    private AsciiOrderVisualState _lastEffectiveState;
    private string _lastCanonicalBadge = string.Empty;
    private bool _lastCursorOn;
    private float _lastQt = float.NaN;
    private float _lastTerminalFps;
    private int _lastErrTick = int.MinValue;
    private float _lastErrRatio = float.NaN;
    private float _lastPillWidth = float.NaN;
    private Vector2 _lastPillSize = new(-1f, -1f);
    private int _lastScanTick = int.MinValue;
    private bool _lastScanLowPerf;

    public int LastSyncedOrderIndex { get; private set; }
    public bool LastSyncedOutOfOrder { get; private set; }
    public string LastBadgeText { get; private set; } = string.Empty;

    public override void _Ready()
    {
        MouseFilter = MouseFilterEnum.Ignore;
        _phaseOffset = ((GetInstanceId() * 2654435761UL) % 10000UL) / 10000.0f * MathF.Tau;
        EnsurePerfSubscribed();
        ApplyPerfProfile();
        EnsureVisualNodes(allowImmediateMount: false);
        ApplyVisualState(_deterministicTime ?? 0f, force: true);
        SyncProcessState();
    }

    public override void _EnterTree()
    {
        base._EnterTree();
        if (!_visibilityHooked)
        {
            VisibilityChanged += SyncProcessState;
            _visibilityHooked = true;
        }
        EnsurePerfSubscribed();
        ApplyPerfProfile();
        EnsureForegroundHostMounted(allowImmediateMount: false);
        SyncProcessState();
    }

    public override void _ExitTree()
    {
        _foregroundMountQueued = false;
        if (_visibilityHooked)
        {
            VisibilityChanged -= SyncProcessState;
            _visibilityHooked = false;
        }
        if (_perfSubscribed)
        {
            ThingsPerfProfile.Changed -= ApplyPerfProfile;
            _perfSubscribed = false;
        }
        SetProcess(false);

        Control? fgHost = _foregroundHost;
        NCollagedCardOverlay.InvalidateForegroundHostCache(fgHost);
        if (fgHost != null && GodotObject.IsInstanceValid(fgHost))
        {
            fgHost.Visible = false;
            NAsciiCardOverlay overlay = this;
            Callable.From(() =>
            {
                if (GodotObject.IsInstanceValid(overlay) && !overlay.IsQueuedForDeletion() && overlay.IsInsideTree())
                    return;

                if (GodotObject.IsInstanceValid(fgHost) && !fgHost.IsQueuedForDeletion())
                {
                    fgHost.GetParent()?.RemoveChild(fgHost);
                    fgHost.QueueFree();
                }

                if (GodotObject.IsInstanceValid(overlay) && ReferenceEquals(overlay._foregroundHost, fgHost))
                    overlay._foregroundHost = null;
            }).CallDeferred();
        }

        base._ExitTree();
    }

    private void EnsurePerfSubscribed()
    {
        if (_perfSubscribed || !IsInsideTree())
            return;
        ThingsPerfProfile.Changed += ApplyPerfProfile;
        _perfSubscribed = true;
    }

    private void ApplyPerfProfile()
    {
        _isLowPerf = ThingsPerfProfile.IsLowPerfEnabled;
    }

    private void SyncProcessState()
    {
        if (!GodotObject.IsInstanceValid(this) || IsQueuedForDeletion())
            return;
        NCollagedCardOverlay.SyncCardForegroundHostState(this, _effectRoot, _foregroundHost);
        bool shouldProcess = Visible && !_deterministicTime.HasValue && IsVisibleInTree();
        if (IsProcessing() != shouldProcess)
            SetProcess(shouldProcess);
    }

    public override void _Process(double delta)
    {
        if (!_deterministicTime.HasValue && (!Visible || !IsVisibleInTree()))
        {
            NCollagedCardOverlay.SyncCardForegroundHostState(this, _effectRoot, _foregroundHost);
            SetProcess(false);
            return;
        }

        NCollagedCardOverlay.SyncCardForegroundHostState(this, _effectRoot, _foregroundHost);

        float dt = (float)delta;
        if (!_deterministicTime.HasValue)
        {
            _elapsed += dt;
            if (_syntaxErrorFlashTimer > 0f)
            {
                _syntaxErrorFlashTimer = MathF.Max(0f, _syntaxErrorFlashTimer - dt);
            }
        }

        ApplyVisualState(_deterministicTime ?? _elapsed, force: false);
    }

    public void SetDeterministicTime(float? timeSeconds)
    {
        if (!GodotObject.IsInstanceValid(this) || IsQueuedForDeletion())
            return;
        _deterministicTime = timeSeconds;
        SyncProcessState();
        ApplyVisualState(timeSeconds ?? _elapsed, force: true);
    }

    public void TriggerSyntaxErrorFlash(float durationSeconds = 0.55f)
    {
        _syntaxErrorFlashDuration = MathF.Max(0.15f, durationSeconds);
        _syntaxErrorFlashTimer = _syntaxErrorFlashDuration;
        SyncProcessState();
        ApplyVisualState(_deterministicTime ?? _elapsed, force: true);
    }

    /// <summary>
    /// Synchronizes the ANSI outer CP437 corner-bracket frame and top-right compile-order badge pill from the
    /// live <see cref="CardModel"/> without touching the card's original portrait, title, or description.
    /// </summary>
    public void SyncFromCard(NCard cardNode, CardModel card, CardPreviewMode previewMode)
    {
        _boundCard = cardNode;
        EnsureVisualNodes(cardNode);

        if (previewMode == CardPreviewMode.Upgrade || card.Affliction is not ThingsAsciiEncoded encoded)
        {
            Visible = false;
            NCollagedCardOverlay.SyncCardForegroundHostState(this, _effectRoot, _foregroundHost);
            SetProcess(false);
            return;
        }

        Visible = true;
        EnsureMonoFont();

        int orderIndex = encoded.GetSyntaxOrderIndex();
        AsciiScaleMode mode = encoded.ResolveActiveMode();
        bool isTailHalf;
        AsciiOrderVisualState state;
        string badgeText;

        if (mode == AsciiScaleMode.None)
        {
            // Inspect / detached preview outside Hand: display clean canonical Head ×2 state.
            orderIndex = 1;
            isTailHalf = false;
            state = AsciiOrderVisualState.ReadyOk;
            badgeText = FormatScaleBadge(isHeadDouble: true);
        }
        else
        {
            isTailHalf = mode == AsciiScaleMode.TailHalf;
            orderIndex = orderIndex > 0 ? orderIndex : (isTailHalf ? 2 : 1);
            state = isTailHalf ? AsciiOrderVisualState.WaitOutOfOrder : AsciiOrderVisualState.ReadyOk;
            badgeText = FormatScaleBadge(isHeadDouble: !isTailHalf);
        }

        LastSyncedOrderIndex = orderIndex;
        LastSyncedOutOfOrder = isTailHalf;
        _baseState = state;
        _baseBadgeText = badgeText;
        LastBadgeText = _syntaxErrorFlashTimer > 0f ? FormatScaleBadge(isHeadDouble: false) : badgeText;

        EnsureBadgeMetrics(
            _syntaxErrorFlashTimer > 0f ? FormatSyntaxErrorBadge() : badgeText,
            _syntaxErrorFlashTimer > 0f ? AsciiOrderVisualState.SyntaxError : state);
        SyncProcessState();
        ApplyVisualState(_deterministicTime ?? _elapsed, force: true);
    }

    private void EnsureVisualNodes(NCard? explicitCard = null, bool allowImmediateMount = true)
    {
        if (_effectRoot == null || !GodotObject.IsInstanceValid(_effectRoot))
        {
            _effectRoot = GetNodeOrNull<Control>("AsciiEffect");
            if (_effectRoot == null)
            {
                _effectRoot = new Control
                {
                    Name = "AsciiEffect",
                    Position = new Vector2(-CardWidth * 0.5f, -CardHeight * 0.5f),
                    Size = new Vector2(CardWidth, CardHeight),
                    MouseFilter = MouseFilterEnum.Ignore,
                };
                AddChild(_effectRoot);
            }
        }

        Control? validFgHost = _foregroundHost != null && GodotObject.IsInstanceValid(_foregroundHost) && !_foregroundHost.IsQueuedForDeletion()
            ? _foregroundHost
            : null;

        if (_frameDraw == null || !GodotObject.IsInstanceValid(_frameDraw))
        {
            _frameDraw = validFgHost?.GetNodeOrNull<NAsciiCardFrameDraw>("FrameDraw")
                ?? _effectRoot.GetNodeOrNull<NAsciiCardFrameDraw>("FrameDraw");
            if (_frameDraw == null)
            {
                _frameDraw = new NAsciiCardFrameDraw
                {
                    Name = "FrameDraw",
                    Position = Vector2.Zero,
                    Size = new Vector2(CardWidth, CardHeight),
                    ZAsRelative = true,
                    ZIndex = 0,
                    MouseFilter = MouseFilterEnum.Ignore,
                };
                _effectRoot.AddChild(_frameDraw);
            }
            else
            {
                _frameDraw.ZAsRelative = true;
                _frameDraw.ZIndex = 0;
            }
        }

        if (_badgePill == null || !GodotObject.IsInstanceValid(_badgePill))
        {
            _badgePill = validFgHost?.GetNodeOrNull<PanelContainer>("OrderBadgePill")
                ?? _effectRoot.GetNodeOrNull<PanelContainer>("OrderBadgePill");
            if (_badgePill == null)
            {
                _badgeStyle = new StyleBoxFlat
                {
                    BgColor = PillBg,
                    BorderColor = OkPrimary,
                    BorderWidthLeft = 2,
                    BorderWidthTop = 2,
                    BorderWidthRight = 2,
                    BorderWidthBottom = 2,
                    CornerRadiusTopLeft = 4,
                    CornerRadiusTopRight = 4,
                    CornerRadiusBottomLeft = 4,
                    CornerRadiusBottomRight = 4,
                    ShadowColor = Colors.Transparent,
                    ShadowSize = 0,
                    ShadowOffset = Vector2.Zero,
                    ContentMarginLeft = 9f,
                    ContentMarginRight = 9f,
                    ContentMarginTop = 3f,
                    ContentMarginBottom = 3f,
                };

                _badgePill = new PanelContainer
                {
                    Name = "OrderBadgePill",
                    ZAsRelative = true,
                    ZIndex = 0,
                    MouseFilter = MouseFilterEnum.Ignore,
                };
                _badgePill.AddThemeStyleboxOverride(ThemePanel, _badgeStyle);

                _badgeLabel = new Label
                {
                    Name = "BadgeLabel",
                    HorizontalAlignment = HorizontalAlignment.Center,
                    VerticalAlignment = VerticalAlignment.Center,
                    MouseFilter = MouseFilterEnum.Ignore,
                    Text = FormatBadgeWithCursor(_baseBadgeText, cursorOn: true),
                };
                _badgeLabel.AddThemeFontSizeOverride(ThemeFontSize, 15);
                _badgeLabel.AddThemeColorOverride(ThemeFontColor, OkText);
                _badgeLabel.AddThemeColorOverride(ThemeFontOutlineColor, new Color(0.01f, 0.02f, 0.05f, 0.96f));
                _badgeLabel.AddThemeConstantOverride(ThemeOutlineSize, 2);
                _appliedBadgeFont = null;
                EnsureMonoFont();
                _badgePill.AddChild(_badgeLabel);
                _effectRoot.AddChild(_badgePill);
            }
            else
            {
                _badgePill.ZAsRelative = true;
                _badgePill.ZIndex = 0;
                _badgeStyle = _badgePill.GetThemeStylebox(ThemePanel) as StyleBoxFlat;
                _badgeLabel = _badgePill.GetNodeOrNull<Label>("BadgeLabel");
                _appliedBadgeFont = null;
                EnsureMonoFont();
            }
        }

        if (_pillScanOverlay == null || !GodotObject.IsInstanceValid(_pillScanOverlay))
        {
            _pillScanOverlay = validFgHost?.GetNodeOrNull<NAsciiPillScanOverlay>("PillScanOverlay")
                ?? _effectRoot.GetNodeOrNull<NAsciiPillScanOverlay>("PillScanOverlay");
            if (_pillScanOverlay == null)
            {
                _pillScanOverlay = new NAsciiPillScanOverlay
                {
                    Name = "PillScanOverlay",
                    ZAsRelative = true,
                    ZIndex = 0,
                    MouseFilter = MouseFilterEnum.Ignore,
                };
                _effectRoot.AddChild(_pillScanOverlay);
            }
            else
            {
                _pillScanOverlay.ZAsRelative = true;
                _pillScanOverlay.ZIndex = 0;
            }
        }

        EnsureForegroundHostMounted(explicitCard, allowImmediateMount);
    }

    private void EnsureForegroundHostMounted(NCard? explicitCard = null, bool allowImmediateMount = true)
    {
        if (_effectRoot == null || !GodotObject.IsInstanceValid(_effectRoot))
            return;

        if (_frameDraw == null && _badgePill == null && _pillScanOverlay == null)
            return;

        if (!NCollagedCardOverlay.TryEnsureCardForegroundHost(
                this,
                _effectRoot,
                ref _foregroundHost,
                "ThingsAsciiFgHost",
                explicitCard ?? _boundCard,
                allowImmediateMount,
                _frameDraw,
                _badgePill,
                _pillScanOverlay))
        {
            if (_foregroundMountQueued)
                return;
            _foregroundMountQueued = true;
            var self = this;
            Callable.From(() =>
            {
                if (!GodotObject.IsInstanceValid(self) || self.IsQueuedForDeletion())
                    return;
                self._foregroundMountQueued = false;
                if (self.IsInsideTree())
                    self.EnsureForegroundHostMounted(allowImmediateMount: true);
            }).CallDeferred();
        }
    }

    private void EnsureMonoFont()
    {
        if (_cachedFont == null || !GodotObject.IsInstanceValid(_cachedFont))
        {
            _cachedFont = NAsciiTheatreStage.GetMonoFont();
        }

        if (_cachedFont != null && GodotObject.IsInstanceValid(_cachedFont) &&
            _badgeLabel != null && GodotObject.IsInstanceValid(_badgeLabel) &&
            !ReferenceEquals(_appliedBadgeFont, _cachedFont))
        {
            _badgeLabel.AddThemeFontOverride(ThemeFont, _cachedFont);
            _appliedBadgeFont = _cachedFont;
        }
    }

    private void EnsureBadgeMetrics(string canonicalBadge, AsciiOrderVisualState state)
    {
        if (_metricsState == state &&
            ReferenceEquals(_metricsFont, _cachedFont) &&
            string.Equals(_metricsCanonicalBadge, canonicalBadge, StringComparison.Ordinal))
        {
            return;
        }

        _metricsCanonicalBadge = canonicalBadge;
        _metricsState = state;
        _metricsFont = _cachedFont;
        _cachedBadgeCursorOn = FormatBadgeWithCursor(canonicalBadge, cursorOn: true);
        _cachedBadgeCursorOff = FormatBadgeWithCursor(canonicalBadge, cursorOn: false);
        _cachedPillWidth = MeasureBadgePillWidth(_cachedFont, canonicalBadge, state, _cachedBadgeCursorOn);
    }

    private void ApplyVisualState(float t, bool force)
    {
        bool flashingError = _syntaxErrorFlashTimer > 0f;
        AsciiOrderVisualState effectiveState = flashingError ? AsciiOrderVisualState.SyntaxError : _baseState;
        string canonicalBadge = flashingError ? FormatSyntaxErrorBadge() : _baseBadgeText;
        LastBadgeText = canonicalBadge;

        bool deterministic = _deterministicTime.HasValue;
        float phaseTerm = deterministic ? 0.0f : _phaseOffset;

        // Live 2 Hz blinking terminal cursor '_' inside the badge pill (4 Hz urgency on SyntaxError),
        // phase-staggered per card in live combat so 10-card hands don't reshape all Labels on the same frame.
        float cursorPeriod = effectiveState == AsciiOrderVisualState.SyntaxError ? 0.25f : 0.50f;
        float cursorCycle = ((t + phaseTerm + 0.22f) % cursorPeriod + cursorPeriod) % cursorPeriod;
        bool cursorOn = cursorCycle < cursorPeriod * 0.60f;

        bool lowPerf = _isLowPerf;
        float terminalFps = (!deterministic && lowPerf)
            ? (effectiveState == AsciiOrderVisualState.WaitOutOfOrder ? 6.0f : (effectiveState == AsciiOrderVisualState.ReadyOk ? 8.0f : TerminalFps))
            : TerminalFps;
        float scanFps = (!deterministic && lowPerf)
            ? (effectiveState == AsciiOrderVisualState.WaitOutOfOrder ? 6.0f : (effectiveState == AsciiOrderVisualState.ReadyOk ? 8.0f : PillScanFps))
            : PillScanFps;
        float qt = MathF.Floor((t + phaseTerm) * terminalFps) / terminalFps;
        int errTick = 0;
        float errRatio = 0f;
        if (effectiveState == AsciiOrderVisualState.SyntaxError)
        {
            errRatio = flashingError ? Godot.Mathf.Clamp(_syntaxErrorFlashTimer / _syntaxErrorFlashDuration, 0f, 1f) : 0.72f;
            errTick = (int)MathF.Floor(t * 18.0f);
        }

        bool stateChanged = !_hasAppliedVisualState || effectiveState != _lastEffectiveState;
        bool badgeChanged = stateChanged || !string.Equals(canonicalBadge, _lastCanonicalBadge, StringComparison.Ordinal);
        if (force || badgeChanged || _cachedFont == null || !GodotObject.IsInstanceValid(_cachedFont))
        {
            EnsureMonoFont();
            EnsureBadgeMetrics(canonicalBadge, effectiveState);
        }

        float pillWidth = _cachedPillWidth;
        bool errChanged = effectiveState == AsciiOrderVisualState.SyntaxError &&
                          (errTick != _lastErrTick || MathF.Abs(errRatio - _lastErrRatio) > 0.02f);
        bool frameDirty = force || stateChanged || qt != _lastQt || terminalFps != _lastTerminalFps || errChanged || pillWidth != _lastPillWidth;
        bool cursorDirty = force || badgeChanged || cursorOn != _lastCursorOn;

        int scanTick = (int)MathF.Floor((t + phaseTerm) * scanFps);
        bool scanDirty = force || frameDirty || scanTick != _lastScanTick || lowPerf != _lastScanLowPerf;

        if (!frameDirty && !cursorDirty && !scanDirty)
            return;

        Color primary;
        Color secondary;
        Color textCol;
        switch (effectiveState)
        {
            case AsciiOrderVisualState.WaitOutOfOrder:
                primary = WaitPrimary;
                secondary = WaitSecondary;
                textCol = WaitText;
                break;
            case AsciiOrderVisualState.SyntaxError:
                primary = ErrPrimary;
                secondary = ErrSecondary;
                textCol = ErrText;
                break;
            default:
                primary = OkPrimary;
                secondary = OkSecondary;
                textCol = OkText;
                break;
        }

        if (cursorDirty && _badgeLabel != null && GodotObject.IsInstanceValid(_badgeLabel))
        {
            string renderedBadge = cursorOn ? _cachedBadgeCursorOn : _cachedBadgeCursorOff;
            if (!string.Equals(_badgeLabel.Text, renderedBadge, StringComparison.Ordinal))
            {
                _badgeLabel.Text = renderedBadge;
            }
        }

        if ((force || stateChanged) && _badgeLabel != null && GodotObject.IsInstanceValid(_badgeLabel))
        {
            _badgeLabel.AddThemeColorOverride(ThemeFontColor, textCol);
        }

        float pulse = 0.5f + 0.5f * MathF.Sin(qt * 2.6f);
        const float pillHeight = 29f;

        if (frameDirty)
        {
            float glitchX = effectiveState == AsciiOrderVisualState.SyntaxError
                ? MathF.Sin(errTick * 19.37f) * 4.5f * errRatio
                : 0f;

            if (_frameDraw != null && GodotObject.IsInstanceValid(_frameDraw))
            {
                _frameDraw.UpdateState(effectiveState, primary, secondary, pulse, glitchX, qt, errRatio, pillWidth);
            }

            if (_badgeStyle != null)
            {
                Color borderCol = primary.Lerp(secondary, pulse * 0.30f);
                Color curBorder = _badgeStyle.BorderColor;
                if (MathF.Abs(curBorder.R - borderCol.R) +
                    MathF.Abs(curBorder.G - borderCol.G) +
                    MathF.Abs(curBorder.B - borderCol.B) +
                    MathF.Abs(curBorder.A - borderCol.A) > 0.004f)
                {
                    _badgeStyle.BorderColor = borderCol;
                }
            }

            if (_badgePill != null && GodotObject.IsInstanceValid(_badgePill))
            {
                float bobY = effectiveState == AsciiOrderVisualState.SyntaxError
                    ? 0f
                    : MathF.Sin(qt * 2.2f) * 1.1f;

                Vector2 pillPos = new(CardWidth + 8f - pillWidth + glitchX, -17f + bobY);
                Vector2 pillSize = new(pillWidth, pillHeight);
                if (pillSize != _lastPillSize)
                {
                    _badgePill.CustomMinimumSize = pillSize;
                    _badgePill.Size = pillSize;
                    if (_pillScanOverlay != null && GodotObject.IsInstanceValid(_pillScanOverlay))
                    {
                        _pillScanOverlay.Size = pillSize;
                    }
                    _lastPillSize = pillSize;
                }

                if (_badgePill.Position.DistanceSquaredTo(pillPos) > 0.01f)
                    _badgePill.Position = pillPos;
                if (_pillScanOverlay != null && GodotObject.IsInstanceValid(_pillScanOverlay) &&
                    _pillScanOverlay.Position.DistanceSquaredTo(pillPos) > 0.01f)
                {
                    _pillScanOverlay.Position = pillPos;
                }
            }
        }

        if (scanDirty && _pillScanOverlay != null && GodotObject.IsInstanceValid(_pillScanOverlay))
        {
            if (force || _pillScanOverlay.IsVisibleInTree())
            {
                float scanSeed = _deterministicTime.HasValue ? 0.22f : (_phaseOffset * 0.15915f);
                float scanU = ((t * 0.56f + scanSeed) % 1.0f + 1.0f) % 1.0f;
                _pillScanOverlay.UpdateScan(primary, secondary, scanU, pulse, effectiveState == AsciiOrderVisualState.SyntaxError, force);
            }
        }

        _hasAppliedVisualState = true;
        _lastEffectiveState = effectiveState;
        _lastCanonicalBadge = canonicalBadge;
        _lastCursorOn = cursorOn;
        _lastQt = qt;
        _lastTerminalFps = terminalFps;
        _lastErrTick = errTick;
        _lastErrRatio = errRatio;
        _lastPillWidth = pillWidth;
        _lastScanTick = scanTick;
        _lastScanLowPerf = lowPerf;
    }

    internal static float MeasureBadgePillWidth(Font? font, string canonicalBadge, AsciiOrderVisualState state) =>
        MeasureBadgePillWidth(font, canonicalBadge, state, FormatBadgeWithCursor(canonicalBadge, cursorOn: true));

    private static float MeasureBadgePillWidth(Font? font, string canonicalBadge, AsciiOrderVisualState state, string sample)
    {
        float minW = state switch
        {
            AsciiOrderVisualState.SyntaxError => 148f,
            AsciiOrderVisualState.WaitOutOfOrder => 134f,
            _ => 114f,
        };
        if (font != null && GodotObject.IsInstanceValid(font))
        {
            float measured = font.GetStringSize(sample, HorizontalAlignment.Left, -1f, 15).X;
            return MathF.Max(minW, MathF.Ceiling(measured + 28f));
        }

        return MathF.Max(minW, sample.Length * 9.6f + 26f);
    }

    internal static string FormatBadgeWithCursor(string canonicalBadge, bool cursorOn)
    {
        if (string.IsNullOrEmpty(canonicalBadge))
            return cursorOn ? "_" : " ";

        if (canonicalBadge.EndsWith(']'))
        {
            return string.Concat(canonicalBadge.AsSpan(0, canonicalBadge.Length - 1), cursorOn ? "_]" : " ]");
        }

        return string.Concat(canonicalBadge, cursorOn ? "_" : " ");
    }

    /// <summary>
    /// Refreshes every card in <paramref name="player"/>'s Hand so position-scaling badges
    /// (<c>[首位 ×2]</c> / <c>[其余 ÷2]</c>), doubled cost, and live doubled/halved previews
    /// update synchronously whenever an Encoded card enters, leaves, or is played from Hand.
    /// </summary>
    public static void RefreshHandOverlays(Player? player)
    {
        if (_refreshingHand)
            return;

        PlayerCombatState? pcs = player?.PlayerCombatState;
        if (pcs == null)
            return;

        _refreshingHand = true;
        try
        {
            // Single mode-sync pass followed by single RecalculateCardValues + single UpdateVisuals pass
            // (NCard.UpdateVisuals already performs ClearPreview + UpdateDynamicVarPreview internally).
            ThingsAsciiEncoded.SyncHandScalingModesOnly(player);
            pcs.RecalculateCardValues();
            System.Collections.Generic.IReadOnlyList<CardModel> handCards = pcs.Hand.Cards;
            for (int i = 0; i < handCards.Count; i++)
            {
                CardModel card = handCards[i];
                if (NCard.FindOnTable(card, PileType.Hand) is { } cardNode &&
                    GodotObject.IsInstanceValid(cardNode) &&
                    cardNode.IsNodeReady())
                {
                    cardNode.UpdateVisuals(PileType.Hand, CardPreviewMode.Normal);
                    if (card.Affliction is ThingsAsciiEncoded encoded)
                    {
                        encoded.MarkSyncedForHand(handCards.Count, visualsUpdated: true);
                    }
                }
                else
                {
                    card.DynamicVars.ClearPreview();
                    card.UpdateDynamicVarPreview(CardPreviewMode.Normal, card.CurrentTarget, card.DynamicVars);
                    if (card.Affliction is ThingsAsciiEncoded encoded)
                    {
                        encoded.MarkSyncedForHand(handCards.Count, visualsUpdated: false);
                    }
                }
            }
        }
        finally
        {
            _refreshingHand = false;
        }
    }

    public static void PlaySyntaxErrorFlash(CardModel card)
    {
        if (NCard.FindOnTable(card) is { } cardNode && GodotObject.IsInstanceValid(cardNode))
        {
            FindOverlay(cardNode)?.TriggerSyntaxErrorFlash(0.55f);
        }

        SpawnDetachedFlashVfx(card, isTailFlash: true);
    }

    public static void PlayCompileClearVfx(CardModel card, bool isHeadDouble = true)
    {
        SpawnDetachedFlashVfx(card, isTailFlash: !isHeadDouble);
    }

    private static void SpawnDetachedFlashVfx(CardModel card, bool isTailFlash)
    {
        if (NCard.FindOnTable(card) is not { } cardNode || !GodotObject.IsInstanceValid(cardNode))
            return;

        Control? hostContainer = NCombatRoom.Instance?.Ui;
        if (hostContainer == null || !GodotObject.IsInstanceValid(hostContainer) || !hostContainer.IsInsideTree())
            hostContainer = NCombatRoom.Instance?.CombatVfxContainer;
        if (hostContainer == null || !GodotObject.IsInstanceValid(hostContainer) || !hostContainer.IsInsideTree() || !cardNode.IsInsideTree())
            return;

        Node? overlayContainer = cardNode.OverlayContainer;
        CanvasItem source = overlayContainer is CanvasItem overlayItem && GodotObject.IsInstanceValid(overlayItem)
            ? overlayItem
            : cardNode;
        Transform2D localXf = hostContainer.GetGlobalTransform().AffineInverse() * source.GetGlobalTransform();

        string label = FormatScaleBadge(isHeadDouble: !isTailFlash);
        Font? font = FindOverlay(cardNode)?._cachedFont ?? NAsciiTheatreStage.GetMonoFont();
        var vfx = NAsciiCardFlashVfx.Create(isTailFlash, label, font);
        vfx.Position = localXf.Origin;
        vfx.Rotation = localXf.Rotation;
        vfx.Scale = localXf.Scale;
        vfx.ZAsRelative = true;
        vfx.ZIndex = 0;
        hostContainer.AddChild(vfx);
    }

    internal static NAsciiCardOverlay? FindOverlay(NCard cardNode)
    {
        Node? container = cardNode.OverlayContainer;
        if (container == null || !GodotObject.IsInstanceValid(container))
            return null;

        return FindOverlayInSubtree(container);
    }

    private static NAsciiCardOverlay? FindOverlayInSubtree(Node root)
    {
        int count = root.GetChildCount();
        for (int i = 0; i < count; i++)
        {
            Node child = root.GetChild(i);
            if (child is NAsciiCardOverlay found && GodotObject.IsInstanceValid(found))
                return found;

            if (child.GetChildCount() > 0 && FindOverlayInSubtree(child) is { } nested)
                return nested;
        }

        return null;
    }

    internal static string FormatScaleBadge(bool isHeadDouble)
    {
        string lang = LocManager.Instance?.Language ?? string.Empty;
        if (!string.Equals(_cachedBadgeLang, lang, StringComparison.Ordinal))
        {
            _cachedBadgeLang = lang;
            _cachedHeadBadge = null;
            _cachedTailBadge = null;
        }

        ref string? slot = ref (isHeadDouble ? ref _cachedHeadBadge : ref _cachedTailBadge);
        if (slot != null)
            return slot;

        string key = isHeadDouble ? "THINGS_ASCII_ENCODED.badge.head" : "THINGS_ASCII_ENCODED.badge.tail";
        string fallback = isHeadDouble ? "[×2]" : "[÷2]";
        string text = LocString.Exists("afflictions", key)
            ? new LocString("afflictions", key).GetRawText()
            : fallback;
        slot = string.IsNullOrWhiteSpace(text) ? fallback : text;
        return slot;
    }

    internal static string FormatOrderBadge(int orderIndex, bool isOutOfOrder) =>
        FormatScaleBadge(isHeadDouble: !isOutOfOrder && orderIndex <= 1);

    internal static string FormatSyntaxErrorBadge() =>
        FormatScaleBadge(isHeadDouble: false);
}

/// <summary>
/// Sleek top-border phosphor scan-highlight gliding across the compile-order badge pill
/// (layered directly above <c>OrderBadgePill</c> via tree order at <c>ZIndex = 0</c>).
/// </summary>
internal sealed partial class NAsciiPillScanOverlay : Control
{
    private Color _primary = NAsciiCardOverlay.OkPrimary;
    private Color _secondary = NAsciiCardOverlay.OkSecondary;
    private float _scanU;
    private float _pulse;
    private bool _isError;

    public void UpdateScan(Color primary, Color secondary, float scanU, float pulse, bool isError, bool force = false)
    {
        if (!force && !IsVisibleInTree())
            return;

        _primary = primary;
        _secondary = secondary;
        _scanU = Godot.Mathf.Clamp(scanU, 0f, 1f);
        _pulse = Godot.Mathf.Clamp(pulse, 0f, 1f);
        _isError = isError;
        QueueRedraw();
    }

    public override void _Draw()
    {
        float w = Size.X;
        if (w < 24f)
            return;

        float margin = 6f;
        float span = w - margin * 2f;
        float headX = margin + span * _scanU;
        float trailHalf = _isError ? 26f : 22f;
        float x0 = MathF.Max(margin, headX - trailHalf);
        float x1 = MathF.Min(w - margin, headX + trailHalf * 0.65f);
        float y = 1.0f;

        float env = MathF.Sin(_scanU * MathF.PI);
        float intensity = (0.55f + 0.45f * env) * (0.80f + 0.20f * _pulse);

        DrawLine(new Vector2(x0, y), new Vector2(x1, y), NAsciiBeastTheatreProps.WithAlpha(_secondary, 0.34f * intensity), 5.5f, true);
        DrawLine(new Vector2(x0 + 4f, y), new Vector2(x1 - 2f, y), NAsciiBeastTheatreProps.WithAlpha(_primary, 0.78f * intensity), 2.4f, true);
        NAsciiTheatreStage.DrawSmoothGlow(this, new Vector2(headX, y), 6.2f, _secondary, 0.56f * intensity);
        DrawCircle(new Vector2(headX, y), 1.6f, NAsciiBeastTheatreProps.WithAlpha(NAsciiBeastTheatreProps.AnsiWhite, 0.96f * intensity));
    }
}

/// <summary>
/// Precision procedural <c>_Draw()</c> layer rendering sculpted stepped CP437 corner reticles
/// (<c>╔ ╗ ╚ ╝</c> on <c>[01 · OK]</c> vs restrained <c>┌ ┐ └ ┘</c> standby corners on <c>[02 · WAIT]</c>),
/// animated chasing perimeter signal trace &amp; pulsing <c>●</c>/<c>○</c> status pips, and horizontal RGB
/// glitch slice ribbons + burst chars during <c>[SYNTAX ERR]</c>, keeping card portrait, title,
/// energy orb, and description 100% unobstructed.
/// </summary>
internal sealed partial class NAsciiCardFrameDraw : Control
{
    private static readonly char[] ErrorSparkChars = ['!', '?', '#', 'E', 'R', '░'];
    private static readonly char[] WaitSpinnerChars = ['|', '/', '-', '\\'];
    private static readonly float[] OkFracs = [0.18f, 0.34f, 0.50f, 0.66f, 0.82f];
    private static readonly char[] OkChars = ['·', '═', '●', '═', '·'];
    private static readonly float[] WaitFracs = [0.20f, 0.36f, 0.50f, 0.64f, 0.80f];
    private static readonly float[] ErrFracs = [0.22f, 0.36f, 0.50f, 0.64f, 0.78f];
    private static readonly char[] ErrChars = ['!', '═', 'X', '═', '!'];
    private static readonly float[] SideFracs = [0.30f, 0.52f, 0.74f];
    private static readonly char[] SideCharsWait = ['·', '·', '·'];
    private static readonly char[] SideCharsActive = ['·', '─', '·'];

    private readonly float[] _sliceYsScratch = new float[4];
    private readonly Vector2[] _rimSparksScratch = new Vector2[10];

    private AsciiOrderVisualState _state = AsciiOrderVisualState.ReadyOk;
    private Color _primary = NAsciiCardOverlay.OkPrimary;
    private Color _secondary = NAsciiCardOverlay.OkSecondary;
    private float _pulse;
    private float _glitchX;
    private float _qt;
    private float _errRatio;
    private float _pillWidth = 118f;

    public NAsciiCardFrameDraw()
    {
        TextureFilter = TextureFilterEnum.LinearWithMipmaps;
        SetProcess(false);
    }

    public void UpdateState(
        AsciiOrderVisualState state,
        Color primary,
        Color secondary,
        float pulse,
        float glitchX,
        float qt = 0f,
        float errRatio = 0f,
        float pillWidth = 118f)
    {
        _state = state;
        _primary = primary;
        _secondary = secondary;
        _pulse = pulse;
        _glitchX = glitchX;
        _qt = qt;
        _errRatio = Godot.Mathf.Clamp(errRatio, 0f, 1f);
        _pillWidth = pillWidth;
        QueueRedraw();
    }

    public override void _Draw()
    {
        float w = Size.X > 10f ? Size.X : 300f;
        float h = Size.Y > 10f ? Size.Y : 422f;
        bool lowPerf = ThingsPerfProfile.IsLowPerfEnabled;
        Font? font = NAsciiTheatreStage.GetMonoFont();
        if (!AsciiGlyphAtlas.IsReady)
            AsciiGlyphAtlas.EnsureBakeStarted(this, font);

        const float pad = 4.5f;
        float left = -pad + _glitchX;
        float right = w + pad + _glitchX;
        float top = -pad;
        float bottom = h + pad;

        bool isOk = _state == AsciiOrderVisualState.ReadyOk;
        bool isWait = _state == AsciiOrderVisualState.WaitOutOfOrder;
        bool isErr = _state == AsciiOrderVisualState.SyntaxError;

        float glowAlpha = isErr ? 0.44f : (isOk ? 0.26f + _pulse * 0.16f : 0.20f + _pulse * 0.10f);
        Color outerGlow = new(_secondary.R, _secondary.G, _secondary.B, glowAlpha);
        Color outerStroke = _primary.Lerp(_secondary, _pulse * (isOk ? 0.30f : 0.24f));
        Color innerStroke = new(_secondary.R, _secondary.G, _secondary.B, isWait ? 0.68f : 0.86f);
        Color coreWhite = outerStroke.Lerp(NAsciiBeastTheatreProps.AnsiWhite, isWait ? 0.46f : 0.68f);
        Color railCol = new(_primary.R, _primary.G, _primary.B, isErr ? 0.54f : (isOk ? 0.38f : 0.34f));

        const float arm = 30f;
        const float gap = 4.5f;

        // Pass 1 (Untextured lines & rects grouped together so Godot batches all frame geometry before glows & glyphs):
        // 1a. Sculpted stepped corner reticles (Energy Orb & top-right badge pill cleanly preserved —
        //     top-right draws ONLY a clean vertical rail leg below the pill so nothing pokes behind it!)
        if (isWait)
        {
            DrawPillClearedTopRightLeg(right, top, arm, outerGlow, outerStroke, innerStroke, doubleLine: false);
            DrawStandbyCorner(new Vector2(left, bottom), new Vector2(1f, 0f), new Vector2(0f, -1f), arm * 0.90f, outerGlow, outerStroke, innerStroke);
            DrawStandbyCorner(new Vector2(right, bottom), new Vector2(-1f, 0f), new Vector2(0f, -1f), arm * 0.90f, outerGlow, outerStroke, innerStroke);
            DrawOrbClearedTopLeftCorner(left, top, outerGlow, outerStroke, innerStroke, doubleLine: false);
        }
        else
        {
            DrawPillClearedTopRightLeg(right, top, arm, outerGlow, outerStroke, innerStroke, doubleLine: true);
            DrawDoubleCorner(new Vector2(left, bottom), new Vector2(1f, 0f), new Vector2(0f, -1f), arm, gap, outerGlow, outerStroke, innerStroke);
            DrawDoubleCorner(new Vector2(right, bottom), new Vector2(-1f, 0f), new Vector2(0f, -1f), arm, gap, outerGlow, outerStroke, innerStroke);
            DrawOrbClearedTopLeftCorner(left, top, outerGlow, outerStroke, innerStroke, doubleLine: true);
        }

        // 1b. Soft quantized neon border halo behind OrderBadgePill (replaces per-tick StyleBox shadow mesh rebuilds).
        float bobY = isErr ? 0f : MathF.Sin(_qt * 2.2f) * 1.1f;
        Rect2 pillGlowRect = new(w + 8f - _pillWidth + _glitchX - 2f, -17f + bobY - 2f, _pillWidth + 4f, 33f);
        float haloAlpha = isWait ? (0.15f + _pulse * 0.12f) : (0.26f + _pulse * 0.20f);
        DrawRect(pillGlowRect, new Color(_secondary.R, _secondary.G, _secondary.B, haloAlpha * 0.55f), filled: false, width: 6.0f);
        DrawRect(pillGlowRect, new Color(_secondary.R, _secondary.G, _secondary.B, haloAlpha), filled: false, width: 2.8f);

        // 1c. Perimeter rails + active chasing phosphor trace
        float topSpanStart = left + 74f;
        float topSpanEnd = MathF.Max(topSpanStart + 14f, right - _pillWidth - 8f);
        DrawLine(new Vector2(topSpanStart, top), new Vector2(topSpanEnd, top), railCol, 1.15f, antialiased: false);
        DrawLine(new Vector2(right, top + arm + 14f), new Vector2(right, bottom - arm - 14f), railCol, 1.15f, antialiased: false);
        DrawLine(new Vector2(left, top + 102f), new Vector2(left, bottom - arm - 14f), railCol, 1.15f, antialiased: false);
        DrawLine(new Vector2(left + arm + 14f, bottom), new Vector2(right - arm - 14f, bottom), railCol, 1.15f, antialiased: false);

        float chaseU = ((_qt * (isOk ? 0.72f : 0.34f)) % 1.0f + 1.0f) % 1.0f;
        float botStartX = left + arm + 14f;
        float botEndX = right - arm - 14f;

        if (isOk)
        {
            float botPulseX = Godot.Mathf.Lerp(botStartX, botEndX, chaseU);
            float segX0 = MathF.Max(botStartX, botPulseX - 24f);
            float segX1 = MathF.Min(botEndX, botPulseX + 14f);
            DrawLine(new Vector2(segX0, bottom), new Vector2(segX1, bottom), NAsciiBeastTheatreProps.WithAlpha(_secondary, 0.56f), 4.0f, true);
            DrawLine(new Vector2(segX0 + 4f, bottom), new Vector2(segX1 - 2f, bottom), NAsciiBeastTheatreProps.WithAlpha(NAsciiBeastTheatreProps.AnsiWhite, 0.92f), 1.6f, true);

            float topPulseX = Godot.Mathf.Lerp(topSpanStart, topSpanEnd, chaseU);
            float tX0 = MathF.Max(topSpanStart, topPulseX - 18f);
            float tX1 = MathF.Min(topSpanEnd, topPulseX + 10f);
            DrawLine(new Vector2(tX0, top), new Vector2(tX1, top), NAsciiBeastTheatreProps.WithAlpha(_primary, 0.78f), 2.2f, true);
        }

        // 1d. [SYNTAX ERR] Horizontal RGB Glitch Slice Ribbons along outer margins
        float errBoost = isErr ? MathF.Max(0.65f, _errRatio) : 0f;
        int errStep = isErr ? (int)MathF.Floor(MathF.Max(0f, _qt) * 14f) : 0;
        if (isErr)
        {
            _sliceYsScratch[0] = top + 106f;
            _sliceYsScratch[1] = top + 194f;
            _sliceYsScratch[2] = top + 286f;
            _sliceYsScratch[3] = bottom - 56f;
            for (int s = 0; s < _sliceYsScratch.Length; s++)
            {
                bool onLeft = (s & 1) == 0;
                float sliceY = _sliceYsScratch[s] + MathF.Sin(errStep * 4.9f + s * 2.1f) * 3.0f;
                float sliceW = 24f + ((s + errStep) % 3) * 9f;
                float baseX = onLeft ? (left - sliceW + 8f) : (right - 8f);
                float shift = 3.8f * errBoost;
                DrawRect(new Rect2(baseX - shift, sliceY - 1.5f, sliceW, 2.5f), NAsciiBeastTheatreProps.WithAlpha(NAsciiBeastTheatreProps.AnsiCyan, 0.72f * errBoost));
                DrawRect(new Rect2(baseX + shift, sliceY + 1.5f, sliceW, 2.5f), NAsciiBeastTheatreProps.WithAlpha(_primary, 0.80f * errBoost));
                DrawRect(new Rect2(baseX, sliceY - 0.5f, sliceW * 0.85f, 1.4f), NAsciiBeastTheatreProps.WithAlpha(NAsciiBeastTheatreProps.AnsiWhite, 0.88f * errBoost));
            }
        }

        // Pass 2 & 3 (Unified batched soft glows + unified batched glyph atlas quads -> 2 draw calls total per card!)
        Rid canvasRid = GetCanvasItem();
        Rid atlasRid = AsciiGlyphAtlas.AtlasRid;
        Rid glowTexRid = NAsciiTheatreStage.GetSoftGlowTextureRid();
        GlyphAtlasBatch glyphBatch = NAsciiTheatreStage.SharedGlyphBatch;
        NRealismTheatreStage.PuffQuadBatch glowBatch = NAsciiTheatreStage.SharedGlowBatch;
        glyphBatch.Clear();
        glowBatch.Clear();

        try
        {
            // 2. Crisp glowing CP437 corner reticles cleanly aligned outside card art, title banner & pill
            float cornerAlpha = isErr ? 0.96f : (isOk ? (0.88f + 0.12f * _pulse) : (0.76f + 0.14f * _pulse));
            char tlChar = isWait ? '┌' : '╔';
            char trChar = isWait ? '┐' : '╗';
            char blChar = isWait ? '└' : '╚';
            char brChar = isWait ? '┘' : '╝';

            if (isOk)
            {
                NAsciiTheatreStage.AddSmoothGlow(glowBatch, canvasRid, glowTexRid, new Vector2(left + 58f, top - 1f), 14f, _secondary, 0.32f * (0.7f + 0.3f * _pulse));
                NAsciiTheatreStage.AddSmoothGlow(glowBatch, canvasRid, glowTexRid, new Vector2(left - 1f, bottom + 1f), 14f, _primary, 0.30f * (0.7f + 0.3f * _pulse));
                NAsciiTheatreStage.AddSmoothGlow(glowBatch, canvasRid, glowTexRid, new Vector2(right + 1f, bottom + 1f), 14f, _secondary, 0.30f * (0.7f + 0.3f * _pulse));
            }

            NAsciiBeastTheatreProps.AddRotatedGlyph(glyphBatch, glowBatch, canvasRid, atlasRid, glowTexRid, this, font, tlChar, new Vector2(left + 58f, top - 1f), 0f, 16, _secondary, coreWhite, cornerAlpha, 1.0f, 0.08f, simplifyBloom: false, lowPerf: lowPerf);
            // Shifted below top-left title banner wing (y >= top + 84f) so ribbon stays 100% crisp!
            NAsciiBeastTheatreProps.AddRotatedGlyph(glyphBatch, glowBatch, canvasRid, atlasRid, glowTexRid, this, font, isWait ? '│' : '║', new Vector2(left - 1f, top + 88f), 0f, 14, _secondary, coreWhite, cornerAlpha * 0.84f, 1.0f, 0.06f, simplifyBloom: false, lowPerf: lowPerf);
            NAsciiBeastTheatreProps.AddRotatedGlyph(glyphBatch, glowBatch, canvasRid, atlasRid, glowTexRid, this, font, trChar, new Vector2(right + 1f, top + 19f), 0f, 15, _secondary, coreWhite, cornerAlpha * 0.92f, 1.0f, 0.08f, simplifyBloom: false, lowPerf: lowPerf);
            NAsciiBeastTheatreProps.AddRotatedGlyph(glyphBatch, glowBatch, canvasRid, atlasRid, glowTexRid, this, font, blChar, new Vector2(left - 1f, bottom + 1f), 0f, 16, _secondary, coreWhite, cornerAlpha, 1.0f, 0.08f, simplifyBloom: false, lowPerf: lowPerf);
            NAsciiBeastTheatreProps.AddRotatedGlyph(glyphBatch, glowBatch, canvasRid, atlasRid, glowTexRid, this, font, brChar, new Vector2(right + 1f, bottom + 1f), 0f, 16, _secondary, coreWhite, cornerAlpha, 1.0f, 0.08f, simplifyBloom: false, lowPerf: lowPerf);

            // 3. Bottom rail status pips
            if (isOk)
            {
                // Active status pips along bottom rail: · ═ ● ═ ·
                for (int i = 0; i < OkFracs.Length; i++)
                {
                    float bx = Godot.Mathf.Lerp(botStartX, botEndX, OkFracs[i]);
                    float distToChase = MathF.Abs(OkFracs[i] - chaseU);
                    bool lit = distToChase < 0.14f || (i == 2 && _pulse > 0.52f);
                    char ch = OkChars[i];
                    Color pipCol = ch == '●' ? _primary : _secondary;
                    NAsciiBeastTheatreProps.AddRotatedGlyph(
                        glyphBatch, glowBatch, canvasRid, atlasRid, glowTexRid,
                        this, font, ch, new Vector2(bx, bottom), 0f, ch == '●' ? 13 : (lit ? 13 : 11),
                        pipCol, lit ? NAsciiBeastTheatreProps.AnsiWhite : outerStroke,
                        lit ? 0.98f : 0.72f, 1.0f, ch == '●' ? 0.14f : 0.06f, simplifyBloom: false, lowPerf: lowPerf);
                }
            }
            else if (isWait)
            {
                // Restrained standby bottom rail: · ○ [spinner] ○ ·
                int spinIdx = Math.Abs((int)MathF.Floor(MathF.Max(0f, _qt) * 6.0f)) % WaitSpinnerChars.Length;
                for (int i = 0; i < WaitFracs.Length; i++)
                {
                    float bx = Godot.Mathf.Lerp(botStartX, botEndX, WaitFracs[i]);
                    char ch = i switch
                    {
                        1 or 3 => '○',
                        2 => WaitSpinnerChars[spinIdx],
                        _ => '·',
                    };
                    Color wCol = i == 2 ? _primary : _secondary;
                    NAsciiBeastTheatreProps.AddRotatedGlyph(
                        glyphBatch, glowBatch, canvasRid, atlasRid, glowTexRid,
                        this, font, ch, new Vector2(bx, bottom), 0f, i == 2 ? 13 : 11,
                        wCol, i == 2 ? coreWhite : outerStroke,
                        i == 2 ? 0.88f : 0.62f, 1.0f, 0.04f, simplifyBloom: false, lowPerf: lowPerf);
                }
            }
            else
            {
                // Error rail ticks
                for (int i = 0; i < ErrFracs.Length; i++)
                {
                    float bx = Godot.Mathf.Lerp(botStartX, botEndX, ErrFracs[i]);
                    NAsciiBeastTheatreProps.AddRotatedGlyph(
                        glyphBatch, glowBatch, canvasRid, atlasRid, glowTexRid,
                        this, font, ErrChars[i], new Vector2(bx, bottom), 0f, 13,
                        _primary, coreWhite, 0.94f, 1.0f, 0.08f, simplifyBloom: false, lowPerf: lowPerf);
                }
            }

            // Right & Left vertical rail ticks (· ─ ·)
            int sideTick = ((int)MathF.Floor(MathF.Max(0f, _qt) * 6.0f)) % 3;
            char[] sideChars = isWait ? SideCharsWait : SideCharsActive;
            for (int i = 0; i < SideFracs.Length; i++)
            {
                float ry = Godot.Mathf.Lerp(top + 86f, bottom - arm - 18f, SideFracs[i]);
                bool lit = isOk && i == sideTick;
                float baseSideAlpha = isWait ? 0.44f : (lit ? 0.92f : 0.62f);
                NAsciiBeastTheatreProps.AddRotatedGlyph(
                    glyphBatch, glowBatch, canvasRid, atlasRid, glowTexRid,
                    this, font, sideChars[i], new Vector2(right, ry), MathF.PI * 0.5f, lit ? 13 : 11,
                    _secondary, lit ? NAsciiBeastTheatreProps.AnsiWhite : outerStroke,
                    baseSideAlpha, 1.0f, lit ? 0.08f : 0.04f, simplifyBloom: false, lowPerf: lowPerf);
                NAsciiBeastTheatreProps.AddRotatedGlyph(
                    glyphBatch, glowBatch, canvasRid, atlasRid, glowTexRid,
                    this, font, sideChars[i], new Vector2(left, ry + 12f), MathF.PI * 0.5f, lit ? 13 : 11,
                    _secondary, lit ? NAsciiBeastTheatreProps.AnsiWhite : outerStroke,
                    baseSideAlpha * 0.92f, 1.0f, lit ? 0.08f : 0.04f, simplifyBloom: false, lowPerf: lowPerf);
            }

            // 4. [SYNTAX ERR] Burst Error Chars along outer margins
            if (isErr)
            {
                _rimSparksScratch[0] = new(left - 16f, top + 116f);
                _rimSparksScratch[1] = new(left - 20f, top + 244f);
                _rimSparksScratch[2] = new(left - 14f, bottom - 42f);
                _rimSparksScratch[3] = new(right + 16f, top + 84f);
                _rimSparksScratch[4] = new(right + 20f, top + 206f);
                _rimSparksScratch[5] = new(right + 16f, bottom - 68f);
                _rimSparksScratch[6] = new(left + 74f, bottom + 14f);
                _rimSparksScratch[7] = new(right - 78f, bottom + 14f);
                _rimSparksScratch[8] = new(left + 118f, top - 14f);
                _rimSparksScratch[9] = new(right + 16f, top - 16f);
                for (int i = 0; i < _rimSparksScratch.Length; i++)
                {
                    float jitter = MathF.Sin(errStep * 5.7f + i * 2.9f) * 3.5f;
                    Vector2 sp = _rimSparksScratch[i] + new Vector2(jitter, MathF.Cos(errStep * 3.1f + i) * 2.0f);
                    char ch = ErrorSparkChars[(i + errStep) % ErrorSparkChars.Length];
                    Color sc = (i % 2 == 0) ? _primary : _secondary;
                    NAsciiBeastTheatreProps.AddRotatedGlyph(
                        glyphBatch, glowBatch, canvasRid, atlasRid, glowTexRid,
                        this, font, ch, sp, 0f, i % 3 == 0 ? 15 : 13,
                        sc, sc.Lerp(NAsciiBeastTheatreProps.AnsiWhite, 0.45f), 0.94f * errBoost, 1.0f, 0.10f,
                        simplifyBloom: false, lowPerf: lowPerf);
                }
            }

            if (glowBatch.HasPending)
                glowBatch.Flush(canvasRid, glowTexRid);
            if (glyphBatch.HasPending)
                glyphBatch.Flush(canvasRid, atlasRid);
        }
        finally
        {
            glowBatch.Clear();
            glyphBatch.Clear();
        }
    }

    private void DrawDoubleCorner(
        Vector2 corner,
        Vector2 dirH,
        Vector2 dirV,
        float armLen,
        float innerGap,
        Color glow,
        Color outerCol,
        Color innerCol)
    {
        Vector2 startH = corner + dirH * 7.5f;
        Vector2 startV = corner + dirV * 7.5f;
        Vector2 endH = corner + dirH * armLen;
        Vector2 endV = corner + dirV * armLen;

        DrawLine(startH, endH, glow, 5.0f, antialiased: true);
        DrawLine(startV, endV, glow, 5.0f, antialiased: true);

        DrawLine(startH, endH, outerCol, 2.0f, antialiased: false);
        DrawLine(startV, endV, outerCol, 2.0f, antialiased: false);

        Vector2 innerCorner = corner + dirH * innerGap + dirV * innerGap;
        Vector2 innerStartH = innerCorner + dirH * 5.0f;
        Vector2 innerStartV = innerCorner + dirV * 5.0f;
        float innerLen = MathF.Max(10f, armLen - innerGap - 4f);
        DrawLine(innerStartH, innerCorner + dirH * innerLen, innerCol, 1.25f, antialiased: false);
        DrawLine(innerStartV, innerCorner + dirV * innerLen, innerCol, 1.25f, antialiased: false);
    }

    private void DrawStandbyCorner(
        Vector2 corner,
        Vector2 dirH,
        Vector2 dirV,
        float armLen,
        Color glow,
        Color outerCol,
        Color innerCol)
    {
        Vector2 startH = corner + dirH * 7.5f;
        Vector2 startV = corner + dirV * 7.5f;
        Vector2 endH = corner + dirH * armLen;
        Vector2 endV = corner + dirV * armLen;
        DrawLine(startH, endH, glow, 3.6f, antialiased: true);
        DrawLine(startV, endV, glow, 3.6f, antialiased: true);
        DrawLine(startH, corner + dirH * (armLen * 0.56f), outerCol, 1.75f, antialiased: false);
        DrawLine(startV, corner + dirV * (armLen * 0.56f), outerCol, 1.75f, antialiased: false);
        DrawLine(corner + dirH * (armLen * 0.72f), endH, innerCol, 1.4f, antialiased: false);
        DrawLine(corner + dirV * (armLen * 0.72f), endV, innerCol, 1.4f, antialiased: false);
    }

    private void DrawPillClearedTopRightLeg(
        float right,
        float top,
        float armLen,
        Color glow,
        Color outerCol,
        Color innerCol,
        bool doubleLine)
    {
        Vector2 vStart = new(right, top + 27f);
        Vector2 vEnd = new(right, top + armLen + 20f);
        DrawLine(vStart, vEnd, glow, doubleLine ? 5.0f : 3.6f, antialiased: true);
        DrawLine(vStart, vEnd, outerCol, doubleLine ? 2.0f : 1.75f, antialiased: false);
        if (doubleLine)
            DrawLine(vStart + new Vector2(-4.5f, 2f), vEnd + new Vector2(-4.5f, -3f), innerCol, 1.25f, antialiased: false);
    }

    private void DrawOrbClearedTopLeftCorner(
        float left,
        float top,
        Color glow,
        Color outerCol,
        Color innerCol,
        bool doubleLine)
    {
        // Clean clearance past the top-left CP437 corner glyph at left + 58f
        Vector2 hStart = new(left + 68f, top);
        Vector2 hEnd = new(left + 98f, top);
        DrawLine(hStart, hEnd, glow, doubleLine ? 5.0f : 3.6f, antialiased: true);
        DrawLine(hStart, hEnd, outerCol, doubleLine ? 2.0f : 1.75f, antialiased: false);
        if (doubleLine)
            DrawLine(hStart + new Vector2(2f, 4.5f), hEnd + new Vector2(-4f, 4.5f), innerCol, 1.25f, antialiased: false);

        Vector2 vStart = new(left, top + 96f);
        Vector2 vEnd = new(left, top + 120f);
        DrawLine(vStart, vEnd, glow, doubleLine ? 5.0f : 3.6f, antialiased: true);
        DrawLine(vStart, vEnd, outerCol, doubleLine ? 2.0f : 1.75f, antialiased: false);
        if (doubleLine)
            DrawLine(vStart + new Vector2(4.5f, 2f), vEnd + new Vector2(4.5f, -4f), innerCol, 1.25f, antialiased: false);
    }
}

/// <summary>
/// Detached short terminal flash VFX spawned into <c>NCombatRoom.Ui</c> (<c>CombatUi</c>) when an Encoded card is played:
///   - In order (<c>[01 · OK]</c>): brisk emerald-cyan bracket expansion pulse + glowing monospace character sparks
///     (<c>[OK]</c>, <c>0</c>, <c>1</c>, <c>*</c>, <c>+</c>, <c>╬</c>) fading cleanly in 0.44s.
///   - Out of order (<c>[SYNTAX ERR]</c>): crimson glitch bracket pulse + horizontal RGB glitch slice ribbons +
///     <c>[SYNTAX ERR]</c> banner scattering glowing crimson monospace character sparks (<c>!</c>, <c>?</c>, <c>#</c>, <c>ERR</c>, <c>▓</c>) over 0.64s.
/// </summary>
public sealed partial class NAsciiCardFlashVfx : Control
{
    private const float CardWidth = 300f;
    private const float CardHeight = 422f;

    private static readonly string[] OkSparkTokens = ["[OK]", "0", "1", "*", "+", "╬", "0", "1"];
    private static readonly string[] ErrSparkTokens = ["ERR", "!", "?", "#", "▓", "░", "!", "?"];

    private bool _syntaxError;
    private float _duration = 0.58f;
    private float _elapsed;
    private float _progress;
    private float? _deterministicProgress;
    private float _pillWidth = 120f;
    private Control? _frameWrap;
    private NAsciiCardFrameDraw? _frameDraw;
    private PanelContainer? _pill;

    public NAsciiCardFlashVfx()
    {
        TextureFilter = TextureFilterEnum.LinearWithMipmaps;
    }

    public void SetDeterministicProgress(float? progress01)
    {
        _deterministicProgress = progress01.HasValue ? Godot.Mathf.Clamp(progress01.Value, 0f, 1f) : null;
        if (_deterministicProgress.HasValue)
        {
            Evaluate(_deterministicProgress.Value);
        }
    }

    public static NAsciiCardFlashVfx Create(bool syntaxError, string badgeText, Font? font)
    {
        Font? monoFont = (font != null && GodotObject.IsInstanceValid(font))
            ? font
            : NAsciiTheatreStage.GetMonoFont();

        var vfx = new NAsciiCardFlashVfx
        {
            _syntaxError = syntaxError,
            _duration = syntaxError ? 0.64f : 0.44f,
            MouseFilter = MouseFilterEnum.Ignore,
            ProcessMode = ProcessModeEnum.Inherit,
            ZAsRelative = true,
            ZIndex = 0,
        };

        var wrap = new Control
        {
            Position = new Vector2(-CardWidth * 0.5f, -CardHeight * 0.5f),
            Size = new Vector2(CardWidth, CardHeight),
            PivotOffset = new Vector2(CardWidth * 0.5f, CardHeight * 0.5f),
            MouseFilter = MouseFilterEnum.Ignore,
        };
        vfx.AddChild(wrap);
        vfx._frameWrap = wrap;

        var frame = new NAsciiCardFrameDraw
        {
            Position = Vector2.Zero,
            Size = new Vector2(CardWidth, CardHeight),
            MouseFilter = MouseFilterEnum.Ignore,
        };
        wrap.AddChild(frame);
        vfx._frameDraw = frame;

        Color primary = syntaxError ? NAsciiCardOverlay.ErrPrimary : NAsciiCardOverlay.OkPrimary;
        Color secondary = syntaxError ? NAsciiCardOverlay.ErrSecondary : NAsciiCardOverlay.OkSecondary;
        Color textCol = syntaxError ? NAsciiCardOverlay.ErrText : NAsciiCardOverlay.OkText;

        var style = new StyleBoxFlat
        {
            BgColor = NAsciiCardOverlay.PillBg,
            BorderColor = primary,
            BorderWidthLeft = 2,
            BorderWidthTop = 2,
            BorderWidthRight = 2,
            BorderWidthBottom = 2,
            CornerRadiusTopLeft = 4,
            CornerRadiusTopRight = 4,
            CornerRadiusBottomLeft = 4,
            CornerRadiusBottomRight = 4,
            ShadowColor = new Color(secondary.R, secondary.G, secondary.B, 0.48f),
            ShadowSize = 8,
            ContentMarginLeft = 9f,
            ContentMarginRight = 9f,
            ContentMarginTop = 3f,
            ContentMarginBottom = 3f,
        };

        float pillW = NAsciiCardOverlay.MeasureBadgePillWidth(
            monoFont,
            badgeText,
            syntaxError ? AsciiOrderVisualState.SyntaxError : AsciiOrderVisualState.ReadyOk);
        vfx._pillWidth = pillW;
        var pill = new PanelContainer
        {
            Position = new Vector2(CardWidth + 8f - pillW, -17f),
            CustomMinimumSize = new Vector2(pillW, 29f),
            Size = new Vector2(pillW, 29f),
            MouseFilter = MouseFilterEnum.Ignore,
        };
        pill.AddThemeStyleboxOverride(NAsciiCardOverlay.ThemePanel, style);

        var label = new Label
        {
            HorizontalAlignment = HorizontalAlignment.Center,
            VerticalAlignment = VerticalAlignment.Center,
            MouseFilter = MouseFilterEnum.Ignore,
            Text = NAsciiCardOverlay.FormatBadgeWithCursor(badgeText, cursorOn: true),
        };
        label.AddThemeFontSizeOverride(NAsciiCardOverlay.ThemeFontSize, 15);
        label.AddThemeColorOverride(NAsciiCardOverlay.ThemeFontColor, textCol);
        label.AddThemeColorOverride(NAsciiCardOverlay.ThemeFontOutlineColor, new Color(0.01f, 0.02f, 0.05f, 0.96f));
        label.AddThemeConstantOverride(NAsciiCardOverlay.ThemeOutlineSize, 2);
        if (monoFont != null && GodotObject.IsInstanceValid(monoFont))
        {
            label.AddThemeFontOverride(NAsciiCardOverlay.ThemeFont, monoFont);
        }
        pill.AddChild(label);
        wrap.AddChild(pill);
        vfx._pill = pill;

        vfx.Evaluate(0f);
        return vfx;
    }

    public override void _Process(double delta)
    {
        if (_deterministicProgress.HasValue)
            return;

        _elapsed += (float)delta;
        float progress = _elapsed / _duration;
        if (progress >= 1.0f)
        {
            QueueFree();
            return;
        }

        Evaluate(progress);
    }

    private void Evaluate(float progress)
    {
        float t = Godot.Mathf.Clamp(progress, 0f, 1f);
        _progress = t;
        float ease = 1.0f - MathF.Pow(1.0f - t, 2.2f);
        float alpha = 1.0f - Godot.Mathf.SmoothStep(0.32f, 1.0f, t);

        Color primary = _syntaxError ? NAsciiCardOverlay.ErrPrimary : NAsciiCardOverlay.OkPrimary;
        Color secondary = _syntaxError ? NAsciiCardOverlay.ErrSecondary : NAsciiCardOverlay.OkSecondary;
        float glitchX = _syntaxError
            ? MathF.Sin(MathF.Floor(t * 14.0f) * 23.17f) * 7.5f * (1.0f - t)
            : 0f;

        if (_frameDraw != null && GodotObject.IsInstanceValid(_frameDraw))
        {
            _frameDraw.UpdateState(
                _syntaxError ? AsciiOrderVisualState.SyntaxError : AsciiOrderVisualState.ReadyOk,
                primary,
                secondary,
                1.0f - t,
                glitchX,
                t,
                1.0f - t,
                _pillWidth);
        }

        if (_frameWrap != null && GodotObject.IsInstanceValid(_frameWrap))
        {
            float sc = Godot.Mathf.Lerp(1.0f, _syntaxError ? 1.09f : 1.06f, ease);
            _frameWrap.Scale = new Vector2(sc, sc);
            _frameWrap.Modulate = new Color(1f, 1f, 1f, alpha);
        }

        if (_pill != null && GodotObject.IsInstanceValid(_pill))
        {
            _pill.Position = new Vector2(
                CardWidth + 8f - _pill.Size.X + glitchX,
                -17f - ease * (_syntaxError ? 24f : 18f));
        }

        QueueRedraw();
    }

    public override void _Draw()
    {
        float t = _progress;
        float alpha = 1.0f - Godot.Mathf.SmoothStep(0.26f, 1.0f, t);
        if (alpha <= 0.008f)
            return;

        bool lowPerf = ThingsPerfProfile.IsLowPerfEnabled;
        Font? font = NAsciiTheatreStage.GetMonoFont();
        if (!AsciiGlyphAtlas.IsReady)
            AsciiGlyphAtlas.EnsureBakeStarted(this, font);
        float ease = 1.0f - MathF.Pow(1.0f - t, 2.2f);
        Color primary = _syntaxError ? NAsciiCardOverlay.ErrPrimary : NAsciiCardOverlay.OkPrimary;
        Color secondary = _syntaxError ? NAsciiCardOverlay.ErrSecondary : NAsciiCardOverlay.OkSecondary;
        string[] tokens = _syntaxError ? ErrSparkTokens : OkSparkTokens;

        if (_syntaxError)
        {
            float step = MathF.Floor(t * 16f);
            for (int r = 0; r < 5; r++)
            {
                float ry = -CardHeight * 0.40f + r * (CardHeight * 0.20f) + MathF.Sin(step * 3.1f + r) * 6f;
                float rw = 46f + (r % 3) * 18f;
                float rx = (r % 2 == 0 ? -CardWidth * 0.52f - rw * 0.4f : CardWidth * 0.52f - rw * 0.6f);
                float split = 5.5f * (1.0f - t);
                DrawRect(new Rect2(rx - split, ry - 1.5f, rw, 2.5f), NAsciiBeastTheatreProps.WithAlpha(NAsciiBeastTheatreProps.AnsiCyan, 0.72f * alpha));
                DrawRect(new Rect2(rx + split, ry + 1.5f, rw, 2.5f), NAsciiBeastTheatreProps.WithAlpha(primary, 0.82f * alpha));
            }
        }

        // 16 glowing monospace character sparks bursting cleanly from the card's outer perimeter (single batched pass)!
        Rid canvasRid = GetCanvasItem();
        Rid atlasRid = AsciiGlyphAtlas.AtlasRid;
        Rid glowTexRid = NAsciiTheatreStage.GetSoftGlowTextureRid();
        GlyphAtlasBatch glyphBatch = NAsciiTheatreStage.SharedGlyphBatch;
        NRealismTheatreStage.PuffQuadBatch glowBatch = NAsciiTheatreStage.SharedGlowBatch;
        glyphBatch.Clear();
        glowBatch.Clear();

        try
        {
            const int sparkCount = 16;
            for (int i = 0; i < sparkCount; i++)
            {
                float ang = i * (MathF.Tau / sparkCount) + (_syntaxError ? 0.18f : -0.14f);
                Vector2 dir = new(MathF.Cos(ang), MathF.Sin(ang));
                Vector2 start = new(dir.X * (CardWidth * 0.48f), dir.Y * (CardHeight * 0.48f));
                float travel = (46f + (i % 4) * 26f) * ease;
                float liftOrDrop = _syntaxError ? (t * t * 34f) : (-ease * 28f);
                Vector2 pos = start + dir * travel + new Vector2(0f, liftOrDrop);
                Color sc = (i % 2 == 0) ? primary : secondary;
                Color core = sc.Lerp(NAsciiBeastTheatreProps.AnsiWhite, 0.50f);
                string tok = tokens[i % tokens.Length];
                int fs = tok.Length > 1 ? 14 : (16 + (i % 3) * 2);

                if (_syntaxError)
                {
                    Vector2 rgb = new(3.2f * (1.0f - t), 0f);
                    NAsciiBeastTheatreProps.AddGlowingGlyph(
                        glyphBatch, glowBatch, canvasRid, atlasRid, glowTexRid,
                        this, font, tok, pos - rgb, fs,
                        NAsciiBeastTheatreProps.AnsiCyan, NAsciiBeastTheatreProps.AnsiCyan,
                        0.42f * alpha, 1.0f, 0.0f, lowPerf);
                }

                NAsciiBeastTheatreProps.AddGlowingGlyph(
                    glyphBatch, glowBatch, canvasRid, atlasRid, glowTexRid,
                    this, font, tok, pos, fs, sc, core, 0.96f * alpha, 1.0f, 0.0f, lowPerf);
            }

            if (glowBatch.HasPending)
                glowBatch.Flush(canvasRid, glowTexRid);
            if (glyphBatch.HasPending)
                glyphBatch.Flush(canvasRid, atlasRid);
        }
        finally
        {
            glowBatch.Clear();
            glyphBatch.Clear();
        }
    }
}
