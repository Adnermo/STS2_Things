using Godot;
using MegaCrit.Sts2.Core.Localization;
using MegaCrit.Sts2.Core.Nodes;
using MegaCrit.Sts2.Core.Nodes.CommonUi;
using MegaCrit.Sts2.Core.Nodes.Screens.Capstones;

namespace STS2_Things.Map;

/// <summary>
/// Non-intrusive multiplayer Crossroads HUD hosted as a plain relative-layer <see cref="Control"/>
/// (<c>ZIndex = 0</c>) inside <c>NRun.Instance.GlobalUi.AboveTopBarVfxContainer</c>.
/// Renders:
/// 1. Compact top-right shop 2PC vote card (auto-hidden whenever modals or capstone screens are active).
/// 2. Auto-dismissing non-blocking toast banner for multiplayer unlock feedback, lock reminders, and rejections.
/// </summary>
[GlobalClass]
public partial class NCrossroadProposalHud : Control
{
    private const string HudNodeName = "ThingsCrossroadProposalHud";
    private const float CardWidth = 444f;
    private const float TopMargin = 98f;
    private const float SideMargin = 26f;
    private const float ButtonHeight = 46f;
    private const int MaxVoterPips = 16;

    private const float ToastFadeInSeconds = 0.16f;
    private const float ToastHoldSeconds = 2.80f;
    private const float ToastFadeOutSeconds = 0.44f;
    private const float ToastTotalSeconds = ToastFadeInSeconds + ToastHoldSeconds + ToastFadeOutSeconds;
    private const float SessionPollIntervalSeconds = 0.08f;

    private static readonly Color SlateBg = new(0.086f, 0.106f, 0.145f, 0.95f);
    private static readonly Color ToastBg = new(0.082f, 0.098f, 0.132f, 0.94f);
    private static readonly Color GoldBorder = new(0.847f, 0.694f, 0.369f, 0.95f);
    private static readonly Color GoldBright = new(0.976f, 0.835f, 0.467f, 1f);
    private static readonly Color CreamText = new(0.969f, 0.945f, 0.882f, 1f);
    private static readonly Color MutedSilver = new(0.745f, 0.784f, 0.843f, 0.95f);
    private static readonly Color UrgentAmber = new(0.945f, 0.592f, 0.314f, 1f);
    private static readonly Color SuccessGreen = new(0.451f, 0.808f, 0.569f, 1f);
    private static readonly Color ErrorCoral = new(0.886f, 0.455f, 0.467f, 1f);
    private static readonly Color TrackBg = new(0.165f, 0.196f, 0.255f, 0.95f);
    private static readonly Color ShadowColor = new(0f, 0f, 0f, 0.55f);

    private static NCrossroadProposalHud? _activeHud;
    private static CrossroadProposalViewState? _pendingProposalState;
    private static (string Message, CrossroadToastTone Tone)? _pendingToast;

    private PanelContainer _proposalCard = null!;
    private StyleBoxFlat _proposalCardStyle = null!;
    private Label _titleLabel = null!;
    private Label _timerLabel = null!;
    private StyleBoxFlat _timerPillStyle = null!;
    private RichTextLabel _summaryLabel = null!;
    private Label _exemptLabel = null!;
    private Label _progressLabel = null!;
    private HBoxContainer _pipRow = null!;
    private ColorRect _progressFill = null!;
    private Control _progressTrack = null!;
    private Label _hintLabel = null!;
    private HBoxContainer _buttonRow = null!;
    private Button _agreeButton = null!;
    private Button _declineButton = null!;
    private Button _cancelButton = null!;

    private PanelContainer _toastPanel = null!;
    private StyleBoxFlat _toastStyle = null!;
    private ColorRect _toastAccent = null!;
    private Label _toastLabel = null!;

    private CrossroadProposalViewState? _currentView;
    private StyleBoxFlat? _pipFilledStyle;
    private StyleBoxFlat? _pipEmptyStyle;
    private int _lastPipRequired = -1;
    private int _lastPipAgreed = -1;
    private bool _previewMode;
    private float _pulseTimer;
    private bool _pulseNeedsReset;
    private float _toastElapsed = ToastTotalSeconds + 1f;
    private bool _toastActive;
    private bool _uiBuilt;
    private bool _watchActiveSession;
    private float _sessionPollAccum;
    private bool _layoutDirty = true;
    private Vector2 _lastLayoutViewportSize = new(-1f, -1f);
    private bool _lastLayoutCardVisible;
    private bool _lastLayoutToastVisible;

    private bool _hasDiscreteViewSnapshot;
    private ulong _lastProposerNetId;
    private string _lastProposerName = string.Empty;
    private string _lastRoomName = string.Empty;
    private int _lastPrice;
    private int _lastExemptCount;
    private int _lastAgreedCount;
    private int _lastRequiredCount;
    private int _lastSecs = -1;
    private bool _lastUrgent;
    private bool _lastCommitting;
    private bool _lastHasAgreed;
    private bool _lastIsRequiredPayer;
    private bool _lastShopBusy;
    private bool _lastCanAfford;
    private bool _lastIsProposer;
    private bool _lastCancelPending;
    private string _lastLocale = string.Empty;
    private float _lastProgressAnchor = -1f;
    private bool _lastProgressCommitting;
    private bool _lastProgressUrgent;

    /// <summary>
    /// Creates a standalone preview instance for offscreen UI verification renders
    /// without requiring <see cref="NRun.Instance"/> or a live multiplayer session.
    /// </summary>
    public static NCrossroadProposalHud CreatePreview(
        CrossroadProposalViewState? state,
        string? toastMessage = null,
        CrossroadToastTone toastTone = CrossroadToastTone.Info)
    {
        var hud = new NCrossroadProposalHud
        {
            Name = HudNodeName + "Preview",
            _previewMode = true,
        };
        hud.EnsureUiBuilt();
        hud.RenderPreviewState(state, toastMessage, toastTone);
        return hud;
    }

    public static NCrossroadProposalHud? EnsureMounted()
    {
        if (_activeHud != null && GodotObject.IsInstanceValid(_activeHud) && !_activeHud.IsQueuedForDeletion())
            return _activeHud;

        NRun? runNode = NRun.Instance;
        if (runNode == null || !GodotObject.IsInstanceValid(runNode))
            return null;

        NGlobalUi? globalUi = runNode.GlobalUi;
        if (globalUi == null || !GodotObject.IsInstanceValid(globalUi))
            return null;

        Control? host = globalUi.AboveTopBarVfxContainer;
        if (host == null || !GodotObject.IsInstanceValid(host))
            host = globalUi;

        foreach (Node existing in host.GetChildren())
        {
            if (existing is NCrossroadProposalHud existingHud &&
                GodotObject.IsInstanceValid(existingHud) &&
                !existingHud.IsQueuedForDeletion())
            {
                _activeHud = existingHud;
                return _activeHud;
            }
        }

        var hud = new NCrossroadProposalHud
        {
            Name = HudNodeName,
        };
        host.AddChild(hud);
        _activeHud = hud;
        return hud;
    }

    public static void ResetAndDetach()
    {
        _pendingProposalState = null;
        _pendingToast = null;
        if (_activeHud != null && GodotObject.IsInstanceValid(_activeHud))
        {
            NCrossroadProposalHud hud = _activeHud;
            _activeHud = null;
            hud.GetParent()?.RemoveChild(hud);
            hud.QueueFree();
        }
        else
        {
            _activeHud = null;
        }
    }

    public static void UpdateProposalState(CrossroadProposalViewState? view)
    {
        _pendingProposalState = view;
        NCrossroadProposalHud? hud = EnsureMounted();
        if (hud == null)
            return;

        Callable.From(() =>
        {
            if (GodotObject.IsInstanceValid(hud) && !hud.IsQueuedForDeletion())
            {
                hud.ApplyProposalView(view);
                if (view != null)
                    hud._watchActiveSession = true;
                hud._sessionPollAccum = SessionPollIntervalSeconds;
                hud.SyncProcessState();
            }
        }).CallDeferred();
    }

    public static void NotifyActiveSessionWatch()
    {
        NCrossroadProposalHud? hud = EnsureMounted();
        if (hud == null)
            return;

        Callable.From(() =>
        {
            if (GodotObject.IsInstanceValid(hud) && !hud.IsQueuedForDeletion())
            {
                hud._watchActiveSession = true;
                hud._sessionPollAccum = SessionPollIntervalSeconds;
                hud.SetProcess(true);
            }
        }).CallDeferred();
    }

    public static void PulseActiveCard()
    {
        NCrossroadProposalHud? hud = _activeHud;
        if (hud == null || !GodotObject.IsInstanceValid(hud) || hud.IsQueuedForDeletion())
            return;

        Callable.From(() =>
        {
            if (GodotObject.IsInstanceValid(hud) && !hud.IsQueuedForDeletion())
            {
                hud._pulseTimer = 0.45f;
                hud._pulseNeedsReset = true;
                hud.SetProcess(true);
            }
        }).CallDeferred();
    }

    public static void ShowToast(string message, CrossroadToastTone tone = CrossroadToastTone.Info)
    {
        if (string.IsNullOrWhiteSpace(message))
            return;

        NCrossroadProposalHud? hud = EnsureMounted();
        if (hud == null)
        {
            // In headless non-UI probes NRun.Instance is null; avoid holding stale cross-run toasts.
            if (NRun.Instance != null)
                _pendingToast = (message, tone);
            return;
        }

        Callable.From(() =>
        {
            if (GodotObject.IsInstanceValid(hud) && !hud.IsQueuedForDeletion())
                hud.DisplayToast(message, tone);
        }).CallDeferred();
    }

    public override void _Ready()
    {
        EnsureUiBuilt();
        if (!_previewMode)
        {
            if (_pendingProposalState != null)
            {
                ApplyProposalView(_pendingProposalState);
                _watchActiveSession = true;
            }
            if (_pendingToast is { } queued)
            {
                _pendingToast = null;
                DisplayToast(queued.Message, queued.Tone);
            }
            if (CrossroadMultiplayerSync.HasActiveProposal || CrossroadMultiplayerSync.IsLocalShopLocked)
                _watchActiveSession = true;
        }

        SyncProcessState();
    }

    public override void _ExitTree()
    {
        Resized -= MarkLayoutDirty;
        if (ReferenceEquals(_activeHud, this))
            _activeHud = null;
    }

    public void RenderPreviewState(
        CrossroadProposalViewState? state,
        string? toastMessage = null,
        CrossroadToastTone toastTone = CrossroadToastTone.Info)
    {
        _previewMode = true;
        EnsureUiBuilt();
        ApplyProposalView(state);
        if (!string.IsNullOrWhiteSpace(toastMessage))
        {
            DisplayToast(toastMessage, toastTone);
            _toastElapsed = ToastFadeInSeconds + 0.5f;
            _toastPanel.Modulate = Colors.White;
            _toastPanel.Visible = true;
        }
        else
        {
            _toastActive = false;
            _toastPanel.Visible = false;
        }
        MarkLayoutDirty();
        UpdateResponsiveLayoutIfNeeded();
        SyncProcessState();
    }

    public override void _Process(double delta)
    {
        if (!_uiBuilt)
            return;

        float dt = (float)Math.Clamp(delta, 0.0, 0.25);

        if (!_previewMode)
        {
            _sessionPollAccum += dt;
            if (_sessionPollAccum >= SessionPollIntervalSeconds)
            {
                _sessionPollAccum = 0f;
                CrossroadMultiplayerSync.TickActiveSession();
                CrossroadProposalViewState? live = CrossroadMultiplayerSync.GetActiveViewState();
                ApplyProposalView(live);
                _watchActiveSession = live != null ||
                                      CrossroadMultiplayerSync.HasActiveProposal ||
                                      CrossroadMultiplayerSync.IsLocalShopLocked;
            }
        }

        if (_pulseTimer > 0f && _proposalCard.Visible)
        {
            _pulseTimer = MathF.Max(0f, _pulseTimer - dt);
            float wave = MathF.Sin((_pulseTimer / 0.45f) * MathF.PI * 3f) * 0.5f + 0.5f;
            _proposalCardStyle.BorderColor = GoldBorder.Lerp(new Color(1f, 0.94f, 0.68f, 1f), wave);
            float scaleBoost = 1f + 0.025f * wave * (_pulseTimer / 0.45f);
            _proposalCard.PivotOffset = _proposalCard.Size * 0.5f;
            _proposalCard.Scale = new Vector2(scaleBoost, scaleBoost);
            _pulseNeedsReset = _pulseTimer > 0f;
            if (!_pulseNeedsReset)
            {
                _proposalCardStyle.BorderColor = GoldBorder;
                _proposalCard.Scale = Vector2.One;
            }
        }
        else if (_pulseNeedsReset)
        {
            _pulseTimer = 0f;
            _pulseNeedsReset = false;
            _proposalCardStyle.BorderColor = GoldBorder;
            _proposalCard.Scale = Vector2.One;
        }

        if (!_previewMode && _toastActive)
        {
            _toastElapsed += dt;
            if (_toastElapsed >= ToastTotalSeconds)
            {
                _toastActive = false;
                _toastPanel.Visible = false;
                MarkLayoutDirty();
            }
            else
            {
                float alpha;
                if (_toastElapsed < ToastFadeInSeconds)
                    alpha = _toastElapsed / ToastFadeInSeconds;
                else if (_toastElapsed < ToastFadeInSeconds + ToastHoldSeconds)
                    alpha = 1f;
                else
                    alpha = 1f - ((_toastElapsed - ToastFadeInSeconds - ToastHoldSeconds) / ToastFadeOutSeconds);
                _toastPanel.Modulate = new Color(1f, 1f, 1f, Math.Clamp(alpha, 0f, 1f));
                if (!_toastPanel.Visible)
                {
                    _toastPanel.Visible = true;
                    MarkLayoutDirty();
                }
            }
        }

        UpdateResponsiveLayoutIfNeeded();
        SyncProcessState();
    }

    private void SyncProcessState()
    {
        bool needProcess = (!_previewMode &&
                            (_watchActiveSession ||
                             _toastActive ||
                             _currentView != null ||
                             CrossroadMultiplayerSync.HasActiveProposal ||
                             CrossroadMultiplayerSync.IsLocalShopLocked)) ||
                           _pulseTimer > 0f ||
                           _pulseNeedsReset;
        SetProcess(needProcess);
    }

    private void MarkLayoutDirty()
    {
        _layoutDirty = true;
    }

    private void EnsureUiBuilt()
    {
        if (_uiBuilt)
            return;
        _uiBuilt = true;

        SetAnchorsPreset(LayoutPreset.FullRect);
        OffsetLeft = 0f;
        OffsetTop = 0f;
        OffsetRight = 0f;
        OffsetBottom = 0f;
        MouseFilter = MouseFilterEnum.Ignore;
        ZIndex = 0;

        Font? titleFont = LoadTitleFont();
        Font? bodyFont = LoadBodyFont();
        Font? numberFont = LoadNumberFont(titleFont);

        BuildProposalCard(titleFont, bodyFont, numberFont);
        BuildToastBanner(bodyFont);
        Resized += MarkLayoutDirty;
    }

    private void BuildProposalCard(Font? titleFont, Font? bodyFont, Font? numberFont)
    {
        _proposalCardStyle = new StyleBoxFlat
        {
            BgColor = SlateBg,
            BorderColor = GoldBorder,
            BorderWidthLeft = 2,
            BorderWidthTop = 2,
            BorderWidthRight = 2,
            BorderWidthBottom = 2,
            CornerRadiusTopLeft = 8,
            CornerRadiusTopRight = 8,
            CornerRadiusBottomLeft = 8,
            CornerRadiusBottomRight = 8,
            ContentMarginLeft = 18,
            ContentMarginRight = 18,
            ContentMarginTop = 14,
            ContentMarginBottom = 14,
            ShadowColor = ShadowColor,
            ShadowSize = 12,
            ShadowOffset = new Vector2(0f, 5f),
        };

        _proposalCard = new PanelContainer
        {
            Name = "ProposalCard",
            Visible = false,
            MouseFilter = MouseFilterEnum.Stop,
            AnchorLeft = 1f,
            AnchorRight = 1f,
            AnchorTop = 0f,
            AnchorBottom = 0f,
            OffsetLeft = -(CardWidth + SideMargin),
            OffsetRight = -SideMargin,
            OffsetTop = TopMargin,
            OffsetBottom = TopMargin + 210f,
            CustomMinimumSize = new Vector2(CardWidth, 0f),
        };
        _proposalCard.AddThemeStyleboxOverride("panel", _proposalCardStyle);
        AddChild(_proposalCard);

        var root = new VBoxContainer
        {
            MouseFilter = MouseFilterEnum.Ignore,
        };
        root.AddThemeConstantOverride("separation", 9);
        _proposalCard.AddChild(root);

        // Top gold hairline accent.
        var topAccent = new ColorRect
        {
            CustomMinimumSize = new Vector2(0f, 2f),
            Color = new Color(GoldBright, 0.85f),
            MouseFilter = MouseFilterEnum.Ignore,
        };
        root.AddChild(topAccent);

        // Header row: ornament + title + countdown pill.
        var headerRow = new HBoxContainer
        {
            MouseFilter = MouseFilterEnum.Ignore,
            Alignment = BoxContainer.AlignmentMode.Center,
        };
        headerRow.AddThemeConstantOverride("separation", 8);
        root.AddChild(headerRow);

        var ornament = new Label
        {
            Text = "\u25C6",
            MouseFilter = MouseFilterEnum.Ignore,
            VerticalAlignment = VerticalAlignment.Center,
        };
        ornament.AddThemeColorOverride("font_color", GoldBright);
        ornament.AddThemeFontSizeOverride("font_size", 15);
        headerRow.AddChild(ornament);

        _titleLabel = new Label
        {
            SizeFlagsHorizontal = SizeFlags.ExpandFill,
            MouseFilter = MouseFilterEnum.Ignore,
            VerticalAlignment = VerticalAlignment.Center,
            AutowrapMode = TextServer.AutowrapMode.Off,
            TextOverrunBehavior = TextServer.OverrunBehavior.TrimEllipsis,
        };
        ApplyFont(_titleLabel, titleFont, 20, GoldBright);
        headerRow.AddChild(_titleLabel);

        _timerPillStyle = new StyleBoxFlat
        {
            BgColor = new Color(0.145f, 0.176f, 0.235f, 0.96f),
            BorderColor = new Color(GoldBorder, 0.7f),
            BorderWidthLeft = 1,
            BorderWidthTop = 1,
            BorderWidthRight = 1,
            BorderWidthBottom = 1,
            CornerRadiusTopLeft = 5,
            CornerRadiusTopRight = 5,
            CornerRadiusBottomLeft = 5,
            CornerRadiusBottomRight = 5,
            ContentMarginLeft = 9,
            ContentMarginRight = 9,
            ContentMarginTop = 3,
            ContentMarginBottom = 3,
        };

        var timerPill = new PanelContainer
        {
            MouseFilter = MouseFilterEnum.Ignore,
            CustomMinimumSize = new Vector2(54f, 0f),
        };
        timerPill.AddThemeStyleboxOverride("panel", _timerPillStyle);
        headerRow.AddChild(timerPill);

        _timerLabel = new Label
        {
            HorizontalAlignment = HorizontalAlignment.Center,
            VerticalAlignment = VerticalAlignment.Center,
            MouseFilter = MouseFilterEnum.Ignore,
        };
        ApplyFont(_timerLabel, numberFont, 16, CreamText);
        timerPill.AddChild(_timerLabel);

        // Proposer + destination room + toll cost summary.
        _summaryLabel = new RichTextLabel
        {
            BbcodeEnabled = true,
            FitContent = true,
            ScrollActive = false,
            SelectionEnabled = false,
            MouseFilter = MouseFilterEnum.Ignore,
            SizeFlagsHorizontal = SizeFlags.ExpandFill,
        };
        if (bodyFont != null)
            _summaryLabel.AddThemeFontOverride("normal_font", bodyFont);
        if (titleFont != null)
            _summaryLabel.AddThemeFontOverride("bold_font", titleFont);
        _summaryLabel.AddThemeFontSizeOverride("normal_font_size", 16);
        _summaryLabel.AddThemeFontSizeOverride("bold_font_size", 16);
        _summaryLabel.AddThemeColorOverride("default_color", CreamText);
        root.AddChild(_summaryLabel);

        // Optional disconnected teammate exemption line.
        _exemptLabel = new Label
        {
            Visible = false,
            AutowrapMode = TextServer.AutowrapMode.WordSmart,
            MouseFilter = MouseFilterEnum.Ignore,
        };
        ApplyFont(_exemptLabel, bodyFont, 13, MutedSilver);
        root.AddChild(_exemptLabel);

        // Agreement count + voter pips.
        var progressHeader = new HBoxContainer
        {
            MouseFilter = MouseFilterEnum.Ignore,
            Alignment = BoxContainer.AlignmentMode.Center,
        };
        progressHeader.AddThemeConstantOverride("separation", 8);
        root.AddChild(progressHeader);

        _progressLabel = new Label
        {
            SizeFlagsHorizontal = SizeFlags.ExpandFill,
            MouseFilter = MouseFilterEnum.Ignore,
            VerticalAlignment = VerticalAlignment.Center,
        };
        ApplyFont(_progressLabel, bodyFont, 14, CreamText);
        progressHeader.AddChild(_progressLabel);

        _pipRow = new HBoxContainer
        {
            MouseFilter = MouseFilterEnum.Ignore,
            Alignment = BoxContainer.AlignmentMode.End,
        };
        _pipRow.AddThemeConstantOverride("separation", 5);
        progressHeader.AddChild(_pipRow);

        // Slim countdown bar.
        _progressTrack = new Control
        {
            CustomMinimumSize = new Vector2(0f, 6f),
            MouseFilter = MouseFilterEnum.Ignore,
            SizeFlagsHorizontal = SizeFlags.ExpandFill,
        };
        root.AddChild(_progressTrack);

        var trackBg = new ColorRect
        {
            AnchorLeft = 0f,
            AnchorTop = 0f,
            AnchorRight = 1f,
            AnchorBottom = 1f,
            Color = TrackBg,
            MouseFilter = MouseFilterEnum.Ignore,
        };
        _progressTrack.AddChild(trackBg);

        _progressFill = new ColorRect
        {
            AnchorLeft = 0f,
            AnchorTop = 0f,
            AnchorRight = 1f,
            AnchorBottom = 1f,
            Color = GoldBright,
            MouseFilter = MouseFilterEnum.Ignore,
        };
        _progressTrack.AddChild(_progressFill);

        // Contextual status hint.
        _hintLabel = new Label
        {
            AutowrapMode = TextServer.AutowrapMode.WordSmart,
            MouseFilter = MouseFilterEnum.Ignore,
        };
        ApplyFont(_hintLabel, bodyFont, 14, MutedSilver);
        root.AddChild(_hintLabel);

        // Action buttons (touch-friendly >= 46px height).
        _buttonRow = new HBoxContainer
        {
            MouseFilter = MouseFilterEnum.Ignore,
            CustomMinimumSize = new Vector2(0f, ButtonHeight),
        };
        _buttonRow.AddThemeConstantOverride("separation", 10);
        root.AddChild(_buttonRow);

        _agreeButton = CreateStyledButton(
            "AgreeButton",
            titleFont ?? bodyFont,
            16,
            new Color(0.255f, 0.204f, 0.102f, 0.98f),
            new Color(0.337f, 0.271f, 0.133f, 1f),
            new Color(0.196f, 0.157f, 0.078f, 1f),
            GoldBright,
            CreamText);
        _agreeButton.SizeFlagsHorizontal = SizeFlags.ExpandFill;
        _agreeButton.Pressed += OnAgreePressed;
        _buttonRow.AddChild(_agreeButton);

        _declineButton = CreateStyledButton(
            "DeclineButton",
            titleFont ?? bodyFont,
            15,
            new Color(0.216f, 0.125f, 0.141f, 0.96f),
            new Color(0.298f, 0.165f, 0.184f, 1f),
            new Color(0.165f, 0.094f, 0.106f, 1f),
            ErrorCoral,
            CreamText);
        _declineButton.CustomMinimumSize = new Vector2(110f, ButtonHeight);
        _declineButton.Pressed += OnDeclinePressed;
        _buttonRow.AddChild(_declineButton);

        _cancelButton = CreateStyledButton(
            "CancelButton",
            titleFont ?? bodyFont,
            15,
            new Color(0.216f, 0.125f, 0.141f, 0.96f),
            new Color(0.298f, 0.165f, 0.184f, 1f),
            new Color(0.165f, 0.094f, 0.106f, 1f),
            ErrorCoral,
            CreamText);
        _cancelButton.SizeFlagsHorizontal = SizeFlags.ExpandFill;
        _cancelButton.Visible = false;
        _cancelButton.Pressed += OnCancelPressed;
        _buttonRow.AddChild(_cancelButton);
    }

    private void BuildToastBanner(Font? bodyFont)
    {
        _toastStyle = new StyleBoxFlat
        {
            BgColor = ToastBg,
            BorderColor = GoldBorder,
            BorderWidthLeft = 2,
            BorderWidthTop = 2,
            BorderWidthRight = 2,
            BorderWidthBottom = 2,
            CornerRadiusTopLeft = 7,
            CornerRadiusTopRight = 7,
            CornerRadiusBottomLeft = 7,
            CornerRadiusBottomRight = 7,
            ContentMarginLeft = 14,
            ContentMarginRight = 18,
            ContentMarginTop = 10,
            ContentMarginBottom = 10,
            ShadowColor = ShadowColor,
            ShadowSize = 10,
            ShadowOffset = new Vector2(0f, 4f),
        };

        _toastPanel = new PanelContainer
        {
            Name = "CrossroadToastBanner",
            Visible = false,
            MouseFilter = MouseFilterEnum.Ignore,
            AnchorLeft = 0.5f,
            AnchorRight = 0.5f,
            AnchorTop = 0f,
            AnchorBottom = 0f,
            OffsetLeft = -270f,
            OffsetRight = 270f,
            OffsetTop = TopMargin,
            OffsetBottom = TopMargin + 48f,
        };
        _toastPanel.AddThemeStyleboxOverride("panel", _toastStyle);
        AddChild(_toastPanel);

        var row = new HBoxContainer
        {
            MouseFilter = MouseFilterEnum.Ignore,
            Alignment = BoxContainer.AlignmentMode.Center,
        };
        row.AddThemeConstantOverride("separation", 11);
        _toastPanel.AddChild(row);

        _toastAccent = new ColorRect
        {
            CustomMinimumSize = new Vector2(4f, 22f),
            Color = GoldBright,
            MouseFilter = MouseFilterEnum.Ignore,
        };
        row.AddChild(_toastAccent);

        _toastLabel = new Label
        {
            MouseFilter = MouseFilterEnum.Ignore,
            HorizontalAlignment = HorizontalAlignment.Center,
            VerticalAlignment = VerticalAlignment.Center,
            AutowrapMode = TextServer.AutowrapMode.WordSmart,
            SizeFlagsHorizontal = SizeFlags.ExpandFill,
        };
        ApplyFont(_toastLabel, bodyFont, 16, CreamText);
        row.AddChild(_toastLabel);
    }

    private void ApplyProposalView(CrossroadProposalViewState? view)
    {
        _currentView = view;
        if (view == null)
        {
            if (_proposalCard.Visible)
            {
                _proposalCard.Visible = false;
                MarkLayoutDirty();
            }
            _hasDiscreteViewSnapshot = false;
            return;
        }

        if (!_previewMode && ShouldHideCardForModalOrCapstone())
        {
            if (_proposalCard.Visible)
            {
                _proposalCard.Visible = false;
                MarkLayoutDirty();
            }
            return;
        }

        if (!_proposalCard.Visible)
        {
            _proposalCard.Visible = true;
            MarkLayoutDirty();
        }

        int secs = Math.Max(0, (int)MathF.Ceiling(view.RemainingSeconds));
        bool urgent = secs <= 6 && !view.IsCommitting;
        bool canAfford = view.LocalGold >= view.Price;
        int agreedCount = view.AgreedPayerIds.Length;
        int requiredCount = view.RequiredPayerIds.Length;
        string locale = LocManager.Instance?.Language ?? "eng";

        float ratio = view.TotalTimeoutSeconds > 0.01f
            ? Math.Clamp(view.RemainingSeconds / view.TotalTimeoutSeconds, 0f, 1f)
            : 0f;
        float targetAnchor = view.IsCommitting ? 1f : ratio;
        if (MathF.Abs(targetAnchor - _lastProgressAnchor) > 0.001f ||
            view.IsCommitting != _lastProgressCommitting ||
            urgent != _lastProgressUrgent)
        {
            _lastProgressAnchor = targetAnchor;
            _lastProgressCommitting = view.IsCommitting;
            _lastProgressUrgent = urgent;
            _progressFill.AnchorRight = targetAnchor;
            _progressFill.Color = view.IsCommitting
                ? SuccessGreen
                : (urgent ? UrgentAmber : GoldBright);
        }

        string proposerName = view.ProposerName ?? string.Empty;
        string roomName = view.DestinationRoomName ?? string.Empty;
        bool discreteChanged = !_hasDiscreteViewSnapshot ||
                               _lastProposerNetId != view.ProposerNetId ||
                               !string.Equals(_lastProposerName, proposerName, StringComparison.Ordinal) ||
                               !string.Equals(_lastRoomName, roomName, StringComparison.Ordinal) ||
                               _lastPrice != view.Price ||
                               _lastExemptCount != view.ExemptedDisconnectedCount ||
                               _lastAgreedCount != agreedCount ||
                               _lastRequiredCount != requiredCount ||
                               _lastSecs != secs ||
                               _lastUrgent != urgent ||
                               _lastCommitting != view.IsCommitting ||
                               _lastHasAgreed != view.HasLocalAgreed ||
                               _lastIsRequiredPayer != view.IsLocalRequiredPayer ||
                               _lastShopBusy != view.IsLocalShopBusy ||
                               _lastCanAfford != canAfford ||
                               _lastIsProposer != view.IsLocalProposer ||
                               _lastCancelPending != view.IsLocalCancelPending ||
                               !string.Equals(_lastLocale, locale, StringComparison.Ordinal);

        if (!discreteChanged)
            return;

        _hasDiscreteViewSnapshot = true;
        _lastProposerNetId = view.ProposerNetId;
        _lastProposerName = proposerName;
        _lastRoomName = roomName;
        _lastPrice = view.Price;
        _lastExemptCount = view.ExemptedDisconnectedCount;
        _lastAgreedCount = agreedCount;
        _lastRequiredCount = requiredCount;
        _lastSecs = secs;
        _lastUrgent = urgent;
        _lastCommitting = view.IsCommitting;
        _lastHasAgreed = view.HasLocalAgreed;
        _lastIsRequiredPayer = view.IsLocalRequiredPayer;
        _lastShopBusy = view.IsLocalShopBusy;
        _lastCanAfford = canAfford;
        _lastIsProposer = view.IsLocalProposer;
        _lastCancelPending = view.IsLocalCancelPending;
        _lastLocale = locale;
        MarkLayoutDirty();

        _titleLabel.Text = CrossroadMultiplayerSync.FormatLoc(
            "THINGS_CROSSROAD_HUD_TITLE",
            "横路开通提议");

        _timerLabel.Text = $"{secs}s";
        _timerLabel.AddThemeColorOverride("font_color", urgent ? UrgentAmber : CreamText);
        _timerPillStyle.BorderColor = urgent ? UrgentAmber : new Color(GoldBorder, 0.7f);

        string safeProposer = EscapeBbCode(string.IsNullOrWhiteSpace(view.ProposerName) ? $"#{view.ProposerNetId}" : view.ProposerName);
        string safeRoom = EscapeBbCode(view.DestinationRoomName ?? string.Empty);
        _summaryLabel.Text = CrossroadMultiplayerSync.FormatLoc(
            "THINGS_CROSSROAD_HUD_SUMMARY",
            $"[color=#FFD985]{safeProposer}[/color] 提议每人支付 [color=#FFD985]{view.Price}[/color] 金币，开通前往「{safeRoom}」的横路",
            ("Player", safeProposer),
            ("Price", view.Price),
            ("Room", safeRoom));

        if (view.ExemptedDisconnectedCount > 0)
        {
            _exemptLabel.Visible = true;
            _exemptLabel.Text = CrossroadMultiplayerSync.FormatLoc(
                "THINGS_CROSSROAD_HUD_EXEMPT",
                $"已自动豁免 {view.ExemptedDisconnectedCount} 名掉线队友",
                ("Count", view.ExemptedDisconnectedCount));
        }
        else
        {
            _exemptLabel.Visible = false;
        }

        _progressLabel.Text = CrossroadMultiplayerSync.FormatLoc(
            "THINGS_CROSSROAD_HUD_PROGRESS",
            $"已确认 {agreedCount} / {requiredCount}",
            ("Agreed", agreedCount),
            ("Total", requiredCount));

        RebuildVoterPips(requiredCount, agreedCount);

        if (view.IsCommitting)
        {
            _hintLabel.Text = CrossroadMultiplayerSync.FormatLoc(
                "THINGS_CROSSROAD_HUD_HINT_COMMITTING",
                "全员已确认，正在同步开通横路…");
            _hintLabel.AddThemeColorOverride("font_color", SuccessGreen);
        }
        else if (view.HasLocalAgreed)
        {
            _hintLabel.Text = CrossroadMultiplayerSync.FormatLoc(
                "THINGS_CROSSROAD_HUD_HINT_LOCKED",
                "已暂锁商店购买，等待队友确认…");
            _hintLabel.AddThemeColorOverride("font_color", GoldBright);
        }
        else if (!view.IsLocalRequiredPayer)
        {
            _hintLabel.Text = CrossroadMultiplayerSync.FormatLoc(
                "THINGS_CROSSROAD_HUD_HINT_EXEMPT_SELF",
                "你不在本次扣费名单中，等待在线队友确认");
            _hintLabel.AddThemeColorOverride("font_color", MutedSilver);
        }
        else if (view.IsLocalShopBusy)
        {
            _hintLabel.Text = CrossroadMultiplayerSync.FormatLoc(
                "THINGS_CROSSROAD_HUD_HINT_BUSY",
                "请先完成当前商店 / 选牌操作");
            _hintLabel.AddThemeColorOverride("font_color", UrgentAmber);
        }
        else if (!canAfford)
        {
            _hintLabel.Text = CrossroadMultiplayerSync.FormatLoc(
                "THINGS_CROSSROAD_HUD_HINT_POOR",
                $"金币不足（当前 {view.LocalGold} / 需要 {view.Price}）",
                ("Gold", view.LocalGold),
                ("Price", view.Price));
            _hintLabel.AddThemeColorOverride("font_color", ErrorCoral);
        }
        else
        {
            _hintLabel.Text = CrossroadMultiplayerSync.FormatLoc(
                "THINGS_CROSSROAD_HUD_HINT_READY",
                "同意后将暂锁本地商店购买直至结算");
            _hintLabel.AddThemeColorOverride("font_color", MutedSilver);
        }

        if (view.IsCommitting)
        {
            _buttonRow.Visible = false;
        }
        else if (view.IsLocalRequiredPayer && !view.HasLocalAgreed)
        {
            _buttonRow.Visible = true;
            _agreeButton.Visible = true;
            _declineButton.Visible = true;
            _cancelButton.Visible = false;

            _agreeButton.Text = CrossroadMultiplayerSync.FormatLoc(
                "THINGS_CROSSROAD_HUD_BTN_AGREE",
                "同意并锁店");
            _declineButton.Text = CrossroadMultiplayerSync.FormatLoc(
                "THINGS_CROSSROAD_HUD_BTN_DECLINE",
                "拒绝");

            _agreeButton.Disabled = view.IsLocalShopBusy || !canAfford || view.IsLocalCancelPending;
            _declineButton.Disabled = view.IsLocalCancelPending;
        }
        else if (view.HasLocalAgreed || view.IsLocalProposer)
        {
            _buttonRow.Visible = true;
            _agreeButton.Visible = false;
            _declineButton.Visible = false;
            _cancelButton.Visible = true;
            _cancelButton.Text = CrossroadMultiplayerSync.FormatLoc(
                "THINGS_CROSSROAD_HUD_BTN_CANCEL",
                "取消提议");
            _cancelButton.Disabled = view.IsLocalCancelPending;
        }
        else
        {
            _buttonRow.Visible = false;
        }
    }

    private void RebuildVoterPips(int requiredCount, int agreedCount)
    {
        if (requiredCount <= 0 || requiredCount > MaxVoterPips)
        {
            _pipRow.Visible = false;
            _lastPipRequired = requiredCount;
            _lastPipAgreed = agreedCount;
            return;
        }

        _pipRow.Visible = true;
        if (_lastPipRequired == requiredCount && _lastPipAgreed == agreedCount && _pipRow.GetChildCount() == requiredCount)
            return;

        _lastPipRequired = requiredCount;
        _lastPipAgreed = agreedCount;

        _pipFilledStyle ??= new StyleBoxFlat
        {
            BgColor = GoldBright,
            BorderColor = new Color(1f, 0.94f, 0.72f, 1f),
            BorderWidthLeft = 1,
            BorderWidthTop = 1,
            BorderWidthRight = 1,
            BorderWidthBottom = 1,
            CornerRadiusTopLeft = 5,
            CornerRadiusTopRight = 5,
            CornerRadiusBottomLeft = 5,
            CornerRadiusBottomRight = 5,
        };
        _pipEmptyStyle ??= new StyleBoxFlat
        {
            BgColor = new Color(0.17f, 0.21f, 0.27f, 0.9f),
            BorderColor = new Color(GoldBorder, 0.55f),
            BorderWidthLeft = 1,
            BorderWidthTop = 1,
            BorderWidthRight = 1,
            BorderWidthBottom = 1,
            CornerRadiusTopLeft = 5,
            CornerRadiusTopRight = 5,
            CornerRadiusBottomLeft = 5,
            CornerRadiusBottomRight = 5,
        };

        int childCount = _pipRow.GetChildCount();
        while (childCount > requiredCount)
        {
            Node extra = _pipRow.GetChild(childCount - 1);
            _pipRow.RemoveChild(extra);
            extra.QueueFree();
            childCount--;
        }

        while (childCount < requiredCount)
        {
            var pip = new Panel
            {
                CustomMinimumSize = new Vector2(10f, 10f),
                MouseFilter = MouseFilterEnum.Ignore,
                SizeFlagsVertical = SizeFlags.ShrinkCenter,
            };
            _pipRow.AddChild(pip);
            childCount++;
        }

        for (int i = 0; i < requiredCount; i++)
        {
            if (_pipRow.GetChild(i) is not Panel pip)
                continue;
            pip.AddThemeStyleboxOverride("panel", i < agreedCount ? _pipFilledStyle : _pipEmptyStyle);
        }
    }

    private void DisplayToast(string message, CrossroadToastTone tone)
    {
        Color accent = tone switch
        {
            CrossroadToastTone.Success => SuccessGreen,
            CrossroadToastTone.Warning => UrgentAmber,
            CrossroadToastTone.Error => ErrorCoral,
            _ => GoldBright,
        };

        _toastAccent.Color = accent;
        _toastStyle.BorderColor = new Color(accent, 0.88f);
        _toastLabel.Text = message;
        _toastElapsed = 0f;
        _toastActive = true;
        _toastPanel.Visible = true;
        _toastPanel.Modulate = new Color(1f, 1f, 1f, 0f);
        MarkLayoutDirty();
        UpdateResponsiveLayoutIfNeeded();
        SyncProcessState();
    }

    private void UpdateResponsiveLayoutIfNeeded()
    {
        Vector2 viewportSize = Size;
        if ((viewportSize.X <= 1f || viewportSize.Y <= 1f) && IsInsideTree())
            viewportSize = GetViewportRect().Size;

        if (!_layoutDirty &&
            _proposalCard.Visible == _lastLayoutCardVisible &&
            _toastPanel.Visible == _lastLayoutToastVisible &&
            viewportSize.IsEqualApprox(_lastLayoutViewportSize))
        {
            return;
        }

        _lastLayoutCardVisible = _proposalCard.Visible;
        _lastLayoutToastVisible = _toastPanel.Visible;
        _lastLayoutViewportSize = viewportSize;
        _layoutDirty = false;
        UpdateResponsiveLayout();
    }

    private void UpdateResponsiveLayout()
    {
        Vector2 viewportSize = Size;
        if ((viewportSize.X <= 1f || viewportSize.Y <= 1f) && IsInsideTree())
            viewportSize = GetViewportRect().Size;
        if (viewportSize.X <= 1f)
            return;

        float targetCardWidth = MathF.Min(CardWidth, MathF.Max(280f, viewportSize.X - SideMargin * 2f));
        _proposalCard.CustomMinimumSize = new Vector2(targetCardWidth, 0f);
        _proposalCard.OffsetLeft = -(targetCardWidth + SideMargin);
        _proposalCard.OffsetRight = -SideMargin;
        _proposalCard.OffsetTop = TopMargin;
        float cardHeight = _proposalCard.GetCombinedMinimumSize().Y;
        if (cardHeight > 0f)
            _proposalCard.OffsetBottom = TopMargin + cardHeight;

        if (_toastPanel.Visible)
        {
            float toastWidth = MathF.Min(560f, MathF.Max(300f, viewportSize.X - 64f));
            float half = toastWidth * 0.5f;
            float toastRightX = viewportSize.X * 0.5f + half;
            float cardLeftX = viewportSize.X - SideMargin - targetCardWidth;
            bool overlapsCardHorizontally = _proposalCard.Visible && toastRightX > cardLeftX - 18f;
            float toastTop = overlapsCardHorizontally
                ? TopMargin + MathF.Max(_proposalCard.Size.Y, _proposalCard.GetCombinedMinimumSize().Y) + 12f
                : TopMargin;

            _toastPanel.CustomMinimumSize = new Vector2(toastWidth, 44f);
            _toastPanel.OffsetLeft = -half;
            _toastPanel.OffsetRight = half;
            _toastPanel.OffsetTop = toastTop;
            _toastPanel.OffsetBottom = toastTop + MathF.Max(44f, _toastPanel.GetCombinedMinimumSize().Y);
        }
    }

    private static bool ShouldHideCardForModalOrCapstone()
    {
        if (NModalContainer.Instance is { } modal &&
            GodotObject.IsInstanceValid(modal) &&
            modal.OpenModal != null)
        {
            return true;
        }

        if (NCapstoneContainer.Instance is { } capstone &&
            GodotObject.IsInstanceValid(capstone) &&
            capstone.InUse)
        {
            return true;
        }

        return false;
    }

    private void OnAgreePressed()
    {
        if (_previewMode || _currentView == null)
            return;
        CrossroadMultiplayerSync.TryVoteLocal(agree: true);
    }

    private void OnDeclinePressed()
    {
        if (_previewMode || _currentView == null)
            return;
        CrossroadMultiplayerSync.TryVoteLocal(agree: false);
    }

    private void OnCancelPressed()
    {
        if (_previewMode || _currentView == null)
            return;
        CrossroadMultiplayerSync.TryCancelLocal();
    }

    private static Button CreateStyledButton(
        string name,
        Font? font,
        int fontSize,
        Color normalBg,
        Color hoverBg,
        Color pressedBg,
        Color borderColor,
        Color textColor)
    {
        static StyleBoxFlat MakeBox(Color bg, Color border) => new()
        {
            BgColor = bg,
            BorderColor = border,
            BorderWidthLeft = 2,
            BorderWidthTop = 2,
            BorderWidthRight = 2,
            BorderWidthBottom = 2,
            CornerRadiusTopLeft = 6,
            CornerRadiusTopRight = 6,
            CornerRadiusBottomLeft = 6,
            CornerRadiusBottomRight = 6,
            ContentMarginLeft = 12,
            ContentMarginRight = 12,
            ContentMarginTop = 6,
            ContentMarginBottom = 6,
        };

        var button = new Button
        {
            Name = name,
            CustomMinimumSize = new Vector2(0f, ButtonHeight),
            MouseDefaultCursorShape = CursorShape.PointingHand,
            FocusMode = FocusModeEnum.All,
        };

        button.AddThemeStyleboxOverride("normal", MakeBox(normalBg, new Color(borderColor, 0.86f)));
        button.AddThemeStyleboxOverride("hover", MakeBox(hoverBg, borderColor));
        button.AddThemeStyleboxOverride("pressed", MakeBox(pressedBg, borderColor));
        button.AddThemeStyleboxOverride("focus", MakeBox(hoverBg, new Color(1f, 0.95f, 0.72f, 1f)));
        button.AddThemeStyleboxOverride("disabled", MakeBox(
            new Color(0.14f, 0.16f, 0.20f, 0.85f),
            new Color(0.36f, 0.39f, 0.45f, 0.55f)));

        if (font != null)
            button.AddThemeFontOverride("font", font);
        button.AddThemeFontSizeOverride("font_size", fontSize);
        button.AddThemeColorOverride("font_color", textColor);
        button.AddThemeColorOverride("font_hover_color", Colors.White);
        button.AddThemeColorOverride("font_pressed_color", textColor);
        button.AddThemeColorOverride("font_disabled_color", new Color(0.56f, 0.59f, 0.65f, 0.85f));
        return button;
    }

    private static void ApplyFont(Label label, Font? font, int size, Color color)
    {
        if (font != null)
            label.AddThemeFontOverride("font", font);
        label.AddThemeFontSizeOverride("font_size", size);
        label.AddThemeColorOverride("font_color", color);
    }

    private static string EscapeBbCode(string text) =>
        text.Replace("[", "[lb]");

    private static Font? LoadTitleFont()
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

    private static Font? LoadBodyFont()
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

    private static Font? LoadNumberFont(Font? fallback) =>
        TryLoadFont("res://fonts/kreon_bold.ttf")
        ?? TryLoadFont("res://fonts/spectral_bold.ttf")
        ?? fallback;

    private static Font? TryLoadFont(string resPath)
    {
        if (string.IsNullOrWhiteSpace(resPath) || !ResourceLoader.Exists(resPath))
            return null;
        Font? font = ResourceLoader.Load<Font>(resPath, null, ResourceLoader.CacheMode.Reuse);
        return font != null && GodotObject.IsInstanceValid(font) ? font : null;
    }
}
