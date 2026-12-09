using Godot;
using MegaCrit.Sts2.Core.Assets;

namespace STS2_Things.Visuals;

/// <summary>Let the same masked material dissolve after its affliction is cleared.</summary>
public partial class NSilkUnbindVfx : Control
{
    private bool _freed;

    public override void _Ready()
    {
        MouseFilter = MouseFilterEnum.Ignore;
        ProcessMode = ProcessModeEnum.Always;
        SetProcess(false);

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
        NSilkCardOverlay.ApplyPerfToEffect(effect);

        if (effect.GetNodeOrNull<AnimationPlayer>("AnimationPlayer") is { } player &&
            GodotObject.IsInstanceValid(player))
        {
            player.AnimationFinished += OnReleaseFinished;
            player.Play("release");
        }

        SceneTreeTimer? safetyTimer = GetTree()?.CreateTimer(0.55f, processAlways: true);
        if (safetyTimer != null)
            safetyTimer.Timeout += SafeQueueFree;
        else
            SafeQueueFree();
    }

    private void OnReleaseFinished(StringName _) => SafeQueueFree();

    private void SafeQueueFree()
    {
        if (_freed)
            return;
        _freed = true;
        if (GodotObject.IsInstanceValid(this) && !IsQueuedForDeletion())
            QueueFree();
    }
}
