using System;
using System.Collections.Generic;
using Godot;
using MegaCrit.Sts2.addons.mega_text;
using MegaCrit.Sts2.Core.Helpers;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Nodes.Cards;
using MegaCrit.Sts2.Core.Saves;
using STS2_Things.Afflictions;
using STS2_Things.Config;

namespace STS2_Things.Visuals;

/// <summary>
/// Per-card custom <see cref="RichTextEffect"/> for the crossed-out original number inside a
/// <see cref="ThingsScribbled"/> card description (<c>[things_sc_old slot=0]10[/things_sc_old]</c>).
/// Softly recedes the original digit and captures its exact glyph bounding box in the parent
/// <see cref="RichTextLabel"/>'s local space so <see cref="NScribbleSlashLayer"/> can paint a
/// crisp hand-drawn diagonal brushstroke slash directly over every crossed-out number.
/// </summary>
public partial class RichTextScribbleOld : RichTextEffect
{
    private static readonly Variant SlotKey = Variant.From("slot");
    private static readonly Color DimTextColor = new(0.75f, 0.79f, 0.88f, 0.78f);
    private static readonly Color DimOutlineColor = new(0.08f, 0.11f, 0.22f, 0.76f);

    [Export]
    public string bbcode { get; set; } = "things_sc_old";

    private NScribbleSlashLayer? _layer;

    public RichTextScribbleOld()
    {
    }

    internal void Bind(NScribbleSlashLayer layer) => _layer = layer;

    public override bool _ProcessCustomFX(CharFXTransform charFx)
    {
        if (charFx.Outline)
        {
            charFx.Color = DimOutlineColor;
            return true;
        }

        charFx.Color = DimTextColor;

        if (_layer != null && GodotObject.IsInstanceValid(_layer))
        {
            int slot = 0;
            if (charFx.Env.TryGetValue(SlotKey, out Variant slotVar))
            {
                slot = slotVar.AsInt32();
            }

            _layer.RecordGlyph(slot, charFx);
        }

        return true;
    }
}

/// <summary>
/// Per-card custom <see cref="RichTextEffect"/> for the scribbled replacement number beside a
/// crossed-out digit (<c>[things_sc_new slot=0]6[/things_sc_new]</c>).
/// Renders in vibrant Van Gogh starlight-gold with a deep indigo outline, staggered pop-in
/// synchronized to the diagonal slash swipe, and subtle painted life.
/// </summary>
public partial class RichTextScribbleNew : RichTextEffect
{
    private static readonly Variant SlotKey = Variant.From("slot");
    private static readonly Color GoldCore = new(1.00f, 0.89f, 0.36f, 1.0f);
    private static readonly Color GoldHighlight = new(1.00f, 0.96f, 0.68f, 1.0f);
    private static readonly Color IndigoOutline = new(0.07f, 0.12f, 0.30f, 1.0f);

    [Export]
    public string bbcode { get; set; } = "things_sc_new";

    private NScribbleSlashLayer? _layer;

    public RichTextScribbleNew()
    {
    }

    internal void Bind(NScribbleSlashLayer layer) => _layer = layer;

    public override bool _ProcessCustomFX(CharFXTransform charFx)
    {
        int slot = 0;
        if (charFx.Env.TryGetValue(SlotKey, out Variant slotVar))
        {
            slot = slotVar.AsInt32();
        }

        float t = _layer != null && GodotObject.IsInstanceValid(_layer)
            ? _layer.CurrentTime
            : (float)charFx.ElapsedTime;
        float reveal = _layer != null && GodotObject.IsInstanceValid(_layer)
            ? _layer.GetNewNumberReveal(slot)
            : 1.0f;

        bool allowMotion = Engine.IsEditorHint() || (SaveManager.Instance?.PrefsSave?.TextEffectsEnabled ?? true);
        if (allowMotion)
        {
            float bob = MathF.Sin(t * 2.8f + slot * 1.45f + charFx.RelativeIndex * 0.65f) * 0.85f;
            float popDrop = (1.0f - reveal) * -4.0f;
            charFx.Offset += new Vector2(0.0f, -0.55f + bob + popDrop);
        }

        if (charFx.Outline)
        {
            Color outline = IndigoOutline;
            outline.A *= reveal;
            charFx.Color = outline;
            return true;
        }

        float shimmer = 0.5f + 0.5f * MathF.Sin(t * 3.4f + slot * 1.9f + charFx.RelativeIndex * 0.7f);
        Color fill = GoldCore.Lerp(GoldHighlight, shimmer * 0.38f);
        fill.A *= reveal;
        charFx.Color = fill;
        return true;
    }
}

/// <summary>
/// Lightweight overlay attached directly to a card's <see cref="MegaRichTextLabel"/> description node.
/// Paints crisp hand-drawn Van Gogh vermilion-gold diagonal brushstroke slashes directly over the exact
/// glyph bounding boxes captured by <see cref="RichTextScribbleOld"/>, staying locked to the text at any
/// font size, zoom level, hand-fan rotation, or Inspect Card scale.
/// </summary>
public partial class NScribbleSlashLayer : Control
{
    public const string NodeName = "ThingsScribbleSlashLayer";

    private const float SlashSwipeDelayBase = 0.06f;
    private const float SlashSwipeStagger = 0.08f;
    private const float SlashSwipeDuration = 0.24f;
    private const int BezierSegments = 10;
    private const int StripVertCount = (BezierSegments + 1) * 2;
    private const int MaxGlyphAdvanceCacheEntries = 2048;
    private const int MaxCapHeightCacheEntries = 512;

    private static readonly StringName RichTextLabelThemeType = "RichTextLabel";
    private static readonly Dictionary<(ulong FontRidId, int FontSize, long GlyphIndex), float> GlyphAdvanceCache = new();
    private static readonly Dictionary<(ulong FontInstanceId, int FontSize), float> CapHeightCache = new();
    private static readonly float[] BezierFracs = BuildBezierFracs();
    private static readonly float[] BezierHalfWidthFactors = BuildBezierHalfWidthFactors();
    private static readonly int[] StripIndices = BuildStripIndices();

    private readonly Dictionary<int, Rect2> _pendingBounds = new();
    private readonly Dictionary<int, Rect2> _activeBounds = new();
    private readonly Vector2[] _stripVertsScratch = new Vector2[StripVertCount];
    private readonly Color[] _stripColorsScratch = new Color[StripVertCount];

    private MegaRichTextLabel? _label;
    private NCard? _cardNode;
    private RichTextScribbleOld? _oldEffect;
    private RichTextScribbleNew? _newEffect;

    private ulong _captureFrame = ulong.MaxValue;
    private int _capturedFontSize = 20;
    private float _capturedCapHeight = 14.4f;
    private int _maxRecordedSlot;
    private bool _hasCapturedThisFrame;
    private bool _hasDrawnBounds;
    private bool _settled;
    private bool _active;
    private bool _visibilityHooked;
    private MegaRichTextLabel? _installedEffectsLabel;
    private float _elapsed;
    private float _applyAge = 10f;
    private float? _deterministicTime;
    private float? _deterministicApplyAge;
    private ThingsScribbled? _boundAffliction;

    private static int[] BuildStripIndices()
    {
        var indices = new int[BezierSegments * 6];
        for (int i = 0; i < BezierSegments; i++)
        {
            int v0 = i * 2;
            int v1 = v0 + 1;
            int v2 = v0 + 2;
            int v3 = v0 + 3;
            int k = i * 6;
            indices[k] = v0;
            indices[k + 1] = v2;
            indices[k + 2] = v3;
            indices[k + 3] = v0;
            indices[k + 4] = v3;
            indices[k + 5] = v1;
        }
        return indices;
    }

    private static float[] BuildBezierFracs()
    {
        var arr = new float[BezierSegments + 1];
        for (int i = 0; i <= BezierSegments; i++)
            arr[i] = i / (float)BezierSegments;
        return arr;
    }

    private static float[] BuildBezierHalfWidthFactors()
    {
        var arr = new float[BezierSegments + 1];
        for (int i = 0; i <= BezierSegments; i++)
        {
            float frac = i / (float)BezierSegments;
            float taper = MathF.Sin(frac * MathF.PI);
            arr[i] = (0.34f + 0.66f * MathF.Pow(taper, 0.50f)) * 0.5f;
        }
        return arr;
    }

    public override void _Ready()
    {
        base._Ready();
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
        SyncProcessState();
    }

    public override void _ExitTree()
    {
        if (_visibilityHooked)
        {
            VisibilityChanged -= SyncProcessState;
            _visibilityHooked = false;
        }
        SetProcess(false);
        base._ExitTree();
    }

    private void SyncProcessState()
    {
        if (!GodotObject.IsInstanceValid(this) || IsQueuedForDeletion())
            return;
        bool shouldProcess = _active && !_settled && Visible && IsVisibleInTree();
        SetProcess(shouldProcess);
    }

    internal float CurrentTime => _deterministicTime ?? _elapsed;

    internal RichTextScribbleOld OldEffect => _oldEffect ??= CreateOldEffect();

    internal RichTextScribbleNew NewEffect => _newEffect ??= CreateNewEffect();

    private RichTextScribbleOld CreateOldEffect()
    {
        var fx = new RichTextScribbleOld();
        fx.Bind(this);
        return fx;
    }

    private RichTextScribbleNew CreateNewEffect()
    {
        var fx = new RichTextScribbleNew();
        fx.Bind(this);
        return fx;
    }

    public static NScribbleSlashLayer? GetOrAttach(NCard cardNode, MegaRichTextLabel label)
    {
        if (!GodotObject.IsInstanceValid(label))
            return null;

        NScribbleSlashLayer? existing = label.GetNodeOrNull<NScribbleSlashLayer>(NodeName);
        if (existing != null && GodotObject.IsInstanceValid(existing))
        {
            existing._cardNode = cardNode;
            existing._label = label;
            return existing;
        }

        var layer = new NScribbleSlashLayer
        {
            Name = NodeName,
            MouseFilter = MouseFilterEnum.Ignore,
            ZIndex = 0,
            TopLevel = false,
            ClipContents = false,
            Visible = false,
            _cardNode = cardNode,
            _label = label,
        };
        layer.SetAnchorsPreset(LayoutPreset.FullRect);
        layer.OffsetLeft = 0f;
        layer.OffsetTop = 0f;
        layer.OffsetRight = 0f;
        layer.OffsetBottom = 0f;
        label.AddChild(layer);
        layer.SetProcess(false);
        return layer;
    }

    public void EnsureEffectsInstalled(MegaRichTextLabel label)
    {
        if (!GodotObject.IsInstanceValid(label) || !label.BbcodeEnabled)
            return;

        Godot.Collections.Array existing = label.CustomEffects;
        if (ReferenceEquals(_installedEffectsLabel, label) && existing.Count >= 2)
            return;

        bool hasOld = existing.Contains(OldEffect);
        bool hasNew = existing.Contains(NewEffect);
        if (!hasOld)
            label.InstallEffect(OldEffect);
        if (!hasNew)
            label.InstallEffect(NewEffect);
        _installedEffectsLabel = label;
    }

    public bool AreEffectsInstalled(MegaRichTextLabel label)
    {
        if (!GodotObject.IsInstanceValid(label))
            return false;

        Godot.Collections.Array existing = label.CustomEffects;
        if (ReferenceEquals(_installedEffectsLabel, label) && existing.Count >= 2)
            return true;

        bool installed = existing.Contains(OldEffect) && existing.Contains(NewEffect);
        _installedEffectsLabel = installed ? label : null;
        return installed;
    }

    public void SyncAffliction(ThingsScribbled? affliction)
    {
        if (affliction == null || !affliction.HasAnySlashedNumbers)
        {
            ClearSlashes();
            return;
        }

        bool isNewAffliction = !ReferenceEquals(_boundAffliction, affliction);
        _boundAffliction = affliction;
        _active = true;
        _settled = false;
        Visible = true;
        if (isNewAffliction)
        {
            _applyAge = 0f;
            _hasDrawnBounds = false;
            _maxRecordedSlot = 0;
            _pendingBounds.Clear();
            _activeBounds.Clear();
        }
        SyncProcessState();
        QueueRedraw();
    }

    public void ClearSlashes()
    {
        _boundAffliction = null;
        _active = false;
        _settled = false;
        _captureFrame = ulong.MaxValue;
        _maxRecordedSlot = 0;
        _hasDrawnBounds = false;
        _pendingBounds.Clear();
        _activeBounds.Clear();
        _hasCapturedThisFrame = false;
        Visible = false;
        SetProcess(false);
        QueueRedraw();
    }

    public void SetDeterministicTiming(float? timeSeconds, float? applyAgeSeconds)
    {
        _deterministicTime = timeSeconds;
        _deterministicApplyAge = applyAgeSeconds;
        if (_active)
        {
            _settled = false;
            SyncProcessState();
            QueueRedraw();
        }
    }

    internal float GetSlashProgress(int slot)
    {
        float age = _deterministicApplyAge ?? _applyAge;
        float start = SlashSwipeDelayBase + slot * SlashSwipeStagger;
        float raw = Mathf.Clamp((age - start) / SlashSwipeDuration, 0f, 1f);
        // Smooth cubic ease-out for decisive hand-flick brushstroke feel
        float inv = 1f - raw;
        return 1f - inv * inv * inv;
    }

    internal float GetNewNumberReveal(int slot)
    {
        float age = _deterministicApplyAge ?? _applyAge;
        float start = SlashSwipeDelayBase + slot * SlashSwipeStagger + SlashSwipeDuration * 0.35f;
        float raw = Mathf.Clamp((age - start) / 0.18f, 0f, 1f);
        return raw * raw * (3f - 2f * raw);
    }

    internal void RecordGlyph(int slot, CharFXTransform charFx)
    {
        if (!_active || _label == null || !GodotObject.IsInstanceValid(_label))
            return;

        ulong frame = Engine.GetProcessFrames();
        if (frame != _captureFrame)
        {
            _captureFrame = frame;
            _pendingBounds.Clear();
            _hasCapturedThisFrame = true;
            _maxRecordedSlot = 0;
            _capturedFontSize = GetCurrentFontSize();
            _capturedCapHeight = ResolveCachedCapHeight(_capturedFontSize);
            if (_settled)
            {
                _settled = false;
                if (Visible && IsVisibleInTree())
                    SetProcess(true);
            }
        }

        if (slot > _maxRecordedSlot)
        {
            _maxRecordedSlot = slot;
        }

        Vector2 origin = charFx.Transform.Origin;
        Rect2 glyphRect = MeasureGlyphRect(charFx, origin, _capturedFontSize, _capturedCapHeight);

        if (_pendingBounds.TryGetValue(slot, out Rect2 prev))
        {
            _pendingBounds[slot] = prev.Merge(glyphRect);
        }
        else
        {
            _pendingBounds[slot] = glyphRect;
        }
    }

    private int GetCurrentFontSize()
    {
        if (_label == null || !GodotObject.IsInstanceValid(_label))
            return 20;

        int size = _label.GetThemeFontSize(ThemeConstants.RichTextLabel.NormalFontSize, RichTextLabelThemeType);
        return size > 0 ? size : 20;
    }

    private float ResolveCachedCapHeight(int fontSize)
    {
        if (_label != null && GodotObject.IsInstanceValid(_label))
        {
            Font? themeFont = _label.GetThemeFont(ThemeConstants.RichTextLabel.NormalFont, RichTextLabelThemeType);
            if (themeFont != null && GodotObject.IsInstanceValid(themeFont))
            {
                (ulong, int) key = (themeFont.GetInstanceId(), fontSize);
                if (CapHeightCache.TryGetValue(key, out float cached))
                    return cached;

                float ascent = themeFont.GetAscent(fontSize);
                // Digit cap height sits cleanly at ~74% of logical font ascent above baseline.
                float computed = ascent > 1f ? ascent * 0.74f : fontSize * 0.72f;
                if (CapHeightCache.Count >= MaxCapHeightCacheEntries)
                    CapHeightCache.Clear();
                CapHeightCache[key] = computed;
                return computed;
            }
        }

        return fontSize * 0.72f;
    }

    private static Rect2 MeasureGlyphRect(CharFXTransform charFx, Vector2 origin, int fontSize, float capHeight)
    {
        // Godot MSDF / oversampled fonts return raw atlas pixels from FontGetGlyphSize/Offset
        // (often 2x-2.5x larger than logical layout coordinates). Use logical glyph advance +
        // font ascent so the bounding rect hugs the exact on-screen digit ink at any font size or DPI!
        float advanceX = fontSize * 0.54f;
        Rid fontRid = charFx.Font;
        if (fontRid.IsValid)
        {
            long glyphIndex = (long)charFx.GlyphIndex;
            (ulong, int, long) key = (fontRid.Id, fontSize, glyphIndex);
            if (GlyphAdvanceCache.TryGetValue(key, out float cachedAdv))
            {
                advanceX = cachedAdv;
            }
            else
            {
                try
                {
                    TextServer ts = TextServerManager.GetPrimaryInterface();
                    if (ts != null)
                    {
                        Vector2 adv = ts.FontGetGlyphAdvance(fontRid, fontSize, glyphIndex);
                        if (adv.X > 0.5f)
                        {
                            advanceX = adv.X;
                        }
                        if (GlyphAdvanceCache.Count >= MaxGlyphAdvanceCacheEntries)
                            GlyphAdvanceCache.Clear();
                        GlyphAdvanceCache[key] = advanceX;
                    }
                }
                catch (Exception)
                {
                    // Keep proportional fallback width if font RID is unavailable.
                }
            }
        }

        // Use full logical advance width so multi-digit numbers (10, 12, 13) are crossed end-to-end.
        return new Rect2(origin.X, origin.Y - capHeight, MathF.Max(3f, advanceX), capHeight);
    }

    private static bool BoundsDiffer(Dictionary<int, Rect2> pending, Dictionary<int, Rect2> active)
    {
        if (pending.Count != active.Count)
            return true;

        foreach ((int slot, Rect2 rect) in pending)
        {
            if (!active.TryGetValue(slot, out Rect2 existing) || existing != rect)
                return true;
        }

        return false;
    }

    public override void _Process(double delta)
    {
        if (!_active)
        {
            SetProcess(false);
            return;
        }

        if (!_deterministicTime.HasValue && (!Visible || !IsVisibleInTree()))
        {
            SetProcess(false);
            return;
        }

        if (_cardNode != null && GodotObject.IsInstanceValid(_cardNode))
        {
            CardModel? model = _cardNode.Model;
            if (model == null || model.Affliction is not ThingsScribbled scribble || !scribble.HasAnySlashedNumbers)
            {
                ClearSlashes();
                return;
            }
        }

        float dt = (float)delta;
        if (!_deterministicTime.HasValue)
            _elapsed += dt;
        if (!_deterministicApplyAge.HasValue && _applyAge < 10f)
            _applyAge += dt;

        bool boundsChanged = false;
        if (_hasCapturedThisFrame)
        {
            if (BoundsDiffer(_pendingBounds, _activeBounds))
            {
                _activeBounds.Clear();
                foreach ((int slot, Rect2 rect) in _pendingBounds)
                {
                    _activeBounds[slot] = rect;
                }
                boundsChanged = true;
            }
            _hasCapturedThisFrame = false;
        }

        float applyEnd = MathF.Max(1.0f, SlashSwipeDelayBase + _maxRecordedSlot * SlashSwipeStagger + SlashSwipeDuration + 0.08f);
        bool isAnimatingApply = (_deterministicApplyAge ?? _applyAge) < applyEnd;

        if (boundsChanged || !_hasDrawnBounds || isAnimatingApply)
        {
            QueueRedraw();
            return;
        }

        // Swipe-in animation & glyph bounds are settled: stop per-frame redraws until text layout
        // or deterministic time/apply-age changes (RecordGlyph / SetDeterministicTime wake _Process).
        _settled = true;
        SetProcess(false);
    }

    public override void _Draw()
    {
        if (!_active)
            return;

        // Prefer the freshest bounds captured during the parent RichTextLabel's draw pass on this very frame!
        Dictionary<int, Rect2> source = _pendingBounds.Count > 0 ? _pendingBounds : _activeBounds;
        if (source.Count == 0)
            return;

        _hasDrawnBounds = true;
        float t = CurrentTime;
        foreach ((int slot, Rect2 rect) in source)
        {
            float progress = GetSlashProgress(slot);
            if (progress <= 0.01f)
                continue;

            DrawPainterlyDiagonalSlash(rect, slot, progress, t);
        }
    }

    private void DrawPainterlyDiagonalSlash(Rect2 digitRect, int slot, float progress, float t)
    {
        float padLeft = Mathf.Clamp(digitRect.Size.X * 0.20f, 2.8f, 5.0f);
        float padRight = Mathf.Clamp(digitRect.Size.X * 0.28f, 4.2f, 7.2f);
        float padY = Mathf.Clamp(digitRect.Size.Y * 0.22f, 2.4f, 4.2f);

        // Bold painterly diagonal slash sweeping bottom-left -> top-right across ALL digits in the span
        Vector2 p0 = new(digitRect.Position.X - padLeft, digitRect.End.Y + padY * 0.45f);
        Vector2 p2 = new(digitRect.End.X + padRight, digitRect.Position.Y - padY * 0.90f);

        // Subtle organic upward brushstroke bow so it looks hand-painted rather than CAD-straight
        Vector2 chord = p2 - p0;
        float len = chord.Length();
        if (len < 2f)
            return;
        Vector2 dir = chord / len;
        Vector2 perp = new(-dir.Y, dir.X);
        float arch = Mathf.Clamp(len * 0.08f, 1.0f, 2.4f) * (slot % 2 == 0 ? 1f : -0.75f);
        Vector2 p1 = (p0 + p2) * 0.5f + perp * arch;

        float breath = 0.5f + 0.5f * MathF.Sin(t * 3.1f + slot * 2.1f);
        float baseWidth = Mathf.Clamp(digitRect.Size.Y * 0.27f, 3.1f, 4.5f);

        // 1. Deep Prussian-indigo painted outline / shadow for crisp figure-ground contrast
        DrawTaperedBezierStroke(
            p0 + new Vector2(0.75f, 0.95f),
            p1 + new Vector2(0.75f, 0.95f),
            p2 + new Vector2(0.75f, 0.95f),
            progress,
            widthScale: baseWidth * 1.58f,
            startColor: new Color(0.05f, 0.09f, 0.24f, 0.92f),
            endColor: new Color(0.05f, 0.09f, 0.24f, 0.88f));

        // 2. Vivid Van Gogh vermilion-crimson to warm ochre-orange oil brushstroke core
        Color coreStart = new(0.95f, 0.24f, 0.18f, 0.98f);
        Color coreEnd = new Color(1.00f, 0.52f, 0.18f, 0.98f).Lerp(new Color(1.00f, 0.72f, 0.28f, 0.98f), breath * 0.45f);
        DrawTaperedBezierStroke(
            p0,
            p1,
            p2,
            progress,
            widthScale: baseWidth * 1.02f,
            startColor: coreStart,
            endColor: coreEnd);

        // 3. Luminous wet-gouache highlight ridge along upper brushstroke edge
        Vector2 ridgeOffset = perp * (baseWidth * 0.22f);
        DrawTaperedBezierStroke(
            p0 + ridgeOffset,
            p1 + ridgeOffset,
            p2 + ridgeOffset,
            progress,
            widthScale: baseWidth * 0.36f,
            startColor: new Color(1.00f, 0.84f, 0.52f, 0.58f + breath * 0.22f),
            endColor: new Color(1.00f, 0.96f, 0.74f, 0.76f + breath * 0.20f));

        // 4. Wet-gold leading brush-tip spark while actively swiping across the digit
        if (progress > 0.04f && progress < 0.98f)
        {
            Vector2 tip = EvalQuad(p0, p1, p2, progress);
            float sparkAlpha = Mathf.Sin(progress * MathF.PI);
            DrawCircle(tip, baseWidth * 1.45f, new Color(1.00f, 0.86f, 0.36f, sparkAlpha * 0.42f));
            DrawCircle(tip, baseWidth * 0.68f, new Color(1.00f, 0.98f, 0.84f, sparkAlpha * 0.95f));
        }
    }

    private void DrawTaperedBezierStroke(
        Vector2 p0,
        Vector2 p1,
        Vector2 p2,
        float maxT,
        float widthScale,
        Color startColor,
        Color endColor)
    {
        for (int i = 0; i <= BezierSegments; i++)
        {
            float frac = BezierFracs[i];
            float u = frac * maxT;
            Vector2 pt = EvalQuad(p0, p1, p2, u);
            Vector2 tan = EvalQuadTangent(p0, p1, p2, u);
            float tanLen = tan.Length();
            Vector2 normal = tanLen > 0.001f ? new Vector2(-tan.Y / tanLen, tan.X / tanLen) : Vector2.Up;

            // Painterly tapered bristle profile: crisp decisive entry, rich belly, sharp flicked tip
            float halfW = widthScale * BezierHalfWidthFactors[i];
            int idx = i * 2;
            Color segColor = startColor.Lerp(endColor, frac);

            _stripVertsScratch[idx] = pt + normal * halfW;
            _stripVertsScratch[idx + 1] = pt - normal * halfW;
            _stripColorsScratch[idx] = segColor;
            _stripColorsScratch[idx + 1] = segColor;
        }

        RenderingServer.CanvasItemAddTriangleArray(
            GetCanvasItem(),
            StripIndices,
            _stripVertsScratch,
            _stripColorsScratch,
            ReadOnlySpan<Vector2>.Empty,
            ReadOnlySpan<int>.Empty,
            ReadOnlySpan<float>.Empty,
            default,
            -1);

        float tipRadius = MathF.Max(0.75f, widthScale * 0.17f);
        DrawCircle(p0, tipRadius, startColor);
        DrawCircle(EvalQuad(p0, p1, p2, maxT), tipRadius, endColor);
    }

    private static Vector2 EvalQuad(Vector2 p0, Vector2 p1, Vector2 p2, float t)
    {
        float inv = 1f - t;
        return inv * inv * p0 + 2f * inv * t * p1 + t * t * p2;
    }

    private static Vector2 EvalQuadTangent(Vector2 p0, Vector2 p1, Vector2 p2, float t)
    {
        return 2f * (1f - t) * (p1 - p0) + 2f * t * (p2 - p1);
    }
}
