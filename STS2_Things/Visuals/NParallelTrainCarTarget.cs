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
/// - Always-visible deep-blue vanilla <see cref="NCreatureStateDisplay"/> HP bar anchored directly beneath the intent
///   whenever the carriage is the active armed combat target, paired with normal mouse-hover nameplate/highlight/tooltip
///   inspection and immediate tween-safe teardown when inactive or wrecked.
/// </summary>
[GlobalClass]
public partial class NParallelTrainCarTarget : Control, IJourneyPropVisualTarget
{
    private const float HitboxHalfWidthPx = 490f;
    private const float HitboxTopOffsetPx = -605f;
    private const float HitboxBottomOffsetPx = -80f;
    private const float HealthBarHalfWidthPx = 140f;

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

    private static readonly FieldInfo? StateDisplayOriginalPosField =
        AccessTools.Field(typeof(NCreatureStateDisplay), "_originalPosition");

    private static readonly FieldInfo? StateDisplayShowHideTweenField =
        AccessTools.Field(typeof(NCreatureStateDisplay), "_showHideTween");

    private static readonly FieldInfo? CreatureIntentFadeTweenField =
        AccessTools.Field(typeof(NCreature), "_intentFadeTween");

    private NJourneyTrainBackground? _ownerBackground;
    private ThingsPropInstance? _prop;
    private NCreature? _creatureProxy;
    private NCreatureStateDisplay? _stateDisplay;
    private Control? _hpBarBounds;
    private Control? _nameplateContainer;
    private NTopBar? _cachedTopBar;
    private Control? _cachedTopBarBg;
    private NRun? _cachedHudRun;
    private NRelicInventory? _cachedHudRelicInventory;
    private float _cachedHudViewportHeight = -1f;
    private bool _cachedHudTopBarVisible;
    private float _cachedHudTopBarBgSizeY = -1f;
    private bool _cachedHudRelicVisible;
    private int _cachedHudRelicCount = -1;
    private int _cachedHudRelicLineCount = -1;
    private bool _hasCachedHudResult;
    private bool _cachedHudFound;
    private float _cachedHudBottomCanvasY;
    private float _hudScanCooldown;

    private int _carIndex;
    private Vector2 _turretLocalOffset;
    private bool _isActiveTarget;
    private bool _isWrecked;
    private bool _isTargeted;
    private bool _isMouseHovered;
    private bool _isNameplateShown;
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
            _isTargeted = false;
            _isMouseHovered = false;
            if (_ownerBackground != null && GodotObject.IsInstanceValid(_ownerBackground))
                _ownerBackground.SetParallelCarTargetHighlight(_carIndex, false);
            HideHealthBarImmediate();
            SetIntentVisible(false);
            SetProxyHitboxInteractable(false);
            return;
        }

        SetProxyHitboxInteractable(true);
        SyncIntentAndHealthBarVerticalClearance(force: true);
        ShowHealthBarImmediate();
        RefreshNativeIntent(revealImmediately: true);
        SyncHoverAndTargetFeedback();
    }

    public void SetTargetedByIndicator(bool targeted)
    {
        bool nextTargeted = _isActiveTarget && !_isWrecked && targeted;
        if (_isTargeted == nextTargeted)
            return;

        _isTargeted = nextTargeted;
        SyncHoverAndTargetFeedback();
    }

    public void SetMouseHovered(bool hovered)
    {
        bool nextHovered = _isActiveTarget && !_isWrecked && hovered;
        if (_isMouseHovered == nextHovered)
            return;

        _isMouseHovered = nextHovered;
        SyncHoverAndTargetFeedback();
    }

    public void OnPropDamaged(int unblockedDamage)
    {
        if (_isWrecked || !GodotObject.IsInstanceValid(this))
            return;

        if (_isActiveTarget)
            ShowHealthBarImmediate();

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
        _isMouseHovered = false;

        if (_ownerBackground != null && GodotObject.IsInstanceValid(_ownerBackground))
            _ownerBackground.SetParallelCarTargetHighlight(_carIndex, false);

        KillCreatureIntentFadeTween();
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
                KillCreatureIntentFadeTween();
                _creatureProxy.IntentContainer.Modulate = Colors.White;
            }
            else
            {
                TaskHelper.RunSafely(_creatureProxy.RefreshIntents());
            }
        }

        ShowHealthBarImmediate();
    }

    public override void _Process(double delta)
    {
        float dt = (float)Math.Clamp(delta, 0.0, 0.08);
        if (_hudScanCooldown > 0f)
            _hudScanCooldown = MathF.Max(0f, _hudScanCooldown - dt);

        if (_isActiveTarget && !_isWrecked)
        {
            SyncIntentAndHealthBarVerticalClearance(force: false);
            EnsureActiveHealthBarVisible();
        }
    }

    public override void _ExitTree()
    {
        _barFadeTween?.Kill();
        KillStateDisplayShowHideTween();
        KillCreatureIntentFadeTween();
        _cachedTopBar = null;
        _cachedTopBarBg = null;
        _cachedHudRun = null;
        _cachedHudRelicInventory = null;
        _hasCachedHudResult = false;
    }

    private void SyncHoverAndTargetFeedback()
    {
        bool active = _isActiveTarget && !_isWrecked;
        if (!active)
        {
            _isTargeted = false;
            _isMouseHovered = false;
            if (_ownerBackground != null && GodotObject.IsInstanceValid(_ownerBackground))
                _ownerBackground.SetParallelCarTargetHighlight(_carIndex, false);
            HideHealthBarImmediate();
            return;
        }

        bool highlighted = _isTargeted || _isMouseHovered;
        if (_ownerBackground != null && GodotObject.IsInstanceValid(_ownerBackground))
            _ownerBackground.SetParallelCarTargetHighlight(_carIndex, highlighted);

        if (_stateDisplay == null || !GodotObject.IsInstanceValid(_stateDisplay))
            return;

        EnsureActiveHealthBarVisible();

        if (highlighted)
        {
            if (!_isNameplateShown)
            {
                _stateDisplay.ShowNameplate();
                _isNameplateShown = true;
            }
        }
        else if (_isNameplateShown)
        {
            _stateDisplay.HideNameplate();
            _isNameplateShown = false;
        }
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
            if (_hpBarBounds == null || !GodotObject.IsInstanceValid(_hpBarBounds))
            {
                _hpBarBounds = new Control
                {
                    Name = "ParallelCarHpBarBounds",
                    MouseFilter = MouseFilterEnum.Ignore,
                };
                creatureNode.AddChild(_hpBarBounds);
            }

            _hpBarBounds.Position = new Vector2(-HealthBarHalfWidthPx, HitboxTopOffsetPx);
            _hpBarBounds.Size = new Vector2(HealthBarHalfWidthPx * 2f, hitboxH);
            _nameplateContainer = _stateDisplay.GetNodeOrNull<Control>("%NameplateContainer");

            // Keep the deep-blue HP bar compact & centered beneath the turret intent (never stretched across the 980px carriage hitbox)
            _stateDisplay.ZAsRelative = false;
            _stateDisplay.ZIndex = NJourneyPropNode.HealthBarWorldZIndex;
            ApplyHealthBarBounds(force: true);
            if (StateDisplayHpBarHitboxField?.GetValue(_stateDisplay) is Control hpHitbox &&
                GodotObject.IsInstanceValid(hpHitbox))
            {
                hpHitbox.MouseFilter = MouseFilterEnum.Ignore;
            }
        }

        SyncIntentAndHealthBarVerticalClearance(force: true);
        if (_isActiveTarget && !_isWrecked)
        {
            ShowHealthBarImmediate();
            SyncHoverAndTargetFeedback();
        }
        else
        {
            HideHealthBarImmediate();
        }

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

            if (_creatureProxy.IsInsideTree() && TryGetTopHudBottomCanvasY(out float hudBottomCanvasY, forceRescan: force))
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
                MathF.Abs(targetBarLocalY - _lastAppliedBarLocalY) > LayoutSyncEpsilonLocalPx ||
                MathF.Abs(_stateDisplay.Position.Y - targetBarLocalY) > LayoutSyncEpsilonLocalPx)
            {
                Vector2 barPos = new(0f, targetBarLocalY);
                _stateDisplay.Position = barPos;
                StateDisplayOriginalPosField?.SetValue(_stateDisplay, barPos);
                _hasAppliedBarLayout = true;
                _lastAppliedBarLocalY = targetBarLocalY;
            }

            ApplyHealthBarBounds(force: force);
        }
    }

    private void ApplyHealthBarBounds(bool force)
    {
        if (_stateDisplay == null || !GodotObject.IsInstanceValid(_stateDisplay) ||
            _hpBarBounds == null || !GodotObject.IsInstanceValid(_hpBarBounds))
        {
            return;
        }

        if (!force &&
            _nameplateContainer != null &&
            GodotObject.IsInstanceValid(_nameplateContainer) &&
            Mathf.IsEqualApprox(_nameplateContainer.Size.X, _hpBarBounds.Size.X) &&
            Mathf.IsEqualApprox(_nameplateContainer.GlobalPosition.X, _hpBarBounds.GlobalPosition.X))
        {
            return;
        }

        _stateDisplay.SetCreatureBounds(_hpBarBounds);
    }

    private bool TryGetTopHudBottomCanvasY(out float bottomCanvasY, bool forceRescan = false)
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

        NTopBar? topBar = globalUi.TopBar;
        bool topBarValid = topBar != null && GodotObject.IsInstanceValid(topBar) && topBar.IsInsideTree();
        bool topBarVisible = topBarValid && topBar!.Visible;
        if (topBarValid && !ReferenceEquals(topBar, _cachedTopBar))
        {
            _cachedTopBar = topBar;
            _cachedTopBarBg = topBar!.GetNodeOrNull<Control>("BgImage");
        }
        float topBarBgHeight = (_cachedTopBarBg != null &&
            GodotObject.IsInstanceValid(_cachedTopBarBg) &&
            _cachedTopBarBg.Visible)
            ? _cachedTopBarBg.Size.Y
            : -1f;

        NRelicInventory? relicInventory = globalUi.RelicInventory;
        bool relicValid = relicInventory != null && GodotObject.IsInstanceValid(relicInventory) && relicInventory.IsInsideTree();
        bool relicVisible = relicValid && relicInventory!.Visible;
        int relicCount = relicValid ? (relicInventory!.RelicNodes?.Count ?? 0) : -1;
        int lineCount = relicValid ? relicInventory!.GetLineCount() : -1;
        float viewportHeight = GetViewportRect().Size.Y;
        if (viewportHeight <= 1f)
            viewportHeight = 1080f;

        bool canReuseCache = !forceRescan &&
            _hasCachedHudResult &&
            _hudScanCooldown > 0f &&
            ReferenceEquals(run, _cachedHudRun) &&
            ReferenceEquals(relicInventory, _cachedHudRelicInventory) &&
            MathF.Abs(viewportHeight - _cachedHudViewportHeight) <= 0.5f &&
            topBarVisible == _cachedHudTopBarVisible &&
            MathF.Abs(topBarBgHeight - _cachedHudTopBarBgSizeY) <= 0.5f &&
            relicVisible == _cachedHudRelicVisible &&
            relicCount == _cachedHudRelicCount &&
            lineCount == _cachedHudRelicLineCount;
        if (canReuseCache)
        {
            bottomCanvasY = _cachedHudBottomCanvasY;
            return _cachedHudFound;
        }

        _cachedHudRun = run;
        _cachedHudRelicInventory = relicInventory;
        _cachedHudViewportHeight = viewportHeight;
        _cachedHudTopBarVisible = topBarVisible;
        _cachedHudTopBarBgSizeY = topBarBgHeight;
        _cachedHudRelicVisible = relicVisible;
        _cachedHudRelicCount = relicCount;
        _cachedHudRelicLineCount = lineCount;
        _hudScanCooldown = 0.25f;

        bool found = false;
        float maxBottomY = 0f;

        // NTopBar uses full-screen anchors_preset=15, so measure its BgImage child rather than TopBar.GetGlobalRect().
        if (topBarVisible && topBarBgHeight > 1f && _cachedTopBarBg != null)
        {
            float bgBottomY = (_cachedTopBarBg.GetGlobalTransformWithCanvas() * new Vector2(0f, topBarBgHeight)).Y;
            if (bgBottomY > 0f && bgBottomY <= MaxPlausibleTopBarBgBottomPx)
            {
                maxBottomY = MathF.Max(maxBottomY, bgBottomY);
                found = true;
            }
        }

        // NRelicInventory is an HFlowContainer anchored down to offset_bottom=-478 (y=602 at 1080p), so never read
        // RelicInventory.GetGlobalRect().End.Y. Combine vanilla's GetBottomOfInventory() with live holder bottoms.
        if (relicValid)
        {
            float maxPlausibleRelicY = viewportHeight * MaxPlausibleRelicBottomViewportFrac;

            if (lineCount > 0 &&
                relicInventory!.GetChildCount() > 0 &&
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

            if (relicVisible && relicInventory!.GlobalPosition.Y >= 0f)
            {
                IReadOnlyList<NRelicInventoryHolder>? holders = relicInventory.RelicNodes;
                for (int i = 0; i < relicCount; i++)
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

        _hasCachedHudResult = true;
        _cachedHudFound = found;
        _cachedHudBottomCanvasY = maxBottomY;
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
        if (!visible)
            KillCreatureIntentFadeTween();

        if (_creatureProxy?.IntentContainer != null && GodotObject.IsInstanceValid(_creatureProxy.IntentContainer))
        {
            _creatureProxy.IntentContainer.Visible = visible;
            if (!visible)
                _creatureProxy.IntentContainer.Modulate = Colors.Transparent;
        }
    }

    private void KillCreatureIntentFadeTween()
    {
        if (_creatureProxy == null || !GodotObject.IsInstanceValid(_creatureProxy))
            return;

        if (CreatureIntentFadeTweenField?.GetValue(_creatureProxy) is Tween intentTween)
        {
            intentTween.Kill();
            CreatureIntentFadeTweenField.SetValue(_creatureProxy, null);
        }
    }

    private void KillStateDisplayShowHideTween()
    {
        if (_stateDisplay == null || !GodotObject.IsInstanceValid(_stateDisplay))
            return;

        if (StateDisplayShowHideTweenField?.GetValue(_stateDisplay) is Tween showHideTween)
        {
            showHideTween.Kill();
            StateDisplayShowHideTweenField.SetValue(_stateDisplay, null);
        }
    }

    private void EnsureActiveHealthBarVisible()
    {
        if (!_isActiveTarget || _isWrecked || _stateDisplay == null || !GodotObject.IsInstanceValid(_stateDisplay))
            return;

        bool shouldBeVisible = !NCombatUi.IsDebugHidingHpBar;
        if (_stateDisplay.Visible != shouldBeVisible || _stateDisplay.Modulate.A < 0.99f)
        {
            ShowHealthBarImmediate();
        }
    }

    private void ShowHealthBarImmediate()
    {
        if (!_isActiveTarget || _isWrecked || _stateDisplay == null || !GodotObject.IsInstanceValid(_stateDisplay))
            return;

        _barFadeTween?.Kill();
        KillStateDisplayShowHideTween();
        _stateDisplay.Visible = !NCombatUi.IsDebugHidingHpBar;
        _stateDisplay.Modulate = Colors.White;
        _stateDisplay.ZAsRelative = false;
        _stateDisplay.ZIndex = NJourneyPropNode.HealthBarWorldZIndex;
        SyncIntentAndHealthBarVerticalClearance(force: false);
    }

    private void HideHealthBarImmediate()
    {
        _barFadeTween?.Kill();
        _isNameplateShown = false;
        if (_stateDisplay == null || !GodotObject.IsInstanceValid(_stateDisplay))
            return;

        _stateDisplay.HideImmediately();
        _stateDisplay.Visible = false;
    }
}
