using System;
using Godot;
using MegaCrit.Sts2.addons.mega_text;
using MegaCrit.Sts2.Core.Nodes.Combat;
using STS2_Things.Monsters;

namespace STS2_Things.Visuals;

/// <summary>
/// Proxy creature visual node for “日与月” ("Sun and Moon") across all three celestial phases
/// (Phase 1 Moon, Phase 2 Colossal Sun, and Phase 3 Total Solar Eclipse).
/// The colossal celestial orbs render seamlessly in the distant coastal sky behind the passing
/// railway telegraph poles and wrecked vintage train carriage on <see cref="NSunAndMoonBossBackground"/>;
/// this proxy anchors the clickable hitbox, HP bar, powers strip, and intents cleanly at world ZIndex 0
/// above the wrecked train and foreground wave/flare layers while remaining beneath hand cards and UI overlays.
/// For Phase 3 (<see cref="ThingsEclipseCelestial"/>), also performs a restrained periodic residual-code
/// flicker on <c>%NameplateLabel</c> (<c>????</c> briefly snapping to <c>0002</c> / <c>0003</c>).
/// </summary>
[GlobalClass]
public partial class NSunAndMoonProxyVisuals : NCreatureVisuals
{
    public const int CreatureUiZIndex = 0;

    private const float InitialFlickerDelaySec = 3.4f;
    private const float FlickerIntervalSec = 4.6f;
    private const float FlickerHoldSec = 0.13f;
    private const float LabelRetryIntervalSec = 0.5f;

    private bool _isEclipseBoss;
    private MegaLabel? _nameplateLabel;
    private string? _cachedOriginalName;
    private bool _isFlickering;
    private bool _flickerUseSunCode = true;
    private float _flickerTimer = InitialFlickerDelaySec;
    private float _labelRetryTimer;

    public override void _Ready()
    {
        base._Ready();
        SetProcess(false);
        SyncAndElevateUi();
        Callable.From(SyncAndElevateUi).CallDeferred();
    }

    public override void _ExitTree()
    {
        RestoreNameplateIfFlickering();
        base._ExitTree();
    }

    public override void _Process(double delta)
    {
        if (!_isEclipseBoss)
        {
            SetProcess(false);
            return;
        }

        float dt = (float)delta;
        if (_nameplateLabel == null || !GodotObject.IsInstanceValid(_nameplateLabel))
        {
            _isFlickering = false;
            _cachedOriginalName = null;
            _labelRetryTimer -= dt;
            if (_labelRetryTimer <= 0f)
            {
                _labelRetryTimer = LabelRetryIntervalSec;
                TryBindNameplateLabel();
            }
            return;
        }

        _flickerTimer -= dt;
        if (_flickerTimer > 0f)
            return;

        if (_isFlickering)
        {
            RestoreNameplateIfFlickering();
            _flickerTimer = FlickerIntervalSec;
            return;
        }

        if (!_nameplateLabel.IsVisibleInTree())
        {
            _flickerTimer = 1.0f;
            return;
        }

        string currentText = _nameplateLabel.Text ?? string.Empty;
        if (!currentText.Contains("????", StringComparison.Ordinal))
        {
            _flickerTimer = 1.5f;
            return;
        }

        _cachedOriginalName = currentText;
        string ghostCode = _flickerUseSunCode ? "0002" : "0003";
        _flickerUseSunCode = !_flickerUseSunCode;
        _nameplateLabel.SetTextAutoSize(currentText.Replace("????", ghostCode, StringComparison.Ordinal));
        _isFlickering = true;
        _flickerTimer = FlickerHoldSec;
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

        _isEclipseBoss = parentItem is NCreature creatureNode &&
            creatureNode.Entity?.Monster is ThingsEclipseCelestial;
        if (_isEclipseBoss)
        {
            CacheNameplateLabel(healthBar);
            SetProcess(true);
        }
        else
        {
            RestoreNameplateIfFlickering();
            SetProcess(false);
        }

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

    private void TryBindNameplateLabel()
    {
        if (GetParent() is not Node parentNode || !GodotObject.IsInstanceValid(parentNode))
            return;

        Node? healthBar = parentNode.GetNodeOrNull("%HealthBar")
            ?? parentNode.GetNodeOrNull("HealthBar")
            ?? parentNode.GetNodeOrNull("StateDisplay")
            ?? parentNode.FindChild("HealthBar", recursive: true, owned: false)
            ?? parentNode.FindChild("StateDisplay", recursive: true, owned: false);
        CacheNameplateLabel(healthBar);
    }

    private void CacheNameplateLabel(Node? healthBar)
    {
        if (healthBar == null || !GodotObject.IsInstanceValid(healthBar))
            return;

        _nameplateLabel = healthBar.GetNodeOrNull<MegaLabel>("%NameplateLabel")
            ?? healthBar.FindChild("NameplateLabel", recursive: true, owned: false) as MegaLabel;
    }

    private void RestoreNameplateIfFlickering()
    {
        if (!_isFlickering)
            return;
        _isFlickering = false;

        if (_nameplateLabel != null &&
            GodotObject.IsInstanceValid(_nameplateLabel) &&
            !string.IsNullOrEmpty(_cachedOriginalName))
        {
            _nameplateLabel.SetTextAutoSize(_cachedOriginalName);
        }
        _cachedOriginalName = null;
    }
}
