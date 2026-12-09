using System;
using System.Collections.Generic;
using Godot;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Multiplayer;
using MegaCrit.Sts2.Core.Helpers;
using MegaCrit.Sts2.Core.HoverTips;
using MegaCrit.Sts2.Core.Nodes.Screens.Overlays;
using STS2_Things.Audio;
using STS2_Things.Config;

namespace STS2_Things.Events.Minigames;

/// <summary>
/// Underdocks (Act 1B) 6x6 Bilge Grate minesweeper overlay screen modeled directly after vanilla CrystalSphere:
/// full-bleed hand-painted canal grate backdrop, animated dark water caustic shader inside the iron pit,
/// hand-painted riveted hatch tiles that part to unveil loot &amp; mines directly over the water,
/// single bold bottom-left counter, narrow right-side tool buttons + clean instructions plaque,
/// and authentic bottom-right STS2 ProceedButton.
/// </summary>
public partial class NBilgeSweepScreen : Control, IOverlayScreen
{
    private const string BackdropPath = "res://images/events/minigames/things_bilge_sweep_bg.png";
    private const string TileCoverPath = "res://images/events/minigames/things_bilge_tile_cover.png";
    private const string TileGlintPath = "res://images/events/minigames/things_bilge_tile_glint.png";
    private const string FlagIconPath = "res://images/events/minigames/things_bilge_flag_icon.png";
    private const string ProbeIconPath = "res://images/events/minigames/things_bilge_probe_icon.png";
    private const string GoldIconPath = "res://images/events/crystal_sphere/crystal_sphere_gold.png";
    private const string GoldIconFallbackPath = "res://images/ui/reward_screen/reward_icon_money.png";
    private const string PotionIconPath = "res://images/events/crystal_sphere/crystal_sphere_common_potion.png";
    private const string CardIconPath = "res://images/events/crystal_sphere/crystal_sphere_common_card_reward.png";
    private const string CardIconFallbackPath = "res://images/ui/reward_screen/reward_icon_card.png";
    private const string RelicIconPath = "res://images/events/crystal_sphere/crystal_sphere_relic.png";
    private const string RelicIconFallbackPath = "res://images/ui/reward_screen/reward_icon_shared_relic.png";
    private const string MineIconPath = "res://images/powers/poison_power.png";
    private const string WaterShaderPath = "res://shaders/things_bilge_water.gdshader";

    private sealed partial class BilgeCellNode : Control
    {
        public required BilgeCell Cell { get; init; }
        public required ColorRect WaterWash { get; init; }
        public required TextureRect CoverArt { get; init; }
        public required NinePatchRect GlowOutline { get; init; }
        public required NinePatchRect CursorOutline { get; init; }
        public required TextureRect FlagIcon { get; init; }
        public required TextureRect LootIcon { get; init; }
        public required Label NumberLabel { get; init; }
        public required Label SubLabel { get; init; }

        public bool IsHovered { get; set; }
        private Tween? _scaleTween;

        public void AnimateScale(float target)
        {
            if (!IsInsideTree())
                return;
            _scaleTween?.Kill();
            _scaleTween = CreateTween();
            _scaleTween.TweenProperty(this, "scale", new Vector2(target, target), 0.10f)
                .SetTrans(Tween.TransitionType.Cubic)
                .SetEase(Tween.EaseType.Out);
        }

        public void ResetScaleImmediate()
        {
            _scaleTween?.Kill();
            Scale = Vector2.One;
        }
    }

    private BilgeSweepMinigame _minigame = null!;
    private bool _flagMode;
    private readonly List<BilgeCellNode> _cellNodes = new(BilgeSweepMinigame.GridWidth * BilgeSweepMinigame.GridHeight);

    private RichTextLabel _bottomStatusRtl = null!;
    private RichTextLabel _plaqueBodyRtl = null!;
    private ThingsMinigameUiTheme.CompactLootStrip _lootStrip = null!;
    private ThingsMinigameUiTheme.FloatingPopLayer _popLayer = null!;
    private ThingsMinigameUiTheme.PaintedActionButton _probeModeButton = null!;
    private ThingsMinigameUiTheme.PaintedActionButton _flagModeButton = null!;
    private ThingsMinigameUiTheme.NativeProceedButton _primaryActionButton = null!;

    private Texture2D? _coverTex;
    private Texture2D? _glintTex;
    private Texture2D? _flagTex;
    private Texture2D? _probeTex;
    private Texture2D? _goldIcon;
    private Texture2D? _potionIcon;
    private Texture2D? _cardIcon;
    private Texture2D? _relicIcon;
    private Texture2D? _mineIcon;

    private const long HoverTickDebounceMs = 40;
    private const float MobileLongPressThresholdSec = 0.38f;
    private const float MobileLongPressMoveCancelPx = 20f;
    private const float StickStepThreshold = 0.50f;
    private const float StickInitialRepeatSec = 0.26f;
    private const float StickRepeatSec = 0.14f;
    private const long StickActionDedupMs = 120;

    private Font? _titleFont;
    private Font? _bodyFont;
    private Font? _numberFont;
    private long _lastHoverTickMs = -HoverTickDebounceMs;
    private bool _configSubscribed;
    private bool _configDirtyWhileHidden;
    private BilgeCellNode? _pinnedTipNode;
    private BilgeCellNode? _cursorTipNode;
    private BilgeCellNode? _touchPressedNode;
    private int _touchPressedX;
    private int _touchPressedY;
    private Vector2 _touchPressStartPos;
    private float _touchPressElapsed;
    private bool _longPressFlagTriggered;
    private bool _longPressCancelledByDrag;
    private bool _cursorModeActive;
    private int _cursorX = (BilgeSweepMinigame.GridWidth - 1) / 2;
    private int _cursorY = (BilgeSweepMinigame.GridHeight - 1) / 2;
    private int _stickHeldDx;
    private int _stickHeldDy;
    private int _motionStickDx;
    private int _motionStickDy;
    private float _stickRepeatTimer;
    private long _lastDiscreteDirMs = -StickActionDedupMs;
    private long _lastStickStepMs = -StickActionDedupMs;
    private ThingsMinigameUiTheme.CrossKindInputDeduper _acceptDeduper;
    private ThingsMinigameUiTheme.CrossKindInputDeduper _dirDeduper;
    private ThingsMinigameUiTheme.CrossKindInputDeduper _flagDeduper;
    private ThingsMinigameUiTheme.CrossKindInputDeduper _cancelDeduper;

    public NetScreenType ScreenType => NetScreenType.None;
    public bool UseSharedBackstop => true;
    public Control? DefaultFocusedControl => _minigame.IsComplete ? _primaryActionButton : null;
    internal bool WasClosedByOverlayStack { get; private set; }

    public static NBilgeSweepScreen Create(BilgeSweepMinigame minigame)
    {
        var screen = new NBilgeSweepScreen
        {
            Name = "STS2ThingsBilgeSweepScreen",
            MouseFilter = MouseFilterEnum.Stop,
            FocusMode = FocusModeEnum.None,
        };
        screen.SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
        screen._minigame = minigame;
        screen.BuildUi();
        return screen;
    }

    public override void _Ready()
    {
        SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
        if (!_configSubscribed)
        {
            _configSubscribed = true;
            ThingsModConfig.Changed += OnConfigChanged;
        }
        ApplyMobileModeUi();
        ConfigureFocusNeighbors();
    }

    public override void _Process(double delta)
    {
        if (!Visible || _minigame == null)
            return;

        float dt = (float)delta;
        UpdateLeftStickCursor(dt);

        if (_touchPressedNode == null || _longPressFlagTriggered || _longPressCancelledByDrag)
            return;
        if (!ThingsModConfig.IsMobileModeEnabled || _minigame.IsComplete || _flagMode || _touchPressedNode.Cell.IsRevealed)
            return;

        _touchPressElapsed += dt;
        if (_touchPressElapsed >= MobileLongPressThresholdSec)
        {
            _longPressFlagTriggered = true;
            ClearPinnedCellHoverTip();
            BilgeCellNode target = _touchPressedNode;
            _minigame.ToggleFlag(_touchPressedX, _touchPressedY);
            target.IsHovered = false;
            target.AnimateScale(1.0f);
            RefreshCellVisual(target);
        }
    }

    private void UpdateLeftStickCursor(float dt)
    {
        if (_minigame.IsComplete || IsAnySideButtonFocused())
        {
            _stickHeldDx = 0;
            _stickHeldDy = 0;
            _stickRepeatTimer = 0f;
            return;
        }

        Vector2 stick = ThingsMinigameUiTheme.ReadLeftStick(StickStepThreshold);
        int dx = 0;
        int dy = 0;
        if (MathF.Abs(stick.X) >= MathF.Abs(stick.Y))
            dx = stick.X <= -StickStepThreshold ? -1 : (stick.X >= StickStepThreshold ? 1 : 0);
        else
            dy = stick.Y <= -StickStepThreshold ? -1 : (stick.Y >= StickStepThreshold ? 1 : 0);

        if (dx == 0 && dy == 0)
        {
            _stickHeldDx = 0;
            _stickHeldDy = 0;
            _stickRepeatTimer = 0f;
            return;
        }

        if (dx != _stickHeldDx || dy != _stickHeldDy)
        {
            _stickHeldDx = dx;
            _stickHeldDy = dy;
            _stickRepeatTimer = StickInitialRepeatSec;
            long now = System.Environment.TickCount64;
            if (now - _lastDiscreteDirMs > StickActionDedupMs && now - _lastStickStepMs > StickActionDedupMs)
            {
                _lastStickStepMs = now;
                MoveCursor(dx, dy);
            }
            return;
        }

        _stickRepeatTimer -= dt;
        if (_stickRepeatTimer <= 0f)
        {
            _stickRepeatTimer = StickRepeatSec;
            _lastStickStepMs = System.Environment.TickCount64;
            MoveCursor(dx, dy);
        }
    }

    public override void _UnhandledInput(InputEvent ev)
    {
        if (!Visible || _minigame == null)
            return;
        if (ThingsMinigameUiTheme.IsPauseOrEscapeEvent(ev))
            return;

        if (ev is InputEventJoypadMotion jm && (jm.Axis == JoyAxis.LeftX || jm.Axis == JoyAxis.LeftY))
        {
            if (IsAnySideButtonFocused())
                return;
            int step = jm.AxisValue <= -StickStepThreshold ? -1 : (jm.AxisValue >= StickStepThreshold ? 1 : 0);
            int dx = jm.Axis == JoyAxis.LeftX ? step : 0;
            int dy = jm.Axis == JoyAxis.LeftY ? step : 0;
            if (jm.Axis == JoyAxis.LeftX)
            {
                if (dx == _motionStickDx)
                    return;
                _motionStickDx = dx;
            }
            else
            {
                if (dy == _motionStickDy)
                    return;
                _motionStickDy = dy;
            }

            if (dx != 0 || dy != 0)
            {
                long now = System.Environment.TickCount64;
                if (now - _lastDiscreteDirMs > StickActionDedupMs && now - _lastStickStepMs > StickActionDedupMs)
                {
                    _lastStickStepMs = now;
                    MoveCursor(dx, dy);
                }
                GetViewport().SetInputAsHandled();
            }
            return;
        }

        if (ThingsMinigameUiTheme.TryGetDirectionalStep(ev, out int stepDx, out int stepDy))
        {
            if (_dirDeduper.IsDuplicate(ev))
            {
                GetViewport().SetInputAsHandled();
                return;
            }
            long now = System.Environment.TickCount64;
            if (ev is InputEventAction &&
                stepDx == _stickHeldDx && stepDy == _stickHeldDy &&
                now - _lastStickStepMs < StickActionDedupMs)
            {
                GetViewport().SetInputAsHandled();
                return;
            }
            if (!IsAnySideButtonFocused())
            {
                _lastDiscreteDirMs = now;
                MoveCursor(stepDx, stepDy);
                GetViewport().SetInputAsHandled();
            }
            return;
        }

        if (!_minigame.IsComplete &&
            (ThingsMinigameUiTheme.IsJoyXPressed(ev) || ThingsMinigameUiTheme.IsJoyYPressed(ev)))
        {
            if (_flagDeduper.IsDuplicate(ev))
            {
                GetViewport().SetInputAsHandled();
                return;
            }
            if (IsAnySideButtonFocused())
                ReleaseSideButtonFocus();
            _cursorModeActive = true;
            ClearPinnedCellHoverTip();
            _minigame.ToggleFlag(_cursorX, _cursorY);
            UpdateCursorVisuals();
            GetViewport().SetInputAsHandled();
            return;
        }

        if (ThingsMinigameUiTheme.IsAcceptPressed(ev) || ThingsMinigameUiTheme.IsKeyboardConfirmKey(ev))
        {
            if (_acceptDeduper.IsDuplicate(ev))
            {
                GetViewport().SetInputAsHandled();
                return;
            }
            if (!IsAnySideButtonFocused())
            {
                ActivateCursorCell();
                GetViewport().SetInputAsHandled();
            }
            return;
        }

        if (ThingsMinigameUiTheme.IsStartPressed(ev) || ThingsMinigameUiTheme.IsCancelPressed(ev))
        {
            if (_cancelDeduper.IsDuplicate(ev))
            {
                GetViewport().SetInputAsHandled();
                return;
            }
            if (_minigame.IsComplete)
            {
                OnPrimaryActionPressed();
                GetViewport().SetInputAsHandled();
                return;
            }
            if (IsInsideTree())
            {
                if (_primaryActionButton.HasFocus())
                {
                    if (ThingsMinigameUiTheme.IsStartPressed(ev))
                        OnPrimaryActionPressed();
                    else
                        ReturnFocusToGrid();
                }
                else
                {
                    _cursorModeActive = true;
                    _primaryActionButton.GrabFocus();
                    UpdateCursorVisuals();
                }
                GetViewport().SetInputAsHandled();
            }
        }
    }

    private bool IsAnySideButtonFocused() =>
        IsInsideTree() &&
        ((_probeModeButton != null && _probeModeButton.HasFocus()) ||
         (_flagModeButton != null && _flagModeButton.HasFocus()) ||
         (_primaryActionButton != null && _primaryActionButton.HasFocus()));

    private void ReleaseSideButtonFocus()
    {
        if (!IsInsideTree())
            return;
        if (_probeModeButton.HasFocus())
            _probeModeButton.ReleaseFocus();
        if (_flagModeButton.HasFocus())
            _flagModeButton.ReleaseFocus();
        if (_primaryActionButton.HasFocus())
            _primaryActionButton.ReleaseFocus();
    }

    private BilgeCellNode? GetCellNode(int x, int y)
    {
        if (x < 0 || x >= BilgeSweepMinigame.GridWidth || y < 0 || y >= BilgeSweepMinigame.GridHeight)
            return null;
        int idx = y * BilgeSweepMinigame.GridWidth + x;
        return idx < _cellNodes.Count ? _cellNodes[idx] : null;
    }

    private void ClearCursorHoverTip(BilgeCellNode? keepNode = null)
    {
        if (_cursorTipNode == null || _cursorTipNode == keepNode)
            return;
        if (GodotObject.IsInstanceValid(_cursorTipNode) && _cursorTipNode != _pinnedTipNode)
            ThingsMinigameUiTheme.HideHoverTip(_cursorTipNode);
        _cursorTipNode = null;
    }

    private void DisableCursorMode(BilgeCellNode? hoveredNode = null)
    {
        if (!_cursorModeActive && _cursorTipNode == null)
            return;
        _cursorModeActive = false;
        ClearCursorHoverTip(hoveredNode);
        foreach (BilgeCellNode node in _cellNodes)
        {
            if (GodotObject.IsInstanceValid(node))
                node.CursorOutline.Visible = false;
        }
    }

    private void UpdateCursorVisuals()
    {
        bool showCursor = _cursorModeActive && _minigame != null && !_minigame.IsComplete && !IsAnySideButtonFocused();
        foreach (BilgeCellNode node in _cellNodes)
        {
            if (GodotObject.IsInstanceValid(node))
                node.CursorOutline.Visible = showCursor && node.Cell.X == _cursorX && node.Cell.Y == _cursorY;
        }

        if (showCursor && Visible && GetCellNode(_cursorX, _cursorY) is { } active && HasCellHoverTip(active.Cell))
        {
            if (_cursorTipNode != active)
            {
                ClearCursorHoverTip(active);
                ShowCellHoverTip(active);
                _cursorTipNode = active;
            }
        }
        else
        {
            ClearCursorHoverTip();
        }
    }

    private void ReturnFocusToGrid()
    {
        ReleaseSideButtonFocus();
        _cursorModeActive = true;
        UpdateCursorVisuals();
    }

    private void FocusRightButtonFromGrid()
    {
        if (!IsInsideTree())
            return;
        ClearCursorHoverTip();
        _cursorModeActive = true;
        Control target = _minigame.IsComplete || _cursorY >= 4
            ? _primaryActionButton
            : (_cursorY >= 2 && !_flagModeButton.Disabled
                ? _flagModeButton
                : (!_probeModeButton.Disabled ? _probeModeButton : _primaryActionButton));
        target.GrabFocus();
        UpdateCursorVisuals();
    }

    private void MoveCursor(int dx, int dy)
    {
        if (_minigame.IsComplete)
        {
            if (IsInsideTree() && !_primaryActionButton.HasFocus())
            {
                _cursorModeActive = true;
                _primaryActionButton.GrabFocus();
                UpdateCursorVisuals();
            }
            return;
        }

        if (!_cursorModeActive)
        {
            _cursorModeActive = true;
            _cursorX = Math.Clamp(_cursorX + dx, 0, BilgeSweepMinigame.GridWidth - 1);
            _cursorY = Math.Clamp(_cursorY + dy, 0, BilgeSweepMinigame.GridHeight - 1);
            PlayCursorTick();
            UpdateCursorVisuals();
            return;
        }

        if (dx > 0 && _cursorX == BilgeSweepMinigame.GridWidth - 1)
        {
            FocusRightButtonFromGrid();
            return;
        }

        int nextX = Math.Clamp(_cursorX + dx, 0, BilgeSweepMinigame.GridWidth - 1);
        int nextY = Math.Clamp(_cursorY + dy, 0, BilgeSweepMinigame.GridHeight - 1);
        if (nextX == _cursorX && nextY == _cursorY)
            return;

        _cursorX = nextX;
        _cursorY = nextY;
        PlayCursorTick();
        UpdateCursorVisuals();
    }

    private void PlayCursorTick()
    {
        long now = System.Environment.TickCount64;
        if (now - _lastHoverTickMs < HoverTickDebounceMs)
            return;
        _lastHoverTickMs = now;
        ThingsSfx.PlayUi(ThingsSfx.PlinkoTick, 1.5f);
    }

    private void ActivateCursorCell()
    {
        if (_minigame.IsComplete)
        {
            OnPrimaryActionPressed();
            return;
        }
        _cursorModeActive = true;
        ClearPinnedCellHoverTip();
        BilgeCellNode? node = GetCellNode(_cursorX, _cursorY);
        if (node == null)
            return;

        if (_flagMode)
        {
            _minigame.ToggleFlag(_cursorX, _cursorY);
        }
        else
        {
            bool wasRevealed = node.Cell.IsRevealed;
            _minigame.ProbeCell(_cursorX, _cursorY);
            if (!wasRevealed && node.Cell.IsRevealed)
                PopCellFeedback(node);
        }
        UpdateCursorVisuals();
    }

    private void WireSideButtonNavigation(Control button)
    {
        button.FocusEntered += UpdateCursorVisuals;
        button.FocusExited += UpdateCursorVisuals;
        button.GuiInput += ev =>
        {
            if (!_minigame.IsComplete &&
                ThingsMinigameUiTheme.TryGetDirectionalStep(ev, out int dx, out int dy) &&
                dx < 0 && dy == 0)
            {
                if (!_dirDeduper.IsDuplicate(ev))
                {
                    _lastDiscreteDirMs = System.Environment.TickCount64;
                    ReturnFocusToGrid();
                }
                button.AcceptEvent();
            }
        };
    }

    private void ConfigureFocusNeighbors()
    {
        if (!IsInsideTree() || _probeModeButton == null || _flagModeButton == null || _primaryActionButton == null)
            return;

        NodePath probePath = _probeModeButton.GetPath();
        NodePath flagPath = _flagModeButton.GetPath();
        NodePath primaryPath = _primaryActionButton.GetPath();

        _probeModeButton.FocusNeighborLeft = probePath;
        _probeModeButton.FocusNeighborRight = probePath;
        _probeModeButton.FocusNeighborTop = probePath;
        _probeModeButton.FocusNeighborBottom = !_flagModeButton.Disabled ? flagPath : primaryPath;

        _flagModeButton.FocusNeighborLeft = flagPath;
        _flagModeButton.FocusNeighborRight = flagPath;
        _flagModeButton.FocusNeighborTop = !_probeModeButton.Disabled ? probePath : flagPath;
        _flagModeButton.FocusNeighborBottom = primaryPath;

        _primaryActionButton.FocusNeighborLeft = primaryPath;
        _primaryActionButton.FocusNeighborRight = primaryPath;
        _primaryActionButton.FocusNeighborTop = !_flagModeButton.Disabled
            ? flagPath
            : (!_probeModeButton.Disabled ? probePath : primaryPath);
        _primaryActionButton.FocusNeighborBottom = primaryPath;
    }

    public void AfterOverlayOpened()
    {
        if (_minigame != null)
        {
            _minigame.StateChanged += RefreshAll;
            _minigame.CellFlagToggled += OnCellFlagToggled;
            _minigame.CellProbed += OnCellProbed;
            if (ThingsMinigameUiTheme.IsDirectionalNavigationActive() && !_minigame.IsComplete)
                _cursorModeActive = true;
        }
        RefreshAll();
    }

    public void AfterOverlayClosed()
    {
        WasClosedByOverlayStack = true;
        UnsubscribeMinigameEvents();
        _minigame?.ForceEnd();
        this.QueueFreeSafely();
    }

    public void AfterOverlayShown()
    {
        Visible = true;
        MouseFilter = MouseFilterEnum.Stop;
        if (_configDirtyWhileHidden)
        {
            _configDirtyWhileHidden = false;
            ApplyConfigChangeRefresh();
        }
        else if (GodotObject.IsInstanceValid(this) && !IsQueuedForDeletion() && IsInsideTree() && _minigame != null)
        {
            RefreshCells();
        }
    }

    public void AfterOverlayHidden()
    {
        ResetInteractionState(refreshVisuals: false);
        Visible = false;
    }

    public override void _ExitTree()
    {
        UnsubscribeMinigameEvents();
        _minigame?.ForceEnd();
    }

    private void ResetInteractionState(bool refreshVisuals = true)
    {
        ResetTouchPress();
        ClearPinnedCellHoverTip();
        _cursorModeActive = false;
        _stickHeldDx = 0;
        _stickHeldDy = 0;
        _motionStickDx = 0;
        _motionStickDy = 0;
        _stickRepeatTimer = 0f;
        _acceptDeduper.Reset();
        _dirDeduper.Reset();
        _flagDeduper.Reset();
        _cancelDeduper.Reset();
        ClearCursorHoverTip();
        foreach (BilgeCellNode node in _cellNodes)
        {
            if (!GodotObject.IsInstanceValid(node))
                continue;
            node.IsHovered = false;
            node.ResetScaleImmediate();
            ThingsMinigameUiTheme.HideHoverTip(node);
            if (refreshVisuals && _minigame != null && node.IsInsideTree())
                RefreshCellVisual(node);
        }
        if (_probeModeButton != null && GodotObject.IsInstanceValid(_probeModeButton))
            _probeModeButton.ResetInteractionState();
        if (_flagModeButton != null && GodotObject.IsInstanceValid(_flagModeButton))
            _flagModeButton.ResetInteractionState();
        if (_primaryActionButton != null && GodotObject.IsInstanceValid(_primaryActionButton))
            _primaryActionButton.ResetInteractionState();
    }

    private void UnsubscribeMinigameEvents()
    {
        _configDirtyWhileHidden = false;
        ResetInteractionState(refreshVisuals: false);
        if (_configSubscribed)
        {
            _configSubscribed = false;
            ThingsModConfig.Changed -= OnConfigChanged;
        }
        if (_minigame == null)
            return;
        _minigame.StateChanged -= RefreshAll;
        _minigame.CellFlagToggled -= OnCellFlagToggled;
        _minigame.CellProbed -= OnCellProbed;
    }

    private void OnConfigChanged()
    {
        if (!ThingsEventMinigameSync.IsRunActive)
            return;
        if (!GodotObject.IsInstanceValid(this) || IsQueuedForDeletion() || !IsInsideTree() || _minigame == null)
            return;
        if (!Visible)
        {
            _configDirtyWhileHidden = true;
            return;
        }
        ApplyConfigChangeRefresh();
    }

    private void ApplyConfigChangeRefresh()
    {
        if (!GodotObject.IsInstanceValid(this) || IsQueuedForDeletion() || !IsInsideTree() || _minigame == null)
            return;
        ResetTouchPress();
        ClearPinnedCellHoverTip();
        ApplyMobileModeUi();
        RefreshAll();
    }

    private void ResetTouchPress()
    {
        _touchPressedNode = null;
        _touchPressElapsed = 0f;
        _longPressFlagTriggered = false;
        _longPressCancelledByDrag = false;
    }

    private void ClearPinnedCellHoverTip()
    {
        if (_pinnedTipNode != null)
        {
            ThingsMinigameUiTheme.HideHoverTip(_pinnedTipNode);
            _pinnedTipNode = null;
        }
    }

    private static bool HasCellHoverTip(BilgeCell cell) =>
        cell.IsRevealed && (cell.IsMine || cell.LootKind != BilgeLootKind.None);

    private void OnCellFlagToggled(bool _)
    {
        ThingsSfx.PlayUi(ThingsSfx.BilgeFlag, 3.5f);
    }

    private void OnCellProbed(BilgeProbeResult result)
    {
        if (result.HitMine)
        {
            ThingsSfx.PlayUi(ThingsSfx.BilgeMine, 6f);
            return;
        }

        if (result.FloodCleared)
            ThingsSfx.PlayUi(ThingsSfx.BilgeFlood, 5f);
        else if (!result.FoundLoot && !result.AllLootFound)
            ThingsSfx.PlayUi(ThingsSfx.BilgeProbe, 4.5f);

        if (result.FoundLoot || result.AllLootFound)
            SfxCmd.Play("event:/sfx/ui/enchant_shimmer");
    }

    private void BuildUi()
    {
        _titleFont = ThingsMinigameUiTheme.GetTitleFont();
        _bodyFont = ThingsMinigameUiTheme.GetBodyFont();
        _numberFont = ThingsMinigameUiTheme.GetNumberFont();

        _coverTex = ThingsMinigameUiTheme.TryLoadTexture(TileCoverPath);
        _glintTex = ThingsMinigameUiTheme.TryLoadTexture(TileGlintPath) ?? _coverTex;
        _flagTex = ThingsMinigameUiTheme.TryLoadTexture(FlagIconPath);
        _probeTex = ThingsMinigameUiTheme.TryLoadTexture(ProbeIconPath);
        _goldIcon = ThingsMinigameUiTheme.TryLoadTexture(GoldIconPath)
            ?? ThingsMinigameUiTheme.TryLoadTexture(GoldIconFallbackPath);
        _potionIcon = ThingsMinigameUiTheme.TryLoadTexture(PotionIconPath);
        _cardIcon = ThingsMinigameUiTheme.TryLoadTexture(CardIconPath)
            ?? ThingsMinigameUiTheme.TryLoadTexture(CardIconFallbackPath);
        _relicIcon = ThingsMinigameUiTheme.TryLoadTexture(RelicIconPath)
            ?? ThingsMinigameUiTheme.TryLoadTexture(RelicIconFallbackPath);
        _mineIcon = ThingsMinigameUiTheme.TryLoadTexture(MineIconPath);

        // 1. Deep nocturnal canal outer fill
        var outerFill = new ColorRect
        {
            Color = new Color("#040d11"),
            MouseFilter = MouseFilterEnum.Stop,
        };
        AddChild(outerFill);
        outerFill.SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
        outerFill.GuiInput += ev =>
        {
            if (ThingsModConfig.IsMobileModeEnabled && ev is InputEventMouseButton mb && mb.Pressed && mb.ButtonIndex == MouseButton.Left)
                ClearPinnedCellHoverTip();
        };

        // 2. Centered 1920x1080 artwork stage with pixel-locked pit playfield
        var stage = new Control
        {
            Name = "BilgeStage",
            MouseFilter = MouseFilterEnum.Ignore,
        };
        AddChild(stage);
        stage.AnchorLeft = 0.5f;
        stage.AnchorTop = 0.5f;
        stage.AnchorRight = 0.5f;
        stage.AnchorBottom = 0.5f;
        stage.OffsetLeft = -960f;
        stage.OffsetTop = -540f;
        stage.OffsetRight = 960f;
        stage.OffsetBottom = 540f;

        var bg = new TextureRect
        {
            Name = "BilgeBackdrop",
            Texture = ThingsMinigameUiTheme.TryLoadTexture(BackdropPath),
            ExpandMode = TextureRect.ExpandModeEnum.IgnoreSize,
            StretchMode = TextureRect.StretchModeEnum.Scale,
            MouseFilter = MouseFilterEnum.Ignore,
        };
        stage.AddChild(bg);
        bg.SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);

        // 3. Embedded 630x630 iron bilge grate pit (500..1130, 215..845)
        var playfield = new Control
        {
            Name = "BilgePlayfield",
            Position = new Vector2(500f, 215f),
            Size = new Vector2(630f, 630f),
            ClipContents = false,
            MouseFilter = MouseFilterEnum.Ignore,
        };
        stage.AddChild(playfield);

        Shader? waterShader = ThingsMinigameUiTheme.TryLoadShader(WaterShaderPath);
        if (waterShader != null)
        {
            var waterFx = new ColorRect
            {
                Name = "WaterCaustics",
                Color = Colors.White,
                Modulate = new Color(1f, 1f, 1f, 0.40f),
                Material = new ShaderMaterial { Shader = waterShader },
                MouseFilter = MouseFilterEnum.Ignore,
            };
            playfield.AddChild(waterFx);
            waterFx.SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
        }

        // 6x6 Grid: 6 * 96 + 5 * 6 = 606x606 centered cleanly with 12px inset inside 630x630 pit
        var grid = new GridContainer
        {
            Name = "BilgeGrid",
            Columns = BilgeSweepMinigame.GridWidth,
            Position = new Vector2(12f, 12f),
            Size = new Vector2(606f, 606f),
            MouseFilter = MouseFilterEnum.Ignore,
        };
        grid.AddThemeConstantOverride("h_separation", 6);
        grid.AddThemeConstantOverride("v_separation", 6);
        playfield.AddChild(grid);

        for (int y = 0; y < BilgeSweepMinigame.GridHeight; y++)
        {
            for (int x = 0; x < BilgeSweepMinigame.GridWidth; x++)
            {
                BilgeCell cell = _minigame.GetCell(x, y);
                int cx = x;
                int cy = y;

                var waterWash = new ColorRect
                {
                    Color = new Color(0.02f, 0.08f, 0.11f, 0.32f),
                    MouseFilter = MouseFilterEnum.Ignore,
                    Visible = false,
                };

                var coverArt = new TextureRect
                {
                    Texture = cell.HasGlint ? _glintTex : _coverTex,
                    ExpandMode = TextureRect.ExpandModeEnum.IgnoreSize,
                    StretchMode = TextureRect.StretchModeEnum.Scale,
                    MouseFilter = MouseFilterEnum.Ignore,
                };

                var glowOutline = ThingsMinigameUiTheme.CreateChamferOutline(new Color(0.95f, 0.76f, 0.28f, 0.65f), visible: false);
                var cursorOutline = ThingsMinigameUiTheme.CreateChamferOutline(ThingsMinigameUiTheme.FocusHighlightColor, visible: false);

                var flagIcon = new TextureRect
                {
                    Texture = _flagTex,
                    ExpandMode = TextureRect.ExpandModeEnum.IgnoreSize,
                    StretchMode = TextureRect.StretchModeEnum.KeepAspectCentered,
                    MouseFilter = MouseFilterEnum.Ignore,
                    Visible = false,
                };

                var lootIcon = new TextureRect
                {
                    ExpandMode = TextureRect.ExpandModeEnum.IgnoreSize,
                    StretchMode = TextureRect.StretchModeEnum.KeepAspectCentered,
                    MouseFilter = MouseFilterEnum.Ignore,
                    Visible = false,
                };

                var numberLabel = ThingsMinigameUiTheme.MakeLabel(
                    string.Empty,
                    38,
                    Colors.White,
                    _numberFont,
                    HorizontalAlignment.Center,
                    wrap: false,
                    outlineSize: 7,
                    outlineColor: new Color("#030c10"));

                var subLabel = ThingsMinigameUiTheme.MakeLabel(
                    string.Empty,
                    16,
                    new Color("#f8e08e"),
                    _numberFont,
                    HorizontalAlignment.Center,
                    wrap: false,
                    outlineSize: 6,
                    outlineColor: new Color("#030c10"));

                var node = new BilgeCellNode
                {
                    Cell = cell,
                    WaterWash = waterWash,
                    CoverArt = coverArt,
                    GlowOutline = glowOutline,
                    CursorOutline = cursorOutline,
                    FlagIcon = flagIcon,
                    LootIcon = lootIcon,
                    NumberLabel = numberLabel,
                    SubLabel = subLabel,
                    CustomMinimumSize = new Vector2(96f, 96f),
                    PivotOffset = new Vector2(48f, 48f),
                    MouseFilter = MouseFilterEnum.Stop,
                    FocusMode = FocusModeEnum.None,
                    MouseDefaultCursorShape = CursorShape.PointingHand,
                };

                node.AddChild(waterWash);
                waterWash.SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);

                node.AddChild(coverArt);
                coverArt.SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);

                node.AddChild(glowOutline);
                glowOutline.SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
                glowOutline.OffsetLeft = -4f;
                glowOutline.OffsetTop = -4f;
                glowOutline.OffsetRight = 4f;
                glowOutline.OffsetBottom = 4f;

                node.AddChild(flagIcon);
                flagIcon.SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
                flagIcon.OffsetLeft = 18f;
                flagIcon.OffsetTop = 16f;
                flagIcon.OffsetRight = -18f;
                flagIcon.OffsetBottom = -16f;

                node.AddChild(lootIcon);
                lootIcon.SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
                lootIcon.OffsetLeft = 16f;
                lootIcon.OffsetTop = 12f;
                lootIcon.OffsetRight = -16f;
                lootIcon.OffsetBottom = -22f;

                node.AddChild(numberLabel);
                numberLabel.SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);

                node.AddChild(subLabel);
                subLabel.SetAnchorsAndOffsetsPreset(LayoutPreset.BottomWide);
                subLabel.OffsetTop = -24f;
                subLabel.OffsetBottom = -2f;

                node.AddChild(cursorOutline);
                cursorOutline.SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
                cursorOutline.OffsetLeft = -6f;
                cursorOutline.OffsetTop = -6f;
                cursorOutline.OffsetRight = 6f;
                cursorOutline.OffsetBottom = 6f;

                node.GuiInput += ev => OnCellGuiInput(ev, node, cx, cy);
                node.MouseEntered += () =>
                {
                    if (ThingsModConfig.IsMobileModeEnabled)
                        return;
                    _cursorX = cx;
                    _cursorY = cy;
                    DisableCursorMode(node);
                    node.IsHovered = true;
                    if (!node.Cell.IsRevealed && !_minigame.IsComplete)
                    {
                        node.AnimateScale(1.04f);
                        long now = System.Environment.TickCount64;
                        if (now - _lastHoverTickMs >= HoverTickDebounceMs)
                        {
                            _lastHoverTickMs = now;
                            ThingsSfx.PlayUi(ThingsSfx.PlinkoTick, 1.5f);
                        }
                    }
                    RefreshCellVisual(node);
                    ShowCellHoverTip(node);
                };
                node.MouseExited += () =>
                {
                    if (ThingsModConfig.IsMobileModeEnabled)
                    {
                        node.IsHovered = false;
                        node.AnimateScale(1.0f);
                        RefreshCellVisual(node);
                        if (_touchPressedNode == node && !_longPressFlagTriggered)
                            _longPressCancelledByDrag = true;
                        return;
                    }
                    node.IsHovered = false;
                    node.AnimateScale(1.0f);
                    RefreshCellVisual(node);
                    ThingsMinigameUiTheme.HideHoverTip(node);
                };

                grid.AddChild(node);
                _cellNodes.Add(node);
            }
        }

        // In-world floating pop layer directly over the pit (replaces console log panel)
        _popLayer = ThingsMinigameUiTheme.FloatingPopLayer.Create(_titleFont);
        playfield.AddChild(_popLayer);

        // 4. Minimal vanilla CrystalSphere-style HUD layer (no top-left title, no bottom helper bar)
        var hud = new Control
        {
            Name = "HudRoot",
            MouseFilter = MouseFilterEnum.Ignore,
        };
        AddChild(hud);
        hud.SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);

        // Bottom-Left: Single bold vanilla DivinationsLeft counter (only adds red warning if lethal HP)
        _bottomStatusRtl = ThingsMinigameUiTheme.MakeOutlinedRichText(
            string.Empty,
            30,
            ThingsMinigameUiTheme.VanillaCream,
            new Color("#051117"),
            _titleFont,
            outlineSize: 10,
            shadowX: 4,
            shadowY: 3,
            align: HorizontalAlignment.Left,
            wrap: true);
        hud.AddChild(_bottomStatusRtl);
        _bottomStatusRtl.AnchorLeft = 0f;
        _bottomStatusRtl.AnchorRight = 0f;
        _bottomStatusRtl.AnchorTop = 1f;
        _bottomStatusRtl.AnchorBottom = 1f;
        _bottomStatusRtl.OffsetLeft = 56f;
        _bottomStatusRtl.OffsetRight = 460f;
        _bottomStatusRtl.OffsetTop = -112f;
        _bottomStatusRtl.OffsetBottom = -36f;

        // Right Column: Authentic vanilla CrystalSphere narrow 372px width (x = 1496..1868)
        var rightAnchor = new Control
        {
            Name = "RightUi",
            MouseFilter = MouseFilterEnum.Ignore,
        };
        hud.AddChild(rightAnchor);
        rightAnchor.AnchorLeft = 1f;
        rightAnchor.AnchorRight = 1f;
        rightAnchor.AnchorTop = 0f;
        rightAnchor.AnchorBottom = 1f;
        rightAnchor.OffsetLeft = -424f;
        rightAnchor.OffsetRight = -52f;
        rightAnchor.OffsetTop = 64f;
        rightAnchor.OffsetBottom = -196f;

        var rightCenter = new VBoxContainer
        {
            Alignment = BoxContainer.AlignmentMode.Center,
            MouseFilter = MouseFilterEnum.Ignore,
        };
        rightCenter.AddThemeConstantOverride("separation", 16);
        rightAnchor.AddChild(rightCenter);
        rightCenter.SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);

        // Two vertically stacked native-proportioned divine_button tools (like Big/Small Divination!)
        _probeModeButton = ThingsMinigameUiTheme.PaintedActionButton.Create(
            ThingsMinigameUiTheme.Tr("THINGS_BILGE_MINES.ui.modeProbe"),
            new Vector2(372f, 76f),
            baseTint: new Color("#729aa8"),
            activeTint: new Color("#91c5d6"),
            outlineColor: ThingsMinigameUiTheme.VanillaWarmOutline,
            font: _titleFont,
            fontSize: 22,
            icon: _probeTex,
            textColor: new Color("#f6e095"));
        _probeModeButton.PlayDefaultClickSfx = false;
        _probeModeButton.Pressed += () => SetFlagMode(false);
        WireSideButtonNavigation(_probeModeButton);
        rightCenter.AddChild(_probeModeButton);

        _flagModeButton = ThingsMinigameUiTheme.PaintedActionButton.Create(
            ThingsMinigameUiTheme.Tr("THINGS_BILGE_MINES.ui.modeFlag"),
            new Vector2(372f, 76f),
            baseTint: new Color("#77828c"),
            activeTint: new Color("#c27076"),
            outlineColor: new Color(0.95f, 0.46f, 0.42f, 0.80f),
            font: _titleFont,
            fontSize: 22,
            icon: _flagTex,
            textColor: new Color("#fbeae3"));
        _flagModeButton.PlayDefaultClickSfx = false;
        _flagModeButton.Pressed += () => SetFlagMode(true);
        WireSideButtonNavigation(_flagModeButton);
        rightCenter.AddChild(_flagModeButton);

        // Single clean translucent narrow Crystal-Sphere plaque (ZERO dividers, ZERO 0-value table, ZERO log)
        PanelContainer plaque = ThingsMinigameUiTheme.CreateCrystalPlaquePanel(
            new Color(0.02f, 0.10f, 0.14f, 0.84f),
            padH: 24,
            padV: 22);
        rightCenter.AddChild(plaque);

        var plaqueBox = new VBoxContainer { MouseFilter = MouseFilterEnum.Ignore };
        plaqueBox.AddThemeConstantOverride("separation", 14);
        plaque.AddChild(plaqueBox);

        _plaqueBodyRtl = ThingsMinigameUiTheme.MakeVanillaPlaqueBody(string.Empty, _bodyFont, fontSize: 18);
        plaqueBox.AddChild(_plaqueBodyRtl);

        _lootStrip = ThingsMinigameUiTheme.CompactLootStrip.Create(_numberFont);
        plaqueBox.AddChild(_lootStrip);

        // Authentic bottom-right vanilla STS2 ProceedButton (replaces stretched 504px footer bar!)
        _primaryActionButton = ThingsMinigameUiTheme.NativeProceedButton.Create(string.Empty, _titleFont, fontSize: 28);
        _primaryActionButton.AnchorBottomRight(rightInset: 54f, bottomInset: 48f);
        _primaryActionButton.Pressed += OnPrimaryActionPressed;
        WireSideButtonNavigation(_primaryActionButton);
        hud.AddChild(_primaryActionButton);

        ApplyMobileModeUi();
    }

    private void ApplyMobileModeUi()
    {
        if (_probeModeButton == null || _flagModeButton == null || _plaqueBodyRtl == null)
            return;

        bool isMobile = ThingsModConfig.IsMobileModeEnabled;
        if (isMobile)
        {
            _probeModeButton.Text = ThingsMinigameUiTheme.TrOrFallback("THINGS_BILGE_MINES.ui.btnModeProbeMobile", "探测", "Probe");
            _flagModeButton.Text = ThingsMinigameUiTheme.TrOrFallback("THINGS_BILGE_MINES.ui.btnModeFlagMobile", "标记", "Flag");
            string mobileHint = (_minigame.ProbesUsed == 0 && !_minigame.IsComplete)
                ? ThingsMinigameUiTheme.TrOrFallback(
                    "THINGS_BILGE_MINES.ui.statusReadyMobile",
                    "点按暗格进行探测，或切换「标记」/ 长按暗格标记毒囊。",
                    "Tap hidden grates to probe, or switch to Flag / long-press to mark venom sacs.")
                : ThingsMinigameUiTheme.TrOrFallback(
                    "THINGS_BILGE_MINES.ui.controlsHintMobile",
                    "切换「探测 / 标记」点按格子；探测模式下长按隐藏格可快捷插旗",
                    "Switch between Probe / Flag and tap tiles; long-press a hidden tile in Probe mode to quick-flag");
            _plaqueBodyRtl.Text =
                $"{ThingsMinigameUiTheme.Tr("THINGS_BILGE_MINES.ui.rules", ("MineDamage", BilgeSweepMinigame.MineBurstDamage))}\n\n" +
                $"[color=#f2da8a]{ThingsMinigameUiTheme.Tr("THINGS_BILGE_MINES.ui.legendGlint")}[/color]\n\n" +
                $"[color=#9fdcf0]{mobileHint}[/color]";
        }
        else
        {
            _probeModeButton.Text = ThingsMinigameUiTheme.Tr("THINGS_BILGE_MINES.ui.modeProbe");
            _flagModeButton.Text = ThingsMinigameUiTheme.Tr("THINGS_BILGE_MINES.ui.modeFlag");
            _plaqueBodyRtl.Text =
                $"{ThingsMinigameUiTheme.Tr("THINGS_BILGE_MINES.ui.rules", ("MineDamage", BilgeSweepMinigame.MineBurstDamage))}\n\n" +
                $"[color=#f2da8a]{ThingsMinigameUiTheme.Tr("THINGS_BILGE_MINES.ui.legendGlint")}[/color]";
        }
    }

    private void ShowCellHoverTip(BilgeCellNode node)
    {
        BilgeCell cell = node.Cell;
        if (!cell.IsRevealed)
            return;

        if (cell.IsMine)
        {
            ThingsMinigameUiTheme.ShowLocalizedHoverTip(
                node,
                "THINGS_BILGE_MINES.ui.cellSac",
                ThingsMinigameUiTheme.Tr("THINGS_BILGE_MINES.ui.statusBurst", ("MineDamage", BilgeSweepMinigame.MineBurstDamage)),
                ResolveCachedTexture(ref _mineIcon, MineIconPath),
                HoverTipAlignment.Right);
            return;
        }

        switch (cell.LootKind)
        {
            case BilgeLootKind.GoldSmall:
            case BilgeLootKind.GoldMedium:
                ThingsMinigameUiTheme.ShowLocalizedHoverTip(
                    node,
                    "THINGS_BILGE_MINES.ui.haulTitle",
                    ThingsMinigameUiTheme.Tr("THINGS_BILGE_MINES.ui.statusFoundGold", ("Value", cell.GoldValue)),
                    ResolveCachedTexture(ref _goldIcon, GoldIconPath, GoldIconFallbackPath),
                    HoverTipAlignment.Right);
                break;
            case BilgeLootKind.Potion:
                ThingsMinigameUiTheme.ShowLocalizedHoverTip(
                    node,
                    "THINGS_BILGE_MINES.ui.cellPotion",
                    ThingsMinigameUiTheme.Tr("THINGS_BILGE_MINES.ui.statusFoundPotion"),
                    ResolveCachedTexture(ref _potionIcon, PotionIconPath),
                    HoverTipAlignment.Right);
                break;
            case BilgeLootKind.Card:
                ThingsMinigameUiTheme.ShowLocalizedHoverTip(
                    node,
                    "THINGS_BILGE_MINES.ui.cellCard",
                    ThingsMinigameUiTheme.Tr("THINGS_BILGE_MINES.ui.statusFoundCard"),
                    ResolveCachedTexture(ref _cardIcon, CardIconPath, CardIconFallbackPath),
                    HoverTipAlignment.Right);
                break;
            case BilgeLootKind.CommonRelic:
                ThingsMinigameUiTheme.ShowLocalizedHoverTip(
                    node,
                    "THINGS_BILGE_MINES.ui.cellRelic",
                    ThingsMinigameUiTheme.Tr("THINGS_BILGE_MINES.ui.statusFoundRelic"),
                    ResolveCachedTexture(ref _relicIcon, RelicIconPath, RelicIconFallbackPath),
                    HoverTipAlignment.Right);
                break;
        }
    }

    private void OnCellGuiInput(InputEvent ev, BilgeCellNode node, int x, int y)
    {
        if (ev is InputEventMouseButton)
        {
            _cursorX = x;
            _cursorY = y;
            DisableCursorMode(node);
        }

        if (ThingsModConfig.IsMobileModeEnabled)
        {
            if (ev is InputEventMouseMotion mm &&
                _touchPressedNode == node &&
                !_longPressFlagTriggered &&
                !_longPressCancelledByDrag &&
                mm.Position.DistanceTo(_touchPressStartPos) > MobileLongPressMoveCancelPx)
            {
                _longPressCancelledByDrag = true;
                return;
            }

            if (ev is not InputEventMouseButton mbMobile)
                return;

            if (mbMobile.Pressed && mbMobile.ButtonIndex == MouseButton.Right && !_minigame.IsComplete)
            {
                ClearPinnedCellHoverTip();
                _minigame.ToggleFlag(x, y);
                AcceptEvent();
                return;
            }

            if (mbMobile.ButtonIndex != MouseButton.Left)
                return;

            if (mbMobile.Pressed)
            {
                if (node.Cell.IsRevealed)
                {
                    _touchPressedNode = node;
                    _touchPressedX = x;
                    _touchPressedY = y;
                    _touchPressStartPos = mbMobile.Position;
                    _touchPressElapsed = 0f;
                    _longPressFlagTriggered = false;
                    _longPressCancelledByDrag = false;
                }
                else if (!_minigame.IsComplete)
                {
                    _touchPressedNode = node;
                    _touchPressedX = x;
                    _touchPressedY = y;
                    _touchPressStartPos = mbMobile.Position;
                    _touchPressElapsed = 0f;
                    _longPressFlagTriggered = false;
                    _longPressCancelledByDrag = false;
                    node.AnimateScale(0.96f);
                }
                else
                {
                    ClearPinnedCellHoverTip();
                }
                AcceptEvent();
                return;
            }

            bool wasThisNode = _touchPressedNode == node;
            bool wasLongPress = _longPressFlagTriggered;
            bool inside = wasThisNode && new Rect2(Vector2.Zero, node.Size).HasPoint(mbMobile.Position);
            ResetTouchPress();
            node.IsHovered = false;
            node.AnimateScale(1.0f);
            RefreshCellVisual(node);

            if (!wasThisNode)
                return;

            if (!wasLongPress && inside)
            {
                if (node.Cell.IsRevealed)
                {
                    if (HasCellHoverTip(node.Cell))
                    {
                        if (_pinnedTipNode == node)
                        {
                            ClearPinnedCellHoverTip();
                        }
                        else
                        {
                            ClearPinnedCellHoverTip();
                            ShowCellHoverTip(node);
                            _pinnedTipNode = node;
                        }
                    }
                    else
                    {
                        ClearPinnedCellHoverTip();
                    }
                }
                else if (!_minigame.IsComplete)
                {
                    ClearPinnedCellHoverTip();
                    if (_flagMode)
                    {
                        _minigame.ToggleFlag(x, y);
                    }
                    else
                    {
                        bool wasRevealed = node.Cell.IsRevealed;
                        _minigame.ProbeCell(x, y);
                        if (!wasRevealed && node.Cell.IsRevealed)
                            PopCellFeedback(node);
                    }
                }
            }
            AcceptEvent();
            return;
        }

        if (ev is not InputEventMouseButton mb || !mb.Pressed)
            return;
        if (_minigame.IsComplete)
            return;

        if (mb.ButtonIndex == MouseButton.Right)
        {
            _minigame.ToggleFlag(x, y);
            AcceptEvent();
            return;
        }

        if (mb.ButtonIndex == MouseButton.Left)
        {
            if (_flagMode)
            {
                _minigame.ToggleFlag(x, y);
            }
            else
            {
                bool wasRevealed = node.Cell.IsRevealed;
                _minigame.ProbeCell(x, y);
                if (!wasRevealed && node.Cell.IsRevealed)
                    PopCellFeedback(node);
            }
            AcceptEvent();
        }
    }

    private void PopCellFeedback(BilgeCellNode node)
    {
        Vector2 popPos = new Vector2(12f, 12f) + node.Position + node.Size * 0.5f;
        BilgeCell cell = node.Cell;
        if (cell.IsMine)
        {
            _popLayer.Pop(popPos, $"-{BilgeSweepMinigame.MineBurstDamage} HP", new Color("#ff8882"), 26);
        }
        else if (cell.LootKind == BilgeLootKind.GoldSmall || cell.LootKind == BilgeLootKind.GoldMedium)
        {
            _popLayer.Pop(popPos, $"+{cell.GoldValue}G", new Color("#ffe37d"), 25);
        }
        else if (cell.LootKind == BilgeLootKind.Potion)
        {
            _popLayer.Pop(popPos, ThingsMinigameUiTheme.Tr("THINGS_BILGE_MINES.ui.cellPotion"), new Color("#8cf0c8"), 24);
        }
        else if (cell.LootKind == BilgeLootKind.Card)
        {
            _popLayer.Pop(popPos, ThingsMinigameUiTheme.Tr("THINGS_BILGE_MINES.ui.cellCard"), new Color("#9cd4ff"), 24);
        }
        else if (cell.LootKind == BilgeLootKind.CommonRelic)
        {
            _popLayer.Pop(popPos, ThingsMinigameUiTheme.Tr("THINGS_BILGE_MINES.ui.cellRelic"), new Color("#ffe37d"), 26);
        }
    }

    private void SetFlagMode(bool flagMode)
    {
        if (_flagMode == flagMode)
            return;
        ClearPinnedCellHoverTip();
        _flagMode = flagMode;
        ThingsSfx.PlayUi(ThingsSfx.BilgeFlag, 3.5f);
        RefreshModeButtons();
    }

    private void OnPrimaryActionPressed()
    {
        ClearPinnedCellHoverTip();
        if (_minigame.IsComplete)
            _minigame.ConfirmExit();
        else
            _minigame.CashOutAndFinish();
    }

    private void RefreshAll()
    {
        RefreshModeButtons();
        RefreshStatus();
        RefreshCells();
        ConfigureFocusNeighbors();
        if (_minigame.IsComplete && Visible && IsInsideTree() &&
            (_cursorModeActive || ThingsMinigameUiTheme.IsDirectionalNavigationActive()) &&
            !_primaryActionButton.HasFocus())
        {
            _primaryActionButton.GrabFocus();
        }
        UpdateCursorVisuals();
    }

    private void RefreshModeButtons()
    {
        bool disabled = _minigame.IsComplete;
        _probeModeButton.Disabled = disabled;
        _flagModeButton.Disabled = disabled;
        _probeModeButton.Active = !disabled && !_flagMode;
        _flagModeButton.Active = !disabled && _flagMode;
    }

    private bool CanReloadTextures() =>
        GodotObject.IsInstanceValid(this) && !IsQueuedForDeletion() && IsInsideTree() && Visible;

    private Texture2D? ResolveCachedTexture(ref Texture2D? slot, string resPath, string? fallbackResPath = null) =>
        CanReloadTextures()
            ? ThingsMinigameUiTheme.TryEnsureValidTexture(ref slot, resPath, fallbackResPath)
            : (ThingsMinigameUiTheme.IsValidTexture(slot) ? slot : null);

    private void RefreshStatus()
    {
        if (!GodotObject.IsInstanceValid(this) || IsQueuedForDeletion() || _minigame == null)
            return;

        int curHp = _minigame.Owner.Creature.CurrentHp;
        bool lethal = !_minigame.IsComplete && curHp <= BilgeSweepMinigame.MineBurstDamage;

        string probesLine = ThingsMinigameUiTheme.Tr(
            "THINGS_BILGE_MINES.ui.probesLabel",
            ("Remaining", $"[color=#ffd100]{_minigame.ProbesRemaining}[/color]"),
            ("Max", _minigame.MaxProbes));
        if (lethal)
        {
            string warn = ThingsMinigameUiTheme.Tr(
                "THINGS_BILGE_MINES.ui.lethalWarning",
                ("MineDamage", BilgeSweepMinigame.MineBurstDamage));
            _bottomStatusRtl.Text = $"{probesLine}\n[font_size=17][color=#ff847d]{warn}[/color][/font_size]";
        }
        else
        {
            _bottomStatusRtl.Text = probesLine;
        }

        Texture2D? goldIcon = ResolveCachedTexture(ref _goldIcon, GoldIconPath, GoldIconFallbackPath);
        Texture2D? potionIcon = ResolveCachedTexture(ref _potionIcon, PotionIconPath);
        Texture2D? cardIcon = ResolveCachedTexture(ref _cardIcon, CardIconPath, CardIconFallbackPath);
        Texture2D? relicIcon = ResolveCachedTexture(ref _relicIcon, RelicIconPath, RelicIconFallbackPath);
        _lootStrip.SetEntries(
            (goldIcon, _minigame.CollectedGold > 0 ? $"+{_minigame.CollectedGold}G" : string.Empty, new Color("#ffe37d")),
            (potionIcon, _minigame.CollectedPotions > 0 ? $"×{_minigame.CollectedPotions}" : string.Empty, new Color("#9cf0cc")),
            (cardIcon, _minigame.CollectedCards > 0 ? $"×{_minigame.CollectedCards}" : string.Empty, new Color("#a4d2ff")),
            (relicIcon, _minigame.CollectedCommonRelics > 0 ? $"×{_minigame.CollectedCommonRelics}" : string.Empty, new Color("#ffe89c")));

        bool hasLoot = _minigame.BuildOutcome().HasAnyLoot;
        if (_minigame.IsComplete)
        {
            _primaryActionButton.Text = ThingsMinigameUiTheme.Tr(
                hasLoot ? "THINGS_BILGE_MINES.ui.btnClaim" : "THINGS_BILGE_MINES.ui.btnContinue");
            _primaryActionButton.Active = true;
        }
        else
        {
            _primaryActionButton.Text = ThingsMinigameUiTheme.Tr(
                hasLoot ? "THINGS_BILGE_MINES.ui.btnCashOut" : "THINGS_BILGE_MINES.ui.btnLeaveEmpty");
            _primaryActionButton.Active = hasLoot;
        }

        if (ThingsModConfig.IsMobileModeEnabled)
            ApplyMobileModeUi();
    }

    private void RefreshCells()
    {
        foreach (BilgeCellNode node in _cellNodes)
            RefreshCellVisual(node);
    }

    private void RefreshCellVisual(BilgeCellNode node)
    {
        if (!GodotObject.IsInstanceValid(this) ||
            IsQueuedForDeletion() ||
            _minigame == null ||
            !GodotObject.IsInstanceValid(node) ||
            !GodotObject.IsInstanceValid(node.CoverArt) ||
            !GodotObject.IsInstanceValid(node.LootIcon) ||
            !GodotObject.IsInstanceValid(node.FlagIcon) ||
            !GodotObject.IsInstanceValid(node.WaterWash) ||
            !GodotObject.IsInstanceValid(node.NumberLabel) ||
            !GodotObject.IsInstanceValid(node.SubLabel) ||
            !GodotObject.IsInstanceValid(node.GlowOutline) ||
            !GodotObject.IsInstanceValid(node.CursorOutline))
        {
            return;
        }

        BilgeCell cell = node.Cell;
        node.LootIcon.Visible = false;
        node.FlagIcon.Visible = false;
        node.NumberLabel.Text = string.Empty;
        node.SubLabel.Text = string.Empty;
        node.GlowOutline.Visible = false;
        node.CursorOutline.Visible = _cursorModeActive && !_minigame.IsComplete && !IsAnySideButtonFocused()
            && cell.X == _cursorX && cell.Y == _cursorY;

        if (!cell.IsRevealed)
        {
            node.WaterWash.Visible = false;
            node.CoverArt.Visible = true;
            node.MouseDefaultCursorShape = _minigame.IsComplete ? CursorShape.Arrow : CursorShape.PointingHand;

            if (cell.IsFlagged)
            {
                Texture2D? coverTex = ResolveCachedTexture(ref _coverTex, TileCoverPath);
                Texture2D? flagTex = ResolveCachedTexture(ref _flagTex, FlagIconPath);
                node.CoverArt.Texture = coverTex;
                node.CoverArt.SelfModulate = node.IsHovered ? new Color("#d89096") : new Color("#ba787e");
                node.FlagIcon.Texture = flagTex;
                node.FlagIcon.Visible = flagTex != null;
                node.GlowOutline.Visible = true;
                node.GlowOutline.Modulate = new Color(0.95f, 0.44f, 0.40f, node.IsHovered ? 0.72f : 0.45f);
            }
            else if (cell.HasGlint)
            {
                Texture2D? glintTex = ResolveCachedTexture(ref _glintTex, TileGlintPath, TileCoverPath);
                node.CoverArt.Texture = glintTex;
                node.CoverArt.SelfModulate = node.IsHovered ? new Color("#fff2cc") : Colors.White;
                if (node.IsHovered && !_minigame.IsComplete)
                {
                    node.GlowOutline.Visible = true;
                    node.GlowOutline.Modulate = new Color(0.96f, 0.78f, 0.28f, 0.68f);
                }
            }
            else
            {
                Texture2D? coverTex = ResolveCachedTexture(ref _coverTex, TileCoverPath);
                node.CoverArt.Texture = coverTex;
                node.CoverArt.SelfModulate = node.IsHovered && !_minigame.IsComplete ? new Color("#cde8ef") : Colors.White;
                if (node.IsHovered && !_minigame.IsComplete)
                {
                    node.GlowOutline.Visible = true;
                    node.GlowOutline.Modulate = new Color(0.82f, 0.90f, 0.94f, 0.50f);
                }
            }
            return;
        }

        // Revealed cell: hatch lid vanishes to unveil dark swirling canal water below
        node.CoverArt.Visible = false;
        node.WaterWash.Visible = true;
        node.MouseDefaultCursorShape = CursorShape.Arrow;

        if (cell.IsMine)
        {
            node.WaterWash.Color = cell.WasTriggeredMine
                ? new Color(0.42f, 0.10f, 0.16f, 0.76f)
                : new Color(0.24f, 0.08f, 0.13f, 0.54f);
            node.GlowOutline.Visible = true;
            node.GlowOutline.Modulate = cell.WasTriggeredMine
                ? new Color(0.96f, 0.36f, 0.36f, 0.85f)
                : new Color(0.84f, 0.36f, 0.44f, 0.48f);
            node.LootIcon.OffsetLeft = 16f;
            node.LootIcon.OffsetTop = 8f;
            node.LootIcon.OffsetRight = -16f;
            node.LootIcon.OffsetBottom = -24f;
            Texture2D? mineIcon = ResolveCachedTexture(ref _mineIcon, MineIconPath);
            node.LootIcon.Texture = mineIcon;
            node.LootIcon.Visible = mineIcon != null;
            node.SubLabel.Text = ThingsMinigameUiTheme.Tr("THINGS_BILGE_MINES.ui.cellSac");
            node.SubLabel.AddThemeColorOverride("font_color", new Color("#ff9ba2"));
            return;
        }

        if (cell.LootKind != BilgeLootKind.None)
        {
            node.WaterWash.Color = new Color(0.08f, 0.23f, 0.19f, 0.58f);
            node.GlowOutline.Visible = true;
            node.GlowOutline.Modulate = new Color(0.88f, 0.78f, 0.38f, 0.55f);
            Texture2D? lootTex = cell.LootKind switch
            {
                BilgeLootKind.GoldSmall or BilgeLootKind.GoldMedium => ResolveCachedTexture(ref _goldIcon, GoldIconPath, GoldIconFallbackPath),
                BilgeLootKind.Potion => ResolveCachedTexture(ref _potionIcon, PotionIconPath),
                BilgeLootKind.Card => ResolveCachedTexture(ref _cardIcon, CardIconPath, CardIconFallbackPath),
                BilgeLootKind.CommonRelic => ResolveCachedTexture(ref _relicIcon, RelicIconPath, RelicIconFallbackPath),
                _ => null,
            };
            node.LootIcon.Texture = lootTex;
            node.LootIcon.Visible = lootTex != null;

            bool isGold = cell.LootKind is BilgeLootKind.GoldSmall or BilgeLootKind.GoldMedium;
            if (isGold)
            {
                node.LootIcon.OffsetLeft = 18f;
                node.LootIcon.OffsetTop = 8f;
                node.LootIcon.OffsetRight = -18f;
                node.LootIcon.OffsetBottom = -24f;
                node.SubLabel.Text = $"+{cell.GoldValue}G";
                node.SubLabel.AddThemeColorOverride("font_color", new Color("#fae28e"));
            }
            else
            {
                // Unmistakable vanilla Crystal Sphere icons stand cleanly on their own — no redundant text tags!
                node.LootIcon.OffsetLeft = 14f;
                node.LootIcon.OffsetTop = 14f;
                node.LootIcon.OffsetRight = -14f;
                node.LootIcon.OffsetBottom = -14f;
                node.SubLabel.Text = string.Empty;
            }

            if (cell.AdjacentMines > 0)
            {
                node.NumberLabel.Text = cell.AdjacentMines.ToString();
                node.NumberLabel.HorizontalAlignment = HorizontalAlignment.Right;
                node.NumberLabel.VerticalAlignment = VerticalAlignment.Top;
                node.NumberLabel.OffsetLeft = 0f;
                node.NumberLabel.OffsetTop = 3f;
                node.NumberLabel.OffsetRight = -7f;
                node.NumberLabel.OffsetBottom = 0f;
                node.NumberLabel.AddThemeFontSizeOverride("font_size", 20);
                node.NumberLabel.AddThemeColorOverride("font_color", GetNumberColor(cell.AdjacentMines));
            }
            return;
        }

        // Revealed safe open canal water
        node.WaterWash.Color = new Color(0.02f, 0.08f, 0.11f, 0.26f);
        node.NumberLabel.HorizontalAlignment = HorizontalAlignment.Center;
        node.NumberLabel.VerticalAlignment = VerticalAlignment.Center;
        node.NumberLabel.OffsetLeft = 0f;
        node.NumberLabel.OffsetTop = 0f;
        node.NumberLabel.OffsetRight = 0f;
        node.NumberLabel.OffsetBottom = 0f;
        node.NumberLabel.AddThemeFontSizeOverride("font_size", 38);
        if (cell.AdjacentMines > 0)
        {
            node.NumberLabel.Text = cell.AdjacentMines.ToString();
            node.NumberLabel.AddThemeColorOverride("font_color", GetNumberColor(cell.AdjacentMines));
        }
        else
        {
            node.NumberLabel.Text = string.Empty;
        }
    }

    private static Color GetNumberColor(int adjacentMines) => adjacentMines switch
    {
        1 => new Color("#7ee0ff"),
        2 => new Color("#8ef2a4"),
        3 => new Color("#ffd966"),
        4 => new Color("#ff9d6e"),
        _ => new Color("#ff7684"),
    };
}
