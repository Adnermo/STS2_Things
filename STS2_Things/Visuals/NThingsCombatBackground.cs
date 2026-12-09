using Godot;
using MegaCrit.Sts2.Core.Nodes.Rooms;
using STS2_Things.Config;

namespace STS2_Things.Visuals;

/// <summary>
/// 原生 NCombatBackground 子类，仅为 Mod Godot 场景提供稳定的 C# ScriptPath。
/// 背景层的选择、预加载和挂载全部由 EncounterModel/BackgroundAssets 处理，
/// 并为直接使用本基类的战斗背景提供统一的性能档位粒子缩减。
/// </summary>
[GlobalClass]
public partial class NThingsCombatBackground : NCombatBackground
{
    private bool _subscribedPerfProfile;

    protected virtual bool UseDefaultLowPerfParticleScaling => GetType() == typeof(NThingsCombatBackground);

    public static void ApplyParticleScaleRecursive(Node? root, float lowPerfRatio = 0.55f, int minAmount = 4)
        => ThingsPerfProfile.ApplyParticleScaleRecursive(root, lowPerfRatio, minAmount);

    public override void _Ready()
    {
        base._Ready();
        if (GetNodeOrNull<Control>("Layer_00") is { } backLayer)
            backLayer.ZIndex = -2;
        // One-layer native templates (e.g. Origin Fogmog) have no Layer_01.
        if (GetNodeOrNull<Control>("Layer_01") is { } middleLayer)
            middleLayer.ZIndex = -1;
        if (GetNodeOrNull<Control>("Foreground") is { } foreground)
            foreground.ZIndex = 3;

        if (UseDefaultLowPerfParticleScaling)
        {
            if (!_subscribedPerfProfile)
            {
                _subscribedPerfProfile = true;
                ThingsPerfProfile.Changed += OnDefaultPerfProfileChanged;
            }
            ApplyDefaultLowPerfParticles();
            Callable.From(ApplyDefaultLowPerfParticles).CallDeferred();
        }
    }

    public override void _ExitTree()
    {
        if (_subscribedPerfProfile)
        {
            _subscribedPerfProfile = false;
            ThingsPerfProfile.Changed -= OnDefaultPerfProfileChanged;
        }
        base._ExitTree();
    }

    private void OnDefaultPerfProfileChanged()
    {
        if (!GodotObject.IsInstanceValid(this) || IsQueuedForDeletion())
            return;
        ApplyDefaultLowPerfParticles();
    }

    private void ApplyDefaultLowPerfParticles()
    {
        if (!GodotObject.IsInstanceValid(this) || IsQueuedForDeletion())
            return;
        float ratio = ThingsPerfProfile.IsMobileHardware() ? 0.45f : 0.60f;
        ApplyParticleScaleRecursive(this, ratio, minAmount: 4);
    }
}
