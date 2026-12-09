using System;
using System.Collections.Generic;
using System.Text.RegularExpressions;
using Godot;
using MegaCrit.Sts2.addons.mega_text;
using MegaCrit.Sts2.Core.Assets;
using MegaCrit.Sts2.Core.Entities.Creatures;
using MegaCrit.Sts2.Core.Localization;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Nodes.Cards;
using MegaCrit.Sts2.Core.Nodes.Rooms;
using STS2_Things.Afflictions;
using STS2_Things.Config;

namespace STS2_Things.Visuals;

/// <summary>
/// Serene 60 FPS Song-Yuan Xuan rice-paper wash &amp; cinnabar chop seal overlay for
/// <see cref="ThingsBlankSpace"/> ("留白" / "Blank Space").
/// Washes the card's description box clean into luminous Xuan rice paper with crisp charred-sumi
/// calligraphy showing only the card's pure Damage or pure Block, stamps a locale-aware cinnabar
/// artist chop ("留白" / "BLANK SPACE") in the lower-right corner, and drifts soft ink-mist wisps
/// along the card edges.
///
/// Upon play (<see cref="PlayInkLiftVfx"/>), spawns a detached <see cref="NBlankSpaceInkLiftVfx"/>
/// into <c>NCombatRoom.Ui</c> (<c>CombatUi</c>) so the Xuan rice-paper blank mist evaporates gracefully upward
/// like Song mountain clouds while the cinnabar seal dissolves in red embers!
/// </summary>
[GlobalClass]
public partial class NBlankSpaceCardOverlay : Control
{
    public const string EffectScenePath = "res://scenes/vfx/ui/card/blankspace/blank_space_card_effect.tscn";
    public const string WashPanelPath = "res://images/vfx/ui/card/blankspace/blankspace_wash_panel.png";
    public const string SealZhsPath = "res://images/vfx/ui/card/blankspace/blankspace_seal_zhs.png";
    public const string SealEngPath = "res://images/vfx/ui/card/blankspace/blankspace_seal_eng.png";
    public const string InkWispPath = "res://images/vfx/ui/card/blankspace/blankspace_ink_wisp.png";

    private const float StampDurationSec = 0.32f;
    private const float SealBaseRotationRad = -0.07f; // ~ -4 deg colophon chop tilt

    private static readonly Dictionary<string, Texture2D?> TexCache = new(StringComparer.Ordinal);
    private static readonly Regex BbcodeTagRegex = new(@"\[[^\]]+\]", RegexOptions.Compiled);

    private Control? _effectRoot;
    private TextureRect? _mistVignette;
    private Control? _washPanelRoot;
    private TextureRect? _washBg;
    private RichTextLabel? _blankText;
    private TextureRect? _chopSeal;
    private Control? _wispLeft;
    private Control? _wispRight;

    private Vector2 _washBasePos = new(4f, 236f);
    private Vector2 _washBaseSize = new(292f, 162f);
    private Vector2 _wispLeftBase = new(-18f, 212f);
    private Vector2 _wispRightBase = new(234f, 312f);

    private float _phaseOffset;
    private float _elapsed;
    private float _stampTimer;
    private bool _visibilityHooked;
    private float? _deterministicTime;
    private float? _deterministicStampTime;
    private bool _useChineseSeal = true;
    private string _cachedInkBbcode = string.Empty;
    private Font? _cachedNormalFont;
    private Font? _cachedBoldFont;
    private NCard? _boundCard;
    private CanvasItem? _boundDescLabel;
    private bool _subscribedPerfChanged;
    private bool _isLowPerf;
    private int _lastPoseTick = int.MinValue;
    private bool _hasSyncedState;
    private bool _syncedUseChineseSeal;
    private string? _syncedRawText;
    private Vector2 _syncedDescGlobalPos = new(float.NaN, float.NaN);
    private Vector2 _syncedDescSize = new(float.NaN, float.NaN);
    private Font? _appliedNormalFont;
    private Font? _appliedBoldFont;

    public override void _Ready()
    {
        MouseFilter = MouseFilterEnum.Ignore;
        _phaseOffset = ((GetInstanceId() * 2654435761UL) % 10000UL) / 10000.0f * MathF.Tau;

        _effectRoot = GetNodeOrNull<Control>("BlankSpaceEffect");
        if (_effectRoot == null)
            return;

        _mistVignette = _effectRoot.GetNodeOrNull<TextureRect>("card_mask/mist_vignette");
        _washPanelRoot = _effectRoot.GetNodeOrNull<Control>("WashPanelRoot");
        _washBg = _effectRoot.GetNodeOrNull<TextureRect>("WashPanelRoot/WashBg");
        _blankText = _effectRoot.GetNodeOrNull<RichTextLabel>("WashPanelRoot/BlankText");
        _chopSeal = _effectRoot.GetNodeOrNull<TextureRect>("WashPanelRoot/ChopSeal");
        _wispLeft = _effectRoot.GetNodeOrNull<Control>("FloatingWisps/WispLeft");
        _wispRight = _effectRoot.GetNodeOrNull<Control>("FloatingWisps/WispRight");

        if (_washPanelRoot != null)
        {
            _washBasePos = _washPanelRoot.Position;
            _washBaseSize = _washPanelRoot.Size;
        }

        if (_wispLeft != null) _wispLeftBase = _wispLeft.Position;
        if (_wispRight != null) _wispRightBase = _wispRight.Position;

        UpdateChopSealTexture();
        _stampTimer = 0f;
        ApplyInkWashPose(0f, stampElapsed: 0f);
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
        SyncProcessState();
        if (Visible && _boundDescLabel != null && GodotObject.IsInstanceValid(_boundDescLabel))
        {
            _boundDescLabel.Modulate = new Color(1f, 1f, 1f, 0f);
        }
    }

    public override void _ExitTree()
    {
        if (_visibilityHooked)
        {
            VisibilityChanged -= SyncProcessState;
            _visibilityHooked = false;
        }
        if (_subscribedPerfChanged)
        {
            ThingsPerfProfile.Changed -= ApplyPerfProfile;
            _subscribedPerfChanged = false;
        }
        SetProcess(false);

        NBlankSpaceCardOverlay overlay = this;
        NCard? cardNode = _boundCard;
        CanvasItem? boundDescLabel = _boundDescLabel;
        if (boundDescLabel == null)
            return;

        Callable.From(() =>
        {
            if (GodotObject.IsInstanceValid(overlay) && overlay.IsInsideTree())
                return;

            if (GodotObject.IsInstanceValid(boundDescLabel) &&
                !NCollagedCardOverlay.HasOtherOverlayHidingDescription(cardNode, overlay))
            {
                boundDescLabel.Modulate = Colors.White;
            }

            if (GodotObject.IsInstanceValid(overlay))
            {
                if (ReferenceEquals(overlay._boundDescLabel, boundDescLabel))
                    overlay._boundDescLabel = null;
                if (ReferenceEquals(overlay._boundCard, cardNode))
                    overlay._boundCard = null;
            }
        }).CallDeferred();
    }

    private void EnsurePerfSubscribed()
    {
        if (_subscribedPerfChanged || !IsInsideTree())
            return;
        ThingsPerfProfile.Changed += ApplyPerfProfile;
        _subscribedPerfChanged = true;
    }

    private void ApplyPerfProfile()
    {
        _isLowPerf = ThingsPerfProfile.IsLowPerfEnabled;
        _lastPoseTick = int.MinValue;
    }

    private void SyncProcessState()
    {
        if (!GodotObject.IsInstanceValid(this) || IsQueuedForDeletion())
            return;
        SetProcess(Visible && !_deterministicTime.HasValue && IsVisibleInTree());
    }

    public override void _Process(double delta)
    {
        if (_deterministicTime.HasValue || !Visible || !IsVisibleInTree())
        {
            SetProcess(false);
            return;
        }

        float dt = (float)delta;
        _elapsed += dt;
        bool wasStamping = _stampTimer < StampDurationSec;
        _stampTimer = MathF.Min(StampDurationSec, _stampTimer + dt);

        if (wasStamping)
        {
            _lastPoseTick = int.MinValue;
            ApplyInkWashPose(_elapsed, _stampTimer);
            return;
        }

        float poseHz = _isLowPerf ? 15f : 24f;
        float shifted = _elapsed + _phaseOffset;
        int poseTick = (int)MathF.Floor(shifted * poseHz);
        if (poseTick == _lastPoseTick)
            return;

        _lastPoseTick = poseTick;
        ApplyInkWashPose(poseTick / poseHz - _phaseOffset, StampDurationSec);
    }

    public void SetDeterministicTime(float? timeSeconds, float? stampElapsed = null)
    {
        _deterministicTime = timeSeconds;
        _deterministicStampTime = stampElapsed;
        _lastPoseTick = int.MinValue;
        SyncProcessState();
        ApplyInkWashPose(timeSeconds ?? _elapsed, stampElapsed ?? StampDurationSec);
    }

    /// <summary>
    /// Synchronizes localized charred-sumi calligraphy text, locale-aware cinnabar chop seal texture,
    /// native STS2 card fonts, and live bounding alignment over the host <see cref="NCard"/>'s description.
    /// </summary>
    public void SyncFromCard(
        NCard cardNode,
        CardModel card,
        ThingsBlankSpace blankSpace,
        MegaRichTextLabel? nativeDescLabel,
        Creature? previewTarget = null)
    {
        bool boundChanged = !ReferenceEquals(_boundCard, cardNode) || !ReferenceEquals(_boundDescLabel, nativeDescLabel);
        _boundCard = cardNode;
        _boundDescLabel = nativeDescLabel;

        bool chineseSeal = IsChineseLocale();
        if (!_hasSyncedState || _syncedUseChineseSeal != chineseSeal)
        {
            _syncedUseChineseSeal = chineseSeal;
            UpdateChopSealTexture();
        }

        if (_washBg != null && GodotObject.IsInstanceValid(_washBg) && _washBg.Texture == null)
        {
            _washBg.Texture = LoadTex(WashPanelPath);
        }

        if (_blankText != null && GodotObject.IsInstanceValid(_blankText))
        {
            if (nativeDescLabel != null && GodotObject.IsInstanceValid(nativeDescLabel))
            {
                Font? normalFont = nativeDescLabel.GetThemeFont("normal_font");
                Font? boldFont = nativeDescLabel.GetThemeFont("bold_font");
                if (normalFont != null && !ReferenceEquals(_appliedNormalFont, normalFont))
                {
                    _cachedNormalFont = normalFont;
                    _appliedNormalFont = normalFont;
                    _blankText.AddThemeFontOverride("normal_font", normalFont);
                }

                if (boldFont != null && !ReferenceEquals(_appliedBoldFont, boldFont))
                {
                    _cachedBoldFont = boldFont;
                    _appliedBoldFont = boldFont;
                    _blankText.AddThemeFontOverride("bold_font", boldFont);
                }
            }

            string rawText = blankSpace.GetFormattedBlankSpaceDescription(
                card,
                darkInkStyle: true,
                target: previewTarget);
            if (!_hasSyncedState || !string.Equals(rawText, _syncedRawText, StringComparison.Ordinal))
            {
                _syncedRawText = rawText;
                int fontSize = ChooseCalligraphyFontSize(rawText);
                _blankText.AddThemeFontSizeOverride("normal_font_size", fontSize);
                _blankText.AddThemeFontSizeOverride("bold_font_size", fontSize + 1);
                _cachedInkBbcode = $"[center]{rawText}[/center]";
                _blankText.Text = _cachedInkBbcode;
            }
        }

        // Align Xuan rice-paper wash panel cleanly over native %DescriptionLabel when live in tree
        if (_effectRoot != null &&
            _washPanelRoot != null &&
            nativeDescLabel != null &&
            GodotObject.IsInstanceValid(nativeDescLabel) &&
            nativeDescLabel.Size.X > 40f &&
            nativeDescLabel.Size.Y > 30f &&
            _effectRoot.IsInsideTree() &&
            nativeDescLabel.IsInsideTree())
        {
            Vector2 globalPos = nativeDescLabel.GlobalPosition;
            Vector2 labelSize = nativeDescLabel.Size;
            if (!_hasSyncedState || boundChanged || globalPos != _syncedDescGlobalPos || labelSize != _syncedDescSize)
            {
                _syncedDescGlobalPos = globalPos;
                _syncedDescSize = labelSize;
                Vector2 localTopLeft = _effectRoot.GetGlobalTransform().AffineInverse() * globalPos;
                Vector2 pad = new(26f, 22f);
                Vector2 targetSize = new(
                    Mathf.Clamp(labelSize.X + pad.X * 2f, 276f, 300f),
                    Mathf.Clamp(labelSize.Y + pad.Y * 2f, 142f, 184f));
                Vector2 center = localTopLeft + labelSize * 0.5f;
                _washBaseSize = targetSize;
                _washBasePos = center - targetSize * 0.5f;
                _washPanelRoot.Size = _washBaseSize;
                _washPanelRoot.PivotOffset = _washBaseSize * 0.5f;
            }
        }

        _hasSyncedState = true;
        SyncProcessState();
        float t = _deterministicTime ?? _elapsed;
        float stampT = _deterministicStampTime ?? (_deterministicTime.HasValue ? StampDurationSec : _stampTimer);
        ApplyInkWashPose(t, stampT);
    }

    private void UpdateChopSealTexture()
    {
        _useChineseSeal = IsChineseLocale();
        if (_chopSeal != null && GodotObject.IsInstanceValid(_chopSeal))
        {
            Texture2D? sealTex = LoadTex(_useChineseSeal ? SealZhsPath : SealEngPath);
            if (sealTex != null)
            {
                _chopSeal.Texture = sealTex;
            }
        }
    }

    private void ApplyInkWashPose(float t, float stampElapsed)
    {
        float phase = t + _phaseOffset;

        // Smooth 0.32s entrance: rice-paper wash spreads outward (0..0.20s), then cinnabar chop stamps (0.14..0.32s)
        float washIn = Mathf.Clamp(stampElapsed / 0.20f, 0f, 1f);
        float washEase = 1.0f - MathF.Pow(1.0f - washIn, 2.4f);

        float sealIn = Mathf.Clamp((stampElapsed - 0.14f) / 0.18f, 0f, 1f);
        float sealScale = sealIn < 0.62f
            ? Mathf.Lerp(1.48f, 0.93f, sealIn / 0.62f)
            : Mathf.Lerp(0.93f, 1.0f, (sealIn - 0.62f) / 0.38f);
        float sealAlpha = Mathf.SmoothStep(0.0f, 0.35f, sealIn);

        if (_mistVignette != null && GodotObject.IsInstanceValid(_mistVignette))
        {
            float veilBreath = 0.36f + 0.09f * MathF.Sin(phase * 1.45f);
            _mistVignette.SelfModulate = new Color(0.95f, 0.91f, 0.82f, veilBreath * washEase);
        }

        if (_washPanelRoot != null && GodotObject.IsInstanceValid(_washPanelRoot))
        {
            float breathY = MathF.Sin(phase * 1.35f) * 0.9f;
            float breathScaleX = Mathf.Lerp(0.76f, 1.0f, washEase) * (1.0f + MathF.Sin(phase * 1.15f) * 0.006f);
            float breathScaleY = Mathf.Lerp(0.88f, 1.0f, washEase) * (1.0f + MathF.Cos(phase * 1.15f) * 0.006f);
            _washPanelRoot.Position = _washBasePos + new Vector2(0f, breathY);
            _washPanelRoot.Scale = new Vector2(breathScaleX, breathScaleY);
            _washPanelRoot.Modulate = new Color(1f, 1f, 1f, washEase);
        }

        if (_chopSeal != null && GodotObject.IsInstanceValid(_chopSeal))
        {
            float subtleSway = MathF.Sin(phase * 0.95f + 0.7f) * 0.012f;
            _chopSeal.Rotation = SealBaseRotationRad + subtleSway;
            _chopSeal.Scale = new Vector2(sealScale, sealScale);
            _chopSeal.Modulate = new Color(1f, 1f, 1f, sealAlpha);
        }

        if (_wispLeft != null && GodotObject.IsInstanceValid(_wispLeft))
        {
            float driftX = MathF.Cos(phase * 0.85f) * 7.5f;
            float driftY = MathF.Sin(phase * 1.10f) * 9.5f;
            float wispAlpha = (0.42f + 0.16f * MathF.Sin(phase * 1.30f + 0.4f)) * washEase;
            _wispLeft.Position = _wispLeftBase + new Vector2(driftX, driftY);
            _wispLeft.Rotation = phase * 0.24f;
            _wispLeft.Modulate = new Color(0.95f, 0.92f, 0.85f, wispAlpha);
        }

        if (_wispRight != null && GodotObject.IsInstanceValid(_wispRight))
        {
            float driftX = MathF.Sin(phase * 0.78f + 1.5f) * 8.0f;
            float driftY = MathF.Cos(phase * 1.02f + 0.9f) * 8.5f;
            float wispAlpha = (0.38f + 0.15f * MathF.Cos(phase * 1.22f + 1.1f)) * washEase;
            _wispRight.Position = _wispRightBase + new Vector2(driftX, driftY);
            _wispRight.Rotation = -phase * 0.20f + 1.1f;
            _wispRight.Modulate = new Color(0.95f, 0.92f, 0.85f, wispAlpha);
        }
    }

    /// <summary>
    /// Spawns a detached ink-lift evaporation VFX in <c>NCombatRoom.Ui</c> (<c>CombatUi</c>) when a
    /// <see cref="ThingsBlankSpace"/> card is played once (or when the Imagination Beast dies),
    /// lifting the rice-paper mist upward like mountain clouds to reveal the restored card underneath.
    /// </summary>
    public static void PlayInkLiftVfx(CardModel card)
    {
        if (NCard.FindOnTable(card) is not { } cardNode || !GodotObject.IsInstanceValid(cardNode))
            return;

        Control? hostContainer = NCombatRoom.Instance?.Ui;
        if (hostContainer == null || !GodotObject.IsInstanceValid(hostContainer) || !hostContainer.IsInsideTree())
            hostContainer = null;

        Node? overlayContainer = cardNode.OverlayContainer;
        bool hasValidOverlay = overlayContainer != null && GodotObject.IsInstanceValid(overlayContainer);
        if (hostContainer == null && !hasValidOverlay)
        {
            Control? fallbackVfx = NCombatRoom.Instance?.CombatVfxContainer;
            if (fallbackVfx != null && GodotObject.IsInstanceValid(fallbackVfx) && fallbackVfx.IsInsideTree())
                hostContainer = fallbackVfx;
        }

        bool useCombatUi = hostContainer != null && cardNode.IsInsideTree();
        if (!useCombatUi && !hasValidOverlay)
            return;

        NBlankSpaceCardOverlay? existing = null;
        if (hasValidOverlay)
        {
            int childCount = overlayContainer!.GetChildCount();
            for (int i = 0; i < childCount; i++)
            {
                if (overlayContainer.GetChild(i) is NBlankSpaceCardOverlay found && GodotObject.IsInstanceValid(found))
                {
                    existing = found;
                    break;
                }
            }
        }

        ThingsBlankSpace? blankSpace = card.Affliction as ThingsBlankSpace;
        string descBbcode = existing?._cachedInkBbcode ?? string.Empty;
        if (string.IsNullOrEmpty(descBbcode) && blankSpace != null)
        {
            descBbcode = $"[center]{blankSpace.GetFormattedBlankSpaceDescription(card, darkInkStyle: true)}[/center]";
        }

        NBlankSpaceInkLiftVfx vfx = NBlankSpaceInkLiftVfx.Create(
            descTextBbcode: descBbcode,
            normalFont: existing?._cachedNormalFont,
            boldFont: existing?._cachedBoldFont,
            washPos: existing?._washBasePos ?? new Vector2(4f, 236f),
            washSize: existing?._washBaseSize ?? new Vector2(292f, 162f),
            useChineseSeal: existing?._useChineseSeal ?? IsChineseLocale());

        if (useCombatUi)
        {
            CanvasItem source = overlayContainer is CanvasItem overlayItem && GodotObject.IsInstanceValid(overlayItem)
                ? overlayItem
                : cardNode;
            Transform2D localXf = hostContainer!.GetGlobalTransform().AffineInverse() * source.GetGlobalTransform();
            vfx.Position = localXf.Origin;
            vfx.Rotation = localXf.Rotation;
            vfx.Scale = localXf.Scale;
            vfx.ZAsRelative = true;
            vfx.ZIndex = 0;
            hostContainer.AddChild(vfx);
        }
        else
        {
            vfx.ZAsRelative = true;
            vfx.ZIndex = 0;
            overlayContainer!.AddChild(vfx);
        }
    }

    /// <summary>
    /// Builds a deterministic ink-lift preview node directly on a parent Control (used by offline
    /// card-preview regression tools to capture mid-evaporation frames).
    /// </summary>
    public NBlankSpaceInkLiftVfx CreateDetachedPreviewVfx()
    {
        return NBlankSpaceInkLiftVfx.Create(
            descTextBbcode: _cachedInkBbcode,
            normalFont: _cachedNormalFont,
            boldFont: _cachedBoldFont,
            washPos: _washBasePos,
            washSize: _washBaseSize,
            useChineseSeal: _useChineseSeal);
    }

    internal static bool IsChineseLocale()
    {
        string? lang = LocManager.Instance?.Language;
        return string.IsNullOrEmpty(lang) ||
               lang.StartsWith("zh", StringComparison.OrdinalIgnoreCase);
    }

    internal static Texture2D? LoadTex(string path)
    {
        if (TexCache.TryGetValue(path, out Texture2D? cached) &&
            (cached == null || GodotObject.IsInstanceValid(cached)))
        {
            return cached;
        }

        if (PreloadManager.Cache.ContainsKey(path))
        {
            Texture2D? preloaded = PreloadManager.Cache.GetTexture2D(path);
            if (preloaded != null && GodotObject.IsInstanceValid(preloaded))
            {
                TexCache[path] = preloaded;
                return preloaded;
            }
        }

        Texture2D? loaded = ResourceLoader.Exists(path)
            ? ResourceLoader.Load<Texture2D>(path, null, ResourceLoader.CacheMode.Reuse)
            : null;
        TexCache[path] = loaded;
        return loaded;
    }

    internal static int ChooseCalligraphyFontSize(string bbcode)
    {
        string plain = BbcodeTagRegex.Replace(bbcode, string.Empty);
        int weighted = 0;
        foreach (char ch in plain)
        {
            weighted += ch >= 0x2E80 ? 2 : 1;
        }

        if (weighted >= 22)
            return 22;
        if (weighted >= 17)
            return 23;
        return 24;
    }
}

/// <summary>
/// Detached 60 FPS ink-mist evaporation VFX spawned when a <see cref="ThingsBlankSpace"/> card
/// is played once: the Xuan rice-paper wash dissolves upward like mountain clouds while the
/// cinnabar chop seal lifts and scatters delicate red embers.
/// </summary>
public partial class NBlankSpaceInkLiftVfx : Control
{
    private const float DurationSec = 0.78f;

    private Control? _washPiece;
    private Control? _sealPiece;
    private readonly Control?[] _wispPieces = new Control?[3];
    private readonly Control?[] _emberPieces = new Control?[4];

    private Vector2 _washStart;
    private Vector2 _sealStart;
    private readonly Vector2[] _wispStarts = new Vector2[3];
    private readonly Vector2[] _wispVels = new Vector2[3];
    private readonly Vector2[] _emberStarts = new Vector2[4];
    private readonly Vector2[] _emberVels = new Vector2[4];

    private float _elapsed;
    private float? _deterministicProgress;

    public static NBlankSpaceInkLiftVfx Create(
        string descTextBbcode,
        Font? normalFont,
        Font? boldFont,
        Vector2 washPos,
        Vector2 washSize,
        bool useChineseSeal)
    {
        var vfx = new NBlankSpaceInkLiftVfx
        {
            MouseFilter = MouseFilterEnum.Ignore,
            ProcessMode = ProcessModeEnum.Inherit,
            ZAsRelative = true,
            ZIndex = 0,
            _washStart = washPos,
        };

        // Offset wrapper matching BlankSpaceCardEffect's (-150, -211) card center
        var frame = new Control
        {
            Position = new Vector2(-150f, -211f),
            Size = new Vector2(300f, 422f),
            MouseFilter = MouseFilterEnum.Ignore,
        };
        vfx.AddChild(frame);

        // 1. Dissolving Xuan rice-paper wash panel + calligraphy text
        var washRoot = new Control
        {
            Position = washPos,
            Size = washSize,
            PivotOffset = washSize * 0.5f,
            MouseFilter = MouseFilterEnum.Ignore,
        };
        var washBg = new TextureRect
        {
            Texture = NBlankSpaceCardOverlay.LoadTex(NBlankSpaceCardOverlay.WashPanelPath),
            ExpandMode = TextureRect.ExpandModeEnum.IgnoreSize,
            StretchMode = TextureRect.StretchModeEnum.Scale,
            Size = washSize,
            MouseFilter = MouseFilterEnum.Ignore,
        };
        washRoot.AddChild(washBg);

        var washText = new RichTextLabel
        {
            BbcodeEnabled = true,
            ScrollActive = false,
            FitContent = false,
            AutowrapMode = TextServer.AutowrapMode.WordSmart,
            Position = new Vector2(26f, 20f),
            Size = new Vector2(Mathf.Max(washSize.X - 54f, 120f), Mathf.Max(washSize.Y - 42f, 64f)),
            VerticalAlignment = VerticalAlignment.Center,
            MouseFilter = MouseFilterEnum.Ignore,
            Text = descTextBbcode,
        };
        washText.AddThemeColorOverride("default_color", new Color(0.11f, 0.12f, 0.14f, 1f));
        int fontSize = NBlankSpaceCardOverlay.ChooseCalligraphyFontSize(descTextBbcode);
        washText.AddThemeFontSizeOverride("normal_font_size", fontSize);
        washText.AddThemeFontSizeOverride("bold_font_size", fontSize + 1);
        if (normalFont != null)
            washText.AddThemeFontOverride("normal_font", normalFont);
        if (boldFont != null)
            washText.AddThemeFontOverride("bold_font", boldFont);
        else if (normalFont != null)
            washText.AddThemeFontOverride("bold_font", normalFont);
        washRoot.AddChild(washText);
        frame.AddChild(washRoot);
        vfx._washPiece = washRoot;

        // 2. Lifting cinnabar chop seal
        Vector2 sealPos = washPos + new Vector2(washSize.X - 64f, washSize.Y - 62f);
        vfx._sealStart = sealPos;
        var seal = new TextureRect
        {
            Texture = NBlankSpaceCardOverlay.LoadTex(useChineseSeal
                ? NBlankSpaceCardOverlay.SealZhsPath
                : NBlankSpaceCardOverlay.SealEngPath),
            ExpandMode = TextureRect.ExpandModeEnum.IgnoreSize,
            StretchMode = TextureRect.StretchModeEnum.KeepAspectCentered,
            Position = sealPos,
            Size = new Vector2(50f, 50f),
            PivotOffset = new Vector2(25f, 25f),
            Rotation = -0.07f,
            MouseFilter = MouseFilterEnum.Ignore,
        };
        frame.AddChild(seal);
        vfx._sealPiece = seal;

        // 3. Rising mountain-cloud ink wisps
        Texture2D? wispTex = NBlankSpaceCardOverlay.LoadTex(NBlankSpaceCardOverlay.InkWispPath);
        Vector2[] wispStarts =
        [
            washPos + new Vector2(24f, washSize.Y * 0.35f),
            washPos + new Vector2(washSize.X * 0.45f, washSize.Y * 0.15f),
            washPos + new Vector2(washSize.X - 88f, washSize.Y * 0.42f),
        ];
        Vector2[] wispVels =
        [
            new Vector2(-42f, -124f),
            new Vector2(14f, -148f),
            new Vector2(46f, -118f),
        ];
        for (int i = 0; i < vfx._wispPieces.Length; i++)
        {
            var wisp = new TextureRect
            {
                Texture = wispTex,
                ExpandMode = TextureRect.ExpandModeEnum.IgnoreSize,
                StretchMode = TextureRect.StretchModeEnum.KeepAspectCentered,
                Position = wispStarts[i],
                Size = new Vector2(92f, 92f),
                PivotOffset = new Vector2(46f, 46f),
                MouseFilter = MouseFilterEnum.Ignore,
            };
            frame.AddChild(wisp);
            vfx._wispPieces[i] = wisp;
            vfx._wispStarts[i] = wispStarts[i];
            vfx._wispVels[i] = wispVels[i];
        }

        // 4. Delicate cinnabar vermilion embers rising from the chop seal
        Vector2 sealCenter = sealPos + new Vector2(25f, 25f);
        Vector2[] emberVels =
        [
            new Vector2(-34f, -92f),
            new Vector2(28f, -110f),
            new Vector2(-18f, -126f),
            new Vector2(44f, -78f),
        ];
        for (int i = 0; i < vfx._emberPieces.Length; i++)
        {
            float sz = 7f + (i % 2) * 3f;
            Vector2 start = sealCenter + new Vector2((i - 1.5f) * 9f, (i % 2 == 0 ? -5f : 5f));
            var ember = new ColorRect
            {
                Color = new Color(0.84f, 0.22f, 0.16f, 0.92f),
                Position = start,
                Size = new Vector2(sz, sz),
                PivotOffset = new Vector2(sz * 0.5f, sz * 0.5f),
                Rotation = 0.785f,
                MouseFilter = MouseFilterEnum.Ignore,
            };
            frame.AddChild(ember);
            vfx._emberPieces[i] = ember;
            vfx._emberStarts[i] = start;
            vfx._emberVels[i] = emberVels[i];
        }

        vfx.EvaluatePose(0f);
        return vfx;
    }

    public void SetDeterministicProgress(float? progress01)
    {
        _deterministicProgress = progress01.HasValue ? Mathf.Clamp(progress01.Value, 0f, 1f) : null;
        if (_deterministicProgress.HasValue)
        {
            EvaluatePose(_deterministicProgress.Value);
        }
    }

    public override void _Process(double delta)
    {
        if (_deterministicProgress.HasValue)
            return;

        _elapsed += (float)delta;
        float progress = _elapsed / DurationSec;
        if (progress >= 1.0f)
        {
            QueueFree();
            return;
        }

        EvaluatePose(progress);
    }

    private void EvaluatePose(float progress)
    {
        float t = Mathf.Clamp(progress, 0f, 1f);
        float riseEase = 1.0f - MathF.Pow(1.0f - t, 2.1f);
        float washAlpha = 1.0f - Mathf.SmoothStep(0.18f, 0.88f, t);

        if (_washPiece != null && GodotObject.IsInstanceValid(_washPiece))
        {
            float driftX = MathF.Sin(t * MathF.PI * 1.4f) * 12f;
            _washPiece.Position = _washStart + new Vector2(driftX, -94f * riseEase);
            _washPiece.Scale = new Vector2(1.0f + riseEase * 0.16f, 1.0f - riseEase * 0.10f);
            _washPiece.Modulate = new Color(1f, 0.99f, 0.96f, washAlpha);
        }

        if (_sealPiece != null && GodotObject.IsInstanceValid(_sealPiece))
        {
            float sealAlpha = 1.0f - Mathf.SmoothStep(0.28f, 0.92f, t);
            float sc = Mathf.Lerp(1.0f, 0.68f, riseEase);
            _sealPiece.Position = _sealStart + new Vector2(16f * riseEase, -112f * riseEase);
            _sealPiece.Rotation = -0.07f - riseEase * 0.24f;
            _sealPiece.Scale = new Vector2(sc, sc);
            _sealPiece.Modulate = new Color(1f, 0.96f, 0.92f, sealAlpha);
        }

        for (int i = 0; i < _wispPieces.Length; i++)
        {
            Control? wisp = _wispPieces[i];
            if (wisp == null || !GodotObject.IsInstanceValid(wisp))
                continue;

            float wAlpha = Mathf.SmoothStep(0.0f, 0.22f, t) * (1.0f - Mathf.SmoothStep(0.45f, 1.0f, t)) * 0.72f;
            float sc = Mathf.Lerp(0.75f, 1.45f, riseEase);
            float sway = MathF.Sin(t * MathF.Tau * 0.9f + i * 1.6f) * 16f;
            wisp.Position = _wispStarts[i] + new Vector2(_wispVels[i].X * riseEase + sway, _wispVels[i].Y * riseEase);
            wisp.Rotation = (i % 2 == 0 ? 1f : -1f) * t * 1.45f;
            wisp.Scale = new Vector2(sc, sc);
            wisp.Modulate = new Color(0.96f, 0.93f, 0.86f, wAlpha);
        }

        for (int i = 0; i < _emberPieces.Length; i++)
        {
            Control? ember = _emberPieces[i];
            if (ember == null || !GodotObject.IsInstanceValid(ember))
                continue;

            float eAlpha = Mathf.SmoothStep(0.05f, 0.20f, t) * (1.0f - Mathf.SmoothStep(0.48f, 1.0f, t));
            float sc = Mathf.Lerp(1.0f, 0.25f, riseEase);
            float sway = MathF.Cos(t * MathF.Tau * 1.3f + i) * 11f;
            ember.Position = _emberStarts[i] + new Vector2(_emberVels[i].X * riseEase + sway, _emberVels[i].Y * riseEase);
            ember.Rotation = 0.785f + t * (i % 2 == 0 ? 2.4f : -2.4f);
            ember.Scale = new Vector2(sc, sc);
            ember.Modulate = new Color(1f, 1f, 1f, eAlpha);
        }
    }
}
