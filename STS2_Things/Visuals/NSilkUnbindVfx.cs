using Godot;
using MegaCrit.Sts2.Core.Assets;

namespace STS2_Things.Visuals;

/// <summary>Let the same masked material dissolve after its affliction is cleared.</summary>
public partial class NSilkUnbindVfx : Control
{
    private float _age;
    public override void _Ready()
    {
        MouseFilter = MouseFilterEnum.Ignore;
        ProcessMode = ProcessModeEnum.Always;
        PackedScene? scene = PreloadManager.Cache.GetScene(NSilkCardOverlay.EffectScenePath);
        if (scene == null || !GodotObject.IsInstanceValid(scene))
        {
            scene = ResourceLoader.Exists(NSilkCardOverlay.EffectScenePath)
                ? ResourceLoader.Load<PackedScene>(NSilkCardOverlay.EffectScenePath)
                : null;
        }
        if (scene == null || !GodotObject.IsInstanceValid(scene))
        {
            QueueFree();
            return;
        }
        Node? instantiated = scene.Instantiate();
        if (instantiated is not Control effect)
        {
            if (instantiated != null && GodotObject.IsInstanceValid(instantiated))
                instantiated.QueueFree();
            QueueFree();
            return;
        }
        AddChild(effect);
        effect.GetNodeOrNull<AnimationPlayer>("AnimationPlayer")?.Play("release");
    }
    public override void _Process(double delta)
    {
        _age += (float)delta;
        if (_age > .55f) QueueFree();
    }
}
