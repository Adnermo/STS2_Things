using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using Godot;
using MegaCrit.Sts2.addons.mega_text;
using MegaCrit.Sts2.Core.ControllerInput;
using MegaCrit.Sts2.Core.Helpers;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Nodes.Combat;
using MegaCrit.Sts2.Core.Nodes.CommonUi;
using MegaCrit.Sts2.Core.Nodes.GodotExtensions;
using STS2_Things.Config;

namespace STS2_Things.UI.Config;

/// <summary>
/// Self-contained right-click tuning popup overlay inside <see cref="NThingsSettingsSubmenu"/>.
/// Supports Weight (0..1000%), Overall Stats (50..300%, mapped to 0..250 on <see cref="NSlider"/>
/// to avoid NSlider's MinValue==0 assumption), Boss Forced toggle with slot-conflict feedback,
/// real-time Event act-share calculation, and per-item Reset.
/// </summary>
public partial class NThingsTuningPopup : Control
{
    private const int StatMinPercent = 50;
    private const int StatMaxPercent = 300;
    private const int WeightMinPercent = 0;
    private const int WeightMaxPercent = 1000;

    private BossConfigItem? _bossItem;
    private EncounterConfigItem? _encounterItem;
    private EventConfigItem? _eventItem;

    private PanelContainer _card = null!;
    private MegaLabel _titleLabel = null!;
    private MegaLabel _subtitleLabel = null!;
    private PanelContainer _readOnlyBanner = null!;
    private MegaLabel _readOnlyLabel = null!;

    private VBoxContainer _weightSection = null!;
    private MegaLabel _weightValueLabel = null!;
    private NSlider _weightSlider = null!;
    private NSelectionReticle? _weightSliderReticle;

    private PanelContainer _eventShareBox = null!;
    private MegaRichTextLabel _eventShareLabel = null!;

    private VBoxContainer _statSection = null!;
    private MegaLabel _statValueLabel = null!;
    private NSlider _statSlider = null!;
    private NSelectionReticle? _statSliderReticle;

    private VBoxContainer _forcedSection = null!;
    private MegaLabel _forcedTitleLabel = null!;
    private NTickbox _forcedTickbox = null!;
    private Action<bool> _setForcedTickboxSilent = _ => { };
    private MegaRichTextLabel _forcedConflictLabel = null!;

    private NButton _resetButton = null!;
    private NButton _closeButton = null!;

    private bool _built;
    private bool _suppressCallbacks;
    private bool _dirtyPendingSave;
    private bool _isBlockingHotkeys;
    private Control? _previousFocusOwner;
    private Tween? _animTween;

    public event Action? Closed;

    public bool IsOpen => Visible && (_bossItem != null || _encounterItem != null || _eventItem != null);

    public override void _Ready()
    {
        EnsureBuilt();
        Visible = false;
        ProcessMode = ProcessModeEnum.Inherit;
    }

    public override void _ExitTree()
    {
        if (_dirtyPendingSave)
        {
            _dirtyPendingSave = false;
            ThingsModConfig.Save();
        }
        if (_isBlockingHotkeys)
        {
            _isBlockingHotkeys = false;
            NHotkeyManager.Instance?.RemoveBlockingScreen(this);
        }
        _previousFocusOwner = null;
        base._ExitTree();
    }

    public override void _Input(InputEvent @event)
    {
        if (!Visible || !IsVisibleInTree())
            return;

        bool isCancel =
            @event.IsActionPressed(MegaInput.cancel) ||
            @event.IsActionPressed(MegaInput.pauseAndBack) ||
            @event.IsActionPressed(MegaInput.back) ||
            (@event is InputEventKey { Pressed: true, Echo: false, Keycode: Key.Escape });

        if (isCancel)
        {
            GetViewport()?.SetInputAsHandled();
            ThingsConfigUiHelpers.PlayUiBack();
            ClosePopup();
        }
    }

    public void OpenForBoss(BossConfigItem item)
    {
        EnsureBuilt();
        _bossItem = item;
        _encounterItem = null;
        _eventItem = null;
        _dirtyPendingSave = false;

        RefreshFromConfig();
        ShowAnimated();
    }

    public void OpenForEncounter(EncounterConfigItem item)
    {
        EnsureBuilt();
        _bossItem = null;
        _encounterItem = item;
        _eventItem = null;
        _dirtyPendingSave = false;

        RefreshFromConfig();
        ShowAnimated();
    }

    public void OpenForEvent(EventConfigItem item)
    {
        EnsureBuilt();
        _bossItem = null;
        _encounterItem = null;
        _eventItem = item;
        _dirtyPendingSave = false;

        RefreshFromConfig();
        ShowAnimated();
    }

    public void ClosePopup()
    {
        if (!Visible)
        {
            if (_isBlockingHotkeys)
            {
                _isBlockingHotkeys = false;
                NHotkeyManager.Instance?.RemoveBlockingScreen(this);
            }
            _previousFocusOwner = null;
            return;
        }

        if (_dirtyPendingSave)
        {
            _dirtyPendingSave = false;
            ThingsModConfig.Save();
        }

        _animTween?.Kill();
        _weightSliderReticle?.OnDeselect();
        _statSliderReticle?.OnDeselect();
        _forcedTickbox?.GetNodeOrNull<NSelectionReticle>("SelectionReticle")?.OnDeselect();
        _resetButton?.GetNodeOrNull<NSelectionReticle>("SelectionReticle")?.OnDeselect();
        _closeButton?.GetNodeOrNull<NSelectionReticle>("SelectionReticle")?.OnDeselect();

        if (_isBlockingHotkeys)
        {
            _isBlockingHotkeys = false;
            NHotkeyManager.Instance?.RemoveBlockingScreen(this);
        }

        Control? restoreFocus = _previousFocusOwner;
        _previousFocusOwner = null;

        Visible = false;
        _bossItem = null;
        _encounterItem = null;
        _eventItem = null;

        if (restoreFocus != null &&
            GodotObject.IsInstanceValid(restoreFocus) &&
            restoreFocus.IsInsideTree() &&
            restoreFocus.IsVisibleInTree() &&
            restoreFocus.FocusMode != FocusModeEnum.None)
        {
            restoreFocus.GrabFocus();
        }

        Closed?.Invoke();
    }

    public void RefreshFromConfig()
    {
        if (!_built || (!IsOpen && _bossItem == null && _encounterItem == null && _eventItem == null))
            return;

        _suppressCallbacks = true;
        try
        {
            if (_bossItem != null)
            {
                RefreshBoss(_bossItem);
            }
            else if (_encounterItem != null)
            {
                RefreshEncounter(_encounterItem);
            }
            else if (_eventItem != null)
            {
                RefreshEvent(_eventItem);
            }
        }
        finally
        {
            _suppressCallbacks = false;
        }
    }

    private void RefreshBoss(BossConfigItem item)
    {
        EncounterModel? encounter = TryResolveEncounter(item.GetEncounter);
        string name = encounter != null
            ? ThingsConfigUiHelpers.SafeGetLocText(encounter.Title, item.Id)
            : item.Id;
        string actLabel = ThingsConfigUiHelpers.GetGroupOrRoleDisplayName(item.ActGroupKey);
        bool enabled = ThingsModConfig.IsEnabled(item.EnabledKey);
        bool forced = ThingsModConfig.IsForced(item.ForcedKey);
        int weight = Math.Clamp(ThingsModConfig.GetInt(item.WeightKey), WeightMinPercent, WeightMaxPercent);
        int stat = Math.Clamp(ThingsModConfig.GetInt(item.StatKey), StatMinPercent, StatMaxPercent);
        bool canEditWeight = ThingsModConfig.CanEdit(item.WeightKey);
        bool canEditStat = ThingsModConfig.CanEdit(item.StatKey);
        bool canEditForced = ThingsModConfig.CanEdit(item.ForcedKey);
        bool canForceSlot = ThingsModConfig.CanForce(item.ForcedKey);

        _titleLabel.SetTextAutoSize(name);
        string statusText = forced
            ? ThingsConfigUiHelpers.Loc("THINGS_CFG_BADGE_FORCED", "必出", "Forced")
            : (enabled
                ? (ThingsConfigUiHelpers.IsChinese() ? "已启用" : "Enabled")
                : ThingsConfigUiHelpers.Loc("THINGS_CFG_STATE_OFF", "已关闭", "OFF"));
        _subtitleLabel.SetTextAutoSize($"{actLabel}  ·  Boss  ·  {statusText}");

        ApplyReadOnlyBanner(canEditWeight || canEditStat || canEditForced);

        _weightSection.Visible = true;
        SetSliderState(_weightSlider, weight, canEditWeight);
        UpdateWeightValueLabel(weight);

        _eventShareBox.Visible = false;

        _statSection.Visible = true;
        SetSliderState(_statSlider, stat - StatMinPercent, canEditStat);
        UpdateStatValueLabel(stat);

        _forcedSection.Visible = true;
        _setForcedTickboxSilent(forced);
        bool forcedEditable = canEditForced && (forced || canForceSlot);
        _forcedTickbox.SetEnabled(forcedEditable);
        if (!forcedEditable)
            _forcedTickbox.GetNodeOrNull<NSelectionReticle>("SelectionReticle")?.OnDeselect();
        _forcedTitleLabel.Modulate = forcedEditable ? Colors.White : ThingsConfigUiHelpers.MutedText;

        if (!forced && !canForceSlot)
        {
            string conflictName = ResolveConflictingBossName(item);
            string conflictText = ThingsConfigUiHelpers.LocFormatted(
                "THINGS_CFG_POPUP_FORCED_CONFLICT",
                "同幕已有其他强制 Boss（{0}），请先取消该 Boss 的强制选项。",
                "Another Boss in this act is already forced ({0}). Disable it first.",
                conflictName);
            _forcedConflictLabel.Text = conflictText;
            _forcedConflictLabel.Visible = true;
        }
        else
        {
            _forcedConflictLabel.Visible = false;
        }

        _resetButton.SetEnabled(canEditWeight || canEditStat || canEditForced);
        _resetButton.Modulate = _resetButton.IsEnabled ? Colors.White : new Color(0.55f, 0.55f, 0.58f, 0.72f);
    }

    private void RefreshEncounter(EncounterConfigItem item)
    {
        EncounterModel? encounter = TryResolveEncounter(item.GetEncounter);
        string name = encounter != null
            ? ThingsConfigUiHelpers.SafeGetLocText(encounter.Title, item.Id)
            : item.Id;
        string groupLabel = ThingsConfigUiHelpers.GetGroupOrRoleDisplayName(item.GroupKey);
        string roleLabel = ThingsConfigUiHelpers.GetGroupOrRoleDisplayName(item.RoleKey);
        bool enabled = ThingsModConfig.IsEnabled(item.EnabledKey);
        int weight = Math.Clamp(ThingsModConfig.GetInt(item.WeightKey), WeightMinPercent, WeightMaxPercent);
        int stat = Math.Clamp(ThingsModConfig.GetInt(item.StatKey), StatMinPercent, StatMaxPercent);
        bool canEditWeight = ThingsModConfig.CanEdit(item.WeightKey);
        bool canEditStat = ThingsModConfig.CanEdit(item.StatKey);

        _titleLabel.SetTextAutoSize(name);
        string statusText = enabled
            ? (ThingsConfigUiHelpers.IsChinese() ? "已启用" : "Enabled")
            : ThingsConfigUiHelpers.Loc("THINGS_CFG_STATE_OFF", "已关闭", "OFF");
        _subtitleLabel.SetTextAutoSize($"{groupLabel}  ·  {roleLabel}  ·  {statusText}");

        ApplyReadOnlyBanner(canEditWeight || canEditStat);

        _weightSection.Visible = true;
        SetSliderState(_weightSlider, weight, canEditWeight);
        UpdateWeightValueLabel(weight);

        _eventShareBox.Visible = false;

        _statSection.Visible = true;
        SetSliderState(_statSlider, stat - StatMinPercent, canEditStat);
        UpdateStatValueLabel(stat);

        _forcedSection.Visible = false;

        _resetButton.SetEnabled(canEditWeight || canEditStat);
        _resetButton.Modulate = _resetButton.IsEnabled ? Colors.White : new Color(0.55f, 0.55f, 0.58f, 0.72f);
    }

    private void RefreshEvent(EventConfigItem item)
    {
        EventModel? ev = TryResolveEvent(item.GetEvent);
        string name = ev != null
            ? ThingsConfigUiHelpers.SafeGetLocText(ev.Title, item.Id)
            : item.Id;
        string groupLabel = ThingsConfigUiHelpers.GetGroupOrRoleDisplayName(item.GroupKey);
        bool enabled = ThingsModConfig.IsEnabled(item.EnabledKey);
        int weight = Math.Clamp(ThingsModConfig.GetInt(item.WeightKey), WeightMinPercent, WeightMaxPercent);
        bool canEditWeight = ThingsModConfig.CanEdit(item.WeightKey);

        _titleLabel.SetTextAutoSize(name);
        string statusText = enabled
            ? (ThingsConfigUiHelpers.IsChinese() ? "已启用" : "Enabled")
            : ThingsConfigUiHelpers.Loc("THINGS_CFG_STATE_OFF", "已关闭", "OFF");
        _subtitleLabel.SetTextAutoSize($"{groupLabel}  ·  {statusText}");

        ApplyReadOnlyBanner(canEditWeight);

        _weightSection.Visible = true;
        SetSliderState(_weightSlider, weight, canEditWeight);
        UpdateWeightValueLabel(weight);

        _eventShareBox.Visible = true;
        UpdateEventShareReadout(item);

        _statSection.Visible = false;
        _forcedSection.Visible = false;

        _resetButton.SetEnabled(canEditWeight);
        _resetButton.Modulate = _resetButton.IsEnabled ? Colors.White : new Color(0.55f, 0.55f, 0.58f, 0.72f);
    }

    private void UpdateEventShareReadout(EventConfigItem item)
    {
        bool enabled = ThingsModConfig.IsEnabled(item.EnabledKey);
        int weight = ThingsModConfig.GetInt(item.WeightKey);
        if (!enabled || weight <= 0)
        {
            string offText = ThingsConfigUiHelpers.Loc("THINGS_CFG_STATE_OFF", "已关闭", "OFF");
            string summary = ThingsConfigUiHelpers.LocFormatted(
                "THINGS_CFG_POPUP_EVENT_SHARE",
                "本幕预估概率：{0}",
                "Estimated Act Share: {0}",
                $"0.0% ({offText})");
            _eventShareLabel.Text = summary;
            return;
        }

        IReadOnlyList<(string ActScopeKey, double SharePercent)> shares = ThingsSettingsCatalog.EstimateEventSharesByAct(item);
        if (shares.Count <= 1)
        {
            double pct = shares.Count == 1 ? shares[0].SharePercent : ThingsSettingsCatalog.EstimateEventSharePercent(item);
            string pctText = pct.ToString("0.0", CultureInfo.InvariantCulture) + "%";
            _eventShareLabel.Text = ThingsConfigUiHelpers.LocFormatted(
                "THINGS_CFG_POPUP_EVENT_SHARE",
                "本幕预估概率：约 {0}",
                "Estimated Act Share: ~{0}",
                pctText);
            return;
        }

        string breakdown = string.Join(
            "  ·  ",
            shares.Select(s =>
                $"{ThingsConfigUiHelpers.GetActScopeDisplayName(s.ActScopeKey)} {s.SharePercent.ToString("0.0", CultureInfo.InvariantCulture)}%"));
        _eventShareLabel.Text = ThingsConfigUiHelpers.LocFormatted(
            "THINGS_CFG_POPUP_EVENT_SHARE",
            "各幕预估概率：{0}",
            "Estimated Act Share: {0}",
            breakdown);
    }

    private void ApplyReadOnlyBanner(bool canEdit)
    {
        if (canEdit)
        {
            _readOnlyBanner.Visible = false;
            return;
        }

        _readOnlyBanner.Visible = true;
        if (MultiplayerConfig.IsActive && !MultiplayerConfig.IsHost)
        {
            _readOnlyLabel.SetTextAutoSize(ThingsConfigUiHelpers.Loc(
                "THINGS_CFG_MP_CLIENT_READONLY",
                "多人联机中：当前由房主同步配置（仅可查看）",
                "Multiplayer: synced from host (read-only)"));
        }
        else
        {
            _readOnlyLabel.SetTextAutoSize(ThingsConfigUiHelpers.Loc(
                "THINGS_CFG_MP_HOST_LOCKED",
                "多人对局已开始：玩法配置已锁定（仅可查看）",
                "Multiplayer run locked (read-only)"));
        }
    }

    private void UpdateWeightValueLabel(int weightPercent)
    {
        _weightValueLabel.SetTextAutoSize($"{weightPercent}%");
        Color color = weightPercent == 0
            ? ThingsConfigUiHelpers.OffPillText
            : (weightPercent == 100 ? StsColors.cream : StsColors.aqua);
        _weightValueLabel.AddThemeColorOverride(ThemeConstants.Label.FontColor, color);
    }

    private void UpdateStatValueLabel(int statPercent)
    {
        _statValueLabel.SetTextAutoSize($"{statPercent}%");
        Color color = statPercent == 100
            ? StsColors.cream
            : (statPercent > 100 ? new Color(1.0f, 0.56f, 0.44f, 1.0f) : StsColors.aqua);
        _statValueLabel.AddThemeColorOverride(ThemeConstants.Label.FontColor, color);
    }

    private static void SetSliderState(NSlider slider, double value, bool editable)
    {
        if (slider.IsNodeReady())
            slider.SetValueWithoutAnimation(value);
        else
            slider.Value = value;

        slider.MouseFilter = editable ? MouseFilterEnum.Stop : MouseFilterEnum.Ignore;
        slider.FocusMode = editable ? FocusModeEnum.All : FocusModeEnum.None;
        slider.Modulate = editable ? Colors.White : new Color(0.50f, 0.52f, 0.56f, 0.68f);
        if (!editable)
            slider.GetNodeOrNull<NSelectionReticle>("SelectionReticle")?.OnDeselect();
    }

    private void OnWeightSliderChanged(double rawValue)
    {
        if (_suppressCallbacks)
            return;

        int weight = Math.Clamp((int)Math.Round(rawValue), WeightMinPercent, WeightMaxPercent);
        string? weightKey = _bossItem?.WeightKey ?? _encounterItem?.WeightKey ?? _eventItem?.WeightKey;
        if (weightKey == null || !ThingsModConfig.CanEdit(weightKey))
            return;

        UpdateWeightValueLabel(weight);
        if (ThingsModConfig.GetInt(weightKey) != weight)
        {
            ThingsModConfig.SetValue(weightKey, weight);
            _dirtyPendingSave = true;
        }

        if (_eventItem != null)
            UpdateEventShareReadout(_eventItem);
    }

    private void OnStatSliderChanged(double rawOffsetValue)
    {
        if (_suppressCallbacks)
            return;

        int stat = Math.Clamp(StatMinPercent + (int)Math.Round(rawOffsetValue), StatMinPercent, StatMaxPercent);
        string? statKey = _bossItem?.StatKey ?? _encounterItem?.StatKey;
        if (statKey == null || !ThingsModConfig.CanEdit(statKey))
            return;

        UpdateStatValueLabel(stat);
        if (ThingsModConfig.GetInt(statKey) != stat)
        {
            ThingsModConfig.SetValue(statKey, stat);
            _dirtyPendingSave = true;
        }
    }

    private void OnSliderMouseReleased(InputEvent _)
    {
        if (_dirtyPendingSave)
        {
            _dirtyPendingSave = false;
            ThingsModConfig.Save();
        }
    }

    private void OnForcedToggled(bool ticked)
    {
        if (_suppressCallbacks || _bossItem == null)
            return;

        if (!ThingsModConfig.CanEdit(_bossItem.ForcedKey))
            return;

        if (ticked && !ThingsModConfig.CanForce(_bossItem.ForcedKey))
        {
            RefreshFromConfig();
            return;
        }

        if (ticked)
        {
            ThingsModConfig.SetValues(new Dictionary<string, object?>
            {
                [_bossItem.EnabledKey] = true,
                [_bossItem.ForcedKey] = true,
            });
        }
        else
        {
            ThingsModConfig.SetValue(_bossItem.ForcedKey, false);
        }

        _dirtyPendingSave = false;
        ThingsModConfig.Save();
        RefreshFromConfig();
    }

    private void OnResetItemPressed()
    {
        if (_bossItem != null)
        {
            ThingsModConfig.ResetKeysToDefaults(
                _bossItem.EnabledKey,
                _bossItem.ForcedKey,
                _bossItem.WeightKey,
                _bossItem.StatKey);
        }
        else if (_encounterItem != null)
        {
            ThingsModConfig.ResetKeysToDefaults(
                _encounterItem.EnabledKey,
                _encounterItem.WeightKey,
                _encounterItem.StatKey);
        }
        else if (_eventItem != null)
        {
            ThingsModConfig.ResetKeysToDefaults(
                _eventItem.EnabledKey,
                _eventItem.WeightKey);
        }

        _dirtyPendingSave = false;
        RefreshFromConfig();
    }

    private void ShowAnimated()
    {
        if (!Visible)
        {
            Control? currentFocus = GetViewport()?.GuiGetFocusOwner();
            _previousFocusOwner = currentFocus != null &&
                GodotObject.IsInstanceValid(currentFocus) &&
                !IsAncestorOf(currentFocus) &&
                !ReferenceEquals(currentFocus, this)
                    ? currentFocus
                    : null;
        }

        if (GetParent() is { } parent && GodotObject.IsInstanceValid(parent))
        {
            int lastIndex = parent.GetChildCount() - 1;
            if (lastIndex >= 0 && GetIndex() != lastIndex)
                parent.MoveChild(this, lastIndex);
        }

        Visible = true;
        if (!_isBlockingHotkeys)
        {
            NHotkeyManager.Instance?.AddBlockingScreen(this);
            _isBlockingHotkeys = true;
        }

        Control focusTarget = _weightSection.Visible && _weightSlider.FocusMode != FocusModeEnum.None
            ? _weightSlider
            : _closeButton;
        if (GodotObject.IsInstanceValid(focusTarget) &&
            focusTarget.IsInsideTree() &&
            focusTarget.IsVisibleInTree() &&
            focusTarget.FocusMode != FocusModeEnum.None)
        {
            focusTarget.GrabFocus();
        }

        _animTween?.Kill();
        _card.Modulate = new Color(1f, 1f, 1f, 0f);
        _card.Scale = new Vector2(0.95f, 0.95f);
        Callable.From(() =>
        {
            if (GodotObject.IsInstanceValid(_card))
                _card.PivotOffset = _card.Size * 0.5f;
        }).CallDeferred();

        _animTween = CreateTween().SetParallel();
        _animTween.TweenProperty(_card, "modulate:a", 1f, 0.14)
            .SetEase(Tween.EaseType.Out)
            .SetTrans(Tween.TransitionType.Cubic);
        _animTween.TweenProperty(_card, "scale", Vector2.One, 0.16)
            .SetEase(Tween.EaseType.Out)
            .SetTrans(Tween.TransitionType.Back);
    }

    private void EnsureBuilt()
    {
        if (_built)
            return;
        _built = true;

        SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
        MouseFilter = MouseFilterEnum.Stop;

        // Scrim backdrop — clicking outside the card closes the popup.
        var scrim = new ColorRect
        {
            Name = "Scrim",
            Color = new Color(0.02f, 0.03f, 0.05f, 0.64f),
            MouseFilter = MouseFilterEnum.Stop,
        };
        scrim.SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
        scrim.GuiInput += ev =>
        {
            if (ev is InputEventMouseButton { Pressed: true, ButtonIndex: MouseButton.Left or MouseButton.Right })
            {
                ThingsConfigUiHelpers.PlayUiBack();
                ClosePopup();
                scrim.AcceptEvent();
            }
        };
        AddChild(scrim);

        var center = new CenterContainer
        {
            Name = "Center",
            MouseFilter = MouseFilterEnum.Ignore,
        };
        center.SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
        AddChild(center);

        _card = new PanelContainer
        {
            Name = "Card",
            CustomMinimumSize = new Vector2(580f, 0f),
            MouseFilter = MouseFilterEnum.Stop,
        };
        _card.AddThemeStyleboxOverride(
            "panel",
            ThingsConfigUiHelpers.CreatePanelStyle(
                new Color(0.088f, 0.108f, 0.140f, 0.98f),
                new Color(0.84f, 0.69f, 0.34f, 0.88f),
                borderWidth: 2,
                cornerRadius: 12,
                padH: 28,
                padV: 24,
                shadowSize: 18,
                shadowColor: new Color(0f, 0f, 0f, 0.65f),
                shadowOffset: new Vector2(0f, 8f)));
        center.AddChild(_card);

        var rootVBox = new VBoxContainer
        {
            Name = "Content",
            MouseFilter = MouseFilterEnum.Ignore,
        };
        rootVBox.AddThemeConstantOverride(ThemeConstants.BoxContainer.Separation, 14);
        _card.AddChild(rootVBox);

        // Header
        _titleLabel = ThingsConfigUiHelpers.CreateMegaLabel(
            "",
            30,
            StsColors.gold,
            bold: true,
            minFontSize: 20,
            hAlign: HorizontalAlignment.Left,
            outline: true,
            outlineSize: 5);
        _titleLabel.CustomMinimumSize = new Vector2(520f, 38f);
        rootVBox.AddChild(_titleLabel);

        _subtitleLabel = ThingsConfigUiHelpers.CreateMegaLabel(
            "",
            18,
            ThingsConfigUiHelpers.DimSubText,
            bold: false,
            minFontSize: 13,
            hAlign: HorizontalAlignment.Left,
            outline: true,
            outlineSize: 2);
        _subtitleLabel.CustomMinimumSize = new Vector2(520f, 24f);
        rootVBox.AddChild(_subtitleLabel);

        rootVBox.AddChild(ThingsConfigUiHelpers.CreateFeatheredGoldDivider(4f));

        // MP read-only notice banner
        _readOnlyBanner = new PanelContainer
        {
            Name = "ReadOnlyBanner",
            Visible = false,
            MouseFilter = MouseFilterEnum.Ignore,
        };
        _readOnlyBanner.AddThemeStyleboxOverride(
            "panel",
            ThingsConfigUiHelpers.CreatePanelStyle(
                new Color(0.28f, 0.12f, 0.12f, 0.90f),
                new Color(0.82f, 0.36f, 0.32f, 0.75f),
                borderWidth: 1,
                cornerRadius: 8,
                padH: 14,
                padV: 8));
        _readOnlyLabel = ThingsConfigUiHelpers.CreateMegaLabel(
            "",
            17,
            new Color(1f, 0.80f, 0.72f, 1f),
            bold: false,
            minFontSize: 13,
            hAlign: HorizontalAlignment.Left,
            outline: false);
        _readOnlyLabel.CustomMinimumSize = new Vector2(490f, 24f);
        _readOnlyBanner.AddChild(_readOnlyLabel);
        rootVBox.AddChild(_readOnlyBanner);

        // Weight slider section (0..1000%, step 10)
        _weightSection = new VBoxContainer { Name = "WeightSection", MouseFilter = MouseFilterEnum.Ignore };
        _weightSection.AddThemeConstantOverride(ThemeConstants.BoxContainer.Separation, 10);
        rootVBox.AddChild(_weightSection);

        var weightHeader = new HBoxContainer { MouseFilter = MouseFilterEnum.Ignore };
        MegaLabel weightTitleLabel = ThingsConfigUiHelpers.CreateMegaLabel(
            ThingsConfigUiHelpers.Loc("THINGS_CFG_POPUP_WEIGHT", "出现权重", "Spawn Weight"),
            22,
            StsColors.cream,
            bold: true,
            minFontSize: 16);
        weightTitleLabel.SizeFlagsHorizontal = SizeFlags.ExpandFill;
        weightTitleLabel.CustomMinimumSize = new Vector2(300f, 30f);
        weightHeader.AddChild(weightTitleLabel);

        _weightValueLabel = ThingsConfigUiHelpers.CreateMegaLabel(
            "100%",
            24,
            StsColors.aqua,
            bold: true,
            minFontSize: 18,
            hAlign: HorizontalAlignment.Right);
        _weightValueLabel.CustomMinimumSize = new Vector2(110f, 30f);
        weightHeader.AddChild(_weightValueLabel);
        _weightSection.AddChild(weightHeader);

        _weightSlider = CreateSlider(WeightMinPercent, WeightMaxPercent, 10.0, OnWeightSliderChanged, out _weightSliderReticle);
        _weightSection.AddChild(_weightSlider);

        MegaRichTextLabel weightDescLabel = ThingsConfigUiHelpers.CreateMegaRichText(
            ThingsConfigUiHelpers.Loc(
                "THINGS_CFG_POPUP_WEIGHT_DESC",
                "0% 不出现，100% 为默认权重，200% 为两倍权重；可调范围 0% – 1000%。",
                "0% disables spawning, 100% is default, 200% is double weight (range 0% – 1000%)."),
            16,
            ThingsConfigUiHelpers.DimSubText);
        weightDescLabel.CustomMinimumSize = new Vector2(520f, 0f);
        _weightSection.AddChild(weightDescLabel);

        // Event share live readout box
        _eventShareBox = new PanelContainer
        {
            Name = "EventShareBox",
            Visible = false,
            MouseFilter = MouseFilterEnum.Ignore,
        };
        _eventShareBox.AddThemeStyleboxOverride(
            "panel",
            ThingsConfigUiHelpers.CreatePanelStyle(
                new Color(0.08f, 0.18f, 0.22f, 0.88f),
                new Color(0.32f, 0.72f, 0.78f, 0.55f),
                borderWidth: 1,
                cornerRadius: 8,
                padH: 14,
                padV: 10));
        _eventShareLabel = ThingsConfigUiHelpers.CreateMegaRichText(
            "",
            19,
            StsColors.aqua);
        _eventShareLabel.CustomMinimumSize = new Vector2(490f, 0f);
        _eventShareBox.AddChild(_eventShareLabel);
        rootVBox.AddChild(_eventShareBox);

        // Overall stat multiplier slider section (50..300%, mapped to 0..250 step 5 on NSlider)
        _statSection = new VBoxContainer { Name = "StatSection", MouseFilter = MouseFilterEnum.Ignore };
        _statSection.AddThemeConstantOverride(ThemeConstants.BoxContainer.Separation, 10);
        rootVBox.AddChild(_statSection);

        var statHeader = new HBoxContainer { MouseFilter = MouseFilterEnum.Ignore };
        MegaLabel statTitleLabel = ThingsConfigUiHelpers.CreateMegaLabel(
            ThingsConfigUiHelpers.Loc("THINGS_CFG_POPUP_STAT", "综合数值倍率", "Overall Stats"),
            22,
            StsColors.cream,
            bold: true,
            minFontSize: 16);
        statTitleLabel.SizeFlagsHorizontal = SizeFlags.ExpandFill;
        statTitleLabel.CustomMinimumSize = new Vector2(300f, 30f);
        statHeader.AddChild(statTitleLabel);

        _statValueLabel = ThingsConfigUiHelpers.CreateMegaLabel(
            "100%",
            24,
            StsColors.cream,
            bold: true,
            minFontSize: 18,
            hAlign: HorizontalAlignment.Right);
        _statValueLabel.CustomMinimumSize = new Vector2(110f, 30f);
        statHeader.AddChild(_statValueLabel);
        _statSection.AddChild(statHeader);

        _statSlider = CreateSlider(0.0, StatMaxPercent - StatMinPercent, 5.0, OnStatSliderChanged, out _statSliderReticle);
        _statSection.AddChild(_statSlider);

        MegaRichTextLabel statDescLabel = ThingsConfigUiHelpers.CreateMegaRichText(
            ThingsConfigUiHelpers.Loc(
                "THINGS_CFG_POPUP_STAT_DESC",
                "等比缩放该遭遇中怪物的生命、伤害与格挡（50% – 300%，默认 100%）。",
                "Scales monster HP, damage, and block in this encounter (50% – 300%, default 100%)."),
            16,
            ThingsConfigUiHelpers.DimSubText);
        statDescLabel.CustomMinimumSize = new Vector2(520f, 0f);
        _statSection.AddChild(statDescLabel);

        // Boss forced section
        _forcedSection = new VBoxContainer { Name = "ForcedSection", MouseFilter = MouseFilterEnum.Ignore };
        _forcedSection.AddThemeConstantOverride(ThemeConstants.BoxContainer.Separation, 6);
        rootVBox.AddChild(_forcedSection);

        var forcedRow = new HBoxContainer { MouseFilter = MouseFilterEnum.Ignore };
        _forcedTitleLabel = ThingsConfigUiHelpers.CreateMegaLabel(
            ThingsConfigUiHelpers.Loc("THINGS_CFG_POPUP_FORCED", "必定遭遇此 Boss（同幕唯一）", "Force This Boss (One Per Act)"),
            21,
            StsColors.gold,
            bold: true,
            minFontSize: 15);
        _forcedTitleLabel.SizeFlagsHorizontal = SizeFlags.ExpandFill;
        _forcedTitleLabel.CustomMinimumSize = new Vector2(360f, 44f);
        forcedRow.AddChild(_forcedTitleLabel);

        _forcedTickbox = ThingsConfigUiHelpers.CreateVanillaTickbox(
            false,
            OnForcedToggled,
            out _setForcedTickboxSilent);
        forcedRow.AddChild(_forcedTickbox);
        _forcedSection.AddChild(forcedRow);

        _forcedConflictLabel = ThingsConfigUiHelpers.CreateMegaRichText(
            "",
            16,
            new Color(1.0f, 0.72f, 0.56f, 1.0f));
        _forcedConflictLabel.CustomMinimumSize = new Vector2(520f, 0f);
        _forcedConflictLabel.Visible = false;
        _forcedSection.AddChild(_forcedConflictLabel);

        rootVBox.AddChild(ThingsConfigUiHelpers.CreateFeatheredGoldDivider(4f));

        // Footer buttons — symmetric vanilla ribbon buttons (slate-teal Reset, warm gold Close)
        var footer = new HBoxContainer
        {
            Name = "Footer",
            CustomMinimumSize = new Vector2(0f, 64f),
            MouseFilter = MouseFilterEnum.Ignore,
        };
        footer.AddThemeConstantOverride(ThemeConstants.BoxContainer.Separation, 16);
        rootVBox.AddChild(footer);

        _resetButton = ThingsConfigUiHelpers.CreateVanillaRibbonButton(
            ThingsConfigUiHelpers.Loc("THINGS_CFG_POPUP_RESET_ITEM", "恢复默认", "Reset Item"),
            width: 184f,
            height: 52f,
            hue: 1.0f,
            saturation: 0.78f,
            value: 0.90f,
            onPressed: OnResetItemPressed);
        _resetButton.SizeFlagsHorizontal = SizeFlags.ShrinkBegin;
        _resetButton.SizeFlagsVertical = SizeFlags.ShrinkCenter;
        footer.AddChild(_resetButton);

        var spacer = new Control { SizeFlagsHorizontal = SizeFlags.ExpandFill, MouseFilter = MouseFilterEnum.Ignore };
        footer.AddChild(spacer);

        _closeButton = ThingsConfigUiHelpers.CreateVanillaRibbonButton(
            ThingsConfigUiHelpers.Loc("THINGS_CFG_POPUP_CLOSE", "关闭", "Close"),
            width: 184f,
            height: 52f,
            hue: 0.62f,
            saturation: 1.05f,
            value: 1.02f,
            onPressed: ClosePopup);
        _closeButton.SizeFlagsHorizontal = SizeFlags.ShrinkEnd;
        _closeButton.SizeFlagsVertical = SizeFlags.ShrinkCenter;
        footer.AddChild(_closeButton);
    }

    private NSlider CreateSlider(
        double minVal,
        double maxVal,
        double step,
        Action<double> onChanged,
        out NSelectionReticle? reticle)
    {
        NSlider slider;
        PackedScene? sliderScene = ResourceLoader.Exists(ThingsConfigUiHelpers.VolumeSliderScenePath)
            ? ResourceLoader.Load<PackedScene>(ThingsConfigUiHelpers.VolumeSliderScenePath, null, ResourceLoader.CacheMode.Reuse)
            : null;

        if (sliderScene != null)
        {
            slider = sliderScene.Instantiate<NSlider>(PackedScene.GenEditState.Disabled);
        }
        else
        {
            slider = new NSlider();
            var handle = new ColorRect { Name = "Handle", CustomMinimumSize = new Vector2(24f, 24f), Color = StsColors.gold };
            slider.AddChild(handle);
            handle.Owner = slider;
            handle.UniqueNameInOwner = true;
        }

        slider.CustomMinimumSize = new Vector2(520f, 52f);
        slider.SizeFlagsHorizontal = SizeFlags.ExpandFill;
        slider.MinValue = minVal;
        slider.MaxValue = maxVal;
        slider.Step = step;
        slider.Rounded = true;
        slider.FocusMode = FocusModeEnum.All;
        slider.MouseFilter = MouseFilterEnum.Stop;

        reticle = ThingsConfigUiHelpers.AttachSelectionReticle(slider, 2f);
        NSelectionReticle? capturedReticle = reticle;
        slider.MouseEntered += () =>
        {
            if (slider.FocusMode != FocusModeEnum.None)
                capturedReticle?.OnSelect();
        };
        slider.MouseExited += () =>
        {
            if (!slider.HasFocus())
                capturedReticle?.OnDeselect();
        };
        slider.FocusEntered += () =>
        {
            if (slider.FocusMode != FocusModeEnum.None)
                capturedReticle?.OnSelect();
        };
        slider.FocusExited += () => capturedReticle?.OnDeselect();
        slider.TreeExiting += () => capturedReticle?.OnDeselect();

        slider.Connect(Godot.Range.SignalName.ValueChanged, Callable.From<double>(onChanged));
        slider.Connect(NSlider.SignalName.MouseReleased, Callable.From<InputEvent>(OnSliderMouseReleased));
        return slider;
    }

    private static string ResolveConflictingBossName(BossConfigItem item)
    {
        ThingsModConfig.Entry? entry = ThingsModConfig.GetEntry(item.ForcedKey);
        if (entry?.Slot is not { } slot)
            return "";

        string? forcedKey = ThingsModConfig.GetForcedBossKeyForSlot(slot);
        if (forcedKey == null)
            return "";

        BossConfigItem? other = ThingsSettingsCatalog.Bosses.FirstOrDefault(b => b.ForcedKey == forcedKey);
        if (other == null)
            return forcedKey;

        EncounterModel? encounter = TryResolveEncounter(other.GetEncounter);
        return encounter != null
            ? ThingsConfigUiHelpers.SafeGetLocText(encounter.Title, other.Id)
            : other.Id;
    }

    private static EncounterModel? TryResolveEncounter(Func<EncounterModel> getter)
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

    private static EventModel? TryResolveEvent(Func<EventModel> getter)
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
}
