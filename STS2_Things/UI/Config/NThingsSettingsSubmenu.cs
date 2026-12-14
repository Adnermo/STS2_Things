using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Threading.Tasks;
using Godot;
using MegaCrit.Sts2.addons.mega_text;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.Entities.UI;
using MegaCrit.Sts2.Core.Helpers;
using MegaCrit.Sts2.Core.HoverTips;
using MegaCrit.Sts2.Core.Localization;
using MegaCrit.Sts2.Core.Logging;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Nodes.Cards;
using MegaCrit.Sts2.Core.Nodes.Combat;
using MegaCrit.Sts2.Core.Nodes.CommonUi;
using MegaCrit.Sts2.Core.Nodes.GodotExtensions;
using MegaCrit.Sts2.Core.Nodes.Multiplayer;
using MegaCrit.Sts2.Core.Nodes.Pooling;
using MegaCrit.Sts2.Core.Nodes.Potions;
using MegaCrit.Sts2.Core.Nodes.Relics;
using MegaCrit.Sts2.Core.Nodes.Screens.MainMenu;
using MegaCrit.Sts2.Core.Nodes.Screens.Settings;
using MegaCrit.Sts2.Core.TestSupport;
using STS2_Things.Config;

namespace STS2_Things.UI.Config;

/// <summary>
/// Full-screen native STS2 visual configuration submenu for STS2_Things.
/// Hosts four vanilla NSettingsTab tabs (General, Encounters, Relics &amp; Potions, Events),
/// frameless NCard / NRelic / NPotion galleries, vanilla NSelectionReticle corner brackets and
/// feathered gold section dividers, sleek thin-bordered dark slate Boss / Encounter / Event cards,
/// left-click extinguish toggling, and right-click <see cref="NThingsTuningPopup"/> fine-tuning.
/// </summary>
public partial class NThingsSettingsSubmenu : NSubmenu
{
    private const float ContentWidth = 1120f;
    private const int CardsPerRow = 5;
    private const int RelicsPerRow = 4;
    private const int GlobalStatMinPercent = 50;
    private const int GlobalStatMaxPercent = 300;
    private static readonly int[] GlobalStatPresets = [75, 100, 125, 150, 200];

    private static readonly Color MutedText = new(0.60f, 0.62f, 0.66f, 0.88f);
    private static readonly Color DimSubText = new(0.75f, 0.77f, 0.80f, 0.90f);
    private static readonly Color OffPillBg = new(0.32f, 0.12f, 0.14f, 0.94f);
    private static readonly Color OffPillText = new(0.98f, 0.66f, 0.66f, 1.0f);
    private static readonly Color DisabledButtonModulate = new(0.55f, 0.56f, 0.60f, 0.72f);
    private static readonly Color SuccessPillText = new(0.64f, 0.96f, 0.78f, 1.0f);
    private static readonly Color BuffedStatPillText = new(1.0f, 0.66f, 0.54f, 1.0f);
    private static readonly Color NerfedStatPillText = new(0.54f, 0.96f, 0.76f, 1.0f);

    private readonly List<NSettingsTab> _tabs = new();
    private readonly List<VBoxContainer> _tabPanels = new();
    private readonly List<Action>[] _tabRefreshActions = [[], [], [], []];
    private readonly bool[] _tabBuilt = new bool[4];
    private readonly bool[] _tabDirty = [true, true, true, true];
    private readonly List<SubViewport> _cardViewports = new();
    private readonly List<NCard> _pooledCards = new();
    private readonly Dictionary<NCard, Action> _pooledCardReadyHandlers = new();
    private readonly List<Control> _hoverTipOwners = new();
    private readonly List<NSelectionReticle> _reticles = new();
    private int _buildingTabIndex = -1;
    private bool _needsRefreshOnShown = true;
    private bool _refreshQueued;

    private List<Action> _refreshActions =>
        _buildingTabIndex >= 0 && _buildingTabIndex < _tabRefreshActions.Length
            ? _tabRefreshActions[_buildingTabIndex]
            : _tabRefreshActions[0];

    private NScrollableContainer _scrollContainer = null!;
    private NScrollbar _scrollbar = null!;
    private NThingsTuningPopup _tuningPopup = null!;
    private MegaLabel _summaryLabel = null!;
    private PanelContainer _mpBanner = null!;
    private MegaLabel _mpBannerLabel = null!;
    private NButton _resetAllButton = null!;

    private NMegaLineEdit? _shareCodeInput;
    private NButton? _shareExportButton;
    private NButton? _shareImportButton;
    private PanelContainer? _shareStatusPill;
    private MegaLabel? _shareStatusLabel;
    private string? _lastExportedShareCode;

    private PanelContainer? _bulkToggleCountPill;
    private MegaLabel? _bulkToggleCountLabel;
    private NButton? _enableAllContentButton;
    private NButton? _disableAllContentButton;

    private PanelContainer? _globalStatValuePill;
    private MegaLabel? _globalStatValueLabel;
    private NSlider? _globalStatSlider;
    private NButton? _globalStatResetButton;
    private readonly List<(int Percent, NButton Button, Action<bool> SetActive)> _globalStatPresetButtons = new();
    private bool _suppressGlobalStatSlider;
    private bool _globalStatMouseDragging;
    private bool _globalStatDirtySave;

    private ShaderMaterial? _dimHsvMat;
    private ShaderMaterial? _eventDimHsvMat;
    private GradientTexture2D? _eventVeilTexture;
    private Texture2D? _mobileTuneIconTex;

    private StyleBoxFlat? _mpClientBannerStyle;
    private StyleBoxFlat? _mpHostLockedBannerStyle;
    private StyleBoxFlat? _mpHostLobbyBannerStyle;
    private StyleBoxFlat? _statBuffedPillStyle;
    private StyleBoxFlat? _statNerfedPillStyle;
    private StyleBoxFlat? _featureCardStyle;
    private StyleBoxFlat? _statusSuccessPillStyle;
    private StyleBoxFlat? _statusGoldPillStyle;
    private StyleBoxFlat? _statusNeutralPillStyle;
    private StyleBoxFlat? _statusErrorPillStyle;

    private StyleBoxFlat? _bossOnStyle;
    private StyleBoxFlat? _bossOnHoverStyle;
    private StyleBoxFlat? _bossForcedStyle;
    private StyleBoxFlat? _bossForcedHoverStyle;
    private StyleBoxFlat? _bossOffStyle;
    private StyleBoxFlat? _bossOffHoverStyle;

    private StyleBoxFlat? _encOnStyle;
    private StyleBoxFlat? _encOnHoverStyle;
    private StyleBoxFlat? _encOffStyle;
    private StyleBoxFlat? _encOffHoverStyle;

    private StyleBoxFlat? _eventBorderOnStyle;
    private StyleBoxFlat? _eventBorderHoverStyle;
    private StyleBoxFlat? _eventBorderOffStyle;

    private StyleBoxFlat? _mobileTuneNormalStyle;
    private StyleBoxFlat? _mobileTuneHoverStyle;
    private StyleBoxFlat? _mobileTunePressedStyle;

    private int _mpBannerState = -1;
    private int _activeTabIndex = -1;
    private bool _subscribed;
    private bool _isResetConfirmOpen;
    private bool? _lastMobileModeState;

    protected override Control? InitialFocusedControl => _tabs.Count > 0 ? _tabs[0] : null;

    public override void _Ready()
    {
        SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
        MouseFilter = MouseFilterEnum.Stop;

        _dimHsvMat = ThingsConfigUiHelpers.CreateHsvMaterial(1.0f, 0.0f, 0.35f);
        _eventDimHsvMat = ThingsConfigUiHelpers.CreateHsvMaterial(1.0f, 0.0f, 0.42f);
        _eventVeilTexture = CreateEventVeilGradient();

        _mpClientBannerStyle = ThingsConfigUiHelpers.CreatePanelStyle(
            new Color(0.30f, 0.12f, 0.12f, 0.92f),
            new Color(0.82f, 0.36f, 0.34f, 0.78f),
            borderWidth: 1,
            cornerRadius: 8,
            padH: 16,
            padV: 9);
        _mpHostLockedBannerStyle = ThingsConfigUiHelpers.CreatePanelStyle(
            new Color(0.28f, 0.21f, 0.08f, 0.92f),
            new Color(0.88f, 0.68f, 0.28f, 0.78f),
            borderWidth: 1,
            cornerRadius: 8,
            padH: 16,
            padV: 9);
        _mpHostLobbyBannerStyle = ThingsConfigUiHelpers.CreatePanelStyle(
            new Color(0.09f, 0.22f, 0.25f, 0.92f),
            new Color(0.32f, 0.76f, 0.80f, 0.72f),
            borderWidth: 1,
            cornerRadius: 8,
            padH: 16,
            padV: 9);

        _statBuffedPillStyle = ThingsConfigUiHelpers.CreatePanelStyle(
            new Color(0.32f, 0.14f, 0.12f, 0.92f),
            new Color(0.88f, 0.44f, 0.36f, 0.72f),
            borderWidth: 1,
            cornerRadius: 6,
            padH: 8,
            padV: 2);
        _statNerfedPillStyle = ThingsConfigUiHelpers.CreatePanelStyle(
            new Color(0.08f, 0.24f, 0.18f, 0.92f),
            new Color(0.32f, 0.78f, 0.56f, 0.72f),
            borderWidth: 1,
            cornerRadius: 6,
            padH: 8,
            padV: 2);
        _featureCardStyle = ThingsConfigUiHelpers.CreatePanelStyle(
            new Color(0.088f, 0.112f, 0.148f, 0.94f),
            new Color(0.79f, 0.65f, 0.33f, 0.56f),
            borderWidth: 2,
            cornerRadius: 10,
            padH: 18,
            padV: 14,
            shadowSize: 6,
            shadowColor: new Color(0f, 0f, 0f, 0.30f),
            shadowOffset: new Vector2(0f, 3f));
        _statusSuccessPillStyle = ThingsConfigUiHelpers.CreatePanelStyle(
            new Color(0.08f, 0.25f, 0.18f, 0.94f),
            new Color(0.32f, 0.78f, 0.56f, 0.78f),
            borderWidth: 1,
            cornerRadius: 6,
            padH: 10,
            padV: 3);
        _statusGoldPillStyle = ThingsConfigUiHelpers.CreatePanelStyle(
            new Color(0.28f, 0.21f, 0.08f, 0.94f),
            new Color(0.90f, 0.72f, 0.30f, 0.82f),
            borderWidth: 1,
            cornerRadius: 6,
            padH: 10,
            padV: 3);
        _statusNeutralPillStyle = ThingsConfigUiHelpers.CreatePanelStyle(
            new Color(0.11f, 0.15f, 0.20f, 0.94f),
            new Color(0.56f, 0.62f, 0.70f, 0.62f),
            borderWidth: 1,
            cornerRadius: 6,
            padH: 10,
            padV: 3);
        _statusErrorPillStyle = ThingsConfigUiHelpers.CreatePanelStyle(
            new Color(0.32f, 0.12f, 0.14f, 0.94f),
            new Color(0.84f, 0.36f, 0.34f, 0.80f),
            borderWidth: 1,
            cornerRadius: 6,
            padH: 10,
            padV: 3);

        _bossOnStyle = ThingsConfigUiHelpers.CreatePanelStyle(
            ThingsConfigUiHelpers.CardBgOn,
            ThingsConfigUiHelpers.CardBorderOn,
            borderWidth: 2,
            cornerRadius: 10,
            padH: 0,
            padV: 0,
            shadowSize: 6,
            shadowColor: new Color(0f, 0f, 0f, 0.32f),
            shadowOffset: new Vector2(0f, 3f));
        _bossOnHoverStyle = ThingsConfigUiHelpers.CreatePanelStyle(
            ThingsConfigUiHelpers.CardBgHover,
            ThingsConfigUiHelpers.CardBorderHover,
            borderWidth: 2,
            cornerRadius: 10,
            padH: 0,
            padV: 0,
            shadowSize: 8,
            shadowColor: new Color(0f, 0f, 0f, 0.42f),
            shadowOffset: new Vector2(0f, 4f));
        _bossForcedStyle = ThingsConfigUiHelpers.CreatePanelStyle(
            new Color(0.165f, 0.140f, 0.082f, 0.96f),
            ThingsConfigUiHelpers.CardBorderForced,
            borderWidth: 2,
            cornerRadius: 10,
            padH: 0,
            padV: 0,
            shadowSize: 8,
            shadowColor: new Color(0.95f, 0.76f, 0.24f, 0.20f),
            shadowOffset: new Vector2(0f, 3f));
        _bossForcedHoverStyle = ThingsConfigUiHelpers.CreatePanelStyle(
            new Color(0.205f, 0.175f, 0.102f, 0.98f),
            new Color(1.0f, 0.86f, 0.40f, 1.0f),
            borderWidth: 2,
            cornerRadius: 10,
            padH: 0,
            padV: 0,
            shadowSize: 10,
            shadowColor: new Color(0.98f, 0.80f, 0.28f, 0.28f),
            shadowOffset: new Vector2(0f, 4f));
        _bossOffStyle = ThingsConfigUiHelpers.CreatePanelStyle(
            ThingsConfigUiHelpers.CardBgOff,
            ThingsConfigUiHelpers.CardBorderOff,
            borderWidth: 2,
            cornerRadius: 10,
            padH: 0,
            padV: 0);
        _bossOffHoverStyle = ThingsConfigUiHelpers.CreatePanelStyle(
            new Color(0.095f, 0.110f, 0.135f, 0.90f),
            new Color(0.55f, 0.58f, 0.65f, 0.68f),
            borderWidth: 2,
            cornerRadius: 10,
            padH: 0,
            padV: 0);

        _encOnStyle = ThingsConfigUiHelpers.CreatePanelStyle(
            ThingsConfigUiHelpers.CardBgOn,
            new Color(0.52f, 0.58f, 0.66f, 0.36f),
            borderWidth: 2,
            cornerRadius: 9,
            padH: 0,
            padV: 0);
        _encOnHoverStyle = ThingsConfigUiHelpers.CreatePanelStyle(
            ThingsConfigUiHelpers.CardBgHover,
            ThingsConfigUiHelpers.CardBorderHover,
            borderWidth: 2,
            cornerRadius: 9,
            padH: 0,
            padV: 0);
        _encOffStyle = ThingsConfigUiHelpers.CreatePanelStyle(
            ThingsConfigUiHelpers.CardBgOff,
            ThingsConfigUiHelpers.CardBorderOff,
            borderWidth: 2,
            cornerRadius: 9,
            padH: 0,
            padV: 0);
        _encOffHoverStyle = ThingsConfigUiHelpers.CreatePanelStyle(
            new Color(0.095f, 0.110f, 0.135f, 0.90f),
            new Color(0.55f, 0.58f, 0.65f, 0.65f),
            borderWidth: 2,
            cornerRadius: 9,
            padH: 0,
            padV: 0);

        _eventBorderOnStyle = ThingsConfigUiHelpers.CreatePanelStyle(
            Colors.Transparent,
            ThingsConfigUiHelpers.CardBorderOn,
            borderWidth: 2,
            cornerRadius: 4,
            padH: 0,
            padV: 0);
        _eventBorderHoverStyle = ThingsConfigUiHelpers.CreatePanelStyle(
            Colors.Transparent,
            ThingsConfigUiHelpers.CardBorderHover,
            borderWidth: 2,
            cornerRadius: 4,
            padH: 0,
            padV: 0);
        _eventBorderOffStyle = ThingsConfigUiHelpers.CreatePanelStyle(
            Colors.Transparent,
            ThingsConfigUiHelpers.CardBorderOff,
            borderWidth: 2,
            cornerRadius: 4,
            padH: 0,
            padV: 0);

        _mobileTuneIconTex = ThingsConfigUiHelpers.TryLoadTexture(ThingsConfigUiHelpers.SettingsGearIconTexPath);
        _mobileTuneNormalStyle = ThingsConfigUiHelpers.CreatePanelStyle(
            new Color(0.135f, 0.185f, 0.245f, 0.96f),
            new Color(0.88f, 0.73f, 0.36f, 0.86f),
            borderWidth: 2,
            cornerRadius: 8,
            padH: 7,
            padV: 3,
            shadowSize: 4,
            shadowColor: new Color(0f, 0f, 0f, 0.36f),
            shadowOffset: new Vector2(0f, 2f));
        _mobileTuneHoverStyle = ThingsConfigUiHelpers.CreatePanelStyle(
            new Color(0.195f, 0.265f, 0.345f, 0.98f),
            new Color(0.98f, 0.84f, 0.42f, 1.0f),
            borderWidth: 2,
            cornerRadius: 8,
            padH: 7,
            padV: 3,
            shadowSize: 5,
            shadowColor: new Color(0f, 0f, 0f, 0.42f),
            shadowOffset: new Vector2(0f, 2f));
        _mobileTunePressedStyle = ThingsConfigUiHelpers.CreatePanelStyle(
            new Color(0.275f, 0.225f, 0.115f, 0.98f),
            StsColors.gold,
            borderWidth: 2,
            cornerRadius: 8,
            padH: 7,
            padV: 3);

        BuildBackdrop();
        // Match vanilla settings_screen.tscn sibling order: ScrollContainer (FullRect, MouseFilter.Pass)
        // must sit behind HeaderBar and TabBar so it never steals hover/click events from ThingsTab0..3.
        BuildScrollArea();
        // Build only Tab 0 up front; Tabs 1..3 (boss emblems, potions/relics, 63 event banners)
        // are built lazily on first visit to keep initial open responsive.
        EnsureTabBuilt(0);
        BuildHeader();
        BuildTabBar();
        BuildBackButton();
        BuildTuningPopup();

        // Must be called after BackButton is added as a direct child named "BackButton".
        ConnectSignals();

        ProcessMode = Visible ? ProcessModeEnum.Inherit : ProcessModeEnum.Disabled;
        if (Visible)
        {
            SwitchTab(0, refreshIfDirty: false);
            RefreshAll();
            _needsRefreshOnShown = false;
        }
    }

    public override void OnSubmenuOpened()
    {
        base.OnSubmenuOpened();
        ProcessMode = ProcessModeEnum.Inherit;
        _globalStatMouseDragging = false;
        _globalStatDirtySave = false;
        if (_shareStatusPill != null && GodotObject.IsInstanceValid(_shareStatusPill))
            _shareStatusPill.Visible = false;
        SubscribeConfig();
        SwitchTab(0, force: true, refreshIfDirty: false);
        RefreshAll();
        _needsRefreshOnShown = false;
    }

    protected override void OnSubmenuShown()
    {
        base.OnSubmenuShown();
        ProcessMode = ProcessModeEnum.Inherit;
        SubscribeConfig();
        SetCardViewportsActive(true);
        if (_needsRefreshOnShown)
        {
            RefreshAll();
            _needsRefreshOnShown = false;
        }
    }

    protected override void OnSubmenuHidden()
    {
        base.OnSubmenuHidden();
        UnsubscribeConfig();
        _globalStatMouseDragging = false;
        FlushGlobalStatDirtySave();
        _tuningPopup?.ClosePopup();
        ClearAllHoverTips();
        ClearAllReticles();
        SetCardViewportsActive(false);
        _needsRefreshOnShown = true;
        ProcessMode = ProcessModeEnum.Disabled;
    }

    public override void OnSubmenuClosed()
    {
        base.OnSubmenuClosed();
        UnsubscribeConfig();
        _globalStatMouseDragging = false;
        _globalStatDirtySave = false;
        _tuningPopup?.ClosePopup();
        ClearAllHoverTips();
        ClearAllReticles();
        SetCardViewportsActive(false);
        ThingsModConfig.Save();
        _needsRefreshOnShown = true;
        ProcessMode = ProcessModeEnum.Disabled;
    }

    public override void _Input(InputEvent @event)
    {
        base._Input(@event);

        if (!Visible || !IsVisibleInTree())
            return;

        if (ThingsModConfig.IsMobileModeEnabled &&
            @event is InputEventMouseButton { ButtonIndex: MouseButton.Left, Pressed: true } &&
            ThingsConfigUiHelpers.PinnedHoverTipOwner is { } pinnedOwner)
        {
            if (!GodotObject.IsInstanceValid(pinnedOwner) ||
                !pinnedOwner.IsInsideTree() ||
                !pinnedOwner.GetGlobalRect().HasPoint(pinnedOwner.GetGlobalMousePosition()))
            {
                ThingsConfigUiHelpers.DismissPinnedHoverTip();
            }
        }
    }

    public override void _ExitTree()
    {
        UnsubscribeConfig();
        _globalStatMouseDragging = false;
        FlushGlobalStatDirtySave();
        ClearAllHoverTips();
        ReturnAllPooledCards();
        base._ExitTree();
    }

    private static bool CanEditGameplay()
        => !MultiplayerConfig.IsActive || (MultiplayerConfig.IsHost && !MultiplayerConfig.IsLocked);

    private void FlushGlobalStatDirtySave()
    {
        if (!_globalStatDirtySave)
            return;
        _globalStatDirtySave = false;
        ThingsModConfig.Save();
    }

    private void SubscribeConfig()
    {
        if (_subscribed)
            return;
        _subscribed = true;
        ThingsModConfig.Changed += OnConfigChanged;
    }

    private void UnsubscribeConfig()
    {
        if (!_subscribed)
            return;
        _subscribed = false;
        ThingsModConfig.Changed -= OnConfigChanged;
    }

    private void OnConfigChanged()
    {
        if (!GodotObject.IsInstanceValid(this) || !IsInsideTree())
            return;

        if (_refreshQueued)
            return;

        _refreshQueued = true;
        Callable.From(RefreshAll).CallDeferred();
    }

    private void RefreshAll()
    {
        _refreshQueued = false;
        if (!GodotObject.IsInstanceValid(this))
            return;

        ThingsSettingsCatalog.InvalidateEventWeightCache();

        if (_summaryLabel != null)
            _summaryLabel.SetTextAutoSize(ThingsSettingsCatalog.BuildSummaryText(ThingsConfigUiHelpers.IsChinese()));

        RefreshMpBanner();

        Array.Fill(_tabDirty, true);
        if (_activeTabIndex >= 0 && _activeTabIndex < _tabRefreshActions.Length)
            RefreshTab(_activeTabIndex);

        if (_resetAllButton != null)
        {
            bool canEditGameplay = CanEditGameplay();
            _resetAllButton.SetEnabled(canEditGameplay);
            _resetAllButton.Modulate = canEditGameplay ? Colors.White : DisabledButtonModulate;
        }

        if (_tuningPopup != null && _tuningPopup.IsOpen)
            _tuningPopup.RefreshFromConfig();

        bool mobileNow = ThingsModConfig.IsMobileModeEnabled;
        if (_lastMobileModeState != mobileNow)
        {
            _lastMobileModeState = mobileNow;
            if (!mobileNow)
                ThingsConfigUiHelpers.DismissPinnedHoverTip();
            RefreshActiveTabScrollLayout();
        }
    }

    private void EnsureTabBuilt(int index)
    {
        if (index < 0 || index >= _tabBuilt.Length || _tabBuilt[index])
            return;

        _tabBuilt[index] = true;
        _tabDirty[index] = true;
        int previous = _buildingTabIndex;
        _buildingTabIndex = index;
        try
        {
            switch (index)
            {
                case 0:
                    BuildTab0General();
                    break;
                case 1:
                    BuildTab1Encounters();
                    break;
                case 2:
                    BuildTab2Items();
                    break;
                case 3:
                    BuildTab3Events();
                    break;
            }
        }
        finally
        {
            _buildingTabIndex = previous;
        }
    }

    private void RefreshTab(int index)
    {
        if (index < 0 || index >= _tabRefreshActions.Length || !_tabBuilt[index])
            return;

        foreach (Action refresh in _tabRefreshActions[index])
        {
            try
            {
                refresh();
            }
            catch (Exception ex)
            {
                Log.Warn($"STS2_Things: settings UI refresh skipped one item: {ex.Message}");
            }
        }

        _tabDirty[index] = false;
    }

    private void RefreshActiveTabScrollLayout()
    {
        if (_activeTabIndex < 0 || _activeTabIndex >= _tabPanels.Count)
            return;

        int tabIndex = _activeTabIndex;
        VBoxContainer activePanel = _tabPanels[tabIndex];
        Callable.From(() =>
        {
            if (!GodotObject.IsInstanceValid(activePanel) || !GodotObject.IsInstanceValid(_scrollContainer))
                return;
            if (_activeTabIndex != tabIndex)
                return;

            activePanel.ResetSize();
            _scrollContainer.SetContent(activePanel, 14f, 24f);
            _scrollContainer.DisableScrollingIfContentFits();
            if (_scrollbar != null && GodotObject.IsInstanceValid(_scrollbar) && !_scrollbar.Visible)
                _scrollContainer.InstantlyScrollToTop();
        }).CallDeferred();
    }

    private void RefreshMpBanner()
    {
        if (_mpBanner == null || _mpBannerLabel == null)
            return;

        if (!MultiplayerConfig.IsActive)
        {
            _mpBanner.Visible = false;
            return;
        }

        _mpBanner.Visible = true;
        if (!MultiplayerConfig.IsHost)
        {
            if (_mpBannerState != 0 && _mpClientBannerStyle != null)
            {
                _mpBanner.AddThemeStyleboxOverride("panel", _mpClientBannerStyle);
                _mpBannerState = 0;
            }
            _mpBannerLabel.SetTextAutoSize(ThingsConfigUiHelpers.Loc(
                "THINGS_CFG_MP_CLIENT_READONLY",
                "多人联机中：当前使用房主的配置快照（仅可查看，不可修改）。退出多人房间后恢复本地设置。",
                "Multiplayer session active: using host configuration snapshot (read-only). Local settings resume after leaving."));
        }
        else if (MultiplayerConfig.IsLocked)
        {
            if (_mpBannerState != 1 && _mpHostLockedBannerStyle != null)
            {
                _mpBanner.AddThemeStyleboxOverride("panel", _mpHostLockedBannerStyle);
                _mpBannerState = 1;
            }
            _mpBannerLabel.SetTextAutoSize(ThingsConfigUiHelpers.Loc(
                "THINGS_CFG_MP_HOST_LOCKED",
                "多人对局进行中（房主）：玩法配置已锁定，仅「模组自定义音乐」仍可即时切换。",
                "Multiplayer run in progress (Host): gameplay settings are locked; only Custom Music can still be toggled."));
        }
        else
        {
            if (_mpBannerState != 2 && _mpHostLobbyBannerStyle != null)
            {
                _mpBanner.AddThemeStyleboxOverride("panel", _mpHostLobbyBannerStyle);
                _mpBannerState = 2;
            }
            _mpBannerLabel.SetTextAutoSize(ThingsConfigUiHelpers.Loc(
                "THINGS_CFG_MP_HOST_LOBBY",
                "多人大厅中（房主）：你的修改会实时同步给所有联机队友，开局后锁定玩法配置。",
                "Multiplayer lobby (Host): your changes sync live to all peers and lock once the run begins."));
        }
    }

    // ==================== Chrome & Layout ====================

    private void BuildBackdrop()
    {
        var baseTint = new ColorRect
        {
            Name = "Backdrop",
            Color = new Color(0.052f, 0.065f, 0.086f, 0.94f),
            MouseFilter = MouseFilterEnum.Stop,
        };
        baseTint.SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
        AddChild(baseTint);

        var sheenGrad = new Gradient();
        sheenGrad.Offsets = [0.0f, 0.35f, 1.0f];
        sheenGrad.Colors =
        [
            new Color(0.14f, 0.20f, 0.27f, 0.32f),
            new Color(0.06f, 0.08f, 0.11f, 0.06f),
            new Color(0.02f, 0.03f, 0.05f, 0.28f),
        ];
        var sheenTex = new GradientTexture2D
        {
            Gradient = sheenGrad,
            FillFrom = new Vector2(0.5f, 0f),
            FillTo = new Vector2(0.5f, 1f),
        };
        var sheen = new TextureRect
        {
            Name = "BackdropSheen",
            Texture = sheenTex,
            ExpandMode = TextureRect.ExpandModeEnum.IgnoreSize,
            StretchMode = TextureRect.StretchModeEnum.Scale,
            MouseFilter = MouseFilterEnum.Ignore,
        };
        sheen.SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
        AddChild(sheen);
    }

    private void BuildHeader()
    {
        var header = new HBoxContainer
        {
            Name = "HeaderBar",
            AnchorLeft = 0.5f,
            AnchorRight = 0.5f,
            AnchorTop = 0f,
            AnchorBottom = 0f,
            OffsetLeft = -ContentWidth * 0.5f,
            OffsetRight = ContentWidth * 0.5f,
            OffsetTop = 18f,
            OffsetBottom = 66f,
            MouseFilter = MouseFilterEnum.Ignore,
        };
        header.AddThemeConstantOverride(ThemeConstants.BoxContainer.Separation, 16);
        AddChild(header);

        MegaLabel titleLabel = ThingsConfigUiHelpers.CreateMegaLabel(
            ThingsConfigUiHelpers.Loc("THINGS_CFG_PAGE_TITLE", "尖塔：琐事 · 模组配置", "STS2: Things · Mod Settings"),
            34,
            StsColors.gold,
            bold: true,
            minFontSize: 22,
            hAlign: HorizontalAlignment.Left,
            outline: true,
            outlineSize: 6,
            spacedBold: true);
        titleLabel.SizeFlagsHorizontal = SizeFlags.ExpandFill;
        titleLabel.CustomMinimumSize = new Vector2(420f, 44f);
        header.AddChild(titleLabel);

        var summaryPill = new PanelContainer
        {
            Name = "SummaryPill",
            MouseFilter = MouseFilterEnum.Ignore,
            SizeFlagsVertical = SizeFlags.ShrinkCenter,
        };
        summaryPill.AddThemeStyleboxOverride(
            "panel",
            ThingsConfigUiHelpers.CreatePanelStyle(
                new Color(0.08f, 0.11f, 0.15f, 0.92f),
                new Color(0.79f, 0.65f, 0.33f, 0.48f),
                borderWidth: 1,
                cornerRadius: 8,
                padH: 14,
                padV: 6));

        _summaryLabel = ThingsConfigUiHelpers.CreateMegaLabel(
            ThingsSettingsCatalog.BuildSummaryText(ThingsConfigUiHelpers.IsChinese()),
            16,
            StsColors.cream,
            bold: false,
            minFontSize: 12,
            hAlign: HorizontalAlignment.Right,
            outline: true,
            outlineSize: 2);
        _summaryLabel.CustomMinimumSize = new Vector2(460f, 24f);
        summaryPill.AddChild(_summaryLabel);
        header.AddChild(summaryPill);
    }

    private void BuildTabBar()
    {
        var tabBar = new HBoxContainer
        {
            Name = "TabBar",
            AnchorLeft = 0.5f,
            AnchorRight = 0.5f,
            AnchorTop = 0f,
            AnchorBottom = 0f,
            OffsetLeft = -560f,
            OffsetRight = 560f,
            OffsetTop = 72f,
            OffsetBottom = 162f,
            Alignment = BoxContainer.AlignmentMode.Center,
            MouseFilter = MouseFilterEnum.Ignore,
        };
        tabBar.AddThemeConstantOverride(ThemeConstants.BoxContainer.Separation, 10);
        AddChild(tabBar);

        (string Key, string Zh, string En)[] tabDefs =
        [
            ("THINGS_CFG_TAB_GENERAL", "常规", "General"),
            ("THINGS_CFG_TAB_ENCOUNTERS", "遭遇", "Encounters"),
            ("THINGS_CFG_TAB_ITEMS", "遗物与药水", "Relics & Potions"),
            ("THINGS_CFG_TAB_EVENTS", "事件", "Events"),
        ];

        PackedScene? tabScene = ResourceLoader.Exists(ThingsConfigUiHelpers.SettingsTabScenePath)
            ? ResourceLoader.Load<PackedScene>(ThingsConfigUiHelpers.SettingsTabScenePath, null, ResourceLoader.CacheMode.Reuse)
            : null;

        for (int i = 0; i < tabDefs.Length; i++)
        {
            int tabIndex = i;
            string labelText = ThingsConfigUiHelpers.Loc(tabDefs[i].Key, tabDefs[i].Zh, tabDefs[i].En);
            NSettingsTab tab;

            if (tabScene != null)
            {
                tab = tabScene.Instantiate<NSettingsTab>(PackedScene.GenEditState.Disabled);
                TextureRect? tabImage = tab.GetNodeOrNull<TextureRect>("TabImage");
                if (tabImage?.Material is ShaderMaterial mat)
                    tabImage.Material = (ShaderMaterial)mat.Duplicate();
            }
            else
            {
                tab = CreateFallbackSettingsTab();
            }

            tab.Name = $"ThingsTab{i}";
            tab.CustomMinimumSize = new Vector2(256f, 88f);
            tab.PivotOffset = new Vector2(128f, 44f);
            tab.FocusMode = FocusModeEnum.All;
            tab.MouseFilter = MouseFilterEnum.Stop;
            if (tab.GetNodeOrNull<Control>("Outline") is { } tabOutline)
                tabOutline.MouseFilter = MouseFilterEnum.Ignore;
            if (tab.GetNodeOrNull<Control>("TabImage") is { } tabImg)
                tabImg.MouseFilter = MouseFilterEnum.Ignore;
            if (tab.GetNodeOrNull<Control>("Label") is { } tabLbl)
                tabLbl.MouseFilter = MouseFilterEnum.Ignore;
            tabBar.AddChild(tab);
            tab.SetLabel(labelText);
            tab.Connect(NClickableControl.SignalName.Released, Callable.From<NClickableControl>(_ => SwitchTab(tabIndex)));
            _tabs.Add(tab);
        }
    }

    private static NSettingsTab CreateFallbackSettingsTab()
    {
        var tab = new NSettingsTab { CustomMinimumSize = new Vector2(256f, 88f) };
        var outline = new TextureRect { Name = "Outline", Visible = false, MouseFilter = MouseFilterEnum.Ignore };
        outline.SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
        var image = new TextureRect
        {
            Name = "TabImage",
            Material = ThingsConfigUiHelpers.CreateHsvMaterial(1f, 1f, 0.9f),
            MouseFilter = MouseFilterEnum.Ignore,
        };
        image.SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
        MegaLabel label = ThingsConfigUiHelpers.CreateMegaLabel("", 28, StsColors.cream, bold: true, minFontSize: 16, hAlign: HorizontalAlignment.Center);
        label.Name = "Label";
        label.SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
        tab.AddChild(outline);
        tab.AddChild(image);
        tab.AddChild(label);
        return tab;
    }

    private void BuildScrollArea()
    {
        _scrollContainer = new NScrollableContainer
        {
            Name = "ScrollContainer",
            MouseFilter = MouseFilterEnum.Pass,
        };
        _scrollContainer.SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);

        // Vanilla settings_screen.tscn 4-stop alpha-fade scroll mask without NSettingsGradientMask script.
        var maskGrad = new Gradient();
        maskGrad.Offsets = [0.0f, 0.03f, 0.975f, 1.0f];
        maskGrad.Colors =
        [
            new Color(1f, 1f, 1f, 0f),
            new Color(1f, 1f, 1f, 1f),
            new Color(1f, 1f, 1f, 1f),
            new Color(1f, 1f, 1f, 0f),
        ];
        var maskTex = new GradientTexture2D
        {
            Gradient = maskGrad,
            FillFrom = new Vector2(0f, 0f),
            FillTo = new Vector2(0f, 1f),
        };

        var mask = new TextureRect
        {
            Name = "Mask",
            Texture = maskTex,
            ExpandMode = TextureRect.ExpandModeEnum.IgnoreSize,
            StretchMode = TextureRect.StretchModeEnum.Scale,
            ClipChildren = ClipChildrenMode.Only,
            AnchorLeft = 0f,
            AnchorRight = 1f,
            AnchorTop = 0f,
            AnchorBottom = 1f,
            OffsetTop = 172f,
            OffsetBottom = -16f,
            MouseFilter = MouseFilterEnum.Ignore,
        };
        _scrollContainer.AddChild(mask);

        var clipper = new Control
        {
            Name = "Clipper",
            ClipContents = true,
            MouseFilter = MouseFilterEnum.Ignore,
        };
        clipper.SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
        mask.AddChild(clipper);

        for (int i = 0; i < 4; i++)
        {
            var panel = new VBoxContainer
            {
                Name = $"TabPanel{i}",
                Visible = false,
                AnchorLeft = 0.5f,
                AnchorRight = 0.5f,
                AnchorTop = 0f,
                AnchorBottom = 0f,
                OffsetLeft = -ContentWidth * 0.5f,
                OffsetRight = ContentWidth * 0.5f,
                CustomMinimumSize = new Vector2(ContentWidth, 0f),
                MouseFilter = MouseFilterEnum.Pass,
            };
            panel.AddThemeConstantOverride(ThemeConstants.BoxContainer.Separation, 16);
            clipper.AddChild(panel);
            _tabPanels.Add(panel);
        }

        // Vanilla NScrollbar child must exist before NScrollableContainer._Ready() runs.
        NScrollbar scrollbar;
        PackedScene? scrollbarScene = ResourceLoader.Exists(ThingsConfigUiHelpers.ScrollbarScenePath)
            ? ResourceLoader.Load<PackedScene>(ThingsConfigUiHelpers.ScrollbarScenePath, null, ResourceLoader.CacheMode.Reuse)
            : null;
        if (scrollbarScene != null)
        {
            scrollbar = scrollbarScene.Instantiate<NScrollbar>(PackedScene.GenEditState.Disabled);
        }
        else
        {
            scrollbar = new NScrollbar();
            var handle = new ColorRect { Name = "Handle", CustomMinimumSize = new Vector2(24f, 48f), Color = StsColors.gold };
            scrollbar.AddChild(handle);
            handle.Owner = scrollbar;
            handle.UniqueNameInOwner = true;
        }

        scrollbar.Name = "Scrollbar";
        scrollbar.CustomMinimumSize = new Vector2(48f, 0f);
        scrollbar.AnchorLeft = 0.5f;
        scrollbar.AnchorRight = 0.5f;
        scrollbar.AnchorTop = 0f;
        scrollbar.AnchorBottom = 1f;
        scrollbar.OffsetLeft = ContentWidth * 0.5f + 28f;
        scrollbar.OffsetRight = ContentWidth * 0.5f + 76f;
        scrollbar.OffsetTop = 192f;
        scrollbar.OffsetBottom = -52f;
        _scrollbar = scrollbar;
        _scrollContainer.AddChild(scrollbar);

        AddChild(_scrollContainer);
        _scrollContainer.DisableScrollingIfContentFits();
    }

    private void BuildBackButton()
    {
        NBackButton backButton;
        PackedScene? backScene = ResourceLoader.Exists(ThingsConfigUiHelpers.BackButtonScenePath)
            ? ResourceLoader.Load<PackedScene>(ThingsConfigUiHelpers.BackButtonScenePath, null, ResourceLoader.CacheMode.Reuse)
            : null;

        if (backScene != null)
        {
            backButton = backScene.Instantiate<NBackButton>(PackedScene.GenEditState.Disabled);
        }
        else
        {
            backButton = new NBackButton();
            backButton.AddChild(new Control { Name = "Outline" });
            backButton.AddChild(new Control { Name = "Image" });
        }

        backButton.Name = "BackButton";
        AddChild(backButton);
    }

    private void BuildTuningPopup()
    {
        _tuningPopup = new NThingsTuningPopup
        {
            Name = "ThingsTuningPopup",
            Visible = false,
        };
        _tuningPopup.SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
        AddChild(_tuningPopup);
    }

    private void SwitchTab(int index, bool force = false, bool refreshIfDirty = true)
    {
        if (index < 0 || index >= _tabPanels.Count)
            return;
        if (!force && index == _activeTabIndex)
            return;

        if (_activeTabIndex == 1 && index != 1)
        {
            _globalStatMouseDragging = false;
            FlushGlobalStatDirtySave();
        }

        EnsureTabBuilt(index);
        if (refreshIfDirty && _tabDirty[index])
            RefreshTab(index);

        ClearAllHoverTips();
        ClearAllReticles();

        for (int i = 0; i < _tabs.Count; i++)
        {
            if (i == index)
                _tabs[i].Select();
            else
                _tabs[i].Deselect();

            _tabPanels[i].Visible = i == index;
        }

        _activeTabIndex = index;
        VBoxContainer activePanel = _tabPanels[index];
        activePanel.ResetSize();
        _scrollContainer.SetContent(activePanel, 14f, 24f);
        _scrollContainer.DisableScrollingIfContentFits();
        _scrollContainer.InstantlyScrollToTop();

        Callable.From(() =>
        {
            if (!GodotObject.IsInstanceValid(activePanel) || !GodotObject.IsInstanceValid(_scrollContainer))
                return;
            activePanel.ResetSize();
            if (_activeTabIndex == index)
            {
                _scrollContainer.SetContent(activePanel, 14f, 24f);
                _scrollContainer.DisableScrollingIfContentFits();
            }
        }).CallDeferred();
    }

    // ==================== Tab 0: General ====================

    private void BuildTab0General()
    {
        VBoxContainer panel = _tabPanels[0];
        panel.AddThemeConstantOverride(ThemeConstants.BoxContainer.Separation, 10);

        // Multiplayer status banner (auto-hidden in singleplayer)
        _mpBanner = new PanelContainer
        {
            Name = "MultiplayerStatusBanner",
            Visible = false,
            MouseFilter = MouseFilterEnum.Ignore,
        };
        _mpBannerLabel = ThingsConfigUiHelpers.CreateMegaLabel(
            "",
            18,
            StsColors.cream,
            bold: false,
            minFontSize: 13,
            hAlign: HorizontalAlignment.Left,
            outline: true,
            outlineSize: 2);
        _mpBannerLabel.CustomMinimumSize = new Vector2(ContentWidth - 40f, 26f);
        _mpBanner.AddChild(_mpBannerLabel);
        panel.AddChild(_mpBanner);

        // Mobile-only touch operation hint banner (100% hidden when Mobile Mode is OFF)
        PanelContainer systemMobileHint = CreateHintBanner("", out MegaLabel systemMobileHintLabel);
        systemMobileHint.Name = "SystemMobileHintBanner";
        systemMobileHint.Visible = ThingsModConfig.IsMobileModeEnabled;
        panel.AddChild(systemMobileHint);
        _refreshActions.Add(() =>
        {
            bool mobile = ThingsModConfig.IsMobileModeEnabled;
            systemMobileHint.Visible = mobile;
            if (mobile)
            {
                systemMobileHintLabel.SetTextAutoSize(ThingsConfigUiHelpers.Loc(
                    "THINGS_CFG_HINT_SYSTEM_MOBILE",
                    "手机模式：轻触条目文字可查看完整说明，轻触右侧勾选框切换开关 · 长按下方卡牌可查看牌面详情",
                    "Mobile Mode: Tap row text for details, tap the right tickbox to toggle · Long-press cards below to inspect full tooltips"));
            }
        });

        panel.AddChild(BuildQuickActionsAndShareCard());

        // System switches section
        panel.AddChild(CreateSectionHeader(
            ThingsConfigUiHelpers.Loc("THINGS_CFG_SEC_SYSTEM", "系统与玩法规则", "System & Gameplay"),
            out _));

        var systemRowsBox = new VBoxContainer { MouseFilter = MouseFilterEnum.Pass };
        systemRowsBox.AddThemeConstantOverride(ThemeConstants.BoxContainer.Separation, 4);
        panel.AddChild(systemRowsBox);

        (string Key, string TitleKey, string ZhTitle, string EnTitle, string? DescKey, string ZhDesc, string EnDesc)[] systemRows =
        [
            (
                ThingsModConfig.FeatureCustomBgmEnabled,
                "STS2_THINGS-FEATURE_CUSTOM_BGM_ENABLED.title",
                "启用模组自定义音乐",
                "Enable Custom Mod Music",
                "STS2_THINGS-FEATURE_CUSTOM_BGM_ENABLED.hover.desc",
                "关闭后恢复原版音乐，保留战斗音效。可在战斗中即时切换。",
                "Disabling restores vanilla music while keeping combat SFX. Can be toggled mid-run."
            ),
            (
                ThingsModConfig.ActDepthsEnabled,
                "STS2_THINGS-ACT_DEPTHS_ENABLED.title",
                "启用第二幕：深处",
                "Enable Act 2: The Depths",
                "STS2_THINGS-ACT_DEPTHS_ENABLED.hover.desc",
                "关闭后，第二幕不再随机进入「深处」（并自动取消「必定遇到深处」与防连歪保底），不影响既有存档。新开局生效。",
                "Disabling prevents Act 2 from rolling The Depths (and clears Guaranteed Depths / anti-streak pity). Existing saves are unaffected. Applies to new runs."
            ),
            (
                ThingsModConfig.FeatureGuaranteedDepthsEnabled,
                "STS2_THINGS-FEATURE_GUARANTEED_DEPTHS_ENABLED.title",
                "必定遇到深处（第二幕）",
                "Guaranteed Act 2: The Depths",
                "STS2_THINGS-FEATURE_GUARANTEED_DEPTHS_ENABLED.hover.desc",
                "开启后，第二幕固定为「深处」，不再与「巢穴」随机抽取（自动开启「启用第二幕：深处」）。新开局生效。",
                "Act 2 is always The Depths instead of rolling against The Hive (automatically enables The Depths). Applies to new runs."
            ),
            (
                ThingsModConfig.ActJourneyEnabled,
                "STS2_THINGS-ACT_JOURNEY_ENABLED.title",
                "启用第三幕：征程",
                "Enable Act 3: The Journey",
                "STS2_THINGS-ACT_JOURNEY_ENABLED.hover.desc",
                "关闭后，第三幕不再随机进入「征程」（并自动取消「必定遇到征程」），不影响既有存档。新开局生效。",
                "Disabling prevents Act 3 from rolling The Journey (and clears Guaranteed Journey). Existing saves are unaffected. Applies to new runs."
            ),
            (
                ThingsModConfig.FeatureGuaranteedJourneyEnabled,
                "STS2_THINGS-FEATURE_GUARANTEED_JOURNEY_ENABLED.title",
                "必定遇到征程（第三幕）",
                "Guaranteed Act 3: The Journey",
                "STS2_THINGS-FEATURE_GUARANTEED_JOURNEY_ENABLED.hover.desc",
                "开启后，第三幕固定为「征程」，不再与「荣耀」随机抽取（自动开启「启用第三幕：征程」）。新开局生效。",
                "Act 3 is always The Journey instead of rolling against Glory (automatically enables The Journey). Applies to new runs."
            ),
            (
                ThingsModConfig.BossOnlyModBosses,
                "STS2_THINGS-BOSS_ONLY_MOD_BOSSES.title",
                "仅出现本模组 Boss（对应地图）",
                "Mod Bosses Only (Supported Acts)",
                "STS2_THINGS-BOSS_ONLY_MOD_BOSSES.hover.desc",
                "在对应地图只抽取已启用的本模组 Boss；无可用项时自动回退原版 Boss 池。",
                "Only rolls enabled STS2_Things bosses in supported acts; falls back to vanilla if none enabled."
            ),
            (
                ThingsModConfig.FeatureMerchantBargainEnabled,
                "STS2_THINGS-FEATURE_MERCHANT_BARGAIN_ENABLED.title",
                "商人猜拳（讨价还价）",
                "Merchant Rock-Paper-Scissors Bargain",
                "STS2_THINGS-FEATURE_MERCHANT_BARGAIN_ENABLED.hover.desc",
                "开启后，在商店可与商人进行猜拳讨价还价。",
                "Enables rock-paper-scissors bargaining with the Merchant."
            ),
            (
                ThingsModConfig.FeatureCrossroadsEnabled,
                "STS2_THINGS-FEATURE_CROSSROADS_ENABLED.title",
                "地图金币横路（付费捷径）",
                "Toll Crossroads (Map Side Paths)",
                "STS2_THINGS-FEATURE_CROSSROADS_ENABLED.hover.desc",
                "开启后，每幕地图会生成少量上锁的同层横路，抵达任一端可付费开通（第一至三幕 50 / 75 / 100 金币；新开局生效，不影响既有存档）。",
                "Spawns a few locked lateral shortcuts per act unlockable with Gold (50 / 75 / 100 in Acts 1 / 2 / 3). Applies to new runs; existing saves keep their ledger."
            ),
            (
                ThingsModConfig.FeatureJourneyCombatPropsEnabled,
                "STS2_THINGS-FEATURE_JOURNEY_COMBAT_PROPS_ENABLED.title",
                "征程战场可破坏物件与拾取物",
                "Journey Destructible Combat Props",
                "STS2_THINGS-FEATURE_JOURNEY_COMBAT_PROPS_ENABLED.hover.desc",
                "开启后，第三幕「征程」战斗背景会出现可攻击破坏的物件，击破后掉落金币、药水或临时补给。",
                "Spawns attackable background props during Act 3 (The Journey) combats that drop gold, potions, or temporary pickups when broken."
            ),
            (
                ThingsModConfig.FeatureDefensiveEngineGuardsEnabled,
                "STS2_THINGS-FEATURE_DEFENSIVE_ENGINE_GUARDS_ENABLED.title",
                "防御性 UI 与生命周期防崩保护",
                "Defensive UI & Lifecycle Guards",
                "STS2_THINGS-FEATURE_DEFENSIVE_ENGINE_GUARDS_ENABLED.hover.desc",
                "防护悬停提示越界裁剪、对象池卡面残留与战斗退出竞态异常，不改变玩法规则。",
                "Protects against tooltip clipping, pooled card residue, and combat-exit races without altering gameplay."
            ),
            (
                ThingsModConfig.FeatureMobileModeEnabled,
                "STS2_THINGS-FEATURE_MOBILE_MODE_ENABLED.title",
                "手机模式（触屏适配）",
                "Mobile Mode (Touchscreen Adaptation)",
                "STS2_THINGS-FEATURE_MOBILE_MODE_ENABLED.hover.desc",
                "开启后为触屏端优化配置页与事件小游戏：显示独立「调参」按钮、支持长按查看说明或调参，并为键鼠小游戏提供触屏按键。",
                "Adapts mod settings and minigames for touchscreens: shows dedicated Tune buttons, enables long-press for tooltips/tuning, and adds touch buttons to keyboard/mouse minigames."
            ),
            (
                ThingsModConfig.FeatureLowPerfModeEnabled,
                "STS2_THINGS-FEATURE_LOW_PERF_MODE_ENABLED.title",
                "低性能模式（第三幕画质节能 · 默认开启）",
                "Low-Performance Mode (Act 3 · On by Default)",
                "STS2_THINGS-FEATURE_LOW_PERF_MODE_ENABLED.hover.desc",
                "默认开启，确保各类显卡都能流畅运行。在第三幕「征程」中采用轻量着色器、按需懒加载舞台与贴图、精简环境粒子数量且零全屏后缓冲拷贝；同时完整保留全部原画、PC 端想象之兽全部 8 形态死亡回放（移动端保留本局已遇形态）、无后缓冲拷贝的 CRT 显示器边框与响应消磁环、休整室暖光微颤以及真透明燃蚀烧洞。高配 PC 玩家可在局内随时关闭，以启用完整桌面着色器、CRT 桶形曲面畸变与屏幕空间热浪折射。仅保存在本地，不影响联机同步。",
                "Enabled by default for smooth framerate on all GPUs. Uses lightweight shaders, lazy stage and texture loading, reduced particle counts, and zero full-screen backbuffer copies across Act 3 (The Journey), while preserving all original artwork, the full 8-form Beast of Imagination death flashback on PC (visited forms on mobile), the CRT monitor bezel and reactive degauss ring without backbuffer copy, rest-site warm shimmer, and true transparent Smoldering burn holes. Players on high-end PCs can turn this off anytime mid-run for full desktop shaders, curved barrel CRT distortion, and screen-space heat-haze refraction. Local-only; never affects multiplayer sync."
            ),
        ];

        for (int i = 0; i < systemRows.Length; i++)
        {
            var def = systemRows[i];
            if (i > 0)
                systemRowsBox.AddChild(ThingsConfigUiHelpers.CreateDivider(2f));

            string title = ThingsConfigUiHelpers.Loc(def.TitleKey, def.ZhTitle, def.EnTitle);
            string desc = def.DescKey != null
                ? ThingsConfigUiHelpers.Loc(def.DescKey, def.ZhDesc, def.EnDesc)
                : (ThingsConfigUiHelpers.IsChinese() ? def.ZhDesc : def.EnDesc);
            LocString titleLoc = new(ThingsConfigUiHelpers.SettingsUiTable, def.TitleKey);
            systemRowsBox.AddChild(CreateSystemToggleRow(def.Key, title, titleLoc, desc));
        }

        // Cards section with master tickbox + wrapped frameless NCardLibrary-style cards
        var cardsHeaderRow = new HBoxContainer { MouseFilter = MouseFilterEnum.Pass };
        cardsHeaderRow.AddThemeConstantOverride(ThemeConstants.BoxContainer.Separation, 12);

        MegaLabel cardsSecTitle = ThingsConfigUiHelpers.CreateMegaLabel(
            ThingsConfigUiHelpers.Loc("THINGS_CFG_SEC_CARDS", "模组卡牌", "Mod Cards"),
            24,
            StsColors.gold,
            bold: true,
            minFontSize: 18);
        cardsSecTitle.CustomMinimumSize = new Vector2(180f, 44f);
        cardsHeaderRow.AddChild(cardsSecTitle);

        MegaLabel cardsCountLabel = ThingsConfigUiHelpers.CreateMegaLabel(
            "",
            18,
            DimSubText,
            bold: false,
            minFontSize: 13);
        cardsCountLabel.CustomMinimumSize = new Vector2(110f, 44f);
        cardsHeaderRow.AddChild(cardsCountLabel);

        var cardsSpacer = new Control { SizeFlagsHorizontal = SizeFlags.ExpandFill, MouseFilter = MouseFilterEnum.Ignore };
        cardsHeaderRow.AddChild(cardsSpacer);

        MegaLabel cardsMasterLabel = ThingsConfigUiHelpers.CreateMegaLabel(
            ThingsConfigUiHelpers.Loc("STS2_THINGS-CARDS_ENABLED.title", "启用模组自制卡牌", "Enable Mod Cards"),
            20,
            StsColors.cream,
            bold: false,
            minFontSize: 14,
            hAlign: HorizontalAlignment.Right);
        cardsMasterLabel.CustomMinimumSize = new Vector2(240f, 44f);
        cardsHeaderRow.AddChild(cardsMasterLabel);

        NTickbox cardsMasterTickbox = ThingsConfigUiHelpers.CreateVanillaTickbox(
            ThingsModConfig.IsEnabled(ThingsModConfig.CardsEnabled),
            ticked =>
            {
                ThingsConfigUiHelpers.DismissPinnedHoverTip();
                if (!ThingsModConfig.CanEdit(ThingsModConfig.CardsEnabled))
                    return;
                ThingsModConfig.SetValue(ThingsModConfig.CardsEnabled, ticked);
                ThingsModConfig.Save();
            },
            out Action<bool> setCardsMasterSilent);
        cardsHeaderRow.AddChild(cardsMasterTickbox);
        LocString cardsMasterTitleLoc = new(ThingsConfigUiHelpers.SettingsUiTable, "STS2_THINGS-CARDS_ENABLED.title");
        string cardsMasterDesc = ThingsConfigUiHelpers.Loc(
            "STS2_THINGS-CARDS_ENABLED.hover.desc",
            "关闭后，所有本模组自制卡牌不再出现在奖励、商店、变化或随机生成池中。",
            "Disabling removes all STS2_Things cards from rewards, shops, transforms, and random pools.");
        AttachMasterHoverTip(cardsMasterTickbox, cardsMasterTitleLoc, cardsMasterDesc);
        _hoverTipOwners.Add(cardsMasterLabel);
        AttachMobileTapHoverTip(cardsMasterLabel, cardsMasterLabel, cardsMasterTitleLoc, cardsMasterDesc);

        var cardsHeaderWrap = new VBoxContainer { MouseFilter = MouseFilterEnum.Pass };
        cardsHeaderWrap.AddThemeConstantOverride(ThemeConstants.BoxContainer.Separation, 6);
        cardsHeaderWrap.AddChild(cardsHeaderRow);
        cardsHeaderWrap.AddChild(ThingsConfigUiHelpers.CreateFeatheredGoldDivider(4f));
        panel.AddChild(cardsHeaderWrap);

        var cardsRowMargin = new MarginContainer { MouseFilter = MouseFilterEnum.Pass };
        cardsRowMargin.AddThemeConstantOverride(ThemeConstants.MarginContainer.MarginTop, 2);
        cardsRowMargin.AddThemeConstantOverride(ThemeConstants.MarginContainer.MarginBottom, 2);
        panel.AddChild(cardsRowMargin);

        var cardsRows = new VBoxContainer
        {
            Name = "CardsRows",
            MouseFilter = MouseFilterEnum.Pass,
        };
        cardsRows.AddThemeConstantOverride(ThemeConstants.BoxContainer.Separation, 20);
        cardsRowMargin.AddChild(cardsRows);

        int cardRowIndex = 0;
        foreach (CardConfigItem[] chunk in ThingsSettingsCatalog.Cards.Chunk(CardsPerRow))
        {
            var cardsRow = new HBoxContainer
            {
                Name = cardRowIndex == 0 ? "CardsRow" : $"CardsRow{cardRowIndex}",
                Alignment = BoxContainer.AlignmentMode.Center,
                MouseFilter = MouseFilterEnum.Pass,
            };
            cardsRow.AddThemeConstantOverride(ThemeConstants.BoxContainer.Separation, 22);
            cardsRows.AddChild(cardsRow);

            foreach (CardConfigItem cardItem in chunk)
                cardsRow.AddChild(CreateCardTile(cardItem));

            cardRowIndex++;
        }

        _refreshActions.Add(() =>
        {
            bool masterOn = ThingsModConfig.IsEnabled(ThingsModConfig.CardsEnabled);
            bool canEdit = ThingsModConfig.CanEdit(ThingsModConfig.CardsEnabled);
            setCardsMasterSilent(masterOn);
            cardsMasterTickbox.SetEnabled(canEdit);
            cardsMasterLabel.Modulate = canEdit ? Colors.White : MutedText;
            int enabledCount = masterOn
                ? ThingsSettingsCatalog.Cards.Count(c => ThingsModConfig.IsEnabled(c.EnabledKey))
                : 0;
            cardsCountLabel.SetTextAutoSize($"{enabledCount} / {ThingsSettingsCatalog.Cards.Count}");
        });

        // Reset All footer row
        panel.AddChild(ThingsConfigUiHelpers.CreateFeatheredGoldDivider(4f));

        var resetRow = new HBoxContainer { Name = "ResetAllRow", MouseFilter = MouseFilterEnum.Pass };
        resetRow.AddThemeConstantOverride(ThemeConstants.BoxContainer.Separation, 12);

        MegaRichTextLabel resetHint = ThingsConfigUiHelpers.CreateMegaRichText(
            ThingsConfigUiHelpers.IsChinese()
                ? "重置将把所有开关、权重与数值倍率恢复为默认值。"
                : "Resets all toggles, spawn weights, and stat multipliers back to defaults.",
            18,
            DimSubText);
        resetHint.SizeFlagsHorizontal = SizeFlags.ExpandFill;
        resetRow.AddChild(resetHint);

        _resetAllButton = ThingsConfigUiHelpers.CreateVanillaRibbonButton(
            ThingsConfigUiHelpers.Loc("THINGS_CFG_RESET_ALL", "恢复全部默认", "Reset All Defaults"),
            240f,
            54f,
            0.44f,
            0.92f,
            1.02f,
            () => TaskHelper.RunSafely(ConfirmAndResetAllAsync()));
        _resetAllButton.SizeFlagsHorizontal = SizeFlags.ShrinkEnd;
        resetRow.AddChild(_resetAllButton);
        panel.AddChild(resetRow);
    }

    private PanelContainer BuildQuickActionsAndShareCard()
    {
        var card = new PanelContainer
        {
            Name = "QuickActionsAndShareCard",
            MouseFilter = MouseFilterEnum.Pass,
        };
        if (_featureCardStyle != null)
            card.AddThemeStyleboxOverride("panel", _featureCardStyle);

        var cardVBox = new VBoxContainer
        {
            Name = "QuickActionsContent",
            MouseFilter = MouseFilterEnum.Pass,
        };
        cardVBox.AddThemeConstantOverride(ThemeConstants.BoxContainer.Separation, 12);
        card.AddChild(cardVBox);

        // ---- Section A: Config Share Code ----
        var shareSection = new VBoxContainer
        {
            Name = "ConfigShareSection",
            MouseFilter = MouseFilterEnum.Pass,
        };
        shareSection.AddThemeConstantOverride(ThemeConstants.BoxContainer.Separation, 8);
        cardVBox.AddChild(shareSection);

        var shareTopRow = new HBoxContainer
        {
            Name = "ShareHeaderRow",
            MouseFilter = MouseFilterEnum.Ignore,
        };
        shareTopRow.AddThemeConstantOverride(ThemeConstants.BoxContainer.Separation, 10);
        shareSection.AddChild(shareTopRow);

        MegaLabel shareTitleLabel = ThingsConfigUiHelpers.CreateMegaLabel(
            ThingsConfigUiHelpers.Loc("THINGS_CFG_SHARE_TITLE", "配置共享码", "Config Share Code"),
            20,
            StsColors.gold,
            bold: true,
            minFontSize: 16,
            hAlign: HorizontalAlignment.Left,
            outline: true,
            outlineSize: 4);
        shareTitleLabel.AutoSizeEnabled = false;
        shareTopRow.AddChild(shareTitleLabel);

        MegaLabel shareSubtitleLabel = ThingsConfigUiHelpers.CreateMegaLabel(
            ThingsConfigUiHelpers.Loc(
                "THINGS_CFG_SHARE_SUBTITLE",
                "仅共享玩法与内容设置，不覆盖手机/低性能模式",
                "Shares gameplay & content settings only; keeps local Mobile & Low-Perf modes"),
            15,
            DimSubText,
            bold: false,
            minFontSize: 11,
            hAlign: HorizontalAlignment.Left,
            outline: true,
            outlineSize: 2);
        shareSubtitleLabel.SizeFlagsHorizontal = SizeFlags.ExpandFill;
        shareSubtitleLabel.CustomMinimumSize = new Vector2(220f, 24f);
        shareTopRow.AddChild(shareSubtitleLabel);

        _shareStatusPill = ThingsConfigUiHelpers.CreateBadgePill(
            "",
            new Color(0.08f, 0.25f, 0.18f, 0.94f),
            SuccessPillText,
            13,
            out _shareStatusLabel);
        _shareStatusPill.Name = "ShareStatusPill";
        _shareStatusPill.SizeFlagsHorizontal = SizeFlags.ShrinkEnd;
        _shareStatusPill.SizeFlagsVertical = SizeFlags.ShrinkCenter;
        _shareStatusPill.Visible = false;
        shareTopRow.AddChild(_shareStatusPill);

        var shareControlRow = new HBoxContainer
        {
            Name = "ShareControlRow",
            MouseFilter = MouseFilterEnum.Pass,
        };
        shareControlRow.AddThemeConstantOverride(ThemeConstants.BoxContainer.Separation, 12);
        shareSection.AddChild(shareControlRow);

        _shareCodeInput = ThingsConfigUiHelpers.CreateStyledLineEdit(
            ThingsConfigUiHelpers.Loc(
                "THINGS_CFG_SHARE_PLACEHOLDER",
                "粘贴 THINGS1:... 配置码后点击导入，或点击「生成配置码」导出",
                "Paste a THINGS1:... code to import, or click Copy Code to export"),
            minWidth: 300f,
            height: 46f,
            out NSelectionReticle? shareInputReticle);
        _shareCodeInput.Name = "ShareCodeInput";
        _shareCodeInput.SizeFlagsHorizontal = SizeFlags.ExpandFill;
        RegisterReticle(shareInputReticle);
        _shareCodeInput.TextSubmitted += _ =>
        {
            if (CanEditGameplay())
                OnShareImportPressed();
        };
        shareControlRow.AddChild(_shareCodeInput);

        _shareExportButton = ThingsConfigUiHelpers.CreateVanillaRibbonButton(
            ThingsConfigUiHelpers.Loc("THINGS_CFG_SHARE_EXPORT", "生成配置码", "Copy Code"),
            width: 172f,
            height: 48f,
            hue: 1.0f,
            saturation: 0.88f,
            value: 0.98f,
            onPressed: OnShareExportPressed);
        _shareExportButton.Name = "ShareExportButton";
        RegisterReticle(_shareExportButton.GetNodeOrNull<NSelectionReticle>("SelectionReticle"));
        shareControlRow.AddChild(_shareExportButton);

        _shareImportButton = ThingsConfigUiHelpers.CreateVanillaRibbonButton(
            ThingsConfigUiHelpers.Loc("THINGS_CFG_SHARE_IMPORT", "导入配置", "Import"),
            width: 172f,
            height: 48f,
            hue: 0.62f,
            saturation: 1.05f,
            value: 1.02f,
            onPressed: OnShareImportPressed);
        _shareImportButton.Name = "ShareImportButton";
        RegisterReticle(_shareImportButton.GetNodeOrNull<NSelectionReticle>("SelectionReticle"));
        shareControlRow.AddChild(_shareImportButton);

        // ---- Thin feathered divider ----
        cardVBox.AddChild(ThingsConfigUiHelpers.CreateFeatheredGoldDivider(2f));

        // ---- Section B: One-Click Toggle All Mod Content ----
        var bulkRow = new HBoxContainer
        {
            Name = "BulkToggleRow",
            MouseFilter = MouseFilterEnum.Pass,
        };
        bulkRow.AddThemeConstantOverride(ThemeConstants.BoxContainer.Separation, 12);
        cardVBox.AddChild(bulkRow);

        var bulkLeftCol = new VBoxContainer
        {
            SizeFlagsHorizontal = SizeFlags.ExpandFill,
            SizeFlagsVertical = SizeFlags.ShrinkCenter,
            MouseFilter = MouseFilterEnum.Ignore,
        };
        bulkLeftCol.AddThemeConstantOverride(ThemeConstants.BoxContainer.Separation, 4);
        bulkRow.AddChild(bulkLeftCol);

        var bulkTitleRow = new HBoxContainer { MouseFilter = MouseFilterEnum.Ignore };
        bulkTitleRow.AddThemeConstantOverride(ThemeConstants.BoxContainer.Separation, 10);
        bulkLeftCol.AddChild(bulkTitleRow);

        MegaLabel bulkTitleLabel = ThingsConfigUiHelpers.CreateMegaLabel(
            ThingsConfigUiHelpers.Loc("THINGS_CFG_BULK_TOGGLE_TITLE", "一键开关全内容", "Toggle All Content"),
            20,
            StsColors.gold,
            bold: true,
            minFontSize: 16,
            hAlign: HorizontalAlignment.Left,
            outline: true,
            outlineSize: 4);
        bulkTitleLabel.AutoSizeEnabled = false;
        bulkTitleRow.AddChild(bulkTitleLabel);

        _bulkToggleCountPill = ThingsConfigUiHelpers.CreateBadgePill(
            "",
            new Color(0.08f, 0.25f, 0.18f, 0.94f),
            SuccessPillText,
            13,
            out _bulkToggleCountLabel);
        _bulkToggleCountPill.Name = "BulkToggleCountPill";
        bulkTitleRow.AddChild(_bulkToggleCountPill);

        MegaRichTextLabel bulkHintLabel = ThingsConfigUiHelpers.CreateMegaRichText(
            ThingsConfigUiHelpers.Loc(
                "THINGS_CFG_BULK_TOGGLE_HINT",
                "一键开启或关闭全部章节、Boss、遭遇、事件、卡牌、药水、遗物及扩展玩法，保留权重、倍率与本地模式",
                "Enable or disable all mod acts, bosses, encounters, events, cards, potions, relics, and extra systems while keeping weights, stat scales, and local modes."),
            15,
            DimSubText,
            minFontSize: 12);
        bulkHintLabel.AutowrapMode = TextServer.AutowrapMode.WordSmart;
        bulkHintLabel.SizeFlagsHorizontal = SizeFlags.ExpandFill;
        bulkLeftCol.AddChild(bulkHintLabel);

        var bulkBtnRow = new HBoxContainer
        {
            Name = "BulkToggleButtons",
            SizeFlagsHorizontal = SizeFlags.ShrinkEnd,
            SizeFlagsVertical = SizeFlags.ShrinkCenter,
            MouseFilter = MouseFilterEnum.Pass,
        };
        bulkBtnRow.AddThemeConstantOverride(ThemeConstants.BoxContainer.Separation, 10);
        bulkRow.AddChild(bulkBtnRow);

        _enableAllContentButton = ThingsConfigUiHelpers.CreateVanillaRibbonButton(
            ThingsConfigUiHelpers.Loc("THINGS_CFG_BULK_ENABLE_ALL", "一键全开", "Enable All"),
            width: 148f,
            height: 48f,
            hue: 0.84f,
            saturation: 1.15f,
            value: 0.95f,
            onPressed: () => OnBulkToggleAllPressed(true));
        _enableAllContentButton.Name = "EnableAllContentButton";
        RegisterReticle(_enableAllContentButton.GetNodeOrNull<NSelectionReticle>("SelectionReticle"));
        bulkBtnRow.AddChild(_enableAllContentButton);

        _disableAllContentButton = ThingsConfigUiHelpers.CreateVanillaRibbonButton(
            ThingsConfigUiHelpers.Loc("THINGS_CFG_BULK_DISABLE_ALL", "一键全关", "Disable All"),
            width: 148f,
            height: 48f,
            hue: 0.44f,
            saturation: 0.90f,
            value: 0.96f,
            onPressed: () => OnBulkToggleAllPressed(false));
        _disableAllContentButton.Name = "DisableAllContentButton";
        RegisterReticle(_disableAllContentButton.GetNodeOrNull<NSelectionReticle>("SelectionReticle"));
        bulkBtnRow.AddChild(_disableAllContentButton);

        _refreshActions.Add(RefreshQuickActionsAndShareCard);
        return card;
    }

    private void RefreshQuickActionsAndShareCard()
    {
        bool canEdit = CanEditGameplay();
        bool mobile = ThingsModConfig.IsMobileModeEnabled;

        if (_shareCodeInput != null && GodotObject.IsInstanceValid(_shareCodeInput))
        {
            _shareCodeInput.Editable = canEdit;
            _shareCodeInput.CustomMinimumSize = new Vector2(300f, mobile ? 50f : 46f);
        }

        if (_shareExportButton != null && GodotObject.IsInstanceValid(_shareExportButton))
        {
            _shareExportButton.SetEnabled(true);
            _shareExportButton.Modulate = Colors.White;
        }

        if (_shareImportButton != null && GodotObject.IsInstanceValid(_shareImportButton))
        {
            _shareImportButton.SetEnabled(canEdit);
            _shareImportButton.Modulate = canEdit ? Colors.White : DisabledButtonModulate;
            if (!canEdit)
                _shareImportButton.GetNodeOrNull<NSelectionReticle>("SelectionReticle")?.OnDeselect();
        }

        (int enabledCount, int totalCount) = ThingsModConfig.GetAllModContentToggleState();

        if (_bulkToggleCountPill != null && GodotObject.IsInstanceValid(_bulkToggleCountPill) &&
            _bulkToggleCountLabel != null && GodotObject.IsInstanceValid(_bulkToggleCountLabel))
        {
            _bulkToggleCountLabel.Text = ThingsConfigUiHelpers.LocFormatted(
                "THINGS_CFG_BULK_COUNT",
                "已开启 {0} / {1}",
                "{0} / {1} On",
                enabledCount.ToString(CultureInfo.InvariantCulture),
                totalCount.ToString(CultureInfo.InvariantCulture));

            StyleBoxFlat? pillStyle;
            Color textColor;
            if (totalCount > 0 && enabledCount >= totalCount)
            {
                pillStyle = _statusSuccessPillStyle;
                textColor = SuccessPillText;
            }
            else if (enabledCount <= 0)
            {
                pillStyle = _statusErrorPillStyle;
                textColor = OffPillText;
            }
            else
            {
                pillStyle = _statusGoldPillStyle;
                textColor = StsColors.gold;
            }

            if (pillStyle != null)
                _bulkToggleCountPill.AddThemeStyleboxOverride("panel", pillStyle);
            _bulkToggleCountLabel.AddThemeColorOverride(ThemeConstants.Label.FontColor, textColor);
        }

        bool canEnableAll = canEdit && enabledCount < totalCount;
        if (_enableAllContentButton != null && GodotObject.IsInstanceValid(_enableAllContentButton))
        {
            _enableAllContentButton.SetEnabled(canEnableAll);
            _enableAllContentButton.Modulate = canEnableAll ? Colors.White : DisabledButtonModulate;
            if (!canEnableAll)
                _enableAllContentButton.GetNodeOrNull<NSelectionReticle>("SelectionReticle")?.OnDeselect();
        }

        bool canDisableAll = canEdit && enabledCount > 0;
        if (_disableAllContentButton != null && GodotObject.IsInstanceValid(_disableAllContentButton))
        {
            _disableAllContentButton.SetEnabled(canDisableAll);
            _disableAllContentButton.Modulate = canDisableAll ? Colors.White : DisabledButtonModulate;
            if (!canDisableAll)
                _disableAllContentButton.GetNodeOrNull<NSelectionReticle>("SelectionReticle")?.OnDeselect();
        }
    }

    private void SetShareStatus(string text, StyleBoxFlat? style, Color textColor)
    {
        if (_shareStatusPill == null || !GodotObject.IsInstanceValid(_shareStatusPill) ||
            _shareStatusLabel == null || !GodotObject.IsInstanceValid(_shareStatusLabel))
        {
            return;
        }

        _shareStatusLabel.Text = text;
        _shareStatusLabel.AddThemeColorOverride(ThemeConstants.Label.FontColor, textColor);
        if (style != null)
            _shareStatusPill.AddThemeStyleboxOverride("panel", style);
        _shareStatusPill.Visible = true;
    }

    private void OnShareExportPressed()
    {
        ThingsConfigUiHelpers.DismissPinnedHoverTip();
        string code = ThingsConfigShareCode.ExportCurrent();
        _lastExportedShareCode = code;

        if (_shareCodeInput != null && GodotObject.IsInstanceValid(_shareCodeInput))
        {
            _shareCodeInput.Text = code;
            if (_shareCodeInput.IsInsideTree())
                _shareCodeInput.SelectAll();
        }

        bool copied = ThingsConfigUiHelpers.TrySetClipboard(code);
        ThingsConfigUiHelpers.PlayUiClick();

        if (copied)
        {
            SetShareStatus(
                ThingsConfigUiHelpers.Loc("THINGS_CFG_SHARE_STATUS_COPIED", "已生成并复制", "Copied to Clipboard"),
                _statusSuccessPillStyle,
                SuccessPillText);
        }
        else
        {
            SetShareStatus(
                ThingsConfigUiHelpers.Loc("THINGS_CFG_SHARE_STATUS_GENERATED", "已生成配置码", "Code Generated"),
                _statusGoldPillStyle,
                StsColors.gold);
        }
    }

    private void OnShareImportPressed()
    {
        ThingsConfigUiHelpers.DismissPinnedHoverTip();
        if (!CanEditGameplay())
        {
            SetShareStatus(
                ThingsConfigUiHelpers.Loc("THINGS_CFG_SHARE_ERR_MP_LOCKED", "多人联机中不可导入配置", "Cannot import during locked multiplayer"),
                _statusErrorPillStyle,
                OffPillText);
            return;
        }

        string raw = _shareCodeInput != null && GodotObject.IsInstanceValid(_shareCodeInput)
            ? (_shareCodeInput.Text ?? string.Empty).Trim()
            : string.Empty;

        bool shouldTryClipboard = string.IsNullOrEmpty(raw) ||
            (!string.IsNullOrEmpty(_lastExportedShareCode) &&
             string.Equals(raw, _lastExportedShareCode, StringComparison.Ordinal));

        if (shouldTryClipboard)
        {
            string? clip = ThingsConfigUiHelpers.TryGetClipboard()?.Trim();
            if (!string.IsNullOrEmpty(clip) &&
                !string.Equals(clip, _lastExportedShareCode, StringComparison.Ordinal))
            {
                raw = clip;
                _lastExportedShareCode = null;
                if (_shareCodeInput != null && GodotObject.IsInstanceValid(_shareCodeInput))
                    _shareCodeInput.Text = clip;
            }
            else if (string.IsNullOrEmpty(raw) && !string.IsNullOrEmpty(clip))
            {
                raw = clip;
                if (_shareCodeInput != null && GodotObject.IsInstanceValid(_shareCodeInput))
                    _shareCodeInput.Text = clip;
            }
        }

        ThingsConfigShareCode.ShareCodeImportResult result = ThingsConfigShareCode.TryImport(raw);
        ThingsConfigUiHelpers.PlayUiClick();

        switch (result.Status)
        {
            case ThingsConfigShareCode.ShareCodeImportStatus.Success:
            {
                _lastExportedShareCode = null;
                string appliedStr = result.AppliedOverrideCount.ToString(CultureInfo.InvariantCulture);
                if (result.SkippedUnknownCount > 0)
                {
                    string skippedStr = result.SkippedUnknownCount.ToString(CultureInfo.InvariantCulture);
                    SetShareStatus(
                        ThingsConfigUiHelpers.LocFormatted(
                            "THINGS_CFG_SHARE_STATUS_IMPORTED_SKIPPED",
                            "已导入 {0} 项自定义（跳过 {1} 项未知）",
                            "Imported {0} custom ({1} unknown skipped)",
                            appliedStr,
                            skippedStr),
                        _statusGoldPillStyle,
                        StsColors.gold);
                }
                else if (result.AppliedOverrideCount == 0)
                {
                    SetShareStatus(
                        ThingsConfigUiHelpers.Loc(
                            "THINGS_CFG_SHARE_STATUS_IMPORTED_DEFAULT",
                            "已导入（全部默认）",
                            "Imported (All Defaults)"),
                        _statusSuccessPillStyle,
                        SuccessPillText);
                }
                else
                {
                    SetShareStatus(
                        ThingsConfigUiHelpers.LocFormatted(
                            "THINGS_CFG_SHARE_STATUS_IMPORTED",
                            "已导入 {0} 项自定义",
                            "Imported {0} custom",
                            appliedStr),
                        _statusSuccessPillStyle,
                        SuccessPillText);
                }

                if (result.AnyValueChanged)
                    RefreshAll();
                break;
            }
            case ThingsConfigShareCode.ShareCodeImportStatus.EmptyInput:
                SetShareStatus(
                    ThingsConfigUiHelpers.Loc("THINGS_CFG_SHARE_ERR_EMPTY", "请输入或复制配置码", "Enter or copy a share code"),
                    _statusGoldPillStyle,
                    StsColors.gold);
                break;
            case ThingsConfigShareCode.ShareCodeImportStatus.InvalidFormat:
                SetShareStatus(
                    ThingsConfigUiHelpers.Loc("THINGS_CFG_SHARE_ERR_FORMAT", "配置码格式无效", "Invalid share code format"),
                    _statusErrorPillStyle,
                    OffPillText);
                break;
            case ThingsConfigShareCode.ShareCodeImportStatus.UnsupportedVersion:
                SetShareStatus(
                    ThingsConfigUiHelpers.Loc("THINGS_CFG_SHARE_ERR_VERSION", "配置码版本不兼容", "Unsupported share code version"),
                    _statusErrorPillStyle,
                    OffPillText);
                break;
            case ThingsConfigShareCode.ShareCodeImportStatus.CorruptedChecksum:
                SetShareStatus(
                    ThingsConfigUiHelpers.Loc("THINGS_CFG_SHARE_ERR_CHECKSUM", "配置码校验失败", "Share code checksum mismatch"),
                    _statusErrorPillStyle,
                    OffPillText);
                break;
            case ThingsConfigShareCode.ShareCodeImportStatus.BlockedByMultiplayerLock:
                SetShareStatus(
                    ThingsConfigUiHelpers.Loc("THINGS_CFG_SHARE_ERR_MP_LOCKED", "多人联机中不可导入配置", "Cannot import during locked multiplayer"),
                    _statusErrorPillStyle,
                    OffPillText);
                break;
        }
    }

    private void OnBulkToggleAllPressed(bool enabled)
    {
        if (!CanEditGameplay())
            return;

        ThingsConfigUiHelpers.DismissPinnedHoverTip();
        ThingsConfigUiHelpers.PlayUiClick();
        if (ThingsModConfig.SetAllModContentEnabled(enabled))
            RefreshAll();
    }

    private MarginContainer CreateSystemToggleRow(string configKey, string title, LocString titleLoc, string desc)
    {
        var row = new MarginContainer
        {
            Name = $"Row_{configKey}",
            CustomMinimumSize = new Vector2(0f, 62f),
            MouseFilter = MouseFilterEnum.Pass,
        };
        row.AddThemeConstantOverride(ThemeConstants.MarginContainer.MarginLeft, 12);
        row.AddThemeConstantOverride(ThemeConstants.MarginContainer.MarginRight, 12);
        row.AddThemeConstantOverride(ThemeConstants.MarginContainer.MarginTop, 0);
        row.AddThemeConstantOverride(ThemeConstants.MarginContainer.MarginBottom, 0);

        var hbox = new HBoxContainer { MouseFilter = MouseFilterEnum.Pass };
        hbox.AddThemeConstantOverride(ThemeConstants.BoxContainer.Separation, 16);
        row.AddChild(hbox);

        var textCol = new VBoxContainer
        {
            Name = "TextColumn",
            SizeFlagsHorizontal = SizeFlags.ExpandFill,
            SizeFlagsVertical = SizeFlags.ShrinkCenter,
            MouseFilter = MouseFilterEnum.Pass,
        };
        textCol.AddThemeConstantOverride(ThemeConstants.BoxContainer.Separation, 2);
        hbox.AddChild(textCol);

        MegaRichTextLabel label = ThingsConfigUiHelpers.CreateMegaRichText(
            title,
            24,
            StsColors.cream,
            useLineHeaderTheme: true,
            minFontSize: 18);
        label.SizeFlagsHorizontal = SizeFlags.ExpandFill;
        label.SizeFlagsVertical = SizeFlags.ShrinkCenter;
        textCol.AddChild(label);

        MegaRichTextLabel mobileDescLabel = ThingsConfigUiHelpers.CreateMegaRichText(
            desc,
            16,
            DimSubText,
            useLineHeaderTheme: false,
            minFontSize: 13);
        mobileDescLabel.Name = "MobileInlineDesc";
        mobileDescLabel.AutowrapMode = TextServer.AutowrapMode.WordSmart;
        mobileDescLabel.SizeFlagsHorizontal = SizeFlags.ExpandFill;
        mobileDescLabel.Visible = ThingsModConfig.IsMobileModeEnabled;
        textCol.AddChild(mobileDescLabel);

        NTickbox tickbox = ThingsConfigUiHelpers.CreateVanillaTickbox(
            ThingsModConfig.IsEnabled(configKey),
            ticked =>
            {
                ThingsConfigUiHelpers.DismissPinnedHoverTip();
                if (!ThingsModConfig.CanEdit(configKey))
                    return;
                ThingsModConfig.SetValue(configKey, ticked);
                ThingsModConfig.Save();
            },
            out Action<bool> setValueSilent);
        hbox.AddChild(tickbox);

        _hoverTipOwners.Add(row);
        row.MouseEntered += () =>
        {
            if (ThingsModConfig.IsMobileModeEnabled)
                return;
            HoverTip? tip = ThingsConfigUiHelpers.TryCreateHoverTip(titleLoc, desc);
            if (tip.HasValue)
                ThingsConfigUiHelpers.ShowHoverTip(row, tip.Value);
        };
        row.MouseExited += () => ThingsConfigUiHelpers.HideHoverTips(row);
        row.TreeExiting += () => ThingsConfigUiHelpers.HideHoverTips(row);

        // In Mobile Mode, tapping the label area (outside the right-side NTickbox) pins/toggles the full HoverTip.
        AttachMobileTapHoverTip(textCol, row, titleLoc, desc);

        _refreshActions.Add(() =>
        {
            bool enabled = ThingsModConfig.IsEnabled(configKey);
            bool canEdit = ThingsModConfig.CanEdit(configKey);
            bool mobile = ThingsModConfig.IsMobileModeEnabled;

            setValueSilent(enabled);
            tickbox.SetEnabled(canEdit);
            label.Modulate = canEdit ? Colors.White : MutedText;
            mobileDescLabel.Modulate = canEdit ? Colors.White : new Color(0.55f, 0.57f, 0.62f, 0.78f);
            mobileDescLabel.Visible = mobile;

            row.CustomMinimumSize = mobile ? new Vector2(0f, 84f) : new Vector2(0f, 62f);
            row.AddThemeConstantOverride(ThemeConstants.MarginContainer.MarginTop, mobile ? 6 : 0);
            row.AddThemeConstantOverride(ThemeConstants.MarginContainer.MarginBottom, mobile ? 6 : 0);
        });

        return row;
    }

    private Control CreateCardTile(CardConfigItem item)
    {
        CardModel? canonical = TrySafe(item.GetCard);
        CardModel? mutableCard = canonical != null ? TrySafe(() => canonical.ToMutable()) : null;
        string cardTitle = TrySafe(() => canonical?.Title) ?? item.Id;

        // Frameless NCardLibrary-style tile: zero outer box or border around NCard.
        var tile = new Control
        {
            Name = $"CardTile_{item.Id}",
            CustomMinimumSize = new Vector2(196f, 276f),
            MouseFilter = MouseFilterEnum.Pass,
            FocusMode = FocusModeEnum.All,
            ClipContents = false,
        };
        _hoverTipOwners.Add(tile);

        // Centered 184x255 host matching NCard's native 320:444 aspect ratio; scales cleanly on hover.
        var cardContainer = new Control
        {
            Name = "CardVisualHost",
            AnchorLeft = 0.5f,
            AnchorRight = 0.5f,
            AnchorTop = 0.5f,
            AnchorBottom = 0.5f,
            OffsetLeft = -92f,
            OffsetRight = 92f,
            OffsetTop = -127f,
            OffsetBottom = 128f,
            PivotOffset = new Vector2(92f, 127.5f),
            MouseFilter = MouseFilterEnum.Ignore,
            ClipContents = false,
        };
        cardContainer.Resized += () => cardContainer.PivotOffset = cardContainer.Size * 0.5f;
        tile.AddChild(cardContainer);

        TextureRect cardVisualRect = new()
        {
            Name = "CardPreviewTexture",
            ExpandMode = TextureRect.ExpandModeEnum.IgnoreSize,
            StretchMode = TextureRect.StretchModeEnum.KeepAspectCentered,
            MouseFilter = MouseFilterEnum.Ignore,
        };
        cardVisualRect.SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
        cardContainer.AddChild(cardVisualRect);

        // Render full-resolution NCard inside SubViewport -> TextureRect so hsv.gdshader
        // desaturates the entire card cleanly without touching pooled NCard materials.
        bool attachedLiveCard = false;
        if (mutableCard != null && !TestMode.IsOn)
        {
            NCard? nCard = TryCreateNCard(mutableCard);
            if (nCard != null)
            {
                var subViewport = new SubViewport
                {
                    Name = $"CardViewport_{item.Id}",
                    Size = new Vector2I(320, 444),
                    TransparentBg = true,
                    Disable3D = true,
                    GuiDisableInput = true,
                    RenderTargetUpdateMode = SubViewport.UpdateMode.Once,
                    CanvasItemDefaultTextureFilter = Viewport.DefaultCanvasItemTextureFilter.Linear,
                };
                cardContainer.AddChild(subViewport);
                _cardViewports.Add(subViewport);

                nCard.Position = new Vector2(160f, 222f);
                nCard.Scale = Vector2.One;
                void UpdateLiveCardVisuals()
                {
                    if (!GodotObject.IsInstanceValid(nCard) || !nCard.IsNodeReady())
                        return;
                    try
                    {
                        nCard.UpdateVisuals(PileType.None, CardPreviewMode.Normal);
                        if (GodotObject.IsInstanceValid(subViewport))
                            subViewport.RenderTargetUpdateMode = SubViewport.UpdateMode.Once;
                    }
                    catch (Exception)
                    {
                        // Keep best-effort visuals.
                    }
                }
                if (_pooledCardReadyHandlers.TryGetValue(nCard, out Action? previousHandler))
                {
                    nCard.Ready -= previousHandler;
                    _pooledCardReadyHandlers.Remove(nCard);
                }
                Action readyHandler = UpdateLiveCardVisuals;
                _pooledCardReadyHandlers[nCard] = readyHandler;
                nCard.Ready += readyHandler;
                subViewport.AddChild(nCard);
                _pooledCards.Add(nCard);
                UpdateLiveCardVisuals();

                cardVisualRect.Texture = subViewport.GetTexture();
                attachedLiveCard = true;
            }
        }

        MegaLabel? fallbackTitleLabel = null;
        if (!attachedLiveCard)
        {
            if (canonical != null)
                cardVisualRect.Texture = TrySafe(() => canonical.Portrait);

            fallbackTitleLabel = ThingsConfigUiHelpers.CreateMegaLabel(
                cardTitle,
                16,
                StsColors.cream,
                bold: true,
                minFontSize: 12,
                hAlign: HorizontalAlignment.Center,
                outline: true,
                outlineSize: 3);
            fallbackTitleLabel.AnchorLeft = 0f;
            fallbackTitleLabel.AnchorRight = 1f;
            fallbackTitleLabel.AnchorTop = 1f;
            fallbackTitleLabel.AnchorBottom = 1f;
            fallbackTitleLabel.OffsetTop = -28f;
            fallbackTitleLabel.OffsetBottom = -2f;
            cardContainer.AddChild(fallbackTitleLabel);
        }

        // Chamfered tiny_nine_patch OFF pill in upper-right corner when extinguished.
        PanelContainer offPill = ThingsConfigUiHelpers.CreateBadgePill(
            ThingsConfigUiHelpers.Loc("THINGS_CFG_STATE_OFF", "已关闭", "OFF"),
            OffPillBg,
            OffPillText,
            13,
            out _);
        offPill.AnchorLeft = 1f;
        offPill.AnchorRight = 1f;
        offPill.AnchorTop = 0f;
        offPill.AnchorBottom = 0f;
        offPill.OffsetLeft = -76f;
        offPill.OffsetRight = -4f;
        offPill.OffsetTop = 6f;
        offPill.OffsetBottom = 32f;
        offPill.GrowHorizontal = GrowDirection.Begin;
        cardContainer.AddChild(offPill);

        NSelectionReticle? reticle = RegisterReticle(ThingsConfigUiHelpers.AttachSelectionReticle(cardContainer, 6f));
        Tween? scaleTween = null;

        void ApplyStyle()
        {
            bool masterOn = ThingsModConfig.IsEnabled(ThingsModConfig.CardsEnabled);
            bool itemOn = ThingsModConfig.IsEnabled(item.EnabledKey);
            bool active = masterOn && itemOn;

            cardVisualRect.Material = active ? null : _dimHsvMat;
            cardVisualRect.Modulate = active ? Colors.White : new Color(0.84f, 0.85f, 0.90f, 0.92f);
            fallbackTitleLabel?.AddThemeColorOverride(ThemeConstants.Label.FontColor, active ? StsColors.cream : MutedText);
            offPill.Visible = !active;
        }

        ThingsConfigUiHelpers.AttachClickAndHoverHandlers(
            tile,
            isInteractiveForHover: () =>
                ThingsModConfig.IsEnabled(ThingsModConfig.CardsEnabled) &&
                ThingsModConfig.CanEdit(item.EnabledKey),
            onHoverVisualChanged: isHov =>
            {
                SetReticleSelected(reticle, isHov);
                scaleTween = TweenScale(cardContainer, scaleTween, isHov ? 1.06f : 1.0f, isHov ? 0.12 : 0.22);
                ApplyStyle();
            },
            onShowHoverTip: () =>
            {
                if (mutableCard != null)
                {
                    IEnumerable<IHoverTip> tips = new IHoverTip[] { new CardHoverTip(mutableCard) }.Concat(mutableCard.HoverTips);
                    ThingsConfigUiHelpers.ShowHoverTips(tile, tips);
                }
            },
            onLeftClick: () =>
            {
                if (!ThingsModConfig.IsEnabled(ThingsModConfig.CardsEnabled) ||
                    !ThingsModConfig.CanEdit(item.EnabledKey))
                    return;
                bool next = !ThingsModConfig.IsEnabled(item.EnabledKey);
                ThingsModConfig.SetValue(item.EnabledKey, next);
                ThingsModConfig.Save();
            });

        _refreshActions.Add(ApplyStyle);
        return tile;
    }

    private async Task ConfirmAndResetAllAsync()
    {
        if (_isResetConfirmOpen)
            return;
        if (MultiplayerConfig.IsActive && (!MultiplayerConfig.IsHost || MultiplayerConfig.IsLocked))
            return;

        NModalContainer? modal = NModalContainer.Instance;
        if (modal != null && GodotObject.IsInstanceValid(modal) && modal.OpenModal != null)
            return;

        _isResetConfirmOpen = true;
        try
        {
            NGenericPopup? popup = NGenericPopup.Create();
            if (popup == null || modal == null || !GodotObject.IsInstanceValid(modal))
            {
                if (popup != null && GodotObject.IsInstanceValid(popup))
                    popup.QueueFreeSafely();
                ThingsModConfig.ResetAllToDefaults();
                return;
            }

            if (modal.OpenModal != null)
            {
                popup.QueueFreeSafely();
                return;
            }

            var externalCloseTcs = new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);
            void OnPopupTreeExiting()
            {
                _isResetConfirmOpen = false;
                externalCloseTcs.TrySetResult(false);
            }

            popup.TreeExiting += OnPopupTreeExiting;
            try
            {
                modal.Add(popup);

                if (!ReferenceEquals(modal.OpenModal, popup))
                {
                    if (GodotObject.IsInstanceValid(popup))
                        popup.QueueFreeSafely();
                    return;
                }

                LocString header = ThingsConfigUiHelpers.CreateLocStringOrFallback(
                    "THINGS_CFG_RESET_CONFIRM_TITLE", "settings_ui", "RESET_CONFIRMATION.header");
                LocString body = ThingsConfigUiHelpers.CreateLocStringOrFallback(
                    "THINGS_CFG_RESET_CONFIRM_BODY", "settings_ui", "RESET_GAMEPLAY_CONFIRMATION.body");
                LocString noBtn = ThingsConfigUiHelpers.CreateLocStringOrFallback(
                    "THINGS_CFG_RESET_NO", "main_menu_ui", "GENERIC_POPUP.cancel");
                LocString yesBtn = ThingsConfigUiHelpers.CreateLocStringOrFallback(
                    "THINGS_CFG_RESET_YES", "main_menu_ui", "GENERIC_POPUP.confirm");

                Task<bool> confirmTask = popup.WaitForConfirmation(body, header, noBtn, yesBtn);
                Task<bool> winner = await Task.WhenAny(confirmTask, externalCloseTcs.Task);
                bool confirmed = ReferenceEquals(winner, confirmTask) && await confirmTask;
                if (confirmed)
                {
                    ThingsModConfig.ResetAllToDefaults();
                    RefreshAll();
                }
            }
            finally
            {
                if (GodotObject.IsInstanceValid(popup))
                    popup.TreeExiting -= OnPopupTreeExiting;
            }
        }
        catch (Exception ex)
        {
            Log.Warn($"STS2_Things: reset confirmation failed: {ex.Message}");
        }
        finally
        {
            _isResetConfirmOpen = false;
        }
    }

    // ==================== Tab 1: Encounters ====================

    private void BuildTab1Encounters()
    {
        VBoxContainer panel = _tabPanels[1];

        PanelContainer encountersTopHint = CreateHintBanner("", out MegaLabel encountersTopHintLabel);
        panel.AddChild(encountersTopHint);
        _refreshActions.Add(() =>
        {
            string hintText = ThingsModConfig.IsMobileModeEnabled
                ? ThingsConfigUiHelpers.Loc(
                    "THINGS_CFG_HINT_BOSS_MOBILE",
                    "轻触 Boss 卡片开关（熄灭/点亮） · 点卡片下方「调参」按钮或长按调节权重、整体数值与必出",
                    "Tap any Boss card to toggle ON/OFF · Tap Tune or long-press to adjust spawn weight, stats, and forced Boss")
                : ThingsConfigUiHelpers.Loc(
                    "THINGS_CFG_HINT_ENCOUNTERS",
                    "左键点击开关（熄灭/点亮） · 右键点击调节出现权重、综合数值倍率与 Boss 必出",
                    "Left-click to toggle ON/OFF · Right-click to tune spawn weight, stats, and forced Boss");
            encountersTopHintLabel.SetTextAutoSize(hintText);
        });

        panel.AddChild(BuildGlobalStatScaleCard());

        // Bosses (4 columns — sleek dark slate cards with gold trim + NSelectionReticle)
        panel.AddChild(CreateSectionHeader(
            ThingsConfigUiHelpers.Loc("THINGS_CFG_SEC_BOSSES", "模组 Boss", "Bosses"),
            out MegaLabel bossCountLabel));

        var bossGridMargin = new MarginContainer { MouseFilter = MouseFilterEnum.Pass };
        bossGridMargin.AddThemeConstantOverride(ThemeConstants.MarginContainer.MarginTop, 4);
        bossGridMargin.AddThemeConstantOverride(ThemeConstants.MarginContainer.MarginBottom, 6);
        panel.AddChild(bossGridMargin);

        var bossGrid = new GridContainer
        {
            Name = "BossGrid",
            Columns = 4,
            MouseFilter = MouseFilterEnum.Pass,
        };
        bossGrid.AddThemeConstantOverride("h_separation", 20);
        bossGrid.AddThemeConstantOverride("v_separation", 18);
        bossGridMargin.AddChild(bossGrid);

        foreach (BossConfigItem boss in ThingsSettingsCatalog.Bosses)
            bossGrid.AddChild(CreateBossCard(boss));

        _refreshActions.Add(() =>
        {
            int on = ThingsSettingsCatalog.Bosses.Count(b =>
                ThingsModConfig.IsEnabled(b.EnabledKey) &&
                (ThingsModConfig.IsForced(b.ForcedKey) || ThingsModConfig.GetInt(b.WeightKey) > 0));
            bossCountLabel.SetTextAutoSize($"{on} / {ThingsSettingsCatalog.Bosses.Count}");
        });

        // Mobile-only hint banner for non-Boss encounters (100% hidden when Mobile Mode is OFF)
        PanelContainer encMobileHint = CreateHintBanner("", out MegaLabel encMobileHintLabel);
        encMobileHint.Name = "EncounterMobileHintBanner";
        encMobileHint.Visible = ThingsModConfig.IsMobileModeEnabled;
        panel.AddChild(encMobileHint);
        _refreshActions.Add(() =>
        {
            bool mobile = ThingsModConfig.IsMobileModeEnabled;
            encMobileHint.Visible = mobile;
            if (mobile)
            {
                encMobileHintLabel.SetTextAutoSize(ThingsConfigUiHelpers.Loc(
                    "THINGS_CFG_HINT_ENCOUNTER_MOBILE",
                    "轻触遭遇卡片开关（熄灭/点亮） · 点右侧「调参」按钮或长按调节权重与整体数值",
                    "Tap encounter cards to toggle ON/OFF · Tap Tune or long-press to adjust weight and stat scaling"));
            }
        });

        // Non-Boss Encounters grouped by GroupKey (22 items, 3 columns — dark slate cards with left role strip)
        var groupOrder = new List<string>();
        var grouped = new Dictionary<string, List<EncounterConfigItem>>(StringComparer.Ordinal);
        foreach (EncounterConfigItem enc in ThingsSettingsCatalog.Encounters)
        {
            if (!grouped.TryGetValue(enc.GroupKey, out List<EncounterConfigItem>? list))
            {
                list = [];
                grouped[enc.GroupKey] = list;
                groupOrder.Add(enc.GroupKey);
            }
            list.Add(enc);
        }

        foreach (string groupKey in groupOrder)
        {
            List<EncounterConfigItem> items = grouped[groupKey];
            panel.AddChild(CreateSectionHeader(
                ThingsConfigUiHelpers.GetGroupOrRoleDisplayName(groupKey),
                out MegaLabel groupCountLabel));

            var encGrid = new GridContainer
            {
                Name = $"EncGrid_{groupKey}",
                Columns = 3,
                MouseFilter = MouseFilterEnum.Pass,
            };
            encGrid.AddThemeConstantOverride("h_separation", 16);
            encGrid.AddThemeConstantOverride("v_separation", 12);
            panel.AddChild(encGrid);

            foreach (EncounterConfigItem item in items)
                encGrid.AddChild(CreateEncounterCard(item));

            _refreshActions.Add(() =>
            {
                int on = items.Count(e =>
                    ThingsModConfig.IsEnabled(e.EnabledKey) && ThingsModConfig.GetInt(e.WeightKey) > 0);
                groupCountLabel.SetTextAutoSize($"{on} / {items.Count}");
            });
        }
    }

    private PanelContainer BuildGlobalStatScaleCard()
    {
        var card = new PanelContainer
        {
            Name = "GlobalStatScaleCard",
            MouseFilter = MouseFilterEnum.Pass,
        };
        if (_featureCardStyle != null)
            card.AddThemeStyleboxOverride("panel", _featureCardStyle);

        var cardVBox = new VBoxContainer
        {
            Name = "GlobalStatContent",
            MouseFilter = MouseFilterEnum.Pass,
        };
        cardVBox.AddThemeConstantOverride(ThemeConstants.BoxContainer.Separation, 10);
        card.AddChild(cardVBox);

        // Top row: title + live value badge + hint on left, Reset 100% button on right
        var topRow = new HBoxContainer
        {
            Name = "GlobalStatTopRow",
            MouseFilter = MouseFilterEnum.Pass,
        };
        topRow.AddThemeConstantOverride(ThemeConstants.BoxContainer.Separation, 12);
        cardVBox.AddChild(topRow);

        var leftCol = new VBoxContainer
        {
            SizeFlagsHorizontal = SizeFlags.ExpandFill,
            SizeFlagsVertical = SizeFlags.ShrinkCenter,
            MouseFilter = MouseFilterEnum.Ignore,
        };
        leftCol.AddThemeConstantOverride(ThemeConstants.BoxContainer.Separation, 4);
        topRow.AddChild(leftCol);

        var titleRow = new HBoxContainer { MouseFilter = MouseFilterEnum.Ignore };
        titleRow.AddThemeConstantOverride(ThemeConstants.BoxContainer.Separation, 10);
        leftCol.AddChild(titleRow);

        MegaLabel titleLabel = ThingsConfigUiHelpers.CreateMegaLabel(
            ThingsConfigUiHelpers.Loc("THINGS_CFG_GLOBAL_STAT_TITLE", "全部遭遇总缩放", "Global Encounter Scale"),
            20,
            StsColors.gold,
            bold: true,
            minFontSize: 16,
            hAlign: HorizontalAlignment.Left,
            outline: true,
            outlineSize: 4);
        titleLabel.AutoSizeEnabled = false;
        titleRow.AddChild(titleLabel);

        _globalStatValuePill = ThingsConfigUiHelpers.CreateBadgePill(
            "100%",
            new Color(0.11f, 0.15f, 0.20f, 0.94f),
            StsColors.cream,
            14,
            out _globalStatValueLabel);
        _globalStatValuePill.Name = "GlobalStatValuePill";
        titleRow.AddChild(_globalStatValuePill);

        MegaRichTextLabel hintLabel = ThingsConfigUiHelpers.CreateMegaRichText(
            ThingsConfigUiHelpers.Loc(
                "THINGS_CFG_GLOBAL_STAT_HINT",
                "拖动滑块或点击预设，一键统一调整全部 10 位 Boss 与 44 组遭遇的血量、攻击和格挡倍率（之后仍可单独微调）",
                "Drag the slider or pick a preset to scale HP, attack damage, and block across all 10 Bosses and 44 encounters at once (individual tuning remains available)."),
            15,
            DimSubText,
            minFontSize: 12);
        hintLabel.AutowrapMode = TextServer.AutowrapMode.WordSmart;
        hintLabel.SizeFlagsHorizontal = SizeFlags.ExpandFill;
        leftCol.AddChild(hintLabel);

        _globalStatResetButton = ThingsConfigUiHelpers.CreateVanillaRibbonButton(
            ThingsConfigUiHelpers.Loc("THINGS_CFG_GLOBAL_STAT_RESET", "恢复 100%", "Reset 100%"),
            width: 144f,
            height: 44f,
            hue: 1.0f,
            saturation: 0.78f,
            value: 0.92f,
            onPressed: () => OnGlobalStatPresetPressed(100));
        _globalStatResetButton.Name = "GlobalStatResetButton";
        _globalStatResetButton.SizeFlagsHorizontal = SizeFlags.ShrinkEnd;
        _globalStatResetButton.SizeFlagsVertical = SizeFlags.ShrinkCenter;
        RegisterReticle(_globalStatResetButton.GetNodeOrNull<NSelectionReticle>("SelectionReticle"));
        topRow.AddChild(_globalStatResetButton);

        // Bottom row: slider on left + quick preset pills (75% / 100% / 125% / 150% / 200%) on right
        var bottomRow = new HBoxContainer
        {
            Name = "GlobalStatControlsRow",
            MouseFilter = MouseFilterEnum.Pass,
        };
        bottomRow.AddThemeConstantOverride(ThemeConstants.BoxContainer.Separation, 12);
        cardVBox.AddChild(bottomRow);

        _globalStatSlider = ThingsConfigUiHelpers.CreateVanillaSlider(
            maxValue: GlobalStatMaxPercent - GlobalStatMinPercent,
            step: 5.0,
            width: 420f,
            out NSelectionReticle? sliderReticle);
        _globalStatSlider.Name = "GlobalStatSlider";
        _globalStatSlider.SizeFlagsHorizontal = SizeFlags.ExpandFill;
        RegisterReticle(sliderReticle);

        _globalStatSlider.GuiInput += ev =>
        {
            if (ev is InputEventMouseButton { ButtonIndex: MouseButton.Left or MouseButton.Right, Pressed: true } &&
                CanEditGameplay())
            {
                _globalStatMouseDragging = true;
            }
        };
        _globalStatSlider.Connect(NSlider.SignalName.MousePressed, Callable.From<InputEvent>(_ =>
        {
            if (CanEditGameplay())
                _globalStatMouseDragging = true;
        }));
        _globalStatSlider.Connect(Godot.Range.SignalName.ValueChanged, Callable.From<double>(OnGlobalStatSliderValueChanged));
        _globalStatSlider.Connect(NSlider.SignalName.MouseReleased, Callable.From<InputEvent>(OnGlobalStatSliderMouseReleased));
        _globalStatSlider.FocusExited += FlushGlobalStatDirtySave;
        _globalStatSlider.TreeExiting += () =>
        {
            _globalStatMouseDragging = false;
            FlushGlobalStatDirtySave();
        };
        bottomRow.AddChild(_globalStatSlider);

        var presetsRow = new HBoxContainer
        {
            Name = "GlobalStatPresetsRow",
            SizeFlagsHorizontal = SizeFlags.ShrinkEnd,
            SizeFlagsVertical = SizeFlags.ShrinkCenter,
            MouseFilter = MouseFilterEnum.Pass,
        };
        presetsRow.AddThemeConstantOverride(ThemeConstants.BoxContainer.Separation, 8);
        bottomRow.AddChild(presetsRow);

        _globalStatPresetButtons.Clear();
        foreach (int presetPercent in GlobalStatPresets)
        {
            int capturedPreset = presetPercent;
            NButton presetBtn = ThingsConfigUiHelpers.CreateCompactPresetPill(
                $"{capturedPreset}%",
                () => OnGlobalStatPresetPressed(capturedPreset),
                out Action<bool> setActive,
                out NSelectionReticle? pillReticle,
                minWidth: 66f,
                height: 34f);
            presetBtn.Name = $"GlobalStatPreset_{capturedPreset}";
            RegisterReticle(pillReticle);
            presetsRow.AddChild(presetBtn);
            _globalStatPresetButtons.Add((capturedPreset, presetBtn, setActive));
        }

        _refreshActions.Add(RefreshGlobalStatScaleCard);
        return card;
    }

    private void RefreshGlobalStatScaleCard()
    {
        if (_globalStatSlider == null || !GodotObject.IsInstanceValid(_globalStatSlider))
            return;

        bool canEdit = CanEditGameplay();
        bool mobile = ThingsModConfig.IsMobileModeEnabled;
        int? uniform = ThingsModConfig.GetUniformEncounterStatPercent(out int minPercent, out int maxPercent);

        if (!_globalStatMouseDragging)
        {
            UpdateGlobalStatBadgeVisual(uniform, minPercent, maxPercent);

            int sliderDisplayPercent = Math.Clamp(
                uniform ?? (int)Math.Round((minPercent + maxPercent) * 0.5 / 5.0) * 5,
                GlobalStatMinPercent,
                GlobalStatMaxPercent);

            _suppressGlobalStatSlider = true;
            try
            {
                double sliderOffset = sliderDisplayPercent - GlobalStatMinPercent;
                if (_globalStatSlider.IsNodeReady())
                    _globalStatSlider.SetValueWithoutAnimation(sliderOffset);
                else
                    _globalStatSlider.Value = sliderOffset;
            }
            finally
            {
                _suppressGlobalStatSlider = false;
            }

            UpdateGlobalStatPresetHighlight(uniform);
        }

        _globalStatSlider.CustomMinimumSize = new Vector2(420f, mobile ? 40f : 32f);
        _globalStatSlider.MouseFilter = canEdit ? MouseFilterEnum.Stop : MouseFilterEnum.Ignore;
        _globalStatSlider.FocusMode = canEdit ? FocusModeEnum.All : FocusModeEnum.None;
        _globalStatSlider.Modulate = canEdit ? Colors.White : new Color(0.50f, 0.52f, 0.56f, 0.68f);
        if (!canEdit)
        {
            _globalStatMouseDragging = false;
            _globalStatSlider.GetNodeOrNull<NSelectionReticle>("SelectionReticle")?.OnDeselect();
        }

        bool canReset = canEdit && uniform != 100;
        if (_globalStatResetButton != null && GodotObject.IsInstanceValid(_globalStatResetButton))
        {
            _globalStatResetButton.SetEnabled(canReset);
            _globalStatResetButton.Modulate = canReset ? Colors.White : DisabledButtonModulate;
            if (!canReset)
                _globalStatResetButton.GetNodeOrNull<NSelectionReticle>("SelectionReticle")?.OnDeselect();
        }

        foreach ((int _, NButton presetBtn, Action<bool> _) in _globalStatPresetButtons)
        {
            if (!GodotObject.IsInstanceValid(presetBtn))
                continue;

            presetBtn.CustomMinimumSize = new Vector2(66f, mobile ? 40f : 34f);
            presetBtn.SetEnabled(canEdit);
            presetBtn.FocusMode = canEdit ? FocusModeEnum.All : FocusModeEnum.None;
            presetBtn.Modulate = canEdit ? Colors.White : DisabledButtonModulate;
            if (!canEdit)
                presetBtn.GetNodeOrNull<NSelectionReticle>("SelectionReticle")?.OnDeselect();
        }
    }

    private void UpdateGlobalStatBadgeVisual(int? uniformPercent, int minPercent, int maxPercent)
    {
        if (_globalStatValuePill == null || !GodotObject.IsInstanceValid(_globalStatValuePill) ||
            _globalStatValueLabel == null || !GodotObject.IsInstanceValid(_globalStatValueLabel))
        {
            return;
        }

        if (!uniformPercent.HasValue)
        {
            _globalStatValueLabel.Text = ThingsConfigUiHelpers.LocFormatted(
                "THINGS_CFG_GLOBAL_STAT_CUSTOM",
                "自定义 ({0}%–{1}%)",
                "Custom ({0}%–{1}%)",
                minPercent.ToString(CultureInfo.InvariantCulture),
                maxPercent.ToString(CultureInfo.InvariantCulture));
            if (_statusGoldPillStyle != null)
                _globalStatValuePill.AddThemeStyleboxOverride("panel", _statusGoldPillStyle);
            _globalStatValueLabel.AddThemeColorOverride(ThemeConstants.Label.FontColor, StsColors.gold);
            return;
        }

        int value = uniformPercent.Value;
        _globalStatValueLabel.Text = $"{value}%";
        if (value == 100)
        {
            if (_statusNeutralPillStyle != null)
                _globalStatValuePill.AddThemeStyleboxOverride("panel", _statusNeutralPillStyle);
            _globalStatValueLabel.AddThemeColorOverride(ThemeConstants.Label.FontColor, StsColors.cream);
        }
        else if (value > 100)
        {
            if (_statBuffedPillStyle != null)
                _globalStatValuePill.AddThemeStyleboxOverride("panel", _statBuffedPillStyle);
            _globalStatValueLabel.AddThemeColorOverride(ThemeConstants.Label.FontColor, BuffedStatPillText);
        }
        else
        {
            if (_statNerfedPillStyle != null)
                _globalStatValuePill.AddThemeStyleboxOverride("panel", _statNerfedPillStyle);
            _globalStatValueLabel.AddThemeColorOverride(ThemeConstants.Label.FontColor, NerfedStatPillText);
        }
    }

    private void UpdateGlobalStatPresetHighlight(int? uniformPercent)
    {
        foreach ((int presetPercent, NButton _, Action<bool> setActive) in _globalStatPresetButtons)
            setActive(uniformPercent.HasValue && uniformPercent.Value == presetPercent);
    }

    private void OnGlobalStatSliderValueChanged(double rawOffsetValue)
    {
        if (_suppressGlobalStatSlider || !CanEditGameplay())
            return;

        int percent = Math.Clamp(
            GlobalStatMinPercent + (int)Math.Round(rawOffsetValue),
            GlobalStatMinPercent,
            GlobalStatMaxPercent);

        UpdateGlobalStatBadgeVisual(percent, percent, percent);
        UpdateGlobalStatPresetHighlight(percent);

        if (!_globalStatMouseDragging)
        {
            ThingsModConfig.SetAllEncounterStatPercent(percent, save: false);
            _globalStatDirtySave = true;
        }
    }

    private void OnGlobalStatSliderMouseReleased(InputEvent _)
    {
        _globalStatMouseDragging = false;
        if (_suppressGlobalStatSlider || _globalStatSlider == null || !GodotObject.IsInstanceValid(_globalStatSlider) || !CanEditGameplay())
            return;

        int percent = Math.Clamp(
            GlobalStatMinPercent + (int)Math.Round(_globalStatSlider.Value),
            GlobalStatMinPercent,
            GlobalStatMaxPercent);

        _globalStatDirtySave = false;
        if (ThingsModConfig.SetAllEncounterStatPercent(percent, save: true))
            RefreshAll();
        else
            RefreshGlobalStatScaleCard();
    }

    private void OnGlobalStatPresetPressed(int presetPercent)
    {
        if (!CanEditGameplay())
            return;

        ThingsConfigUiHelpers.DismissPinnedHoverTip();
        ThingsConfigUiHelpers.PlayUiClick();
        _globalStatMouseDragging = false;
        _globalStatDirtySave = false;
        if (ThingsModConfig.SetAllEncounterStatPercent(presetPercent, save: true))
            RefreshAll();
        else
            RefreshGlobalStatScaleCard();
    }

    private Control CreateBossCard(BossConfigItem item)
    {
        EncounterModel? encounter = TrySafe(item.GetEncounter);
        string bossName = encounter != null
            ? ThingsConfigUiHelpers.SafeGetLocText(encounter.Title, item.Id)
            : item.Id;
        string actName = ThingsConfigUiHelpers.GetGroupOrRoleDisplayName(item.ActGroupKey);

        var tile = new Control
        {
            Name = $"BossCard_{item.Id}",
            CustomMinimumSize = new Vector2(256f, 204f),
            SizeFlagsHorizontal = SizeFlags.ExpandFill,
            MouseFilter = MouseFilterEnum.Pass,
            FocusMode = FocusModeEnum.All,
            ClipContents = false,
        };
        _hoverTipOwners.Add(tile);

        // Sleek dark slate card with thin 2px border (gold when ON, warm glow when Forced, muted slate when OFF)
        var cardPanel = new Panel
        {
            Name = "CardPanel",
            MouseFilter = MouseFilterEnum.Ignore,
        };
        cardPanel.SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
        if (_bossOnStyle != null)
            cardPanel.AddThemeStyleboxOverride("panel", _bossOnStyle);
        tile.AddChild(cardPanel);

        var contentMargin = new MarginContainer { MouseFilter = MouseFilterEnum.Ignore };
        contentMargin.SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
        contentMargin.AddThemeConstantOverride(ThemeConstants.MarginContainer.MarginLeft, 12);
        contentMargin.AddThemeConstantOverride(ThemeConstants.MarginContainer.MarginRight, 12);
        contentMargin.AddThemeConstantOverride(ThemeConstants.MarginContainer.MarginTop, 10);
        contentMargin.AddThemeConstantOverride(ThemeConstants.MarginContainer.MarginBottom, 10);
        tile.AddChild(contentMargin);

        var vbox = new VBoxContainer { MouseFilter = MouseFilterEnum.Ignore };
        vbox.AddThemeConstantOverride(ThemeConstants.BoxContainer.Separation, 4);
        contentMargin.AddChild(vbox);

        // Top row: Act pill on left, Forced / OFF pills on right
        var topRow = new HBoxContainer { MouseFilter = MouseFilterEnum.Ignore };
        topRow.AddThemeConstantOverride(ThemeConstants.BoxContainer.Separation, 4);
        vbox.AddChild(topRow);

        PanelContainer actPill = ThingsConfigUiHelpers.CreateBadgePill(
            actName,
            new Color(0.10f, 0.16f, 0.22f, 0.92f),
            new Color(0.86f, 0.91f, 0.96f, 0.96f),
            12,
            out _);
        topRow.AddChild(actPill);

        var topSpacer = new Control { SizeFlagsHorizontal = SizeFlags.ExpandFill, MouseFilter = MouseFilterEnum.Ignore };
        topRow.AddChild(topSpacer);

        PanelContainer forcedPill = ThingsConfigUiHelpers.CreateBadgePill(
            ThingsConfigUiHelpers.Loc("THINGS_CFG_BADGE_FORCED", "必出", "Forced"),
            new Color(0.42f, 0.30f, 0.06f, 0.96f),
            StsColors.gold,
            12,
            out _);
        topRow.AddChild(forcedPill);

        PanelContainer offPill = ThingsConfigUiHelpers.CreateBadgePill(
            ThingsConfigUiHelpers.Loc("THINGS_CFG_STATE_OFF", "已关闭", "OFF"),
            OffPillBg,
            OffPillText,
            12,
            out _);
        topRow.AddChild(offPill);

        // Center: Real Boss map emblem (outline behind foreground)
        var iconCenter = new CenterContainer
        {
            CustomMinimumSize = new Vector2(0f, 102f),
            SizeFlagsVertical = SizeFlags.ExpandFill,
            MouseFilter = MouseFilterEnum.Ignore,
        };
        vbox.AddChild(iconCenter);

        var iconStack = new Control
        {
            CustomMinimumSize = new Vector2(132f, 102f),
            MouseFilter = MouseFilterEnum.Ignore,
        };
        iconCenter.AddChild(iconStack);

        string? bossNodePath = encounter?.BossNodePath;
        Texture2D? outlineTex = bossNodePath != null ? ThingsConfigUiHelpers.TryLoadTexture(bossNodePath + "_outline.png") : null;
        Texture2D? fgTex = bossNodePath != null ? ThingsConfigUiHelpers.TryLoadTexture(bossNodePath + ".png") : null;

        var outlineRect = new TextureRect
        {
            Name = "BossOutline",
            Texture = outlineTex,
            ExpandMode = TextureRect.ExpandModeEnum.IgnoreSize,
            StretchMode = TextureRect.StretchModeEnum.KeepAspectCentered,
            MouseFilter = MouseFilterEnum.Ignore,
        };
        outlineRect.SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
        iconStack.AddChild(outlineRect);

        var fgRect = new TextureRect
        {
            Name = "BossIcon",
            Texture = fgTex,
            ExpandMode = TextureRect.ExpandModeEnum.IgnoreSize,
            StretchMode = TextureRect.StretchModeEnum.KeepAspectCentered,
            MouseFilter = MouseFilterEnum.Ignore,
        };
        fgRect.SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
        iconStack.AddChild(fgRect);

        // Bottom: localized Boss name + subtle tuning pills row
        MegaLabel titleLabel = ThingsConfigUiHelpers.CreateMegaLabel(
            bossName,
            20,
            StsColors.cream,
            bold: true,
            minFontSize: 14,
            hAlign: HorizontalAlignment.Center,
            outline: true,
            outlineSize: 4);
        titleLabel.CustomMinimumSize = new Vector2(220f, 26f);
        vbox.AddChild(titleLabel);

        var tuningRow = new HBoxContainer
        {
            Alignment = BoxContainer.AlignmentMode.Center,
            CustomMinimumSize = new Vector2(0f, 22f),
            MouseFilter = MouseFilterEnum.Ignore,
        };
        tuningRow.AddThemeConstantOverride(ThemeConstants.BoxContainer.Separation, 6);
        vbox.AddChild(tuningRow);

        PanelContainer weightPill = ThingsConfigUiHelpers.CreateBadgePill(
            "",
            new Color(0.08f, 0.25f, 0.28f, 0.94f),
            StsColors.aqua,
            12,
            out MegaLabel weightPillLabel);
        tuningRow.AddChild(weightPill);

        PanelContainer statPill = ThingsConfigUiHelpers.CreateBadgePill(
            "",
            new Color(0.34f, 0.15f, 0.13f, 0.94f),
            new Color(1.0f, 0.74f, 0.60f, 1.0f),
            12,
            out MegaLabel statPillLabel);
        tuningRow.AddChild(statPill);

        PanelContainer mobileTuneBtn = CreateMobileTuneButton(
            new Vector2(84f, 34f),
            () => _tuningPopup.OpenForBoss(item),
            out MegaLabel mobileTuneLabel);
        mobileTuneBtn.SizeFlagsHorizontal = SizeFlags.ShrinkEnd;
        mobileTuneBtn.Visible = ThingsModConfig.IsMobileModeEnabled;
        vbox.AddChild(mobileTuneBtn);

        NSelectionReticle? reticle = RegisterReticle(ThingsConfigUiHelpers.AttachSelectionReticle(tile, 4f));
        bool hovered = false;

        void ApplyStyle()
        {
            bool enabled = ThingsModConfig.IsEnabled(item.EnabledKey);
            bool forced = ThingsModConfig.IsForced(item.ForcedKey);
            int weight = ThingsModConfig.GetInt(item.WeightKey);
            int stat = ThingsModConfig.GetInt(item.StatKey);
            bool visuallyOn = enabled && (forced || weight > 0);
            bool mobile = ThingsModConfig.IsMobileModeEnabled;

            tile.CustomMinimumSize = mobile ? new Vector2(256f, 244f) : new Vector2(256f, 204f);
            mobileTuneBtn.Visible = mobile;
            if (mobile)
                mobileTuneLabel.Text = ThingsConfigUiHelpers.Loc("THINGS_CFG_MOBILE_TUNE_BTN", "调参", "Tune");

            StyleBoxFlat? panelStyle = forced
                ? (hovered ? _bossForcedHoverStyle : _bossForcedStyle)
                : (visuallyOn
                    ? (hovered ? _bossOnHoverStyle : _bossOnStyle)
                    : (hovered ? _bossOffHoverStyle : _bossOffStyle));
            if (panelStyle != null)
                cardPanel.AddThemeStyleboxOverride("panel", panelStyle);

            fgRect.Material = visuallyOn ? null : _dimHsvMat;
            fgRect.Modulate = forced
                ? new Color(1.0f, 0.92f, 0.62f, 1.0f)
                : (visuallyOn ? new Color(0.98f, 0.94f, 0.84f, 1.0f) : new Color(0.62f, 0.65f, 0.72f, 0.65f));
            outlineRect.Modulate = forced
                ? new Color(0.96f, 0.78f, 0.24f, 0.96f)
                : (visuallyOn ? new Color(0.05f, 0.06f, 0.09f, 0.94f) : new Color(0.07f, 0.08f, 0.10f, 0.48f));

            titleLabel.AddThemeColorOverride(
                ThemeConstants.Label.FontColor,
                forced ? StsColors.gold : (visuallyOn ? StsColors.cream : MutedText));

            forcedPill.Visible = forced;
            offPill.Visible = !enabled || (!forced && weight == 0);

            bool showWeight = weight != 100;
            weightPill.Visible = showWeight;
            if (showWeight)
            {
                weightPillLabel.Text = ThingsConfigUiHelpers.LocFormatted(
                    "THINGS_CFG_BADGE_WEIGHT", "权重 {0}", "Wt {0}", $"{weight}%");
            }

            bool showStat = stat != 100;
            statPill.Visible = showStat;
            if (showStat)
            {
                statPillLabel.Text = ThingsConfigUiHelpers.LocFormatted(
                    "THINGS_CFG_BADGE_STAT", "数值 {0}", "Stat {0}", $"{stat}%");
                bool buffed = stat > 100;
                StyleBoxFlat? pillStyle = buffed ? _statBuffedPillStyle : _statNerfedPillStyle;
                if (pillStyle != null)
                    statPill.AddThemeStyleboxOverride("panel", pillStyle);
                statPillLabel.AddThemeColorOverride(
                    ThemeConstants.Label.FontColor,
                    buffed ? new Color(1.0f, 0.74f, 0.60f, 1.0f) : StsColors.aqua);
            }
        }

        ThingsConfigUiHelpers.AttachClickAndHoverHandlers(
            tile,
            isInteractiveForHover: () => true,
            onHoverVisualChanged: isHov =>
            {
                hovered = isHov;
                SetReticleSelected(reticle, isHov);
                ApplyStyle();
            },
            onShowHoverTip: () => ShowBossHoverTip(tile, item, encounter, actName),
            onLeftClick: () =>
            {
                if (!ThingsModConfig.CanEdit(item.EnabledKey))
                    return;

                bool currentlyEnabled = ThingsModConfig.IsEnabled(item.EnabledKey);
                bool currentlyForced = ThingsModConfig.IsForced(item.ForcedKey);
                int currentWeight = ThingsModConfig.GetInt(item.WeightKey);
                bool effectivelyOff = !currentlyEnabled || (!currentlyForced && currentWeight == 0);
                if (effectivelyOff)
                {
                    if (currentWeight == 0 && ThingsModConfig.CanEdit(item.WeightKey))
                    {
                        ThingsModConfig.SetValues(new Dictionary<string, object?>
                        {
                            [item.EnabledKey] = true,
                            [item.WeightKey] = 100,
                        });
                    }
                    else
                    {
                        ThingsModConfig.SetValue(item.EnabledKey, true);
                    }
                }
                else if (currentlyForced)
                {
                    ThingsModConfig.SetValues(new Dictionary<string, object?>
                    {
                        [item.ForcedKey] = false,
                        [item.EnabledKey] = false,
                    });
                }
                else
                {
                    ThingsModConfig.SetValue(item.EnabledKey, false);
                }
                ThingsModConfig.Save();
            },
            onRightClick: () => _tuningPopup.OpenForBoss(item));

        _refreshActions.Add(ApplyStyle);
        return tile;
    }

    private void ShowBossHoverTip(Control owner, BossConfigItem item, EncounterModel? encounter, string actName)
    {
        bool zh = ThingsConfigUiHelpers.IsChinese();
        bool enabled = ThingsModConfig.IsEnabled(item.EnabledKey);
        bool forced = ThingsModConfig.IsForced(item.ForcedKey);
        int weight = ThingsModConfig.GetInt(item.WeightKey);
        int stat = ThingsModConfig.GetInt(item.StatKey);
        bool visuallyOn = enabled && (forced || weight > 0);

        bool isCaveGod = item.ForcedKey == ThingsModConfig.BossCaveGodForced;
        string displayAct = isCaveGod
            ? $"{actName} / {ThingsConfigUiHelpers.GetGroupOrRoleDisplayName("THINGS_CFG_ACT_DEPTHS")}"
            : actName;
        string sharedActNote = isCaveGod
            ? (zh
                ? "\n说明：此 Boss 可同时在巢穴与深处出现；若同时强制了深处专属 Boss，深处将优先出现深处 Boss。"
                : "\nNote: Appears in both The Hive and The Depths. If a Depths-exclusive boss is also forced, that boss takes precedence in The Depths.")
            : item.ForcedKey == ThingsModConfig.BossImaginationBeastForced
                ? (zh
                    ? "\n说明：镇守「征程」长廊线尽头的终局 Boss。"
                    : "\nNote: Guards the end of the Corridor line in The Journey.")
                : item.ForcedKey == ThingsModConfig.BossSunAndMoonForced
                    ? (zh
                        ? "\n说明：镇守「征程」铁道线尽头的终局 Boss。"
                        : "\nNote: Guards the end of the Railway line in The Journey.")
                    : "";

        string statusLine = forced
            ? (zh ? "[gold]必定遭遇[/gold]" : "[gold]Forced[/gold]")
            : (visuallyOn ? (zh ? "[green]已启用[/green]" : "[green]Enabled[/green]") : (zh ? "[red]已关闭[/red]" : "[red]Disabled[/red]"));

        string controlsLine = ThingsModConfig.IsMobileModeEnabled
            ? (zh
                ? "[gold]轻触[/gold] 开关  ·  [aqua]长按 / 点调参[/aqua] 调参"
                : "[gold]Tap[/gold] Toggle  ·  [aqua]Long-press / Tune[/aqua] Tune")
            : (zh
                ? "[gold]左键[/gold] 开关  ·  [aqua]右键[/aqua] 调参"
                : "[gold]Left-click[/gold] Toggle  ·  [aqua]Right-click[/aqua] Tune");

        string desc = zh
            ? $"章节：{displayAct}\n状态：{statusLine}\n出现权重：{weight}%  ·  综合数值：{stat}%{sharedActNote}\n\n{controlsLine}"
            : $"Act: {displayAct}\nStatus: {statusLine}\nWeight: {weight}%  ·  Stats: {stat}%{sharedActNote}\n\n{controlsLine}";

        HoverTip? tip = ThingsConfigUiHelpers.TryCreateHoverTip(encounter?.Title, desc);
        if (tip.HasValue)
            ThingsConfigUiHelpers.ShowHoverTip(owner, tip.Value);
    }

    private Control CreateEncounterCard(EncounterConfigItem item)
    {
        EncounterModel? encounter = TrySafe(item.GetEncounter);
        string title = encounter != null
            ? ThingsConfigUiHelpers.SafeGetLocText(encounter.Title, item.Id)
            : item.Id;
        string roleName = ThingsConfigUiHelpers.GetGroupOrRoleDisplayName(item.RoleKey);

        Color roleAccent = item.RoleKey switch
        {
            "THINGS_CFG_ROLE_ELITE" => StsColors.gold,
            "THINGS_CFG_ROLE_WEAK" => StsColors.aqua,
            _ => new Color(0.87f, 0.81f, 0.69f, 1.0f),
        };

        var tile = new Control
        {
            Name = $"EncounterCard_{item.Id}",
            CustomMinimumSize = new Vector2(346f, 80f),
            SizeFlagsHorizontal = SizeFlags.ExpandFill,
            MouseFilter = MouseFilterEnum.Pass,
            FocusMode = FocusModeEnum.All,
            ClipContents = false,
        };
        _hoverTipOwners.Add(tile);

        // Sleek dark slate card with thin 2px border + crisp left role accent bar
        var cardPanel = new Panel
        {
            Name = "CardPanel",
            MouseFilter = MouseFilterEnum.Ignore,
        };
        cardPanel.SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
        if (_encOnStyle != null)
            cardPanel.AddThemeStyleboxOverride("panel", _encOnStyle);
        tile.AddChild(cardPanel);

        var contentMargin = new MarginContainer { MouseFilter = MouseFilterEnum.Ignore };
        contentMargin.SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
        contentMargin.AddThemeConstantOverride(ThemeConstants.MarginContainer.MarginLeft, 14);
        contentMargin.AddThemeConstantOverride(ThemeConstants.MarginContainer.MarginRight, 14);
        contentMargin.AddThemeConstantOverride(ThemeConstants.MarginContainer.MarginTop, 9);
        contentMargin.AddThemeConstantOverride(ThemeConstants.MarginContainer.MarginBottom, 9);
        tile.AddChild(contentMargin);

        var hbox = new HBoxContainer { MouseFilter = MouseFilterEnum.Ignore };
        hbox.AddThemeConstantOverride(ThemeConstants.BoxContainer.Separation, 11);
        contentMargin.AddChild(hbox);

        var accentBar = new ColorRect
        {
            Name = "RoleAccentBar",
            CustomMinimumSize = new Vector2(4f, 44f),
            SizeFlagsVertical = SizeFlags.ExpandFill,
            Color = roleAccent,
            MouseFilter = MouseFilterEnum.Ignore,
        };
        hbox.AddChild(accentBar);

        var leftCol = new VBoxContainer
        {
            SizeFlagsHorizontal = SizeFlags.ExpandFill,
            SizeFlagsVertical = SizeFlags.ShrinkCenter,
            MouseFilter = MouseFilterEnum.Ignore,
        };
        leftCol.AddThemeConstantOverride(ThemeConstants.BoxContainer.Separation, 2);
        hbox.AddChild(leftCol);

        MegaLabel titleLabel = ThingsConfigUiHelpers.CreateMegaLabel(
            title,
            20,
            StsColors.cream,
            bold: true,
            minFontSize: 14,
            outline: true,
            outlineSize: 3);
        titleLabel.CustomMinimumSize = new Vector2(170f, 26f);
        leftCol.AddChild(titleLabel);

        MegaLabel roleLabel = ThingsConfigUiHelpers.CreateMegaLabel(
            roleName,
            14,
            roleAccent,
            bold: false,
            minFontSize: 11,
            outline: true,
            outlineSize: 2);
        roleLabel.CustomMinimumSize = new Vector2(110f, 18f);
        leftCol.AddChild(roleLabel);

        var rightCol = new VBoxContainer
        {
            SizeFlagsHorizontal = SizeFlags.ShrinkEnd,
            SizeFlagsVertical = SizeFlags.ShrinkCenter,
            Alignment = BoxContainer.AlignmentMode.Center,
            MouseFilter = MouseFilterEnum.Ignore,
        };
        rightCol.AddThemeConstantOverride(ThemeConstants.BoxContainer.Separation, 4);
        hbox.AddChild(rightCol);

        PanelContainer offPill = ThingsConfigUiHelpers.CreateBadgePill(
            ThingsConfigUiHelpers.Loc("THINGS_CFG_STATE_OFF", "已关闭", "OFF"),
            OffPillBg,
            OffPillText,
            12,
            out _);
        offPill.SizeFlagsHorizontal = SizeFlags.ShrinkEnd;
        rightCol.AddChild(offPill);

        PanelContainer weightPill = ThingsConfigUiHelpers.CreateBadgePill(
            "",
            new Color(0.08f, 0.25f, 0.28f, 0.94f),
            StsColors.aqua,
            12,
            out MegaLabel weightLabel);
        weightPill.SizeFlagsHorizontal = SizeFlags.ShrinkEnd;
        rightCol.AddChild(weightPill);

        PanelContainer statPill = ThingsConfigUiHelpers.CreateBadgePill(
            "",
            new Color(0.34f, 0.15f, 0.13f, 0.94f),
            new Color(1.0f, 0.74f, 0.60f, 1.0f),
            12,
            out MegaLabel statLabel);
        statPill.SizeFlagsHorizontal = SizeFlags.ShrinkEnd;
        rightCol.AddChild(statPill);

        MegaLabel defaultLabel = ThingsConfigUiHelpers.CreateMegaLabel(
            "100%",
            15,
            new Color(0.76f, 0.80f, 0.84f, 0.82f),
            bold: false,
            minFontSize: 12,
            hAlign: HorizontalAlignment.Right,
            outline: true,
            outlineSize: 2);
        defaultLabel.CustomMinimumSize = new Vector2(54f, 20f);
        rightCol.AddChild(defaultLabel);

        PanelContainer mobileTuneBtn = CreateMobileTuneButton(
            new Vector2(78f, 36f),
            () => _tuningPopup.OpenForEncounter(item),
            out MegaLabel mobileTuneLabel);
        mobileTuneBtn.SizeFlagsHorizontal = SizeFlags.ShrinkEnd;
        mobileTuneBtn.SizeFlagsVertical = SizeFlags.ShrinkCenter;
        mobileTuneBtn.Visible = ThingsModConfig.IsMobileModeEnabled;
        hbox.AddChild(mobileTuneBtn);

        NSelectionReticle? reticle = RegisterReticle(ThingsConfigUiHelpers.AttachSelectionReticle(tile, 3f));
        bool hovered = false;

        void ApplyStyle()
        {
            bool enabled = ThingsModConfig.IsEnabled(item.EnabledKey);
            int weight = ThingsModConfig.GetInt(item.WeightKey);
            int stat = ThingsModConfig.GetInt(item.StatKey);
            bool active = enabled && weight > 0;
            bool mobile = ThingsModConfig.IsMobileModeEnabled;

            mobileTuneBtn.Visible = mobile;
            if (mobile)
                mobileTuneLabel.Text = ThingsConfigUiHelpers.Loc("THINGS_CFG_MOBILE_TUNE_BTN", "调参", "Tune");
            hbox.AddThemeConstantOverride(ThemeConstants.BoxContainer.Separation, mobile ? 8 : 11);
            titleLabel.CustomMinimumSize = mobile ? new Vector2(116f, 26f) : new Vector2(170f, 26f);
            defaultLabel.CustomMinimumSize = mobile ? new Vector2(44f, 20f) : new Vector2(54f, 20f);

            StyleBoxFlat? panelStyle = active
                ? (hovered ? _encOnHoverStyle : _encOnStyle)
                : (hovered ? _encOffHoverStyle : _encOffStyle);
            if (panelStyle != null)
                cardPanel.AddThemeStyleboxOverride("panel", panelStyle);

            accentBar.Color = active ? roleAccent : new Color(0.32f, 0.35f, 0.40f, 0.55f);

            titleLabel.AddThemeColorOverride(ThemeConstants.Label.FontColor, active ? StsColors.cream : MutedText);
            roleLabel.AddThemeColorOverride(ThemeConstants.Label.FontColor, active ? roleAccent : MutedText);

            offPill.Visible = !active;
            bool showWeight = weight != 100 && enabled;
            bool showStat = stat != 100;
            weightPill.Visible = showWeight;
            if (showWeight)
            {
                weightLabel.Text = ThingsConfigUiHelpers.LocFormatted(
                    "THINGS_CFG_BADGE_WEIGHT", "权重 {0}", "Wt {0}", $"{weight}%");
            }

            statPill.Visible = showStat;
            if (showStat)
            {
                statLabel.Text = ThingsConfigUiHelpers.LocFormatted(
                    "THINGS_CFG_BADGE_STAT", "数值 {0}", "Stat {0}", $"{stat}%");
                bool buffed = stat > 100;
                StyleBoxFlat? pillStyle = buffed ? _statBuffedPillStyle : _statNerfedPillStyle;
                if (pillStyle != null)
                    statPill.AddThemeStyleboxOverride("panel", pillStyle);
                statLabel.AddThemeColorOverride(
                    ThemeConstants.Label.FontColor,
                    buffed ? new Color(1.0f, 0.74f, 0.60f, 1.0f) : StsColors.aqua);
            }

            defaultLabel.Visible = active && !showWeight && !showStat;
        }

        ThingsConfigUiHelpers.AttachClickAndHoverHandlers(
            tile,
            isInteractiveForHover: () => true,
            onHoverVisualChanged: isHov =>
            {
                hovered = isHov;
                SetReticleSelected(reticle, isHov);
                ApplyStyle();
            },
            onShowHoverTip: () => ShowEncounterHoverTip(tile, item, encounter, roleName),
            onLeftClick: () =>
            {
                if (!ThingsModConfig.CanEdit(item.EnabledKey))
                    return;

                bool currentlyEnabled = ThingsModConfig.IsEnabled(item.EnabledKey);
                int currentWeight = ThingsModConfig.GetInt(item.WeightKey);
                if (!currentlyEnabled || currentWeight == 0)
                {
                    if (currentWeight == 0 && ThingsModConfig.CanEdit(item.WeightKey))
                    {
                        ThingsModConfig.SetValues(new Dictionary<string, object?>
                        {
                            [item.EnabledKey] = true,
                            [item.WeightKey] = 100,
                        });
                    }
                    else
                    {
                        ThingsModConfig.SetValue(item.EnabledKey, true);
                    }
                }
                else
                {
                    ThingsModConfig.SetValue(item.EnabledKey, false);
                }
                ThingsModConfig.Save();
            },
            onRightClick: () => _tuningPopup.OpenForEncounter(item));

        _refreshActions.Add(ApplyStyle);
        return tile;
    }

    private void ShowEncounterHoverTip(Control owner, EncounterConfigItem item, EncounterModel? encounter, string roleName)
    {
        bool zh = ThingsConfigUiHelpers.IsChinese();
        bool enabled = ThingsModConfig.IsEnabled(item.EnabledKey);
        int weight = ThingsModConfig.GetInt(item.WeightKey);
        int stat = ThingsModConfig.GetInt(item.StatKey);

        string monstersLine = "";
        if (encounter != null)
        {
            List<string> monsterNames = [];
            try
            {
                foreach (MonsterModel monster in encounter.AllPossibleMonsters)
                {
                    string mName = ThingsConfigUiHelpers.SafeGetLocText(monster.Title, monster.Id.Entry);
                    if (!monsterNames.Contains(mName))
                        monsterNames.Add(mName);
                }
            }
            catch (Exception)
            {
                // Ignore if canonical monster list unavailable.
            }

            if (monsterNames.Count > 0)
            {
                string sep = zh ? "、" : ", ";
                monstersLine = (zh ? "包含敌人：" : "Monsters: ") + string.Join(sep, monsterNames) + "\n";
            }
        }

        string status = enabled && weight > 0
            ? (zh ? "[green]已启用[/green]" : "[green]Enabled[/green]")
            : (zh ? "[red]已关闭[/red]" : "[red]Disabled[/red]");
        string controlsLine = ThingsModConfig.IsMobileModeEnabled
            ? (zh
                ? "[gold]轻触[/gold] 开关  ·  [aqua]长按 / 点调参[/aqua] 调参"
                : "[gold]Tap[/gold] Toggle  ·  [aqua]Long-press / Tune[/aqua] Tune")
            : (zh
                ? "[gold]左键[/gold] 开关  ·  [aqua]右键[/aqua] 调参"
                : "[gold]Left-click[/gold] Toggle  ·  [aqua]Right-click[/aqua] Tune");

        string desc = zh
            ? $"{monstersLine}类型：{roleName}  ·  状态：{status}\n出现权重：{weight}%  ·  综合数值：{stat}%\n\n{controlsLine}"
            : $"{monstersLine}Role: {roleName}  ·  Status: {status}\nWeight: {weight}%  ·  Stats: {stat}%\n\n{controlsLine}";

        HoverTip? tip = ThingsConfigUiHelpers.TryCreateHoverTip(encounter?.Title, desc);
        if (tip.HasValue)
            ThingsConfigUiHelpers.ShowHoverTip(owner, tip.Value);
    }

    // ==================== Tab 2: Relics & Potions (Frameless Vanilla Gallery) ====================

    private void BuildTab2Items()
    {
        VBoxContainer panel = _tabPanels[2];

        PanelContainer itemsHint = CreateHintBanner("", out MegaLabel itemsHintLabel);
        panel.AddChild(itemsHint);
        _refreshActions.Add(() =>
        {
            string hintText = ThingsModConfig.IsMobileModeEnabled
                ? ThingsConfigUiHelpers.Loc(
                    "THINGS_CFG_HINT_ITEMS_MOBILE",
                    "轻触遗物或药水图块开关启用状态（关闭后变灰熄灭） · 长按图块查看完整游戏内说明",
                    "Tap any relic or potion tile to toggle ON/OFF · Long-press any tile for full in-game tooltips")
                : ThingsConfigUiHelpers.Loc(
                    "THINGS_CFG_HINT_ITEMS",
                    "点击遗物或药水图块开关启用状态（关闭后变灰熄灭） · 悬停查看完整游戏内说明",
                    "Click any relic or potion tile to toggle ON/OFF · Hover for full in-game tooltips");
            itemsHintLabel.SetTextAutoSize(hintText);
        });

        // Relics section (wrapped open frameless NRelicCollection gallery)
        panel.AddChild(CreateSectionHeader(
            ThingsConfigUiHelpers.Loc("THINGS_CFG_SEC_RELICS", "涅奥起始遗物", "Neow Starting Relics"),
            out MegaLabel relicsCountLabel));

        var relicsMargin = new MarginContainer { MouseFilter = MouseFilterEnum.Pass };
        relicsMargin.AddThemeConstantOverride(ThemeConstants.MarginContainer.MarginTop, 6);
        relicsMargin.AddThemeConstantOverride(ThemeConstants.MarginContainer.MarginBottom, 6);
        panel.AddChild(relicsMargin);

        var relicsRows = new VBoxContainer
        {
            Name = "RelicsGalleryRows",
            MouseFilter = MouseFilterEnum.Pass,
        };
        relicsRows.AddThemeConstantOverride(ThemeConstants.BoxContainer.Separation, 18);
        relicsMargin.AddChild(relicsRows);

        int relicRowIndex = 0;
        foreach (RelicConfigItem[] chunk in ThingsSettingsCatalog.Relics.Chunk(RelicsPerRow))
        {
            var relicsRow = new HBoxContainer
            {
                Name = relicRowIndex == 0 ? "RelicsGalleryRow" : $"RelicsGalleryRow{relicRowIndex}",
                Alignment = BoxContainer.AlignmentMode.Center,
                MouseFilter = MouseFilterEnum.Pass,
            };
            relicsRow.AddThemeConstantOverride(ThemeConstants.BoxContainer.Separation, 32);
            relicsRows.AddChild(relicsRow);

            foreach (RelicConfigItem relic in chunk)
                relicsRow.AddChild(CreateRelicTile(relic));

            relicRowIndex++;
        }

        _refreshActions.Add(() =>
        {
            int on = ThingsSettingsCatalog.Relics.Count(r => ThingsModConfig.IsEnabled(r.EnabledKey));
            relicsCountLabel.SetTextAutoSize($"{on} / {ThingsSettingsCatalog.Relics.Count}");
        });

        // Potions section header with master PotionsEnabled tickbox
        var potionsHeaderRow = new HBoxContainer { MouseFilter = MouseFilterEnum.Pass };
        potionsHeaderRow.AddThemeConstantOverride(ThemeConstants.BoxContainer.Separation, 12);

        MegaLabel potionsSecTitle = ThingsConfigUiHelpers.CreateMegaLabel(
            ThingsConfigUiHelpers.Loc("THINGS_CFG_SEC_POTIONS", "模组药水", "Mod Potions"),
            24,
            StsColors.gold,
            bold: true,
            minFontSize: 18);
        potionsSecTitle.CustomMinimumSize = new Vector2(180f, 44f);
        potionsHeaderRow.AddChild(potionsSecTitle);

        MegaLabel potionsCountLabel = ThingsConfigUiHelpers.CreateMegaLabel(
            "",
            18,
            DimSubText,
            bold: false,
            minFontSize: 13);
        potionsCountLabel.CustomMinimumSize = new Vector2(110f, 44f);
        potionsHeaderRow.AddChild(potionsCountLabel);

        var potionsSpacer = new Control { SizeFlagsHorizontal = SizeFlags.ExpandFill, MouseFilter = MouseFilterEnum.Ignore };
        potionsHeaderRow.AddChild(potionsSpacer);

        MegaLabel potionsMasterLabel = ThingsConfigUiHelpers.CreateMegaLabel(
            ThingsConfigUiHelpers.Loc("STS2_THINGS-POTIONS_ENABLED.title", "启用模组自制药水", "Enable Mod Potions"),
            20,
            StsColors.cream,
            bold: false,
            minFontSize: 14,
            hAlign: HorizontalAlignment.Right);
        potionsMasterLabel.CustomMinimumSize = new Vector2(240f, 44f);
        potionsHeaderRow.AddChild(potionsMasterLabel);

        NTickbox potionsMasterTickbox = ThingsConfigUiHelpers.CreateVanillaTickbox(
            ThingsModConfig.IsEnabled(ThingsModConfig.PotionsEnabled),
            ticked =>
            {
                ThingsConfigUiHelpers.DismissPinnedHoverTip();
                if (!ThingsModConfig.CanEdit(ThingsModConfig.PotionsEnabled))
                    return;
                ThingsModConfig.SetValue(ThingsModConfig.PotionsEnabled, ticked);
                ThingsModConfig.Save();
            },
            out Action<bool> setPotionsMasterSilent);
        potionsHeaderRow.AddChild(potionsMasterTickbox);
        LocString potionsMasterTitleLoc = new(ThingsConfigUiHelpers.SettingsUiTable, "STS2_THINGS-POTIONS_ENABLED.title");
        string potionsMasterDesc = ThingsConfigUiHelpers.Loc(
            "STS2_THINGS-POTIONS_ENABLED.hover.desc",
            "关闭后，所有本模组自制药水不再出现在奖励、商店、事件或随机生成池中。",
            "Disabling removes all STS2_Things potions from rewards, shops, events, and random pools.");
        AttachMasterHoverTip(potionsMasterTickbox, potionsMasterTitleLoc, potionsMasterDesc);
        _hoverTipOwners.Add(potionsMasterLabel);
        AttachMobileTapHoverTip(potionsMasterLabel, potionsMasterLabel, potionsMasterTitleLoc, potionsMasterDesc);

        var potionsHeaderWrap = new VBoxContainer { MouseFilter = MouseFilterEnum.Pass };
        potionsHeaderWrap.AddThemeConstantOverride(ThemeConstants.BoxContainer.Separation, 6);
        potionsHeaderWrap.AddChild(potionsHeaderRow);
        potionsHeaderWrap.AddChild(ThingsConfigUiHelpers.CreateFeatheredGoldDivider(4f));
        panel.AddChild(potionsHeaderWrap);

        // Open NPotionLab-style gallery (6 columns for 16+ potions, 5 columns otherwise; zero boxes around bottles)
        bool useSixCols = ThingsSettingsCatalog.Potions.Count >= 16;
        var potionsMargin = new MarginContainer { MouseFilter = MouseFilterEnum.Pass };
        potionsMargin.AddThemeConstantOverride(ThemeConstants.MarginContainer.MarginTop, 6);
        potionsMargin.AddThemeConstantOverride(ThemeConstants.MarginContainer.MarginBottom, 10);
        panel.AddChild(potionsMargin);

        var potionsCenter = new CenterContainer { MouseFilter = MouseFilterEnum.Pass };
        potionsMargin.AddChild(potionsCenter);

        var potionGrid = new GridContainer
        {
            Name = "PotionsGrid",
            Columns = useSixCols ? 6 : 5,
            MouseFilter = MouseFilterEnum.Pass,
        };
        potionGrid.AddThemeConstantOverride("h_separation", useSixCols ? 16 : 28);
        potionGrid.AddThemeConstantOverride("v_separation", 22);
        potionsCenter.AddChild(potionGrid);

        foreach (PotionConfigItem potion in ThingsSettingsCatalog.Potions)
            potionGrid.AddChild(CreatePotionTile(potion, useSixCols ? 170f : 196f));

        _refreshActions.Add(() =>
        {
            bool masterOn = ThingsModConfig.IsEnabled(ThingsModConfig.PotionsEnabled);
            bool canEdit = ThingsModConfig.CanEdit(ThingsModConfig.PotionsEnabled);
            setPotionsMasterSilent(masterOn);
            potionsMasterTickbox.SetEnabled(canEdit);
            potionsMasterLabel.Modulate = canEdit ? Colors.White : MutedText;
            int enabledCount = masterOn
                ? ThingsSettingsCatalog.Potions.Count(p => ThingsModConfig.IsEnabled(p.EnabledKey))
                : 0;
            potionsCountLabel.SetTextAutoSize($"{enabledCount} / {ThingsSettingsCatalog.Potions.Count}");
        });
    }

    private Control CreateRelicTile(RelicConfigItem item)
    {
        RelicModel? canonical = TrySafe(item.GetRelic);
        RelicModel? mutableRelic = canonical?.ToMutable();
        string relicName = canonical != null
            ? ThingsConfigUiHelpers.SafeGetLocText(canonical.Title, item.Id)
            : item.Id;

        // Frameless NRelicCollection-style entry: zero outer card/box.
        var tile = new Control
        {
            Name = $"RelicTile_{item.Id}",
            CustomMinimumSize = new Vector2(240f, 142f),
            MouseFilter = MouseFilterEnum.Pass,
            FocusMode = FocusModeEnum.All,
            ClipContents = false,
        };
        _hoverTipOwners.Add(tile);

        var vbox = new VBoxContainer
        {
            Alignment = BoxContainer.AlignmentMode.Center,
            MouseFilter = MouseFilterEnum.Ignore,
        };
        vbox.SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
        vbox.AddThemeConstantOverride(ThemeConstants.BoxContainer.Separation, 4);
        tile.AddChild(vbox);

        var iconRow = new CenterContainer
        {
            CustomMinimumSize = new Vector2(0f, 90f),
            MouseFilter = MouseFilterEnum.Ignore,
        };
        vbox.AddChild(iconRow);

        var iconFrame = new Control
        {
            Name = "RelicIconFrame",
            CustomMinimumSize = new Vector2(84f, 84f),
            MouseFilter = MouseFilterEnum.Ignore,
            ClipContents = false,
        };
        iconRow.AddChild(iconFrame);

        var iconCenter = new CenterContainer { MouseFilter = MouseFilterEnum.Ignore };
        iconCenter.SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
        iconFrame.AddChild(iconCenter);

        NRelic? nRelic = mutableRelic != null ? TrySafe(() => NRelic.Create(mutableRelic, NRelic.IconSize.Small)) : null;
        Material? originalRelicMat = null;
        if (nRelic != null)
        {
            nRelic.CustomMinimumSize = new Vector2(84f, 84f);
            nRelic.PivotOffset = new Vector2(42f, 42f);
            nRelic.Resized += () => nRelic.PivotOffset = nRelic.Size * 0.5f;
            nRelic.MouseFilter = MouseFilterEnum.Ignore;
            nRelic.FocusMode = FocusModeEnum.None;
            iconCenter.AddChild(nRelic);
        }

        NSelectionReticle? reticle = RegisterReticle(ThingsConfigUiHelpers.AttachSelectionReticle(iconFrame, 6f));

        MegaLabel nameLabel = ThingsConfigUiHelpers.CreateMegaLabel(
            relicName,
            19,
            StsColors.cream,
            bold: true,
            minFontSize: 14,
            hAlign: HorizontalAlignment.Center,
            outline: true,
            outlineSize: 4);
        nameLabel.CustomMinimumSize = new Vector2(232f, 24f);
        vbox.AddChild(nameLabel);

        var tagsRow = new HBoxContainer
        {
            Alignment = BoxContainer.AlignmentMode.Center,
            MouseFilter = MouseFilterEnum.Ignore,
        };
        tagsRow.AddThemeConstantOverride(ThemeConstants.BoxContainer.Separation, 6);
        vbox.AddChild(tagsRow);

        PanelContainer neowPill = ThingsConfigUiHelpers.CreateBadgePill(
            ThingsConfigUiHelpers.Loc("THINGS_CFG_TAG_NEOW", "涅奥", "Neow"),
            new Color(0.10f, 0.22f, 0.34f, 0.92f),
            StsColors.blue,
            11,
            out _);
        tagsRow.AddChild(neowPill);

        PanelContainer offPill = ThingsConfigUiHelpers.CreateBadgePill(
            ThingsConfigUiHelpers.Loc("THINGS_CFG_STATE_OFF", "已关闭", "OFF"),
            OffPillBg,
            OffPillText,
            11,
            out _);
        tagsRow.AddChild(offPill);

        Tween? scaleTween = null;

        void ApplyRelicVisualState()
        {
            bool enabled = ThingsModConfig.IsEnabled(item.EnabledKey);

            nameLabel.AddThemeColorOverride(ThemeConstants.Label.FontColor, enabled ? StsColors.cream : MutedText);
            offPill.Visible = !enabled;

            if (nRelic != null && GodotObject.IsInstanceValid(nRelic) && nRelic.IsNodeReady())
            {
                if (nRelic.Icon != null)
                {
                    nRelic.Icon.Material = enabled ? originalRelicMat : _dimHsvMat;
                    nRelic.Icon.Modulate = enabled ? Colors.White : new Color(0.76f, 0.78f, 0.84f, 0.85f);
                }
                if (nRelic.Outline != null)
                    nRelic.Outline.Modulate = enabled ? Colors.White : new Color(0.4f, 0.4f, 0.45f, 0.45f);
            }
        }

        ThingsConfigUiHelpers.AttachClickAndHoverHandlers(
            tile,
            isInteractiveForHover: () => ThingsModConfig.CanEdit(item.EnabledKey),
            onHoverVisualChanged: isHov =>
            {
                SetReticleSelected(reticle, isHov);
                if (nRelic != null)
                    scaleTween = TweenScale(nRelic, scaleTween, isHov ? 1.18f : 1.0f, isHov ? 0.10 : 0.22);
                ApplyRelicVisualState();
            },
            onShowHoverTip: () =>
            {
                if (mutableRelic != null)
                    ThingsConfigUiHelpers.ShowHoverTips(tile, mutableRelic.HoverTips);
            },
            onLeftClick: () =>
            {
                if (!ThingsModConfig.CanEdit(item.EnabledKey))
                    return;
                ThingsModConfig.SetValue(item.EnabledKey, !ThingsModConfig.IsEnabled(item.EnabledKey));
                ThingsModConfig.Save();
            });

        if (nRelic != null)
        {
            nRelic.Ready += () =>
            {
                nRelic.PivotOffset = nRelic.Size * 0.5f;
                if (nRelic.Icon != null)
                {
                    originalRelicMat = nRelic.Icon.Material;
                    nRelic.Icon.MouseFilter = MouseFilterEnum.Ignore;
                }
                if (nRelic.Outline != null)
                    nRelic.Outline.MouseFilter = MouseFilterEnum.Ignore;
                ApplyRelicVisualState();
            };
        }

        _refreshActions.Add(ApplyRelicVisualState);
        return tile;
    }

    private Control CreatePotionTile(PotionConfigItem item, float tileWidth = 196f)
    {
        PotionModel? canonical = TrySafe(item.GetPotion);
        PotionModel? mutablePotion = canonical?.ToMutable();
        string potionName = canonical != null
            ? ThingsConfigUiHelpers.SafeGetLocText(canonical.Title, item.Id)
            : item.Id;
        (string poolLabel, Color poolAccent) = ThingsConfigUiHelpers.GetPotionPoolStyle(item.PoolGroupKey);

        // Frameless NPotionLab-style entry: zero outer card/box around the bottle.
        var tile = new Control
        {
            Name = $"PotionTile_{item.Id}",
            CustomMinimumSize = new Vector2(tileWidth, 128f),
            MouseFilter = MouseFilterEnum.Pass,
            FocusMode = FocusModeEnum.All,
            ClipContents = false,
        };
        _hoverTipOwners.Add(tile);

        var vbox = new VBoxContainer
        {
            Alignment = BoxContainer.AlignmentMode.Center,
            MouseFilter = MouseFilterEnum.Ignore,
        };
        vbox.SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
        vbox.AddThemeConstantOverride(ThemeConstants.BoxContainer.Separation, 4);
        tile.AddChild(vbox);

        // Center: real vanilla NPotion inside CenterContainer (overrides potion.tscn's -960,-540 offsets!)
        var iconRow = new CenterContainer
        {
            CustomMinimumSize = new Vector2(0f, 76f),
            MouseFilter = MouseFilterEnum.Ignore,
        };
        vbox.AddChild(iconRow);

        var iconFrame = new Control
        {
            Name = "PotionIconFrame",
            CustomMinimumSize = new Vector2(72f, 72f),
            MouseFilter = MouseFilterEnum.Ignore,
            ClipContents = false,
        };
        iconRow.AddChild(iconFrame);

        var iconCenter = new CenterContainer { MouseFilter = MouseFilterEnum.Ignore };
        iconCenter.SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
        iconFrame.AddChild(iconCenter);

        NPotion? nPotion = mutablePotion != null ? TrySafe(() => NPotion.Create(mutablePotion)) : null;
        if (nPotion != null)
        {
            nPotion.CustomMinimumSize = new Vector2(72f, 72f);
            nPotion.PivotOffset = new Vector2(36f, 36f);
            nPotion.Resized += () => nPotion.PivotOffset = nPotion.Size * 0.5f;
            nPotion.MouseFilter = MouseFilterEnum.Ignore;
            nPotion.FocusMode = FocusModeEnum.None;
            iconCenter.AddChild(nPotion);
        }

        NSelectionReticle? reticle = RegisterReticle(ThingsConfigUiHelpers.AttachSelectionReticle(iconFrame, 6f));

        MegaLabel nameLabel = ThingsConfigUiHelpers.CreateMegaLabel(
            potionName,
            17,
            StsColors.cream,
            bold: true,
            minFontSize: 12,
            hAlign: HorizontalAlignment.Center,
            outline: true,
            outlineSize: 4);
        nameLabel.CustomMinimumSize = new Vector2(tileWidth - 6f, 22f);
        vbox.AddChild(nameLabel);

        var poolRow = new HBoxContainer
        {
            Alignment = BoxContainer.AlignmentMode.Center,
            MouseFilter = MouseFilterEnum.Ignore,
        };
        poolRow.AddThemeConstantOverride(ThemeConstants.BoxContainer.Separation, 4);
        vbox.AddChild(poolRow);

        PanelContainer poolPill = ThingsConfigUiHelpers.CreateBadgePill(
            poolLabel,
            new Color(poolAccent.R * 0.22f, poolAccent.G * 0.22f, poolAccent.B * 0.22f, 0.90f),
            poolAccent,
            11,
            out _);
        poolRow.AddChild(poolPill);

        PanelContainer? coopPill = null;
        if (item.IsCoopOnly)
        {
            coopPill = ThingsConfigUiHelpers.CreateBadgePill(
                ThingsConfigUiHelpers.Loc("THINGS_CFG_TAG_COOP", "多人", "Co-op"),
                new Color(0.09f, 0.23f, 0.38f, 0.94f),
                StsColors.blue,
                11,
                out _);
            poolRow.AddChild(coopPill);
        }

        // Upper-right overlay OFF pill when extinguished.
        PanelContainer offPill = ThingsConfigUiHelpers.CreateBadgePill(
            ThingsConfigUiHelpers.Loc("THINGS_CFG_STATE_OFF", "已关闭", "OFF"),
            OffPillBg,
            OffPillText,
            11,
            out _);
        offPill.AnchorLeft = 1f;
        offPill.AnchorRight = 1f;
        offPill.AnchorTop = 0f;
        offPill.AnchorBottom = 0f;
        offPill.OffsetLeft = -66f;
        offPill.OffsetRight = -6f;
        offPill.OffsetTop = 2f;
        offPill.OffsetBottom = 24f;
        offPill.GrowHorizontal = GrowDirection.Begin;
        tile.AddChild(offPill);

        Tween? scaleTween = null;
        Color? originalOutlineModulate = null;

        void ApplyPotionVisualState()
        {
            bool masterOn = ThingsModConfig.IsEnabled(ThingsModConfig.PotionsEnabled);
            bool itemOn = ThingsModConfig.IsEnabled(item.EnabledKey);
            bool active = masterOn && itemOn;

            nameLabel.AddThemeColorOverride(ThemeConstants.Label.FontColor, active ? StsColors.cream : MutedText);
            Color pillMod = active ? Colors.White : new Color(0.65f, 0.67f, 0.72f, 0.72f);
            poolPill.Modulate = pillMod;
            if (coopPill != null)
                coopPill.Modulate = pillMod;
            offPill.Visible = !active;

            if (nPotion != null && GodotObject.IsInstanceValid(nPotion) && nPotion.IsNodeReady())
            {
                if (nPotion.Image != null)
                {
                    nPotion.Image.Material = active ? null : _dimHsvMat;
                    nPotion.Image.Modulate = active ? Colors.White : new Color(0.75f, 0.78f, 0.84f, 0.82f);
                }
                if (nPotion.Outline != null)
                {
                    bool hasOutline = nPotion.Outline.Texture != null;
                    nPotion.Outline.Visible = hasOutline;
                    if (hasOutline)
                    {
                        Color baseOutline = originalOutlineModulate ?? nPotion.Outline.Modulate;
                        nPotion.Outline.Modulate = active
                            ? baseOutline
                            : new Color(baseOutline.R, baseOutline.G, baseOutline.B, baseOutline.A * 0.45f);
                    }
                }
            }
        }

        if (nPotion != null)
        {
            nPotion.Ready += () =>
            {
                nPotion.PivotOffset = nPotion.Size * 0.5f;
                if (nPotion.Image != null)
                    nPotion.Image.MouseFilter = MouseFilterEnum.Ignore;
                if (nPotion.Outline != null)
                {
                    originalOutlineModulate = nPotion.Outline.Modulate;
                    nPotion.Outline.MouseFilter = MouseFilterEnum.Ignore;
                }
                ApplyPotionVisualState();
            };
        }

        ThingsConfigUiHelpers.AttachClickAndHoverHandlers(
            tile,
            isInteractiveForHover: () =>
                ThingsModConfig.IsEnabled(ThingsModConfig.PotionsEnabled) &&
                ThingsModConfig.CanEdit(item.EnabledKey),
            onHoverVisualChanged: isHov =>
            {
                SetReticleSelected(reticle, isHov);
                if (nPotion != null)
                    scaleTween = TweenScale(nPotion, scaleTween, isHov ? 1.18f : 1.0f, isHov ? 0.10 : 0.22);
                ApplyPotionVisualState();
            },
            onShowHoverTip: () =>
            {
                if (mutablePotion != null)
                    ThingsConfigUiHelpers.ShowHoverTips(tile, mutablePotion.HoverTips);
            },
            onLeftClick: () =>
            {
                if (!ThingsModConfig.IsEnabled(ThingsModConfig.PotionsEnabled) ||
                    !ThingsModConfig.CanEdit(item.EnabledKey))
                    return;
                ThingsModConfig.SetValue(item.EnabledKey, !ThingsModConfig.IsEnabled(item.EnabledKey));
                ThingsModConfig.Save();
            });

        _refreshActions.Add(ApplyPotionVisualState);
        return tile;
    }

    // ==================== Tab 3: Events (38 Horizontal Art Banner Strips) ====================

    private void BuildTab3Events()
    {
        VBoxContainer panel = _tabPanels[3];

        PanelContainer eventsHint = CreateHintBanner("", out MegaLabel eventsHintLabel);
        panel.AddChild(eventsHint);
        _refreshActions.Add(() =>
        {
            string hintText = ThingsModConfig.IsMobileModeEnabled
                ? ThingsConfigUiHelpers.Loc(
                    "THINGS_CFG_HINT_EVENT_MOBILE",
                    "轻触事件横幅开关（熄灭/点亮） · 点右侧「调参」按钮或长按调节出现权重 · 概率实时重算",
                    "Tap any event banner to toggle ON/OFF · Tap Tune or long-press to adjust weight · Live act share updates instantly")
                : ThingsConfigUiHelpers.Loc(
                    "THINGS_CFG_HINT_EVENTS",
                    "左键点击事件横幅开关（熄灭/点亮） · 右键点击调节出现权重 · 右侧百分比按当前池实时重算",
                    "Left-click any event banner to toggle ON/OFF · Right-click to tune weight · Live act share updates instantly");
            eventsHintLabel.SetTextAutoSize(hintText);
        });

        var groupOrder = new List<string>();
        var grouped = new Dictionary<string, List<EventConfigItem>>(StringComparer.Ordinal);
        foreach (EventConfigItem ev in ThingsSettingsCatalog.Events)
        {
            if (!grouped.TryGetValue(ev.GroupKey, out List<EventConfigItem>? list))
            {
                list = [];
                grouped[ev.GroupKey] = list;
                groupOrder.Add(ev.GroupKey);
            }
            list.Add(ev);
        }

        foreach (string groupKey in groupOrder)
        {
            List<EventConfigItem> items = grouped[groupKey];
            panel.AddChild(CreateSectionHeader(
                ThingsConfigUiHelpers.GetGroupOrRoleDisplayName(groupKey),
                out MegaLabel groupCountLabel));

            var stripList = new VBoxContainer
            {
                Name = $"EventList_{groupKey}",
                MouseFilter = MouseFilterEnum.Pass,
            };
            stripList.AddThemeConstantOverride(ThemeConstants.BoxContainer.Separation, 12);
            panel.AddChild(stripList);

            foreach (EventConfigItem item in items)
                stripList.AddChild(CreateEventBannerStrip(item));

            _refreshActions.Add(() =>
            {
                int on = items.Count(e => ThingsModConfig.IsEnabled(e.EnabledKey) && ThingsModConfig.GetInt(e.WeightKey) > 0);
                groupCountLabel.SetTextAutoSize($"{on} / {items.Count}");
            });
        }
    }

    private Control CreateEventBannerStrip(EventConfigItem item)
    {
        EventModel? evModel = TrySafe(item.GetEvent);
        string title = evModel != null
            ? ThingsConfigUiHelpers.SafeGetLocText(evModel.Title, item.Id)
            : item.Id;

        var stripFrame = new Control
        {
            Name = $"EventStrip_{item.Id}",
            CustomMinimumSize = new Vector2(1060f, 86f),
            SizeFlagsHorizontal = SizeFlags.ExpandFill,
            ClipContents = false,
            MouseFilter = MouseFilterEnum.Pass,
            FocusMode = FocusModeEnum.All,
        };
        _hoverTipOwners.Add(stripFrame);

        // Plain Control with ClipContents=true (never nested ClipChildren inside Mask's ClipChildrenMode.Only).
        var layerHost = new Control
        {
            Name = "BannerClipHost",
            AnchorLeft = 0f,
            AnchorRight = 1f,
            AnchorTop = 0f,
            AnchorBottom = 1f,
            OffsetLeft = 2f,
            OffsetRight = -2f,
            OffsetTop = 2f,
            OffsetBottom = -2f,
            ClipContents = true,
            MouseFilter = MouseFilterEnum.Ignore,
        };
        stripFrame.AddChild(layerHost);

        var darkBack = new ColorRect
        {
            Name = "DarkBacking",
            Color = new Color(0.05f, 0.06f, 0.08f, 0.94f),
            MouseFilter = MouseFilterEnum.Ignore,
        };
        darkBack.SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
        layerHost.AddChild(darkBack);

        // Layer 1: Event illustration banner
        string? bannerPath = TrySafe(() => ThingsSettingsCatalog.ResolveEventBannerPath(item));
        var bgArt = new TextureRect
        {
            Name = "EventArt",
            Texture = ThingsConfigUiHelpers.TryLoadTexture(bannerPath),
            ExpandMode = TextureRect.ExpandModeEnum.IgnoreSize,
            StretchMode = TextureRect.StretchModeEnum.KeepAspectCovered,
            MouseFilter = MouseFilterEnum.Ignore,
        };
        bgArt.SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
        layerHost.AddChild(bgArt);

        // Layer 2: Horizontal smoky gradient veil for high readability on left & right while letting center art shine
        var veil = new TextureRect
        {
            Name = "EventVeil",
            Texture = _eventVeilTexture,
            ExpandMode = TextureRect.ExpandModeEnum.IgnoreSize,
            StretchMode = TextureRect.StretchModeEnum.Scale,
            MouseFilter = MouseFilterEnum.Ignore,
        };
        veil.SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
        layerHost.AddChild(veil);

        // Extra extinguish scrim when OFF
        var offScrim = new ColorRect
        {
            Name = "OffScrim",
            Color = new Color(0.03f, 0.04f, 0.06f, 0.28f),
            Visible = false,
            MouseFilter = MouseFilterEnum.Ignore,
        };
        offScrim.SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
        layerHost.AddChild(offScrim);

        // Layer 3: Foreground HUD (Left: Title + tags, Right: Live probability + weight subline)
        var hudMargin = new MarginContainer { MouseFilter = MouseFilterEnum.Ignore };
        hudMargin.SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
        hudMargin.AddThemeConstantOverride(ThemeConstants.MarginContainer.MarginLeft, 24);
        hudMargin.AddThemeConstantOverride(ThemeConstants.MarginContainer.MarginRight, 24);
        hudMargin.AddThemeConstantOverride(ThemeConstants.MarginContainer.MarginTop, 6);
        hudMargin.AddThemeConstantOverride(ThemeConstants.MarginContainer.MarginBottom, 6);
        layerHost.AddChild(hudMargin);

        var hudRow = new HBoxContainer { MouseFilter = MouseFilterEnum.Ignore };
        hudRow.AddThemeConstantOverride(ThemeConstants.BoxContainer.Separation, 14);
        hudMargin.AddChild(hudRow);

        var leftGroup = new HBoxContainer
        {
            SizeFlagsHorizontal = SizeFlags.ExpandFill,
            SizeFlagsVertical = SizeFlags.ShrinkCenter,
            MouseFilter = MouseFilterEnum.Ignore,
        };
        leftGroup.AddThemeConstantOverride(ThemeConstants.BoxContainer.Separation, 10);
        hudRow.AddChild(leftGroup);

        MegaLabel titleLabel = ThingsConfigUiHelpers.CreateMegaLabel(
            title,
            26,
            StsColors.cream,
            bold: true,
            minFontSize: 18,
            hAlign: HorizontalAlignment.Left,
            outline: true,
            outlineSize: 6);
        titleLabel.AutoSizeEnabled = false;
        leftGroup.AddChild(titleLabel);

        if (item.IsMinigame)
        {
            leftGroup.AddChild(ThingsConfigUiHelpers.CreateBadgePill(
                ThingsConfigUiHelpers.Loc("THINGS_CFG_TAG_MINIGAME", "小游戏", "Minigame"),
                new Color(0.36f, 0.25f, 0.07f, 0.94f),
                StsColors.gold,
                13,
                out _));
        }

        if (item.IsCoopOnly)
        {
            leftGroup.AddChild(ThingsConfigUiHelpers.CreateBadgePill(
                ThingsConfigUiHelpers.Loc("THINGS_CFG_TAG_COOP", "多人", "Co-op"),
                new Color(0.09f, 0.23f, 0.38f, 0.94f),
                StsColors.blue,
                13,
                out _));
        }

        if (item.ActScopeKeys.Length > 1)
        {
            string scopeText = string.Join(" / ", item.ActScopeKeys.Select(ThingsConfigUiHelpers.GetActScopeDisplayName));
            leftGroup.AddChild(ThingsConfigUiHelpers.CreateBadgePill(
                scopeText,
                new Color(0.11f, 0.16f, 0.22f, 0.90f),
                new Color(0.86f, 0.90f, 0.96f, 0.94f),
                12,
                out _));
        }

        var rightCol = new VBoxContainer
        {
            SizeFlagsHorizontal = SizeFlags.ShrinkEnd,
            SizeFlagsVertical = SizeFlags.ShrinkCenter,
            Alignment = BoxContainer.AlignmentMode.Center,
            MouseFilter = MouseFilterEnum.Ignore,
        };
        rightCol.AddThemeConstantOverride(ThemeConstants.BoxContainer.Separation, 2);
        hudRow.AddChild(rightCol);

        MegaLabel shareLabel = ThingsConfigUiHelpers.CreateMegaLabel(
            "0.0%",
            26,
            StsColors.gold,
            bold: true,
            minFontSize: 18,
            hAlign: HorizontalAlignment.Right,
            outline: true,
            outlineSize: 5);
        shareLabel.CustomMinimumSize = new Vector2(150f, 32f);
        rightCol.AddChild(shareLabel);

        MegaLabel weightSubLabel = ThingsConfigUiHelpers.CreateMegaLabel(
            "",
            15,
            new Color(0.84f, 0.86f, 0.88f, 0.88f),
            bold: false,
            minFontSize: 12,
            hAlign: HorizontalAlignment.Right,
            outline: true,
            outlineSize: 3);
        weightSubLabel.CustomMinimumSize = new Vector2(150f, 20f);
        rightCol.AddChild(weightSubLabel);

        PanelContainer mobileTuneBtn = CreateMobileTuneButton(
            new Vector2(84f, 38f),
            () => _tuningPopup.OpenForEvent(item),
            out MegaLabel mobileTuneLabel);
        mobileTuneBtn.SizeFlagsHorizontal = SizeFlags.ShrinkEnd;
        mobileTuneBtn.SizeFlagsVertical = SizeFlags.ShrinkCenter;
        mobileTuneBtn.Visible = ThingsModConfig.IsMobileModeEnabled;
        hudRow.AddChild(mobileTuneBtn);

        // Crisp 2px rounded frame overlay (gold ON, bright gold Hover, muted slate OFF)
        var borderOverlay = new Panel
        {
            Name = "BorderOverlay",
            MouseFilter = MouseFilterEnum.Ignore,
        };
        borderOverlay.SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
        if (_eventBorderOnStyle != null)
            borderOverlay.AddThemeStyleboxOverride("panel", _eventBorderOnStyle);
        stripFrame.AddChild(borderOverlay);

        NSelectionReticle? reticle = RegisterReticle(ThingsConfigUiHelpers.AttachSelectionReticle(stripFrame, 4f));
        bool hovered = false;

        void ApplyStyle()
        {
            bool enabled = ThingsModConfig.IsEnabled(item.EnabledKey);
            int weight = ThingsModConfig.GetInt(item.WeightKey);
            bool active = enabled && weight > 0;
            bool mobile = ThingsModConfig.IsMobileModeEnabled;

            mobileTuneBtn.Visible = mobile;
            if (mobile)
                mobileTuneLabel.Text = ThingsConfigUiHelpers.Loc("THINGS_CFG_MOBILE_TUNE_BTN", "调参", "Tune");

            StyleBoxFlat? borderStyle = hovered
                ? _eventBorderHoverStyle
                : (active ? _eventBorderOnStyle : _eventBorderOffStyle);
            if (borderStyle != null)
                borderOverlay.AddThemeStyleboxOverride("panel", borderStyle);

            bgArt.Material = active ? null : _eventDimHsvMat;
            bgArt.Modulate = active ? (hovered ? new Color(1.08f, 1.08f, 1.08f, 1f) : Colors.White) : new Color(0.75f, 0.78f, 0.84f, 0.86f);
            offScrim.Visible = !active;
            titleLabel.AddThemeColorOverride(ThemeConstants.Label.FontColor, active ? StsColors.cream : MutedText);

            if (!active)
            {
                shareLabel.SetTextAutoSize(ThingsConfigUiHelpers.Loc("THINGS_CFG_STATE_OFF", "已关闭", "OFF"));
                shareLabel.AddThemeColorOverride(ThemeConstants.Label.FontColor, OffPillText);
                weightSubLabel.Visible = weight != 100;
                if (weightSubLabel.Visible)
                {
                    weightSubLabel.SetTextAutoSize(ThingsConfigUiHelpers.LocFormatted(
                        "THINGS_CFG_EVENT_WEIGHT_SUB", "权重 {0}", "Weight {0}", $"{weight}%"));
                }
            }
            else
            {
                double pct = TrySafe(() => ThingsSettingsCatalog.EstimateEventSharePercent(item));
                shareLabel.SetTextAutoSize(pct.ToString("0.0", CultureInfo.InvariantCulture) + "%");
                shareLabel.AddThemeColorOverride(ThemeConstants.Label.FontColor, weight == 100 ? StsColors.gold : StsColors.aqua);

                string weightText = weight == 100
                    ? ThingsConfigUiHelpers.LocFormatted("THINGS_CFG_EVENT_WEIGHT_SUB", "权重 {0}", "Weight {0}", "100%")
                    : ThingsConfigUiHelpers.LocFormatted(
                        "THINGS_CFG_EVENT_WEIGHT_SUB",
                        "权重 {0}",
                        "Weight {0}",
                        $"{weight}% (×{(weight / 100.0).ToString("0.##", CultureInfo.InvariantCulture)})");
                weightSubLabel.Visible = true;
                weightSubLabel.SetTextAutoSize(weightText);
            }
        }

        ThingsConfigUiHelpers.AttachClickAndHoverHandlers(
            stripFrame,
            isInteractiveForHover: () => true,
            onHoverVisualChanged: isHov =>
            {
                hovered = isHov;
                SetReticleSelected(reticle, isHov);
                ApplyStyle();
            },
            onShowHoverTip: () => ShowEventHoverTip(stripFrame, item, evModel),
            onLeftClick: () =>
            {
                if (!ThingsModConfig.CanEdit(item.EnabledKey))
                    return;

                bool currentlyEnabled = ThingsModConfig.IsEnabled(item.EnabledKey);
                int currentWeight = ThingsModConfig.GetInt(item.WeightKey);
                if (!currentlyEnabled || currentWeight == 0)
                {
                    if (currentWeight == 0 && ThingsModConfig.CanEdit(item.WeightKey))
                    {
                        ThingsModConfig.SetValues(new Dictionary<string, object?>
                        {
                            [item.EnabledKey] = true,
                            [item.WeightKey] = 100,
                        });
                    }
                    else
                    {
                        ThingsModConfig.SetValue(item.EnabledKey, true);
                    }
                }
                else
                {
                    ThingsModConfig.SetValue(item.EnabledKey, false);
                }
                ThingsModConfig.Save();
            },
            onRightClick: () => _tuningPopup.OpenForEvent(item));

        _refreshActions.Add(ApplyStyle);
        return stripFrame;
    }

    private void ShowEventHoverTip(Control owner, EventConfigItem item, EventModel? evModel)
    {
        bool zh = ThingsConfigUiHelpers.IsChinese();
        bool enabled = ThingsModConfig.IsEnabled(item.EnabledKey);
        int weight = ThingsModConfig.GetInt(item.WeightKey);
        string status = enabled && weight > 0
            ? (zh ? "[green]已启用[/green]" : "[green]Enabled[/green]")
            : (zh ? "[red]已关闭[/red]" : "[red]Disabled[/red]");

        IReadOnlyList<(string ActScopeKey, double SharePercent)> shares =
            TrySafe(() => ThingsSettingsCatalog.EstimateEventSharesByAct(item)) ?? Array.Empty<(string, double)>();
        string actLines = string.Join(
            "\n",
            shares.Select(s =>
                $"  · {ThingsConfigUiHelpers.GetActScopeDisplayName(s.ActScopeKey)}：{(enabled && weight > 0 ? s.SharePercent.ToString("0.0", CultureInfo.InvariantCulture) + "%" : "0.0%")}"));

        string controlsLine = ThingsModConfig.IsMobileModeEnabled
            ? (zh
                ? "[gold]轻触[/gold] 开关  ·  [aqua]长按 / 点调参[/aqua] 调权重"
                : "[gold]Tap[/gold] Toggle  ·  [aqua]Long-press / Tune[/aqua] Tune Weight")
            : (zh
                ? "[gold]左键[/gold] 开关  ·  [aqua]右键[/aqua] 调权重"
                : "[gold]Left-click[/gold] Toggle  ·  [aqua]Right-click[/aqua] Tune Weight");

        string desc = zh
            ? $"状态：{status}  ·  权重：{weight}%\n各幕预估概率：\n{actLines}\n\n{controlsLine}"
            : $"Status: {status}  ·  Weight: {weight}%\nEstimated Act Share:\n{actLines}\n\n{controlsLine}";

        HoverTip? tip = ThingsConfigUiHelpers.TryCreateHoverTip(evModel?.Title, desc);
        if (tip.HasValue)
            ThingsConfigUiHelpers.ShowHoverTip(owner, tip.Value);
    }

    // ==================== Shared Section Builders & Cleanup ====================

    private static PanelContainer CreateHintBanner(string text, out MegaLabel label)
    {
        var box = new PanelContainer { MouseFilter = MouseFilterEnum.Ignore };
        box.AddThemeStyleboxOverride(
            "panel",
            ThingsConfigUiHelpers.CreatePanelStyle(
                new Color(0.085f, 0.120f, 0.158f, 0.88f),
                new Color(0.45f, 0.64f, 0.74f, 0.36f),
                borderWidth: 1,
                cornerRadius: 8,
                padH: 16,
                padV: 9));

        label = ThingsConfigUiHelpers.CreateMegaLabel(
            text,
            17,
            new Color(0.86f, 0.90f, 0.95f, 0.94f),
            bold: false,
            minFontSize: 13,
            hAlign: HorizontalAlignment.Left,
            outline: true,
            outlineSize: 2);
        label.CustomMinimumSize = new Vector2(ContentWidth - 40f, 24f);
        box.AddChild(label);
        return box;
    }

    private PanelContainer CreateMobileTuneButton(Vector2 minSize, Action onPressed, out MegaLabel label)
    {
        var pill = new PanelContainer
        {
            Name = "MobileTuneButton",
            CustomMinimumSize = minSize,
            MouseFilter = MouseFilterEnum.Stop,
            FocusMode = FocusModeEnum.None,
            SizeFlagsHorizontal = SizeFlags.ShrinkEnd,
            SizeFlagsVertical = SizeFlags.ShrinkCenter,
        };
        if (_mobileTuneNormalStyle != null)
            pill.AddThemeStyleboxOverride("panel", _mobileTuneNormalStyle);

        var row = new HBoxContainer
        {
            Alignment = BoxContainer.AlignmentMode.Center,
            MouseFilter = MouseFilterEnum.Ignore,
        };
        row.AddThemeConstantOverride(ThemeConstants.BoxContainer.Separation, 4);
        pill.AddChild(row);

        if (_mobileTuneIconTex != null)
        {
            var icon = new TextureRect
            {
                Name = "TuneIcon",
                Texture = _mobileTuneIconTex,
                CustomMinimumSize = new Vector2(15f, 15f),
                ExpandMode = TextureRect.ExpandModeEnum.IgnoreSize,
                StretchMode = TextureRect.StretchModeEnum.KeepAspectCentered,
                SizeFlagsVertical = SizeFlags.ShrinkCenter,
                Modulate = new Color(0.98f, 0.86f, 0.48f, 1.0f),
                MouseFilter = MouseFilterEnum.Ignore,
            };
            row.AddChild(icon);
        }

        label = ThingsConfigUiHelpers.CreateMegaLabel(
            ThingsConfigUiHelpers.Loc("THINGS_CFG_MOBILE_TUNE_BTN", "调参", "Tune"),
            14,
            new Color(0.98f, 0.92f, 0.74f, 1.0f),
            bold: true,
            minFontSize: 12,
            hAlign: HorizontalAlignment.Center,
            vAlign: VerticalAlignment.Center,
            outline: true,
            outlineSize: 3);
        label.AutoSizeEnabled = false;
        row.AddChild(label);

        Vector2? pressPos = null;
        const float dragThresholdSq = 144f;

        void SetVisualStyle(StyleBoxFlat? style)
        {
            if (style != null)
                pill.AddThemeStyleboxOverride("panel", style);
        }

        pill.MouseEntered += () =>
        {
            if (pressPos == null)
                SetVisualStyle(_mobileTuneHoverStyle);
        };
        pill.MouseExited += () =>
        {
            pressPos = null;
            SetVisualStyle(_mobileTuneNormalStyle);
        };
        pill.VisibilityChanged += () =>
        {
            if (!pill.Visible)
            {
                pressPos = null;
                SetVisualStyle(_mobileTuneNormalStyle);
            }
        };
        pill.TreeExiting += () => pressPos = null;

        pill.GuiInput += ev =>
        {
            if (ev is InputEventMouseButton { ButtonIndex: MouseButton.Left } mb)
            {
                if (mb.Pressed)
                {
                    pressPos = mb.GlobalPosition;
                    SetVisualStyle(_mobileTunePressedStyle);
                    pill.AcceptEvent();
                }
                else
                {
                    Vector2? startPos = pressPos;
                    pressPos = null;
                    SetVisualStyle(_mobileTuneNormalStyle);
                    pill.AcceptEvent();

                    if (startPos is { } start &&
                        start.DistanceSquaredTo(mb.GlobalPosition) <= dragThresholdSq)
                    {
                        ThingsConfigUiHelpers.DismissPinnedHoverTip();
                        ThingsConfigUiHelpers.PlayUiClick();
                        onPressed();
                    }
                }
            }
        };

        return pill;
    }

    private static VBoxContainer CreateSectionHeader(string title, out MegaLabel countLabel)
    {
        var wrap = new VBoxContainer { MouseFilter = MouseFilterEnum.Ignore };
        wrap.AddThemeConstantOverride(ThemeConstants.BoxContainer.Separation, 6);

        var row = new HBoxContainer { MouseFilter = MouseFilterEnum.Ignore };
        row.AddThemeConstantOverride(ThemeConstants.BoxContainer.Separation, 12);
        wrap.AddChild(row);

        MegaLabel titleLabel = ThingsConfigUiHelpers.CreateMegaLabel(
            title,
            24,
            StsColors.gold,
            bold: true,
            minFontSize: 18);
        titleLabel.SizeFlagsHorizontal = SizeFlags.ExpandFill;
        titleLabel.CustomMinimumSize = new Vector2(360f, 32f);
        row.AddChild(titleLabel);

        countLabel = ThingsConfigUiHelpers.CreateMegaLabel(
            "",
            18,
            DimSubText,
            bold: false,
            minFontSize: 13,
            hAlign: HorizontalAlignment.Right);
        countLabel.CustomMinimumSize = new Vector2(120f, 32f);
        row.AddChild(countLabel);

        wrap.AddChild(ThingsConfigUiHelpers.CreateFeatheredGoldDivider(4f));
        return wrap;
    }

    private void AttachMasterHoverTip(Control owner, LocString titleLoc, string desc)
    {
        _hoverTipOwners.Add(owner);
        owner.MouseEntered += () =>
        {
            if (ThingsModConfig.IsMobileModeEnabled)
                return;
            HoverTip? tip = ThingsConfigUiHelpers.TryCreateHoverTip(titleLoc, desc);
            if (tip.HasValue)
                ThingsConfigUiHelpers.ShowHoverTip(owner, tip.Value);
        };
        owner.MouseExited += () => ThingsConfigUiHelpers.HideHoverTips(owner);
        owner.TreeExiting += () => ThingsConfigUiHelpers.HideHoverTips(owner);
    }

    private static void AttachMobileTapHoverTip(Control tapTarget, Control tipOwner, LocString titleLoc, string desc)
    {
        if (tapTarget.MouseFilter == MouseFilterEnum.Ignore)
            tapTarget.MouseFilter = MouseFilterEnum.Pass;

        Vector2? pressPos = null;
        Vector2? pressNodePos = null;
        const float dragThresholdSq = 144f;

        tapTarget.MouseExited += () =>
        {
            pressPos = null;
            pressNodePos = null;
        };
        tapTarget.TreeExiting += () =>
        {
            pressPos = null;
            pressNodePos = null;
        };
        tapTarget.GuiInput += ev =>
        {
            if (!ThingsModConfig.IsMobileModeEnabled)
                return;

            if (ev is InputEventMouseButton { ButtonIndex: MouseButton.Left } mb)
            {
                if (mb.Pressed)
                {
                    pressPos = mb.GlobalPosition;
                    pressNodePos = tapTarget.GlobalPosition;
                }
                else
                {
                    Vector2? startPos = pressPos;
                    Vector2? startNodePos = pressNodePos;
                    pressPos = null;
                    pressNodePos = null;

                    bool withinDrag = startPos is { } start &&
                        start.DistanceSquaredTo(mb.GlobalPosition) <= dragThresholdSq;
                    bool withinScroll = startNodePos is not { } nodeStart ||
                        nodeStart.DistanceSquaredTo(tapTarget.GlobalPosition) <= dragThresholdSq;

                    if (withinDrag && withinScroll)
                    {
                        if (ReferenceEquals(ThingsConfigUiHelpers.PinnedHoverTipOwner, tipOwner))
                        {
                            ThingsConfigUiHelpers.DismissPinnedHoverTip();
                        }
                        else
                        {
                            ThingsConfigUiHelpers.PlayUiHover();
                            ThingsConfigUiHelpers.PinHoverTip(tipOwner, () =>
                            {
                                HoverTip? tip = ThingsConfigUiHelpers.TryCreateHoverTip(titleLoc, desc);
                                if (tip.HasValue)
                                    ThingsConfigUiHelpers.ShowHoverTip(tipOwner, tip.Value);
                            });
                        }
                    }
                }
            }
        };
    }

    private NSelectionReticle? RegisterReticle(NSelectionReticle? reticle)
    {
        if (reticle != null)
            _reticles.Add(reticle);
        return reticle;
    }

    private static void SetReticleSelected(NSelectionReticle? reticle, bool selected)
    {
        if (reticle == null || !GodotObject.IsInstanceValid(reticle) || !reticle.IsInsideTree())
            return;

        reticle.PivotOffset = reticle.Size * 0.5f;
        if (selected)
        {
            if (!reticle.IsSelected)
                reticle.OnSelect();
        }
        else if (reticle.IsSelected)
        {
            reticle.OnDeselect();
        }
    }

    private void ClearAllReticles()
    {
        foreach (NSelectionReticle reticle in _reticles)
            SetReticleSelected(reticle, false);
    }

    private static Tween? TweenScale(Control target, Tween? existing, float scale, double duration)
    {
        if (!GodotObject.IsInstanceValid(target) || !target.IsInsideTree())
            return existing;

        existing?.Kill();
        target.PivotOffset = target.Size * 0.5f;
        Tween tween = target.CreateTween();
        tween.TweenProperty(target, "scale", Vector2.One * scale, duration)
            .SetEase(Tween.EaseType.Out)
            .SetTrans(Tween.TransitionType.Expo);
        return tween;
    }

    private static GradientTexture2D CreateEventVeilGradient()
    {
        var grad = new Gradient();
        grad.Offsets = [0.0f, 0.28f, 0.70f, 1.0f];
        grad.Colors =
        [
            new Color(0.03f, 0.04f, 0.06f, 0.84f),
            new Color(0.03f, 0.04f, 0.06f, 0.14f),
            new Color(0.03f, 0.04f, 0.06f, 0.16f),
            new Color(0.03f, 0.04f, 0.06f, 0.86f),
        ];
        return new GradientTexture2D
        {
            Gradient = grad,
            Width = 512,
            Height = 16,
            FillFrom = new Vector2(0f, 0.5f),
            FillTo = new Vector2(1f, 0.5f),
        };
    }

    private void SetCardViewportsActive(bool active)
    {
        SubViewport.UpdateMode mode = active
            ? SubViewport.UpdateMode.Once
            : SubViewport.UpdateMode.Disabled;
        foreach (SubViewport vp in _cardViewports)
        {
            if (GodotObject.IsInstanceValid(vp))
                vp.RenderTargetUpdateMode = mode;
        }
    }

    private void ClearAllHoverTips()
    {
        ThingsConfigUiHelpers.DismissPinnedHoverTip();
        foreach (Control owner in _hoverTipOwners)
            ThingsConfigUiHelpers.HideHoverTips(owner);
    }

    private void ReturnAllPooledCards()
    {
        if (_pooledCards.Count == 0 && _pooledCardReadyHandlers.Count == 0)
            return;

        List<NCard> snapshot = [.. _pooledCards];
        _pooledCards.Clear();

        foreach (NCard card in snapshot)
        {
            bool hasReadyHandler = _pooledCardReadyHandlers.Remove(card, out Action? readyHandler);
            if (!GodotObject.IsInstanceValid(card))
                continue;

            if (hasReadyHandler && readyHandler != null)
            {
                try
                {
                    card.Ready -= readyHandler;
                }
                catch (Exception ex)
                {
                    _ = ex;
                }
            }

            if (card.IsQueuedForDeletion())
                continue;

            try
            {
                Node? parent = card.GetParent();
                if (parent != null && GodotObject.IsInstanceValid(parent) && !parent.IsInsideTree())
                    parent.RemoveChild(card);
            }
            catch (Exception ex)
            {
                // Fallback to deferred detach below.
                _ = ex;
            }

            NCard captured = card;
            Callable.From(() =>
            {
                if (!GodotObject.IsInstanceValid(captured) || captured.IsQueuedForDeletion())
                    return;

                Node? parent = captured.GetParent();
                if (parent != null && GodotObject.IsInstanceValid(parent))
                    parent.RemoveChild(captured);

                if (captured.GetParent() == null)
                {
                    try
                    {
                        NodePool.Free(captured);
                    }
                    catch (Exception ex)
                    {
                        _ = ex;
                        captured.QueueFreeSafely();
                    }
                }
            }).CallDeferred();
        }

        if (_pooledCardReadyHandlers.Count > 0)
        {
            foreach ((NCard strayCard, Action handler) in _pooledCardReadyHandlers)
            {
                if (!GodotObject.IsInstanceValid(strayCard))
                    continue;
                try
                {
                    strayCard.Ready -= handler;
                }
                catch (Exception ex)
                {
                    _ = ex;
                }
            }
            _pooledCardReadyHandlers.Clear();
        }
    }

    private static NCard? TryCreateNCard(CardModel mutableCard)
    {
        try
        {
            return NCard.Create(mutableCard, ModelVisibility.Visible);
        }
        catch (Exception)
        {
            return null;
        }
    }

    private static T? TrySafe<T>(Func<T?> getter) where T : class
    {
        try
        {
            return getter();
        }
        catch (Exception)
        {
            return null;
        }
    }

    private static double TrySafe(Func<double> getter)
    {
        try
        {
            return getter();
        }
        catch (Exception)
        {
            return 0.0;
        }
    }
}
