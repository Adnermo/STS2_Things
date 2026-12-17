using System;
using Godot;
using MegaCrit.Sts2.Core.Helpers;
using MegaCrit.Sts2.Core.Nodes.Combat;
using STS2_Things.Config;

namespace STS2_Things.Visuals;

/// <summary>
/// Drives 想象之兽 (Beast of Imagination)'s inside-out radial body transformation across its live
/// Spine 4.2 skeleton (<c>imagination_beast_doodle.gdshader</c>), synchronized seamlessly with
/// <see cref="NJourneyCorridorBackground"/>'s radial wave and <see cref="NCollageBeastTheatreProps"/>'s
/// inside-out halo bloom/peel!
///
/// How it works:
/// - All Spine skins (<c>default</c>, <c>collage</c>, and future styles) share 1:1 identical atlas UVs,
///   so the whale shader samples BOTH the previous skin texture and target skin texture in a single pass
///   with zero bone/mesh pose drift or alpha halo seams.
/// - Tracks the live <c>spine_chest</c> bone in Spine local vertex coordinates every frame so the
///   transformation literally blooms outward from the whale's beating core across its torso, jaw, eye,
///   pectoral wings, tail fluke, and trailing ribbons, handing off seamlessly to the corridor wave.
/// </summary>
public partial class NImaginationBeastFormMorph : Node
{
    public const string NodeName = "ImaginationBeastFormMorph";

    private static readonly StringName ParamMorphActive = "morph_active";
    private static readonly StringName ParamMorphProgress = "morph_progress";
    private static readonly StringName ParamMorphOrigin = "morph_origin";
    private static readonly StringName ParamMorphMaxRadius = "morph_max_radius";
    private static readonly StringName ParamPrevSkinTex = "prev_skin_tex";
    private static readonly StringName ParamPrevSkinHasTex = "prev_skin_has_tex";
    private static readonly StringName ParamPrevMotionMode = "prev_motion_mode";
    private static readonly StringName ParamPrevStyleTint = "prev_style_tint";
    private static readonly StringName ParamPrevFlowSpeed = "prev_flow_speed";
    private static readonly StringName ParamMorphCrestColor = "morph_crest_color";
    private static readonly StringName ParamMorphGlowColor = "morph_glow_color";
    private static readonly StringName ParamTimeSec = "time_sec";

    private static readonly Vector2 DefaultChestLocalOrigin = new(-67f, -640f);
    private const float DefaultMorphMaxRadius = 960f;
    private const float LowPerfMorphUpdateIntervalSec = 1f / 30f;
    private const float MorphOriginEpsilonSq = 0.25f;

    private enum MorphPropKind
    {
        None = 0,
        Collage = 1,
        Picasso = 2,
        InkWash = 3,
        Aero = 4,
        Maximalist = 5,
        Ascii = 6,
        Realism = 7,
        Starry = 8,
    }

    private NCreature? _creatureNode;
    private ImaginationCorridorStyleSpec _prevStyle = ImaginationCorridorStyleSpec.StarryNight;
    private ImaginationCorridorStyleSpec _targetStyle = ImaginationCorridorStyleSpec.StarryNight;
    private Texture2D? _prevSkinTexture;
    private ShaderMaterial? _constantsUploadedMat;
    private Node? _enteringPropNode;
    private MorphPropKind _enteringPropKind;
    private Node? _exitingPropNode;
    private MorphPropKind _exitingPropKind;
    private bool _morphActive;
    private float _elapsed;
    private float _duration = 0.72f;
    private float _morphProgress = 1.0f;
    private float _morphUpdateAccum;
    private bool _hasCachedMorphOrigin;
    private Vector2 _cachedMorphOrigin;
    private bool _isDeterministicTimeActive;

    public override void _Ready()
    {
        SetProcess(_morphActive);
    }

    public bool IsMorphActive => _morphActive;

    public float MorphProgress => _morphProgress;

    public float DurationSeconds => _duration;

    public static NImaginationBeastFormMorph? EnsureOnCreature(NCreature creatureNode)
    {
        if (!GodotObject.IsInstanceValid(creatureNode))
            return null;

        NImaginationBeastFormMorph? existing = creatureNode.GetNodeOrNull<NImaginationBeastFormMorph>(NodeName);
        if (existing == null || !GodotObject.IsInstanceValid(existing))
        {
            existing = new NImaginationBeastFormMorph
            {
                Name = NodeName,
                _creatureNode = creatureNode,
            };
            creatureNode.AddChild(existing);
        }
        else
        {
            existing._creatureNode = creatureNode;
        }

        return existing;
    }

    public void StartMorph(
        NCreature creatureNode,
        ImaginationCorridorStyleSpec prevStyle,
        ImaginationCorridorStyleSpec targetStyle,
        float waveDurationSeconds = 1.35f,
        bool instant = false)
    {
        ArgumentNullException.ThrowIfNull(prevStyle);
        ArgumentNullException.ThrowIfNull(targetStyle);

        _creatureNode = creatureNode;
        _prevStyle = prevStyle;
        _targetStyle = targetStyle;

        bool isSameStyle = string.Equals(prevStyle.StyleId, targetStyle.StyleId, StringComparison.Ordinal);
        if (instant || waveDurationSeconds <= 0.001f || isSameStyle)
        {
            CompleteImmediately();
            return;
        }

        // Under live LowPerf mode (never in deterministic probes/previews), skip synchronous
        // LoadTex(prevStyle.SpineSkinTexPath), dual-skin radial morph shader pass, and simultaneous
        // exiting+entering theatre prop mounting; swap cleanly to the target style & props while
        // still firing the lightweight procedural ignition burst VFX.
        if (ThingsPerfProfile.IsLowPerfEnabled && !NonInteractiveMode.IsActive && !_isDeterministicTimeActive)
        {
            CompleteImmediately();
            NStarryBeastVfx.PlayMorphIgniteBurstVfx(creatureNode, targetStyle);
            return;
        }

        Texture2D? prevTex = LoadTex(prevStyle.SpineSkinTexPath);
        _prevSkinTexture = prevTex;

        if (prevTex == null)
        {
            CompleteImmediately();
            return;
        }

        // Body morph spans ~56% of the full corridor wave duration so its screen-pixel radius
        // expands in visual lockstep with the corridor wave emerging behind the whale's torso!
        _duration = Math.Clamp(waveDurationSeconds * 0.56f, 0.42f, 0.90f);
        _elapsed = 0f;
        _morphProgress = 0f;
        _morphActive = true;
        _morphUpdateAccum = 0f;
        _hasCachedMorphOrigin = false;
        _constantsUploadedMat = null;
        _enteringPropNode = null;
        _enteringPropKind = MorphPropKind.None;
        _exitingPropNode = null;
        _exitingPropKind = MorphPropKind.None;

        // Ensure Collage, Picasso, InkWash, Aero, Maximalist & Starry Night theatre halo props are mounted during
        // BOTH entering & exiting morphs so they bloom cleanly from the chest core (entering) or recede cleanly (exiting)!
        _enteringPropKind = ClassifyPropKind(targetStyle.MotionMode);
        _exitingPropKind = ClassifyPropKind(prevStyle.MotionMode);
        if (_exitingPropKind == _enteringPropKind)
            _exitingPropKind = MorphPropKind.None;

        _enteringPropNode = SyncPropForMorphStart(creatureNode, _enteringPropKind, entering: true);
        if (_exitingPropKind != MorphPropKind.None)
        {
            _exitingPropNode = SyncPropForMorphStart(creatureNode, _exitingPropKind, entering: false);
        }

        if (ResolveWhaleMaterial() is { } mat)
        {
            UploadConstantMorphParameters(mat);
        }

        NStarryBeastVfx.PlayMorphIgniteBurstVfx(creatureNode, targetStyle);
        ApplyMorphParameters();
        SetProcess(true);
    }

    public void CancelMorph(NCreature? creatureNode = null)
    {
        if (creatureNode != null && GodotObject.IsInstanceValid(creatureNode))
        {
            _creatureNode = creatureNode;
        }

        _morphActive = false;
        _elapsed = 0f;
        _morphProgress = 1.0f;
        _morphUpdateAccum = 0f;
        _hasCachedMorphOrigin = false;
        _prevSkinTexture = null;
        _constantsUploadedMat = null;
        SetProcess(false);

        if (ResolveWhaleMaterial() is { } mat)
        {
            mat.SetShaderParameter(ParamMorphActive, 0.0f);
            mat.SetShaderParameter(ParamMorphProgress, 1.0f);
            mat.SetShaderParameter(ParamPrevSkinHasTex, 0.0f);
            mat.SetShaderParameter(ParamPrevSkinTex, new Variant());
        }

        _enteringPropNode = null;
        _enteringPropKind = MorphPropKind.None;
        _exitingPropNode = null;
        _exitingPropKind = MorphPropKind.None;

        if (_creatureNode != null && GodotObject.IsInstanceValid(_creatureNode))
        {
            _creatureNode.GetNodeOrNull<NCollageBeastTheatreProps>(NCollageBeastTheatreProps.NodeName)
                ?.SetMorphReveal(null);
            _creatureNode.GetNodeOrNull<NPicassoBeastTheatreProps>(NPicassoBeastTheatreProps.NodeName)
                ?.SetMorphReveal(null);
            _creatureNode.GetNodeOrNull<NInkWashBeastTheatreProps>(NInkWashBeastTheatreProps.NodeName)
                ?.SetMorphReveal(null);
            NAeroBeastTheatreProps.Find(_creatureNode)?.SetMorphReveal(null);
            NMaximalistBeastTheatreProps.Find(_creatureNode)?.SetMorphReveal(null);
            NAsciiBeastTheatreProps.FindOnNode(_creatureNode)?.SetMorphReveal(null);
            NRealismBeastTheatreProps.FindOnNode(_creatureNode)?.SetMorphReveal(null);
            _creatureNode.GetNodeOrNull<NStarryBeastAuraProps>(NStarryBeastAuraProps.NodeName)
                ?.SetMorphReveal(null);
        }
    }

    public void StepDeterministic(float dt)
    {
        if (!_morphActive)
            return;

        Advance(MathF.Max(0f, dt));
    }

    public void SetDeterministicMorphProgress(float progress01)
    {
        float clamped = Godot.Mathf.Clamp(progress01, 0f, 1f);
        _morphProgress = clamped;
        _elapsed = clamped * _duration;
        if (clamped >= 0.999f)
        {
            CompleteImmediately();
            return;
        }

        _morphActive = true;
        _morphUpdateAccum = 0f;
        if (_prevSkinTexture == null)
        {
            _prevSkinTexture = LoadTex(_prevStyle.SpineSkinTexPath);
            _constantsUploadedMat = null;
            _hasCachedMorphOrigin = false;
        }
        EnsureCachedTransitionProps();
        ApplyMorphParameters();
        SetProcess(true);
    }

    public void SetDeterministicTime(float? timeSeconds)
    {
        _isDeterministicTimeActive = timeSeconds.HasValue;
        if (ResolveWhaleMaterial() is { } mat)
        {
            mat.SetShaderParameter(ParamTimeSec, timeSeconds ?? -1.0f);
        }

        if (_creatureNode != null && GodotObject.IsInstanceValid(_creatureNode))
        {
            _creatureNode.GetNodeOrNull<NCollageBeastTheatreProps>(NCollageBeastTheatreProps.NodeName)?.SetDeterministicTime(timeSeconds);
            _creatureNode.GetNodeOrNull<NPicassoBeastTheatreProps>(NPicassoBeastTheatreProps.NodeName)?.SetDeterministicTime(timeSeconds);
            _creatureNode.GetNodeOrNull<NAeroBeastTheatreProps>(NAeroBeastTheatreProps.NodeName)?.SetDeterministicTime(timeSeconds);
            _creatureNode.GetNodeOrNull<NInkWashBeastTheatreProps>(NInkWashBeastTheatreProps.NodeName)?.SetDeterministicTime(timeSeconds);
            _creatureNode.GetNodeOrNull<NStarryBeastAuraProps>(NStarryBeastAuraProps.NodeName)?.SetDeterministicTime(timeSeconds);
            NAsciiBeastTheatreProps.FindOnNode(_creatureNode)?.SetDeterministicTime(timeSeconds);
            NMaximalistBeastTheatreProps.Find(_creatureNode)?.SetDeterministicTime(timeSeconds);
            NRealismBeastTheatreProps.FindOnNode(_creatureNode)?.SetDeterministicTime(timeSeconds);
        }
    }

    public override void _Process(double delta)
    {
        if (!_morphActive)
        {
            SetProcess(false);
            return;
        }

        float dt = MathF.Max(0f, (float)delta);
        if (ThingsPerfProfile.IsLowPerfEnabled)
        {
            _morphUpdateAccum += dt;
            if (_morphUpdateAccum < LowPerfMorphUpdateIntervalSec && _elapsed + _morphUpdateAccum < _duration)
                return;

            dt = _morphUpdateAccum;
            _morphUpdateAccum = 0f;
        }
        else
        {
            _morphUpdateAccum = 0f;
        }

        Advance(dt);
    }

    private void Advance(float dt)
    {
        _elapsed = MathF.Min(_elapsed + dt, _duration);
        float raw = _duration > 0.001f ? Mathf.Clamp(_elapsed / _duration, 0f, 1f) : 1f;
        // Organic smooth-start-crisp-sweep curve so the chest-core ignition is super readable in early frames
        float smooth = raw * raw * (3f - 2f * raw);
        _morphProgress = Mathf.Lerp(raw, smooth, 0.42f);

        if (_elapsed >= _duration)
        {
            CompleteImmediately();
            return;
        }

        ApplyMorphParameters();
    }

    private void CompleteImmediately()
    {
        _morphActive = false;
        _elapsed = _duration;
        _morphProgress = 1.0f;
        _morphUpdateAccum = 0f;
        _hasCachedMorphOrigin = false;
        _prevSkinTexture = null;
        _constantsUploadedMat = null;
        _enteringPropNode = null;
        _enteringPropKind = MorphPropKind.None;
        _exitingPropNode = null;
        _exitingPropKind = MorphPropKind.None;
        SetProcess(false);

        if (ResolveWhaleMaterial() is { } mat)
        {
            mat.SetShaderParameter(ParamMorphActive, 0.0f);
            mat.SetShaderParameter(ParamMorphProgress, 1.0f);
            mat.SetShaderParameter(ParamPrevSkinHasTex, 0.0f);
            mat.SetShaderParameter(ParamPrevSkinTex, new Variant());
        }

        if (_creatureNode != null && GodotObject.IsInstanceValid(_creatureNode))
        {
            bool targetCollage = ImaginationCorridorStyleSpec.IsCollageMotionMode(_targetStyle.MotionMode);
            NCollageBeastTheatreProps? props = NCollageBeastTheatreProps.SyncOnCreature(
                _creatureNode,
                active: targetCollage,
                strength01: targetCollage ? 1.0f : 0.0f);
            props?.SetMorphReveal(null);

            bool targetPicasso = ImaginationCorridorStyleSpec.IsPicassoMotionMode(_targetStyle.MotionMode);
            NPicassoBeastTheatreProps? pProps = NPicassoBeastTheatreProps.SyncOnCreature(
                _creatureNode,
                active: targetPicasso,
                strength01: targetPicasso ? 1.0f : 0.0f);
            pProps?.SetMorphReveal(null);

            bool targetInkWash = ImaginationCorridorStyleSpec.IsInkWashMotionMode(_targetStyle.MotionMode);
            NInkWashBeastTheatreProps? iProps = NInkWashBeastTheatreProps.SyncOnCreature(
                _creatureNode,
                active: targetInkWash,
                strength01: targetInkWash ? 1.0f : 0.0f);
            iProps?.SetMorphReveal(null);

            bool targetAero = ImaginationCorridorStyleSpec.IsAeroMotionMode(_targetStyle.MotionMode);
            NAeroBeastTheatreProps? aProps = NAeroBeastTheatreProps.SyncOnCreature(
                _creatureNode,
                active: targetAero,
                strength01: targetAero ? 1.0f : 0.0f);
            aProps?.SetMorphReveal(null);

            bool targetMaximalist = ImaginationCorridorStyleSpec.IsMaximalistMotionMode(_targetStyle.MotionMode);
            NMaximalistBeastTheatreProps? mProps = NMaximalistBeastTheatreProps.SyncOnCreature(
                _creatureNode,
                active: targetMaximalist,
                strength01: targetMaximalist ? 1.0f : 0.0f);
            mProps?.SetMorphReveal(null);

            bool targetAscii = ImaginationCorridorStyleSpec.IsAsciiMotionMode(_targetStyle.MotionMode);
            NAsciiBeastTheatreProps? ascProps = NAsciiBeastTheatreProps.SyncOnCreatureNode(
                _creatureNode,
                active: targetAscii,
                weight: targetAscii ? 1.0f : 0.0f);
            ascProps?.SetMorphReveal(null);

            bool targetRealism = ImaginationCorridorStyleSpec.IsRealismMotionMode(_targetStyle.MotionMode);
            NRealismBeastTheatreProps? rProps = NRealismBeastTheatreProps.SyncOnCreatureNode(
                _creatureNode,
                active: targetRealism,
                weight: targetRealism ? 1.0f : 0.0f);
            rProps?.SetMorphReveal(null);

            bool targetStarry = !targetCollage && !targetPicasso && !targetInkWash && !targetAero && !targetMaximalist && !targetAscii && !targetRealism;
            NStarryBeastAuraProps? sProps = NStarryBeastAuraProps.SyncOnCreature(
                _creatureNode,
                active: targetStarry,
                strength01: targetStarry ? 1.0f : 0.0f);
            sProps?.SetMorphReveal(null);
        }
    }

    private void UploadConstantMorphParameters(ShaderMaterial mat)
    {
        mat.SetShaderParameter(ParamMorphActive, _morphActive ? 1.0f : 0.0f);
        mat.SetShaderParameter(ParamMorphMaxRadius, DefaultMorphMaxRadius);
        if (_prevSkinTexture != null)
        {
            mat.SetShaderParameter(ParamPrevSkinTex, _prevSkinTexture);
            mat.SetShaderParameter(ParamPrevSkinHasTex, 1.0f);
        }
        else
        {
            mat.SetShaderParameter(ParamPrevSkinHasTex, 0.0f);
            mat.SetShaderParameter(ParamPrevSkinTex, new Variant());
        }

        mat.SetShaderParameter(ParamPrevMotionMode, _prevStyle.MotionMode);
        mat.SetShaderParameter(ParamPrevStyleTint, ImaginationCorridorStyleSpec.ColorToVec3(_prevStyle.MonsterStyleTint));
        mat.SetShaderParameter(ParamPrevFlowSpeed, Math.Clamp(_prevStyle.MonsterFlowSpeed, 0.05f, 4.0f));
        mat.SetShaderParameter(ParamMorphCrestColor, ImaginationCorridorStyleSpec.ColorToVec3(_targetStyle.WaveCrestColor));
        mat.SetShaderParameter(ParamMorphGlowColor, ImaginationCorridorStyleSpec.ColorToVec3(_targetStyle.WaveGlowColor));
        _constantsUploadedMat = mat;
    }

    private void ApplyMorphParameters()
    {
        if (ResolveWhaleMaterial() is { } mat)
        {
            if (!ReferenceEquals(mat, _constantsUploadedMat))
            {
                UploadConstantMorphParameters(mat);
                _hasCachedMorphOrigin = false;
            }

            Vector2 originLocal = ResolveChestOriginLocal();
            mat.SetShaderParameter(ParamMorphProgress, _morphProgress);
            if (!_hasCachedMorphOrigin || _cachedMorphOrigin.DistanceSquaredTo(originLocal) > MorphOriginEpsilonSq)
            {
                _cachedMorphOrigin = originLocal;
                _hasCachedMorphOrigin = true;
                mat.SetShaderParameter(ParamMorphOrigin, originLocal);
            }
        }

        // Sync cached entering/exiting behind-body theatre props without per-frame GetNodeOrNull lookups!
        if (_enteringPropKind != MorphPropKind.None &&
            _enteringPropNode != null &&
            GodotObject.IsInstanceValid(_enteringPropNode))
        {
            float reveal = Mathf.SmoothStep(0.14f, 0.92f, _morphProgress);
            SetPropMorphReveal(_enteringPropNode, _enteringPropKind, reveal);
        }

        if (_exitingPropKind != MorphPropKind.None &&
            _exitingPropNode != null &&
            GodotObject.IsInstanceValid(_exitingPropNode))
        {
            float reveal = 1.0f - Mathf.SmoothStep(0.06f, 0.72f, _morphProgress);
            SetPropMorphReveal(_exitingPropNode, _exitingPropKind, reveal);
        }
    }

    private void EnsureCachedTransitionProps()
    {
        if (_creatureNode == null || !GodotObject.IsInstanceValid(_creatureNode))
            return;

        if (_enteringPropKind == MorphPropKind.None)
        {
            _enteringPropKind = ClassifyPropKind(_targetStyle.MotionMode);
            _exitingPropKind = ClassifyPropKind(_prevStyle.MotionMode);
            if (_exitingPropKind == _enteringPropKind)
                _exitingPropKind = MorphPropKind.None;
        }

        if (_enteringPropKind != MorphPropKind.None &&
            (_enteringPropNode == null || !GodotObject.IsInstanceValid(_enteringPropNode)))
        {
            _enteringPropNode = FindPropNode(_creatureNode, _enteringPropKind);
        }

        if (_exitingPropKind != MorphPropKind.None &&
            (_exitingPropNode == null || !GodotObject.IsInstanceValid(_exitingPropNode)))
        {
            _exitingPropNode = FindPropNode(_creatureNode, _exitingPropKind);
        }
    }

    private static MorphPropKind ClassifyPropKind(float motionMode)
    {
        if (ImaginationCorridorStyleSpec.IsCollageMotionMode(motionMode))
            return MorphPropKind.Collage;
        if (ImaginationCorridorStyleSpec.IsPicassoMotionMode(motionMode))
            return MorphPropKind.Picasso;
        if (ImaginationCorridorStyleSpec.IsInkWashMotionMode(motionMode))
            return MorphPropKind.InkWash;
        if (ImaginationCorridorStyleSpec.IsAeroMotionMode(motionMode))
            return MorphPropKind.Aero;
        if (ImaginationCorridorStyleSpec.IsMaximalistMotionMode(motionMode))
            return MorphPropKind.Maximalist;
        if (ImaginationCorridorStyleSpec.IsAsciiMotionMode(motionMode))
            return MorphPropKind.Ascii;
        if (ImaginationCorridorStyleSpec.IsRealismMotionMode(motionMode))
            return MorphPropKind.Realism;
        return MorphPropKind.Starry;
    }

    private static Node? SyncPropForMorphStart(NCreature creatureNode, MorphPropKind kind, bool entering)
    {
        float initialStrength = entering ? 0.0f : 1.0f;
        Node? node = kind switch
        {
            MorphPropKind.Collage => NCollageBeastTheatreProps.SyncOnCreature(creatureNode, active: entering, strength01: initialStrength),
            MorphPropKind.Picasso => NPicassoBeastTheatreProps.SyncOnCreature(creatureNode, active: entering, strength01: initialStrength),
            MorphPropKind.InkWash => NInkWashBeastTheatreProps.SyncOnCreature(creatureNode, active: entering, strength01: initialStrength),
            MorphPropKind.Aero => NAeroBeastTheatreProps.SyncOnCreature(creatureNode, active: entering, strength01: initialStrength),
            MorphPropKind.Maximalist => NMaximalistBeastTheatreProps.SyncOnCreature(creatureNode, active: entering, strength01: initialStrength),
            MorphPropKind.Ascii => NAsciiBeastTheatreProps.SyncOnCreatureNode(creatureNode, active: entering, weight: initialStrength),
            MorphPropKind.Realism => NRealismBeastTheatreProps.SyncOnCreatureNode(creatureNode, active: entering, weight: initialStrength),
            MorphPropKind.Starry => NStarryBeastAuraProps.SyncOnCreature(creatureNode, active: entering, strength01: initialStrength),
            _ => null,
        };
        if (node != null && GodotObject.IsInstanceValid(node))
        {
            SetPropMorphReveal(node, kind, initialStrength);
        }
        return node;
    }

    private static Node? FindPropNode(NCreature creatureNode, MorphPropKind kind) => kind switch
    {
        MorphPropKind.Collage => creatureNode.GetNodeOrNull<NCollageBeastTheatreProps>(NCollageBeastTheatreProps.NodeName),
        MorphPropKind.Picasso => creatureNode.GetNodeOrNull<NPicassoBeastTheatreProps>(NPicassoBeastTheatreProps.NodeName),
        MorphPropKind.InkWash => creatureNode.GetNodeOrNull<NInkWashBeastTheatreProps>(NInkWashBeastTheatreProps.NodeName),
        MorphPropKind.Aero => NAeroBeastTheatreProps.Find(creatureNode),
        MorphPropKind.Maximalist => NMaximalistBeastTheatreProps.Find(creatureNode),
        MorphPropKind.Ascii => NAsciiBeastTheatreProps.FindOnNode(creatureNode),
        MorphPropKind.Realism => NRealismBeastTheatreProps.FindOnNode(creatureNode),
        MorphPropKind.Starry => creatureNode.GetNodeOrNull<NStarryBeastAuraProps>(NStarryBeastAuraProps.NodeName),
        _ => null,
    };

    private static void SetPropMorphReveal(Node node, MorphPropKind kind, float? reveal)
    {
        switch (kind)
        {
            case MorphPropKind.Collage:
                ((NCollageBeastTheatreProps)node).SetMorphReveal(reveal);
                break;
            case MorphPropKind.Picasso:
                ((NPicassoBeastTheatreProps)node).SetMorphReveal(reveal);
                break;
            case MorphPropKind.InkWash:
                ((NInkWashBeastTheatreProps)node).SetMorphReveal(reveal);
                break;
            case MorphPropKind.Aero:
                ((NAeroBeastTheatreProps)node).SetMorphReveal(reveal);
                break;
            case MorphPropKind.Maximalist:
                ((NMaximalistBeastTheatreProps)node).SetMorphReveal(reveal);
                break;
            case MorphPropKind.Ascii:
                ((NAsciiBeastTheatreProps)node).SetMorphReveal(reveal);
                break;
            case MorphPropKind.Realism:
                ((NRealismBeastTheatreProps)node).SetMorphReveal(reveal);
                break;
            case MorphPropKind.Starry:
                ((NStarryBeastAuraProps)node).SetMorphReveal(reveal);
                break;
        }
    }

    private ShaderMaterial? ResolveWhaleMaterial()
    {
        if (_creatureNode == null || !GodotObject.IsInstanceValid(_creatureNode))
            return null;

        if (_creatureNode.Visuals?.SpineBody is { } spineBody &&
            spineBody.BoundObject is GodotObject spineBound &&
            GodotObject.IsInstanceValid(spineBound) &&
            spineBody.GetNormalMaterial() is ShaderMaterial mat &&
            GodotObject.IsInstanceValid(mat))
        {
            return mat;
        }

        return null;
    }

    private Vector2 ResolveChestOriginLocal()
    {
        if (_creatureNode != null &&
            GodotObject.IsInstanceValid(_creatureNode) &&
            _creatureNode.Visuals?.SpineBody is { } spineBody &&
            spineBody.BoundObject is Node2D spineNode &&
            GodotObject.IsInstanceValid(spineNode) &&
            spineNode.IsInsideTree())
        {
            Transform2D? chestGlobal = spineBody.GetGlobalBoneTransform("spine_chest");
            if (chestGlobal.HasValue)
            {
                Vector2 local = spineNode.GetGlobalTransform().AffineInverse() * chestGlobal.Value.Origin;
                if (float.IsFinite(local.X) && float.IsFinite(local.Y))
                {
                    return local;
                }
            }
        }

        return DefaultChestLocalOrigin;
    }

    private static Texture2D? LoadTex(string? path) =>
        !string.IsNullOrWhiteSpace(path) && ResourceLoader.Exists(path)
            ? GD.Load<Texture2D>(path)
            : null;
}
