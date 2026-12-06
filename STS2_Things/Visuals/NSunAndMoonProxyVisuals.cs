using Godot;
using MegaCrit.Sts2.Core.Nodes.Combat;
using STS2_Things.Monsters;

namespace STS2_Things.Visuals;

/// <summary>
/// Proxy creature visual node for “日与月” ("Sun and Moon") across all three celestial phases
/// (Phase 1 Moon, Phase 2 Colossal Sun, and Phase 3 Total Solar Eclipse).
/// The colossal celestial orbs render seamlessly in the distant coastal sky behind the passing
/// railway telegraph poles and wrecked vintage train carriage on <see cref="NSunAndMoonBossBackground"/>;
/// this proxy anchors the clickable hitbox, HP bar, powers strip, and intents cleanly at world ZIndex -3
/// above the wrecked train and foreground wave/flare layers while remaining beneath hand cards and UI overlays.
/// For Phase 3 (<see cref="ThingsEclipseCelestial"/>), ensures <see cref="NEclipseNameplateController"/>
/// is attached to the creature's <see cref="NCreatureStateDisplay"/> as a safety net alongside Harmony patches.
/// </summary>
[GlobalClass]
public partial class NSunAndMoonProxyVisuals : NCreatureVisuals
{
    public const int CreatureUiZIndex = -3;

    public override void _Ready()
    {
        base._Ready();
        SetProcess(false);
        SyncAndElevateUi();
        Callable.From(SyncAndElevateUi).CallDeferred();
    }

    public void SyncAndElevateUi()
    {
        if (!GodotObject.IsInstanceValid(this) || !IsInsideTree())
            return;
        if (GetParent() is not CanvasItem parentItem || !GodotObject.IsInstanceValid(parentItem))
            return;

        parentItem.ZIndex = CreatureUiZIndex;
        parentItem.ZAsRelative = false;

        Node? healthBar = parentItem.GetNodeOrNull("%HealthBar")
            ?? parentItem.GetNodeOrNull("HealthBar")
            ?? parentItem.GetNodeOrNull("StateDisplay")
            ?? parentItem.FindChild("HealthBar", recursive: true, owned: false)
            ?? parentItem.FindChild("StateDisplay", recursive: true, owned: false);
        if (healthBar is CanvasItem hpCanvas)
        {
            hpCanvas.ZIndex = CreatureUiZIndex;
            hpCanvas.ZAsRelative = false;
        }

        if (parentItem is NCreature creatureNode &&
            creatureNode.Entity is { Monster: ThingsEclipseCelestial } eclipseCreature &&
            healthBar is NCreatureStateDisplay stateDisplay)
        {
            NEclipseNameplateController.EnsureAttached(stateDisplay, eclipseCreature);
        }

        SetProcess(false);

        Node? intents = parentItem.GetNodeOrNull("%Intents")
            ?? parentItem.GetNodeOrNull("Intents")
            ?? parentItem.GetNodeOrNull("%IntentContainer")
            ?? parentItem.GetNodeOrNull("IntentContainer")
            ?? parentItem.FindChild("Intents", recursive: true, owned: false)
            ?? parentItem.FindChild("IntentContainer", recursive: true, owned: false);
        if (intents is CanvasItem intentCanvas)
        {
            intentCanvas.ZIndex = CreatureUiZIndex;
            intentCanvas.ZAsRelative = false;
        }
    }
}
