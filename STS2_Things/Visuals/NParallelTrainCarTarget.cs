using System;
using System.Linq;
using System.Reflection;
using Godot;
using HarmonyLib;
using MegaCrit.Sts2.Core.Entities.Creatures;
using MegaCrit.Sts2.Core.Helpers;
using MegaCrit.Sts2.Core.Nodes.Combat;
using MegaCrit.Sts2.Core.TestSupport;
using STS2_Things.Features.JourneyProps;

namespace STS2_Things.Visuals;

/// <summary>
/// Per-carriage detached <see cref="NCreature"/> target proxy mounted directly on each carriage of the
/// Parallel Forest Train consist. Hosts:
/// - Hitbox covering the active carriage body &amp; rooftop automatic machine-gun turret (strictly behind foreground actors)
/// - Permanent native vanilla <see cref="MultiAttackIntent"/> (<c>2×3</c> / <c>2×4</c>) positioned cleanly beside/above the turret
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

    private int _carIndex;
    private Vector2 _turretLocalOffset;
    private bool _isActiveTarget;
    private bool _isWrecked;
    private bool _isTargeted;
    private float _postHitRevealTimer;
    private Tween? _barFadeTween;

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

            // Place the vanilla 2x3 / 2x4 intent directly beside the rooftop automatic machine-gun barrel muzzle
            // so it stays 100% clear of the top bar HUD and reads immediately as turret firepower!
            if (creatureNode.Visuals.IntentPosition != null && GodotObject.IsInstanceValid(creatureNode.Visuals.IntentPosition))
            {
                creatureNode.Visuals.IntentPosition.Position = _turretLocalOffset + new Vector2(-175f, -68f);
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
            Vector2 barPos = new(0f, -335f);
            _stateDisplay.ZAsRelative = false;
            _stateDisplay.ZIndex = NJourneyPropNode.HealthBarWorldZIndex;
#if STS2_V113_1
            _stateDisplay.Reposition(barPos);
#else
            _stateDisplay.Position = barPos;
            StateDisplayOriginalPosField?.SetValue(_stateDisplay, barPos);
#endif
            if (StateDisplayHpBarHitboxField?.GetValue(_stateDisplay) is Control hpHitbox &&
                GodotObject.IsInstanceValid(hpHitbox))
            {
                hpHitbox.MouseFilter = MouseFilterEnum.Ignore;
            }

            if (!_isTargeted && _postHitRevealTimer <= 0f)
                HideHealthBarImmediate();
        }

        SetProxyHitboxInteractable(_isActiveTarget && !_isWrecked);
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
