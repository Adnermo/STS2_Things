using System;
using System.Collections.Generic;
using Godot;
using MegaCrit.Sts2.Core.Assets;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.Entities.Players;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Nodes.Cards;
using MegaCrit.Sts2.Core.Nodes.Combat;
using MegaCrit.Sts2.Core.Nodes.Rooms;
using STS2_Things.Afflictions;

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
    public const string BurnMaterialPath = "res://materials/vfx/ui/card/melting/melting_paper_burn.tres";

    private const float ViewportVisualWidth = 380f;
    private const float ViewportVisualHeight = 500f;
    // 1.5x supersampling (570x750) keeps card text & jagged ash edges razor crisp while cutting
    // SubViewport offscreen fillrate and GPU->CPU burn-away snapshot readback by 44% vs 2x!
    private const float SupersampleFactor = 1.5f;
    private const int ViewportRenderWidth = 570;
    private const int ViewportRenderHeight = 750;
    private const float ViewportAspectRatio = ViewportVisualWidth / ViewportVisualHeight;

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

    private NCard? _cardNode;
    private Control? _body;
    private Node? _originalBodyOwner;
    private Vector2 _originalBodyPosition;

    private SubViewportContainer? _viewportHost;
    private SubViewport? _subViewport;
    private ShaderMaterial? _burnMat;

    private Control? _particlesHost;
    private Control? _particleEffect;
    private GpuParticles2D? _smokeWisps;
    private GpuParticles2D? _emberSparks;
    private GpuParticles2D? _charAshFlakes;
    private GpuParticles2D? _burnAwayAshBurst;
    private GpuParticles2D? _quenchSmokePuff;

    private bool _isReparenting;
    private bool _hadMeltingAfflictionAtAttach;
    private bool _hasExplicitPlacement;
    private bool _hasDeterministicBurnOverride;
    private bool _ashBurstTriggered;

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
    }

    public override void _Ready()
    {
        MouseFilter = MouseFilterEnum.Ignore;

        _animDriver = GetNodeOrNull<Control>("MeltingEffect");
        _animPlayer = GetNodeOrNull<AnimationPlayer>("MeltingEffect/AnimationPlayer");

        _cardNode = FindAncestorCard();
        if (!_hasExplicitPlacement)
            (_burnCenterUv, _burnSeed) = ComputeBurnPlacement(_cardNode, _cardNode?.Model, GetInstanceId());

        SyncStateFromAnimDriver();
        CallDeferred(nameof(AttachBurnViewport));
    }

    public override void _ExitTree()
    {
        if (_isReparenting)
            return;

        DetachBurnViewport();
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

        if (!_deterministicTime.HasValue)
            _elapsed += (float)delta;

        if (!_hasDeterministicBurnOverride)
        {
            if (!_deterministicTime.HasValue)
                UpdateLiveUrgency((float)delta);
            SyncStateFromAnimDriver();
        }

        ApplyAllVisualParameters();
    }

    public void SetDeterministicTime(float? timeSeconds)
    {
        _deterministicTime = timeSeconds;
        if (!_hasDeterministicBurnOverride)
            SyncStateFromAnimDriver();
        ApplyAllVisualParameters();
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

        // Guard against double-wrapping if Body is already owned by another viewport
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
            Size = new Vector2(ViewportRenderWidth, ViewportRenderHeight),
            CustomMinimumSize = new Vector2(ViewportRenderWidth, ViewportRenderHeight),
            Scale = new Vector2(1f / SupersampleFactor, 1f / SupersampleFactor),
            PivotOffset = Vector2.Zero,
            Material = burnMat,
        };

        var subViewport = new SubViewport
        {
            Name = "MeltingBurnSubViewport",
            Size = new Vector2I(ViewportRenderWidth, ViewportRenderHeight),
            TransparentBg = true,
            Disable3D = true,
            GuiDisableInput = true,
            CanvasItemDefaultTextureFilter = Viewport.DefaultCanvasItemTextureFilter.Linear,
            RenderTargetUpdateMode = SubViewport.UpdateMode.Always,
        };

        // Preserve NCard's exact Control rect (Size / origin) while centering and 2x-supersampling
        // directly on CardOriginPivot (avoids calling SubViewport.CanvasTransform before tree entry).
        var cardOriginPivot = new Control
        {
            Name = "CardOriginPivot",
            MouseFilter = MouseFilterEnum.Ignore,
            Position = new Vector2(ViewportRenderWidth * 0.5f, ViewportRenderHeight * 0.5f),
            Scale = new Vector2(SupersampleFactor, SupersampleFactor),
            PivotOffset = Vector2.Zero,
            Size = _cardNode.Size,
        };

        subViewport.AddChild(cardOriginPivot);
        viewportHost.AddChild(subViewport);
        _cardNode.AddChild(viewportHost);
        _cardNode.MoveChild(viewportHost, Mathf.Clamp(originalBodyIndex, 0, Math.Max(0, _cardNode.GetChildCount() - 1)));

        _body = body;
        _originalBodyOwner = originalBodyOwner;
        _originalBodyPosition = originalBodyPos;
        _viewportHost = viewportHost;
        _subViewport = subViewport;
        _burnMat = burnMat;

        _isReparenting = true;
        try
        {
            _cardNode.RemoveChild(body);
            cardOriginPivot.AddChild(body);
            body.Position = originalBodyPos;
            if (originalBodyOwner != null &&
                GodotObject.IsInstanceValid(originalBodyOwner) &&
                originalBodyOwner.IsAncestorOf(body))
            {
                body.Owner = originalBodyOwner;
            }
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
            ZIndex = 2,
        };
        _cardNode.AddChild(particlesHost);
        int hostIdx = viewportHost.GetIndex();
        if (particlesHost.GetIndex() > hostIdx + 1)
            _cardNode.MoveChild(particlesHost, hostIdx + 1);

        _particlesHost = particlesHost;
        MountLiveParticles(particlesHost);
        ApplyAllVisualParameters();
    }

    public void DetachBurnViewport()
    {
        if (_isReparenting)
            return;

        NCard? cardNode = _cardNode;
        Control? body = _body;
        SubViewportContainer? viewportHost = _viewportHost;
        SubViewport? subViewport = _subViewport;
        Control? particlesHost = _particlesHost;
        Node? originalOwner = _originalBodyOwner;
        Vector2 originalPos = _originalBodyPosition;

        _viewportHost = null;
        _subViewport = null;
        _burnMat = null;
        _particlesHost = null;
        _particleEffect = null;
        _smokeWisps = null;
        _emberSparks = null;
        _charAshFlakes = null;
        _burnAwayAshBurst = null;
        _quenchSmokePuff = null;
        _body = null;
        _lastRingRadiusPx = -1f;
        _lastUploadedCenter = new(-1f, -1f);
        _lastUploadedRadius = -1f;
        _lastUploadedHeat = -1f;
        _lastUploadedSeed = -1f;
        _lastUploadedTime = -2f;
        _lastSparkAlpha = -1f;

        if (viewportHost == null && particlesHost == null)
            return;

        bool canRestoreSynchronously =
            cardNode != null &&
            GodotObject.IsInstanceValid(cardNode) &&
            !cardNode.IsQueuedForDeletion() &&
            cardNode.IsInsideTree();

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
                    originalPos);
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
                originalPos)).CallDeferred();
        }
    }

    private static void RestoreCardBodyStatic(
        NCard? cardNode,
        Control? body,
        SubViewportContainer? viewportHost,
        SubViewport? subViewport,
        Control? particlesHost,
        Node? originalOwner,
        Vector2 originalPos)
    {
        bool cardAlive = cardNode != null && GodotObject.IsInstanceValid(cardNode) && !cardNode.IsQueuedForDeletion();
        bool bodyAlive = body != null && GodotObject.IsInstanceValid(body) && !body.IsQueuedForDeletion();
        bool viewportAlive = subViewport != null && GodotObject.IsInstanceValid(subViewport);
        bool hostAlive = viewportHost != null && GodotObject.IsInstanceValid(viewportHost);

        if (cardAlive && bodyAlive && viewportAlive && subViewport!.IsAncestorOf(body!))
        {
            int restoreIdx = hostAlive && viewportHost!.GetParent() == cardNode
                ? viewportHost.GetIndex()
                : 0;

            body!.GetParent()?.RemoveChild(body);
            cardNode!.AddChild(body);
            cardNode.MoveChild(body, Mathf.Clamp(restoreIdx, 0, Math.Max(0, cardNode.GetChildCount() - 1)));
            body.Position = originalPos;

            if (originalOwner != null &&
                GodotObject.IsInstanceValid(originalOwner) &&
                originalOwner.IsAncestorOf(body))
            {
                body.Owner = originalOwner;
            }
        }

        if (hostAlive && !viewportHost!.IsQueuedForDeletion())
        {
            viewportHost.GetParent()?.RemoveChild(viewportHost);
            viewportHost.QueueFree();
        }

        if (particlesHost != null && GodotObject.IsInstanceValid(particlesHost) && !particlesHost.IsQueuedForDeletion())
        {
            particlesHost.GetParent()?.RemoveChild(particlesHost);
            particlesHost.QueueFree();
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

    private Image? TryCaptureViewportSnapshot()
    {
        if (_subViewport == null || !GodotObject.IsInstanceValid(_subViewport))
            return null;

        try
        {
            ViewportTexture? vpTex = _subViewport.GetTexture();
            Image? img = vpTex?.GetImage();
            if (img != null && !img.IsEmpty() && img.GetWidth() > 0 && img.GetHeight() > 0)
                return img;
        }
        catch (Exception)
        {
            // Fall back cleanly if the viewport has not completed a render pass yet.
        }

        return null;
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

        Image? snapshotImg = existing?.TryCaptureViewportSnapshot();
        Control? vfxContainer = NCombatRoom.Instance?.CombatVfxContainer;
        bool useCombatVfx = vfxContainer != null &&
            GodotObject.IsInstanceValid(vfxContainer) &&
            vfxContainer.IsInsideTree() &&
            cardNode.IsInsideTree();

        if (!useCombatVfx)
        {
            PlayFallbackParticlesOnCard(cardNode, burnCenterUv, startRadius, "melt_away", 1.55);
            return;
        }

        Transform2D localXf = vfxContainer!.GetGlobalTransform().AffineInverse() * cardNode.GetGlobalTransform();
        var host = new Control
        {
            Name = "MeltingBurnAwayVfx",
            MouseFilter = MouseFilterEnum.Ignore,
            ProcessMode = ProcessModeEnum.Always,
            ZAsRelative = false,
            ZIndex = 12,
            Position = localXf.Origin,
            Rotation = localXf.Rotation,
            Scale = localXf.Scale,
        };

        ShaderMaterial? transientMat = null;
        if (snapshotImg != null)
        {
            ImageTexture snapTex = ImageTexture.CreateFromImage(snapshotImg);
            transientMat = CreateBurnShaderMaterial(burnCenterUv, burnSeed, startRadius, emberHeat: 1.05f, timeSec: -1.0f);

            var cardSnapshot = new TextureRect
            {
                Name = "BurningCardSnapshot",
                MouseFilter = MouseFilterEnum.Ignore,
                Texture = snapTex,
                TextureFilter = TextureFilterEnum.Linear,
                ExpandMode = TextureRect.ExpandModeEnum.IgnoreSize,
                StretchMode = TextureRect.StretchModeEnum.Scale,
                Position = new Vector2(-ViewportVisualWidth * 0.5f, -ViewportVisualHeight * 0.5f),
                Size = new Vector2(ViewportRenderWidth, ViewportRenderHeight),
                Scale = new Vector2(1f / SupersampleFactor, 1f / SupersampleFactor),
                PivotOffset = Vector2.Zero,
                Material = transientMat,
            };
            host.AddChild(cardSnapshot);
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
                ap.Play("melt_away");
        }

        vfxContainer.AddChild(host);

        if (transientMat != null)
        {
            float startY = host.Position.Y;
            Tween? burnTween = host.CreateTween();
            if (burnTween != null)
            {
                burnTween.SetPauseMode(Tween.TweenPauseMode.Process);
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
        }

        SceneTreeTimer? cleanupTimer = host.GetTree()?.CreateTimer(1.90, processAlways: true);
        if (cleanupTimer != null)
        {
            cleanupTimer.Timeout += () =>
            {
                if (GodotObject.IsInstanceValid(host))
                    host.QueueFree();
            };
        }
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
        }
        else
        {
            (burnCenterUv, _) = ComputeBurnPlacement(cardNode, card, cardNode.GetInstanceId());
            radius = 0.078f;
        }

        Control? vfxContainer = NCombatRoom.Instance?.CombatVfxContainer;
        bool useCombatVfx = vfxContainer != null &&
            GodotObject.IsInstanceValid(vfxContainer) &&
            vfxContainer.IsInsideTree() &&
            cardNode.IsInsideTree();

        if (!useCombatVfx)
        {
            PlayFallbackParticlesOnCard(cardNode, burnCenterUv, radius, "stabilize", 0.75);
            return;
        }

        Control? particleEffect = InstantiateParticleEffect(burnCenterUv, radius * ViewportVisualHeight);
        if (particleEffect == null)
            return;

        Transform2D localXf = vfxContainer!.GetGlobalTransform().AffineInverse() * cardNode.GetGlobalTransform();
        var host = new Control
        {
            Name = "MeltingStabilizeVfx",
            MouseFilter = MouseFilterEnum.Ignore,
            ProcessMode = ProcessModeEnum.Always,
            ZAsRelative = false,
            ZIndex = 11,
            Position = localXf.Origin,
            Rotation = localXf.Rotation,
            Scale = localXf.Scale,
        };
        host.AddChild(particleEffect);
        vfxContainer.AddChild(host);

        if (particleEffect.GetNodeOrNull<AnimationPlayer>("AnimationPlayer") is { } ap)
        {
            ap.AnimationFinished += _ =>
            {
                if (GodotObject.IsInstanceValid(host))
                    host.QueueFree();
            };
            ap.Play("stabilize");
        }

        SceneTreeTimer? safetyTimer = host.GetTree()?.CreateTimer(0.85, processAlways: true);
        if (safetyTimer != null)
        {
            safetyTimer.Timeout += () =>
            {
                if (GodotObject.IsInstanceValid(host))
                    host.QueueFree();
            };
        }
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

        effect.SetMeta(TransientVfxMetaKey, true);
        overlayContainer.AddChild(effect);

        if (effect.GetNodeOrNull<AnimationPlayer>("AnimationPlayer") is { } ap)
        {
            ap.AnimationFinished += _ =>
            {
                if (GodotObject.IsInstanceValid(effect))
                    effect.QueueFree();
            };
            ap.Play(animationName);
        }

        SceneTreeTimer? timer = effect.GetTree()?.CreateTimer(fallbackSeconds, processAlways: true);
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
        effect.ProcessMode = ProcessModeEnum.Always;
        effect.Position = BurnUvToCardLocal(burnCenterUv);

        UpdateParticleRingRadii(
            effect.GetNodeOrNull<GpuParticles2D>("SmokeWisps"),
            effect.GetNodeOrNull<GpuParticles2D>("EmberSparks"),
            effect.GetNodeOrNull<GpuParticles2D>("CharAshFlakes"),
            effect.GetNodeOrNull<GpuParticles2D>("BurnAwayAshBurst"),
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
