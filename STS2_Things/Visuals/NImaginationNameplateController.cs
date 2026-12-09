using System;
using Godot;
using MegaCrit.Sts2.addons.mega_text;
using MegaCrit.Sts2.Core.Entities.Creatures;
using MegaCrit.Sts2.Core.Localization;
using MegaCrit.Sts2.Core.Nodes.Combat;
using STS2_Things.Monsters;
using STS2_Things.Monsters.ImaginationForms;
using STS2_Things.Platform;

namespace STS2_Things.Visuals;

/// <summary>
/// Five-phase glitch-typewriter transition state for <see cref="NImaginationNameplateController"/>.
/// </summary>
public enum NameplateMorphPhase
{
    Hold = 0,
    ScrambleOld = 1,
    BackspaceDelete = 2,
    TypeNewGlitch = 3,
    ResolveNewName = 4,
}

/// <summary>
/// Always-visible nameplate controller mounted on <see cref="NCreatureStateDisplay"/> strictly for
/// <see cref="ThingsImaginationBeast"/> (想象之兽).
///
/// Behavior:
/// - Keeps <c>%NameplateContainer</c> permanently visible cleanly ABOVE <c>%HealthBar</c> (so it
///   never covers <c>%PowerContainer</c> icons or the HP bar text).
/// - On every form switch (and periodically cycling between the base title <c>想象之兽</c> and the
///   active style name <c>星夜之兽 / 拼贴之兽 / 立体之兽 / 水墨之兽 / 千禧之兽 / 极繁之兽 / 字符之兽 / 现实之兽</c>),
///   plays the exact 4-beat glitch-typewriter loop:
///     1. <see cref="NameplateMorphPhase.ScrambleOld"/>     — current name mutates into rapid flickering gibberish
///     2. <see cref="NameplateMorphPhase.BackspaceDelete"/> — deletes gibberish right-to-left like Backspace with cursor <c>_</c>
///     3. <see cref="NameplateMorphPhase.TypeNewGlitch"/>   — types new flickering gibberish left-to-right with cursor <c>_</c>
///     4. <see cref="NameplateMorphPhase.ResolveNewName"/>  — decodes left-to-right into the target style name, then holds &amp; loops!
/// </summary>
[GlobalClass]
public partial class NImaginationNameplateController : Node
{
    public const string NodeName = "ThingsImaginationNameplateController";

    // Guaranteed universal glyph pool present in both Kreon (eng) and ZHS/CJK fonts (zero tofu boxes!).
    private const string GlitchGlyphPool = "!@#%&*?$+=<>~^0123456789/\\:;[]{}";

    public const float ScrambleOldDuration = 0.44f;
    public const float BackspaceDeleteDuration = 0.38f;
    public const float TypeNewGlitchDuration = 0.40f;
    public const float ResolveNewNameDuration = 0.50f;
    public const float TotalMorphDuration =
        ScrambleOldDuration + BackspaceDeleteDuration + TypeNewGlitchDuration + ResolveNewNameDuration;

    public const float HoldStyleDuration = 3.20f;
    public const float HoldBaseDuration = 2.40f;

    // Position nameplate cleanly ABOVE %HealthBar (default vanilla offset_top = 24 covered %PowerContainer!).
    private const float AboveHpOffsetTop = -40f;
    private const float AboveHpOffsetBottom = -12f;

    private static readonly StringName ThemeFontColor = "font_color";
    private static readonly StringName ThemeFontOutlineColor = "font_outline_color";
    private static readonly StringName ThemeOutlineSize = "outline_size";
    private static readonly StringName ThemeShadowOffsetX = "shadow_offset_x";
    private static readonly StringName ThemeShadowOffsetY = "shadow_offset_y";
    private static readonly StringName ThemeFont = "font";
    private static readonly StringName ThemeFontSize = "font_size";

    private static readonly Color BaseNameColor = new(1.00f, 0.965f, 0.886f, 1.0f);
    private static readonly Color BaseDeathTitleColor = new(0.98f, 0.96f, 0.90f, 1.0f);
    private static readonly Color BaseDeathTitleOutlineColor = new(0.08f, 0.06f, 0.03f, 0.95f);
    private static readonly Color GlitchTintA = new(0.16f, 0.94f, 1.00f, 1.0f);
    private static readonly Color GlitchTintB = new(1.00f, 0.38f, 0.84f, 1.0f);
    private static readonly Color DefaultOutlineColor = new(0.03f, 0.04f, 0.09f, 0.94f);
    private static readonly Color HiddenModulate = new(1f, 1f, 1f, 0f);
    private static readonly Color NameplateBgModulate = new(0.02f, 0.03f, 0.07f, 0.76f);

    private NCreatureStateDisplay? _stateDisplay;
    private Control? _nameplateContainer;
    private TextureRect? _nameplateBg;
    private MegaLabel? _nameplateLabel;
    private Control? _powerContainer;
    private Creature? _creature;

    private string _baseName = "想象之兽";
    private string _activeFormId = StarryNightImaginationForm.StarryNightFormId;
    private string _activeStyleName = "想象之兽";
    private bool _hasEnteredStyledForm;

    private string _fromName = "想象之兽";
    private string _toName = "想象之兽";
    private bool _targetIsStyleName;
    private NameplateMorphPhase _phase = NameplateMorphPhase.Hold;
    private float _phaseTimer;
    private float _elapsed;
    private bool _deterministicMode;
    private bool _suppressedForDeathFlashback;

    private string _lastRenderedText = string.Empty;
    private bool _hasTextCache;
    private NameplateMorphPhase _lastTextPhase;
    private int _lastTextTick20;
    private int _lastTextProgressBucket;
    private string _lastTextFromName = string.Empty;
    private string _lastTextToName = string.Empty;

    private bool _appliedStaticThemeOverrides;
    private bool _hasAppliedTextColor;
    private Color _lastTextColor;
    private bool _hasAppliedOutlineColor;
    private Color _lastOutlineColor;
    private float _lastJitterX = float.NaN;

    private float _baseLabelOffsetLeft = -5f;
    private float _baseLabelOffsetRight = 5f;
    private bool _capturedLabelOffsets;
    private bool _capturedLabelAutoSize;
    private bool _baseLabelAutoSizeEnabled = true;

    private bool _fontSizeCacheValid;
    private string _fontSizedFromName = string.Empty;
    private string _fontSizedToName = string.Empty;
    private float _fontSizedLabelWidth = -1f;
    private float _fontSizedLabelHeight = -1f;
    private Font? _fontSizedFont;
    private int _cachedFontSize;
    private int _appliedCachedFontSize = -1;

    private Godot.Timer? _holdWakeTimer;
    private float _holdWakeWaitSec;

    public NameplateMorphPhase CurrentPhase => _phase;
    public string CurrentRenderedText => _lastRenderedText;
    public string ActiveFormId => _activeFormId;
    public string TargetName => _toName;
    public bool TargetIsStyleName => _targetIsStyleName;

    public static NImaginationNameplateController? Find(NCreatureStateDisplay? stateDisplay)
    {
        if (stateDisplay == null || !GodotObject.IsInstanceValid(stateDisplay))
            return null;

        return stateDisplay.GetNodeOrNull<NImaginationNameplateController>(NodeName);
    }

    public static NImaginationNameplateController? FindOnCreature(Creature? creature)
    {
        if (creature == null)
            return null;

        NCreature? node = Sts2VersionSeam.GetCreatureNode(creature) ?? creature.GetCreatureNode();
        if (node == null || !GodotObject.IsInstanceValid(node))
            return null;

        NCreatureStateDisplay? display = node.GetNodeOrNull<NCreatureStateDisplay>("%HealthBar");
        return Find(display);
    }

    public static NImaginationNameplateController? EnsureAttached(
        NCreatureStateDisplay stateDisplay,
        Creature creature)
    {
        if (creature.Monster is not ThingsImaginationBeast boss)
            return null;

        NImaginationNameplateController? existing = Find(stateDisplay);
        if (existing != null && GodotObject.IsInstanceValid(existing))
        {
            existing.Bind(stateDisplay, creature, boss);
            return existing;
        }

        var controller = new NImaginationNameplateController
        {
            Name = NodeName,
        };
        stateDisplay.AddChild(controller);
        controller.Bind(stateDisplay, creature, boss);
        return controller;
    }

    public static void NotifyBossFormChanged(Creature? creature, string formId, bool forceStyled = true)
    {
        if (creature?.Monster is not ThingsImaginationBeast boss)
            return;

        NImaginationNameplateController? ctrl = FindOnCreature(creature);
        if (ctrl != null && GodotObject.IsInstanceValid(ctrl))
        {
            ctrl.TriggerFormSwitch(formId, boss.GetFormDisplayName(formId), forceStyled);
        }
    }

    public override void _EnterTree()
    {
        base._EnterTree();
        SyncProcessState();
    }

    public override void _ExitTree()
    {
        StopHoldWakeTimer();
        if (_nameplateLabel != null && GodotObject.IsInstanceValid(_nameplateLabel))
        {
            if (_capturedLabelAutoSize)
                _nameplateLabel.AutoSizeEnabled = _baseLabelAutoSizeEnabled;
            if (_capturedLabelOffsets)
            {
                _nameplateLabel.OffsetLeft = _baseLabelOffsetLeft;
                _nameplateLabel.OffsetRight = _baseLabelOffsetRight;
            }
        }
    }

    internal void Bind(NCreatureStateDisplay stateDisplay, Creature creature, ThingsImaginationBeast boss)
    {
        StopHoldWakeTimer();
        _stateDisplay = stateDisplay;
        _creature = creature;
        _nameplateContainer = stateDisplay.GetNodeOrNull<Control>("%NameplateContainer");
        MegaLabel? nextLabel = stateDisplay.GetNodeOrNull<MegaLabel>("%NameplateLabel");
        if (!ReferenceEquals(nextLabel, _nameplateLabel))
        {
            if (_nameplateLabel != null && GodotObject.IsInstanceValid(_nameplateLabel) && _capturedLabelAutoSize)
                _nameplateLabel.AutoSizeEnabled = _baseLabelAutoSizeEnabled;
            _capturedLabelOffsets = false;
            _capturedLabelAutoSize = false;
            _fontSizeCacheValid = false;
            _appliedCachedFontSize = -1;
        }
        _nameplateLabel = nextLabel;
        _powerContainer = stateDisplay.GetNodeOrNull<Control>("%PowerContainer");
        _nameplateBg = _nameplateContainer?.GetNodeOrNull<TextureRect>("Background");

        _appliedStaticThemeOverrides = false;
        _hasAppliedTextColor = false;
        _hasAppliedOutlineColor = false;
        _lastJitterX = float.NaN;
        _hasTextCache = false;

        if (_nameplateLabel != null && GodotObject.IsInstanceValid(_nameplateLabel))
        {
            if (!_capturedLabelOffsets)
            {
                _baseLabelOffsetLeft = _nameplateLabel.OffsetLeft;
                _baseLabelOffsetRight = _nameplateLabel.OffsetRight;
                _capturedLabelOffsets = true;
            }

            if (!_capturedLabelAutoSize)
            {
                _baseLabelAutoSizeEnabled = _nameplateLabel.AutoSizeEnabled;
                _capturedLabelAutoSize = true;
            }
        }

        _baseName = boss.GetBaseDisplayName();
        _activeFormId = boss.ActiveFormId;
        bool alreadyStyled = boss.IsStyleNameActive;
        _hasEnteredStyledForm = alreadyStyled;
        _activeStyleName = alreadyStyled
            ? boss.GetFormDisplayName(_activeFormId)
            : _baseName;

        _fromName = _baseName;
        _toName = _activeStyleName;
        _targetIsStyleName = alreadyStyled && !string.Equals(_activeStyleName, _baseName, StringComparison.Ordinal);
        _phase = NameplateMorphPhase.Hold;
        _phaseTimer = 0f;

        ApplyPersistentLayout();
        RenderCurrentFrame(forceUpdate: true);
        SyncProcessState();
    }

    public void SetSuppressedForDeathFlashback(bool suppressed)
    {
        _suppressedForDeathFlashback = suppressed;
        if (suppressed)
        {
            StopHoldWakeTimer();
            HideNameplateContainer();
            SetProcess(false);
        }
        else
        {
            ApplyPersistentLayout();
            RenderCurrentFrame(forceUpdate: true);
            SyncProcessState();
        }
    }

    public (Vector2 CenterGlobal, Font? Font, int FontSize) CaptureDeathBannerAnchor()
    {
        Font? font = null;
        int fontSize = 22;
        if (_nameplateLabel != null && GodotObject.IsInstanceValid(_nameplateLabel))
        {
            font = _nameplateLabel.LabelSettings?.Font ?? _nameplateLabel.GetThemeFont(ThemeFont);
            int resolvedSize = _nameplateLabel.LabelSettings?.FontSize ?? _nameplateLabel.GetThemeFontSize(ThemeFontSize);
            if (resolvedSize > 0)
            {
                fontSize = resolvedSize;
            }
        }

        if (_nameplateContainer != null &&
            GodotObject.IsInstanceValid(_nameplateContainer) &&
            _nameplateContainer.IsInsideTree())
        {
            Rect2 rect = _nameplateContainer.GetGlobalRect();
            if (rect.Size.X > 1f && rect.Size.Y > 1f)
            {
                return (rect.Position + rect.Size * 0.5f, font, fontSize);
            }
        }

        if (_stateDisplay != null &&
            GodotObject.IsInstanceValid(_stateDisplay) &&
            _stateDisplay.IsInsideTree())
        {
            Rect2 sdRect = _stateDisplay.GetGlobalRect();
            float centerX = sdRect.Position.X + sdRect.Size.X * 0.5f;
            float centerY = sdRect.Position.Y + (AboveHpOffsetTop + AboveHpOffsetBottom) * 0.5f;
            return (new Vector2(centerX, centerY), font, fontSize);
        }

        return (Vector2.Zero, font, fontSize);
    }

    private void HideNameplateContainer()
    {
        if (_nameplateContainer != null && GodotObject.IsInstanceValid(_nameplateContainer))
        {
            if (_nameplateContainer.Visible)
                _nameplateContainer.Visible = false;
            if (!ColorsClose(_nameplateContainer.Modulate, HiddenModulate))
                _nameplateContainer.Modulate = HiddenModulate;
        }
    }

    internal void ApplyPersistentLayout()
    {
        if (_suppressedForDeathFlashback)
        {
            StopHoldWakeTimer();
            HideNameplateContainer();
            SetProcess(false);
            return;
        }

        if (_nameplateContainer != null && GodotObject.IsInstanceValid(_nameplateContainer))
        {
            if (!_nameplateContainer.Visible)
                _nameplateContainer.Visible = true;
            if (!ColorsClose(_nameplateContainer.Modulate, Colors.White))
                _nameplateContainer.Modulate = Colors.White;
            if (MathF.Abs(_nameplateContainer.OffsetTop - AboveHpOffsetTop) > 0.01f)
                _nameplateContainer.OffsetTop = AboveHpOffsetTop;
            if (MathF.Abs(_nameplateContainer.OffsetBottom - AboveHpOffsetBottom) > 0.01f)
                _nameplateContainer.OffsetBottom = AboveHpOffsetBottom;
            if (_nameplateContainer.MouseFilter != Control.MouseFilterEnum.Ignore)
                _nameplateContainer.MouseFilter = Control.MouseFilterEnum.Ignore;
        }

        if (_nameplateBg != null && GodotObject.IsInstanceValid(_nameplateBg))
        {
            if (!ColorsClose(_nameplateBg.Modulate, NameplateBgModulate))
                _nameplateBg.Modulate = NameplateBgModulate;
        }

        if (_powerContainer != null && GodotObject.IsInstanceValid(_powerContainer))
        {
            Color pm = _powerContainer.Modulate;
            if (pm.A < 0.99f)
            {
                _powerContainer.Modulate = new Color(pm.R, pm.G, pm.B, 1.0f);
            }
        }

        if (_nameplateLabel != null && GodotObject.IsInstanceValid(_nameplateLabel))
        {
            if (!_appliedStaticThemeOverrides)
            {
                _nameplateLabel.AddThemeConstantOverride(ThemeOutlineSize, 4);
                _nameplateLabel.AddThemeConstantOverride(ThemeShadowOffsetX, 2);
                _nameplateLabel.AddThemeConstantOverride(ThemeShadowOffsetY, 2);
                _appliedStaticThemeOverrides = true;
            }

            Color outlineCol = _targetIsStyleName ? GetStyleOutlineColor(_activeFormId) : DefaultOutlineColor;
            if (!_hasAppliedOutlineColor || !ColorsClose(_lastOutlineColor, outlineCol))
            {
                _nameplateLabel.AddThemeColorOverride(ThemeFontOutlineColor, outlineCol);
                _lastOutlineColor = outlineCol;
                _hasAppliedOutlineColor = true;
            }

            EnsureTransitionFontSize();
        }

        SyncProcessState();
    }

    public void TriggerFormSwitch(string formId, string styleDisplayName, bool forceStyled = true)
    {
        _activeFormId = string.IsNullOrWhiteSpace(formId)
            ? StarryNightImaginationForm.StarryNightFormId
            : formId;
        _activeStyleName = string.IsNullOrWhiteSpace(styleDisplayName)
            ? _baseName
            : styleDisplayName;
        _hasEnteredStyledForm = forceStyled || !string.Equals(_activeStyleName, _baseName, StringComparison.Ordinal);

        string currentVisible = _phase == NameplateMorphPhase.Hold
            ? _toName
            : (!string.IsNullOrWhiteSpace(_fromName) ? _fromName : _baseName);
        StartMorph(currentVisible, _activeStyleName, targetIsStyleName: _hasEnteredStyledForm);
    }

    public void StartMorph(string fromName, string toName, bool targetIsStyleName)
    {
        StopHoldWakeTimer();
        _fromName = string.IsNullOrWhiteSpace(fromName) ? _baseName : fromName;
        _toName = string.IsNullOrWhiteSpace(toName) ? _baseName : toName;
        _targetIsStyleName = targetIsStyleName;
        _phase = NameplateMorphPhase.ScrambleOld;
        _phaseTimer = 0f;
        _hasTextCache = false;
        ApplyPersistentLayout();
        RenderCurrentFrame(forceUpdate: true);
        SyncProcessState();
    }

    /// <summary>
    /// Deterministic evaluation helper for headless showcase renders &amp; automated regression tests.
    /// Evaluates the exact 4-phase morph (<c>progress01 in [0, 1]</c>) from <paramref name="fromName"/>
    /// to <paramref name="toName"/> cleanly without relying on wall-clock delta ticks.
    /// </summary>
    public void SetDeterministicMorphProgress(
        string formId,
        string fromName,
        string toName,
        float elapsedInMorphSeconds,
        bool targetIsStyleName = true)
    {
        StopHoldWakeTimer();
        _deterministicMode = true;
        _activeFormId = formId;
        _fromName = fromName;
        _toName = toName;
        _activeStyleName = targetIsStyleName ? toName : _activeStyleName;
        _hasEnteredStyledForm = true;
        _targetIsStyleName = targetIsStyleName;

        float t = MathF.Max(0f, elapsedInMorphSeconds);
        _elapsed = t;

        if (t < ScrambleOldDuration)
        {
            _phase = NameplateMorphPhase.ScrambleOld;
            _phaseTimer = t;
        }
        else if (t < ScrambleOldDuration + BackspaceDeleteDuration)
        {
            _phase = NameplateMorphPhase.BackspaceDelete;
            _phaseTimer = t - ScrambleOldDuration;
        }
        else if (t < ScrambleOldDuration + BackspaceDeleteDuration + TypeNewGlitchDuration)
        {
            _phase = NameplateMorphPhase.TypeNewGlitch;
            _phaseTimer = t - ScrambleOldDuration - BackspaceDeleteDuration;
        }
        else if (t < TotalMorphDuration)
        {
            _phase = NameplateMorphPhase.ResolveNewName;
            _phaseTimer = t - ScrambleOldDuration - BackspaceDeleteDuration - TypeNewGlitchDuration;
        }
        else
        {
            _phase = NameplateMorphPhase.Hold;
            _phaseTimer = t - TotalMorphDuration;
        }

        _hasTextCache = false;
        ApplyPersistentLayout();
        RenderCurrentFrame(forceUpdate: true);
        SetProcess(false);
    }

    public void ClearDeterministicMode()
    {
        _deterministicMode = false;
        SyncProcessState();
    }

    private bool ShouldProcess()
    {
        if (_suppressedForDeathFlashback || _deterministicMode)
            return false;
        if (_creature is { IsAlive: false })
            return false;
        if (_phase == NameplateMorphPhase.Hold && _phaseTimer >= 0.25f)
            return false;

        return true;
    }

    private void SyncProcessState()
    {
        bool want = ShouldProcess();
        if (IsProcessing() != want)
            SetProcess(want);

        bool shouldArmHoldTimer = !want &&
            !_suppressedForDeathFlashback &&
            !_deterministicMode &&
            _creature is not { IsAlive: false } &&
            _phase == NameplateMorphPhase.Hold &&
            _phaseTimer >= 0.25f &&
            _hasEnteredStyledForm &&
            !string.Equals(_activeStyleName, _baseName, StringComparison.Ordinal) &&
            IsInsideTree();

        if (!shouldArmHoldTimer)
        {
            StopHoldWakeTimer();
            return;
        }

        float holdLimit = _targetIsStyleName ? HoldStyleDuration : HoldBaseDuration;
        float remaining = holdLimit - _phaseTimer;
        if (remaining <= 0f)
        {
            StopHoldWakeTimer();
            bool nextIsStyle = !_targetIsStyleName;
            string nextTarget = nextIsStyle ? _activeStyleName : _baseName;
            StartMorph(_toName, nextTarget, nextIsStyle);
            return;
        }

        if (_holdWakeTimer == null || !GodotObject.IsInstanceValid(_holdWakeTimer))
        {
            _holdWakeTimer = new Godot.Timer
            {
                Name = "HoldWakeTimer",
                OneShot = true,
            };
            _holdWakeTimer.Timeout += OnHoldWakeTimerTimeout;
            AddChild(_holdWakeTimer);
        }

        if (_holdWakeTimer.IsStopped())
        {
            _holdWakeWaitSec = MathF.Max(0.01f, remaining);
            _holdWakeTimer.Start(_holdWakeWaitSec);
        }
    }

    private void StopHoldWakeTimer()
    {
        if (_holdWakeTimer != null && GodotObject.IsInstanceValid(_holdWakeTimer) && !_holdWakeTimer.IsStopped())
            _holdWakeTimer.Stop();
        _holdWakeWaitSec = 0f;
    }

    private void OnHoldWakeTimerTimeout()
    {
        float waited = _holdWakeWaitSec;
        _holdWakeWaitSec = 0f;
        if (!GodotObject.IsInstanceValid(this) ||
            _suppressedForDeathFlashback ||
            _deterministicMode ||
            _creature is { IsAlive: false })
        {
            return;
        }

        if (_phase != NameplateMorphPhase.Hold ||
            !_hasEnteredStyledForm ||
            string.Equals(_activeStyleName, _baseName, StringComparison.Ordinal))
        {
            return;
        }

        _elapsed += waited;
        bool nextIsStyle = !_targetIsStyleName;
        string nextTarget = nextIsStyle ? _activeStyleName : _baseName;
        StartMorph(_toName, nextTarget, nextIsStyle);
    }

    public override void _Process(double delta)
    {
        if (_suppressedForDeathFlashback)
        {
            StopHoldWakeTimer();
            HideNameplateContainer();
            SetProcess(false);
            return;
        }

        if (_deterministicMode || _creature is { IsAlive: false })
        {
            StopHoldWakeTimer();
            SetProcess(false);
            return;
        }

        Advance((float)delta);
        SyncProcessState();
    }

    /// <summary>
    /// Advances the live state machine by <paramref name="dt"/> seconds. Public for deterministic tests.
    /// </summary>
    public void Advance(float dt)
    {
        if (dt <= 0f)
            return;

        _elapsed += dt;
        _phaseTimer += dt;

        switch (_phase)
        {
            case NameplateMorphPhase.Hold:
                if (_hasEnteredStyledForm &&
                    !string.Equals(_activeStyleName, _baseName, StringComparison.Ordinal))
                {
                    float holdLimit = _targetIsStyleName ? HoldStyleDuration : HoldBaseDuration;
                    if (_phaseTimer >= holdLimit)
                    {
                        bool nextIsStyle = !_targetIsStyleName;
                        string nextTarget = nextIsStyle ? _activeStyleName : _baseName;
                        StartMorph(_toName, nextTarget, nextIsStyle);
                        return;
                    }
                }
                break;

            case NameplateMorphPhase.ScrambleOld:
                if (_phaseTimer >= ScrambleOldDuration)
                {
                    _phase = NameplateMorphPhase.BackspaceDelete;
                    _phaseTimer -= ScrambleOldDuration;
                }
                break;

            case NameplateMorphPhase.BackspaceDelete:
                if (_phaseTimer >= BackspaceDeleteDuration)
                {
                    _phase = NameplateMorphPhase.TypeNewGlitch;
                    _phaseTimer -= BackspaceDeleteDuration;
                }
                break;

            case NameplateMorphPhase.TypeNewGlitch:
                if (_phaseTimer >= TypeNewGlitchDuration)
                {
                    _phase = NameplateMorphPhase.ResolveNewName;
                    _phaseTimer -= TypeNewGlitchDuration;
                }
                break;

            case NameplateMorphPhase.ResolveNewName:
                if (_phaseTimer >= ResolveNewNameDuration)
                {
                    _phase = NameplateMorphPhase.Hold;
                    _phaseTimer = 0f;
                }
                break;
        }

        RenderCurrentFrame(forceUpdate: false);
    }

    /// <summary>
    /// Pure text synthesizer for all 5 phases so both Godot runtime and unit tests share identical output.
    /// </summary>
    public static string ComputeMorphText(
        NameplateMorphPhase phase,
        float phaseTimer,
        float elapsed,
        string fromName,
        string toName)
    {
        int tick = (int)MathF.Floor(elapsed * 20.0f);
        int fromLen = fromName.Length;
        int toLen = toName.Length;

        switch (phase)
        {
            case NameplateMorphPhase.Hold:
                return toName;

            case NameplateMorphPhase.ScrambleOld:
            {
                if (fromLen == 0)
                    return string.Empty;
                float u = Mathf.Clamp(phaseTimer / ScrambleOldDuration, 0f, 1f);
                // First 28% progressively corrupts characters of old name; remaining 72% churns full gibberish.
                int corruptedCount = u < 0.28f
                    ? Math.Max(1, (int)MathF.Ceiling((u / 0.28f) * fromLen))
                    : fromLen;
                Span<char> buf = fromLen <= 128 ? stackalloc char[fromLen] : new char[fromLen];
                for (int i = 0; i < fromLen; i++)
                {
                    char ch = fromName[i];
                    if (ch == ' ')
                    {
                        buf[i] = ' ';
                        continue;
                    }

                    bool corrupt = i >= fromLen - corruptedCount || u >= 0.28f;
                    buf[i] = corrupt ? PickGlitchChar(tick, i, 17) : ch;
                }
                return new string(buf);
            }

            case NameplateMorphPhase.BackspaceDelete:
            {
                float u = Mathf.Clamp(phaseTimer / BackspaceDeleteDuration, 0f, 1f);
                int remaining = fromLen == 0
                    ? 0
                    : Math.Max(0, fromLen - (int)MathF.Floor(u * (fromLen + 0.85f)));
                int outLen = remaining + 1;
                Span<char> buf = outLen <= 128 ? stackalloc char[outLen] : new char[outLen];
                for (int i = 0; i < remaining; i++)
                {
                    buf[i] = fromName[i] == ' ' ? ' ' : PickGlitchChar(tick, i, 31);
                }
                buf[remaining] = (tick % 2 == 0) ? '_' : '|';
                return new string(buf);
            }

            case NameplateMorphPhase.TypeNewGlitch:
            {
                float u = Mathf.Clamp(phaseTimer / TypeNewGlitchDuration, 0f, 1f);
                int typed = toLen == 0
                    ? 0
                    : Math.Clamp((int)MathF.Ceiling(u * toLen), 1, toLen);
                int outLen = typed + 1;
                Span<char> buf = outLen <= 128 ? stackalloc char[outLen] : new char[outLen];
                for (int i = 0; i < typed; i++)
                {
                    buf[i] = toName[i] == ' ' ? ' ' : PickGlitchChar(tick, i, 53);
                }
                buf[typed] = (tick % 2 == 0) ? '_' : '|';
                return new string(buf);
            }

            case NameplateMorphPhase.ResolveNewName:
            {
                if (toLen == 0)
                    return string.Empty;
                float u = Mathf.Clamp(phaseTimer / ResolveNewNameDuration, 0f, 1f);
                int resolved = Math.Clamp((int)MathF.Floor(u * (toLen + 0.35f)), 0, toLen);
                Span<char> buf = toLen <= 128 ? stackalloc char[toLen] : new char[toLen];
                for (int i = 0; i < toLen; i++)
                {
                    char ch = toName[i];
                    buf[i] = (i < resolved || ch == ' ')
                        ? ch
                        : PickGlitchChar(tick, i, 79);
                }
                return new string(buf);
            }

            default:
                return toName;
        }
    }

    private static int ComputeMorphProgressBucket(
        NameplateMorphPhase phase,
        float phaseTimer,
        int fromLen,
        int toLen)
    {
        switch (phase)
        {
            case NameplateMorphPhase.ScrambleOld:
            {
                if (fromLen == 0)
                    return 0;
                float u = Mathf.Clamp(phaseTimer / ScrambleOldDuration, 0f, 1f);
                return u < 0.28f
                    ? Math.Max(1, (int)MathF.Ceiling((u / 0.28f) * fromLen))
                    : fromLen;
            }
            case NameplateMorphPhase.BackspaceDelete:
            {
                if (fromLen == 0)
                    return 0;
                float u = Mathf.Clamp(phaseTimer / BackspaceDeleteDuration, 0f, 1f);
                return Math.Max(0, fromLen - (int)MathF.Floor(u * (fromLen + 0.85f)));
            }
            case NameplateMorphPhase.TypeNewGlitch:
            {
                if (toLen == 0)
                    return 0;
                float u = Mathf.Clamp(phaseTimer / TypeNewGlitchDuration, 0f, 1f);
                return Math.Clamp((int)MathF.Ceiling(u * toLen), 1, toLen);
            }
            case NameplateMorphPhase.ResolveNewName:
            {
                if (toLen == 0)
                    return 0;
                float u = Mathf.Clamp(phaseTimer / ResolveNewNameDuration, 0f, 1f);
                return Math.Clamp((int)MathF.Floor(u * (toLen + 0.35f)), 0, toLen);
            }
            default:
                return 0;
        }
    }

    private static bool ColorsClose(in Color a, in Color b) =>
        MathF.Abs(a.R - b.R) <= 0.001f &&
        MathF.Abs(a.G - b.G) <= 0.001f &&
        MathF.Abs(a.B - b.B) <= 0.001f &&
        MathF.Abs(a.A - b.A) <= 0.001f;

    private static char PickGlitchChar(int tick, int slot, int salt)
    {
        unchecked
        {
            uint h = (uint)(tick * 2654435761L ^ (slot + 1) * 2246822519L ^ salt * 3266489917L);
            h ^= h >> 15;
            h *= 2246822519U;
            h ^= h >> 13;
            return GlitchGlyphPool[(int)(h % (uint)GlitchGlyphPool.Length)];
        }
    }

    private void RenderCurrentFrame(bool forceUpdate)
    {
        if (_suppressedForDeathFlashback)
        {
            HideNameplateContainer();
            return;
        }

        string text;
        if (_phase == NameplateMorphPhase.Hold)
        {
            text = _toName;
            _hasTextCache = true;
            _lastTextPhase = NameplateMorphPhase.Hold;
            _lastTextTick20 = 0;
            _lastTextProgressBucket = 0;
            _lastTextFromName = _fromName;
            _lastTextToName = _toName;
        }
        else
        {
            int tick20 = (int)MathF.Floor(_elapsed * 20.0f);
            int bucket = ComputeMorphProgressBucket(_phase, _phaseTimer, _fromName.Length, _toName.Length);
            if (!forceUpdate &&
                _hasTextCache &&
                _lastTextPhase == _phase &&
                _lastTextTick20 == tick20 &&
                _lastTextProgressBucket == bucket &&
                string.Equals(_lastTextFromName, _fromName, StringComparison.Ordinal) &&
                string.Equals(_lastTextToName, _toName, StringComparison.Ordinal))
            {
                text = _lastRenderedText;
            }
            else
            {
                text = ComputeMorphText(_phase, _phaseTimer, _elapsed, _fromName, _toName);
                _hasTextCache = true;
                _lastTextPhase = _phase;
                _lastTextTick20 = tick20;
                _lastTextProgressBucket = bucket;
                _lastTextFromName = _fromName;
                _lastTextToName = _toName;
            }
        }

        if (_nameplateContainer != null && GodotObject.IsInstanceValid(_nameplateContainer))
        {
            if (_nameplateContainer.Modulate.A < 0.99f)
                _nameplateContainer.Modulate = Colors.White;
            if (MathF.Abs(_nameplateContainer.OffsetTop - AboveHpOffsetTop) > 0.5f)
            {
                _nameplateContainer.OffsetTop = AboveHpOffsetTop;
                _nameplateContainer.OffsetBottom = AboveHpOffsetBottom;
            }
        }

        if (_nameplateLabel == null || !GodotObject.IsInstanceValid(_nameplateLabel))
        {
            _lastRenderedText = text;
            return;
        }

        bool hasFixedFontSize = EnsureTransitionFontSize();
        if (forceUpdate || !string.Equals(_lastRenderedText, text, StringComparison.Ordinal))
        {
            _lastRenderedText = text;
            if (hasFixedFontSize)
                _nameplateLabel.Text = text;
            else
                _nameplateLabel.SetTextAutoSize(text);
        }

        Color targetAccent = _targetIsStyleName ? GetStyleAccentColor(_activeFormId) : BaseNameColor;
        Color outlineCol = _targetIsStyleName ? GetStyleOutlineColor(_activeFormId) : DefaultOutlineColor;
        Color textColor;
        float jitterX = 0f;

        if (_phase == NameplateMorphPhase.Hold)
        {
            float settleFlash = _phaseTimer < 0.25f ? (1f - _phaseTimer / 0.25f) : 0f;
            textColor = settleFlash > 0f ? targetAccent.Lerp(Colors.White, settleFlash * 0.65f) : targetAccent;
        }
        else if (_phase == NameplateMorphPhase.ResolveNewName)
        {
            float qTimer = MathF.Floor(_phaseTimer * 24f) / 24f;
            float qElapsed = MathF.Floor(_elapsed * 24f) / 24f;
            float u = Mathf.Clamp(qTimer / ResolveNewNameDuration, 0f, 1f);
            Color glitchCol = ((int)MathF.Floor(qElapsed * 18f) % 2 == 0) ? GlitchTintA : GlitchTintB;
            textColor = glitchCol.Lerp(targetAccent, u);
            jitterX = MathF.Sin(MathF.Floor(_elapsed * 24f) * 13.7f) * (1.8f * (1f - u));
        }
        else
        {
            int step = (int)MathF.Floor(_elapsed * 20f);
            Color glitchCol = (step % 3 == 0)
                ? GlitchTintB
                : (step % 3 == 1 ? GlitchTintA : targetAccent.Lerp(Colors.White, 0.45f));
            textColor = glitchCol;
            jitterX = MathF.Sin(step * 17.31f) * 2.2f;
        }

        if (forceUpdate || !_hasAppliedTextColor || !ColorsClose(_lastTextColor, textColor))
        {
            _nameplateLabel.AddThemeColorOverride(ThemeFontColor, textColor);
            _lastTextColor = textColor;
            _hasAppliedTextColor = true;
        }

        if (forceUpdate || !_hasAppliedOutlineColor || !ColorsClose(_lastOutlineColor, outlineCol))
        {
            _nameplateLabel.AddThemeColorOverride(ThemeFontOutlineColor, outlineCol);
            _lastOutlineColor = outlineCol;
            _hasAppliedOutlineColor = true;
        }

        if (_capturedLabelOffsets &&
            (forceUpdate || float.IsNaN(_lastJitterX) || MathF.Abs(jitterX - _lastJitterX) > 0.001f))
        {
            // Symmetrically shift horizontal offsets so both anchored and full-width stretched
            // %NameplateLabel nodes preserve their exact bounds when %NameplateContainer resizes.
            _nameplateLabel.OffsetLeft = _baseLabelOffsetLeft + jitterX;
            _nameplateLabel.OffsetRight = _baseLabelOffsetRight + jitterX;
            _lastJitterX = jitterX;
        }
    }

    private bool EnsureTransitionFontSize()
    {
        if (_nameplateLabel == null || !GodotObject.IsInstanceValid(_nameplateLabel))
            return false;

        Vector2 rectSize = _nameplateLabel.GetRect().Size;
        if (rectSize.X <= 1f || rectSize.Y <= 1f)
        {
            if (_capturedLabelAutoSize && _nameplateLabel.AutoSizeEnabled != _baseLabelAutoSizeEnabled)
                _nameplateLabel.AutoSizeEnabled = _baseLabelAutoSizeEnabled;
            return false;
        }

        Font? font = _nameplateLabel.GetThemeFont(ThemeFont, "Label");
        if (font == null)
            return false;

        if (!_fontSizeCacheValid ||
            !string.Equals(_fontSizedFromName, _fromName, StringComparison.Ordinal) ||
            !string.Equals(_fontSizedToName, _toName, StringComparison.Ordinal) ||
            MathF.Abs(_fontSizedLabelWidth - rectSize.X) > 0.5f ||
            MathF.Abs(_fontSizedLabelHeight - rectSize.Y) > 0.5f ||
            !ReferenceEquals(_fontSizedFont, font))
        {
            int minSize = Math.Max(1, _nameplateLabel.MinFontSize);
            int maxSize = Math.Max(minSize, _nameplateLabel.MaxFontSize);
            int fitFrom = ComputeFitFontSize(font, _fromName, _nameplateLabel, rectSize, minSize, maxSize);
            int fitTo = ComputeFitFontSize(font, _toName, _nameplateLabel, rectSize, minSize, maxSize);
            _cachedFontSize = Math.Clamp(Math.Min(fitFrom, fitTo), minSize, maxSize);
            _fontSizedFromName = _fromName;
            _fontSizedToName = _toName;
            _fontSizedLabelWidth = rectSize.X;
            _fontSizedLabelHeight = rectSize.Y;
            _fontSizedFont = font;
            _fontSizeCacheValid = true;
        }

        if (_nameplateLabel.AutoSizeEnabled)
            _nameplateLabel.AutoSizeEnabled = false;

        if (_appliedCachedFontSize != _cachedFontSize)
        {
            _nameplateLabel.AddThemeFontSizeOverride(ThemeFontSize, _cachedFontSize);
            _appliedCachedFontSize = _cachedFontSize;
        }

        return true;
    }

    private static int ComputeFitFontSize(
        Font font,
        string text,
        MegaLabel label,
        Vector2 rectSize,
        int minSize,
        int maxSize)
    {
        if (string.IsNullOrEmpty(text))
            return maxSize;

        bool wrap = label.AutowrapMode != TextServer.AutowrapMode.Off;
        HorizontalAlignment align = label.HorizontalAlignment;
        if (!IsMeasuredTextTooBig(font, text, align, wrap, rectSize, maxSize))
            return maxSize;

        int lo = minSize;
        int hi = maxSize - 1;
        int best = minSize;
        while (lo <= hi)
        {
            int mid = lo + ((hi - lo) >> 1);
            if (IsMeasuredTextTooBig(font, text, align, wrap, rectSize, mid))
            {
                hi = mid - 1;
            }
            else
            {
                best = mid;
                lo = mid + 1;
            }
        }

        return best;
    }

    private static bool IsMeasuredTextTooBig(
        Font font,
        string text,
        HorizontalAlignment align,
        bool wrap,
        Vector2 rectSize,
        int fontSize)
    {
        Vector2 measured = wrap
            ? font.GetMultilineStringSize(
                text,
                align,
                rectSize.X,
                fontSize,
                -1,
                TextServer.LineBreakFlag.Mandatory | TextServer.LineBreakFlag.WordBound)
            : font.GetStringSize(text, align, -1f, fontSize);
        return measured.X > rectSize.X || measured.Y > rectSize.Y;
    }

    public static string ResolveTitleForStyle(string? styleId)
    {
        string? trimmed = styleId?.Trim();
        bool isBase = string.IsNullOrEmpty(trimmed) ||
            string.Equals(trimmed, "base", StringComparison.OrdinalIgnoreCase);

        if (isBase)
        {
            try
            {
                if (LocString.Exists("monsters", "THINGS_IMAGINATION_BEAST.name"))
                    return new LocString("monsters", "THINGS_IMAGINATION_BEAST.name").GetFormattedText();
            }
            catch (Exception)
            {
                // Safe fallback when LocManager is not initialized in isolated unit tests.
            }

            return "想象之兽";
        }

        string normalized = trimmed!.ToLowerInvariant();
        try
        {
            string key = $"THINGS_IMAGINATION_BEAST.formName.{normalized}";
            if (LocString.Exists("monsters", key))
                return new LocString("monsters", key).GetFormattedText();
            if (LocString.Exists("monsters", "THINGS_IMAGINATION_BEAST.name"))
                return new LocString("monsters", "THINGS_IMAGINATION_BEAST.name").GetFormattedText();
        }
        catch (Exception)
        {
            // Safe fallback when LocManager is not initialized in isolated unit tests.
        }

        return normalized switch
        {
            StarryNightImaginationForm.StarryNightFormId => "星夜之兽",
            CollageImaginationForm.CollageFormId => "拼贴之兽",
            PicassoImaginationForm.PicassoFormId => "立体之兽",
            InkWashImaginationForm.InkWashFormId => "水墨之兽",
            AeroImaginationForm.AeroFormId => "千禧之兽",
            MaximalistImaginationForm.MaximalistFormId => "极繁之兽",
            AsciiImaginationForm.AsciiFormId => "字符之兽",
            RealismImaginationForm.RealismFormId => "现实之兽",
            _ => "想象之兽",
        };
    }

    public static (Color Accent, Color Outline) ResolveColorsForStyle(string? styleId)
    {
        string? trimmed = styleId?.Trim();
        if (string.IsNullOrEmpty(trimmed) ||
            string.Equals(trimmed, "base", StringComparison.OrdinalIgnoreCase))
        {
            return (BaseDeathTitleColor, BaseDeathTitleOutlineColor);
        }

        string normalized = trimmed.ToLowerInvariant();
        return (GetStyleAccentColor(normalized), GetStyleOutlineColor(normalized));
    }

    /// <summary>
    /// Fast, crisp deterministic ASCII-glitch title transition for the 8-form death flashback banner:
    /// <c>0..scrambleEnd</c> scrambles <paramref name="fromTitle"/>, <c>scrambleEnd..revealEnd</c>
    /// progressively reveals <paramref name="toTitle"/> with a glitch head, and <c>revealEnd..1.0</c>
    /// holds clean <paramref name="toTitle"/>. Zero <see cref="Random"/> state mutation and zero
    /// intermediate <see cref="StringBuilder"/> heap allocation for titles up to 128 chars.
    /// </summary>
    public static string BuildDeterministicGlitchTitle(
        string fromTitle,
        string toTitle,
        float t01,
        int seed,
        float scrambleEnd = 0.32f,
        float revealEnd = 0.72f)
    {
        fromTitle ??= string.Empty;
        toTitle ??= string.Empty;
        float t = Math.Clamp(t01, 0f, 1f);
        float safeScrambleEnd = Math.Clamp(scrambleEnd, 0.0001f, 0.9998f);
        float safeRevealEnd = Math.Clamp(revealEnd, safeScrambleEnd + 0.0001f, 1.0f);

        if (t <= 0f)
            return fromTitle.Length > 0 ? fromTitle : toTitle;
        if (t >= safeRevealEnd)
            return toTitle;

        int tick = seed * 37 + (int)MathF.Floor(t * 28.0f);

        if (t < safeScrambleEnd)
        {
            string source = fromTitle.Length > 0 ? fromTitle : toTitle;
            int len = source.Length;
            if (len == 0)
                return string.Empty;

            float u = t / safeScrambleEnd;
            int corruptedCount = u < 0.45f
                ? Math.Max(1, (int)MathF.Ceiling((u / 0.45f) * len))
                : len;
            int salt = 23 + seed * 11;
            Span<char> buffer = len <= 128 ? stackalloc char[len] : new char[len];
            for (int i = 0; i < len; i++)
            {
                char ch = source[i];
                if (ch == ' ')
                {
                    buffer[i] = ' ';
                    continue;
                }

                bool corrupt = u >= 0.45f || i >= len - corruptedCount;
                buffer[i] = corrupt ? PickGlitchChar(tick, i, salt) : ch;
            }

            return new string(buffer);
        }

        int toLen = toTitle.Length;
        if (toLen == 0)
            return string.Empty;

        float revealU = (t - safeScrambleEnd) / (safeRevealEnd - safeScrambleEnd);
        int resolved = Math.Clamp((int)MathF.Floor(revealU * (toLen + 0.5f)), 0, toLen);
        int revealSalt = 79 + seed * 13;
        Span<char> revealBuffer = toLen <= 128 ? stackalloc char[toLen] : new char[toLen];
        for (int i = 0; i < toLen; i++)
        {
            char ch = toTitle[i];
            revealBuffer[i] = (ch == ' ' || i < resolved)
                ? ch
                : PickGlitchChar(tick, i, revealSalt);
        }

        return new string(revealBuffer);
    }

    public static Color GetStyleAccentColor(string formId) => formId switch
    {
        StarryNightImaginationForm.StarryNightFormId => new Color(0.62f, 0.84f, 1.00f, 1.0f),
        CollageImaginationForm.CollageFormId => new Color(0.96f, 0.82f, 0.56f, 1.0f),
        PicassoImaginationForm.PicassoFormId => new Color(1.00f, 0.60f, 0.42f, 1.0f),
        InkWashImaginationForm.InkWashFormId => new Color(0.96f, 0.93f, 0.87f, 1.0f),
        AeroImaginationForm.AeroFormId => new Color(0.56f, 0.98f, 0.95f, 1.0f),
        MaximalistImaginationForm.MaximalistFormId => new Color(1.00f, 0.88f, 0.44f, 1.0f),
        AsciiImaginationForm.AsciiFormId => new Color(0.24f, 0.98f, 0.72f, 1.0f),
        RealismImaginationForm.RealismFormId => new Color(0.84f, 0.88f, 0.92f, 1.0f),
        _ => BaseNameColor,
    };

    private static Color GetStyleOutlineColor(string formId) => formId switch
    {
        InkWashImaginationForm.InkWashFormId => new Color(0.42f, 0.08f, 0.07f, 0.95f),
        AeroImaginationForm.AeroFormId => new Color(0.02f, 0.24f, 0.34f, 0.95f),
        AsciiImaginationForm.AsciiFormId => new Color(0.01f, 0.08f, 0.14f, 0.96f),
        RealismImaginationForm.RealismFormId => new Color(0.05f, 0.06f, 0.08f, 0.96f),
        _ => DefaultOutlineColor,
    };
}
