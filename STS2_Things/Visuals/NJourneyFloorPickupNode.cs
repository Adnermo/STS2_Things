using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Godot;
using MegaCrit.Sts2.Core.Combat;
using MegaCrit.Sts2.Core.Context;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.Entities.Creatures;
using MegaCrit.Sts2.Core.Entities.Players;
using MegaCrit.Sts2.Core.Helpers;
using MegaCrit.Sts2.Core.HoverTips;
using MegaCrit.Sts2.Core.Localization;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Nodes.Combat;
using MegaCrit.Sts2.Core.Nodes.HoverTips;
using MegaCrit.Sts2.Core.Nodes.Multiplayer;
using MegaCrit.Sts2.Core.Nodes.Rooms;
using MegaCrit.Sts2.Core.Runs;
using STS2_Things.Features.JourneyProps;

namespace STS2_Things.Visuals;

/// <summary>
/// Interactive combat-only floor pickup dropped from a shattered Journey background prop.
/// Mounted inside <see cref="NJourneyPropLayer"/> so it inherits background shake, carriage sway, and scroll 1:1.
/// Supports hover tooltips, left-click targeting (for targeted potions), and left/right-click instant use.
/// </summary>
[GlobalClass]
public partial class NJourneyFloorPickupNode : Control
{
    private const float PickupIconNominalHeight = 76f;
    private const float HitboxExtent = 104f;

    private ThingsFloorPickupInstance? _pickup;
    private CombatState? _combatState;
    private Sprite2D? _shadowSprite;
    private Sprite2D? _glowSprite;
    private Sprite2D? _iconSprite;
    private Control? _hitbox;

    private Vector2 _iconBaseScale = Vector2.One;
    private float _iconRestingY = -40f;
    private float _bobTime;
    private bool _isHovered;
    private bool _isAiming;
    private bool _isCollected;
    private bool _hasLanded;

    private Tween? _bounceTween;
    private Tween? _hoverTween;

    public ThingsFloorPickupInstance? Pickup => _pickup;

    public void SetAmbientTint(Color tint)
    {
        if (_isCollected || _iconSprite == null || !GodotObject.IsInstanceValid(_iconSprite))
            return;

        // Keep pickups gently harmonized with night/blood-moon/dusk lighting while staying clearly readable on the floor
        Color softTint = Colors.White.Lerp(tint, 0.50f);
        softTint.A = _iconSprite.Modulate.A;
        _iconSprite.Modulate = softTint;
    }

    public void Initialize(
        ThingsFloorPickupInstance pickup,
        CombatState? combatState,
        Vector2 landingLocalPos,
        float dropStartHeightPx)
    {
        _pickup = pickup;
        _combatState = combatState;
        Name = $"JourneyFloorPickup_{pickup.PickupId}_{pickup.Kind}";
        Position = landingLocalPos;
        MouseFilter = MouseFilterEnum.Ignore;

        Texture2D? iconTex = ResolvePickupTexture(pickup);
        Vector2 texSize = iconTex?.GetSize() ?? new Vector2(128f, 128f);
        float maxDim = MathF.Max(16f, MathF.Max(texSize.X, texSize.Y));
        float kindScaleFactor = pickup.Kind switch
        {
            JourneyFloorPickupKind.TeaPot => 1.24f,
            JourneyFloorPickupKind.GoldPouch => 1.12f,
            JourneyFloorPickupKind.WaterPitcher => 0.96f,
            JourneyFloorPickupKind.EnergyCore => 0.88f,
            JourneyFloorPickupKind.RandomPotion => 1.06f,
            _ => 1.0f,
        };
        float scale = (PickupIconNominalHeight * kindScaleFactor) / maxDim;
        _iconBaseScale = new Vector2(scale, scale);
        _iconRestingY = -(texSize.Y * scale * 0.48f) - 4f;

        Color glowColor = GetGlowColor(pickup.Kind);
        Texture2D? lightTex = ResourceLoader.Load<Texture2D>("res://images/vfx/light.png", null, ResourceLoader.CacheMode.Reuse);

        _shadowSprite = new Sprite2D
        {
            Name = "PickupShadow",
            Texture = GetOrCreateSharedShadowTexture(),
            Position = new Vector2(0f, -2f),
            Scale = new Vector2(1.1f, 0.72f),
            Modulate = new Color(1f, 1f, 1f, 0.78f),
        };
        AddChild(_shadowSprite);

        if (lightTex != null)
        {
            _glowSprite = new Sprite2D
            {
                Name = "PickupGlow",
                Texture = lightTex,
                Position = new Vector2(0f, _iconRestingY),
                Scale = new Vector2(0.28f, 0.28f),
                Modulate = new Color(glowColor.R, glowColor.G, glowColor.B, 0.36f),
                Material = GetOrCreateSharedAdditiveMaterial(),
            };
            AddChild(_glowSprite);
        }

        _iconSprite = new Sprite2D
        {
            Name = "PickupIcon",
            Texture = iconTex,
            Centered = true,
            Position = new Vector2(0f, -MathF.Max(52f, dropStartHeightPx)),
            Scale = _iconBaseScale * 0.55f,
        };
        AddChild(_iconSprite);

        _hitbox = new Control
        {
            Name = "PickupHitbox",
            Position = new Vector2(-HitboxExtent * 0.5f, -HitboxExtent + 10f),
            Size = new Vector2(HitboxExtent, HitboxExtent),
            MouseFilter = MouseFilterEnum.Stop,
            FocusMode = FocusModeEnum.None,
            MouseDefaultCursorShape = CursorShape.PointingHand,
        };
        _hitbox.Connect(Control.SignalName.MouseEntered, Callable.From(OnMouseEntered));
        _hitbox.Connect(Control.SignalName.MouseExited, Callable.From(OnMouseExited));
        _hitbox.Connect(Control.SignalName.GuiInput, Callable.From<InputEvent>(OnHitboxGuiInput));
        AddChild(_hitbox);

        pickup.BoundPickupNode = new WeakReference<NJourneyFloorPickupNode>(this);
        PlayDropBounceAnimation(dropStartHeightPx);
    }

    public Vector2 GetThrowOriginGlobalPosition()
    {
        if (_iconSprite != null && GodotObject.IsInstanceValid(_iconSprite))
            return _iconSprite.GlobalPosition;
        return GlobalPosition + new Vector2(0f, _iconRestingY);
    }

    public void PlayCollectedAndRemove()
    {
        if (_isCollected || !GodotObject.IsInstanceValid(this))
            return;

        _isCollected = true;
        _isHovered = false;
        if (_hitbox != null && GodotObject.IsInstanceValid(_hitbox))
        {
            NHoverTipSet.Remove(_hitbox);
            _hitbox.MouseFilter = MouseFilterEnum.Ignore;
            _hitbox.Visible = false;
        }

        _bounceTween?.Kill();
        _hoverTween?.Kill();

        Tween collectTween = CreateTween().SetParallel();
        if (_iconSprite != null && GodotObject.IsInstanceValid(_iconSprite))
        {
            collectTween.TweenProperty(_iconSprite, "position:y", _iconSprite.Position.Y - 46f, 0.24)
                .SetEase(Tween.EaseType.Out)
                .SetTrans(Tween.TransitionType.Back);
            collectTween.TweenProperty(_iconSprite, "scale", _iconBaseScale * 1.28f, 0.14);
            collectTween.TweenProperty(_iconSprite, "modulate:a", 0f, 0.24);
        }
        if (_glowSprite != null && GodotObject.IsInstanceValid(_glowSprite))
        {
            collectTween.TweenProperty(_glowSprite, "scale", new Vector2(0.46f, 0.46f), 0.22);
            collectTween.TweenProperty(_glowSprite, "modulate:a", 0f, 0.22);
        }
        if (_shadowSprite != null && GodotObject.IsInstanceValid(_shadowSprite))
        {
            collectTween.TweenProperty(_shadowSprite, "modulate:a", 0f, 0.20);
        }

        collectTween.Chain().TweenCallback(Callable.From(this.QueueFreeSafely));
    }

    public override void _Process(double delta)
    {
        if (_isCollected || !_hasLanded || _iconSprite == null || !GodotObject.IsInstanceValid(_iconSprite))
            return;

        _bobTime += (float)Math.Clamp(delta, 0.0, 0.08);
        float bobOffset = MathF.Sin(_bobTime * 2.7f) * 3.8f;
        _iconSprite.Position = new Vector2(0f, _iconRestingY + bobOffset);

        if (_glowSprite != null && GodotObject.IsInstanceValid(_glowSprite))
        {
            _glowSprite.Position = _iconSprite.Position;
            float baseAlpha = _isHovered ? 0.62f : 0.34f;
            float pulse = MathF.Sin(_bobTime * 3.4f) * 0.08f;
            Color mod = _glowSprite.Modulate;
            mod.A = Mathf.Clamp(baseAlpha + pulse, 0.15f, 0.78f);
            _glowSprite.Modulate = mod;
        }
    }

    public override void _ExitTree()
    {
        _bounceTween?.Kill();
        _hoverTween?.Kill();
        if (_hitbox != null && GodotObject.IsInstanceValid(_hitbox))
            NHoverTipSet.Remove(_hitbox);
    }

    private void PlayDropBounceAnimation(float dropStartHeightPx)
    {
        if (_iconSprite == null || !GodotObject.IsInstanceValid(_iconSprite))
        {
            _hasLanded = true;
            return;
        }

        float peakY = MathF.Min(_iconRestingY - 68f, -dropStartHeightPx - 36f);
        _bounceTween?.Kill();
        _bounceTween = CreateTween();
        _bounceTween.SetParallel(true);
        _bounceTween.TweenProperty(_iconSprite, "position:y", peakY, 0.16)
            .SetEase(Tween.EaseType.Out)
            .SetTrans(Tween.TransitionType.Quad);
        _bounceTween.TweenProperty(_iconSprite, "scale", _iconBaseScale * 1.08f, 0.16)
            .SetEase(Tween.EaseType.Out);

        _bounceTween.Chain().SetParallel(true);
        _bounceTween.TweenProperty(_iconSprite, "position:y", _iconRestingY, 0.22)
            .SetEase(Tween.EaseType.Out)
            .SetTrans(Tween.TransitionType.Bounce);
        _bounceTween.TweenProperty(_iconSprite, "scale", _iconBaseScale, 0.18)
            .SetEase(Tween.EaseType.Out);

        _bounceTween.Chain().TweenCallback(Callable.From(() =>
        {
            if (GodotObject.IsInstanceValid(this))
                _hasLanded = true;
        }));
    }

    private void OnMouseEntered()
    {
        if (_isCollected || _pickup == null || _pickup.IsConsumed)
            return;

        _isHovered = true;
        AnimateHoverScale(1.16f);

        if (_hitbox != null && GodotObject.IsInstanceValid(_hitbox) && NTargetManager.Instance?.IsInSelection != true)
        {
            IEnumerable<IHoverTip> tips = BuildHoverTips();
            NHoverTipSet.CreateAndShow(_hitbox, tips, HoverTip.GetHoverTipAlignment(_hitbox, 0.5f));
        }
    }

    private void OnMouseExited()
    {
        _isHovered = false;
        if (!_isCollected)
            AnimateHoverScale(1.0f);

        if (_hitbox != null && GodotObject.IsInstanceValid(_hitbox))
            NHoverTipSet.Remove(_hitbox);
    }

    private void AnimateHoverScale(float multiplier)
    {
        if (_iconSprite == null || !GodotObject.IsInstanceValid(_iconSprite))
            return;

        _hoverTween?.Kill();
        _hoverTween = CreateTween();
        _hoverTween.TweenProperty(_iconSprite, "scale", _iconBaseScale * multiplier, 0.09)
            .SetEase(Tween.EaseType.Out)
            .SetTrans(Tween.TransitionType.Quad);
    }

    private void OnHitboxGuiInput(InputEvent inputEvent)
    {
        if (_isCollected || _isAiming || _pickup == null || _pickup.IsConsumed)
            return;

        if (inputEvent is not InputEventMouseButton { Pressed: true } mouseEvent)
            return;

        if (mouseEvent.ButtonIndex is not (MouseButton.Left or MouseButton.Right))
            return;

        if (!CanLocalPlayerUsePickupNow(out Player? me))
            return;

        GetViewport()?.SetInputAsHandled();
        if (_hitbox != null && GodotObject.IsInstanceValid(_hitbox))
            NHoverTipSet.Remove(_hitbox);

        if (_pickup.Kind == JourneyFloorPickupKind.RandomPotion && _pickup.CanonicalPotion != null)
        {
            if (NeedsTargetSelection(_pickup.CanonicalPotion, _combatState))
            {
                TaskHelper.RunSafely(BeginTargetedPotionUseAsync(me!, _pickup));
                return;
            }
        }

        RunManager.Instance.ActionQueueSynchronizer.RequestEnqueue(
            new ThingsUseFloorPickupAction(me!, _pickup.PickupId, null));
    }

    private bool CanLocalPlayerUsePickupNow(out Player? me)
    {
        me = null;
        if (_combatState == null || !CombatManager.Instance.IsInProgress || CombatManager.Instance.IsEnding)
            return false;

        if (NTargetManager.Instance?.IsInSelection == true)
            return false;

        if (NCombatRoom.Instance?.Ui?.Hand?.InCardPlay == true)
            return false;

        me = LocalContext.GetMe(_combatState);
        if (me == null || me.Creature.IsDead)
            return false;

        return ThingsUseFloorPickupAction.IsInPlayerPlayPhase(_combatState, me);
    }

    private static bool NeedsTargetSelection(PotionModel potion, CombatState? combatState)
    {
        if (potion.TargetType is TargetType.AnyEnemy or TargetType.AnyAlly)
            return true;

        if (potion.TargetType == TargetType.AnyPlayer && combatState != null && combatState.Players.Count > 1)
            return true;

        return false;
    }

    private async Task BeginTargetedPotionUseAsync(Player actor, ThingsFloorPickupInstance pickup)
    {
        if (_isAiming || pickup.IsConsumed || pickup.CanonicalPotion == null)
            return;

        NTargetManager? targetManager = NTargetManager.Instance;
        if (targetManager == null)
            return;

        _isAiming = true;
        try
        {
            TargetType targetType = pickup.CanonicalPotion.TargetType;
            Vector2 startPos = GetThrowOriginGlobalPosition();

            targetManager.StartTargeting(
                targetType,
                startPos,
                TargetMode.ClickMouseToTarget,
                () => _isCollected ||
                    pickup.IsConsumed ||
                    _combatState == null ||
                    !ThingsUseFloorPickupAction.IsInPlayerPlayPhase(_combatState, actor),
                node => node is not NCreature nc || !ThingsJourneyPropRegistry.IsPropCreature(nc.Entity));

            Node? chosen = await targetManager.SelectionFinished();
            if (chosen == null || !GodotObject.IsInstanceValid(chosen) || !GodotObject.IsInstanceValid(this) ||
                _isCollected || pickup.IsConsumed || _combatState == null)
            {
                return;
            }

            if (!ThingsUseFloorPickupAction.IsInPlayerPlayPhase(_combatState, actor))
                return;

            Creature? target = chosen switch
            {
                NCreature nc => nc.Entity,
                NMultiplayerPlayerState mp => mp.Player.Creature,
                _ => null,
            };

            if (target == null || !target.IsAlive || ThingsJourneyPropRegistry.IsPropCreature(target))
                return;

            RunManager.Instance.ActionQueueSynchronizer.RequestEnqueue(
                new ThingsUseFloorPickupAction(actor, pickup.PickupId, target.CombatId));
        }
        finally
        {
            _isAiming = false;
        }
    }

    private IEnumerable<IHoverTip> BuildHoverTips()
    {
        if (_pickup == null)
            return Array.Empty<IHoverTip>();

        if (_pickup.Kind == JourneyFloorPickupKind.RandomPotion && _pickup.CanonicalPotion != null)
        {
            var tips = new List<IHoverTip>();
            try
            {
                PotionModel previewPotion = _pickup.CanonicalPotion;
                Player? me = _combatState != null ? LocalContext.GetMe(_combatState) : null;
                if (me != null)
                {
                    var mutablePreview = (PotionModel)_pickup.CanonicalPotion.ToMutable();
                    mutablePreview.Owner = me;
                    previewPotion = mutablePreview;
                }
                tips.AddRange(previewPotion.HoverTips);
            }
            catch (Exception)
            {
                tips.Add(new HoverTip(_pickup.CanonicalPotion.Title, _pickup.CanonicalPotion.DynamicDescription));
            }

            tips.Add(new HoverTip(
                new LocString("monsters", "THINGS_FLOOR_PICKUP_POTION_HINT.title"),
                new LocString("monsters", "THINGS_FLOOR_PICKUP_POTION_HINT.description")));
            return tips;
        }

        if (_pickup.Kind == JourneyFloorPickupKind.GoldPouch)
        {
            var title = new LocString("monsters", "THINGS_FLOOR_PICKUP_GOLD.title");
            var desc = new LocString("monsters", "THINGS_FLOOR_PICKUP_GOLD.description");
            desc.Add("Gold", _pickup.GoldAmount);
            return [new HoverTip(title, desc)];
        }

        string locKey = _pickup.Kind switch
        {
            JourneyFloorPickupKind.EnergyCore => "THINGS_FLOOR_PICKUP_ENERGY",
            JourneyFloorPickupKind.TeaPot => "THINGS_FLOOR_PICKUP_TEA",
            JourneyFloorPickupKind.WaterPitcher => "THINGS_FLOOR_PICKUP_WATER",
            _ => "THINGS_FLOOR_PICKUP_GOLD",
        };

        return
        [
            new HoverTip(
                new LocString("monsters", locKey + ".title"),
                new LocString("monsters", locKey + ".description")),
        ];
    }

    private static Texture2D? ResolvePickupTexture(ThingsFloorPickupInstance pickup)
    {
        if (pickup.Kind == JourneyFloorPickupKind.RandomPotion && pickup.CanonicalPotion != null)
            return pickup.CanonicalPotion.Image;

        string? path = ThingsJourneyPropCatalog.GetPickupTexturePath(pickup.Kind);
        return path != null
            ? ResourceLoader.Load<Texture2D>(path, null, ResourceLoader.CacheMode.Reuse)
            : null;
    }

    private static Color GetGlowColor(JourneyFloorPickupKind kind) => kind switch
    {
        JourneyFloorPickupKind.RandomPotion => new Color(0.55f, 0.94f, 0.72f),
        JourneyFloorPickupKind.GoldPouch => new Color(1.0f, 0.84f, 0.34f),
        JourneyFloorPickupKind.EnergyCore => new Color(0.46f, 0.92f, 1.0f),
        JourneyFloorPickupKind.TeaPot => new Color(1.0f, 0.80f, 0.50f),
        JourneyFloorPickupKind.WaterPitcher => new Color(0.48f, 0.82f, 1.0f),
        _ => Colors.White,
    };

    private static GradientTexture2D? _sharedShadowTexture;
    private static CanvasItemMaterial? _sharedAdditiveMaterial;

    private static GradientTexture2D GetOrCreateSharedShadowTexture()
    {
        if (_sharedShadowTexture != null && GodotObject.IsInstanceValid(_sharedShadowTexture))
            return _sharedShadowTexture;

        var gradient = new Gradient();
        gradient.SetOffset(0, 0f);
        gradient.SetColor(0, new Color(0.04f, 0.03f, 0.03f, 0.54f));
        gradient.SetOffset(1, 1f);
        gradient.SetColor(1, new Color(0.04f, 0.03f, 0.03f, 0f));
        _sharedShadowTexture = new GradientTexture2D
        {
            Gradient = gradient,
            Fill = GradientTexture2D.FillEnum.Radial,
            FillFrom = new Vector2(0.5f, 0.5f),
            FillTo = new Vector2(1.0f, 0.5f),
            Width = 48,
            Height = 24,
        };
        return _sharedShadowTexture;
    }

    private static CanvasItemMaterial GetOrCreateSharedAdditiveMaterial()
    {
        if (_sharedAdditiveMaterial != null && GodotObject.IsInstanceValid(_sharedAdditiveMaterial))
            return _sharedAdditiveMaterial;

        _sharedAdditiveMaterial = new CanvasItemMaterial { BlendMode = CanvasItemMaterial.BlendModeEnum.Add };
        return _sharedAdditiveMaterial;
    }
}
