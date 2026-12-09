using System;
using System.Collections.Generic;
using System.Linq;
using Godot;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Multiplayer;
using MegaCrit.Sts2.Core.Helpers;
using MegaCrit.Sts2.Core.Nodes.Screens.Overlays;
using STS2_Things.Audio;
using STS2_Things.Config;

namespace STS2_Things.Events.Minigames;

/// <summary>
/// Underdocks (Act 1B) Sewer Clam Claw Machine overlay screen modeled after vanilla CrystalSphere:
/// full-bleed hand-painted canal hoist backdrop, 15 hand-painted Mega Crit treasure sprites piled naturally
/// under 2D gravity (zero floating text tags cluttering the pit!), active player-steered Underdocks Sewer Clam
/// with 2-tier aim telegraph, single bold bottom-left counter, narrow right drop control + clean rules plaque,
/// and native ProceedButton.
/// </summary>
public partial class NClamClawScreen : Control, IOverlayScreen
{
    private const string BackdropPath = "res://images/events/minigames/things_clam_claw_bg.png";
    private const string UpperShellPath = "res://images/events/minigames/things_clam_shell_upper.png";
    private const string LowerShellPath = "res://images/events/minigames/things_clam_shell_lower.png";
    private const string MouthBackPath = "res://images/events/minigames/things_clam_mouth_back.png";
    private const string HingePath = "res://images/events/minigames/things_clam_hinge.png";
    private const string WaterShaderPath = "res://shaders/things_bilge_water.gdshader";

    private sealed partial class ClamTankCanvas : Control
    {
        public ClamClawMinigame? Minigame { get; set; }
        public Texture2D? UpperShellTex { get; set; }
        public Texture2D? LowerShellTex { get; set; }
        public Texture2D? MouthBackTex { get; set; }
        public Texture2D? HingeTex { get; set; }
        public Texture2D? GoldSmallIcon { get; set; }
        public Texture2D? GoldPouchIcon { get; set; }
        public Texture2D? GoldIngotsIcon { get; set; }
        public Texture2D? PotionEmeraldIcon { get; set; }
        public Texture2D? PotionAmberIcon { get; set; }
        public Texture2D? CardIcon { get; set; }
        public Texture2D? RelicCommonIcon { get; set; }
        public Texture2D? RelicRareIcon { get; set; }
        public Texture2D? ScrapIcon { get; set; }

        public override void _Draw()
        {
            if (Minigame == null)
                return;

            float w = Size.X;
            float h = Size.Y;

            // 1. Soft submerged floor shadow bed under the gravity-stacked 15-prize claw heap
            DrawRect(new Rect2(14f, 558f, w - 28f, h - 564f), new Color(0.01f, 0.05f, 0.08f, 0.36f));

            // 2. Overhead rusted iron crane gantry rail
            DrawRect(new Rect2(16f, 12f, w - 32f, 15f), new Color("#19262b"));
            DrawRect(new Rect2(16f, 13f, w - 32f, 4f), new Color("#6c8a8c"));
            DrawRect(new Rect2(16f, 24f, w - 32f, 3f), new Color("#091115"));
            for (float rx = 38f; rx <= w - 38f; rx += 64f)
                DrawCircle(new Vector2(rx, 19.5f), 3.2f, new Color("#b59858"));

            // 3. 2-tier aim telegraph emanating from the true jaw center (EffectiveDropX)
            float cx = Minigame.CraneX;
            float dropX = Minigame.EffectiveDropX;
            float cy = Minigame.CraneY;
            (ClamPrize? previewPrize, bool isCoreLock, _) =
                (Minigame.Phase == ClamCranePhase.Aiming && !Minigame.IsComplete)
                    ? Minigame.PreviewDropTarget()
                    : (null, false, float.PositiveInfinity);

            if (Minigame.Phase == ClamCranePhase.Aiming && !Minigame.IsComplete)
            {
                float beamStartY = cy + 46f;
                float beamEndY = previewPrize != null
                    ? previewPrize.Y - GetPrizeBaseDim(previewPrize.Kind) * 0.44f
                    : ClamClawMinigame.FloorCraneY;

                if (beamEndY > beamStartY)
                {
                    if (previewPrize != null && isCoreLock)
                    {
                        // Solid emerald-gold lock beam (100% hold guarantee)
                        DrawLine(new Vector2(dropX, beamStartY), new Vector2(dropX, beamEndY),
                            new Color(0.30f, 0.94f, 0.66f, 0.28f), 8.0f, true);
                        DrawLine(new Vector2(dropX, beamStartY), new Vector2(dropX, beamEndY),
                            new Color(0.84f, 0.99f, 0.54f, 0.88f), 3.0f, true);
                        DrawCircle(new Vector2(dropX, beamStartY), 4.0f, new Color(0.92f, 1.0f, 0.66f, 0.92f));
                        DrawCircle(new Vector2(dropX, beamEndY), 4.5f, new Color(0.50f, 0.98f, 0.72f, 0.95f));
                    }
                    else if (previewPrize != null)
                    {
                        // Amber dashed warning beam (edge graze — can slip)
                        for (float dy = beamStartY; dy < beamEndY; dy += 16f)
                        {
                            float segEnd = MathF.Min(dy + 9f, beamEndY);
                            DrawLine(new Vector2(dropX, dy), new Vector2(dropX, segEnd),
                                new Color(1.0f, 0.56f, 0.14f, 0.24f), 6.0f, true);
                            DrawLine(new Vector2(dropX, dy), new Vector2(dropX, segEnd),
                                new Color(1.0f, 0.72f, 0.24f, 0.80f), 2.6f, true);
                        }
                    }
                    else
                    {
                        // Subtle empty-water plumb line
                        for (float dy = beamStartY; dy < beamEndY; dy += 16f)
                        {
                            float segEnd = MathF.Min(dy + 8f, beamEndY);
                            DrawLine(new Vector2(dropX, dy), new Vector2(dropX, segEnd),
                                new Color(0.55f, 0.85f, 0.92f, 0.22f), 2.2f, true);
                        }
                    }
                }
            }

            // 4. Draw all prizes piled naturally at the bottom (ZERO permanent text labels stamped over the mound!)
            // Sort descending by Y so bottom-row prizes render FIRST and upper-layer blockers render LAST (in front).
            List<ClamPrize> visiblePrizes = Minigame.Prizes
                .Where(p => p.State == ClamPrizeState.InTank || p.State == ClamPrizeState.FallingSlip)
                .OrderByDescending(p => p.Y)
                .ThenBy(p => p.Id)
                .ToList();

            foreach (ClamPrize p in visiblePrizes)
            {
                bool isPreview = p == previewPrize;
                DrawPrizeItem(
                    p,
                    new Vector2(p.X, p.Y),
                    p.TiltAngle,
                    scale: isPreview ? 1.06f : 1.0f,
                    highlighted: isPreview,
                    isCoreLock: isPreview && isCoreLock);
            }

            // Draw crisp 2-tier aim target ring above the pile so it is never occluded by adjacent sprites
            if (previewPrize != null)
            {
                DrawAimTargetRing(previewPrize, isCoreLock);
            }

            // 5. Hoist carriage at CraneX & linked iron chain angling smoothly to hanging clam at EffectiveDropX
            DrawRect(new Rect2(cx - 26f, 6f, 52f, 28f), new Color("#283a40"));
            DrawRect(new Rect2(cx - 22f, 9f, 44f, 8f), new Color("#84a3a4"));
            DrawCircle(new Vector2(cx - 14f, 20f), 5.5f, new Color("#d4a852"));
            DrawCircle(new Vector2(cx + 14f, 20f), 5.5f, new Color("#d4a852"));

            float chainTop = 30f;
            float chainBot = cy - 64f;
            float chainSpan = MathF.Max(1f, chainBot - chainTop);
            int linkIdx = 0;
            for (float y = chainTop; y < chainBot; y += 13f)
            {
                float segH = MathF.Min(11f, chainBot - y);
                float frac = Math.Clamp((y - chainTop) / chainSpan, 0f, 1f);
                float linkX = Mathf.Lerp(cx, dropX, frac);
                float halfW = (linkIdx++ % 2 == 0) ? 5.5f : 3.2f;
                DrawRect(new Rect2(linkX - halfW - 1f, y, halfW * 2f + 2f, segH + 1f), new Color("#10181c"));
                DrawRect(new Rect2(linkX - halfW, y + 1f, halfW * 2f, MathF.Max(2f, segH - 2f)), new Color("#887462"));
                DrawRect(new Rect2(linkX - halfW + 1f, y + 1f, MathF.Max(1.5f, halfW), MathF.Max(1.5f, segH - 4f)), new Color("#c8b08e"));
            }

            // 6. Sculpted 4-part Sewer Clam Claw positioned at true hanging jaw center (EffectiveDropX)
            DrawSewerClamClaw(new Vector2(dropX, cy));
        }

        private void DrawAimTargetRing(ClamPrize prize, bool isCoreLock)
        {
            Vector2 pos = new(prize.X, prize.Y);
            float ringR = GetPrizeBaseDim(prize.Kind) * 0.56f;

            if (isCoreLock)
            {
                // Solid bright emerald-gold lock ring + subtle cardinal ticks
                DrawArc(pos, ringR + 2.5f, 0f, MathF.Tau, 36, new Color(0.28f, 0.94f, 0.64f, 0.34f), 6.0f, true);
                DrawArc(pos, ringR, 0f, MathF.Tau, 36, new Color(0.56f, 0.99f, 0.72f, 0.95f), 2.8f, true);
                DrawArc(pos, ringR - 3.2f, 0f, MathF.Tau, 36, new Color(1.0f, 0.92f, 0.44f, 0.82f), 1.5f, true);

                Color tickCol = new(0.92f, 1.0f, 0.62f, 0.92f);
                float inner = ringR - 5f;
                float outer = ringR + 6f;
                DrawLine(pos + new Vector2(0f, -outer), pos + new Vector2(0f, -inner), tickCol, 2.4f, true);
                DrawLine(pos + new Vector2(0f, inner), pos + new Vector2(0f, outer), tickCol, 2.4f, true);
                DrawLine(pos + new Vector2(-outer, 0f), pos + new Vector2(-inner, 0f), tickCol, 2.4f, true);
                DrawLine(pos + new Vector2(inner, 0f), pos + new Vector2(outer, 0f), tickCol, 2.4f, true);
            }
            else
            {
                // Dashed amber warning ring for edge graze
                const int dashCount = 12;
                float step = MathF.Tau / dashCount;
                Color glowCol = new(1.0f, 0.58f, 0.16f, 0.28f);
                Color dashCol = new(1.0f, 0.72f, 0.24f, 0.92f);
                for (int i = 0; i < dashCount; i++)
                {
                    float a0 = i * step + 0.06f;
                    float a1 = a0 + step * 0.54f;
                    DrawArc(pos, ringR, a0, a1, 5, glowCol, 5.2f, true);
                    DrawArc(pos, ringR, a0, a1, 5, dashCol, 2.6f, true);
                }
            }
        }

        private void DrawSewerClamClaw(Vector2 center)
        {
            if (Minigame == null)
                return;

            float open = Minigame.ShellOpenAmount;
            float sway = Minigame.SwayAngle;
            Vector2 hinge = center + new Vector2(0f, -24f);

            DrawSetTransform(hinge, sway, Vector2.One);
            if (ThingsMinigameUiTheme.IsValidTexture(MouthBackTex))
            {
                float mouthW = 92f + open * 48f;
                float mouthH = 94f + open * 10f;
                DrawTextureRect(MouthBackTex, new Rect2(-mouthW * 0.5f, -2f, mouthW, mouthH), false, Colors.White);
            }
            else
            {
                DrawCircle(new Vector2(0f, 38f), 34f + open * 14f, new Color("#121029"));
            }
            DrawSetTransform(Vector2.Zero, 0f, Vector2.One);

            if (Minigame.HeldPrize != null)
            {
                Vector2 prizeWorldPos = hinge + new Vector2(0f, 54f).Rotated(sway);
                DrawPrizeItem(Minigame.HeldPrize, prizeWorldPos, sway, scale: 0.90f, highlighted: false, drawShadow: false);
            }

            float jawAngle = 0.04f + open * 0.44f;
            if (ThingsMinigameUiTheme.IsValidTexture(UpperShellTex))
            {
                DrawSetTransform(hinge, sway + jawAngle, Vector2.One);
                DrawTextureRect(UpperShellTex, new Rect2(-98f, -6f, 116f, 118f), false, Colors.White);
            }

            if (ThingsMinigameUiTheme.IsValidTexture(LowerShellTex))
            {
                DrawSetTransform(hinge, sway - jawAngle, Vector2.One);
                DrawTextureRect(LowerShellTex, new Rect2(-18f, -6f, 116f, 118f), false, Colors.White);
            }

            DrawSetTransform(hinge, sway, Vector2.One);
            if (ThingsMinigameUiTheme.IsValidTexture(HingeTex))
            {
                DrawTextureRect(HingeTex, new Rect2(-26f, -46f, 52f, 62f), false, Colors.White);
            }
            else
            {
                DrawCircle(new Vector2(0f, 0f), 11f, new Color("#1a252a"));
                DrawCircle(new Vector2(0f, 0f), 7.5f, new Color("#a68452"));
            }

            DrawSetTransform(Vector2.Zero, 0f, Vector2.One);
        }

        private Texture2D? ResolvePrizeTexture(ClamPrize p) => p.Kind switch
        {
            ClamPrizeKind.RareRelic => ThingsMinigameUiTheme.FirstValidTexture(RelicRareIcon, RelicCommonIcon),
            ClamPrizeKind.CommonRelic => ThingsMinigameUiTheme.FirstValidTexture(RelicCommonIcon),
            ClamPrizeKind.GoldBig => ThingsMinigameUiTheme.FirstValidTexture(
                p.VisualVariant == 0 ? GoldPouchIcon : GoldIngotsIcon,
                GoldPouchIcon,
                GoldSmallIcon),
            ClamPrizeKind.GoldSmall => ThingsMinigameUiTheme.FirstValidTexture(GoldSmallIcon, GoldPouchIcon),
            ClamPrizeKind.Potion => ThingsMinigameUiTheme.FirstValidTexture(
                p.VisualVariant == 0 ? PotionEmeraldIcon : PotionAmberIcon,
                PotionEmeraldIcon),
            ClamPrizeKind.Card => ThingsMinigameUiTheme.FirstValidTexture(CardIcon),
            ClamPrizeKind.BarnacleScrap => ThingsMinigameUiTheme.FirstValidTexture(ScrapIcon, GoldSmallIcon),
            _ => ThingsMinigameUiTheme.FirstValidTexture(GoldSmallIcon),
        };

        private static float GetPrizeBaseDim(ClamPrizeKind kind) => kind switch
        {
            ClamPrizeKind.RareRelic => 78f,
            ClamPrizeKind.CommonRelic => 74f,
            ClamPrizeKind.GoldBig => 68f,
            ClamPrizeKind.Card => 66f,
            ClamPrizeKind.Potion => 66f,
            ClamPrizeKind.GoldSmall => 54f,
            ClamPrizeKind.BarnacleScrap => 62f,
            _ => 62f,
        };

        private void DrawPrizeItem(
            ClamPrize p,
            Vector2 pos,
            float tilt,
            float scale,
            bool highlighted,
            bool drawShadow = true,
            bool isCoreLock = false)
        {
            float dim = GetPrizeBaseDim(p.Kind) * scale;

            if (drawShadow)
            {
                DrawSetTransform(pos + new Vector2(2f, dim * 0.34f), 0f, new Vector2(1.0f, 0.38f));
                DrawCircle(Vector2.Zero, dim * 0.44f, new Color(0.01f, 0.04f, 0.07f, 0.54f));
                DrawSetTransform(Vector2.Zero, 0f, Vector2.One);
            }

            // Subtle warm aura on the Rare Cardboard Box, plus soft back-glow under currently aimed prize
            bool isRareBox = p.Kind == ClamPrizeKind.RareRelic;
            if (highlighted || isRareBox)
            {
                float haloR = dim * 0.54f;
                Color glowCol = highlighted
                    ? (isCoreLock
                        ? new Color(0.36f, 0.96f, 0.68f, 0.30f)
                        : new Color(1.0f, 0.68f, 0.22f, 0.26f))
                    : new Color(1.0f, 0.84f, 0.24f, 0.26f);
                DrawCircle(pos, haloR, glowCol);
                if (isRareBox && !highlighted)
                {
                    DrawArc(pos, haloR + 1.5f, 0f, MathF.Tau, 28,
                        new Color(1f, 0.88f, 0.42f, 0.72f),
                        1.8f, true);
                }
            }

            Texture2D? icon = ResolvePrizeTexture(p);
            if (icon != null)
            {
                DrawSetTransform(pos, tilt, Vector2.One);
                DrawTextureRect(icon, new Rect2(-dim * 0.5f, -dim * 0.5f, dim, dim), false, Colors.White);
                DrawSetTransform(Vector2.Zero, 0f, Vector2.One);
            }
        }
    }

    private ClamClawMinigame _minigame = null!;
    private ClamTankCanvas _tankCanvas = null!;
    private ThingsMinigameUiTheme.FloatingPopLayer _popLayer = null!;

    private RichTextLabel _bottomStatusRtl = null!;
    private RichTextLabel _plaqueBodyRtl = null!;
    private ThingsMinigameUiTheme.CompactLootStrip _lootStrip = null!;
    private HBoxContainer _mobileSteerRow = null!;
    private ThingsMinigameUiTheme.PaintedActionButton _leftSteerButton = null!;
    private ThingsMinigameUiTheme.PaintedActionButton _rightSteerButton = null!;
    private ThingsMinigameUiTheme.PaintedActionButton _dropButton = null!;
    private ThingsMinigameUiTheme.NativeProceedButton _finishButton = null!;

    private Texture2D? _goldSmallIcon;
    private Texture2D? _goldPouchIcon;
    private Texture2D? _goldIngotsIcon;
    private Texture2D? _potionEmeraldIcon;
    private Texture2D? _potionAmberIcon;
    private Texture2D? _cardIcon;
    private Texture2D? _relicCommonIcon;
    private Texture2D? _relicRareIcon;
    private Texture2D? _scrapIcon;

    private const long LockTickDebounceMs = 60;

    private Font? _titleFont;
    private Font? _bodyFont;
    private Font? _numberFont;
    private bool _hasOpened;
    private bool _configSubscribed;
    private bool _configDirtyWhileHidden;
    private bool _touchSteerLeft;
    private bool _touchSteerRight;
    private bool _pitTouchDragging;
    private bool _usedDirectionalNav;
    private float _motionStickX;
    private ThingsMinigameUiTheme.CrossKindInputDeduper _acceptDeduper;
    private ThingsMinigameUiTheme.CrossKindInputDeduper _cancelDeduper;
    private string _lastFeedbackKey = string.Empty;
    private int _lastFeedbackValue;
    private int _lastLockedPrizeId = -1;
    private bool _lastLockedIsCore;
    private long _lastLockTickMs = -LockTickDebounceMs;

    public NetScreenType ScreenType => NetScreenType.None;
    public bool UseSharedBackstop => true;
    public Control? DefaultFocusedControl => _minigame.IsComplete ? _finishButton : _dropButton;
    internal bool WasClosedByOverlayStack { get; private set; }

    public static NClamClawScreen Create(ClamClawMinigame minigame)
    {
        var screen = new NClamClawScreen
        {
            Name = "STS2ThingsClamClawScreen",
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

    private float ReadHorizontalAxis()
    {
        bool left = Input.IsKeyPressed(Key.A)
            || Input.IsKeyPressed(Key.Left)
            || ThingsMinigameUiTheme.IsInputActionPressedSafe(ThingsMinigameUiTheme.UiLeftAction)
            || ThingsMinigameUiTheme.IsAnyJoyButtonPressed(JoyButton.DpadLeft);
        bool right = Input.IsKeyPressed(Key.D)
            || Input.IsKeyPressed(Key.Right)
            || ThingsMinigameUiTheme.IsInputActionPressedSafe(ThingsMinigameUiTheme.UiRightAction)
            || ThingsMinigameUiTheme.IsAnyJoyButtonPressed(JoyButton.DpadRight);
        if (ThingsModConfig.IsMobileModeEnabled)
        {
            left |= _touchSteerLeft;
            right |= _touchSteerRight;
        }
        if (left && !right)
            return -1f;
        if (right && !left)
            return 1f;

        float stickX = ThingsMinigameUiTheme.ReadLeftStick(0.20f).X;
        if (MathF.Abs(stickX) >= 0.20f)
            return stickX;
        if (MathF.Abs(_motionStickX) >= 0.20f)
            return _motionStickX;
        return 0f;
    }

    public override void _Process(double delta)
    {
        if (!Visible || _minigame == null)
            return;
        float axis = ReadHorizontalAxis();
        if (MathF.Abs(axis) > 0.01f && !_touchSteerLeft && !_touchSteerRight)
            _usedDirectionalNav = true;
        _minigame.SetHorizontalInput(axis);
        _minigame.Advance((float)delta);
        UpdateAimLockAudio();
        _tankCanvas.QueueRedraw();
    }

    public override void _UnhandledInput(InputEvent ev)
    {
        if (!Visible || _minigame == null)
            return;
        if (ThingsMinigameUiTheme.IsPauseOrEscapeEvent(ev))
            return;

        if (ev is InputEventJoypadMotion { Axis: JoyAxis.LeftX } jm)
        {
            _motionStickX = MathF.Abs(jm.AxisValue) >= 0.20f ? Math.Clamp(jm.AxisValue, -1f, 1f) : 0f;
            if (MathF.Abs(_motionStickX) >= 0.20f && !_minigame.IsComplete)
            {
                _usedDirectionalNav = true;
                GetViewport().SetInputAsHandled();
            }
            return;
        }

        if (ev is InputEventJoypadButton { Pressed: true })
            _usedDirectionalNav = true;

        if (ThingsMinigameUiTheme.IsAcceptPressed(ev) || ThingsMinigameUiTheme.IsKeyboardConfirmKey(ev))
        {
            if (_acceptDeduper.IsDuplicate(ev))
            {
                GetViewport().SetInputAsHandled();
                return;
            }
            if (_minigame.CanDrop())
            {
                _minigame.TryDrop();
                GetViewport().SetInputAsHandled();
            }
            else if (_minigame.IsComplete)
            {
                _minigame.ConfirmExit();
                GetViewport().SetInputAsHandled();
            }
            return;
        }

        if (ThingsMinigameUiTheme.IsCancelPressed(ev) || ThingsMinigameUiTheme.IsStartPressed(ev))
        {
            if (_cancelDeduper.IsDuplicate(ev))
            {
                GetViewport().SetInputAsHandled();
                return;
            }
            if (_minigame.IsComplete)
            {
                _minigame.ConfirmExit();
                GetViewport().SetInputAsHandled();
                return;
            }
            if (!_finishButton.Disabled && IsInsideTree())
            {
                if (_finishButton.HasFocus())
                {
                    if (ThingsMinigameUiTheme.IsStartPressed(ev))
                        _minigame.ConfirmExit();
                    else if (!_dropButton.Disabled)
                        _dropButton.GrabFocus();
                }
                else
                {
                    _usedDirectionalNav = true;
                    _finishButton.GrabFocus();
                }
                GetViewport().SetInputAsHandled();
            }
            return;
        }

        if (!_minigame.IsComplete &&
            ((ThingsMinigameUiTheme.TryGetDirectionalStep(ev, out int dx, out _) && dx != 0) ||
             (ev is InputEventKey key && key.Pressed &&
              key.Keycode is Key.A or Key.D or Key.Left or Key.Right)))
        {
            _usedDirectionalNav = true;
            GetViewport().SetInputAsHandled();
        }
    }

    private void ConfigureFocusNeighbors()
    {
        if (!IsInsideTree() || _dropButton == null || _finishButton == null)
            return;

        NodePath dropPath = _dropButton.GetPath();
        NodePath finishPath = _finishButton.GetPath();
        bool mobileSteerFocusable = ThingsModConfig.IsMobileModeEnabled &&
            _mobileSteerRow.Visible && !_leftSteerButton.Disabled;

        _dropButton.FocusNeighborLeft = dropPath;
        _dropButton.FocusNeighborRight = dropPath;
        _dropButton.FocusNeighborTop = mobileSteerFocusable ? _leftSteerButton.GetPath() : dropPath;
        _dropButton.FocusNeighborBottom = !_finishButton.Disabled ? finishPath : dropPath;

        _finishButton.FocusNeighborLeft = finishPath;
        _finishButton.FocusNeighborRight = finishPath;
        _finishButton.FocusNeighborTop = !_dropButton.Disabled ? dropPath : finishPath;
        _finishButton.FocusNeighborBottom = finishPath;

        if (_leftSteerButton != null && _rightSteerButton != null)
        {
            NodePath leftPath = _leftSteerButton.GetPath();
            NodePath rightPath = _rightSteerButton.GetPath();
            _leftSteerButton.FocusNeighborLeft = leftPath;
            _leftSteerButton.FocusNeighborRight = rightPath;
            _leftSteerButton.FocusNeighborTop = leftPath;
            _leftSteerButton.FocusNeighborBottom = !_dropButton.Disabled ? dropPath : leftPath;

            _rightSteerButton.FocusNeighborLeft = leftPath;
            _rightSteerButton.FocusNeighborRight = rightPath;
            _rightSteerButton.FocusNeighborTop = rightPath;
            _rightSteerButton.FocusNeighborBottom = !_dropButton.Disabled ? dropPath : rightPath;
        }
    }

    public void AfterOverlayOpened()
    {
        if (_minigame != null)
        {
            _lastFeedbackKey = _minigame.LastFeedbackKey;
            _lastFeedbackValue = _minigame.LastFeedbackValue;
            (ClamPrize? initialPrize, bool initialCore, _) = _minigame.PreviewDropTarget();
            _lastLockedPrizeId = initialPrize?.Id ?? -1;
            _lastLockedIsCore = initialCore;
            _minigame.StateChanged += RefreshStatus;
            _minigame.ClawDropped += OnClawDropped;
            _minigame.ClawClamped += OnClawClamped;
            _minigame.ClawAscendStarted += OnClawAscendStarted;
            _minigame.PrizeSlipped += OnPrizeSlipped;
            _minigame.PrizeCollected += OnPrizeCollected;
        }
        _hasOpened = true;
        RefreshStatus();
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
    }

    public void AfterOverlayHidden()
    {
        ResetTouchAndInputState();
        Visible = false;
    }

    public override void _ExitTree()
    {
        UnsubscribeMinigameEvents();
        _minigame?.ForceEnd();
    }

    private void ResetTouchAndInputState()
    {
        _touchSteerLeft = false;
        _touchSteerRight = false;
        _pitTouchDragging = false;
        _motionStickX = 0f;
        _acceptDeduper.Reset();
        _cancelDeduper.Reset();
        if (_leftSteerButton != null && GodotObject.IsInstanceValid(_leftSteerButton))
        {
            _leftSteerButton.ResetInteractionState();
            _leftSteerButton.Active = false;
        }
        if (_rightSteerButton != null && GodotObject.IsInstanceValid(_rightSteerButton))
        {
            _rightSteerButton.ResetInteractionState();
            _rightSteerButton.Active = false;
        }
        if (_dropButton != null && GodotObject.IsInstanceValid(_dropButton))
            _dropButton.ResetInteractionState();
        if (_finishButton != null && GodotObject.IsInstanceValid(_finishButton))
            _finishButton.ResetInteractionState();
        _minigame?.SetHorizontalInput(0f);
        _minigame?.SetPointerTargetX(null);
    }

    private void UnsubscribeMinigameEvents()
    {
        _configDirtyWhileHidden = false;
        ResetTouchAndInputState();
        if (_configSubscribed)
        {
            _configSubscribed = false;
            ThingsModConfig.Changed -= OnConfigChanged;
        }
        if (_minigame == null)
            return;
        _minigame.StateChanged -= RefreshStatus;
        _minigame.ClawDropped -= OnClawDropped;
        _minigame.ClawClamped -= OnClawClamped;
        _minigame.ClawAscendStarted -= OnClawAscendStarted;
        _minigame.PrizeSlipped -= OnPrizeSlipped;
        _minigame.PrizeCollected -= OnPrizeCollected;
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
        if (!ThingsModConfig.IsMobileModeEnabled)
        {
            _touchSteerLeft = false;
            _touchSteerRight = false;
            _pitTouchDragging = false;
        }
        ApplyMobileModeUi();
        RefreshStatus();
    }

    private void UpdateAimLockAudio()
    {
        if (!_hasOpened)
            return;
        if (_minigame.Phase != ClamCranePhase.Aiming || _minigame.IsComplete)
        {
            _lastLockedPrizeId = -1;
            _lastLockedIsCore = false;
            return;
        }

        (ClamPrize? prize, bool isCore, _) = _minigame.PreviewDropTarget();
        int curId = prize?.Id ?? -1;
        if (curId == _lastLockedPrizeId && isCore == _lastLockedIsCore)
            return;

        _lastLockedPrizeId = curId;
        _lastLockedIsCore = isCore;
        if (curId == -1)
            return;

        long now = System.Environment.TickCount64;
        if (now - _lastLockTickMs < LockTickDebounceMs)
            return;
        _lastLockTickMs = now;
        ThingsSfx.PlayUi(ThingsSfx.PlinkoTick, 2.5f);
    }

    private void OnClawDropped()
    {
        ThingsSfx.PlayUi(ThingsSfx.ClamDrop, 5f);
    }

    private void OnClawClamped(bool caughtPrize)
    {
        ThingsSfx.PlayUi(caughtPrize ? ThingsSfx.ClamClamp : ThingsSfx.ClamSlip, caughtPrize ? 5f : 4.5f);
    }

    private void OnClawAscendStarted()
    {
        ThingsSfx.PlayUi(ThingsSfx.ClamWinch, 4f);
    }

    private void OnPrizeSlipped()
    {
        ThingsSfx.PlayUi(ThingsSfx.ClamSlip, 4.5f);
    }

    private void OnPrizeCollected(ClamPrizeKind kind)
    {
        switch (kind)
        {
            case ClamPrizeKind.RareRelic:
            case ClamPrizeKind.CommonRelic:
            case ClamPrizeKind.GoldBig:
            case ClamPrizeKind.Potion:
            case ClamPrizeKind.Card:
                SfxCmd.Play("event:/sfx/ui/enchant_shimmer");
                break;
            case ClamPrizeKind.GoldSmall:
                SfxCmd.Play("event:/sfx/ui/relic_activate_general");
                break;
            default:
                ThingsSfx.PlayUi(ThingsSfx.ClamClamp, 3.5f);
                break;
        }
    }

    private void BuildUi()
    {
        _titleFont = ThingsMinigameUiTheme.GetTitleFont();
        _bodyFont = ThingsMinigameUiTheme.GetBodyFont();
        _numberFont = ThingsMinigameUiTheme.GetNumberFont();

        _goldSmallIcon = ThingsMinigameUiTheme.TryLoadTexture("res://images/events/crystal_sphere/crystal_sphere_gold.png")
            ?? ThingsMinigameUiTheme.TryLoadTexture("res://images/events/crystal_sphere/crystal_sphere_big_gold.png");
        _goldPouchIcon = ThingsMinigameUiTheme.TryLoadTexture("res://images/events/crystal_sphere/crystal_sphere_big_gold.png")
            ?? _goldSmallIcon;
        _goldIngotsIcon = ThingsMinigameUiTheme.TryLoadTexture("res://images/relics/old_coin.png")
            ?? _goldPouchIcon;
        _potionEmeraldIcon = ThingsMinigameUiTheme.TryLoadTexture("res://images/events/crystal_sphere/crystal_sphere_rare_potion.png");
        _potionAmberIcon = _potionEmeraldIcon;
        _cardIcon = ThingsMinigameUiTheme.TryLoadTexture("res://images/events/crystal_sphere/crystal_sphere_uncommon_card_reward.png")
            ?? ThingsMinigameUiTheme.TryLoadTexture("res://images/events/crystal_sphere/crystal_sphere_common_card_reward.png");
        _relicCommonIcon = ThingsMinigameUiTheme.TryLoadTexture("res://images/events/crystal_sphere/crystal_sphere_relic.png");
        _relicRareIcon = ThingsMinigameUiTheme.TryLoadTexture("res://images/events/minigames/things_loot_relic_rare_box.png")
            ?? _relicCommonIcon;
        _scrapIcon = ThingsMinigameUiTheme.TryLoadTexture("res://images/events/minigames/things_loot_scrap_bauble.png")
            ?? _goldSmallIcon;

        // 1. Dark canal outer fill
        var outerFill = new ColorRect
        {
            Color = new Color("#040d11"),
            MouseFilter = MouseFilterEnum.Stop,
        };
        AddChild(outerFill);
        outerFill.SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);

        // 2. Centered 1920x1080 artwork stage
        var stage = new Control
        {
            Name = "ClamStage",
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
            Name = "ClamBackdrop",
            Texture = ThingsMinigameUiTheme.TryLoadTexture(BackdropPath),
            ExpandMode = TextureRect.ExpandModeEnum.IgnoreSize,
            StretchMode = TextureRect.StretchModeEnum.Scale,
            MouseFilter = MouseFilterEnum.Ignore,
        };
        stage.AddChild(bg);
        bg.SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);

        // 3. Embedded 630x630 flooded Underdocks crane pit (uniformly fitted inside 552..1098, 264..810)
        float clamScale = 546f / 630f;
        var playfield = new Control
        {
            Name = "ClamPlayfield",
            Position = new Vector2(552f, 264f),
            Size = new Vector2(630f, 630f),
            Scale = new Vector2(clamScale, clamScale),
            ClipContents = true,
            MouseFilter = MouseFilterEnum.Stop,
            MouseDefaultCursorShape = CursorShape.PointingHand,
        };
        stage.AddChild(playfield);

        playfield.GuiInput += ev =>
        {
            if (ev is InputEventMouseMotion or InputEventMouseButton)
                _usedDirectionalNav = false;

            if (ThingsModConfig.IsMobileModeEnabled)
            {
                if (ev is InputEventMouseButton mb && mb.ButtonIndex == MouseButton.Left)
                {
                    if (mb.Pressed)
                    {
                        _pitTouchDragging = true;
                        if (MathF.Abs(ReadHorizontalAxis()) < 0.01f)
                            _minigame.SetPointerTargetX(mb.Position.X);
                    }
                    else
                    {
                        _pitTouchDragging = false;
                    }
                    AcceptEvent();
                }
                else if (ev is InputEventMouseMotion mm && (_pitTouchDragging || (mm.ButtonMask & MouseButtonMask.Left) != 0))
                {
                    if (MathF.Abs(ReadHorizontalAxis()) < 0.01f)
                        _minigame.SetPointerTargetX(mm.Position.X);
                }
                return;
            }

            if (ev is InputEventMouseMotion mmPc)
            {
                if (MathF.Abs(ReadHorizontalAxis()) < 0.01f)
                    _minigame.SetPointerTargetX(mmPc.Position.X);
            }
            else if (ev is InputEventMouseButton mbPc && mbPc.Pressed && mbPc.ButtonIndex == MouseButton.Left && _minigame.CanDrop())
            {
                _minigame.TryDrop();
                AcceptEvent();
            }
        };
        playfield.MouseExited += () =>
        {
            if (!ThingsModConfig.IsMobileModeEnabled)
                _minigame.SetPointerTargetX(null);
        };

        Shader? waterShader = ThingsMinigameUiTheme.TryLoadShader(WaterShaderPath);
        if (waterShader != null)
        {
            var waterFx = new ColorRect
            {
                Name = "WaterCaustics",
                Color = Colors.White,
                Modulate = new Color(1f, 1f, 1f, 0.04f),
                Material = new ShaderMaterial { Shader = waterShader },
                MouseFilter = MouseFilterEnum.Ignore,
            };
            playfield.AddChild(waterFx);
            waterFx.SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
        }

        _tankCanvas = new ClamTankCanvas
        {
            Name = "ClamTankCanvas",
            Minigame = _minigame,
            UpperShellTex = ThingsMinigameUiTheme.TryLoadTexture(UpperShellPath),
            LowerShellTex = ThingsMinigameUiTheme.TryLoadTexture(LowerShellPath),
            MouthBackTex = ThingsMinigameUiTheme.TryLoadTexture(MouthBackPath),
            HingeTex = ThingsMinigameUiTheme.TryLoadTexture(HingePath),
            GoldSmallIcon = _goldSmallIcon,
            GoldPouchIcon = _goldPouchIcon,
            GoldIngotsIcon = _goldIngotsIcon,
            PotionEmeraldIcon = _potionEmeraldIcon,
            PotionAmberIcon = _potionAmberIcon,
            CardIcon = _cardIcon,
            RelicCommonIcon = _relicCommonIcon,
            RelicRareIcon = _relicRareIcon,
            ScrapIcon = _scrapIcon,
            MouseFilter = MouseFilterEnum.Ignore,
        };
        playfield.AddChild(_tankCanvas);
        _tankCanvas.SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);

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

        // Bottom-Left: Single bold vanilla DivinationsLeft counter (Gold already in top bar!)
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
            wrap: false);
        hud.AddChild(_bottomStatusRtl);
        _bottomStatusRtl.AnchorLeft = 0f;
        _bottomStatusRtl.AnchorRight = 0f;
        _bottomStatusRtl.AnchorTop = 1f;
        _bottomStatusRtl.AnchorBottom = 1f;
        _bottomStatusRtl.OffsetLeft = 56f;
        _bottomStatusRtl.OffsetRight = 460f;
        _bottomStatusRtl.OffsetTop = -92f;
        _bottomStatusRtl.OffsetBottom = -36f;

        // Right Column: Narrow vanilla CrystalSphere 372px width (x = 1496..1868)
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
        rightCenter.AddThemeConstantOverride("separation", 18);
        rightAnchor.AddChild(rightCenter);
        rightCenter.SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);

        // Mobile hold-to-steer buttons right above Drop Clam (hidden in PC mode so PC layout is 100% untouched)
        _mobileSteerRow = new HBoxContainer
        {
            Name = "MobileSteerRow",
            MouseFilter = MouseFilterEnum.Ignore,
            Visible = ThingsModConfig.IsMobileModeEnabled,
        };
        _mobileSteerRow.AddThemeConstantOverride("separation", 12);
        rightCenter.AddChild(_mobileSteerRow);

        _leftSteerButton = ThingsMinigameUiTheme.PaintedActionButton.Create(
            ThingsMinigameUiTheme.TrOrFallback("THINGS_CLAM_CLAW.ui.btnLeftMobile", "◀ 左移", "◀ Left"),
            new Vector2(178f, 72f),
            baseTint: new Color("#557884"),
            activeTint: new Color("#79a9ba"),
            outlineColor: ThingsMinigameUiTheme.VanillaWarmOutline,
            font: _titleFont,
            fontSize: 21,
            textColor: new Color("#fff4cf"));
        _leftSteerButton.SizeFlagsHorizontal = SizeFlags.ExpandFill;
        _leftSteerButton.PlayDefaultClickSfx = false;
        _leftSteerButton.HoldStateChanged += held =>
        {
            _touchSteerLeft = held;
            _leftSteerButton.Active = held && !_leftSteerButton.Disabled;
            if (held)
                _minigame.SetPointerTargetX(null);
        };
        _mobileSteerRow.AddChild(_leftSteerButton);

        _rightSteerButton = ThingsMinigameUiTheme.PaintedActionButton.Create(
            ThingsMinigameUiTheme.TrOrFallback("THINGS_CLAM_CLAW.ui.btnRightMobile", "右移 ▶", "Right ▶"),
            new Vector2(178f, 72f),
            baseTint: new Color("#557884"),
            activeTint: new Color("#79a9ba"),
            outlineColor: ThingsMinigameUiTheme.VanillaWarmOutline,
            font: _titleFont,
            fontSize: 21,
            textColor: new Color("#fff4cf"));
        _rightSteerButton.SizeFlagsHorizontal = SizeFlags.ExpandFill;
        _rightSteerButton.PlayDefaultClickSfx = false;
        _rightSteerButton.HoldStateChanged += held =>
        {
            _touchSteerRight = held;
            _rightSteerButton.Active = held && !_rightSteerButton.Disabled;
            if (held)
                _minigame.SetPointerTargetX(null);
        };
        _mobileSteerRow.AddChild(_rightSteerButton);

        // Chunky hand-painted Drop Clam tool button
        _dropButton = ThingsMinigameUiTheme.PaintedActionButton.Create(
            ThingsMinigameUiTheme.Tr("THINGS_CLAM_CLAW.ui.btnDrop"),
            new Vector2(372f, 86f),
            baseTint: new Color("#729aa8"),
            activeTint: new Color("#91c5d6"),
            outlineColor: ThingsMinigameUiTheme.VanillaWarmOutline,
            font: _titleFont,
            fontSize: 23,
            textColor: new Color("#fff4cf"));
        _dropButton.PlayDefaultClickSfx = false;
        _dropButton.Pressed += () => _minigame.TryDrop();
        rightCenter.AddChild(_dropButton);

        // Clean narrow Crystal-Sphere plaque (ZERO dividers, ZERO 0-value table, ZERO log)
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

        // Authentic bottom-right vanilla STS2 ProceedButton
        _finishButton = ThingsMinigameUiTheme.NativeProceedButton.Create(string.Empty, _titleFont, fontSize: 28);
        _finishButton.AnchorBottomRight(rightInset: 54f, bottomInset: 48f);
        _finishButton.Pressed += () => _minigame.ConfirmExit();
        hud.AddChild(_finishButton);

        ApplyMobileModeUi();
    }

    private void ApplyMobileModeUi()
    {
        if (_dropButton == null || _plaqueBodyRtl == null)
            return;

        bool isMobile = ThingsModConfig.IsMobileModeEnabled;
        _mobileSteerRow.Visible = isMobile;
        if (isMobile)
        {
            _leftSteerButton.Text = ThingsMinigameUiTheme.TrOrFallback("THINGS_CLAM_CLAW.ui.btnLeftMobile", "◀ 左移", "◀ Left");
            _rightSteerButton.Text = ThingsMinigameUiTheme.TrOrFallback("THINGS_CLAM_CLAW.ui.btnRightMobile", "右移 ▶", "Right ▶");
            _dropButton.Text = ThingsMinigameUiTheme.TrOrFallback("THINGS_CLAM_CLAW.ui.btnDropMobile", "下抓", "Drop");
            string hint = (_minigame.GrabsUsed == 0 && _minigame.CanDrop())
                ? ThingsMinigameUiTheme.TrOrFallback(
                    "THINGS_CLAM_CLAW.ui.statusReadyMobile",
                    "点/拖货坑或用左右按钮移动抓手，瞄准后点击「下抓」。",
                    "Tap/drag the pit or use Left/Right to position the claw, then tap Drop.")
                : ThingsMinigameUiTheme.TrOrFallback(
                    "THINGS_CLAM_CLAW.ui.controlsHintMobile",
                    "点/拖货坑或按住「左移 / 右移」瞄准，再点「下抓」",
                    "Tap/drag the pit or hold Left/Right to aim, then tap Drop");
            _plaqueBodyRtl.Text =
                $"{ThingsMinigameUiTheme.Tr("THINGS_CLAM_CLAW.ui.rules")}\n\n" +
                $"[color=#f2da8a]{hint}[/color]";
        }
        else
        {
            _dropButton.Text = ThingsMinigameUiTheme.Tr("THINGS_CLAM_CLAW.ui.btnDrop");
            _plaqueBodyRtl.Text =
                $"{ThingsMinigameUiTheme.Tr("THINGS_CLAM_CLAW.ui.rules")}\n\n" +
                $"[color=#f2da8a]{ThingsMinigameUiTheme.Tr("THINGS_CLAM_CLAW.ui.controlsHint")}[/color]";
        }
    }

    private void RefreshStatus()
    {
        _bottomStatusRtl.Text = ThingsMinigameUiTheme.Tr(
            "THINGS_CLAM_CLAW.ui.grabsLabel",
            ("Remaining", $"[color=#ffd100]{_minigame.GrabsRemaining}[/color]"),
            ("Max", _minigame.MaxGrabs));

        int totalRelics = _minigame.CollectedCommonRelics + _minigame.CollectedRareRelics;
        _lootStrip.SetEntries(
            (ThingsMinigameUiTheme.FirstValidTexture(_goldPouchIcon, _goldSmallIcon), _minigame.CollectedGold > 0 ? $"+{_minigame.CollectedGold}G" : string.Empty, new Color("#ffe37d")),
            (ThingsMinigameUiTheme.FirstValidTexture(_potionEmeraldIcon, _potionAmberIcon), _minigame.CollectedPotions > 0 ? $"×{_minigame.CollectedPotions}" : string.Empty, new Color("#9cf0cc")),
            (ThingsMinigameUiTheme.FirstValidTexture(_cardIcon), _minigame.CollectedCards > 0 ? $"×{_minigame.CollectedCards}" : string.Empty, new Color("#a4d2ff")),
            (_minigame.CollectedRareRelics > 0
                ? ThingsMinigameUiTheme.FirstValidTexture(_relicRareIcon, _relicCommonIcon)
                : ThingsMinigameUiTheme.FirstValidTexture(_relicCommonIcon),
                totalRelics > 0 ? $"×{totalRelics}" : string.Empty,
                new Color("#ffe89c")));

        // In-world floating pop at the clam on catch/slip/miss (replaces right-panel console log)
        if (_hasOpened && (_minigame.LastFeedbackKey != _lastFeedbackKey || _minigame.LastFeedbackValue != _lastFeedbackValue))
        {
            _lastFeedbackKey = _minigame.LastFeedbackKey;
            _lastFeedbackValue = _minigame.LastFeedbackValue;
            PopClamFeedback(_lastFeedbackKey, _lastFeedbackValue);
        }

        bool canDrop = _minigame.CanDrop();
        _dropButton.Disabled = !canDrop;
        _dropButton.Active = canDrop;

        _leftSteerButton.Disabled = !canDrop;
        _rightSteerButton.Disabled = !canDrop;
        if (!canDrop)
        {
            _touchSteerLeft = false;
            _touchSteerRight = false;
        }
        _leftSteerButton.Active = canDrop && _touchSteerLeft;
        _rightSteerButton.Active = canDrop && _touchSteerRight;

        if (ThingsModConfig.IsMobileModeEnabled)
            ApplyMobileModeUi();

        bool hasLoot = _minigame.BuildOutcome().HasAnyLoot;
        if (_minigame.IsComplete)
        {
            _finishButton.Text = ThingsMinigameUiTheme.Tr(
                hasLoot ? "THINGS_CLAM_CLAW.ui.btnClaim" : "THINGS_CLAM_CLAW.ui.btnLeaveEmpty");
            _finishButton.Active = true;
            _finishButton.Disabled = false;
        }
        else
        {
            _finishButton.Text = ThingsMinigameUiTheme.Tr(
                hasLoot ? "THINGS_CLAM_CLAW.ui.btnFinishEarly" : "THINGS_CLAM_CLAW.ui.btnLeaveEmpty");
            _finishButton.Active = false;
            _finishButton.Disabled = _minigame.Phase != ClamCranePhase.Aiming;
        }

        ConfigureFocusNeighbors();
        if (Visible && IsInsideTree() && (_usedDirectionalNav || ThingsMinigameUiTheme.IsDirectionalNavigationActive()))
        {
            if (_minigame.IsComplete && !_finishButton.Disabled && !_finishButton.HasFocus())
            {
                _finishButton.GrabFocus();
            }
            else if (canDrop && !_dropButton.HasFocus() && !_finishButton.HasFocus() &&
                     !_leftSteerButton.HasFocus() && !_rightSteerButton.HasFocus())
            {
                _dropButton.GrabFocus();
            }
        }

        _tankCanvas.QueueRedraw();
    }

    private void PopClamFeedback(string key, int val)
    {
        if (string.IsNullOrEmpty(key) || key.EndsWith("Ready") || key.EndsWith("Dropping") || key.EndsWith("Finished"))
            return;

        Vector2 pos = new(Math.Clamp(_minigame.EffectiveDropX, 110f, 520f), Math.Clamp(_minigame.CraneY - 30f, 110f, 440f));
        Color col = key.Contains("Slipped") || key.Contains("Miss")
            ? new Color("#ff9c94")
            : (key.Contains("Rare") ? new Color("#ffe568") : new Color("#f6e4a8"));
        string text = ThingsMinigameUiTheme.Tr(key, ("Value", val));
        _popLayer.Pop(pos, text, col, 22);
    }
}
