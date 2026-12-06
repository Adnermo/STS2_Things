using System;
using System.Reflection;
using Godot;
using HarmonyLib;
using MegaCrit.Sts2.Core.Entities.UI;
using MegaCrit.Sts2.Core.Nodes.Combat;
using MegaCrit.Sts2.Core.Nodes.Rooms;

namespace STS2_Things.Visuals;

/// <summary>
/// Spine creature visuals controller for Overgrowth branch-hanging monsters.
/// Keeps the Spine skeleton's tail-grip origin locked to the swaying branch perch
/// in <see cref="NHangingBranchEncounterVisuals"/>, redirects
/// <c>RandomizeEnemyScalesAndHues</c> scaling onto <c>%Visuals</c> so the tail
/// never detaches from the bough, preserves <c>NCreature.AnimShake</c>, centers
/// cleanly in Bestiary previews, and freezes anchor tracking on death detach so
/// the fall trajectory lands on the combat floor.
/// </summary>
[GlobalClass]
public partial class NHangingCreatureVisuals : NThingsSpineCreatureVisuals
{
    [Export]
    public Vector2 BaseSpineScale { get; set; } = new Vector2(0.26f, 0.26f);

    [Export]
    public float DefaultHangHeight { get; set; } = 456f;

    [Export]
    public float BestiaryCenterOffsetY { get; set; } = 310f;

    private float _initialBoundsOffsetLeft;
    private float _initialBoundsOffsetTop;
    private float _initialBoundsOffsetRight;
    private float _initialBoundsOffsetBottom;
    private Vector2 _initialCenterPos;
    private Vector2 _initialIntentPos;
    private Vector2 _initialBodyPos;

    private const float MinVariantScale = 0.5f;
    private const float MaxVariantScale = 1.6f;
    private const float MinDynamicScale = 0.35f;
    private const float MaxDynamicScale = 2.0f;

    private static readonly FieldInfo? StateDisplayOriginalPosField =
        AccessTools.Field(typeof(NCreatureStateDisplay), "_originalPosition");
    private static readonly FieldInfo? StateDisplayShowHideTweenField =
        AccessTools.Field(typeof(NCreatureStateDisplay), "_showHideTween");

    private Vector2 _variantScale = Vector2.One;
    private Vector2 _dynamicScale = Vector2.One;
    private NCreature? _hostCreature;
    private Vector2 _initialStateDisplayPos;
    private bool _hasInitialStateDisplayPos;
    private string? _boundSlotName;
    private bool _slotHeightBound;
    private bool _bestiaryAdjusted;
    private bool _detachedForDeath;

    private bool _attackFlightActive;
    private Vector2 _attackFlightOffset;
    private float _attackFlightRot;
    private int _attackFlightZ;
    private int _baseBodyZ;
    private Vector2 _lastAnchorLocal;
    private bool _hasLastAnchorLocal;

    public override void _Ready()
    {
        base._Ready();

        if (Bounds != null && GodotObject.IsInstanceValid(Bounds))
        {
            _initialBoundsOffsetLeft = Bounds.OffsetLeft;
            _initialBoundsOffsetTop = Bounds.OffsetTop;
            _initialBoundsOffsetRight = Bounds.OffsetRight;
            _initialBoundsOffsetBottom = Bounds.OffsetBottom;
        }

        if (VfxSpawnPosition != null && GodotObject.IsInstanceValid(VfxSpawnPosition))
            _initialCenterPos = VfxSpawnPosition.Position;

        if (IntentPosition != null && GodotObject.IsInstanceValid(IntentPosition))
            _initialIntentPos = IntentPosition.Position;

        if (Body != null && GodotObject.IsInstanceValid(Body))
        {
            _initialBodyPos = Body.Position;
            _baseBodyZ = Body.ZIndex;
        }

        _hostCreature = ResolveHostCreature();

        if (IsBestiaryOrStandalonePreview())
            ApplyBestiaryOffset();
        else if (_hostCreature != null && GodotObject.IsInstanceValid(_hostCreature))
        {
            NCreatureStateDisplay? stateDisplay = _hostCreature.GetNodeOrNull<NCreatureStateDisplay>("%HealthBar");
            if (stateDisplay != null && GodotObject.IsInstanceValid(stateDisplay))
                AlignStateDisplayVertical(stateDisplay);
        }
    }

    public override void _ExitTree()
    {
        ClearAttackFlight();
        base._ExitTree();
    }

    public override void _Process(double delta)
    {
        base._Process(delta);

        if (_bestiaryAdjusted)
            return;

        _hostCreature ??= ResolveHostCreature();

        // Guard against NCombatRoom.RandomizeEnemyScalesAndHues (SetScaleAndHue) or dynamic ScaleTo
        // tweens scaling this root Node2D: redirect onto Body (%Visuals) whose Spine origin (0,0)
        // sits at the branch tail-grip point so scaling grows downward without detaching.
        // Assign absolute scale rather than multiplying into _variantScale every frame so continuous
        // tweens (e.g. ThingsScaleUpPower / ShrinkPower) can never compound exponentially.
        bool defaultChanged = float.IsFinite(DefaultScale) && Mathf.Abs(DefaultScale - 1f) > 0.001f;
        bool scaleChanged = Mathf.Abs(Scale.X - 1f) > 0.001f || Mathf.Abs(Scale.Y - 1f) > 0.001f;
        if (defaultChanged || scaleChanged)
        {
            if (defaultChanged)
            {
                float clampedDefault = Mathf.Clamp(DefaultScale, MinVariantScale, MaxVariantScale);
                _variantScale = new Vector2(clampedDefault, clampedDefault);
                DefaultScale = 1f;
            }

            if (scaleChanged)
            {
                float sx = float.IsFinite(Scale.X) ? Scale.X : 1f;
                float sy = float.IsFinite(Scale.Y) ? Scale.Y : 1f;
                if (defaultChanged &&
                    Mathf.Abs(sx - _variantScale.X) <= 0.002f &&
                    Mathf.Abs(sy - _variantScale.Y) <= 0.002f)
                {
                    // SetScaleAndHue sets both DefaultScale and Scale to the same variant value.
                    _dynamicScale = Vector2.One;
                }
                else
                {
                    _dynamicScale = new Vector2(
                        Mathf.Clamp(sx, MinDynamicScale, MaxDynamicScale),
                        Mathf.Clamp(sy, MinDynamicScale, MaxDynamicScale));
                }

                Scale = Vector2.One;
            }

            if (Body != null && GodotObject.IsInstanceValid(Body))
            {
                float totalX = Mathf.Clamp(_variantScale.X * _dynamicScale.X, MinDynamicScale, MaxDynamicScale);
                float totalY = Mathf.Clamp(_variantScale.Y * _dynamicScale.Y, MinDynamicScale, MaxDynamicScale);
                Body.Scale = new Vector2(
                    BaseSpineScale.X * totalX,
                    BaseSpineScale.Y * totalY);
            }

            RefreshHostBounds();
        }

        if (_detachedForDeath)
            return;

        NHangingBranchEncounterVisuals? branch = NHangingBranchEncounterVisuals.FindActive();
        if (branch == null)
            return;

        string? slotName = _hostCreature?.Entity?.SlotName;
        if (!branch.TryGetBranchAnchorGlobalPosition(slotName, out Vector2 anchorGlobal))
            return;

        // Convert anchor into parent NCreature space without cancelling this.Position
        // (preserving NCreature.AnimShake horizontal offsets).
        Vector2 anchorLocal = ToLocal(anchorGlobal) + Position;
        _lastAnchorLocal = anchorLocal;
        _hasLastAnchorLocal = true;

        ApplyBodyFlightTransform();

        if (!_slotHeightBound || !string.Equals(_boundSlotName, slotName, StringComparison.Ordinal))
        {
            BindSlotHangHeight(anchorLocal.Y, slotName);
        }
    }

    public void SetAttackFlight(Vector2 localOffset, float extraRotRad, int zIndexOffset)
    {
        if (_detachedForDeath || _bestiaryAdjusted)
            return;

        _attackFlightActive = true;
        _attackFlightOffset = localOffset;
        _attackFlightRot = extraRotRad;
        _attackFlightZ = zIndexOffset;

        ApplyBodyFlightTransform();
    }

    public void SetAttackFlightOffset(Vector2 localOffset, float extraRotRad = 0f, int zIndexOffset = 0)
    {
        SetAttackFlight(localOffset, extraRotRad, zIndexOffset);
    }

    public void ClearAttackFlight()
    {
        bool hadFlight = _attackFlightActive;
        _attackFlightActive = false;
        _attackFlightOffset = Vector2.Zero;
        _attackFlightRot = 0f;
        _attackFlightZ = 0;

        if (Body != null && GodotObject.IsInstanceValid(Body))
        {
            if (_hasLastAnchorLocal && !_detachedForDeath)
                Body.Position = _lastAnchorLocal;
            Body.Rotation = 0f;
            Body.ZIndex = _baseBodyZ;
        }

        if (hadFlight || _detachedForDeath)
        {
            string? slotName = _hostCreature?.Entity?.SlotName ?? _boundSlotName;
            NHangingBranchEncounterVisuals? branch = NHangingBranchEncounterVisuals.FindActive();
            if (branch != null)
            {
                branch.ClearSilkTether(slotName);
                branch.ClearFloorShadowDynamicTracking(slotName);
            }
        }
    }

    public Vector2 GetTailTipGlobalPosition()
    {
        if (SpineBody != null && GodotObject.IsInstanceValid(SpineBody.BoundObject))
        {
            Transform2D? tipTransform = SpineBody.GetGlobalBoneTransform("tail_tip")
                ?? SpineBody.GetGlobalBoneTransform("stem_tip");
            if (tipTransform.HasValue)
                return tipTransform.Value.Origin;
        }

        if (Body != null && GodotObject.IsInstanceValid(Body))
            return Body.GlobalPosition;

        return GlobalPosition + new Vector2(0f, -DefaultHangHeight);
    }

    public void NotifyDetachingForDeath()
    {
        if (_detachedForDeath)
            return;

        _detachedForDeath = true;
        _hostCreature ??= ResolveHostCreature();
        ClearAttackFlight();

        string? slotName = _hostCreature?.Entity?.SlotName ?? _boundSlotName;
        NHangingBranchEncounterVisuals.FindActive()?.NotifyCreatureDied(slotName);
    }

    private void ApplyBodyFlightTransform()
    {
        if (Body == null || !GodotObject.IsInstanceValid(Body))
            return;

        Vector2 basePos = _hasLastAnchorLocal ? _lastAnchorLocal : _initialBodyPos;
        if (_attackFlightActive)
        {
            Body.Position = basePos + _attackFlightOffset;
            Body.Rotation = _attackFlightRot;
            Body.ZIndex = _baseBodyZ + _attackFlightZ;
        }
        else
        {
            Body.Position = basePos;
            Body.Rotation = 0f;
            Body.ZIndex = _baseBodyZ;
        }
    }

    private NCreature? ResolveHostCreature()
    {
        return GetParent() as NCreature;
    }

    private bool IsBestiaryOrStandalonePreview()
    {
        // If this node lives inside an NCombatRoom, it is an active combat encounter.
        for (Node? current = GetParent(); current != null; current = current.GetParent())
        {
            if (current is NCombatRoom)
                return false;
        }

        // Also support headless layout probes where the encounter scene and creature
        // share a container without NCombatRoom.Instance.
        NHangingBranchEncounterVisuals? activeBranch = NHangingBranchEncounterVisuals.FindActive();
        if (activeBranch != null && _hostCreature != null && activeBranch.GetParent() == _hostCreature.GetParent())
            return false;

        // Bestiary previews (whether opened from main menu when NCombatRoom.Instance == null
        // or from inside an active run's Compendium) never sit inside NCombatRoom.
        return NCombatRoom.Instance == null || activeBranch == null || _hostCreature?.Entity?.SlotName == null;
    }

    private void ApplyBestiaryOffset()
    {
        _bestiaryAdjusted = true;

        if (Body != null && GodotObject.IsInstanceValid(Body))
            Body.Position = new Vector2(_initialBodyPos.X, _initialBodyPos.Y + BestiaryCenterOffsetY);

        if (Bounds != null && GodotObject.IsInstanceValid(Bounds))
        {
            Bounds.OffsetLeft = _initialBoundsOffsetLeft;
            Bounds.OffsetRight = _initialBoundsOffsetRight;
            Bounds.OffsetTop = _initialBoundsOffsetTop + BestiaryCenterOffsetY;
            Bounds.OffsetBottom = _initialBoundsOffsetBottom + BestiaryCenterOffsetY;
        }

        if (VfxSpawnPosition != null && GodotObject.IsInstanceValid(VfxSpawnPosition))
            VfxSpawnPosition.Position = new Vector2(_initialCenterPos.X, _initialCenterPos.Y + BestiaryCenterOffsetY);

        if (IntentPosition != null && GodotObject.IsInstanceValid(IntentPosition))
            IntentPosition.Position = new Vector2(_initialIntentPos.X, _initialIntentPos.Y + BestiaryCenterOffsetY);
    }

    private void BindSlotHangHeight(float anchorLocalY, string? slotName)
    {
        float actualHangHeight = -anchorLocalY;
        float deltaY = DefaultHangHeight - actualHangHeight;

        if (Bounds != null && GodotObject.IsInstanceValid(Bounds))
        {
            Bounds.OffsetLeft = _initialBoundsOffsetLeft;
            Bounds.OffsetRight = _initialBoundsOffsetRight;
            Bounds.OffsetTop = _initialBoundsOffsetTop + deltaY;
            Bounds.OffsetBottom = _initialBoundsOffsetBottom + deltaY;
        }

        if (VfxSpawnPosition != null && GodotObject.IsInstanceValid(VfxSpawnPosition))
            VfxSpawnPosition.Position = new Vector2(_initialCenterPos.X, _initialCenterPos.Y + deltaY);

        if (IntentPosition != null && GodotObject.IsInstanceValid(IntentPosition))
            IntentPosition.Position = new Vector2(_initialIntentPos.X, _initialIntentPos.Y + deltaY);

        _boundSlotName = slotName;
        _slotHeightBound = true;

        RefreshHostBounds();
    }

    private void RefreshHostBounds()
    {
        if (_hostCreature == null || !GodotObject.IsInstanceValid(_hostCreature))
            return;
        if (Bounds == null || !GodotObject.IsInstanceValid(Bounds))
            return;

        Vector2 size = Bounds.Size;
        Vector2 localOffset = Bounds.Position;

        if (_hostCreature.Hitbox != null && GodotObject.IsInstanceValid(_hostCreature.Hitbox))
        {
            _hostCreature.Hitbox.Size = size;
            _hostCreature.Hitbox.Position = localOffset;
        }

        Control? reticle = _hostCreature.GetNodeOrNull<Control>("%SelectionReticle");
        if (reticle != null && GodotObject.IsInstanceValid(reticle))
        {
            reticle.Size = size;
            reticle.Position = localOffset;
            reticle.PivotOffset = size * 0.5f;
        }

        if (_hostCreature.IntentContainer != null &&
            GodotObject.IsInstanceValid(_hostCreature.IntentContainer) &&
            IntentPosition != null &&
            GodotObject.IsInstanceValid(IntentPosition))
        {
            _hostCreature.IntentContainer.Position =
                IntentPosition.Position - _hostCreature.IntentContainer.Size * 0.5f;
        }

        NCreatureStateDisplay? stateDisplay = _hostCreature.GetNodeOrNull<NCreatureStateDisplay>("%HealthBar");
        if (stateDisplay != null &&
            GodotObject.IsInstanceValid(stateDisplay) &&
            _hostCreature.Hitbox != null &&
            GodotObject.IsInstanceValid(_hostCreature.Hitbox))
        {
            AlignStateDisplayVertical(stateDisplay);
            stateDisplay.SetCreatureBounds(_hostCreature.Hitbox);
        }
    }

    private void AlignStateDisplayVertical(NCreatureStateDisplay stateDisplay)
    {
        if (Bounds == null || !GodotObject.IsInstanceValid(Bounds))
            return;

        if (!_hasInitialStateDisplayPos)
        {
            _initialStateDisplayPos = StateDisplayOriginalPosField?.GetValue(stateDisplay) is Vector2 orig
                ? orig
                : stateDisplay.Position;
            _hasInitialStateDisplayPos = true;
        }

        Vector2 targetPos = new(_initialStateDisplayPos.X, _initialStateDisplayPos.Y + Bounds.OffsetBottom);
        Vector2 prevOrig = StateDisplayOriginalPosField?.GetValue(stateDisplay) is Vector2 curOrig
            ? curOrig
            : stateDisplay.Position;

        bool fadeTweenRunning = StateDisplayShowHideTweenField?.GetValue(stateDisplay) is Tween tween &&
            GodotObject.IsInstanceValid(tween) &&
            tween.IsRunning();

        if (fadeTweenRunning)
        {
            // Ignore sub-4px frame-1 branch sway so the initial AnimateIn fade-in isn't needlessly restarted.
            if (Mathf.Abs(prevOrig.Y - targetPos.Y) < 4f && Mathf.Abs(prevOrig.X - targetPos.X) < 1f)
                return;

            ApplyStateDisplayPosition(stateDisplay, targetPos);
            bool atCombatStart = NCombatRoom.Instance != null &&
                Time.GetTicksMsec() - NCombatRoom.Instance.CreatedMsec < 1000;
            stateDisplay.AnimateIn(atCombatStart
                ? HealthBarAnimMode.SpawnedAtCombatStart
                : HealthBarAnimMode.SpawnedDuringCombat);
            return;
        }

        ApplyStateDisplayPosition(stateDisplay, targetPos);
    }

    private static void ApplyStateDisplayPosition(NCreatureStateDisplay stateDisplay, Vector2 targetPos)
    {
#if STS2_V113_1
        stateDisplay.Reposition(targetPos);
#else
        stateDisplay.Position = targetPos;
        StateDisplayOriginalPosField?.SetValue(stateDisplay, targetPos);
#endif
    }
}
