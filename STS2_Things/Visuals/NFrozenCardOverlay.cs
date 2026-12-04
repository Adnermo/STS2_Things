using System;
using Godot;
using MegaCrit.Sts2.Core.Assets;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Nodes.Cards;
using MegaCrit.Sts2.Core.Nodes.Rooms;

namespace STS2_Things.Visuals;

/// <summary>
/// Full-card translucent glacier-ice encasement overlay for the ThingsFrozen ("冻结") affliction.
/// Combines an interior frosted-glass slab &amp; 2-stage Voronoi fracture crack network inside <c>card_mask</c>
/// with asymmetric hand-painted glacier crystal claws, hanging icicles, and 360° explosive ice-shard shatter.
/// </summary>
[GlobalClass]
public partial class NFrozenCardOverlay : Control
{
    public const string EffectScenePath = "res://scenes/vfx/ui/card/frozen/frozen_card_effect.tscn";
    internal static readonly StringName TransientVfxMetaKey = "things_transient_vfx";

    private static readonly StringName ParamPhaseOffset = "phase_offset";
    private static readonly StringName ParamTimeSec = "time_sec";
    private static readonly StringName ParamCrackStage = "crack_stage";

    private ShaderMaterial? _glazeMat;
    private ShaderMaterial? _rimMat;
    private CanvasItem? _cardGlow;
    private CanvasItem? _cardVignette;

    private float _phaseOffset;
    private float _elapsed;
    private bool _isCracked;
    private float? _deterministicTime;

    public override void _Ready()
    {
        MouseFilter = MouseFilterEnum.Ignore;
        _phaseOffset = ((GetInstanceId() * 2654435761UL) % 10000UL) / 10000.0f * MathF.Tau;

        Control? effect = GetNodeOrNull<Control>("FrozenEffect");
        if (effect == null)
            return;

        if (effect.GetNodeOrNull<TextureRect>("card_mask/ice_glaze") is { Material: ShaderMaterial glazeMat })
        {
            _glazeMat = glazeMat;
            _glazeMat.SetShaderParameter(ParamPhaseOffset, _phaseOffset);
        }

        if (effect.GetNodeOrNull<TextureRect>("frozen_rim") is { Material: ShaderMaterial rimMat })
        {
            _rimMat = rimMat;
            _rimMat.SetShaderParameter(ParamPhaseOffset, _phaseOffset);
        }

        _cardGlow = effect.GetNodeOrNull<CanvasItem>("card_mask/card_glow");
        _cardVignette = effect.GetNodeOrNull<CanvasItem>("card_mask/card_vignette");

        // Restore cracked visual state if the card's overlay was rebuilt while Amount == 1
        Node? cursor = GetParent();
        while (cursor != null)
        {
            if (cursor is NCard parentCard)
            {
                if (parentCard.Model?.Affliction is Afflictions.ThingsFrozen frozen)
                    ApplyThawVisualState(frozen.Amount);
                break;
            }
            cursor = cursor.GetParent();
        }

        UpdateLivingMotion(0f);
    }

    public override void _Process(double delta)
    {
        if (!_deterministicTime.HasValue)
            _elapsed += (float)delta;
        UpdateLivingMotion(_deterministicTime ?? _elapsed);
    }

    public void SetDeterministicTime(float? timeSeconds)
    {
        _deterministicTime = timeSeconds;
        float tParam = timeSeconds ?? -1.0f;
        if (_glazeMat != null && GodotObject.IsInstanceValid(_glazeMat))
            _glazeMat.SetShaderParameter(ParamTimeSec, tParam);
        if (_rimMat != null && GodotObject.IsInstanceValid(_rimMat))
            _rimMat.SetShaderParameter(ParamTimeSec, tParam);
        UpdateLivingMotion(timeSeconds ?? _elapsed);
    }

    private void UpdateLivingMotion(float t)
    {
        float p = t + _phaseOffset;
        float frostWave = 0.5f + 0.5f * MathF.Sin(p * 1.85f);

        if (_cardGlow != null && GodotObject.IsInstanceValid(_cardGlow))
        {
            _cardGlow.SelfModulate = new Color(
                Mathf.Lerp(0.46f, 0.74f, frostWave),
                Mathf.Lerp(0.84f, 0.96f, frostWave),
                1.0f,
                Mathf.Lerp(_isCracked ? 0.36f : 0.48f, _isCracked ? 0.62f : 0.74f, frostWave));
        }

        if (_cardVignette != null && GodotObject.IsInstanceValid(_cardVignette))
        {
            _cardVignette.SelfModulate = new Color(
                _isCracked ? 0.28f : 0.18f,
                _isCracked ? 0.68f : 0.56f,
                0.92f,
                Mathf.Lerp(_isCracked ? 0.14f : 0.20f, _isCracked ? 0.22f : 0.30f, frostWave));
        }
    }

    public static void PlayCrack(CardModel card)
    {
        RefreshBadge(card);
        PlayTransient(card, "crack", fallbackSeconds: 0.48);
    }

    public static void PlayShatter(CardModel card)
    {
        PlayTransient(card, "shatter", fallbackSeconds: 0.68);
    }

    public static void RefreshBadge(CardModel card)
    {
        if (card == null)
            return;
        if (NCard.FindOnTable(card) is not { } cardNode || !GodotObject.IsInstanceValid(cardNode))
            return;
        if (cardNode.OverlayContainer is not { } container || !GodotObject.IsInstanceValid(container))
            return;

        int remaining = card.Affliction?.Amount ?? 0;
        RefreshOverlaysInSubtree(container, remaining);
    }

    private static void RefreshOverlaysInSubtree(Node root, int remainingAmount)
    {
        if (!GodotObject.IsInstanceValid(root))
            return;

        if (root is NFrozenCardOverlay overlay)
        {
            overlay.ApplyThawVisualState(remainingAmount);
        }

        int childCount = root.GetChildCount();
        for (int i = 0; i < childCount; i++)
        {
            RefreshOverlaysInSubtree(root.GetChild(i), remainingAmount);
        }
    }

    public void ApplyThawVisualState(int remainingAmount)
    {
        // When thaw counter drops from 2 -> 1, fracture the entire translucent ice glaze & crystal claws
        // with crisp spiderweb cracks while keeping card text crystal-clear and legible!
        _isCracked = remainingAmount > 0 && remainingAmount <= 1;
        float stage = _isCracked ? 1.0f : 0.0f;

        if ((_glazeMat ?? GetNodeOrNull<TextureRect>("FrozenEffect/card_mask/ice_glaze")?.Material as ShaderMaterial) is { } glazeMat &&
            GodotObject.IsInstanceValid(glazeMat))
        {
            glazeMat.SetShaderParameter(ParamCrackStage, stage);
        }

        if ((_rimMat ?? GetNodeOrNull<TextureRect>("FrozenEffect/frozen_rim")?.Material as ShaderMaterial) is { } rimMat &&
            GodotObject.IsInstanceValid(rimMat))
        {
            rimMat.SetShaderParameter(ParamCrackStage, stage);
        }

        UpdateLivingMotion(_deterministicTime ?? _elapsed);
    }

    private static void PlayTransient(CardModel card, string animationName, double fallbackSeconds)
    {
        if (card == null)
            return;
        if (NCard.FindOnTable(card) is not { } cardNode || !GodotObject.IsInstanceValid(cardNode))
            return;

        Control? vfxContainer = NCombatRoom.Instance?.CombatVfxContainer;
        bool useCombatVfx = vfxContainer != null &&
            GodotObject.IsInstanceValid(vfxContainer) &&
            vfxContainer.IsInsideTree() &&
            cardNode.IsInsideTree();

        Node? overlayContainer = cardNode.OverlayContainer;
        if (!useCombatVfx && (overlayContainer == null || !GodotObject.IsInstanceValid(overlayContainer)))
            return;

        float inheritedPhase = 0f;
        if (overlayContainer != null && GodotObject.IsInstanceValid(overlayContainer))
        {
            foreach (Node child in overlayContainer.GetChildren())
            {
                if (child is NFrozenCardOverlay existing && GodotObject.IsInstanceValid(existing))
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
        effect.ProcessMode = ProcessModeEnum.Always;

        if (effect.GetNodeOrNull<TextureRect>("card_mask/ice_glaze") is { Material: ShaderMaterial glazeMat })
            glazeMat.SetShaderParameter(ParamPhaseOffset, inheritedPhase);
        if (effect.GetNodeOrNull<TextureRect>("frozen_rim") is { Material: ShaderMaterial rimMat })
            rimMat.SetShaderParameter(ParamPhaseOffset, inheritedPhase);

        Node cleanupTarget;
        if (useCombatVfx)
        {
            CanvasItem cardTransformSource = overlayContainer is CanvasItem overlayItem && GodotObject.IsInstanceValid(overlayItem)
                ? overlayItem
                : cardNode;
            Transform2D localXf = vfxContainer!.GetGlobalTransform().AffineInverse() * cardTransformSource.GetGlobalTransform();

            var host = new Control
            {
                MouseFilter = MouseFilterEnum.Ignore,
                ProcessMode = ProcessModeEnum.Always,
                ZAsRelative = false,
                ZIndex = 10,
                Position = localXf.Origin,
                Rotation = localXf.Rotation,
                Scale = localXf.Scale,
            };
            host.AddChild(effect);
            vfxContainer.AddChild(host);
            cleanupTarget = host;
        }
        else
        {
            effect.SetMeta(TransientVfxMetaKey, true);
            overlayContainer!.AddChild(effect);
            cleanupTarget = effect;
        }

        if (effect.GetNodeOrNull<AnimationPlayer>("AnimationPlayer") is { } player)
        {
            player.AnimationFinished += _ =>
            {
                if (GodotObject.IsInstanceValid(cleanupTarget))
                    cleanupTarget.QueueFree();
            };
            player.Play(animationName);
        }

        SceneTreeTimer? safetyTimer = cleanupTarget.GetTree()?.CreateTimer(fallbackSeconds, processAlways: true);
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
