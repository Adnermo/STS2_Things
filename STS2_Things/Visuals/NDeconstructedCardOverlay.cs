using System;
using System.Collections.Generic;
using Godot;
using MegaCrit.Sts2.addons.mega_text;
using MegaCrit.Sts2.Core.Assets;
using MegaCrit.Sts2.Core.Localization;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Nodes.Cards;
using MegaCrit.Sts2.Core.Nodes.Rooms;
using STS2_Things.Afflictions;

namespace STS2_Things.Visuals;

/// <summary>
/// Living 8 FPS Picasso Synthetic Cubism split-card overlay for <see cref="ThingsDeconstructed"/> ("解构").
///   - <see cref="DeconstructedFragmentKind.Portrait"/> (卡面片): preserves the original artwork while covering
///     the emptied description box with a fractured Cubist blank canvas (<c>deconstructed_desc_void.png</c>)
///     and a crisp compact badge.
///   - <see cref="DeconstructedFragmentKind.Description"/> (描述片): preserves the original description text
///     (including native Retain!) while covering the emptied portrait window with a fractured Cubist blank
///     easel (<c>deconstructed_portrait_void.png</c>) and a crisp compact badge.
///   - Stamps an isometric Cubist golden-ivory cost block (<c>deconstructed_cost_badge.png</c>) over the
///     energy orb showing <c>1</c>, plus a terracotta/cadmium/cobalt corner shard &amp; hovering Cubist motes.
/// </summary>
[GlobalClass]
public partial class NDeconstructedCardOverlay : Control
{
    public const string EffectScenePath = "res://scenes/vfx/ui/card/deconstructed/deconstructed_card_effect.tscn";
    public const string DescVoidPath = "res://images/vfx/ui/card/deconstructed/deconstructed_desc_void.png";
    public const string PortraitVoidPath = "res://images/vfx/ui/card/deconstructed/deconstructed_portrait_void.png";
    public const string CostBadgePath = "res://images/vfx/ui/card/deconstructed/deconstructed_cost_badge.png";
    public const string CornerShardPath = "res://images/vfx/ui/card/deconstructed/deconstructed_corner_shard.png";

    private const float CubismFps = 8.0f;
    private const float SnapInDurationSec = 0.28f;

    private static readonly Dictionary<string, Texture2D?> TexCache = new(StringComparer.Ordinal);
    private static string? s_cachedBadgeLang;
    private static string? s_cachedPortraitBadgeText;
    private static string? s_cachedDescriptionBadgeText;

    private Control? _effectRoot;
    private Control? _foregroundHost;
    private Control? _descVoidRoot;
    private Label? _descVoidBadge;
    private Control? _portraitVoidRoot;
    private Label? _portraitVoidBadge;
    private Control? _costBadgeRoot;
    private Label? _costLabel;
    private Control? _cornerShard;
    private Control? _moteTopLeft;
    private Control? _moteBottomRight;

    private Vector2 _descBasePos = new(6f, 236f);
    private Vector2 _descBaseSize = new(288f, 158f);
    private Vector2 _portraitBasePos = new(22f, 64f);
    private Vector2 _portraitBaseSize = new(256f, 196f);
    private Vector2 _costBasePos = new(-26f, -26f);
    private Vector2 _cornerBasePos = new(222f, -12f);
    private Vector2 _moteTopLeftBase = new(-9f, 140f);
    private Vector2 _moteBottomRightBase = new(253f, 356f);

    private DeconstructedFragmentKind _fragmentKind = DeconstructedFragmentKind.Portrait;
    private float _phaseOffset;
    private float _elapsed;
    private float _snapTimer;
    private float _lastQt = float.NaN;
    private bool _lastSnapComplete;
    private bool _visibilityHooked;
    private bool _foregroundMountQueued;
    private float? _deterministicTime;
    private float? _deterministicSnapTime;
    private bool _hasCostBadge = true;
    private string _cachedCostText = "1";
    private NCard? _boundCard;
    private CanvasItem? _boundDescLabel;
    private CanvasItem? _boundPortrait;
    private CanvasItem? _boundAncientPortrait;
    private bool _hasSyncedState;
    private DeconstructedFragmentKind _syncedFragmentKind = (DeconstructedFragmentKind)(-1);
    private string? _syncedBadgeText;
    private Font? _syncedNativeFont;
    private Font? _syncedEnergyFont;
    private Vector2 _syncedDescGlobalPos = new(float.NaN, float.NaN);
    private Vector2 _syncedDescSize = new(float.NaN, float.NaN);
    private CanvasItem? _syncedPortraitNode;
    private Vector2 _syncedPortraitGlobalPos = new(float.NaN, float.NaN);
    private Vector2 _syncedPortraitSize = new(float.NaN, float.NaN);
    private bool _syncedShowCost;
    private string? _syncedCostText;
    private Vector2 _syncedEnergyGlobalPos = new(float.NaN, float.NaN);
    private Vector2 _syncedEnergySize = new(float.NaN, float.NaN);

    internal bool IsHidingDescription => Visible && _fragmentKind == DeconstructedFragmentKind.Portrait;
    internal bool IsHidingPortrait => Visible && _fragmentKind != DeconstructedFragmentKind.Portrait;

    public override void _Ready()
    {
        MouseFilter = MouseFilterEnum.Ignore;
        _phaseOffset = ((GetInstanceId() * 2654435761UL) % 10000UL) / 10000.0f * MathF.Tau;

        _effectRoot = GetNodeOrNull<Control>("DeconstructedEffect");
        if (_effectRoot == null)
            return;

        _descVoidRoot = _effectRoot.GetNodeOrNull<Control>("DescVoidRoot");
        _descVoidBadge = _effectRoot.GetNodeOrNull<Label>("DescVoidRoot/VoidBadge");
        _portraitVoidRoot = _effectRoot.GetNodeOrNull<Control>("PortraitVoidRoot");
        _portraitVoidBadge = _effectRoot.GetNodeOrNull<Label>("PortraitVoidRoot/VoidBadge");
        _costBadgeRoot = _effectRoot.GetNodeOrNull<Control>("CostBadgeRoot");
        _costLabel = _effectRoot.GetNodeOrNull<Label>("CostBadgeRoot/CostText");
        _cornerShard = _effectRoot.GetNodeOrNull<Control>("CornerShard");
        _moteTopLeft = _effectRoot.GetNodeOrNull<Control>("FloatingShards/MoteTopLeft");
        _moteBottomRight = _effectRoot.GetNodeOrNull<Control>("FloatingShards/MoteBottomRight");

        if (_descVoidRoot != null)
        {
            _descBasePos = _descVoidRoot.Position;
            _descBaseSize = _descVoidRoot.Size;
        }

        if (_portraitVoidRoot != null)
        {
            _portraitBasePos = _portraitVoidRoot.Position;
            _portraitBaseSize = _portraitVoidRoot.Size;
        }

        if (_costBadgeRoot != null) _costBasePos = _costBadgeRoot.Position;
        if (_cornerShard != null) _cornerBasePos = _cornerShard.Position;
        if (_moteTopLeft != null) _moteTopLeftBase = _moteTopLeft.Position;
        if (_moteBottomRight != null) _moteBottomRightBase = _moteBottomRight.Position;

        EnsureForegroundHostMounted(allowImmediateMount: false);
        _snapTimer = 0f;
        ApplyCubismPose(0f, snapElapsed: 0f, force: true);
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
        EnsureForegroundHostMounted(allowImmediateMount: false);
        SyncProcessState();
        if (!Visible)
            return;

        if (_fragmentKind == DeconstructedFragmentKind.Portrait)
        {
            if (_boundDescLabel != null && GodotObject.IsInstanceValid(_boundDescLabel))
                _boundDescLabel.Modulate = new Color(1f, 1f, 1f, 0f);
        }
        else
        {
            if (_boundPortrait != null && GodotObject.IsInstanceValid(_boundPortrait))
                _boundPortrait.Modulate = new Color(1f, 1f, 1f, 0f);
            if (_boundAncientPortrait != null && GodotObject.IsInstanceValid(_boundAncientPortrait))
                _boundAncientPortrait.Modulate = new Color(1f, 1f, 1f, 0f);
        }
    }

    public override void _ExitTree()
    {
        _foregroundMountQueued = false;
        if (_visibilityHooked)
        {
            VisibilityChanged -= SyncProcessState;
            _visibilityHooked = false;
        }
        SetProcess(false);

        Control? fgHost = _foregroundHost;
        NCollagedCardOverlay.InvalidateForegroundHostCache(fgHost);
        if (fgHost != null && GodotObject.IsInstanceValid(fgHost))
        {
            fgHost.Visible = false;
        }

        NDeconstructedCardOverlay overlay = this;
        NCard? cardNode = _boundCard;
        CanvasItem? boundDescLabel = _boundDescLabel;
        CanvasItem? boundPortrait = _boundPortrait;
        CanvasItem? boundAncientPortrait = _boundAncientPortrait;
        if (boundDescLabel == null && boundPortrait == null && boundAncientPortrait == null && fgHost == null)
            return;

        Callable.From(() =>
        {
            if (GodotObject.IsInstanceValid(overlay) && !overlay.IsQueuedForDeletion() && overlay.IsInsideTree())
                return;

            if (fgHost != null && GodotObject.IsInstanceValid(fgHost) && !fgHost.IsQueuedForDeletion())
            {
                fgHost.GetParent()?.RemoveChild(fgHost);
                fgHost.QueueFree();
            }

            if (boundDescLabel != null && GodotObject.IsInstanceValid(boundDescLabel) &&
                !NCollagedCardOverlay.HasOtherOverlayHidingDescription(cardNode, overlay))
            {
                boundDescLabel.Modulate = Colors.White;
            }

            if (!HasOtherOverlayHidingPortrait(cardNode, overlay))
            {
                if (boundPortrait != null && GodotObject.IsInstanceValid(boundPortrait))
                    boundPortrait.Modulate = Colors.White;
                if (boundAncientPortrait != null && GodotObject.IsInstanceValid(boundAncientPortrait))
                    boundAncientPortrait.Modulate = Colors.White;
            }

            if (GodotObject.IsInstanceValid(overlay))
            {
                if (ReferenceEquals(overlay._foregroundHost, fgHost))
                    overlay._foregroundHost = null;
                if (ReferenceEquals(overlay._boundDescLabel, boundDescLabel))
                    overlay._boundDescLabel = null;
                if (ReferenceEquals(overlay._boundPortrait, boundPortrait))
                    overlay._boundPortrait = null;
                if (ReferenceEquals(overlay._boundAncientPortrait, boundAncientPortrait))
                    overlay._boundAncientPortrait = null;
                if (ReferenceEquals(overlay._boundCard, cardNode))
                    overlay._boundCard = null;
            }
        }).CallDeferred();
    }

    private void EnsureForegroundHostMounted(NCard? explicitCard = null, bool allowImmediateMount = true)
    {
        if (_effectRoot == null || !GodotObject.IsInstanceValid(_effectRoot))
            return;

        if (!NCollagedCardOverlay.TryEnsureCardForegroundHost(
                this,
                _effectRoot,
                ref _foregroundHost,
                "ThingsDeconstructedFgHost",
                explicitCard ?? _boundCard,
                allowImmediateMount,
                _cornerShard,
                _costBadgeRoot))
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

    private static bool HasOtherOverlayHidingPortrait(NCard? cardNode, Node excludingOverlay)
    {
        if (cardNode == null || !GodotObject.IsInstanceValid(cardNode) || !cardNode.IsInsideTree())
            return false;

        Node? overlayContainer = cardNode.OverlayContainer;
        if (overlayContainer == null || !GodotObject.IsInstanceValid(overlayContainer))
            return false;

        int childCount = overlayContainer.GetChildCount();
        for (int i = 0; i < childCount; i++)
        {
            Node child = overlayContainer.GetChild(i);
            if (ReferenceEquals(child, excludingOverlay) || !GodotObject.IsInstanceValid(child) || !child.IsInsideTree())
                continue;

            if (child is NDeconstructedCardOverlay deconstructed && deconstructed.IsHidingPortrait)
                return true;
        }

        return false;
    }

    public void RestoreBoundCardVisuals()
    {
        if (_boundDescLabel != null && GodotObject.IsInstanceValid(_boundDescLabel))
            _boundDescLabel.Modulate = Colors.White;
        if (_boundPortrait != null && GodotObject.IsInstanceValid(_boundPortrait))
            _boundPortrait.Modulate = Colors.White;
        if (_boundAncientPortrait != null && GodotObject.IsInstanceValid(_boundAncientPortrait))
            _boundAncientPortrait.Modulate = Colors.White;

        _boundCard = null;
        _boundDescLabel = null;
        _boundPortrait = null;
        _boundAncientPortrait = null;
    }

    private void SyncProcessState()
    {
        if (!GodotObject.IsInstanceValid(this) || IsQueuedForDeletion())
            return;
        NCollagedCardOverlay.SyncCardForegroundHostState(this, _effectRoot, _foregroundHost);
        SetProcess(Visible && !_deterministicTime.HasValue && IsVisibleInTree());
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
            _snapTimer = MathF.Min(SnapInDurationSec, _snapTimer + dt);
        }

        float t = _deterministicTime ?? _elapsed;
        float snapT = _deterministicSnapTime ?? (_deterministicTime.HasValue ? SnapInDurationSec : _snapTimer);
        ApplyCubismPose(t, snapT, force: false);
    }

    public void SetDeterministicTime(float? timeSeconds, float? snapElapsed = null)
    {
        _deterministicTime = timeSeconds;
        _deterministicSnapTime = snapElapsed;
        SyncProcessState();
        ApplyCubismPose(timeSeconds ?? _elapsed, snapElapsed ?? SnapInDurationSec, force: true);
    }

    private static string ResolveCachedBadgeText(ThingsDeconstructed deconstructed)
    {
        string? lang = LocManager.Instance?.Language;
        if (!string.Equals(lang, s_cachedBadgeLang, StringComparison.Ordinal))
        {
            s_cachedBadgeLang = lang;
            s_cachedPortraitBadgeText = null;
            s_cachedDescriptionBadgeText = null;
        }

        if (deconstructed.FragmentKind == DeconstructedFragmentKind.Portrait)
        {
            return s_cachedPortraitBadgeText ??= deconstructed.GetBadgeText();
        }

        return s_cachedDescriptionBadgeText ??= deconstructed.GetBadgeText();
    }

    public void SyncFromCard(
        NCard cardNode,
        CardModel card,
        ThingsDeconstructed deconstructed,
        MegaRichTextLabel? nativeDescLabel,
        TextureRect? nativePortrait,
        TextureRect? nativeAncientPortrait,
        TextureRect? nativeEnergyIcon,
        MegaLabel? nativeEnergyLabel)
    {
        bool boundCardChanged = !ReferenceEquals(_boundCard, cardNode) || !ReferenceEquals(_boundDescLabel, nativeDescLabel);
        _fragmentKind = deconstructed.FragmentKind;
        _boundCard = cardNode;
        _boundDescLabel = nativeDescLabel;
        _boundPortrait = nativePortrait;
        _boundAncientPortrait = nativeAncientPortrait;
        EnsureForegroundHostMounted(cardNode);

        bool isPortraitHalf = _fragmentKind == DeconstructedFragmentKind.Portrait;
        bool fragmentChanged = !_hasSyncedState || _syncedFragmentKind != _fragmentKind;
        _syncedFragmentKind = _fragmentKind;
        string badgeText = ResolveCachedBadgeText(deconstructed);

        Font? nativeFont = nativeDescLabel != null && GodotObject.IsInstanceValid(nativeDescLabel)
            ? nativeDescLabel.GetThemeFont("bold_font") ?? nativeDescLabel.GetThemeFont("normal_font")
            : null;
        bool fontChanged = nativeFont != null && !ReferenceEquals(_syncedNativeFont, nativeFont);
        bool badgeChanged = !_hasSyncedState || !string.Equals(_syncedBadgeText, badgeText, StringComparison.Ordinal);
        if (fontChanged)
            _syncedNativeFont = nativeFont;
        _syncedBadgeText = badgeText;

        // 1. Portrait Half: show Cubist blank canvas over Description box; hide Description text
        if (_descVoidRoot != null && GodotObject.IsInstanceValid(_descVoidRoot))
        {
            if (fragmentChanged || _descVoidRoot.Visible != isPortraitHalf)
                _descVoidRoot.Visible = isPortraitHalf;

            if (isPortraitHalf &&
                _effectRoot != null &&
                nativeDescLabel != null &&
                GodotObject.IsInstanceValid(nativeDescLabel) &&
                nativeDescLabel.Size.X > 40f &&
                nativeDescLabel.Size.Y > 30f &&
                _effectRoot.IsInsideTree() &&
                nativeDescLabel.IsInsideTree())
            {
                Vector2 globalPos = nativeDescLabel.GlobalPosition;
                Vector2 labelSize = nativeDescLabel.Size;
                if (fragmentChanged || boundCardChanged || globalPos != _syncedDescGlobalPos || labelSize != _syncedDescSize)
                {
                    _syncedDescGlobalPos = globalPos;
                    _syncedDescSize = labelSize;
                    Vector2 localTopLeft = _effectRoot.GetGlobalTransform().AffineInverse() * globalPos;
                    Vector2 pad = new(24f, 18f);
                    Vector2 targetSize = new(
                        Mathf.Clamp(labelSize.X + pad.X * 2f, 272f, 300f),
                        Mathf.Clamp(labelSize.Y + pad.Y * 2f, 134f, 178f));
                    Vector2 center = localTopLeft + labelSize * 0.5f;
                    _descBaseSize = targetSize;
                    _descBasePos = center - targetSize * 0.5f;
                    _descVoidRoot.Size = _descBaseSize;
                    _descVoidRoot.PivotOffset = _descBaseSize * 0.5f;
                }
            }
        }

        if (_descVoidBadge != null && GodotObject.IsInstanceValid(_descVoidBadge))
        {
            if (fontChanged)
                _descVoidBadge.AddThemeFontOverride("font", nativeFont!);
            if (badgeChanged)
                _descVoidBadge.Text = badgeText;
        }

        // 2. Description Half: show Cubist blank easel over Portrait window; hide Portrait artwork
        if (_portraitVoidRoot != null && GodotObject.IsInstanceValid(_portraitVoidRoot))
        {
            bool showPortraitVoid = !isPortraitHalf;
            if (fragmentChanged || _portraitVoidRoot.Visible != showPortraitVoid)
                _portraitVoidRoot.Visible = showPortraitVoid;

            if (showPortraitVoid && _effectRoot != null && _effectRoot.IsInsideTree())
            {
                TextureRect? livePortrait = nativePortrait != null &&
                    GodotObject.IsInstanceValid(nativePortrait) &&
                    nativePortrait.Visible &&
                    nativePortrait.Size.X > 40f &&
                    nativePortrait.Size.Y > 40f &&
                    nativePortrait.IsInsideTree()
                        ? nativePortrait
                        : (nativeAncientPortrait != null &&
                           GodotObject.IsInstanceValid(nativeAncientPortrait) &&
                           nativeAncientPortrait.Visible &&
                           nativeAncientPortrait.Size.X > 40f &&
                           nativeAncientPortrait.IsInsideTree()
                            ? nativeAncientPortrait
                            : null);

                if (livePortrait != null)
                {
                    Vector2 portraitPos = livePortrait.GlobalPosition;
                    Vector2 portraitSize = livePortrait.Size;
                    if (fragmentChanged ||
                        !ReferenceEquals(_syncedPortraitNode, livePortrait) ||
                        portraitPos != _syncedPortraitGlobalPos ||
                        portraitSize != _syncedPortraitSize)
                    {
                        _syncedPortraitNode = livePortrait;
                        _syncedPortraitGlobalPos = portraitPos;
                        _syncedPortraitSize = portraitSize;
                        Vector2 localTopLeft = _effectRoot.GetGlobalTransform().AffineInverse() * portraitPos;
                        // Keep the dark Cubist easel cleanly framed INSIDE the portrait window so neither the
                        // top title banner nor the bottom card-type plaque is ever overlapped!
                        float rawH = livePortrait == nativeAncientPortrait
                            ? Mathf.Min(portraitSize.Y * 0.46f, 168f)
                            : portraitSize.Y;
                        Vector2 targetSize = new(
                            Mathf.Clamp(portraitSize.X - 6f, 224f, 250f),
                            Mathf.Clamp(rawH - 28f, 134f, 152f));
                        Vector2 center = localTopLeft + new Vector2(portraitSize.X * 0.5f, rawH * 0.5f + 4f);
                        _portraitBaseSize = targetSize;
                        _portraitBasePos = center - targetSize * 0.5f;
                        _portraitVoidRoot.Size = _portraitBaseSize;
                        _portraitVoidRoot.PivotOffset = _portraitBaseSize * 0.5f;
                    }
                }
            }
        }

        if (_portraitVoidBadge != null && GodotObject.IsInstanceValid(_portraitVoidBadge))
        {
            if (fontChanged)
                _portraitVoidBadge.AddThemeFontOverride("font", nativeFont!);
            if (badgeChanged)
                _portraitVoidBadge.Text = badgeText;
        }

        // 3. Isometric Cubist Energy Cost block ("1") aligned directly over %EnergyIcon
        string costText = deconstructed.GetDisplayCostText(card);
        bool showCost = !string.IsNullOrEmpty(costText) &&
                        (nativeEnergyIcon == null || !GodotObject.IsInstanceValid(nativeEnergyIcon) || nativeEnergyIcon.Visible);
        _hasCostBadge = showCost;
        _cachedCostText = costText;

        if (_costBadgeRoot != null && GodotObject.IsInstanceValid(_costBadgeRoot))
        {
            if (!_hasSyncedState || _syncedShowCost != showCost || _costBadgeRoot.Visible != showCost)
            {
                _syncedShowCost = showCost;
                _costBadgeRoot.Visible = showCost;
            }

            if (showCost &&
                _effectRoot != null &&
                nativeEnergyIcon != null &&
                GodotObject.IsInstanceValid(nativeEnergyIcon) &&
                nativeEnergyIcon.Size.X > 12f &&
                _effectRoot.IsInsideTree() &&
                nativeEnergyIcon.IsInsideTree())
            {
                Vector2 iconPos = nativeEnergyIcon.GlobalPosition;
                Vector2 iconSize = nativeEnergyIcon.Size;
                if (!_hasSyncedState || boundCardChanged || iconPos != _syncedEnergyGlobalPos || iconSize != _syncedEnergySize)
                {
                    _syncedEnergyGlobalPos = iconPos;
                    _syncedEnergySize = iconSize;
                    Vector2 iconLocalTopLeft = _effectRoot.GetGlobalTransform().AffineInverse() * iconPos;
                    Vector2 iconCenter = iconLocalTopLeft + iconSize * 0.5f;
                    _costBasePos = iconCenter - _costBadgeRoot.Size * 0.5f;
                }
            }
        }

        if (_costLabel != null && GodotObject.IsInstanceValid(_costLabel))
        {
            if (nativeEnergyLabel != null && GodotObject.IsInstanceValid(nativeEnergyLabel))
            {
                Font? energyFont = nativeEnergyLabel.GetThemeFont("font");
                if (energyFont != null && !ReferenceEquals(_syncedEnergyFont, energyFont))
                {
                    _syncedEnergyFont = energyFont;
                    _costLabel.AddThemeFontOverride("font", energyFont);
                }
            }

            if (!_hasSyncedState || !string.Equals(_syncedCostText, costText, StringComparison.Ordinal))
            {
                _syncedCostText = costText;
                _costLabel.Text = costText;
            }
        }

        _hasSyncedState = true;
        SyncProcessState();
        ApplyCubismPose(_deterministicTime ?? _elapsed, _deterministicTime.HasValue ? SnapInDurationSec : _snapTimer, force: true);
    }

    private void ApplyCubismPose(float t, float snapElapsed, bool force)
    {
        float qt = MathF.Floor((t + _phaseOffset) * CubismFps) / CubismFps;
        bool snapComplete = snapElapsed >= SnapInDurationSec;
        if (!force && snapComplete && _lastSnapComplete && qt == _lastQt)
            return;

        _lastQt = qt;
        _lastSnapComplete = snapComplete;
        float snap = Mathf.Clamp(snapElapsed / 0.18f, 0f, 1f);
        float snapScale = snap < 0.55f
            ? Mathf.Lerp(1.24f, 0.96f, snap / 0.55f)
            : Mathf.Lerp(0.96f, 1.0f, (snap - 0.55f) / 0.45f);

        if (_descVoidRoot != null && GodotObject.IsInstanceValid(_descVoidRoot) && _descVoidRoot.Visible)
        {
            float stepRot = MathF.Sin(qt * 3.4f) * 0.014f;
            float stepY = MathF.Cos(qt * 2.8f) * 1.2f - (1f - snap) * 14f;
            _descVoidRoot.Position = _descBasePos + new Vector2(0f, stepY);
            _descVoidRoot.Rotation = -0.018f + stepRot;
            _descVoidRoot.Scale = new Vector2(snapScale, snapScale);
        }

        if (_portraitVoidRoot != null && GodotObject.IsInstanceValid(_portraitVoidRoot) && _portraitVoidRoot.Visible)
        {
            float stepRot = MathF.Cos(qt * 3.2f) * 0.014f;
            float stepY = MathF.Sin(qt * 2.6f) * 1.2f + (1f - snap) * 12f;
            _portraitVoidRoot.Position = _portraitBasePos + new Vector2(0f, stepY);
            _portraitVoidRoot.Rotation = 0.016f + stepRot;
            _portraitVoidRoot.Scale = new Vector2(snapScale, snapScale);
        }

        if (_costBadgeRoot != null && GodotObject.IsInstanceValid(_costBadgeRoot) && _hasCostBadge)
        {
            float rot = MathF.Sin(qt * 4.0f + 1.1f) * 0.032f;
            float bob = MathF.Cos(qt * 3.1f) * 1.4f - (1f - snap) * 12f;
            _costBadgeRoot.Position = _costBasePos + new Vector2(0f, bob);
            _costBadgeRoot.Rotation = rot;
            _costBadgeRoot.Scale = new Vector2(snapScale, snapScale);
        }

        if (_cornerShard != null && GodotObject.IsInstanceValid(_cornerShard))
        {
            _cornerShard.Position = _cornerBasePos + new Vector2(MathF.Sin(qt * 2.8f) * 1.4f, MathF.Cos(qt * 2.8f) * 1.4f);
            _cornerShard.Rotation = MathF.Sin(qt * 3.5f) * 0.042f;
        }

        if (_moteTopLeft != null && GodotObject.IsInstanceValid(_moteTopLeft))
        {
            _moteTopLeft.Position = _moteTopLeftBase + new Vector2(MathF.Cos(qt * 2.6f) * 6f, MathF.Sin(qt * 3.2f) * 8f);
            _moteTopLeft.Rotation = -0.22f + MathF.Sin(qt * 3.8f) * 0.24f;
        }

        if (_moteBottomRight != null && GodotObject.IsInstanceValid(_moteBottomRight))
        {
            _moteBottomRight.Position = _moteBottomRightBase + new Vector2(MathF.Sin(qt * 3.0f + 1.2f) * 7f, MathF.Cos(qt * 2.5f) * 6f);
            _moteBottomRight.Rotation = 0.24f + MathF.Cos(qt * 3.4f) * 0.24f;
        }
    }

    private static Control? ResolveDetachedVfxHost()
    {
        Control? combatUi = NCombatRoom.Instance?.Ui;
        if (combatUi != null && GodotObject.IsInstanceValid(combatUi) && combatUi.IsInsideTree())
            return combatUi;

        Control? fallbackVfx = NCombatRoom.Instance?.CombatVfxContainer;
        return fallbackVfx != null && GodotObject.IsInstanceValid(fallbackVfx) && fallbackVfx.IsInsideTree()
            ? fallbackVfx
            : null;
    }

    public static void PlaySplitCardVfx(Vector2? globalPos)
    {
        Control? container = ResolveDetachedVfxHost();
        if (container == null)
            return;

        Vector2 spawnGlobal = globalPos ?? container.GetGlobalRect().GetCenter();
        Vector2 localPos = container.GetGlobalTransform().AffineInverse() * spawnGlobal;
        var vfx = NDeconstructedSplitVfx.Create(localPos);
        container.AddChild(vfx);
    }

    public static void PlayAssembleHalfVfx(CardModel fragmentCard)
    {
        Control? container = ResolveDetachedVfxHost();
        if (container == null)
            return;

        NCard? cardNode = NCard.FindOnTable(fragmentCard);
        Vector2 spawnGlobal = cardNode != null && GodotObject.IsInstanceValid(cardNode) && cardNode.IsInsideTree()
            ? cardNode.GlobalPosition
            : container.GetGlobalRect().GetCenter();
        Vector2 localPos = container.GetGlobalTransform().AffineInverse() * spawnGlobal;
        DeconstructedFragmentKind kind = fragmentCard.Affliction is ThingsDeconstructed d
            ? d.FragmentKind
            : DeconstructedFragmentKind.Portrait;
        var vfx = NDeconstructedAssembleVfx.Create(localPos, kind);
        container.AddChild(vfx);
    }

    public static void PlayReassembleCompleteVfx(CardModel restoredCard)
    {
        Control? container = ResolveDetachedVfxHost();
        if (container == null)
            return;

        NCard? cardNode = NCard.FindOnTable(restoredCard);
        Vector2 spawnGlobal = cardNode != null && GodotObject.IsInstanceValid(cardNode) && cardNode.IsInsideTree()
            ? cardNode.GlobalPosition
            : container.GetGlobalRect().GetCenter() + new Vector2(0f, 180f);
        Vector2 localPos = container.GetGlobalTransform().AffineInverse() * spawnGlobal;
        var vfx = NDeconstructedReassembleVfx.Create(localPos);
        container.AddChild(vfx);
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
}

/// <summary>
/// Cubist cleavage VFX fired when a card is split into Portrait &amp; Description halves:
/// a sharp crescent prism blade slices vertically while geometric shards split outward left &amp; right!
/// </summary>
public partial class NDeconstructedSplitVfx : Node2D
{
    private const float DurationSec = 0.68f;
    private const float SplitFps = 10.0f;

    private Sprite2D? _blade;
    private readonly Sprite2D?[] _shards = new Sprite2D?[8];
    private readonly Vector2[] _vels = new Vector2[8];
    private float _elapsed;
    private float? _deterministicProgress;

    public void SetDeterministicProgress(float? progress01)
    {
        _deterministicProgress = progress01.HasValue ? Mathf.Clamp(progress01.Value, 0f, 1f) : null;
        if (_deterministicProgress.HasValue)
            Evaluate(_deterministicProgress.Value);
    }

    public static NDeconstructedSplitVfx Create(Vector2 localPos)
    {
        var vfx = new NDeconstructedSplitVfx
        {
            Position = localPos,
            ZAsRelative = true,
            ZIndex = 0,
            ProcessMode = ProcessModeEnum.Inherit,
        };

        Texture2D? bladeTex = NDeconstructedCardOverlay.LoadTex(NPicassoTheatreStage.CleaveBladeTexPath);
        if (bladeTex != null)
        {
            vfx._blade = new Sprite2D
            {
                Texture = bladeTex,
                Scale = new Vector2(0.76f, 0.76f),
            };
            vfx.AddChild(vfx._blade);
        }

        string[] paths =
        [
            NPicassoTheatreStage.PrismShardTexPath,
            NDeconstructedCardOverlay.CornerShardPath,
            NPicassoTheatreStage.CleaveBladeTexPath,
            NDeconstructedCardOverlay.CostBadgePath,
        ];
        for (int i = 0; i < vfx._shards.Length; i++)
        {
            Texture2D? tex = NDeconstructedCardOverlay.LoadTex(paths[i % paths.Length]);
            if (tex == null)
                continue;

            float side = (i % 2) == 0 ? -1f : 1f;
            float spreadY = ((i / 2) - 1.5f) * 62f;
            vfx._vels[i] = new Vector2(side * (165f + (i % 3) * 42f), spreadY);
            var sp = new Sprite2D
            {
                Texture = tex,
                Scale = new Vector2(0.32f, 0.32f),
            };
            vfx.AddChild(sp);
            vfx._shards[i] = sp;
        }

        vfx.Evaluate(0f);
        return vfx;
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

        Evaluate(progress);
    }

    private void Evaluate(float progress)
    {
        float qt = MathF.Floor(progress * (DurationSec * SplitFps)) / (DurationSec * SplitFps);
        float t = Mathf.Clamp(qt, 0f, 1f);
        float ease = 1.0f - MathF.Pow(1.0f - t, 2.3f);

        if (_blade != null && GodotObject.IsInstanceValid(_blade))
        {
            float bt = Mathf.Clamp(t / 0.45f, 0f, 1f);
            float ba = Mathf.Clamp(bt / 0.18f, 0f, 1f) * (1.0f - Mathf.SmoothStep(0.55f, 1.0f, bt));
            _blade.Visible = ba > 0.01f;
            _blade.Position = new Vector2(0f, Mathf.Lerp(-120f, 120f, bt));
            _blade.Rotation = Mathf.Lerp(-0.45f, 0.35f, bt);
            _blade.Modulate = new Color(1f, 0.99f, 0.95f, ba);
        }

        float alpha = 1.0f - Mathf.SmoothStep(0.56f, 1.0f, t);
        for (int i = 0; i < _shards.Length; i++)
        {
            Sprite2D? sp = _shards[i];
            if (sp == null || !GodotObject.IsInstanceValid(sp))
                continue;

            Vector2 v = _vels[i];
            sp.Position = v * ease;
            sp.Rotation = (i % 2 == 0 ? -1f : 1f) * t * (3.6f + i * 0.3f);
            sp.Modulate = new Color(1f, 0.99f, 0.95f, alpha);
        }
    }
}

/// <summary>
/// Shatter-and-ascend Cubist prism VFX fired when a <see cref="ThingsDeconstructed"/> fragment is played.
/// </summary>
public partial class NDeconstructedAssembleVfx : Node2D
{
    private const float DurationSec = 0.64f;
    private const float AssembleFps = 10.0f;

    private Sprite2D? _voidPiece;
    private readonly Sprite2D?[] _shards = new Sprite2D?[6];
    private readonly Vector2[] _vels = new Vector2[6];
    private float _elapsed;
    private float? _deterministicProgress;

    public void SetDeterministicProgress(float? progress01)
    {
        _deterministicProgress = progress01.HasValue ? Mathf.Clamp(progress01.Value, 0f, 1f) : null;
        if (_deterministicProgress.HasValue)
            Evaluate(_deterministicProgress.Value);
    }

    public static NDeconstructedAssembleVfx Create(Vector2 localPos, DeconstructedFragmentKind kind)
    {
        var vfx = new NDeconstructedAssembleVfx
        {
            Position = localPos,
            ZAsRelative = true,
            ZIndex = 0,
            ProcessMode = ProcessModeEnum.Inherit,
        };

        string voidPath = kind == DeconstructedFragmentKind.Portrait
            ? NDeconstructedCardOverlay.DescVoidPath
            : NDeconstructedCardOverlay.PortraitVoidPath;
        Texture2D? voidTex = NDeconstructedCardOverlay.LoadTex(voidPath);
        if (voidTex != null)
        {
            vfx._voidPiece = new Sprite2D
            {
                Texture = voidTex,
                Scale = new Vector2(0.75f, 0.75f),
            };
            vfx.AddChild(vfx._voidPiece);
        }

        string[] paths =
        [
            NPicassoTheatreStage.PrismShardTexPath,
            NDeconstructedCardOverlay.CornerShardPath,
            NDeconstructedCardOverlay.CostBadgePath,
        ];
        for (int i = 0; i < vfx._shards.Length; i++)
        {
            Texture2D? tex = NDeconstructedCardOverlay.LoadTex(paths[i % paths.Length]);
            if (tex == null)
                continue;

            float ang = i * (MathF.Tau / vfx._shards.Length) + 0.35f;
            vfx._vels[i] = new Vector2(MathF.Cos(ang) * 145f, MathF.Sin(ang) * 115f - 85f);
            var sp = new Sprite2D
            {
                Texture = tex,
                Scale = new Vector2(0.32f, 0.32f),
            };
            vfx.AddChild(sp);
            vfx._shards[i] = sp;
        }

        vfx.Evaluate(0f);
        return vfx;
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

        Evaluate(progress);
    }

    private void Evaluate(float progress)
    {
        float qt = MathF.Floor(progress * (DurationSec * AssembleFps)) / (DurationSec * AssembleFps);
        float t = Mathf.Clamp(qt, 0f, 1f);
        float ease = 1.0f - MathF.Pow(1.0f - t, 2.0f);
        float alpha = 1.0f - Mathf.SmoothStep(0.45f, 1.0f, t);

        if (_voidPiece != null && GodotObject.IsInstanceValid(_voidPiece))
        {
            float sc = Mathf.Lerp(0.78f, 0.20f, ease);
            _voidPiece.Position = new Vector2(0f, -68f * ease);
            _voidPiece.Rotation = ease * 0.95f;
            _voidPiece.Scale = new Vector2(sc, sc);
            _voidPiece.Modulate = new Color(1f, 0.97f, 0.88f, alpha);
        }

        for (int i = 0; i < _shards.Length; i++)
        {
            Sprite2D? sp = _shards[i];
            if (sp == null || !GodotObject.IsInstanceValid(sp))
                continue;

            sp.Position = _vels[i] * ease;
            sp.Rotation = (i % 2 == 0 ? 1f : -1f) * t * 4.5f;
            sp.Modulate = new Color(1f, 0.99f, 0.95f, alpha);
        }
    }
}

/// <summary>
/// Inward geometric snap-reassembly VFX fired when BOTH Deconstructed halves have been played and
/// the exact original card snaps back together into the player's Hand!
/// </summary>
public partial class NDeconstructedReassembleVfx : Node2D
{
    private const float DurationSec = 0.76f;
    private const float SnapFps = 11.0f;

    private Sprite2D? _haloRing;
    private readonly Sprite2D?[] _shards = new Sprite2D?[10];
    private readonly Vector2[] _starts = new Vector2[10];
    private float _elapsed;
    private float? _deterministicProgress;

    public void SetDeterministicProgress(float? progress01)
    {
        _deterministicProgress = progress01.HasValue ? Mathf.Clamp(progress01.Value, 0f, 1f) : null;
        if (_deterministicProgress.HasValue)
            Evaluate(_deterministicProgress.Value);
    }

    public static NDeconstructedReassembleVfx Create(Vector2 localPos)
    {
        var vfx = new NDeconstructedReassembleVfx
        {
            Position = localPos,
            ZAsRelative = true,
            ZIndex = 0,
            ProcessMode = ProcessModeEnum.Inherit,
        };

        Texture2D? ringTex = NDeconstructedCardOverlay.LoadTex(NPicassoTheatreStage.HaloRingTexPath);
        if (ringTex != null)
        {
            vfx._haloRing = new Sprite2D
            {
                Texture = ringTex,
                Scale = new Vector2(0.85f, 0.85f),
            };
            vfx.AddChild(vfx._haloRing);
        }

        string[] paths =
        [
            NPicassoTheatreStage.PrismShardTexPath,
            NPicassoTheatreStage.CleaveBladeTexPath,
            NDeconstructedCardOverlay.CornerShardPath,
            NPicassoTheatreStage.DoveWingTexPath,
            NPicassoTheatreStage.SunMoonMedallionTexPath,
        ];
        for (int i = 0; i < vfx._shards.Length; i++)
        {
            Texture2D? tex = NDeconstructedCardOverlay.LoadTex(paths[i % paths.Length]);
            if (tex == null)
                continue;

            float ang = i * (MathF.Tau / vfx._shards.Length);
            float rad = 185f + (i % 3) * 32f;
            vfx._starts[i] = new Vector2(MathF.Cos(ang) * rad, MathF.Sin(ang) * rad);
            var sp = new Sprite2D
            {
                Texture = tex,
                Scale = new Vector2(0.36f, 0.36f),
            };
            vfx.AddChild(sp);
            vfx._shards[i] = sp;
        }

        vfx.Evaluate(0f);
        return vfx;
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

        Evaluate(progress);
    }

    private void Evaluate(float progress)
    {
        float qt = MathF.Floor(progress * (DurationSec * SnapFps)) / (DurationSec * SnapFps);
        float t = Mathf.Clamp(qt, 0f, 1f);

        // Phase 1 (0..0.55): shards converge rapidly INWARD to center; Phase 2 (0.55..1.0): crisp halo flash!
        float converge = Mathf.Clamp(t / 0.56f, 0f, 1f);
        float convergeEase = converge * converge;

        if (_haloRing != null && GodotObject.IsInstanceValid(_haloRing))
        {
            float ringT = Mathf.Clamp((t - 0.32f) / 0.68f, 0f, 1f);
            float ringAlpha = t >= 0.32f
                ? Mathf.Clamp(ringT / 0.22f, 0f, 1f) * (1.0f - Mathf.SmoothStep(0.55f, 1.0f, ringT))
                : 0f;
            _haloRing.Visible = ringAlpha > 0.01f;
            float sc = Mathf.Lerp(0.42f, 1.15f, ringT);
            _haloRing.Scale = new Vector2(sc, sc);
            _haloRing.Rotation = ringT * 1.35f;
            _haloRing.Modulate = new Color(1.05f, 0.96f, 0.78f, ringAlpha);
        }

        float shardAlpha = 1.0f - Mathf.SmoothStep(0.52f, 0.78f, t);
        for (int i = 0; i < _shards.Length; i++)
        {
            Sprite2D? sp = _shards[i];
            if (sp == null || !GodotObject.IsInstanceValid(sp))
                continue;

            sp.Visible = shardAlpha > 0.01f;
            sp.Position = _starts[i].Lerp(Vector2.Zero, convergeEase);
            sp.Rotation = (1.0f - convergeEase) * ((i % 2 == 0 ? 1f : -1f) * 2.8f);
            float sc = Mathf.Lerp(0.40f, 0.16f, convergeEase);
            sp.Scale = new Vector2(sc, sc);
            sp.Modulate = new Color(1f, 0.99f, 0.95f, shardAlpha);
        }
    }
}
