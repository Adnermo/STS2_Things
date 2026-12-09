using System;
using System.Collections.Generic;
using System.Runtime.CompilerServices;
using System.Text.RegularExpressions;
using Godot;
using MegaCrit.Sts2.addons.mega_text;
using MegaCrit.Sts2.Core.Assets;
using MegaCrit.Sts2.Core.Entities.Creatures;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Nodes.Cards;
using MegaCrit.Sts2.Core.Nodes.Rooms;
using STS2_Things.Afflictions;

namespace STS2_Things.Visuals;

/// <summary>
/// Living stop-motion Vintage Scrapbook Collage overlay for <see cref="ThingsCollaged"/> ("拼贴").
/// Pastes a torn antique parchment/ledger scrap directly over the card description, a ransom-note paper
/// cutout over the energy cost orb, and a stitched crimson fabric corner scrap — all gently alive with
/// 6 FPS stop-motion paper boil while in Hand.
///
/// Upon play (<see cref="PlayPeelOff"/>), spawns a detached copy into <c>NCombatRoom.Ui</c> (<c>CombatUi</c>) so the
/// adhesive tape pops loose and the paper scraps flutter gently downward off the card while revealing the
/// clean original card underneath!
/// </summary>
[GlobalClass]
public partial class NCollagedCardOverlay : Control
{
    public const string EffectScenePath = "res://scenes/vfx/ui/card/collaged/collaged_card_effect.tscn";
    public const string DescPatchAPath = "res://images/vfx/ui/card/collaged/collage_desc_patch_a.png";
    public const string DescPatchBPath = "res://images/vfx/ui/card/collaged/collage_desc_patch_b.png";
    public const string CostPatchPath = "res://images/vfx/ui/card/collaged/collage_cost_patch.png";
    public const string CornerScrapPath = "res://images/vfx/ui/card/collaged/collage_corner_scrap.png";
    public const string FlutterScrapAPath = "res://images/vfx/imagination_beast/collage/collage_flutter_scrap_a.png";
    public const string FlutterScrapBPath = "res://images/vfx/imagination_beast/collage/collage_flutter_scrap_b.png";
    public const string FlutterScrapCPath = "res://images/vfx/imagination_beast/collage/collage_flutter_scrap_c.png";
    internal static readonly StringName ForegroundHostMetaKey = "things_card_fg_host";

    private const float StopMotionFps = 6.0f;
    private const float SlapDurationSec = 0.28f;

    private static readonly Dictionary<string, Texture2D?> TexCache = new(StringComparer.Ordinal);
    private static readonly Regex BbcodeTagRegex = new(@"\[[^\]]+\]", RegexOptions.Compiled);
    private static readonly ConditionalWeakTable<Control, FgHostSyncCache> FgHostCaches = new();

    private sealed class FgHostSyncCache
    {
        public Control? Body;
        public Control? EffectRoot;
        public Control? Overlay;
        public Node? OverlayParent;
        public Vector2 EffectPos = new(float.NaN, float.NaN);
        public Vector2 OverlayPos = new(float.NaN, float.NaN);
        public Vector2 OverlayParentPos = new(float.NaN, float.NaN);
        public Vector2 CachedBodyOffset;
        public bool HasOffset;
        public bool HasOverlayParent;
    }

    private Control? _effectRoot;
    private Control? _foregroundHost;
    private Control? _descPatchRoot;
    private TextureRect? _descPaperBg;
    private RichTextLabel? _descLabel;
    private Control? _costPatchRoot;
    private TextureRect? _costPaperBg;
    private Label? _costLabel;
    private Control? _cornerScrap;
    private Control? _moteTopLeft;
    private Control? _moteBottomRight;

    private Vector2 _descBasePos = new(6f, 240f);
    private Vector2 _descBaseSize = new(288f, 152f);
    private Vector2 _costBasePos = new(-24f, -24f);
    private Vector2 _cornerBasePos = new(226f, -10f);
    private Vector2 _moteTopLeftBase = new(-6f, 136f);
    private Vector2 _moteBottomRightBase = new(254f, 358f);

    private float _descBaseTiltRad;
    private float _costBaseTiltRad;
    private int _visualVariant;
    private float _phaseOffset;
    private float _elapsed;
    private float _slapTimer;
    private float _lastQt = float.NaN;
    private bool _lastSlapComplete;
    private bool _visibilityHooked;
    private bool _foregroundMountQueued;
    private float? _deterministicTime;
    private float? _deterministicSlapTime;
    private bool _hasCostPatch = true;
    private string _cachedInkBbcode = string.Empty;
    private string _cachedCostText = string.Empty;
    private Font? _cachedDescFont;
    private Font? _cachedCostFont;
    private NCard? _boundCard;
    private CanvasItem? _boundDescLabel;
    private bool _hasSyncedState;
    private int _syncedVisualVariant = -1;
    private string? _syncedRawScrap;
    private Font? _syncedDescNormalFont;
    private Font? _syncedDescBoldFont;
    private Vector2 _syncedDescGlobalPos = new(float.NaN, float.NaN);
    private Vector2 _syncedDescSize = new(float.NaN, float.NaN);
    private bool _syncedShowCost;
    private string? _syncedCostText;
    private Font? _syncedCostFont;
    private Vector2 _syncedEnergyGlobalPos = new(float.NaN, float.NaN);
    private Vector2 _syncedEnergySize = new(float.NaN, float.NaN);

    public override void _Ready()
    {
        MouseFilter = MouseFilterEnum.Ignore;
        _phaseOffset = ((GetInstanceId() * 2654435761UL) % 10000UL) / 10000.0f * MathF.Tau;

        _effectRoot = GetNodeOrNull<Control>("CollagedEffect");
        if (_effectRoot == null)
            return;

        _descPatchRoot = _effectRoot.GetNodeOrNull<Control>("DescPatchRoot");
        _descPaperBg = _effectRoot.GetNodeOrNull<TextureRect>("DescPatchRoot/PaperBg");
        _descLabel = _effectRoot.GetNodeOrNull<RichTextLabel>("DescPatchRoot/ScrapText");
        _costPatchRoot = _effectRoot.GetNodeOrNull<Control>("CostPatchRoot");
        _costPaperBg = _effectRoot.GetNodeOrNull<TextureRect>("CostPatchRoot/CostPaperBg");
        _costLabel = _effectRoot.GetNodeOrNull<Label>("CostPatchRoot/CostText");
        _cornerScrap = _effectRoot.GetNodeOrNull<Control>("CornerScrap");
        _moteTopLeft = _effectRoot.GetNodeOrNull<Control>("FloatingScraps/MoteTopLeft");
        _moteBottomRight = _effectRoot.GetNodeOrNull<Control>("FloatingScraps/MoteBottomRight");

        if (_descPatchRoot != null)
        {
            _descBasePos = _descPatchRoot.Position;
            _descBaseSize = _descPatchRoot.Size;
        }

        if (_costPatchRoot != null)
        {
            _costBasePos = _costPatchRoot.Position;
        }

        if (_cornerScrap != null)
        {
            _cornerBasePos = _cornerScrap.Position;
        }

        if (_moteTopLeft != null) _moteTopLeftBase = _moteTopLeft.Position;
        if (_moteBottomRight != null) _moteBottomRightBase = _moteBottomRight.Position;

        EnsureForegroundHostMounted(allowImmediateMount: false);
        _slapTimer = 0f;
        ApplyStopMotionPose(0f, slapElapsed: 0f, force: true);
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
        if (Visible && _boundDescLabel != null && GodotObject.IsInstanceValid(_boundDescLabel))
        {
            _boundDescLabel.Modulate = new Color(1f, 1f, 1f, 0f);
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
        InvalidateForegroundHostCache(fgHost);
        if (fgHost != null && GodotObject.IsInstanceValid(fgHost))
        {
            fgHost.Visible = false;
        }

        NCollagedCardOverlay overlay = this;
        NCard? cardNode = _boundCard;
        CanvasItem? boundDescLabel = _boundDescLabel;
        if (boundDescLabel == null && fgHost == null)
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

            if (boundDescLabel != null &&
                GodotObject.IsInstanceValid(boundDescLabel) &&
                !HasOtherOverlayHidingDescription(cardNode, overlay))
            {
                boundDescLabel.Modulate = Colors.White;
            }

            if (GodotObject.IsInstanceValid(overlay))
            {
                if (ReferenceEquals(overlay._foregroundHost, fgHost))
                    overlay._foregroundHost = null;
                if (ReferenceEquals(overlay._boundDescLabel, boundDescLabel))
                    overlay._boundDescLabel = null;
                if (ReferenceEquals(overlay._boundCard, cardNode))
                    overlay._boundCard = null;
            }
        }).CallDeferred();
    }

    private void EnsureForegroundHostMounted(NCard? explicitCard = null, bool allowImmediateMount = true)
    {
        if (_effectRoot == null || !GodotObject.IsInstanceValid(_effectRoot))
            return;

        if (!TryEnsureCardForegroundHost(
                this,
                _effectRoot,
                ref _foregroundHost,
                "ThingsCollagedFgHost",
                explicitCard ?? _boundCard,
                allowImmediateMount,
                _cornerScrap,
                _costPatchRoot))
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

    internal static NCard? FindAncestorCard(Node node)
    {
        Node? cursor = node.GetParent();
        while (cursor != null)
        {
            if (cursor is NCard cardNode)
                return cardNode;
            cursor = cursor.GetParent();
        }

        return null;
    }

    internal static Control? ResolveHostBody(Node overlay, NCard? explicitCard = null)
    {
        NCard? card = explicitCard != null && GodotObject.IsInstanceValid(explicitCard)
            ? explicitCard
            : FindAncestorCard(overlay);
        if (card == null || !GodotObject.IsInstanceValid(card) || card.IsQueuedForDeletion())
            return null;

        Control? body = card.Body != null && GodotObject.IsInstanceValid(card.Body) && !card.Body.IsQueuedForDeletion()
            ? card.Body
            : (card.IsNodeReady() ? card.GetNodeOrNull<Control>("%CardContainer") : null);
        if (body == null || !GodotObject.IsInstanceValid(body) || body.IsQueuedForDeletion())
            return null;

        return body.IsAncestorOf(overlay) ? body : null;
    }

    internal static Vector2 ComputeEffectOffsetInBody(Control body, Control effectRoot)
    {
        Vector2 offset = Vector2.Zero;
        Node? cur = effectRoot;
        while (cur != null && !ReferenceEquals(cur, body))
        {
            if (cur is Control ctrl)
                offset += ctrl.Position;
            else if (cur is Node2D node2D)
                offset += node2D.Position;
            cur = cur.GetParent();
        }

        return cur == null ? new Vector2(-150f, -211f) : offset;
    }

    /// <summary>
    /// Ensures a <c>ZIndex = 0</c>, <c>ZAsRelative = true</c> foreground wrapper child inside
    /// <see cref="NCard.Body"/> (<c>CardContainer</c>), placed after native card frames/banners/energy
    /// icons and strictly before any <see cref="NInkBlackoutCardVeil"/>. Returns <c>false</c> only
    /// when <c>body</c> is still entering the tree or busy and the caller should retry deferred.
    /// </summary>
    internal static bool TryEnsureCardForegroundHost(
        Control overlay,
        Control effectRoot,
        ref Control? fgHost,
        string hostName,
        NCard? explicitCard,
        bool allowImmediateBodyMutation = true,
        params Control?[] childrenInOrder)
    {
        if (!GodotObject.IsInstanceValid(overlay) || overlay.IsQueuedForDeletion() || !GodotObject.IsInstanceValid(effectRoot))
            return true;

        Control? body = ResolveHostBody(overlay, explicitCard);
        if (body == null)
            return true;

        // Pooled NCard instances keep IsNodeReady() == true while re-entering the scene tree (body->data.blocked > 0).
        // Callers from _Ready()/_EnterTree() pass allowImmediateBodyMutation: false to defer body mutations cleanly.
        bool canMutateBodyNow = !body.IsInsideTree() || (allowImmediateBodyMutation && body.IsNodeReady());

        Control? oldHost = null;
        Control? host = fgHost;
        bool needCreate = host == null ||
                          !GodotObject.IsInstanceValid(host) ||
                          host.IsQueuedForDeletion() ||
                          !ReferenceEquals(host.GetParent(), body);

        if (needCreate)
        {
            if (!canMutateBodyNow)
                return false;

            if (host != null && GodotObject.IsInstanceValid(host) && !host.IsQueuedForDeletion())
                oldHost = host;

            Vector2 size = effectRoot.Size.X > 0f && effectRoot.Size.Y > 0f
                ? effectRoot.Size
                : new Vector2(300f, 422f);
            Control createdHost = new()
            {
                Name = hostName,
                MouseFilter = MouseFilterEnum.Ignore,
                ZAsRelative = true,
                ZIndex = 0,
                Position = ComputeEffectOffsetInBody(body, effectRoot),
                Size = size,
                PivotOffset = effectRoot.PivotOffset,
                Rotation = effectRoot.Rotation,
                Scale = effectRoot.Scale,
            };
            createdHost.SetMeta(ForegroundHostMetaKey, true);
            body.AddChild(createdHost);
            if (!ReferenceEquals(createdHost.GetParent(), body))
            {
                createdHost.Free();
                return false;
            }

            host = createdHost;
            fgHost = createdHost;
        }

        if (!ReferenceEquals(host!.GetParent(), body))
            return false;

        int insertIdx = body.GetChildCount() - 1;
        for (int i = 0; i < body.GetChildCount(); i++)
        {
            Node sibling = body.GetChild(i);
            if (sibling is NInkBlackoutCardVeil && GodotObject.IsInstanceValid(sibling) && !sibling.IsQueuedForDeletion())
            {
                insertIdx = host.GetIndex() < i ? i - 1 : i;
                break;
            }
        }
        if (host.GetIndex() != insertIdx && insertIdx >= 0)
        {
            if (!canMutateBodyNow)
                return false;
            body.MoveChild(host, insertIdx);
        }

        int targetIdx = 0;
        for (int i = 0; i < childrenInOrder.Length; i++)
        {
            Control? child = childrenInOrder[i];
            if (child == null || !GodotObject.IsInstanceValid(child) || child.IsQueuedForDeletion())
                continue;

            Node? currentParent = child.GetParent();
            if (!ReferenceEquals(currentParent, host))
            {
                if (!canMutateBodyNow)
                    return false;
                currentParent?.RemoveChild(child);
                host.AddChild(child);
                if (!ReferenceEquals(child.GetParent(), host))
                    return false;
            }
            if (child.GetIndex() != targetIdx)
            {
                if (!canMutateBodyNow)
                    return false;
                host.MoveChild(child, targetIdx);
            }
            targetIdx++;
        }

        if (oldHost != null && GodotObject.IsInstanceValid(oldHost) && !oldHost.IsQueuedForDeletion())
        {
            Node? oldParent = oldHost.GetParent();
            if (oldParent != null && (ReferenceEquals(oldParent, body) || oldParent.IsInsideTree()) && !canMutateBodyNow)
            {
                Control staleHost = oldHost;
                Callable.From(() =>
                {
                    if (GodotObject.IsInstanceValid(staleHost) && !staleHost.IsQueuedForDeletion())
                    {
                        staleHost.GetParent()?.RemoveChild(staleHost);
                        staleHost.QueueFree();
                    }
                }).CallDeferred();
            }
            else
            {
                oldParent?.RemoveChild(oldHost);
                oldHost.QueueFree();
            }
        }

        FgHostCaches.Remove(host);
        SyncCardForegroundHostState(overlay, effectRoot, host);
        return true;
    }

    internal static void InvalidateForegroundHostCache(Control? fgHost)
    {
        if (fgHost != null)
            FgHostCaches.Remove(fgHost);
    }

    internal static void SyncCardForegroundHostState(Control overlay, Control? effectRoot, Control? fgHost)
    {
        if (fgHost == null || !GodotObject.IsInstanceValid(fgHost) || fgHost.IsQueuedForDeletion())
            return;

        if (!GodotObject.IsInstanceValid(overlay) || overlay.IsQueuedForDeletion() || !overlay.IsInsideTree())
        {
            if (fgHost.Visible)
                fgHost.Visible = false;
            return;
        }

        FgHostSyncCache cache = FgHostCaches.GetOrCreateValue(fgHost);
        bool effectValid = effectRoot != null && GodotObject.IsInstanceValid(effectRoot);
        bool shouldShow = overlay.Visible && (!effectValid || effectRoot!.Visible);
        if (fgHost.Visible != shouldShow)
            fgHost.Visible = shouldShow;

        if (!ReferenceEquals(cache.Overlay, overlay))
        {
            cache.Overlay = overlay;
            cache.HasOverlayParent = false;
            cache.HasOffset = false;
        }

        Node? overlayParent = overlay.GetParent();
        if (!cache.HasOverlayParent || !ReferenceEquals(cache.OverlayParent, overlayParent))
        {
            cache.OverlayParent = overlayParent;
            cache.HasOverlayParent = true;
            cache.HasOffset = false;
        }

        Control? body = cache.Body != null &&
                        GodotObject.IsInstanceValid(cache.Body) &&
                        !cache.Body.IsQueuedForDeletion()
            ? cache.Body
            : null;
        if (body == null)
        {
            body = fgHost.GetParent() as Control;
            cache.Body = body;
            cache.HasOffset = false;
        }

        if (effectValid && body != null && GodotObject.IsInstanceValid(body))
        {
            Vector2 overlayParentPos = overlayParent is Control opCtrl
                ? opCtrl.Position
                : (overlayParent is Node2D opN2d ? opN2d.Position : Vector2.Zero);
            // If an intermediate ancestor exists between body and overlayParent (or overlayParent
            // has no Position), recompute exact ancestor chain rather than relying solely on 3 locals.
            bool hasDirectChain = ReferenceEquals(overlayParent, body) ||
                                  ReferenceEquals(overlayParent?.GetParent(), body);
            if (!cache.HasOffset ||
                !hasDirectChain ||
                !ReferenceEquals(cache.EffectRoot, effectRoot) ||
                cache.EffectPos != effectRoot!.Position ||
                cache.OverlayPos != overlay.Position ||
                cache.OverlayParentPos != overlayParentPos)
            {
                cache.EffectRoot = effectRoot;
                cache.EffectPos = effectRoot!.Position;
                cache.OverlayPos = overlay.Position;
                cache.OverlayParentPos = overlayParentPos;
                cache.CachedBodyOffset = ComputeEffectOffsetInBody(body, effectRoot);
                cache.HasOffset = true;
            }

            if (fgHost.Position != cache.CachedBodyOffset)
                fgHost.Position = cache.CachedBodyOffset;
            Vector2 targetSize = effectRoot!.Size.X > 0f && effectRoot.Size.Y > 0f
                ? effectRoot.Size
                : new Vector2(300f, 422f);
            if (fgHost.Size != targetSize)
                fgHost.Size = targetSize;
            if (fgHost.PivotOffset != effectRoot.PivotOffset)
                fgHost.PivotOffset = effectRoot.PivotOffset;
            if (fgHost.Rotation != effectRoot.Rotation)
                fgHost.Rotation = effectRoot.Rotation;
            if (fgHost.Scale != effectRoot.Scale)
                fgHost.Scale = effectRoot.Scale;
        }

        Color desiredMod = overlay.Modulate;
        if (effectValid)
            desiredMod *= effectRoot!.Modulate;
        if (overlayParent is CanvasItem overlayParentItem)
        {
            desiredMod *= overlayParentItem.Modulate;
        }
        else if (fgHost.Modulate.A <= 0.01f && body != null && HasVisibleBlackoutVeil(body))
        {
            desiredMod.A = fgHost.Modulate.A;
        }

        if (fgHost.Modulate != desiredMod)
            fgHost.Modulate = desiredMod;
    }

    private static bool HasVisibleBlackoutVeil(Control body)
    {
        int count = body.GetChildCount();
        for (int i = 0; i < count; i++)
        {
            if (body.GetChild(i) is NInkBlackoutCardVeil veil &&
                GodotObject.IsInstanceValid(veil) &&
                !veil.IsQueuedForDeletion() &&
                veil.Visible)
            {
                return true;
            }
        }

        return false;
    }

    internal static bool HasOtherOverlayHidingDescription(NCard? cardNode, Node excludingOverlay)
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

            if ((child is NCollagedCardOverlay collaged && collaged.Visible) ||
                (child is NBlankSpaceCardOverlay blank && blank.Visible) ||
                (child is NDeconstructedCardOverlay deconstructed && deconstructed.IsHidingDescription))
            {
                return true;
            }
        }

        return false;
    }

    private void SyncProcessState()
    {
        if (!GodotObject.IsInstanceValid(this) || IsQueuedForDeletion())
            return;
        SyncCardForegroundHostState(this, _effectRoot, _foregroundHost);
        SetProcess(Visible && !_deterministicTime.HasValue && IsVisibleInTree());
    }

    public override void _Process(double delta)
    {
        if (!_deterministicTime.HasValue && (!Visible || !IsVisibleInTree()))
        {
            SyncCardForegroundHostState(this, _effectRoot, _foregroundHost);
            SetProcess(false);
            return;
        }

        SyncCardForegroundHostState(this, _effectRoot, _foregroundHost);

        float dt = (float)delta;
        if (!_deterministicTime.HasValue)
        {
            _elapsed += dt;
            _slapTimer = MathF.Min(SlapDurationSec, _slapTimer + dt);
        }

        float t = _deterministicTime ?? _elapsed;
        float slapT = _deterministicSlapTime ?? (_deterministicTime.HasValue ? SlapDurationSec : _slapTimer);
        ApplyStopMotionPose(t, slapT, force: false);
    }

    public void SetDeterministicTime(float? timeSeconds, float? slapElapsed = null)
    {
        _deterministicTime = timeSeconds;
        _deterministicSlapTime = slapElapsed;
        SyncProcessState();
        ApplyStopMotionPose(timeSeconds ?? _elapsed, slapElapsed ?? SlapDurationSec, force: true);
    }

    /// <summary>
    /// Synchronizes pasted scrap textures, localized dark-ink BBCode, cost cutout digit, native fonts,
    /// and live bounding alignment against the host <see cref="NCard"/>'s description and energy orb.
    /// </summary>
    public void SyncFromCard(
        NCard cardNode,
        CardModel card,
        ThingsCollaged collaged,
        MegaRichTextLabel? nativeDescLabel,
        TextureRect? nativeEnergyIcon,
        MegaLabel? nativeEnergyLabel,
        Creature? previewTarget = null)
    {
        int visualVariant = collaged.VisualVariant & 1;
        bool boundChanged = !ReferenceEquals(_boundCard, cardNode) || !ReferenceEquals(_boundDescLabel, nativeDescLabel);
        _visualVariant = visualVariant;
        _descBaseTiltRad = Mathf.DegToRad(collaged.DescTiltDeg);
        _costBaseTiltRad = Mathf.DegToRad(collaged.CostTiltDeg);
        _boundCard = cardNode;
        _boundDescLabel = nativeDescLabel;
        EnsureForegroundHostMounted(cardNode);

        if (_descPaperBg != null &&
            GodotObject.IsInstanceValid(_descPaperBg) &&
            (!_hasSyncedState || _syncedVisualVariant != visualVariant || _descPaperBg.Texture == null))
        {
            _syncedVisualVariant = visualVariant;
            string texPath = visualVariant == 0 ? DescPatchAPath : DescPatchBPath;
            Texture2D? tex = LoadTex(texPath);
            if (tex != null)
            {
                _descPaperBg.Texture = tex;
            }
        }

        // Copy native STS2 fonts so Chinese/English glyphs match the card seamlessly!
        if (_descLabel != null && GodotObject.IsInstanceValid(_descLabel))
        {
            if (nativeDescLabel != null && GodotObject.IsInstanceValid(nativeDescLabel))
            {
                Font? normalFont = nativeDescLabel.GetThemeFont("normal_font");
                Font? boldFont = nativeDescLabel.GetThemeFont("bold_font");
                if (normalFont != null && !ReferenceEquals(_syncedDescNormalFont, normalFont))
                {
                    _cachedDescFont = normalFont;
                    _syncedDescNormalFont = normalFont;
                    _descLabel.AddThemeFontOverride("normal_font", normalFont);
                }

                if (boldFont != null && !ReferenceEquals(_syncedDescBoldFont, boldFont))
                {
                    _syncedDescBoldFont = boldFont;
                    _descLabel.AddThemeFontOverride("bold_font", boldFont);
                }
            }

            string rawScrap = collaged.GetFormattedScrapDescription(card, darkInkStyle: true, target: previewTarget);
            if (!_hasSyncedState || !string.Equals(rawScrap, _syncedRawScrap, StringComparison.Ordinal))
            {
                _syncedRawScrap = rawScrap;
                int fontSize = ChooseScrapFontSize(rawScrap);
                _descLabel.AddThemeFontSizeOverride("normal_font_size", fontSize);
                _descLabel.AddThemeFontSizeOverride("bold_font_size", fontSize + 1);
                _cachedInkBbcode = $"[center]{rawScrap}[/center]";
                _descLabel.Text = _cachedInkBbcode;
            }
        }

        // Align description paper scrap cleanly over native %DescriptionLabel when live in tree
        if (_effectRoot != null &&
            _descPatchRoot != null &&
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
                Vector2 pad = new(24f, 18f);
                Vector2 targetSize = new(
                    Mathf.Clamp(labelSize.X + pad.X * 2f, 272f, 300f),
                    Mathf.Clamp(labelSize.Y + pad.Y * 2f, 134f, 178f));
                Vector2 center = localTopLeft + labelSize * 0.5f;
                _descBaseSize = targetSize;
                _descBasePos = center - targetSize * 0.5f;
                _descPatchRoot.Size = _descBaseSize;
                _descPatchRoot.PivotOffset = _descBaseSize * 0.5f;
            }
        }

        // Sync energy cost ransom-note cutout patch
        string costText = collaged.GetDisplayCostText(card) ?? string.Empty;
        bool showCost = !string.IsNullOrEmpty(costText) &&
                        (nativeEnergyIcon == null || !GodotObject.IsInstanceValid(nativeEnergyIcon) || nativeEnergyIcon.Visible);
        _hasCostPatch = showCost;
        _cachedCostText = costText;

        if (_costPatchRoot != null && GodotObject.IsInstanceValid(_costPatchRoot))
        {
            if (!_hasSyncedState || _syncedShowCost != showCost || _costPatchRoot.Visible != showCost)
            {
                _syncedShowCost = showCost;
                _costPatchRoot.Visible = showCost;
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
                if (!_hasSyncedState || boundChanged || iconPos != _syncedEnergyGlobalPos || iconSize != _syncedEnergySize)
                {
                    _syncedEnergyGlobalPos = iconPos;
                    _syncedEnergySize = iconSize;
                    Vector2 iconLocalTopLeft = _effectRoot.GetGlobalTransform().AffineInverse() * iconPos;
                    Vector2 iconCenter = iconLocalTopLeft + iconSize * 0.5f;
                    _costBasePos = iconCenter - _costPatchRoot.Size * 0.5f;
                }
            }
        }

        if (_costLabel != null && GodotObject.IsInstanceValid(_costLabel))
        {
            if (nativeEnergyLabel != null && GodotObject.IsInstanceValid(nativeEnergyLabel))
            {
                Font? energyFont = nativeEnergyLabel.GetThemeFont("font");
                if (energyFont != null && !ReferenceEquals(_syncedCostFont, energyFont))
                {
                    _cachedCostFont = energyFont;
                    _syncedCostFont = energyFont;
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
        ApplyStopMotionPose(_deterministicTime ?? _elapsed, _deterministicTime.HasValue ? SlapDurationSec : _slapTimer, force: true);
    }

    private void ApplyStopMotionPose(float t, float slapElapsed, bool force)
    {
        // Quantized 6 FPS stop-motion clock so paper scraps feel physically hand-animated & alive!
        float qt = MathF.Floor((t + _phaseOffset) * StopMotionFps) / StopMotionFps;
        bool slapComplete = slapElapsed >= SlapDurationSec;
        if (!force && slapComplete && _lastSlapComplete && qt == _lastQt)
            return;

        _lastQt = qt;
        _lastSlapComplete = slapComplete;

        // Slap-paste stepped entry (0 -> 0.28s): description slaps first, cost slaps 0.06s later!
        float descSlap = Mathf.Clamp(slapElapsed / 0.18f, 0f, 1f);
        float costSlap = Mathf.Clamp((slapElapsed - 0.06f) / 0.18f, 0f, 1f);
        float descScale = descSlap < 0.55f
            ? Mathf.Lerp(1.26f, 0.95f, descSlap / 0.55f)
            : Mathf.Lerp(0.95f, 1.0f, (descSlap - 0.55f) / 0.45f);
        float costScale = costSlap < 0.55f
            ? Mathf.Lerp(1.34f, 0.93f, costSlap / 0.55f)
            : Mathf.Lerp(0.93f, 1.0f, (costSlap - 0.55f) / 0.45f);

        if (_descPatchRoot != null && GodotObject.IsInstanceValid(_descPatchRoot))
        {
            float boilAngle = MathF.Sin(qt * 3.7f) * 0.015f; // +/-0.85 deg stop-motion tick
            float boilY = MathF.Cos(qt * 2.9f) * 1.2f - (1f - descSlap) * 16f;
            _descPatchRoot.Position = _descBasePos + new Vector2(0f, boilY);
            _descPatchRoot.Rotation = _descBaseTiltRad + boilAngle - (1f - descSlap) * 0.14f;
            _descPatchRoot.Scale = new Vector2(descScale, descScale);
        }

        if (_costPatchRoot != null && GodotObject.IsInstanceValid(_costPatchRoot) && _hasCostPatch)
        {
            float costBoil = MathF.Cos(qt * 4.1f + 1.3f) * 0.028f;
            float costLift = MathF.Sin(qt * 3.1f + 0.6f) * 1.4f - (1f - costSlap) * 14f;
            _costPatchRoot.Position = _costBasePos + new Vector2(0f, costLift);
            _costPatchRoot.Rotation = _costBaseTiltRad + costBoil + (1f - costSlap) * 0.22f;
            _costPatchRoot.Scale = new Vector2(costScale, costScale);
        }

        if (_cornerScrap != null && GodotObject.IsInstanceValid(_cornerScrap))
        {
            _cornerScrap.Position = _cornerBasePos + new Vector2(MathF.Sin(qt * 2.5f) * 1.2f, MathF.Cos(qt * 2.5f) * 1.2f);
            _cornerScrap.Rotation = MathF.Sin(qt * 3.3f + 0.9f) * 0.036f;
        }

        if (_moteTopLeft != null && GodotObject.IsInstanceValid(_moteTopLeft))
        {
            _moteTopLeft.Position = _moteTopLeftBase + new Vector2(MathF.Cos(qt * 2.4f) * 6f, MathF.Sin(qt * 3.1f) * 8f);
            _moteTopLeft.Rotation = -0.25f + MathF.Sin(qt * 3.6f) * 0.22f;
        }

        if (_moteBottomRight != null && GodotObject.IsInstanceValid(_moteBottomRight))
        {
            _moteBottomRight.Position = _moteBottomRightBase + new Vector2(MathF.Sin(qt * 2.8f + 1.4f) * 7f, MathF.Cos(qt * 2.3f) * 6f);
            _moteBottomRight.Rotation = 0.22f + MathF.Cos(qt * 3.2f) * 0.24f;
        }
    }

    /// <summary>
    /// Spawns a detached stop-motion peel-off VFX in <c>NCombatRoom.Ui</c> (<c>CombatUi</c>) where the taped paper
    /// scraps loosen and flutter gently downward off the card!
    /// </summary>
    public static void PlayPeelOff(CardModel card)
    {
        SpawnDetachedScrapVfx(card, harvestTowardBoss: false);
    }

    /// <summary>
    /// Spawns a detached stop-motion harvest VFX where unplayed collage scraps peel upward &amp; away
    /// toward the Imagination Beast at Turn End.
    /// </summary>
    public static void PlayHarvest(CardModel card)
    {
        SpawnDetachedScrapVfx(card, harvestTowardBoss: true);
    }

    /// <summary>
    /// Builds a deterministic peel-off preview node directly on a parent Control (used by offline
    /// card-preview regression tools to visually capture mid-flutter frames!).
    /// </summary>
    public NCollagedPeelOffVfx CreateDetachedPreviewVfx(bool harvestTowardBoss = false)
    {
        return NCollagedPeelOffVfx.Create(
            descVariant: _visualVariant,
            descTextBbcode: _cachedInkBbcode,
            descFont: _cachedDescFont,
            descPos: _descBasePos,
            descSize: _descBaseSize,
            descTiltRad: _descBaseTiltRad,
            hasCostPatch: _hasCostPatch,
            costText: _cachedCostText,
            costFont: _cachedCostFont,
            costPos: _costBasePos,
            costTiltRad: _costBaseTiltRad,
            cornerPos: _cornerBasePos,
            harvestTowardBoss: harvestTowardBoss);
    }

    private static void SpawnDetachedScrapVfx(CardModel card, bool harvestTowardBoss)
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

        NCollagedCardOverlay? existing = null;
        if (hasValidOverlay)
        {
            int childCount = overlayContainer!.GetChildCount();
            for (int i = 0; i < childCount; i++)
            {
                if (overlayContainer.GetChild(i) is NCollagedCardOverlay found && GodotObject.IsInstanceValid(found))
                {
                    existing = found;
                    break;
                }
            }
        }

        ThingsCollaged? collaged = card.Affliction as ThingsCollaged;
        string descBbcode = existing?._cachedInkBbcode ?? string.Empty;
        if (string.IsNullOrEmpty(descBbcode) && collaged != null)
        {
            descBbcode = $"[center]{collaged.GetFormattedScrapDescription(card, darkInkStyle: true)}[/center]";
        }

        string costText = existing?._cachedCostText ?? (collaged?.GetDisplayCostText(card) ?? string.Empty);
        bool hasCost = existing != null ? existing._hasCostPatch : !string.IsNullOrEmpty(costText);

        NCollagedPeelOffVfx vfx = NCollagedPeelOffVfx.Create(
            descVariant: existing?._visualVariant ?? (collaged?.VisualVariant ?? 0),
            descTextBbcode: descBbcode,
            descFont: existing?._cachedDescFont,
            descPos: existing?._descBasePos ?? new Vector2(6f, 240f),
            descSize: existing?._descBaseSize ?? new Vector2(288f, 152f),
            descTiltRad: existing?._descBaseTiltRad ?? Mathf.DegToRad(collaged?.DescTiltDeg ?? -1.5f),
            hasCostPatch: hasCost,
            costText: costText,
            costFont: existing?._cachedCostFont,
            costPos: existing?._costBasePos ?? new Vector2(-24f, -24f),
            costTiltRad: existing?._costBaseTiltRad ?? Mathf.DegToRad(collaged?.CostTiltDeg ?? 4.5f),
            cornerPos: existing?._cornerBasePos ?? new Vector2(226f, -10f),
            harvestTowardBoss: harvestTowardBoss);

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

    internal static int ChooseScrapFontSize(string bbcode)
    {
        string plain = BbcodeTagRegex.Replace(bbcode, string.Empty);
        int maxWeightedLineWidth = 0;
        foreach (string line in plain.Split('\n'))
        {
            int weighted = 0;
            foreach (char ch in line)
            {
                // Approximate glyph width units: CJK/fullwidth = 2, ASCII/digits/spaces = 1
                weighted += ch >= 0x2E80 ? 2 : 1;
            }
            if (weighted > maxWeightedLineWidth)
            {
                maxWeightedLineWidth = weighted;
            }
        }

        // Inner RichTextLabel width is ~232px; keep 11-14 CJK-char lines crisp on a single line with zero orphan wrap!
        if (maxWeightedLineWidth >= 25)
            return 17;
        if (maxWeightedLineWidth >= 21 || plain.Length > 34)
            return 19;
        return 21;
    }
}

/// <summary>
/// Detached stop-motion falling-paper VFX spawned when a <see cref="ThingsCollaged"/> card is played
/// (tape loosens and paper scraps sway &amp; flutter downward cleanly) or harvested at turn end.
/// </summary>
public partial class NCollagedPeelOffVfx : Control
{
    private const float DurationSec = 0.88f;
    private const float PeelStopMotionFps = 10.0f;

    private Control? _descPiece;
    private Control? _costPiece;
    private Control? _cornerPiece;
    private readonly Control[] _confettiPieces = new Control[4];

    private Vector2 _descStart;
    private Vector2 _costStart;
    private Vector2 _cornerStart;
    private readonly Vector2[] _confettiStarts = new Vector2[4];
    private readonly Vector2[] _confettiVels = new Vector2[4];

    private float _descTilt;
    private float _costTilt;
    private bool _harvestTowardBoss;
    private float _elapsed;
    private float _lastQProgress = float.NaN;
    private float? _deterministicProgress;

    public static NCollagedPeelOffVfx Create(
        int descVariant,
        string descTextBbcode,
        Font? descFont,
        Vector2 descPos,
        Vector2 descSize,
        float descTiltRad,
        bool hasCostPatch,
        string costText,
        Font? costFont,
        Vector2 costPos,
        float costTiltRad,
        Vector2 cornerPos,
        bool harvestTowardBoss)
    {
        var vfx = new NCollagedPeelOffVfx
        {
            MouseFilter = MouseFilterEnum.Ignore,
            ProcessMode = ProcessModeEnum.Inherit,
            ZAsRelative = true,
            ZIndex = 0,
            _descStart = descPos,
            _costStart = costPos,
            _cornerStart = cornerPos,
            _descTilt = descTiltRad,
            _costTilt = costTiltRad,
            _harvestTowardBoss = harvestTowardBoss,
        };

        // Offset wrapper matching CollagedCardEffect's (-150, -211) card center!
        var frame = new Control
        {
            Position = new Vector2(-150f, -211f),
            Size = new Vector2(300f, 422f),
            MouseFilter = MouseFilterEnum.Ignore,
        };
        vfx.AddChild(frame);

        // 1. Description torn paper scrap piece (preserves exact pasted text as it flutters down!)
        var descRoot = new Control
        {
            Position = descPos,
            Size = descSize,
            PivotOffset = descSize * 0.5f,
            Rotation = descTiltRad,
            MouseFilter = MouseFilterEnum.Ignore,
        };
        var descBg = new TextureRect
        {
            Texture = NCollagedCardOverlay.LoadTex(descVariant == 0 ? NCollagedCardOverlay.DescPatchAPath : NCollagedCardOverlay.DescPatchBPath),
            ExpandMode = TextureRect.ExpandModeEnum.IgnoreSize,
            StretchMode = TextureRect.StretchModeEnum.Scale,
            Size = descSize,
            MouseFilter = MouseFilterEnum.Ignore,
        };
        descRoot.AddChild(descBg);

        var descText = new RichTextLabel
        {
            BbcodeEnabled = true,
            ScrollActive = false,
            FitContent = false,
            AutowrapMode = TextServer.AutowrapMode.WordSmart,
            Position = new Vector2(28f, 22f),
            Size = new Vector2(Mathf.Max(descSize.X - 56f, 120f), Mathf.Max(descSize.Y - 44f, 64f)),
            VerticalAlignment = VerticalAlignment.Center,
            MouseFilter = MouseFilterEnum.Ignore,
            Text = descTextBbcode,
        };
        descText.AddThemeColorOverride("default_color", new Color(0.14f, 0.095f, 0.07f, 1f));
        int peelFontSize = NCollagedCardOverlay.ChooseScrapFontSize(descTextBbcode);
        descText.AddThemeFontSizeOverride("normal_font_size", peelFontSize);
        descText.AddThemeFontSizeOverride("bold_font_size", peelFontSize + 1);
        if (descFont != null)
        {
            descText.AddThemeFontOverride("normal_font", descFont);
            descText.AddThemeFontOverride("bold_font", descFont);
        }
        descRoot.AddChild(descText);
        frame.AddChild(descRoot);
        vfx._descPiece = descRoot;

        // 2. Ransom-note energy cost cutout piece
        if (hasCostPatch)
        {
            var costRoot = new Control
            {
                Position = costPos,
                Size = new Vector2(96f, 96f),
                PivotOffset = new Vector2(48f, 48f),
                Rotation = costTiltRad,
                MouseFilter = MouseFilterEnum.Ignore,
            };
            var costBg = new TextureRect
            {
                Texture = NCollagedCardOverlay.LoadTex(NCollagedCardOverlay.CostPatchPath),
                ExpandMode = TextureRect.ExpandModeEnum.IgnoreSize,
                StretchMode = TextureRect.StretchModeEnum.KeepAspectCentered,
                Size = new Vector2(96f, 96f),
                MouseFilter = MouseFilterEnum.Ignore,
            };
            costRoot.AddChild(costBg);

            var costLbl = new Label
            {
                Position = new Vector2(8f, 16f),
                Size = new Vector2(80f, 68f),
                HorizontalAlignment = HorizontalAlignment.Center,
                VerticalAlignment = VerticalAlignment.Center,
                Text = costText,
                MouseFilter = MouseFilterEnum.Ignore,
            };
            costLbl.AddThemeColorOverride("font_color", new Color(0.13f, 0.085f, 0.06f, 1f));
            costLbl.AddThemeColorOverride("font_outline_color", new Color(0.95f, 0.90f, 0.78f, 0.75f));
            costLbl.AddThemeConstantOverride("outline_size", 3);
            costLbl.AddThemeFontSizeOverride("font_size", 42);
            if (costFont != null)
            {
                costLbl.AddThemeFontOverride("font", costFont);
            }
            costRoot.AddChild(costLbl);
            frame.AddChild(costRoot);
            vfx._costPiece = costRoot;
        }

        // 3. Crimson fabric corner scrap piece
        var corner = new TextureRect
        {
            Texture = NCollagedCardOverlay.LoadTex(NCollagedCardOverlay.CornerScrapPath),
            ExpandMode = TextureRect.ExpandModeEnum.IgnoreSize,
            StretchMode = TextureRect.StretchModeEnum.KeepAspectCentered,
            Position = cornerPos,
            Size = new Vector2(82f, 82f),
            PivotOffset = new Vector2(41f, 41f),
            MouseFilter = MouseFilterEnum.Ignore,
        };
        frame.AddChild(corner);
        vfx._cornerPiece = corner;

        // 4. Tiny torn Victorian scrapbook clippings loosening off the card corners!
        string[] scrapPaths =
        [
            NCollageTheatreStage.FlutterScrapATexPath,
            NCollageTheatreStage.FlutterScrapBTexPath,
            NCollageTheatreStage.MothCutoutTexPath,
            NCollageTheatreStage.StampCutoutTexPath,
        ];
        Vector2[] starts =
        [
            descPos + new Vector2(22f, 18f),
            descPos + new Vector2(descSize.X - 38f, descSize.Y - 22f),
            costPos + new Vector2(44f, 62f),
            cornerPos + new Vector2(26f, 36f),
        ];
        Vector2[] vels =
        [
            new Vector2(-46f, 145f),
            new Vector2(54f, 172f),
            new Vector2(-38f, 196f),
            new Vector2(62f, 138f),
        ];

        for (int i = 0; i < 4; i++)
        {
            var fleck = new TextureRect
            {
                Texture = NCollagedCardOverlay.LoadTex(scrapPaths[i]),
                ExpandMode = TextureRect.ExpandModeEnum.IgnoreSize,
                StretchMode = TextureRect.StretchModeEnum.KeepAspectCentered,
                Position = starts[i],
                Size = new Vector2(36f, 26f),
                PivotOffset = new Vector2(18f, 13f),
                MouseFilter = MouseFilterEnum.Ignore,
            };
            frame.AddChild(fleck);
            vfx._confettiPieces[i] = fleck;
            vfx._confettiStarts[i] = starts[i];
            vfx._confettiVels[i] = vels[i];
        }

        vfx.EvaluatePose(0f, force: true);
        return vfx;
    }

    public void SetDeterministicProgress(float? progress01)
    {
        _deterministicProgress = progress01.HasValue ? Mathf.Clamp(progress01.Value, 0f, 1f) : null;
        if (_deterministicProgress.HasValue)
        {
            EvaluatePose(_deterministicProgress.Value, force: true);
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

        EvaluatePose(progress, force: false);
    }

    private void EvaluatePose(float progress, bool force)
    {
        // Quantize to 10 FPS stepped stop-motion so paper-flutter reads crisply like Gekidan Inu Curry cutouts!
        float qProgress = MathF.Floor(progress * (DurationSec * PeelStopMotionFps)) / (DurationSec * PeelStopMotionFps);
        if (!force && qProgress == _lastQProgress)
            return;
        _lastQProgress = qProgress;
        float t = Mathf.Clamp(qProgress, 0f, 1f);

        // Phase 1 (0..0.16): tape pops loose with slight lift; Phase 2 (0.16..1.0): swaying paper flutter downward!
        float loosen = Mathf.Clamp(t / 0.16f, 0f, 1f);
        float fall = Mathf.Clamp((t - 0.14f) / 0.86f, 0f, 1f);
        float fallEase = fall * fall * 0.65f + fall * 0.35f;
        float alpha = 1.0f - Mathf.SmoothStep(0.62f, 1.0f, t);

        if (_descPiece != null && GodotObject.IsInstanceValid(_descPiece))
        {
            float swayX = _harvestTowardBoss
                ? fallEase * 168f + MathF.Sin(fall * MathF.Tau * 1.4f) * 26f
                : MathF.Sin(fall * MathF.Tau * 1.65f) * 44f - fallEase * 16f;
            float dropY = _harvestTowardBoss
                ? -fallEase * 145f - loosen * 8f
                : -loosen * 10f + fallEase * 215f;
            float flutterRot = _descTilt + (_harvestTowardBoss ? 0.32f * fallEase : MathF.Cos(fall * MathF.Tau * 1.65f) * 0.34f + loosen * 0.08f);
            // Subtle vertical foreshortening as the paper tumbles through air!
            float tumbleY = 1.0f - 0.22f * MathF.Abs(MathF.Sin(fall * MathF.PI * 2.1f));
            float popScale = 1.0f + MathF.Sin(loosen * MathF.PI) * 0.05f - fallEase * 0.08f;

            _descPiece.Position = _descStart + new Vector2(swayX, dropY);
            _descPiece.Rotation = flutterRot;
            _descPiece.Scale = new Vector2(popScale, popScale * tumbleY);
            _descPiece.Modulate = _harvestTowardBoss
                ? new Color(1.08f, 1.02f, 0.86f, alpha)
                : new Color(1f, 1f, 1f, alpha);
        }

        if (_costPiece != null && GodotObject.IsInstanceValid(_costPiece))
        {
            float cFall = Mathf.Clamp((t - 0.08f) / 0.92f, 0f, 1f);
            float cEase = cFall * cFall * 0.7f + cFall * 0.3f;
            float swayX = _harvestTowardBoss
                ? cEase * 210f
                : -MathF.Sin(cFall * MathF.Tau * 2.1f + 0.6f) * 34f - cEase * 28f;
            float dropY = _harvestTowardBoss
                ? -cEase * 110f
                : -loosen * 12f + cEase * 245f;
            float rot = _costTilt + (_harvestTowardBoss ? -0.55f * cEase : -cEase * 1.35f + MathF.Sin(cFall * 9f) * 0.32f);
            float tumbleX = 1.0f - 0.28f * MathF.Abs(MathF.Sin(cFall * MathF.PI * 2.6f));
            _costPiece.Position = _costStart + new Vector2(swayX, dropY);
            _costPiece.Rotation = rot;
            _costPiece.Scale = new Vector2(tumbleX, 1.0f - cEase * 0.12f);
            _costPiece.Modulate = new Color(1f, 1f, 1f, alpha);
        }

        if (_cornerPiece != null && GodotObject.IsInstanceValid(_cornerPiece))
        {
            float kFall = Mathf.Clamp((t - 0.11f) / 0.89f, 0f, 1f);
            float kEase = kFall * kFall * 0.68f + kFall * 0.32f;
            float swayX = _harvestTowardBoss ? kEase * 195f : MathF.Sin(kFall * MathF.Tau * 1.9f + 1.2f) * 38f + kEase * 34f;
            float dropY = _harvestTowardBoss ? -kEase * 155f : -loosen * 6f + kEase * 195f;
            _cornerPiece.Position = _cornerStart + new Vector2(swayX, dropY);
            _cornerPiece.Rotation = kEase * 1.85f;
            _cornerPiece.Modulate = new Color(1f, 1f, 1f, alpha);
        }

        for (int i = 0; i < _confettiPieces.Length; i++)
        {
            Control piece = _confettiPieces[i];
            if (piece == null || !GodotObject.IsInstanceValid(piece))
                continue;

            Vector2 vel = _confettiVels[i];
            if (_harvestTowardBoss)
            {
                vel = new Vector2(MathF.Abs(vel.X) + 145f, -MathF.Abs(vel.Y) * 0.85f);
            }

            float sway = MathF.Sin(fall * MathF.Tau * (2.0f + i * 0.45f) + i) * 24f;
            piece.Position = _confettiStarts[i] + new Vector2(vel.X * fallEase + sway, vel.Y * fallEase);
            piece.Rotation = (i % 2 == 0 ? 1f : -1f) * fallEase * (2.6f + i * 0.55f);
            piece.Modulate = new Color(1f, 1f, 1f, alpha * 0.92f);
        }
    }
}
