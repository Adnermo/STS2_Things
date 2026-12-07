using System;
using Godot;
using MegaCrit.Sts2.Core.Assets;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Nodes.Cards;
using MegaCrit.Sts2.Core.Nodes.Rooms;
using STS2_Things.Config;

namespace STS2_Things.Visuals;

/// <summary>
/// Full-card scorching flame overlay for the ThingsAflame ("着火") affliction.
/// Combines an interior charred-paper &amp; rising-heat-veil surface inside <c>card_mask</c>
/// with asymmetric hand-painted exterior flame crowns, painted ember drops, and smoke wisps.
/// </summary>
[GlobalClass]
public partial class NAflameCardOverlay : Control
{
    public const string EffectScenePath = "res://scenes/vfx/ui/card/aflame/aflame_card_effect.tscn";
    internal static readonly StringName TransientVfxMetaKey = "things_transient_vfx";

    private static float ParticleLowPerfRatio => ThingsPerfProfile.IsMobileHardware() ? 0.38f : 0.52f;
    private const int ParticleMinAmount = 3;

    private static readonly StringName ParamPhaseOffset = "phase_offset";
    private static readonly StringName ParamTimeSec = "time_sec";
    private static readonly StringName ParamUrgency = "urgency";

    private ShaderMaterial? _surfaceMat;
    private ShaderMaterial? _rimMat;
    private CanvasItem? _cardGlow;
    private CanvasItem? _cardVignette;

    private float _phaseOffset;
    private float _elapsed;
    private float _urgency;
    private bool _perfProfileSubscribed;
    private bool _initialized;
    private float? _deterministicTime;

    public override void _EnterTree()
    {
        if (!_initialized)
            return;
        SubscribePerfProfile();
        SyncPerfProfile();
    }

    public override void _Ready()
    {
        MouseFilter = MouseFilterEnum.Ignore;
        _phaseOffset = ((GetInstanceId() * 2654435761UL) % 10000UL) / 10000.0f * MathF.Tau;

        Control? effect = GetNodeOrNull<Control>("AflameEffect");
        if (effect == null)
            return;

        if (effect.GetNodeOrNull<TextureRect>("card_mask/aflame_surface") is { Material: ShaderMaterial surfMat })
        {
            _surfaceMat = surfMat;
            _surfaceMat.SetShaderParameter(ParamPhaseOffset, _phaseOffset);
        }

        if (effect.GetNodeOrNull<TextureRect>("flame_rim") is { Material: ShaderMaterial rimMat })
        {
            _rimMat = rimMat;
            _rimMat.SetShaderParameter(ParamPhaseOffset, _phaseOffset);
        }

        _cardGlow = effect.GetNodeOrNull<CanvasItem>("card_mask/card_glow");
        _cardVignette = effect.GetNodeOrNull<CanvasItem>("card_mask/card_vignette");

        // Restore urgency visual state when the card overlay is rebuilt (e.g. redrawn into Hand with Amount <= 2).
        Node? cursor = GetParent();
        while (cursor != null)
        {
            if (cursor is NCard parentCard)
            {
                if (parentCard.Model?.Affliction is Afflictions.ThingsAflame aflame)
                    _urgency = Afflictions.ThingsAflame.GetUrgency(aflame.Amount);
                break;
            }
            cursor = cursor.GetParent();
        }

        _initialized = true;
        SubscribePerfProfile();
        SyncPerfProfile();
        UpdateLivingMotion(0f);
    }

    public override void _ExitTree()
    {
        UnsubscribePerfProfile();
    }

    public override void _Process(double delta)
    {
        if (!_deterministicTime.HasValue && !IsVisibleInTree())
            return;
        if (!_deterministicTime.HasValue)
            _elapsed += (float)delta;
        UpdateLivingMotion(_deterministicTime ?? _elapsed);
    }

    private void SubscribePerfProfile()
    {
        if (_perfProfileSubscribed)
            return;
        _perfProfileSubscribed = true;
        ThingsPerfProfile.Changed += OnPerfProfileChanged;
    }

    private void UnsubscribePerfProfile()
    {
        if (!_perfProfileSubscribed)
            return;
        _perfProfileSubscribed = false;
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
        ThingsPerfProfile.ApplyParticleScaleRecursive(this, ParticleLowPerfRatio, ParticleMinAmount);
    }

    public void SetDeterministicTime(float? timeSeconds)
    {
        _deterministicTime = timeSeconds;
        float tParam = timeSeconds ?? -1.0f;
        if (_surfaceMat != null && GodotObject.IsInstanceValid(_surfaceMat))
            _surfaceMat.SetShaderParameter(ParamTimeSec, tParam);
        if (_rimMat != null && GodotObject.IsInstanceValid(_rimMat))
            _rimMat.SetShaderParameter(ParamTimeSec, tParam);
        UpdateLivingMotion(timeSeconds ?? _elapsed);
    }

    public void SetUrgency(float urgency)
    {
        _urgency = Mathf.Clamp(urgency, 0f, 1f);
        if (_surfaceMat != null && GodotObject.IsInstanceValid(_surfaceMat))
            _surfaceMat.SetShaderParameter(ParamUrgency, _urgency);
        if (_rimMat != null && GodotObject.IsInstanceValid(_rimMat))
            _rimMat.SetShaderParameter(ParamUrgency, _urgency);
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

        if (root is NAflameCardOverlay overlay)
            overlay.SetUrgency(urgency);

        int count = root.GetChildCount();
        for (int i = 0; i < count; i++)
            RefreshUrgencyInSubtree(root.GetChild(i), urgency);
    }

    private void UpdateLivingMotion(float t)
    {
        float p = t + _phaseOffset;
        float heat = 0.5f + 0.5f * MathF.Sin(p * (3.2f + _urgency * 1.4f)) * 0.65f
                          + 0.35f * MathF.Cos(p * 5.1f);
        heat = Mathf.Clamp(heat, 0f, 1f);

        if (_cardGlow != null && GodotObject.IsInstanceValid(_cardGlow))
        {
            _cardGlow.SelfModulate = new Color(
                1.0f,
                Mathf.Lerp(0.46f, 0.72f, heat),
                Mathf.Lerp(0.10f, 0.24f, heat),
                Mathf.Lerp(0.42f, 0.76f, heat) + _urgency * 0.14f);
        }

        if (_cardVignette != null && GodotObject.IsInstanceValid(_cardVignette))
        {
            _cardVignette.SelfModulate = new Color(
                0.76f,
                Mathf.Lerp(0.16f, 0.24f, heat),
                0.04f,
                Mathf.Lerp(0.24f, 0.38f, heat) + _urgency * 0.08f);
        }
    }

    public static void PlayBurnUp(CardModel card)
    {
        PlayTransient(card, "burn_up", fallbackSeconds: 0.76);
    }

    public static void PlayExtinguish(CardModel card)
    {
        PlayTransient(card, "extinguish", fallbackSeconds: 0.58);
    }

    private static void PlayTransient(CardModel card, string animationName, double fallbackSeconds)
    {
        if (NCard.FindOnTable(card) is not { } cardNode || !GodotObject.IsInstanceValid(cardNode))
            return;

        Control? hostContainer = NCombatRoom.Instance?.Ui;
        if (hostContainer == null || !GodotObject.IsInstanceValid(hostContainer) || !hostContainer.IsInsideTree())
            hostContainer = null;

        Node? overlayContainer = cardNode.OverlayContainer;
        bool hasValidOverlayContainer = overlayContainer != null && GodotObject.IsInstanceValid(overlayContainer);
        if (hostContainer == null && !hasValidOverlayContainer)
        {
            Control? fallbackVfx = NCombatRoom.Instance?.CombatVfxContainer;
            if (fallbackVfx != null && GodotObject.IsInstanceValid(fallbackVfx) && fallbackVfx.IsInsideTree())
                hostContainer = fallbackVfx;
        }

        bool useCombatUi = hostContainer != null && cardNode.IsInsideTree();
        if (!useCombatUi && !hasValidOverlayContainer)
            return;

        float inheritedPhase = 0f;
        if (hasValidOverlayContainer)
        {
            foreach (Node child in overlayContainer!.GetChildren())
            {
                if (child is NAflameCardOverlay existing && GodotObject.IsInstanceValid(existing))
                {
                    inheritedPhase = existing._phaseOffset;
                    break;
                }
            }
        }

        PackedScene? packed = PreloadManager.Cache.GetScene(EffectScenePath) ?? GD.Load<PackedScene>(EffectScenePath);
        if (packed == null)
            return;

        Control effect = packed.Instantiate<Control>();
        effect.MouseFilter = MouseFilterEnum.Ignore;
        effect.ProcessMode = ProcessModeEnum.Inherit;
        ThingsPerfProfile.ApplyParticleScaleRecursive(effect, ParticleLowPerfRatio, ParticleMinAmount);

        if (effect.GetNodeOrNull<TextureRect>("card_mask/aflame_surface") is { Material: ShaderMaterial surfMat })
            surfMat.SetShaderParameter(ParamPhaseOffset, inheritedPhase);
        if (effect.GetNodeOrNull<TextureRect>("flame_rim") is { Material: ShaderMaterial rimMat })
            rimMat.SetShaderParameter(ParamPhaseOffset, inheritedPhase);

        Node cleanupTarget;
        if (useCombatUi)
        {
            CanvasItem cardTransformSource = overlayContainer is CanvasItem overlayItem && GodotObject.IsInstanceValid(overlayItem)
                ? overlayItem
                : cardNode;
            Transform2D localXf = hostContainer!.GetGlobalTransform().AffineInverse() * cardTransformSource.GetGlobalTransform();

            var host = new Control
            {
                MouseFilter = MouseFilterEnum.Ignore,
                ProcessMode = ProcessModeEnum.Inherit,
                ZAsRelative = true,
                ZIndex = 0,
                Position = localXf.Origin,
                Rotation = localXf.Rotation,
                Scale = localXf.Scale,
            };
            host.AddChild(effect);
            hostContainer.AddChild(host);
            cleanupTarget = host;
        }
        else
        {
            effect.ZAsRelative = true;
            effect.ZIndex = 0;
            effect.SetMeta(TransientVfxMetaKey, true);
            overlayContainer!.AddChild(effect);
            cleanupTarget = effect;
        }

        if (effect.GetNodeOrNull<AnimationPlayer>("AnimationPlayer") is { } player)
        {
            player.ProcessMode = ProcessModeEnum.Inherit;
            player.AnimationFinished += _ =>
            {
                if (GodotObject.IsInstanceValid(cleanupTarget))
                    cleanupTarget.QueueFree();
            };
            player.Play(animationName);
        }

        SceneTreeTimer? safetyTimer = cleanupTarget.GetTree()?.CreateTimer(fallbackSeconds, processAlways: false);
        if (safetyTimer != null)
        {
            safetyTimer.Timeout += () =>
            {
                if (GodotObject.IsInstanceValid(cleanupTarget))
                    cleanupTarget.QueueFree();
            };
        }
    }
}
