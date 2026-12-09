using System;
using Godot;
using MegaCrit.Sts2.Core.Assets;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Nodes.Cards;
using MegaCrit.Sts2.Core.Nodes.Rooms;
using STS2_Things.Config;

namespace STS2_Things.Visuals;

/// <summary>
/// Native animated Van Gogh "The Starry Night" card border overlay for the ThingsScribbled ("涂鸦") affliction.
/// Assigns each card an asynchronous phase offset and drives subtle breathing glow + weightless orbiting
/// hand-painted chalk stars around the flowing impasto card rim.
/// </summary>
[GlobalClass]
public partial class NScribbledCardOverlay : Control
{
    public const string EffectScenePath = "res://scenes/vfx/ui/card/scribbled/scribbled_card_effect.tscn";
    internal static readonly StringName TransientVfxMetaKey = "things_transient_vfx";

    private static float ParticleLowPerfRatio => ThingsPerfProfile.IsMobileHardware() ? 0.40f : 0.55f;
    private const int ParticleMinAmount = 4;

    private static readonly StringName ParamPhaseOffset = "phase_offset";
    private static readonly StringName ParamTimeSec = "time_sec";

    private Control? _effectRoot;
    private ShaderMaterial? _rimMaterial;
    private CanvasItem? _cardGlow;
    private CanvasItem? _cardVignette;
    private Control? _starTopRight;
    private Control? _starBottomLeft;
    private Control? _crescentBottomRight;
    private Control? _starMidLeft;
    private bool _subscribedPerfChanged;

    private Vector2 _starTopRightBase;
    private Vector2 _starBottomLeftBase;
    private Vector2 _crescentBottomRightBase;
    private Vector2 _starMidLeftBase;

    private float _phaseOffset;
    private float _elapsed;
    private float? _deterministicTime;
    private bool _isLowPerf;
    private bool _visibilityHooked;
    private int _lastPoseTick = int.MinValue;

    public override void _EnterTree()
    {
        base._EnterTree();
        EnsureVisibilitySubscribed();
        EnsurePerfSubscribed();
        ApplyPerfProfile();
        SyncProcessState();
    }

    public override void _ExitTree()
    {
        if (_visibilityHooked)
        {
            VisibilityChanged -= SyncProcessState;
            _visibilityHooked = false;
        }
        if (_subscribedPerfChanged)
        {
            ThingsPerfProfile.Changed -= ApplyPerfProfile;
            _subscribedPerfChanged = false;
        }
        SetProcess(false);
        base._ExitTree();
    }

    public override void _Ready()
    {
        MouseFilter = MouseFilterEnum.Ignore;
        // Unique deterministic visual phase per overlay instance so multiple Scribbled cards in hand flow organically!
        _phaseOffset = ((GetInstanceId() * 2654435761UL) % 10000UL) / 10000.0f * MathF.Tau;

        Control? effect = GetNodeOrNull<Control>("ScribbledEffect");
        _effectRoot = effect;
        if (effect == null)
            return;

        if (effect.GetNodeOrNull<TextureRect>("scribble_rim") is { Material: ShaderMaterial rimMat })
        {
            _rimMaterial = rimMat;
            _rimMaterial.SetShaderParameter(ParamPhaseOffset, _phaseOffset);
        }

        _cardGlow = effect.GetNodeOrNull<CanvasItem>("card_mask/card_glow");
        _cardVignette = effect.GetNodeOrNull<CanvasItem>("card_mask/card_vignette");
        _starTopRight = effect.GetNodeOrNull<Control>("OrbitingStars/StarTopRight");
        _starBottomLeft = effect.GetNodeOrNull<Control>("OrbitingStars/StarBottomLeft");
        _crescentBottomRight = effect.GetNodeOrNull<Control>("OrbitingStars/CrescentBottomRight");
        _starMidLeft = effect.GetNodeOrNull<Control>("OrbitingStars/StarMidLeft");

        if (_starTopRight != null) _starTopRightBase = _starTopRight.Position;
        if (_starBottomLeft != null) _starBottomLeftBase = _starBottomLeft.Position;
        if (_crescentBottomRight != null) _crescentBottomRightBase = _crescentBottomRight.Position;
        if (_starMidLeft != null) _starMidLeftBase = _starMidLeft.Position;

        EnsureVisibilitySubscribed();
        EnsurePerfSubscribed();
        ApplyPerfProfile();
        _lastPoseTick = int.MinValue;
        UpdateLivingMotion(0f);
        SyncProcessState();
    }

    private void EnsureVisibilitySubscribed()
    {
        if (_visibilityHooked || !IsInsideTree())
            return;
        VisibilityChanged += SyncProcessState;
        _visibilityHooked = true;
    }

    private void SyncProcessState()
    {
        if (!GodotObject.IsInstanceValid(this) || IsQueuedForDeletion())
            return;
        SetProcess(!_deterministicTime.HasValue && Visible && IsVisibleInTree());
    }

    private void EnsurePerfSubscribed()
    {
        if (_subscribedPerfChanged || !IsInsideTree())
            return;
        ThingsPerfProfile.Changed += ApplyPerfProfile;
        _subscribedPerfChanged = true;
    }

    private void ApplyPerfProfile()
    {
        _isLowPerf = ThingsPerfProfile.IsLowPerfEnabled;
        _lastPoseTick = int.MinValue;
        if (_effectRoot != null && GodotObject.IsInstanceValid(_effectRoot))
        {
            ThingsPerfProfile.ApplyParticleScaleRecursive(_effectRoot, ParticleLowPerfRatio, ParticleMinAmount);
        }
    }

    public override void _Process(double delta)
    {
        if (_deterministicTime.HasValue || !Visible || !IsVisibleInTree())
        {
            SetProcess(false);
            return;
        }

        _elapsed += (float)delta;
        float poseHz = _isLowPerf ? 15f : 24f;
        float shifted = _elapsed + _phaseOffset;
        int poseTick = (int)MathF.Floor(shifted * poseHz);
        if (poseTick == _lastPoseTick)
            return;

        _lastPoseTick = poseTick;
        float qt = poseTick / poseHz - _phaseOffset;
        UpdateLivingMotion(qt);
    }

    public void SetDeterministicTime(float? timeSeconds)
    {
        _deterministicTime = timeSeconds;
        _lastPoseTick = int.MinValue;
        if (_rimMaterial != null && GodotObject.IsInstanceValid(_rimMaterial))
            _rimMaterial.SetShaderParameter(ParamTimeSec, timeSeconds ?? -1.0f);
        SyncProcessState();
        UpdateLivingMotion(timeSeconds ?? _elapsed);
    }

    private void UpdateLivingMotion(float t)
    {
        float p = t + _phaseOffset;

        // Soft breathing inner Starry Night bezel glow & cobalt vignette (never dimming card text!)
        if (_cardGlow != null && GodotObject.IsInstanceValid(_cardGlow))
        {
            float glowWave = 0.5f + 0.5f * MathF.Sin(p * 2.15f);
            _cardGlow.SelfModulate = new Color(
                Mathf.Lerp(0.42f, 0.96f, glowWave * 0.65f + 0.35f),
                Mathf.Lerp(0.68f, 0.80f, glowWave),
                Mathf.Lerp(0.98f, 0.28f, glowWave * 0.72f + 0.20f),
                Mathf.Lerp(0.24f, 0.50f, glowWave));
        }

        if (_cardVignette != null && GodotObject.IsInstanceValid(_cardVignette))
        {
            float vigWave = 0.5f + 0.5f * MathF.Cos(p * 1.65f);
            _cardVignette.SelfModulate = new Color(0.14f, 0.34f, 0.88f, Mathf.Lerp(0.24f, 0.42f, vigWave));
        }

        // Weightless orbiting, bobbing & twinkling hand-painted chalk stars hugging the painted corners!
        AnimateStar(_starTopRight, _starTopRightBase, p, speed: 1.55f, rx: 9f, ry: 7f, rotAmp: 0.28f, twinkleFreq: 3.1f, phase: 0.0f);
        AnimateStar(_starBottomLeft, _starBottomLeftBase, p, speed: 1.35f, rx: 7f, ry: 8f, rotAmp: -0.24f, twinkleFreq: 2.7f, phase: 1.8f);
        AnimateStar(_crescentBottomRight, _crescentBottomRightBase, p, speed: 1.15f, rx: 8f, ry: 6f, rotAmp: 0.22f, twinkleFreq: 2.2f, phase: 3.4f);
        AnimateStar(_starMidLeft, _starMidLeftBase, p, speed: 1.75f, rx: 6f, ry: 9f, rotAmp: -0.32f, twinkleFreq: 3.6f, phase: 4.9f);
    }

    private static void AnimateStar(
        Control? node,
        Vector2 basePos,
        float t,
        float speed,
        float rx,
        float ry,
        float rotAmp,
        float twinkleFreq,
        float phase)
    {
        if (node == null || !GodotObject.IsInstanceValid(node))
            return;

        float a = t * speed + phase;
        node.Position = basePos + new Vector2(MathF.Cos(a) * rx, MathF.Sin(a * 1.35f) * ry);
        node.Rotation = MathF.Sin(a * 0.85f) * rotAmp;
        float tw = 0.5f + 0.5f * MathF.Sin(t * twinkleFreq + phase * 1.7f);
        float sc = Mathf.Lerp(0.76f, 1.14f, tw);
        node.Scale = new Vector2(sc, sc);
        node.SelfModulate = new Color(1.0f, Mathf.Lerp(0.92f, 1.04f, tw), Mathf.Lerp(0.78f, 1.0f, tw), Mathf.Lerp(0.58f, 1.0f, tw));
    }

    public static void PlayWashOff(CardModel card)
    {
        PlayTransient(card, "wash_off", fallbackSeconds: 0.56);
    }

    public static void PlayHarvest(CardModel card)
    {
        PlayTransient(card, "harvest", fallbackSeconds: 0.70);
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

        PackedScene? packed = PreloadManager.Cache.GetScene(EffectScenePath) ?? GD.Load<PackedScene>(EffectScenePath);
        if (packed == null)
            return;

        float inheritedPhase = 0f;
        if (hasValidOverlayContainer)
        {
            int childCount = overlayContainer!.GetChildCount();
            for (int i = 0; i < childCount; i++)
            {
                if (overlayContainer.GetChild(i) is NScribbledCardOverlay existing && GodotObject.IsInstanceValid(existing))
                {
                    inheritedPhase = existing._phaseOffset;
                    break;
                }
            }
        }

        Control effect = packed.Instantiate<Control>();
        effect.MouseFilter = MouseFilterEnum.Ignore;
        effect.ProcessMode = ProcessModeEnum.Inherit;
        ThingsPerfProfile.ApplyParticleScaleRecursive(effect, ParticleLowPerfRatio, ParticleMinAmount);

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

        if (effect.GetNodeOrNull<TextureRect>("scribble_rim") is { Material: ShaderMaterial transientMat })
        {
            transientMat.SetShaderParameter(ParamPhaseOffset, inheritedPhase);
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
