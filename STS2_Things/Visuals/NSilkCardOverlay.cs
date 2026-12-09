using System;
using Godot;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Nodes.Cards;
using STS2_Things.Config;

namespace STS2_Things.Visuals;

/// <summary>Queen-style masked card VFX, owned by the native Affliction overlay.</summary>
[GlobalClass]
public partial class NSilkCardOverlay : Control
{
    public const string EffectScenePath = "res://scenes/vfx/ui/card/silk/silk_card_effect.tscn";
    public const string BorderShaderPath = "res://shaders/cards/silk_binding_border.gdshader";
    public const string BorderLowPerfShaderPath = "res://shaders/cards/silk_binding_border_lowperf.gdshader";
    private const string MetaBaseFixedFps = "things_base_fixed_fps";
    private const float BorderUvXAspect = 300f / 422f;

    private static float ParticleLowPerfRatio => ThingsPerfProfile.IsMobileHardware() ? 0.42f : 0.60f;
    private const int ParticleMinAmount = 4;

    private TextureRect? _borderRect;
    private bool _perfProfileSubscribed;
    private bool _initialized;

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
        Control? effect = GetNodeOrNull<Control>("SilkEffect");
        if (effect != null)
        {
            _borderRect = effect.GetNodeOrNull<TextureRect>("card_mask/border");
            if (_borderRect != null && GodotObject.IsInstanceValid(_borderRect) &&
                _borderRect.Material is ShaderMaterial borderMat)
            {
                borderMat.SetShaderParameter("uv_x_aspect", BorderUvXAspect);
            }
        }

        _initialized = true;
        SubscribePerfProfile();
        SyncPerfProfile();
        SetProcess(false);
    }

    public override void _ExitTree()
    {
        UnsubscribePerfProfile();
    }

    public static void Release(CardModel card)
    {
        if (NCard.FindOnTable(card) is not { } node)
            return;
        node.OverlayContainer.AddChild(new NSilkUnbindVfx());
    }

    internal static void ApplyPerfToEffect(Node? effectRoot)
    {
        if (effectRoot == null || !GodotObject.IsInstanceValid(effectRoot))
            return;

        if (effectRoot.GetNodeOrNull<TextureRect>("card_mask/border")?.Material is ShaderMaterial borderMat)
        {
            ThingsPerfProfile.SyncMaterialShaderVariant(borderMat, BorderShaderPath, BorderLowPerfShaderPath);
        }

        ThingsPerfProfile.ApplyParticleScaleRecursive(effectRoot, ParticleLowPerfRatio, ParticleMinAmount);
        ApplyParticleFixedFpsRecursive(effectRoot);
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
        if (_borderRect != null && GodotObject.IsInstanceValid(_borderRect) &&
            _borderRect.Material is ShaderMaterial borderMat)
        {
            ThingsPerfProfile.SyncMaterialShaderVariant(borderMat, BorderShaderPath, BorderLowPerfShaderPath);
        }
        ThingsPerfProfile.ApplyParticleScaleRecursive(this, ParticleLowPerfRatio, ParticleMinAmount);
        ApplyParticleFixedFpsRecursive(this);
    }

    private static void ApplyParticleFixedFpsRecursive(Node? root)
    {
        if (root == null || !GodotObject.IsInstanceValid(root))
            return;

        if (root is GpuParticles2D gpu && gpu.ProcessMaterial is ParticleProcessMaterial { TurbulenceEnabled: true })
        {
            if (!gpu.HasMeta(MetaBaseFixedFps))
                gpu.SetMeta(MetaBaseFixedFps, gpu.FixedFps);
            int baseFps = (int)gpu.GetMeta(MetaBaseFixedFps);
            gpu.FixedFps = ThingsPerfProfile.IsLowPerfEnabled
                ? (baseFps <= 0 ? 30 : Math.Min(baseFps, 30))
                : baseFps;
        }

        int count = root.GetChildCount();
        for (int i = 0; i < count; i++)
            ApplyParticleFixedFpsRecursive(root.GetChild(i));
    }
}
