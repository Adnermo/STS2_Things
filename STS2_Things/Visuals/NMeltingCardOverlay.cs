using System;
using System.Collections.Generic;
using System.Runtime.CompilerServices;
using Godot;
using HarmonyLib;
using MegaCrit.Sts2.Core.Assets;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.Entities.Players;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Nodes.Cards;
using MegaCrit.Sts2.Core.Nodes.Combat;
using MegaCrit.Sts2.Core.Nodes.Rooms;
using MegaCrit.Sts2.Core.Nodes.Vfx.Cards;
using STS2_Things.Afflictions;
using STS2_Things.Config;

namespace STS2_Things.Visuals;

/// <summary>
/// Studio-grade realistic burning-paper hole &amp; progressive burn-to-ash overlay for the
/// <see cref="ThingsMelting"/> ("燃蚀" / "Smoldering") affliction.
/// Wraps <see cref="NCard.Body"/> (<c>CardContainer</c>) inside a 2x-supersampled transparent
/// <see cref="SubViewportContainer"/> + <see cref="SubViewport"/> (avoiding nested
/// <see cref="CanvasGroup"/> conflicts with vanilla <c>PortraitCanvasGroup</c>) driven by
/// <c>melting_paper_burn.gdshader</c> to punch a real physical transparent hole at an arbitrary
/// per-card position, paired with a sibling particle host rendering rising charcoal smoke wisps,
/// crisp pinprick glowing ember sparks, and fluttering burnt-paper ash flakes on top of the card.
/// </summary>
[GlobalClass]
public partial class NMeltingCardOverlay : Control
{
    public const string OverlayScenePath = "res://scenes/cards/overlays/afflictions/things_melting.tscn";
    public const string EffectScenePath = "res://scenes/vfx/ui/card/melting/melting_card_effect.tscn";
    public const string BurnShaderPath = "res://shaders/cards/melting_paper_burn.gdshader";
    public const string BurnLowPerfShaderPath = "res://shaders/cards/melting_paper_burn_lowperf.gdshader";
    public const string BurnMaterialPath = "res://materials/vfx/ui/card/melting/melting_paper_burn.tres";

    private const float ViewportVisualWidth = 380f;
    private const float ViewportVisualHeight = 500f;
    // Standard 1.5x supersampling (570x750) keeps card text & jagged ash edges razor crisp;
    // Low-Perf drops to 1.0x (380x500, -56% fillrate & VRAM) while preserving exact UV/hole alignment.
    private const float StandardSupersampleFactor = 1.5f;
    private const float LowPerfSupersampleFactor = 1.0f;
    private const float ViewportAspectRatio = ViewportVisualWidth / ViewportVisualHeight;
    private static float LiveParticleLowPerfRatio => ThingsPerfProfile.IsMobileHardware() ? 0.38f : 0.52f;
    private const int LiveParticleMinAmount = 4;

    private static readonly ConditionalWeakTable<NCard, NMeltingCardOverlay> s_activeOverlays = new();
    private static volatile int s_activeOverlayCount;

    private const string ViewportHostName = "MeltingBurnViewportHost";
    private const string ParticlesHostName = "MeltingBurnParticlesHost";

    private static readonly string[] s_requiredAssetPaths =
    [
        OverlayScenePath,
        EffectScenePath,
        BurnShaderPath,
        BurnMaterialPath,
    ];

    public static IReadOnlyList<string> RequiredAssetPaths => s_requiredAssetPaths;

    internal static readonly StringName TransientVfxMetaKey = "things_transient_vfx";

    private static readonly StringName ParamBurnCenter = "burn_center";
    private static readonly StringName ParamBurnRadius = "burn_radius";
    private static readonly StringName ParamEmberHeat = "ember_heat";
    private static readonly StringName ParamBurnSeed = "burn_seed";
    private static readonly StringName ParamTimeSec = "time_sec";
    private static readonly StringName ParamAspectRatio = "aspect_ratio";

    // Curated natural cardstock burn zones inside the 380x500 viewport UV space
    // (the 300x422 card spans u=[0.105..0.895], v=[0.078..0.922]). Strictly avoids
    // the top-left energy cost orb (u=[0.06..0.25], v=[0.05..0.21]) while distributing
    // authentic arbitrary burn holes across art, corners, and paper margins.
    private static readonly (float UMin, float UMax, float VMin, float VMax)[] s_burnZones =
    [
        (0.24f, 0.36f, 0.31f, 0.42f), // 0: Mid-upper left art edge (below energy orb)
        (0.20f, 0.30f, 0.70f, 0.84f), // 1: Lower-left margin / corner
        (0.68f, 0.81f, 0.44f, 0.58f), // 2: Mid-right portrait / plaque seam
        (0.42f, 0.58f, 0.28f, 0.41f), // 3: Upper-mid portrait interior
        (0.69f, 0.81f, 0.70f, 0.84f), // 4: Lower-right frame / corner
        (0.20f, 0.31f, 0.40f, 0.54f), // 5: Mid-left border / portrait edge
        (0.40f, 0.60f, 0.78f, 0.86f), // 6: Lower-mid bottom paper margin
        (0.66f, 0.79f, 0.25f, 0.38f), // 7: Upper-right art / frame edge
    ];

    private Control? _animDriver;
    private AnimationPlayer? _animPlayer;

    private readonly record struct SubtreeOwnerEntry(Node Node, Node Owner, bool UniqueNameInOwner);

    private NCard? _cardNode;
    private Control? _body;
    private Node? _originalBodyOwner;
    private List<SubtreeOwnerEntry>? _bodySubtreeOwners;
    private Vector2 _originalBodyPosition;

    private SubViewportContainer? _viewportHost;
    private SubViewport? _subViewport;
    private Control? _cardOriginPivot;
    private ShaderMaterial? _burnMat;
    private NCard? _registeredCard;
    private bool _subscribedPerfProfile;
    private int _pendingViewportFrames;
    private bool _viewportRenderedOnce;
    private bool _viewportRenderQueued;
    private ulong _viewportRenderQueuedFrame;

    private Control? _particlesHost;
    private Control? _particleEffect;
    private GpuParticles2D? _smokeWisps;
    private GpuParticles2D? _emberSparks;
    private GpuParticles2D? _charAshFlakes;
    private GpuParticles2D? _burnAwayAshBurst;
    private GpuParticles2D? _quenchSmokePuff;

    private const string MetaBaseFixedFps = "things_base_fixed_fps";
    private bool _isReparenting;
    private bool _hadMeltingAfflictionAtAttach;
    private bool _hasExplicitPlacement;
    private bool _hasDeterministicBurnOverride;
    private bool _ashBurstTriggered;
    private bool _visibilityHooked;

    private Vector2 _burnCenterUv = new(0.72f, 0.34f);
    private float _burnSeed = 1.73f;
    private float _burnRadius = 0.078f;
    private float _emberHeat = 1.0f;
    private float _ashBurstWeight;
    private float _smokeIntensity = 1.0f;
    private float _urgency = 0.35f;
    private float _explicitUrgency = 0.35f;
    private float _elapsed;
    private float? _deterministicTime;
    private float _lastRingRadiusPx = -1f;
    private Vector2 _lastUploadedCenter = new(-1f, -1f);
    private float _lastUploadedRadius = -1f;
    private float _lastUploadedHeat = -1f;
    private float _lastUploadedSeed = -1f;
    private float _lastUploadedTime = -2f;
    private float _lastSparkAlpha = -1f;

    public Vector2 BurnCenterUv => _burnCenterUv;
    public float BurnSeed => _burnSeed;
    public float CurrentBurnRadius => _burnRadius;
    public float CurrentEmberHeat => _emberHeat;
    public bool IsBurnViewportAttached => _viewportHost != null && GodotObject.IsInstanceValid(_viewportHost);

    public override void _EnterTree()
    {
        if (_isReparenting)
            return;

        EnsureVisibilitySubscribed();
        if (_viewportHost != null && GodotObject.IsInstanceValid(_viewportHost))
        {
            if (_cardNode != null && GodotObject.IsInstanceValid(_cardNode))
                RegisterActiveOverlay(_cardNode);
            SubscribePerfProfile();
            SyncPerfProfile();
            MarkCardContentDirty(1);
        }
        SyncProcessState();
    }

    public override void _Ready()
    {
        MouseFilter = MouseFilterEnum.Ignore;

        _animDriver = GetNodeOrNull<Control>("MeltingEffect");
        _animPlayer = GetNodeOrNull<AnimationPlayer>("MeltingEffect/AnimationPlayer");

        _cardNode = FindAncestorCard();
        if (!_hasExplicitPlacement)
            (_burnCenterUv, _burnSeed) = ComputeBurnPlacement(_cardNode, _cardNode?.Model, GetInstanceId());

        EnsureVisibilitySubscribed();

        SyncStateFromAnimDriver();
        SyncProcessState();
        CallDeferred(nameof(AttachBurnViewport));
    }

    private void EnsureVisibilitySubscribed()
    {
        if (_visibilityHooked)
            return;
        _visibilityHooked = true;
        VisibilityChanged += OnVisibilityChanged;
    }

    public override void _ExitTree()
    {
        if (_isReparenting)
            return;

        if (_visibilityHooked)
        {
            _visibilityHooked = false;
            VisibilityChanged -= OnVisibilityChanged;
        }
        UnsubscribePerfProfile();
        UnregisterActiveOverlay();

        SubViewportContainer? viewportHost = _viewportHost;
        Control? particlesHost = _particlesHost;
        if (viewportHost == null && particlesHost == null)
            return;

        NMeltingCardOverlay overlay = this;
        NCard? cardNode = _cardNode;
        Control? body = _body;
        SubViewport? subViewport = _subViewport;
        Node? originalOwner = _originalBodyOwner;
        List<SubtreeOwnerEntry>? subtreeOwners = _bodySubtreeOwners;
        Vector2 originalPos = _originalBodyPosition;

        // Never mutate parent child lists synchronously inside NOTIFICATION_EXIT_TREE:
        // transient Reparent() calls (such as NPlayerHand.StartCardPlay -> holder.Reparent(this))
        // invoke _ExitTree while every ancestor still reports IsInsideTree()==true with data.blocked > 0.
        // Use a standalone Callable so teardown still executes even if this overlay is freed before idle.
        Callable.From(() => ResolveDeferredExit(
            overlay,
            cardNode,
            body,
            viewportHost,
            subViewport,
            particlesHost,
            originalOwner,
            subtreeOwners,
            originalPos)).CallDeferred();
    }

    public override void _Process(double delta)
    {
        if (_hadMeltingAfflictionAtAttach &&
            _cardNode != null &&
            GodotObject.IsInstanceValid(_cardNode) &&
            _cardNode.Model != null &&
            _cardNode.Model.Affliction is not ThingsMelting)
        {
            DetachBurnViewport();
            return;
        }

        bool awaitingViewport = _pendingViewportFrames > 0 ||
                                (_viewportRenderQueued && !_viewportRenderedOnce);

        if (!_deterministicTime.HasValue && !_hasDeterministicBurnOverride && !IsVisibleInTree() && !awaitingViewport)
        {
            SetProcess(false);
            return;
        }

        if (_viewportRenderQueued && !_viewportRenderedOnce && Engine.GetProcessFrames() > _viewportRenderQueuedFrame)
        {
            _viewportRenderQueued = false;
            _viewportRenderedOnce = true;
        }

        if (_pendingViewportFrames > 0 && _subViewport != null && GodotObject.IsInstanceValid(_subViewport))
        {
            QueueOneShotViewportRender();
            _pendingViewportFrames--;
        }

        if (!_deterministicTime.HasValue)
            _elapsed += (float)delta;

        if (!_hasDeterministicBurnOverride)
        {
            if (!_deterministicTime.HasValue)
                UpdateLiveUrgency((float)delta);
            SyncStateFromAnimDriver();
        }

        ApplyAllVisualParameters();
        SyncProcessState();
    }

    private void OnVisibilityChanged()
    {
        SyncProcessState();
    }

    private void SyncProcessState()
    {
        bool awaitingViewport = _pendingViewportFrames > 0 ||
                                (_viewportRenderQueued && !_viewportRenderedOnce);
        bool liveRunning = !_deterministicTime.HasValue &&
                           !_hasDeterministicBurnOverride &&
                           IsInsideTree() &&
                           IsVisibleInTree();
        SetProcess(liveRunning || awaitingViewport);
    }

    public void MarkCardContentDirty(int frames = 2)
    {
        if (frames <= 0)
            return;

        if (frames > _pendingViewportFrames)
            _pendingViewportFrames = frames;

        if ((_deterministicTime.HasValue || _hasDeterministicBurnOverride) &&
            _subViewport != null &&
            GodotObject.IsInstanceValid(_subViewport))
        {
            QueueOneShotViewportRender();
        }
        SetProcess(true);
    }

    private void QueueOneShotViewportRender()
    {
        if (_subViewport == null || !GodotObject.IsInstanceValid(_subViewport))
            return;

        _subViewport.RenderTargetUpdateMode = SubViewport.UpdateMode.Once;
        if (!_viewportRenderedOnce && !_viewportRenderQueued)
        {
            _viewportRenderQueued = true;
            _viewportRenderQueuedFrame = Engine.GetProcessFrames();
        }
    }

    private bool HasViewportRasterized()
    {
        if (_viewportRenderedOnce)
            return true;

        if (_viewportRenderQueued &&
            _subViewport != null &&
            GodotObject.IsInstanceValid(_subViewport) &&
            _subViewport.IsInsideTree() &&
            Engine.GetProcessFrames() > _viewportRenderQueuedFrame)
        {
            _viewportRenderQueued = false;
            _viewportRenderedOnce = true;
            return true;
        }

        return false;
    }

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    internal static void NotifyCardContentChanged(NCard? cardNode)
    {
        if (s_activeOverlayCount <= 0 || cardNode == null)
            return;

        if (s_activeOverlays.TryGetValue(cardNode, out NMeltingCardOverlay? overlay) &&
            GodotObject.IsInstanceValid(overlay) &&
            !overlay.IsQueuedForDeletion())
        {
            overlay.MarkCardContentDirty(2);
        }
    }

    private void RegisterActiveOverlay(NCard cardNode)
    {
        if (_registeredCard != null)
        {
            if (ReferenceEquals(_registeredCard, cardNode))
                return;
            UnregisterActiveOverlay();
        }

        s_activeOverlays.AddOrUpdate(cardNode, this);
        _registeredCard = cardNode;
        s_activeOverlayCount = s_activeOverlayCount + 1;
    }

    private void UnregisterActiveOverlay()
    {
        NCard? registered = _registeredCard;
        if (registered == null)
            return;

        _registeredCard = null;
        if (s_activeOverlays.TryGetValue(registered, out NMeltingCardOverlay? current) && ReferenceEquals(current, this))
            s_activeOverlays.Remove(registered);

        int next = s_activeOverlayCount - 1;
        s_activeOverlayCount = next > 0 ? next : 0;
    }

    private void SubscribePerfProfile()
    {
        if (_subscribedPerfProfile)
            return;
        _subscribedPerfProfile = true;
        ThingsPerfProfile.Changed += OnPerfProfileChanged;
    }

    private void UnsubscribePerfProfile()
    {
        if (!_subscribedPerfProfile)
            return;
        _subscribedPerfProfile = false;
        ThingsPerfProfile.Changed -= OnPerfProfileChanged;
    }

    private void OnPerfProfileChanged()
    {
        if (!GodotObject.IsInstanceValid(this) || IsQueuedForDeletion())
            return;
        SyncPerfProfile();
    }

    private void SyncPerfProfile()
    {
        if (_burnMat != null && GodotObject.IsInstanceValid(_burnMat))
        {
            if (ThingsPerfProfile.SyncMaterialShaderVariant(_burnMat, BurnShaderPath, BurnLowPerfShaderPath))
            {
                _burnMat.SetShaderParameter(ParamAspectRatio, ViewportAspectRatio);
                ResetUploadedUniformCache();
            }
        }

        ApplyLiveParticleScaling();

        if (_viewportHost != null && GodotObject.IsInstanceValid(_viewportHost) &&
            _subViewport != null && GodotObject.IsInstanceValid(_subViewport))
        {
            (float factor, int renderW, int renderH) = GetViewportRenderMetrics();
            var targetSizeI = new Vector2I(renderW, renderH);
            if (_subViewport.Size != targetSizeI)
            {
                _subViewport.Size = targetSizeI;
                var targetSize = new Vector2(renderW, renderH);
                _viewportHost.Size = targetSize;
                _viewportHost.CustomMinimumSize = targetSize;
                _viewportHost.Scale = new Vector2(1f / factor, 1f / factor);
                if (_cardOriginPivot != null && GodotObject.IsInstanceValid(_cardOriginPivot))
                {
                    _cardOriginPivot.Position = new Vector2(renderW * 0.5f, renderH * 0.5f);
                    _cardOriginPivot.Scale = new Vector2(factor, factor);
                }

                MarkCardContentDirty(2);
            }
        }

        ApplyAllVisualParameters();
    }

    private void ApplyLiveParticleScaling()
    {
        ThingsPerfProfile.ApplyParticleScale(_smokeWisps, LiveParticleLowPerfRatio, LiveParticleMinAmount);
        ThingsPerfProfile.ApplyParticleScale(_emberSparks, LiveParticleLowPerfRatio, LiveParticleMinAmount);
        ThingsPerfProfile.ApplyParticleScale(_charAshFlakes, LiveParticleLowPerfRatio, LiveParticleMinAmount);
        ApplyParticleFixedFps(_smokeWisps);
        ApplyParticleFixedFps(_emberSparks);
        ApplyParticleFixedFps(_charAshFlakes);
        ApplyParticleFixedFps(_burnAwayAshBurst);
        ApplyParticleFixedFps(_quenchSmokePuff);
    }

    private static void ApplyParticleFixedFps(GpuParticles2D? gpu)
    {
        if (gpu == null || !GodotObject.IsInstanceValid(gpu))
            return;

        if (!gpu.HasMeta(MetaBaseFixedFps))
            gpu.SetMeta(MetaBaseFixedFps, gpu.FixedFps);
        int baseFps = (int)gpu.GetMeta(MetaBaseFixedFps);
        gpu.FixedFps = ThingsPerfProfile.IsLowPerfEnabled
            ? (baseFps <= 0 ? 30 : Math.Min(baseFps, 30))
            : baseFps;
    }

    private void ResetUploadedUniformCache()
    {
        _lastUploadedCenter = new(-1f, -1f);
        _lastUploadedRadius = -1f;
        _lastUploadedHeat = -1f;
        _lastUploadedSeed = -1f;
        _lastUploadedTime = -2f;
    }

    private static (float Factor, int Width, int Height) GetViewportRenderMetrics()
    {
        float factor = ThingsPerfProfile.IsLowPerfEnabled ? LowPerfSupersampleFactor : StandardSupersampleFactor;
        int width = (int)MathF.Round(ViewportVisualWidth * factor);
        int height = (int)MathF.Round(ViewportVisualHeight * factor);
        return (factor, width, height);
    }

    public void SetDeterministicTime(float? timeSeconds)
    {
        _deterministicTime = timeSeconds;
        if (!_hasDeterministicBurnOverride)
            SyncStateFromAnimDriver();
        MarkCardContentDirty(1);
        ApplyAllVisualParameters();
        SyncProcessState();
    }

    public void SetDeterministicBurn(
        float burnRadius,
        float emberHeat = 1.0f,
        float? timeSeconds = null,
        Vector2? burnCenterUv = null,
        float? burnSeed = null)
    {
        _hasDeterministicBurnOverride = true;
        if (_animPlayer != null && GodotObject.IsInstanceValid(_animPlayer))
            _animPlayer.Stop();

        _burnRadius = Mathf.Clamp(burnRadius, 0f, 1.8f);
        _emberHeat = Mathf.Clamp(emberHeat, 0f, 1.5f);
        _smokeIntensity = _burnRadius > 0.01f && _burnRadius < 1.38f ? 1.0f : 0.0f;
        _ashBurstWeight = _burnRadius > 0.24f && _burnRadius < 1.32f ? 0.85f : 0.0f;

        if (timeSeconds.HasValue)
            _deterministicTime = timeSeconds.Value;

        if (burnCenterUv.HasValue)
        {
            _burnCenterUv = burnCenterUv.Value;
            _hasExplicitPlacement = true;
        }

        if (burnSeed.HasValue)
            _burnSeed = burnSeed.Value;

        if (_viewportHost == null && IsInsideTree() && !IsQueuedForDeletion())
            CallDeferred(nameof(AttachBurnViewport));

        MarkCardContentDirty(1);
        ApplyAllVisualParameters();
    }

    public void SetUrgency(float urgency)
    {
        float clamped = Mathf.Clamp(urgency, 0f, 1f);
        _explicitUrgency = clamped;
        _urgency = clamped;
        ApplyAllVisualParameters();
    }

    public static Vector2? GetBurnHoleGlobalPosition(CardModel card)
    {
        if (card == null)
            return null;
        if (NCard.FindOnTable(card) is not { } cardNode ||
            !GodotObject.IsInstanceValid(cardNode) ||
            !cardNode.IsInsideTree())
        {
            return null;
        }

        NMeltingCardOverlay? existing = FindOverlayOnCard(cardNode);
        Vector2 burnCenterUv = existing != null
            ? existing._burnCenterUv
            : ComputeBurnPlacement(cardNode, card, cardNode.GetInstanceId()).CenterUv;
        return cardNode.GetGlobalTransform() * BurnUvToCardLocal(burnCenterUv);
    }

    private void UpdateLiveUrgency(float dt)
    {
        float target = _explicitUrgency;
        if (_cardNode != null &&
            GodotObject.IsInstanceValid(_cardNode) &&
            _cardNode.Model is { } card &&
            card.Pile?.Type == PileType.Hand)
        {
            PlayerCombatState? pcs = card.Owner?.PlayerCombatState;
            if (pcs != null)
            {
                if (pcs.Energy <= 0)
                {
                    target = MathF.Max(target, 0.85f);
                }
                else if (!card.EnergyCost.CostsX)
                {
                    int resolvedCost = Math.Max(0, card.EnergyCost.GetWithModifiers(CostModifiers.All));
                    if (resolvedCost > pcs.Energy)
                        target = MathF.Max(target, 0.72f);
                }
            }

            NEndTurnButton? endTurnBtn = NCombatRoom.Instance?.Ui?.EndTurnButton;
            if (endTurnBtn != null &&
                GodotObject.IsInstanceValid(endTurnBtn) &&
                endTurnBtn.IsVisibleInTree())
            {
                Viewport? vp = endTurnBtn.GetViewport();
                if (vp != null && endTurnBtn.GetGlobalRect().HasPoint(vp.GetMousePosition()))
                    target = 1.0f;
            }
        }

        float rate = target > _urgency ? 4.8f : 2.6f;
        _urgency = Mathf.MoveToward(_urgency, Mathf.Clamp(target, 0f, 1f), dt * rate);
    }

    public static void RefreshUrgency(CardModel card, float urgency)
    {
        if (card == null)
            return;
        if (NCard.FindOnTable(card) is not { } cardNode || !GodotObject.IsInstanceValid(cardNode))
            return;
        if (cardNode.OverlayContainer is not { } container || !GodotObject.IsInstanceValid(container))
            return;

        RefreshUrgencyInSubtree(container, urgency);
    }

    private static void RefreshUrgencyInSubtree(Node root, float urgency)
    {
        if (!GodotObject.IsInstanceValid(root))
            return;

        if (root is NMeltingCardOverlay overlay)
            overlay.SetUrgency(urgency);

        int count = root.GetChildCount();
        for (int i = 0; i < count; i++)
            RefreshUrgencyInSubtree(root.GetChild(i), urgency);
    }

    public void AttachBurnViewport()
    {
        if (_isReparenting || !IsInsideTree() || IsQueuedForDeletion())
            return;

        if (_viewportHost != null && GodotObject.IsInstanceValid(_viewportHost))
        {
            ApplyAllVisualParameters();
            return;
        }

        _cardNode ??= FindAncestorCard();
        if (_cardNode == null || !GodotObject.IsInstanceValid(_cardNode) || _cardNode.IsQueuedForDeletion())
            return;

        Control? body = _cardNode.Body;
        if (body == null || !GodotObject.IsInstanceValid(body) || body.IsQueuedForDeletion())
            return;

        // Never reparent Body while vanilla NCardExhaustQuickVfx is mounted inside it:
        // RemoveChild(body) fires NCardExhaustQuickVfx._ExitTree() with _isFinishing == false,
        // prematurely freeing NCard back to NodePool<NCard> (F2 #82928353 / #64302603).
        if (HasActiveExhaustQuickVfx(_cardNode, body))
            return;

        // If an older overlay on the same card queued a deferred unwrap this frame (same-frame
        // clear + re-afflict), evacuate its stale host before attaching ours.
        if (body.GetParent() != _cardNode)
            EnsureUnwrapped(_cardNode, exceptOverlay: this);

        // Guard against double-wrapping if Body is still owned by an unrelated viewport
        if (body.GetParent() != _cardNode)
            return;

        // Clean any stale orphaned hosts left on a pooled card before attaching
        CleanupOrphanedHost(_cardNode, ViewportHostName);
        CleanupOrphanedHost(_cardNode, ParticlesHostName);

        if (!_hasExplicitPlacement)
            (_burnCenterUv, _burnSeed) = ComputeBurnPlacement(_cardNode, _cardNode.Model, GetInstanceId());

        _hadMeltingAfflictionAtAttach = _cardNode.Model?.Affliction is ThingsMelting;

        int originalBodyIndex = body.GetIndex();
        Node? originalBodyOwner = body.Owner;
        Vector2 originalBodyPos = body.Position;

        (float supersample, int renderWidth, int renderHeight) = GetViewportRenderMetrics();

        ShaderMaterial burnMat = CreateBurnShaderMaterial(
            _burnCenterUv,
            _burnSeed,
            _burnRadius,
            _emberHeat,
            _deterministicTime ?? -1.0f);

        var viewportHost = new SubViewportContainer
        {
            Name = ViewportHostName,
            MouseFilter = MouseFilterEnum.Ignore,
            Stretch = false,
            TextureFilter = TextureFilterEnum.Linear,
            Position = new Vector2(-ViewportVisualWidth * 0.5f, -ViewportVisualHeight * 0.5f),
            Size = new Vector2(renderWidth, renderHeight),
            CustomMinimumSize = new Vector2(renderWidth, renderHeight),
            Scale = new Vector2(1f / supersample, 1f / supersample),
            PivotOffset = Vector2.Zero,
            Material = burnMat,
        };
        viewportHost.SetMeta("things_orig_body_pos", originalBodyPos);

        var subViewport = new SubViewport
        {
            Name = "MeltingBurnSubViewport",
            Size = new Vector2I(renderWidth, renderHeight),
            TransparentBg = true,
            Disable3D = true,
            GuiDisableInput = true,
            CanvasItemDefaultTextureFilter = Viewport.DefaultCanvasItemTextureFilter.Linear,
            RenderTargetUpdateMode = SubViewport.UpdateMode.Once,
        };

        // Preserve NCard's exact Control rect (Size / origin) while centering and supersampling
        // directly on CardOriginPivot (avoids calling SubViewport.CanvasTransform before tree entry).
        var cardOriginPivot = new Control
        {
            Name = "CardOriginPivot",
            MouseFilter = MouseFilterEnum.Ignore,
            Position = new Vector2(renderWidth * 0.5f, renderHeight * 0.5f),
            Scale = new Vector2(supersample, supersample),
            PivotOffset = Vector2.Zero,
            Size = _cardNode.Size,
        };

        subViewport.AddChild(cardOriginPivot);
        viewportHost.AddChild(subViewport);
        _cardNode.AddChild(viewportHost);
        _cardNode.MoveChild(viewportHost, Mathf.Clamp(originalBodyIndex, 0, Math.Max(0, _cardNode.GetChildCount() - 1)));

        // Snapshot Owner + UniqueNameInOwner for the entire Body subtree BEFORE RemoveChild(body):
        // Godot 4's Node::_clean_up_owner clears data.owner (and unregisters %UniqueName entries such
        // as %EnergyIcon / %EnergyLabel from NCard's owned_unique_nodes map) on every descendant.
        List<SubtreeOwnerEntry> subtreeOwners = CaptureSubtreeOwners(body);

        _body = body;
        _originalBodyOwner = originalBodyOwner;
        _bodySubtreeOwners = subtreeOwners;
        _originalBodyPosition = originalBodyPos;
        _viewportHost = viewportHost;
        _subViewport = subViewport;
        _cardOriginPivot = cardOriginPivot;
        _burnMat = burnMat;
        _pendingViewportFrames = 2;
        _viewportRenderedOnce = false;
        _viewportRenderQueued = IsVisibleInTree();
        _viewportRenderQueuedFrame = _viewportRenderQueued ? Engine.GetProcessFrames() : 0UL;

        _isReparenting = true;
        try
        {
            _cardNode.RemoveChild(body);
            cardOriginPivot.AddChild(body);
            body.Position = originalBodyPos;
            RestoreSubtreeOwners(body, primary: subtreeOwners, fallback: null, fallbackRootOwner: originalBodyOwner);
        }
        finally
        {
            _isReparenting = false;
        }

        var particlesHost = new Control
        {
            Name = ParticlesHostName,
            MouseFilter = MouseFilterEnum.Ignore,
            Position = Vector2.Zero,
            ZIndex = 0,
        };
        _cardNode.AddChild(particlesHost);
        int hostIdx = viewportHost.GetIndex();
        if (particlesHost.GetIndex() > hostIdx + 1)
            _cardNode.MoveChild(particlesHost, hostIdx + 1);

        _particlesHost = particlesHost;
        RegisterActiveOverlay(_cardNode);
        SubscribePerfProfile();
        MountLiveParticles(particlesHost);
        ApplyAllVisualParameters();
    }

    private const int MaxDeferredRestoreRetries = 8;

    private static void ResolveDeferredExit(
        NMeltingCardOverlay overlay,
        NCard? cardNode,
        Control? body,
        SubViewportContainer? viewportHost,
        SubViewport? subViewport,
        Control? particlesHost,
        Node? originalOwner,
        IReadOnlyList<SubtreeOwnerEntry>? subtreeOwners,
        Vector2 originalPos)
    {
        bool overlayAlive = GodotObject.IsInstanceValid(overlay) && !overlay.IsQueuedForDeletion();
        bool cardAlive = cardNode != null && GodotObject.IsInstanceValid(cardNode) && !cardNode.IsQueuedForDeletion();
        bool hostStillOwnedByOverlay = overlayAlive &&
            ((viewportHost != null && ReferenceEquals(overlay._viewportHost, viewportHost)) ||
             (particlesHost != null && ReferenceEquals(overlay._particlesHost, particlesHost)));

        // Transient reparent (e.g. hand -> play drag -> back to hand / play queue): keep the burn
        // viewport seamlessly attached with its exact burn placement and live animation state.
        if (hostStillOwnedByOverlay &&
            cardAlive &&
            overlay.IsInsideTree() &&
            cardNode!.IsInsideTree() &&
            cardNode.OverlayContainer != null &&
            GodotObject.IsInstanceValid(cardNode.OverlayContainer) &&
            overlay.GetParent() == cardNode.OverlayContainer &&
            (!overlay._hadMeltingAfflictionAtAttach || cardNode.Model == null || cardNode.Model.Affliction is ThingsMelting))
        {
            overlay.RegisterActiveOverlay(cardNode);
            overlay.SubscribePerfProfile();
            overlay.MarkCardContentDirty(1);
            return;
        }

        if (hostStillOwnedByOverlay)
        {
            // Already running on deferred idle (data.blocked == 0); unwrap directly even if card is detached.
            overlay.DetachBurnViewport(forceSynchronous: true);
            return;
        }

        RestoreCardBodyStatic(
            cardNode,
            body,
            viewportHost,
            subViewport,
            particlesHost,
            originalOwner,
            originalPos,
            retryCount: 0,
            fallbackSubtreeOwners: subtreeOwners);
    }

    internal static void EnsureUnwrapped(NCard? cardNode, NMeltingCardOverlay? exceptOverlay = null)
    {
        if (cardNode == null || !GodotObject.IsInstanceValid(cardNode) || cardNode.IsQueuedForDeletion())
            return;

        if (cardNode.OverlayContainer is { } overlayContainer && GodotObject.IsInstanceValid(overlayContainer))
        {
            for (int i = overlayContainer.GetChildCount() - 1; i >= 0; i--)
            {
                if (overlayContainer.GetChild(i) is NMeltingCardOverlay overlay &&
                    !ReferenceEquals(overlay, exceptOverlay) &&
                    GodotObject.IsInstanceValid(overlay) &&
                    (overlay._viewportHost != null || overlay._particlesHost != null))
                {
                    overlay.DetachBurnViewport(forceSynchronous: true);
                }
            }
        }

        SubViewportContainer? staleHost = cardNode.GetNodeOrNull<SubViewportContainer>(ViewportHostName);
        Control? staleParticles = cardNode.GetNodeOrNull<Control>(ParticlesHostName);
        if (staleHost != null && GodotObject.IsInstanceValid(staleHost) && !staleHost.IsQueuedForDeletion())
        {
            if (exceptOverlay != null && ReferenceEquals(exceptOverlay._viewportHost, staleHost))
                return;

            SubViewport? staleViewport = staleHost.GetNodeOrNull<SubViewport>("MeltingBurnSubViewport");
            Vector2 origPos = staleHost.HasMeta("things_orig_body_pos")
                ? staleHost.GetMeta("things_orig_body_pos").AsVector2()
                : Vector2.Zero;
            RestoreCardBodyStatic(
                cardNode,
                cardNode.Body,
                staleHost,
                staleViewport,
                staleParticles != null && (exceptOverlay == null || !ReferenceEquals(exceptOverlay._particlesHost, staleParticles))
                    ? staleParticles
                    : null,
                cardNode,
                origPos,
                retryCount: 0);
        }
        else if (staleParticles != null &&
                 GodotObject.IsInstanceValid(staleParticles) &&
                 !staleParticles.IsQueuedForDeletion() &&
                 (exceptOverlay == null || !ReferenceEquals(exceptOverlay._particlesHost, staleParticles)))
        {
            CleanupOrphanedHost(cardNode, ParticlesHostName);
        }
    }

    public void DetachBurnViewport() => DetachBurnViewport(forceSynchronous: false);

    private void DetachBurnViewport(bool forceSynchronous)
    {
        if (_isReparenting)
            return;

        NCard? cardNode = _cardNode;
        Control? body = _body;
        SubViewportContainer? viewportHost = _viewportHost;
        SubViewport? subViewport = _subViewport;
        Control? particlesHost = _particlesHost;
        Node? originalOwner = _originalBodyOwner;
        List<SubtreeOwnerEntry>? subtreeOwners = _bodySubtreeOwners;
        Vector2 originalPos = _originalBodyPosition;

        UnsubscribePerfProfile();
        UnregisterActiveOverlay();

        _viewportHost = null;
        _subViewport = null;
        _cardOriginPivot = null;
        _burnMat = null;
        _particlesHost = null;
        _particleEffect = null;
        _smokeWisps = null;
        _emberSparks = null;
        _charAshFlakes = null;
        _burnAwayAshBurst = null;
        _quenchSmokePuff = null;
        _body = null;
        _bodySubtreeOwners = null;
        _pendingViewportFrames = 0;
        _viewportRenderedOnce = false;
        _viewportRenderQueued = false;
        _viewportRenderQueuedFrame = 0UL;
        _lastRingRadiusPx = -1f;
        ResetUploadedUniformCache();
        _lastSparkAlpha = -1f;

        if (viewportHost == null && particlesHost == null)
            return;

        bool canRestoreSynchronously =
            cardNode != null &&
            GodotObject.IsInstanceValid(cardNode) &&
            !cardNode.IsQueuedForDeletion() &&
            (forceSynchronous || cardNode.IsInsideTree());

        if (canRestoreSynchronously)
        {
            _isReparenting = true;
            try
            {
                RestoreCardBodyStatic(
                    cardNode,
                    body,
                    viewportHost,
                    subViewport,
                    particlesHost,
                    originalOwner,
                    originalPos,
                    retryCount: 0,
                    fallbackSubtreeOwners: subtreeOwners);
            }
            finally
            {
                _isReparenting = false;
            }
        }
        else
        {
            // Card itself is exiting the tree (e.g. pooled or scene teardown): defer unwrapping so we
            // never mutate cardNode's child vector mid-NOTIFICATION_EXIT_TREE traversal.
            Callable.From(() => RestoreCardBodyStatic(
                cardNode,
                body,
                viewportHost,
                subViewport,
                particlesHost,
                originalOwner,
                originalPos,
                retryCount: 0,
                fallbackSubtreeOwners: subtreeOwners)).CallDeferred();
        }
    }

    private static void RestoreCardBodyStatic(
        NCard? cardNode,
        Control? body,
        SubViewportContainer? viewportHost,
        SubViewport? subViewport,
        Control? particlesHost,
        Node? originalOwner,
        Vector2 originalPos,
        int retryCount = 0,
        IReadOnlyList<SubtreeOwnerEntry>? fallbackSubtreeOwners = null)
    {
        bool cardAlive = cardNode != null && GodotObject.IsInstanceValid(cardNode) && !cardNode.IsQueuedForDeletion();
        bool bodyAlive = body != null && GodotObject.IsInstanceValid(body) && !body.IsQueuedForDeletion();
        bool viewportAlive = subViewport != null && GodotObject.IsInstanceValid(subViewport);
        bool hostAlive = viewportHost != null && GodotObject.IsInstanceValid(viewportHost);

        if (cardAlive && bodyAlive && viewportAlive && subViewport!.IsAncestorOf(body!))
        {
            // Never RemoveChild(body) while a live NCardExhaustQuickVfx sits inside body:
            // removing it from the scene tree fires NCardExhaustQuickVfx._ExitTree() early
            // with _isFinishing == false, double-freeing NCard back into NodePool<NCard>.
            // Wait until the 0.4s exhaust VFX detaches itself (or CardPoolCleanupGuard runs).
            if (HasActiveExhaustQuickVfx(cardNode, body))
            {
                if (retryCount < MaxDeferredRestoreRetries && cardNode!.IsInsideTree())
                {
                    SceneTreeTimer? waitTimer = cardNode.GetTree()?.CreateTimer(0.12, processAlways: true);
                    if (waitTimer != null)
                    {
                        waitTimer.Timeout += () => RestoreCardBodyStatic(
                            cardNode,
                            body,
                            viewportHost,
                            subViewport,
                            particlesHost,
                            originalOwner,
                            originalPos,
                            retryCount + 1,
                            fallbackSubtreeOwners);
                    }
                }
                return;
            }

            int restoreIdx = hostAlive && viewportHost!.GetParent() == cardNode
                ? viewportHost.GetIndex()
                : 0;

            List<SubtreeOwnerEntry> liveSubtreeOwners = CaptureSubtreeOwners(body!);
            Node? bodyParent = body!.GetParent();
            if (bodyParent != null && bodyParent != cardNode)
                bodyParent.RemoveChild(body);
            if (body.GetParent() == null)
                cardNode!.AddChild(body);
            if (body.GetParent() == cardNode)
            {
                cardNode!.MoveChild(body, Mathf.Clamp(restoreIdx, 0, Math.Max(0, cardNode.GetChildCount() - 1)));
                body.Position = originalPos;
                RestoreSubtreeOwners(
                    body,
                    primary: liveSubtreeOwners,
                    fallback: fallbackSubtreeOwners,
                    fallbackRootOwner: originalOwner ?? cardNode);
            }
        }

        bool bodyStillInsideHost = cardAlive && hostAlive &&
            ((bodyAlive && viewportHost!.IsAncestorOf(body!)) ||
             (cardNode!.Body != null && GodotObject.IsInstanceValid(cardNode.Body) && viewportHost!.IsAncestorOf(cardNode.Body)));

        if (bodyStillInsideHost)
        {
            // Never QueueFree viewportHost while a live NCard.Body is still parented under it
            // (e.g. if an ancestor had data.blocked > 0 during RemoveChild); retry deferred.
            if (retryCount < MaxDeferredRestoreRetries)
            {
                Callable.From(() => RestoreCardBodyStatic(
                    cardNode,
                    body,
                    viewportHost,
                    subViewport,
                    particlesHost,
                    originalOwner,
                    originalPos,
                    retryCount + 1,
                    fallbackSubtreeOwners)).CallDeferred();
            }
            return;
        }

        if (hostAlive && !viewportHost!.IsQueuedForDeletion())
        {
            Node? hostParent = viewportHost.GetParent();
            if (cardAlive || hostParent == null || hostParent != cardNode)
            {
                hostParent?.RemoveChild(viewportHost);
                viewportHost.QueueFree();
            }
        }

        if (particlesHost != null && GodotObject.IsInstanceValid(particlesHost) && !particlesHost.IsQueuedForDeletion())
        {
            Node? particlesParent = particlesHost.GetParent();
            if (cardAlive || particlesParent == null || particlesParent != cardNode)
            {
                particlesParent?.RemoveChild(particlesHost);
                particlesHost.QueueFree();
            }
        }
    }

    private static List<SubtreeOwnerEntry> CaptureSubtreeOwners(Node root)
    {
        var entries = new List<SubtreeOwnerEntry>(32);
        CaptureSubtreeOwnersRecursive(root, entries);
        return entries;
    }

    private static void CaptureSubtreeOwnersRecursive(Node node, List<SubtreeOwnerEntry> entries)
    {
        if (!GodotObject.IsInstanceValid(node) || node.IsQueuedForDeletion())
            return;

        Node? owner = node.Owner;
        if (owner != null && GodotObject.IsInstanceValid(owner))
            entries.Add(new SubtreeOwnerEntry(node, owner, node.UniqueNameInOwner));

        int childCount = node.GetChildCount();
        for (int i = 0; i < childCount; i++)
            CaptureSubtreeOwnersRecursive(node.GetChild(i), entries);
    }

    private static void RestoreSubtreeOwners(
        Node root,
        IReadOnlyList<SubtreeOwnerEntry>? primary,
        IReadOnlyList<SubtreeOwnerEntry>? fallback,
        Node? fallbackRootOwner)
    {
        if (fallback != null)
            ApplySubtreeOwnerEntries(fallback);
        if (primary != null)
            ApplySubtreeOwnerEntries(primary);

        if (GodotObject.IsInstanceValid(root) &&
            !root.IsQueuedForDeletion() &&
            root.Owner == null &&
            fallbackRootOwner != null &&
            GodotObject.IsInstanceValid(fallbackRootOwner) &&
            fallbackRootOwner.IsAncestorOf(root))
        {
            root.Owner = fallbackRootOwner;
        }
    }

    private static void ApplySubtreeOwnerEntries(IReadOnlyList<SubtreeOwnerEntry> entries)
    {
        for (int i = 0; i < entries.Count; i++)
        {
            SubtreeOwnerEntry entry = entries[i];
            if (!GodotObject.IsInstanceValid(entry.Node) || entry.Node.IsQueuedForDeletion())
                continue;
            if (!GodotObject.IsInstanceValid(entry.Owner) || entry.Owner.IsQueuedForDeletion())
                continue;
            if (!entry.Owner.IsAncestorOf(entry.Node))
                continue;

            if (entry.Node.Owner != entry.Owner)
                entry.Node.Owner = entry.Owner;

            if (entry.UniqueNameInOwner)
            {
                if (!entry.Node.UniqueNameInOwner)
                {
                    entry.Node.UniqueNameInOwner = true;
                }
                else if (entry.Owner.GetNodeOrNull($"%{entry.Node.Name}") != entry.Node)
                {
                    entry.Node.UniqueNameInOwner = false;
                    entry.Node.UniqueNameInOwner = true;
                }
            }
        }
    }

    private static void CleanupOrphanedHost(NCard cardNode, string hostName)
    {
        Node? stale = cardNode.GetNodeOrNull<Node>(hostName);
        if (stale == null || !GodotObject.IsInstanceValid(stale) || stale.IsQueuedForDeletion())
            return;

        if (cardNode.Body != null && GodotObject.IsInstanceValid(cardNode.Body) && stale.IsAncestorOf(cardNode.Body))
            return;

        cardNode.RemoveChild(stale);
        stale.QueueFree();
    }

    private void MountLiveParticles(Control particlesHost)
    {
        PackedScene? packed = PreloadManager.Cache.GetScene(EffectScenePath) ?? GD.Load<PackedScene>(EffectScenePath);
        if (packed == null)
            return;

        Control effect = packed.Instantiate<Control>();
        effect.MouseFilter = MouseFilterEnum.Ignore;
        effect.Position = BurnUvToCardLocal(_burnCenterUv);
        particlesHost.AddChild(effect);

        _particleEffect = effect;
        _smokeWisps = effect.GetNodeOrNull<GpuParticles2D>("SmokeWisps");
        _emberSparks = effect.GetNodeOrNull<GpuParticles2D>("EmberSparks");
        _charAshFlakes = effect.GetNodeOrNull<GpuParticles2D>("CharAshFlakes");
        _burnAwayAshBurst = effect.GetNodeOrNull<GpuParticles2D>("BurnAwayAshBurst");
        _quenchSmokePuff = effect.GetNodeOrNull<GpuParticles2D>("QuenchSmokePuff");
        ApplyLiveParticleScaling();
    }

    private void SyncStateFromAnimDriver()
    {
        if (_animDriver == null || !GodotObject.IsInstanceValid(_animDriver))
            return;

        Color state = _animDriver.Modulate;
        float baseRadius = Mathf.Max(0f, state.R);
        float baseHeat = Mathf.Clamp(state.G, 0f, 1.5f);
        float burst = Mathf.Clamp(state.B, 0f, 1f);
        float smoke = Mathf.Clamp(state.A, 0f, 1f);

        float t = _deterministicTime ?? _elapsed;
        bool inSteadyWarning = baseRadius is >= 0.055f and <= 0.115f && baseHeat > 0.5f && burst < 0.1f;
        if (inSteadyWarning)
        {
            float breathFreq = 2.1f + _urgency * 1.4f;
            float breath = MathF.Sin(t * breathFreq + _burnSeed) * (0.0035f + _urgency * 0.0018f);
            float urgencyCreep = (_urgency - 0.35f) * 0.026f;
            baseRadius = Mathf.Clamp(baseRadius + urgencyCreep + breath, 0.062f, 0.118f);

            float flickerFreq = 3.8f + _urgency * 2.4f;
            float emberFlicker = MathF.Sin(t * flickerFreq + _burnSeed * 1.7f) * 0.075f + _urgency * 0.24f;
            baseHeat = Mathf.Clamp(baseHeat + emberFlicker, 0.78f, 1.38f);
        }

        _burnRadius = baseRadius;
        _emberHeat = baseHeat;
        _ashBurstWeight = burst;
        _smokeIntensity = smoke;
    }

    private void ApplyAllVisualParameters()
    {
        if (_burnMat != null && GodotObject.IsInstanceValid(_burnMat))
        {
            float uploadTime = _deterministicTime ?? -1.0f;
            if (MathF.Abs(_lastUploadedCenter.X - _burnCenterUv.X) > 1e-5f ||
                MathF.Abs(_lastUploadedCenter.Y - _burnCenterUv.Y) > 1e-5f)
            {
                _lastUploadedCenter = _burnCenterUv;
                _burnMat.SetShaderParameter(ParamBurnCenter, _burnCenterUv);
            }
            if (MathF.Abs(_lastUploadedRadius - _burnRadius) > 1e-4f)
            {
                _lastUploadedRadius = _burnRadius;
                _burnMat.SetShaderParameter(ParamBurnRadius, _burnRadius);
            }
            if (MathF.Abs(_lastUploadedHeat - _emberHeat) > 1e-3f)
            {
                _lastUploadedHeat = _emberHeat;
                _burnMat.SetShaderParameter(ParamEmberHeat, _emberHeat);
            }
            if (MathF.Abs(_lastUploadedSeed - _burnSeed) > 1e-4f)
            {
                _lastUploadedSeed = _burnSeed;
                _burnMat.SetShaderParameter(ParamBurnSeed, _burnSeed);
            }
            if (MathF.Abs(_lastUploadedTime - uploadTime) > 1e-4f)
            {
                _lastUploadedTime = uploadTime;
                _burnMat.SetShaderParameter(ParamTimeSec, uploadTime);
            }
        }

        if (_particleEffect == null || !GodotObject.IsInstanceValid(_particleEffect))
            return;

        Vector2 targetPos = BurnUvToCardLocal(_burnCenterUv);
        if (_particleEffect.Position.DistanceSquaredTo(targetPos) > 0.01f)
            _particleEffect.Position = targetPos;

        float ringRadiusPx = Mathf.Clamp(_burnRadius * ViewportVisualHeight, 8f, 210f);
        if (MathF.Abs(ringRadiusPx - _lastRingRadiusPx) > 1.5f)
        {
            _lastRingRadiusPx = ringRadiusPx;
            UpdateParticleRingRadii(_smokeWisps, _emberSparks, _charAshFlakes, _burnAwayAshBurst, ringRadiusPx);
        }

        bool holeActive = _burnRadius > 0.015f && _burnRadius < 1.38f;
        bool smokeOn = holeActive && _smokeIntensity > 0.05f;
        if (_smokeWisps != null && GodotObject.IsInstanceValid(_smokeWisps) && _smokeWisps.Emitting != smokeOn)
            _smokeWisps.Emitting = smokeOn;

        if (_emberSparks != null && GodotObject.IsInstanceValid(_emberSparks))
        {
            bool sparkOn = holeActive && _emberHeat > 0.08f;
            if (_emberSparks.Emitting != sparkOn)
                _emberSparks.Emitting = sparkOn;
            float sparkAlpha = Mathf.Clamp(_emberHeat, 0f, 1f);
            if (MathF.Abs(_lastSparkAlpha - sparkAlpha) > 0.01f)
            {
                _lastSparkAlpha = sparkAlpha;
                _emberSparks.SelfModulate = new Color(1f, 1f, 1f, sparkAlpha);
            }
        }

        bool ashOn = holeActive && (_emberHeat > 0.08f || _ashBurstWeight > 0.15f);
        if (_charAshFlakes != null && GodotObject.IsInstanceValid(_charAshFlakes) && _charAshFlakes.Emitting != ashOn)
            _charAshFlakes.Emitting = ashOn;

        if (_burnAwayAshBurst != null && GodotObject.IsInstanceValid(_burnAwayAshBurst))
        {
            if (_ashBurstWeight >= 0.45f && !_ashBurstTriggered)
            {
                _ashBurstTriggered = true;
                _burnAwayAshBurst.Restart();
                _burnAwayAshBurst.Emitting = true;
            }
            else if (_ashBurstWeight < 0.10f)
            {
                _ashBurstTriggered = false;
            }
        }
    }

    private void QuenchEmbersImmediately()
    {
        _emberHeat = 0f;
        _smokeIntensity = 0f;
        ApplyAllVisualParameters();
        if (_quenchSmokePuff != null && GodotObject.IsInstanceValid(_quenchSmokePuff))
        {
            _quenchSmokePuff.Restart();
            _quenchSmokePuff.Emitting = true;
        }
    }

    private static bool HasActiveExhaustQuickVfx(NCard? cardNode, Control? body)
    {
        if (cardNode == null || !GodotObject.IsInstanceValid(cardNode) || cardNode.IsQueuedForDeletion())
            return false;
        if (body == null || !GodotObject.IsInstanceValid(body) || body.IsQueuedForDeletion())
            return false;

        Node? vfxContainer = cardNode.CardVfxContainer;
        if (vfxContainer == null || !GodotObject.IsInstanceValid(vfxContainer) || !body.IsAncestorOf(vfxContainer))
            return false;

        int childCount = vfxContainer.GetChildCount();
        for (int i = 0; i < childCount; i++)
        {
            Node child = vfxContainer.GetChild(i);
            if (child is NCardExhaustQuickVfx && GodotObject.IsInstanceValid(child) && !child.IsQueuedForDeletion())
                return true;
        }

        return false;
    }

    private bool TryTransferFrozenViewportHost(
        Control targetHost,
        Vector2 burnCenterUv,
        float burnSeed,
        float startRadius,
        out ShaderMaterial? transientMat)
    {
        transientMat = null;
        if (_isReparenting || !HasViewportRasterized())
            return false;

        NCard? cardNode = _cardNode;
        Control? body = _body;
        SubViewportContainer? viewportHost = _viewportHost;
        SubViewport? subViewport = _subViewport;
        Control? particlesHost = _particlesHost;
        Node? originalOwner = _originalBodyOwner;
        List<SubtreeOwnerEntry>? subtreeOwners = _bodySubtreeOwners;
        Vector2 originalPos = _originalBodyPosition;

        if (cardNode == null || !GodotObject.IsInstanceValid(cardNode) || cardNode.IsQueuedForDeletion() || !cardNode.IsInsideTree())
            return false;
        if (body == null || !GodotObject.IsInstanceValid(body) || body.IsQueuedForDeletion())
            return false;
        if (viewportHost == null || !GodotObject.IsInstanceValid(viewportHost) || viewportHost.IsQueuedForDeletion())
            return false;
        if (subViewport == null || !GodotObject.IsInstanceValid(subViewport) || subViewport.IsQueuedForDeletion())
            return false;
        if (!subViewport.IsAncestorOf(body) || HasActiveExhaustQuickVfx(cardNode, body))
            return false;

        // Freeze the already-rendered SubViewport texture before restoring NCard.Body so zero
        // synchronous GPU->CPU GetImage() readback is required on mobile / tile-based GPUs.
        subViewport.RenderTargetClearMode = SubViewport.ClearMode.Never;
        subViewport.RenderTargetUpdateMode = SubViewport.UpdateMode.Disabled;

        _isReparenting = true;
        try
        {
            int restoreIdx = viewportHost.GetParent() == cardNode ? viewportHost.GetIndex() : 0;
            List<SubtreeOwnerEntry> liveSubtreeOwners = CaptureSubtreeOwners(body);
            Node? bodyParent = body.GetParent();
            if (bodyParent != null && bodyParent != cardNode)
                bodyParent.RemoveChild(body);
            if (body.GetParent() == null)
                cardNode.AddChild(body);
            if (body.GetParent() == cardNode)
            {
                cardNode.MoveChild(body, Mathf.Clamp(restoreIdx, 0, Math.Max(0, cardNode.GetChildCount() - 1)));
                body.Position = originalPos;
                RestoreSubtreeOwners(
                    body,
                    primary: liveSubtreeOwners,
                    fallback: subtreeOwners,
                    fallbackRootOwner: originalOwner ?? cardNode);
            }
        }
        finally
        {
            _isReparenting = false;
        }

        bool bodyRestoredCleanly =
            body.GetParent() == cardNode &&
            !viewportHost.IsAncestorOf(body) &&
            (cardNode.Body == null || !GodotObject.IsInstanceValid(cardNode.Body) || !viewportHost.IsAncestorOf(cardNode.Body));

        if (!bodyRestoredCleanly)
        {
            subViewport.RenderTargetClearMode = SubViewport.ClearMode.Always;
            MarkCardContentDirty(1);
            return false;
        }

        ShaderMaterial? mat = _burnMat;
        UnsubscribePerfProfile();
        UnregisterActiveOverlay();

        _viewportHost = null;
        _subViewport = null;
        _cardOriginPivot = null;
        _burnMat = null;
        _particlesHost = null;
        _particleEffect = null;
        _smokeWisps = null;
        _emberSparks = null;
        _charAshFlakes = null;
        _burnAwayAshBurst = null;
        _quenchSmokePuff = null;
        _body = null;
        _bodySubtreeOwners = null;
        _pendingViewportFrames = 0;
        _viewportRenderedOnce = false;
        _viewportRenderQueued = false;
        _viewportRenderQueuedFrame = 0UL;
        _lastRingRadiusPx = -1f;
        ResetUploadedUniformCache();
        _lastSparkAlpha = -1f;

        if (particlesHost != null && GodotObject.IsInstanceValid(particlesHost) && !particlesHost.IsQueuedForDeletion())
        {
            particlesHost.GetParent()?.RemoveChild(particlesHost);
            particlesHost.QueueFree();
        }

        viewportHost.GetParent()?.RemoveChild(viewportHost);
        viewportHost.Name = "BurningCardFrozenViewport";
        viewportHost.ProcessMode = ProcessModeEnum.Inherit;
        viewportHost.Position = new Vector2(-ViewportVisualWidth * 0.5f, -ViewportVisualHeight * 0.5f);

        if (mat == null || !GodotObject.IsInstanceValid(mat))
        {
            mat = CreateBurnShaderMaterial(burnCenterUv, burnSeed, startRadius, emberHeat: 1.05f, timeSec: -1.0f);
            viewportHost.Material = mat;
        }
        else
        {
            ThingsPerfProfile.SyncMaterialShaderVariant(mat, BurnShaderPath, BurnLowPerfShaderPath);
            mat.SetShaderParameter(ParamBurnCenter, burnCenterUv);
            mat.SetShaderParameter(ParamBurnSeed, burnSeed);
            mat.SetShaderParameter(ParamBurnRadius, startRadius);
            mat.SetShaderParameter(ParamEmberHeat, 1.05f);
            mat.SetShaderParameter(ParamTimeSec, -1.0f);
            mat.SetShaderParameter(ParamAspectRatio, ViewportAspectRatio);
        }

        targetHost.AddChild(viewportHost);
        transientMat = mat;
        return true;
    }

    public static void PlayMeltAway(CardModel card)
    {
        if (card == null)
            return;
        if (NCard.FindOnTable(card) is not { } cardNode || !GodotObject.IsInstanceValid(cardNode))
            return;

        NMeltingCardOverlay? existing = FindOverlayOnCard(cardNode);
        Vector2 burnCenterUv;
        float burnSeed;
        float startRadius;
        if (existing != null)
        {
            burnCenterUv = existing._burnCenterUv;
            burnSeed = existing._burnSeed;
            startRadius = Mathf.Clamp(existing._burnRadius, 0.060f, 0.22f);
        }
        else
        {
            (burnCenterUv, burnSeed) = ComputeBurnPlacement(cardNode, card, cardNode.GetInstanceId());
            startRadius = 0.078f;
        }

        Control? hostContainer = ResolveDetachedVfxHost(cardNode);
        bool useCombatUi = hostContainer != null && cardNode.IsInsideTree();

        if (!useCombatUi)
        {
            if (existing != null && existing.IsBurnViewportAttached && cardNode.IsInsideTree())
                existing.DetachBurnViewport(forceSynchronous: true);
            PlayFallbackParticlesOnCard(cardNode, burnCenterUv, startRadius, "melt_away", 1.55);
            return;
        }

        Transform2D localXf = hostContainer!.GetGlobalTransform().AffineInverse() * cardNode.GetGlobalTransform();
        var host = new Control
        {
            Name = "MeltingBurnAwayVfx",
            MouseFilter = MouseFilterEnum.Ignore,
            ProcessMode = ProcessModeEnum.Inherit,
            ZAsRelative = true,
            ZIndex = 0,
            Position = localXf.Origin,
            Rotation = localXf.Rotation,
            Scale = localXf.Scale,
        };

        ShaderMaterial? transientMat = null;
        // Always freeze and transfer the already-rendered GPU SubViewport on BOTH Desktop (1.5x)
        // and Low-Perf (1.0x): eliminates synchronous GPU->CPU ViewportTexture.GetImage() readback
        // stalls / Vulkan-D3D12 driver hazards AND synchronously restores NCard.Body back onto
        // NCard before CardCmd.ClearAffliction / CardCmd.Exhaust attaches NCardExhaustQuickVfx.
        bool transferredFrozenViewport =
            existing != null &&
            existing.TryTransferFrozenViewportHost(host, burnCenterUv, burnSeed, startRadius, out transientMat);

        if (!transferredFrozenViewport && existing != null && existing.IsBurnViewportAttached)
        {
            // Viewport had not completed its first raster frame yet (e.g. instant same-frame melt):
            // still unwrap Body synchronously now so follow-up Exhaust never collides with a deferred
            // RemoveChild(body), while the ash/ember/smoke particle burst renders cleanly.
            existing.DetachBurnViewport(forceSynchronous: true);
        }

        Control? particleEffect = InstantiateParticleEffect(burnCenterUv, startRadius * ViewportVisualHeight);
        GpuParticles2D? smokeWisps = null;
        GpuParticles2D? emberSparks = null;
        GpuParticles2D? charAshFlakes = null;
        GpuParticles2D? burstAsh = null;

        if (particleEffect != null)
        {
            host.AddChild(particleEffect);
            smokeWisps = particleEffect.GetNodeOrNull<GpuParticles2D>("SmokeWisps");
            emberSparks = particleEffect.GetNodeOrNull<GpuParticles2D>("EmberSparks");
            charAshFlakes = particleEffect.GetNodeOrNull<GpuParticles2D>("CharAshFlakes");
            burstAsh = particleEffect.GetNodeOrNull<GpuParticles2D>("BurnAwayAshBurst");

            if (particleEffect.GetNodeOrNull<AnimationPlayer>("AnimationPlayer") is { } ap)
            {
                ap.ProcessMode = ProcessModeEnum.Inherit;
                ap.Play("melt_away");
            }
        }

        hostContainer.AddChild(host);

        if (transientMat != null)
        {
            StartBurnAwayTween(host, transientMat, startRadius, smokeWisps, emberSparks, charAshFlakes, burstAsh);
        }

        SceneTreeTimer? cleanupTimer = host.GetTree()?.CreateTimer(1.90, processAlways: false);
        if (cleanupTimer != null)
        {
            cleanupTimer.Timeout += () =>
            {
                if (GodotObject.IsInstanceValid(host))
                    host.QueueFree();
            };
        }
    }

    private static void StartBurnAwayTween(
        Control host,
        ShaderMaterial transientMat,
        float startRadius,
        GpuParticles2D? smokeWisps,
        GpuParticles2D? emberSparks,
        GpuParticles2D? charAshFlakes,
        GpuParticles2D? burstAsh)
    {
        float startY = host.Position.Y;
        Tween? burnTween = host.CreateTween();
        if (burnTween == null)
            return;

        burnTween.SetPauseMode(Tween.TweenPauseMode.Bound);
        burnTween.SetParallel(true);
        burnTween.TweenMethod(
            Callable.From<float>(progress =>
            {
                float eased = progress * progress * (2.2f - 1.2f * progress);
                eased = Mathf.Clamp(eased, 0f, 1f);
                float radius = Mathf.Lerp(startRadius, 1.46f, eased);
                float heat = progress < 0.78f
                    ? Mathf.Lerp(1.05f, 1.32f, MathF.Sin(progress / 0.78f * MathF.PI))
                    : Mathf.Lerp(1.05f, 0.25f, (progress - 0.78f) / 0.22f);

                if (GodotObject.IsInstanceValid(transientMat))
                {
                    transientMat.SetShaderParameter(ParamBurnRadius, radius);
                    transientMat.SetShaderParameter(ParamEmberHeat, heat);
                }

                float ringPx = Mathf.Clamp(radius * ViewportVisualHeight, 14f, 215f);
                UpdateParticleRingRadii(smokeWisps, emberSparks, charAshFlakes, burstAsh, ringPx);
            }),
            0.0f,
            1.0f,
            1.05);

        burnTween
            .TweenProperty(host, "position:y", startY - 14f, 1.05)
            .SetTrans(Tween.TransitionType.Sine)
            .SetEase(Tween.EaseType.Out);
    }

    public static void PlayStabilize(CardModel card)
    {
        if (card == null)
            return;
        if (NCard.FindOnTable(card) is not { } cardNode || !GodotObject.IsInstanceValid(cardNode))
            return;

        NMeltingCardOverlay? existing = FindOverlayOnCard(cardNode);
        Vector2 burnCenterUv;
        float radius;
        if (existing != null)
        {
            burnCenterUv = existing._burnCenterUv;
            radius = existing._burnRadius;
            existing.QuenchEmbersImmediately();
            if (cardNode.IsInsideTree() && existing.IsBurnViewportAttached)
                existing.DetachBurnViewport();
        }
        else
        {
            (burnCenterUv, _) = ComputeBurnPlacement(cardNode, card, cardNode.GetInstanceId());
            radius = 0.078f;
        }

        Control? hostContainer = ResolveDetachedVfxHost(cardNode);
        bool useCombatUi = hostContainer != null && cardNode.IsInsideTree();

        if (!useCombatUi)
        {
            PlayFallbackParticlesOnCard(cardNode, burnCenterUv, radius, "stabilize", 0.75);
            return;
        }

        Control? particleEffect = InstantiateParticleEffect(burnCenterUv, radius * ViewportVisualHeight);
        if (particleEffect == null)
            return;

        Transform2D localXf = hostContainer!.GetGlobalTransform().AffineInverse() * cardNode.GetGlobalTransform();
        var host = new Control
        {
            Name = "MeltingStabilizeVfx",
            MouseFilter = MouseFilterEnum.Ignore,
            ProcessMode = ProcessModeEnum.Inherit,
            ZAsRelative = true,
            ZIndex = 0,
            Position = localXf.Origin,
            Rotation = localXf.Rotation,
            Scale = localXf.Scale,
        };
        host.AddChild(particleEffect);
        hostContainer.AddChild(host);

        if (particleEffect.GetNodeOrNull<AnimationPlayer>("AnimationPlayer") is { } ap)
        {
            ap.ProcessMode = ProcessModeEnum.Inherit;
            ap.AnimationFinished += _ =>
            {
                if (GodotObject.IsInstanceValid(host))
                    host.QueueFree();
            };
            ap.Play("stabilize");
        }

        SceneTreeTimer? safetyTimer = host.GetTree()?.CreateTimer(0.85, processAlways: false);
        if (safetyTimer != null)
        {
            safetyTimer.Timeout += () =>
            {
                if (GodotObject.IsInstanceValid(host))
                    host.QueueFree();
            };
        }
    }

    private static Control? ResolveDetachedVfxHost(NCard cardNode)
    {
        Control? combatUi = NCombatRoom.Instance?.Ui;
        if (combatUi != null && GodotObject.IsInstanceValid(combatUi) && combatUi.IsInsideTree())
            return combatUi;

        Node? overlayContainer = cardNode.OverlayContainer;
        if (overlayContainer != null && GodotObject.IsInstanceValid(overlayContainer))
            return null;

        Control? fallbackVfx = NCombatRoom.Instance?.CombatVfxContainer;
        return fallbackVfx != null && GodotObject.IsInstanceValid(fallbackVfx) && fallbackVfx.IsInsideTree()
            ? fallbackVfx
            : null;
    }

    private static void PlayFallbackParticlesOnCard(
        NCard cardNode,
        Vector2 burnCenterUv,
        float burnRadius,
        string animationName,
        double fallbackSeconds)
    {
        Node? overlayContainer = cardNode.OverlayContainer;
        if (overlayContainer == null || !GodotObject.IsInstanceValid(overlayContainer))
            return;

        Control? effect = InstantiateParticleEffect(burnCenterUv, burnRadius * ViewportVisualHeight);
        if (effect == null)
            return;

        effect.ZAsRelative = true;
        effect.ZIndex = 0;
        effect.SetMeta(TransientVfxMetaKey, true);
        overlayContainer.AddChild(effect);

        if (effect.GetNodeOrNull<AnimationPlayer>("AnimationPlayer") is { } ap)
        {
            ap.ProcessMode = ProcessModeEnum.Inherit;
            ap.AnimationFinished += _ =>
            {
                if (GodotObject.IsInstanceValid(effect))
                    effect.QueueFree();
            };
            ap.Play(animationName);
        }

        SceneTreeTimer? timer = effect.GetTree()?.CreateTimer(fallbackSeconds, processAlways: false);
        if (timer != null)
        {
            timer.Timeout += () =>
            {
                if (GodotObject.IsInstanceValid(effect))
                    effect.QueueFree();
            };
        }
    }

    private static Control? InstantiateParticleEffect(Vector2 burnCenterUv, float ringRadiusPx)
    {
        PackedScene? packed = PreloadManager.Cache.GetScene(EffectScenePath) ?? GD.Load<PackedScene>(EffectScenePath);
        if (packed == null)
            return null;

        Control effect = packed.Instantiate<Control>();
        effect.MouseFilter = MouseFilterEnum.Ignore;
        effect.ProcessMode = ProcessModeEnum.Inherit;
        effect.Position = BurnUvToCardLocal(burnCenterUv);

        GpuParticles2D? smokeWisps = effect.GetNodeOrNull<GpuParticles2D>("SmokeWisps");
        GpuParticles2D? emberSparks = effect.GetNodeOrNull<GpuParticles2D>("EmberSparks");
        GpuParticles2D? charAshFlakes = effect.GetNodeOrNull<GpuParticles2D>("CharAshFlakes");
        GpuParticles2D? burstAsh = effect.GetNodeOrNull<GpuParticles2D>("BurnAwayAshBurst");
        GpuParticles2D? quenchPuff = effect.GetNodeOrNull<GpuParticles2D>("QuenchSmokePuff");
        ThingsPerfProfile.ApplyParticleScale(smokeWisps, LiveParticleLowPerfRatio, LiveParticleMinAmount);
        ThingsPerfProfile.ApplyParticleScale(emberSparks, LiveParticleLowPerfRatio, LiveParticleMinAmount);
        ThingsPerfProfile.ApplyParticleScale(charAshFlakes, LiveParticleLowPerfRatio, LiveParticleMinAmount);
        ApplyParticleFixedFps(smokeWisps);
        ApplyParticleFixedFps(emberSparks);
        ApplyParticleFixedFps(charAshFlakes);
        ApplyParticleFixedFps(burstAsh);
        ApplyParticleFixedFps(quenchPuff);

        UpdateParticleRingRadii(
            smokeWisps,
            emberSparks,
            charAshFlakes,
            burstAsh,
            Mathf.Clamp(ringRadiusPx, 10f, 210f));

        return effect;
    }

    private static void UpdateParticleRingRadii(
        GpuParticles2D? smokeWisps,
        GpuParticles2D? emberSparks,
        GpuParticles2D? charAshFlakes,
        GpuParticles2D? burstAsh,
        float ringRadiusPx)
    {
        SetRingRadius(smokeWisps, ringRadiusPx * 0.65f, ringRadiusPx * 1.04f);
        SetRingRadius(emberSparks, ringRadiusPx * 0.78f, ringRadiusPx * 1.08f);
        SetRingRadius(charAshFlakes, ringRadiusPx * 0.78f, ringRadiusPx * 1.12f);
        SetRingRadius(burstAsh, Mathf.Max(20f, ringRadiusPx * 0.55f), Mathf.Clamp(ringRadiusPx * 1.25f, 56f, 220f));
    }

    private static void SetRingRadius(GpuParticles2D? emitter, float innerRadius, float outerRadius)
    {
        if (emitter == null || !GodotObject.IsInstanceValid(emitter))
            return;
        if (emitter.ProcessMaterial is not ParticleProcessMaterial mat)
            return;

        float safeOuter = Mathf.Max(6f, outerRadius);
        float safeInner = Mathf.Clamp(innerRadius, 2f, safeOuter - 2f);
        mat.EmissionRingRadius = safeOuter;
        mat.EmissionRingInnerRadius = safeInner;
    }

    private static ShaderMaterial CreateBurnShaderMaterial(
        Vector2 burnCenterUv,
        float burnSeed,
        float burnRadius,
        float emberHeat,
        float timeSec)
    {
        ShaderMaterial? mat = null;
        if (ResourceLoader.Exists(BurnMaterialPath))
        {
            ShaderMaterial? baseMat = GD.Load<ShaderMaterial>(BurnMaterialPath);
            if (baseMat != null)
                mat = (ShaderMaterial)baseMat.Duplicate();
        }

        if (mat == null)
        {
            Shader? shader = GD.Load<Shader>(BurnShaderPath);
            mat = new ShaderMaterial { Shader = shader };
        }

        ThingsPerfProfile.SyncMaterialShaderVariant(mat, BurnShaderPath, BurnLowPerfShaderPath);

        mat.SetShaderParameter(ParamBurnCenter, burnCenterUv);
        mat.SetShaderParameter(ParamBurnRadius, burnRadius);
        mat.SetShaderParameter(ParamEmberHeat, emberHeat);
        mat.SetShaderParameter(ParamBurnSeed, burnSeed);
        mat.SetShaderParameter(ParamTimeSec, timeSec);
        mat.SetShaderParameter(ParamAspectRatio, ViewportAspectRatio);
        return mat;
    }

    private static Vector2 BurnUvToCardLocal(Vector2 uv) =>
        new((uv.X - 0.5f) * ViewportVisualWidth, (uv.Y - 0.5f) * ViewportVisualHeight);

    private static (Vector2 CenterUv, float Seed) ComputeBurnPlacement(NCard? cardNode, CardModel? card, ulong fallbackId)
    {
        string key = card?.Id?.Entry ?? cardNode?.Name.ToString() ?? string.Empty;
        uint nameHash = string.IsNullOrEmpty(key)
            ? SplitMix32((uint)(fallbackId ^ (fallbackId >> 32)))
            : SplitMix32(Fnv1a32(key));

        int slotIndex = ResolveCardSlotIndex(cardNode, card);
        uint zoneIdx = (nameHash + (uint)(Math.Max(0, slotIndex) * 3)) % (uint)s_burnZones.Length;

        uint mixHash = SplitMix32(nameHash ^ ((uint)(slotIndex + 1) * 0x27D4EB2Du));
        float rx = SplitMix32(mixHash) / (float)uint.MaxValue;
        float ry = SplitMix32(mixHash + 1u) / (float)uint.MaxValue;
        float rs = SplitMix32(mixHash + 2u) / (float)uint.MaxValue;

        var zone = s_burnZones[zoneIdx];
        Vector2 uv = new(
            Mathf.Lerp(zone.UMin, zone.UMax, rx),
            Mathf.Lerp(zone.VMin, zone.VMax, ry));
        float seed = 1.0f + rs * 45.0f;
        return (uv, seed);
    }

    private static int ResolveCardSlotIndex(NCard? cardNode, CardModel? card)
    {
        if (card?.Pile?.Cards is { Count: > 0 } pileCards)
        {
            for (int i = 0; i < pileCards.Count; i++)
            {
                if (ReferenceEquals(pileCards[i], card))
                    return i;
            }
        }

        if (cardNode != null && GodotObject.IsInstanceValid(cardNode))
        {
            int idx = cardNode.GetIndex();
            if (idx >= 0)
                return idx;
        }

        return 0;
    }

    private static uint Fnv1a32(string text)
    {
        uint hash = 2166136261u;
        for (int i = 0; i < text.Length; i++)
        {
            hash ^= text[i];
            hash *= 16777619u;
        }
        return hash;
    }

    private static uint SplitMix32(uint x)
    {
        x += 0x9E3779B9u;
        x = (x ^ (x >> 16)) * 0x85EBCA6Bu;
        x = (x ^ (x >> 13)) * 0xC2B2AE35u;
        return x ^ (x >> 16);
    }

    private static NMeltingCardOverlay? FindOverlayOnCard(NCard cardNode)
    {
        if (cardNode.OverlayContainer is not { } container || !GodotObject.IsInstanceValid(container))
            return null;

        int count = container.GetChildCount();
        for (int i = 0; i < count; i++)
        {
            if (container.GetChild(i) is NMeltingCardOverlay overlay && GodotObject.IsInstanceValid(overlay))
                return overlay;
        }

        return null;
    }

    internal static void EnsureUnwrappedOnAfflictionCleared(NCard? cardNode)
    {
        if (s_activeOverlayCount <= 0 || cardNode == null)
            return;
        if (!GodotObject.IsInstanceValid(cardNode) || cardNode.IsQueuedForDeletion() || !cardNode.IsInsideTree())
            return;
        if (cardNode.Model?.Affliction is ThingsMelting)
            return;
        if (s_activeOverlays.TryGetValue(cardNode, out _))
            EnsureUnwrapped(cardNode);
    }

    private NCard? FindAncestorCard()
    {
        Node? cursor = GetParent();
        while (cursor != null)
        {
            if (cursor is NCard cardNode)
                return cardNode;
            cursor = cursor.GetParent();
        }

        return null;
    }
}

[HarmonyPatch(typeof(NCard), nameof(NCard.UpdateVisuals))]
internal static class MeltingCardOverlayVisualPatch
{
    private static void Postfix(NCard __instance)
    {
        NMeltingCardOverlay.NotifyCardContentChanged(__instance);
    }
}

[HarmonyPatch(typeof(NCard), "UpdateEnergyCostVisuals")]
internal static class MeltingCardOverlayEnergyCostPatch
{
    private static void Postfix(NCard __instance)
    {
        NMeltingCardOverlay.NotifyCardContentChanged(__instance);
    }
}

[HarmonyPatch(typeof(NCard), "OnAfflictionChanged")]
internal static class MeltingCardOverlayAfflictionChangedPatch
{
    private static void Prefix(NCard __instance)
    {
        NMeltingCardOverlay.EnsureUnwrappedOnAfflictionCleared(__instance);
    }
}
