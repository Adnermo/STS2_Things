using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using Godot;
using HarmonyLib;
using MegaCrit.Sts2.Core.Entities.Creatures;
using MegaCrit.Sts2.Core.Helpers;
using MegaCrit.Sts2.Core.Nodes;
using MegaCrit.Sts2.Core.Nodes.Combat;
using MegaCrit.Sts2.Core.Nodes.CommonUi;
using MegaCrit.Sts2.Core.Nodes.Relics;
using MegaCrit.Sts2.Core.TestSupport;
using STS2_Things.Features.JourneyProps;

namespace STS2_Things.Visuals;

/// <summary>
/// Per-carriage detached <see cref="NCreature"/> target proxy mounted directly on each carriage of the
/// Parallel Forest Train consist. Hosts:
/// - Hitbox covering the active carriage body &amp; rooftop automatic machine-gun turret (strictly behind foreground actors)
/// - Permanent native vanilla <see cref="MultiAttackIntent"/> (<c>2×2</c> / <c>2×3</c>) anchored directly beneath the
///   rooftop turret mount on the upper carriage hull, with live canvas-space clearance below <see cref="NTopBar"/> and
///   <see cref="NRelicInventory"/> rows (including 2–4 relic rows in late Act 3 across 16:9 / 16:10 / 21:9 / 4:3)
/// - Deep-blue vanilla <see cref="NCreatureStateDisplay"/> HP bar (hidden by default; revealed strictly while aimed at by
///   a single-target Attack card or briefly after taking non-lethal damage, matching all <c>JourneyProps</c> rules)
/// </summary>
[GlobalClass]
public partial class NParallelTrainCarTarget : Control, IJourneyPropVisualTarget
{
    private const float PostHitBarRevealSeconds = 0.88f;
    private const float HitboxHalfWidthPx = 490f;
    private const float HitboxTopOffsetPx = -605f;
    private const float HitboxBottomOffsetPx = -80f;

    // Seat the intent directly beneath the rooftop turret pedestal on the dark upper carriage fascia/bay header
    // so it reads immediately as turret firepower and stays clear of 2 full Act 3 relic rows at 1920x1080 by default.
    private static readonly Vector2 DefaultIntentOffsetFromTurretBase = new(0f, 72f);
    private const float DefaultIntentHeightLocalPx = 64f; // Matches intent.tscn custom_minimum_size.y
    private const float IntentBobUpPeakLocalPx = 18f;     // Matches NIntent._Process peak upward bob (sin*10 + 8)
    private const float RelicClearanceMarginPx = 14f;     // Canvas-space gap below top bar / lowest relic row
    private const float DefaultHealthBarLocalY = -335f;
    private const float IntentToHealthBarMinDeltaLocalY = 58f; // 32 half-height + 2 down-bob + 7 HP label top + 17 gap
    private const float MaxIntentLocalY = -215f;          // Keeps intent & pushed HP bar above open-deck railing
    private const float LayoutSyncEpsilonLocalPx = 0.25f;
    private const float MaxPlausibleTopBarBgBottomPx = 260f;
    private const float MaxPlausibleRelicBottomViewportFrac = 0.60f;

    private static readonly MethodInfo? NCreatureUpdateBoundsMethod =
        AccessTools.Method(typeof(NCreature), "UpdateBounds", [typeof(Node)]);

    private static readonly FieldInfo? StateDisplayHpBarHitboxField =
        AccessTools.Field(typeof(NCreatureStateDisplay), "_hpBarHitbox");

#if !STS2_V113_1
    private static readonly FieldInfo? StateDisplayOriginalPosField =
        AccessTools.Field(typeof(NCreatureStateDisplay), "_originalPosition");
#endif

    private NJourneyTrainBackground? _ownerBackground;
    private ThingsPropInstance? _prop;
    private NCreature? _creatureProxy;
    private NCreatureStateDisplay? _stateDisplay;
    private NTopBar? _cachedTopBar;
    private Control? _cachedTopBarBg;

    private int _carIndex;
    private Vector2 _turretLocalOffset;
    private bool _isActiveTarget;
    private bool _isWrecked;
    private bool _isTargeted;
    private float _postHitRevealTimer;
    private Tween? _barFadeTween;

    private bool _hasAppliedIntentLayout;
    private float _lastAppliedIntentLocalY;
    private float _lastAppliedIntentWidthLocal;
    private float _lastAppliedIntentHeightLocal;
    private bool _hasAppliedBarLayout;
    private float _lastAppliedBarLocalY;

    public NCreature? CreatureProxy => _creatureProxy;
    public ThingsPropInstance? PropInstance => _prop;
    public int CarIndex => _carIndex;
    public bool IsActiveTarget => _isActiveTarget && !_isWrecked;

    public void Initialize(
        NJourneyTrainBackground ownerBackground,
        ThingsPropInstance propInstance,
        int carIndex,
        Vector2 carRailAnchorLocalPos,
        Vector2 turretLocalOffsetFromRailAnchor)
    {
        _ownerBackground = ownerBackground;
        _prop = propInstance;
        _carIndex = carIndex;
        _turretLocalOffset = turretLocalOffsetFromRailAnchor;
        _isWrecked = propInstance.IsBroken;
        _isActiveTarget = propInstance.IsActiveParallelTarget && !_isWrecked;

        Name = $"ParallelCarTarget_{carIndex}_{propInstance.ReservedCombatId}";
        Position = carRailAnchorLocalPos;
        MouseFilter = MouseFilterEnum.Ignore;

        if (!TestMode.IsOn)
        {
            MountDetachedCreatureProxy(propInstance);
        }
    }

    public void SetActiveCombatTarget(bool active)
    {
        _isActiveTarget = active && !_isWrecked;
        if (!_isActiveTarget)
        {
            SetTargetedByIndicator(false);
            _postHitRevealTimer = 0f;
            HideHealthBarImmediate();
            SetIntentVisible(false);
            SetProxyHitboxInteractable(false);
            return;
        }

        SetProxyHitboxInteractable(true);
        RefreshNativeIntent(revealImmediately: true);
    }

    public void SetTargetedByIndicator(bool targeted)
    {
        if (!_isActiveTarget || _isWrecked)
            targeted = false;

        if (_isTargeted == targeted)
            return;

        _isTargeted = targeted;
        if (_ownerBackground != null && GodotObject.IsInstanceValid(_ownerBackground))
            _ownerBackground.SetParallelCarTargetHighlight(_carIndex, targeted);

        if (_stateDisplay == null || !GodotObject.IsInstanceValid(_stateDisplay))
            return;

        if (targeted)
        {
            ShowHealthBar(withNameplate: true);
        }
        else
        {
            _stateDisplay.HideNameplate();
            if (_postHitRevealTimer <= 0f)
                HideHealthBarImmediate();
        }
    }

    public void OnPropDamaged(int unblockedDamage)
    {
        if (_isWrecked || !GodotObject.IsInstanceValid(this))
            return;

        _postHitRevealTimer = PostHitBarRevealSeconds;
        ShowHealthBar(withNameplate: _isTargeted);

        if (_ownerBackground != null && GodotObject.IsInstanceValid(_ownerBackground))
        {
            float hpRatio = _prop != null && _prop.ShadowCreature.MaxHp > 0
                ? Math.Clamp(1f - (_prop.ShadowCreature.CurrentHp / (float)_prop.ShadowCreature.MaxHp), 0f, 1f)
                : 0f;
            _ownerBackground.OnParallelCarVisualDamaged(_carIndex, unblockedDamage, hpRatio);
        }
    }

    public void OnPropBroken(ThingsFloorPickupInstance? spawnedPickup)
    {
        _ = spawnedPickup;
        if (_isWrecked || !GodotObject.IsInstanceValid(this))
            return;

        _isWrecked = true;
        _isActiveTarget = false;
        _isTargeted = false;
        _postHitRevealTimer = 0f;

        if (_ownerBackground != null && GodotObject.IsInstanceValid(_ownerBackground))
            _ownerBackground.SetParallelCarTargetHighlight(_carIndex, false);

        SetIntentVisible(false);
        HideHealthBarImmediate();
        SetProxyHitboxInteractable(false);
    }

    public void RefreshNativeIntent(bool revealImmediately = false)
    {
        if (_creatureProxy == null || !GodotObject.IsInstanceValid(_creatureProxy) || _prop == null)
            return;

        if (!_isActiveTarget || _isWrecked || _prop.IsBroken)
        {
            SetIntentVisible(false);
            return;
        }

        if (_prop.ShadowCreature.CombatState != null)
        {
            var targets = _prop.ShadowCreature.CombatState.Players.Select(static p => p.Creature).ToList();
            if (targets.Count > 0)
            {
                TaskHelper.RunSafely(_creatureProxy.UpdateIntent(targets));
            }
        }

        if (_creatureProxy.IntentContainer != null && GodotObject.IsInstanceValid(_creatureProxy.IntentContainer))
        {
            _creatureProxy.IntentContainer.Visible = true;
            _creatureProxy.IntentContainer.ZAsRelative = false;
            _creatureProxy.IntentContainer.ZIndex = NJourneyPropNode.HealthBarWorldZIndex;
            SyncIntentAndHealthBarVerticalClearance(force: false);
            if (revealImmediately)
            {
                _creatureProxy.IntentContainer.Modulate = Colors.White;
            }
            else
            {
                TaskHelper.RunSafely(_creatureProxy.RefreshIntents());
            }
        }
    }

    public override void _Process(double delta)
    {
        if (_isActiveTarget && !_isWrecked)
        {
            SyncIntentAndHealthBarVerticalClearance(force: false);
        }

        if (_postHitRevealTimer > 0f && !_isWrecked)
        {
            _postHitRevealTimer -= (float)Math.Clamp(delta, 0.0, 0.08);
            if (_postHitRevealTimer <= 0f && !_isTargeted)
            {
                FadeOutHealthBar(0.24f);
            }
        }
    }

    public override void _ExitTree()
    {
        _barFadeTween?.Kill();
        _cachedTopBar = null;
        _cachedTopBarBg = null;
    }

    private void MountDetachedCreatureProxy(ThingsPropInstance propInstance)
    {
        NCreature? creatureNode = NCreature.Create(propInstance.ShadowCreature);
        if (creatureNode == null)
            return;

        _creatureProxy = creatureNode;
        creatureNode.Name = $"ParallelCarProxy_{_carIndex}_{propInstance.ReservedCombatId}";
        creatureNode.Position = Vector2.Zero;
        creatureNode.MouseFilter = MouseFilterEnum.Ignore;
        AddChild(creatureNode);

        ConfigureDetachedCreatureLayout(creatureNode);
        ThingsJourneyPropRegistry.BindVisualTarget(propInstance, this, creatureNode);

        Callable.From(() =>
        {
            if (GodotObject.IsInstanceValid(this) && GodotObject.IsInstanceValid(creatureNode))
            {
                ConfigureDetachedCreatureLayout(creatureNode);
                SetActiveCombatTarget(_isActiveTarget);
            }
        }).CallDeferred();
    }

    private void ConfigureDetachedCreatureLayout(NCreature creatureNode)
    {
        float hitboxW = HitboxHalfWidthPx * 2f;
        float hitboxH = HitboxBottomOffsetPx - HitboxTopOffsetPx;

        if (creatureNode.Visuals != null && GodotObject.IsInstanceValid(creatureNode.Visuals))
        {
            Control bounds = creatureNode.Visuals.Bounds;
            if (bounds != null && GodotObject.IsInstanceValid(bounds))
            {
                bounds.OffsetLeft = -HitboxHalfWidthPx;
                bounds.OffsetRight = HitboxHalfWidthPx;
                bounds.OffsetTop = HitboxTopOffsetPx;
                bounds.OffsetBottom = HitboxBottomOffsetPx;
                bounds.Position = new Vector2(-HitboxHalfWidthPx, HitboxTopOffsetPx);
                bounds.Size = new Vector2(hitboxW, hitboxH);
            }

            if (creatureNode.Visuals.VfxSpawnPosition != null && GodotObject.IsInstanceValid(creatureNode.Visuals.VfxSpawnPosition))
            {
                creatureNode.Visuals.VfxSpawnPosition.Position = new Vector2(0f, -290f);
            }

            // Place the vanilla 2x2 / 2x3 intent directly beneath the rooftop turret pedestal on the dark upper
            // carriage fascia/bay header so it stays clear of the top bar & Act 3 relic rows across aspect ratios.
            if (creatureNode.Visuals.IntentPosition != null && GodotObject.IsInstanceValid(creatureNode.Visuals.IntentPosition))
            {
                creatureNode.Visuals.IntentPosition.Position = _turretLocalOffset + DefaultIntentOffsetFromTurretBase;
            }

            NCreatureUpdateBoundsMethod?.Invoke(creatureNode, [creatureNode.Visuals]);
        }

        if (creatureNode.IntentContainer != null && GodotObject.IsInstanceValid(creatureNode.IntentContainer))
        {
            creatureNode.IntentContainer.ZAsRelative = false;
            creatureNode.IntentContainer.ZIndex = NJourneyPropNode.HealthBarWorldZIndex;
            creatureNode.IntentContainer.Visible = _isActiveTarget && !_isWrecked;
        }

        _stateDisplay = creatureNode.GetNodeOrNull<NCreatureStateDisplay>("%HealthBar");
        if (_stateDisplay != null && GodotObject.IsInstanceValid(_stateDisplay))
        {
            // Keep the deep-blue HP bar crisp on the exposed upper carriage hull (clear of foreground fighter heads/HP bars)
            _stateDisplay.ZAsRelative = false;
            _stateDisplay.ZIndex = NJourneyPropNode.HealthBarWorldZIndex;
            if (StateDisplayHpBarHitboxField?.GetValue(_stateDisplay) is Control hpHitbox &&
                GodotObject.IsInstanceValid(hpHitbox))
            {
                hpHitbox.MouseFilter = MouseFilterEnum.Ignore;
            }

            if (!_isTargeted && _postHitRevealTimer <= 0f)
                HideHealthBarImmediate();
        }

        SyncIntentAndHealthBarVerticalClearance(force: true);
        SetProxyHitboxInteractable(_isActiveTarget && !_isWrecked);
    }

    private void SyncIntentAndHealthBarVerticalClearance(bool force)
    {
        if (_creatureProxy == null || !GodotObject.IsInstanceValid(_creatureProxy))
            return;

        Vector2 defaultIntentLocal = _turretLocalOffset + DefaultIntentOffsetFromTurretBase;
        float targetIntentLocalY = defaultIntentLocal.Y;

        Control? intentContainer = _creatureProxy.IntentContainer;
        if (intentContainer != null && GodotObject.IsInstanceValid(intentContainer))
        {
            float intentWidthLocal = intentContainer.Size.X;
            float intentHeightLocal = MathF.Max(intentContainer.Size.Y, DefaultIntentHeightLocalPx);
            float visualTopOffsetFromCenterLocal = intentHeightLocal * 0.5f + IntentBobUpPeakLocalPx;

            if (_creatureProxy.IsInsideTree() && TryGetTopHudBottomCanvasY(out float hudBottomCanvasY))
            {
                Transform2D proxyCanvasTransform = _creatureProxy.GetGlobalTransformWithCanvas();
                float canvasScaleY = proxyCanvasTransform.Y.Length();
                if (canvasScaleY > 0.05f)
                {
                    Vector2 defaultVisualTopLocal = new(
                        defaultIntentLocal.X,
                        defaultIntentLocal.Y - visualTopOffsetFromCenterLocal);
                    float defaultVisualTopCanvasY = (proxyCanvasTransform * defaultVisualTopLocal).Y;
                    float deficitCanvasY = (hudBottomCanvasY + RelicClearanceMarginPx) - defaultVisualTopCanvasY;
                    if (deficitCanvasY > 0f)
                    {
                        float maxClampLocalY = MathF.Max(defaultIntentLocal.Y, MaxIntentLocalY);
                        targetIntentLocalY = MathF.Min(
                            defaultIntentLocal.Y + deficitCanvasY / canvasScaleY,
                            maxClampLocalY);
                    }
                }
            }

            if (force ||
                !_hasAppliedIntentLayout ||
                MathF.Abs(targetIntentLocalY - _lastAppliedIntentLocalY) > LayoutSyncEpsilonLocalPx ||
                MathF.Abs(intentWidthLocal - _lastAppliedIntentWidthLocal) > LayoutSyncEpsilonLocalPx ||
                MathF.Abs(intentHeightLocal - _lastAppliedIntentHeightLocal) > LayoutSyncEpsilonLocalPx)
            {
                Vector2 intentAnchorLocal = new(defaultIntentLocal.X, targetIntentLocalY);
                if (_creatureProxy.Visuals?.IntentPosition != null &&
                    GodotObject.IsInstanceValid(_creatureProxy.Visuals.IntentPosition))
                {
                    _creatureProxy.Visuals.IntentPosition.Position = intentAnchorLocal;
                }

                intentContainer.Position = new Vector2(
                    intentAnchorLocal.X - intentWidthLocal * 0.5f,
                    intentAnchorLocal.Y - intentHeightLocal * 0.5f);

                _hasAppliedIntentLayout = true;
                _lastAppliedIntentLocalY = targetIntentLocalY;
                _lastAppliedIntentWidthLocal = intentWidthLocal;
                _lastAppliedIntentHeightLocal = intentHeightLocal;
            }
        }

        if (_stateDisplay != null && GodotObject.IsInstanceValid(_stateDisplay))
        {
            float targetBarLocalY = MathF.Max(
                DefaultHealthBarLocalY,
                targetIntentLocalY + IntentToHealthBarMinDeltaLocalY);

            if (force ||
                !_hasAppliedBarLayout ||
                MathF.Abs(targetBarLocalY - _lastAppliedBarLocalY) > LayoutSyncEpsilonLocalPx)
            {
                Vector2 barPos = new(0f, targetBarLocalY);
#if STS2_V113_1
                _stateDisplay.Reposition(barPos);
#else
                _stateDisplay.Position = barPos;
                StateDisplayOriginalPosField?.SetValue(_stateDisplay, barPos);
#endif
                _hasAppliedBarLayout = true;
                _lastAppliedBarLocalY = targetBarLocalY;
            }
        }
    }

    private bool TryGetTopHudBottomCanvasY(out float bottomCanvasY)
    {
        bottomCanvasY = 0f;
        NRun? run = NRun.Instance;
        if (run == null || !GodotObject.IsInstanceValid(run))
            return false;

        NGlobalUi? globalUi = run.GlobalUi;
        if (globalUi == null || !GodotObject.IsInstanceValid(globalUi) || !globalUi.IsInsideTree())
            return false;

        Viewport? myViewport = GetViewport();
        if (myViewport == null || !ReferenceEquals(globalUi.GetViewport(), myViewport))
            return false;

        bool found = false;
        float maxBottomY = 0f;

        // NTopBar uses full-screen anchors_preset=15, so measure its BgImage child rather than TopBar.GetGlobalRect().
        NTopBar? topBar = globalUi.TopBar;
        if (topBar != null && GodotObject.IsInstanceValid(topBar) && topBar.Visible && topBar.IsInsideTree())
        {
            if (!ReferenceEquals(topBar, _cachedTopBar))
            {
                _cachedTopBar = topBar;
                _cachedTopBarBg = topBar.GetNodeOrNull<Control>("BgImage");
            }

            if (_cachedTopBarBg != null &&
                GodotObject.IsInstanceValid(_cachedTopBarBg) &&
                _cachedTopBarBg.Visible &&
                _cachedTopBarBg.Size.Y > 1f)
            {
                float bgBottomY = (_cachedTopBarBg.GetGlobalTransformWithCanvas() * new Vector2(0f, _cachedTopBarBg.Size.Y)).Y;
                if (bgBottomY > 0f && bgBottomY <= MaxPlausibleTopBarBgBottomPx)
                {
                    maxBottomY = MathF.Max(maxBottomY, bgBottomY);
                    found = true;
                }
            }
        }

        // NRelicInventory is an HFlowContainer anchored down to offset_bottom=-478 (y=602 at 1080p), so never read
        // RelicInventory.GetGlobalRect().End.Y. Combine vanilla's GetBottomOfInventory() with live holder bottoms.
        NRelicInventory? relicInventory = globalUi.RelicInventory;
        if (relicInventory != null && GodotObject.IsInstanceValid(relicInventory) && relicInventory.IsInsideTree())
        {
            float viewportHeight = GetViewportRect().Size.Y;
            if (viewportHeight <= 1f)
                viewportHeight = 1080f;
            float maxPlausibleRelicY = viewportHeight * MaxPlausibleRelicBottomViewportFrac;

            if (relicInventory.GetLineCount() > 0 &&
                relicInventory.GetChildCount() > 0 &&
                relicInventory.GetChildOrNull<Control>(0) != null)
            {
                Vector2 bottomLocal = relicInventory.GetBottomOfInventory();
                float invBottomY = relicInventory.GetParent() is CanvasItem parentItem && GodotObject.IsInstanceValid(parentItem)
                    ? (parentItem.GetGlobalTransformWithCanvas() * bottomLocal).Y
                    : bottomLocal.Y;
                if (invBottomY > 0f && invBottomY <= maxPlausibleRelicY)
                {
                    maxBottomY = MathF.Max(maxBottomY, invBottomY);
                    found = true;
                }
            }

            if (relicInventory.Visible && relicInventory.GlobalPosition.Y >= 0f)
            {
                IReadOnlyList<NRelicInventoryHolder>? holders = relicInventory.RelicNodes;
                int count = holders?.Count ?? 0;
                for (int i = 0; i < count; i++)
                {
                    NRelicInventoryHolder? holder = holders![i];
                    if (holder == null ||
                        !GodotObject.IsInstanceValid(holder) ||
                        !holder.Visible ||
                        !holder.IsInsideTree() ||
                        holder.Size.Y <= 1f)
                    {
                        continue;
                    }

                    float holderBottomY = (holder.GetGlobalTransformWithCanvas() * new Vector2(0f, holder.Size.Y)).Y;
                    if (holderBottomY > maxBottomY && holderBottomY <= maxPlausibleRelicY)
                    {
                        maxBottomY = holderBottomY;
                        found = true;
                    }
                }
            }
        }

        if (!found)
            return false;

        bottomCanvasY = maxBottomY;
        return true;
    }

    private void SetProxyHitboxInteractable(bool interactable)
    {
        if (_creatureProxy == null || !GodotObject.IsInstanceValid(_creatureProxy))
            return;

        if (!interactable)
        {
            _creatureProxy.HideHoverTips();
            _creatureProxy.HideSingleSelectReticle();
            _creatureProxy.HideMultiselectReticle();
        }

        if (_creatureProxy.Hitbox != null && GodotObject.IsInstanceValid(_creatureProxy.Hitbox))
        {
            _creatureProxy.Hitbox.MouseFilter = interactable ? MouseFilterEnum.Stop : MouseFilterEnum.Ignore;
            _creatureProxy.Hitbox.FocusMode = FocusModeEnum.None;
            _creatureProxy.Hitbox.Visible = interactable;
        }
    }

    private void SetIntentVisible(bool visible)
    {
        if (_creatureProxy?.IntentContainer != null && GodotObject.IsInstanceValid(_creatureProxy.IntentContainer))
        {
            _creatureProxy.IntentContainer.Visible = visible;
            if (!visible)
                _creatureProxy.IntentContainer.Modulate = Colors.Transparent;
        }
    }

    private void ShowHealthBar(bool withNameplate)
    {
        if (_stateDisplay == null || !GodotObject.IsInstanceValid(_stateDisplay))
            return;

        _barFadeTween?.Kill();
        _stateDisplay.Visible = true;
        _stateDisplay.ZAsRelative = false;
        _stateDisplay.ZIndex = NJourneyPropNode.HealthBarWorldZIndex;

        Color cur = _stateDisplay.Modulate;
        if (cur.A < 0.95f)
        {
            _stateDisplay.Modulate = new Color(1f, 1f, 1f, MathF.Max(cur.A, 0.25f));
            _barFadeTween = CreateTween();
            _barFadeTween.TweenProperty(_stateDisplay, "modulate:a", 1f, 0.09)
                .SetEase(Tween.EaseType.Out)
                .SetTrans(Tween.TransitionType.Quad);
        }
        else
        {
            _stateDisplay.Modulate = Colors.White;
        }

        if (withNameplate)
            _stateDisplay.ShowNameplate();
    }

    private void FadeOutHealthBar(float duration)
    {
        if (_stateDisplay == null || !GodotObject.IsInstanceValid(_stateDisplay))
            return;

        _barFadeTween?.Kill();
        _barFadeTween = CreateTween();
        _barFadeTween.TweenProperty(_stateDisplay, "modulate:a", 0f, duration)
            .SetEase(Tween.EaseType.Out)
            .SetTrans(Tween.TransitionType.Sine);
        _barFadeTween.TweenCallback(Callable.From(() =>
        {
            if (GodotObject.IsInstanceValid(_stateDisplay) && !_isTargeted && _postHitRevealTimer <= 0f)
                _stateDisplay.Visible = false;
        }));
    }

    private void HideHealthBarImmediate()
    {
        _barFadeTween?.Kill();
        if (_stateDisplay == null || !GodotObject.IsInstanceValid(_stateDisplay))
            return;

        _stateDisplay.HideImmediately();
        _stateDisplay.Visible = false;
    }
}
