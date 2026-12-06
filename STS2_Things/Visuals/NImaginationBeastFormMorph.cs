using System;
using Godot;
using MegaCrit.Sts2.Core.Nodes.Combat;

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

    private NCreature? _creatureNode;
    private ImaginationCorridorStyleSpec _prevStyle = ImaginationCorridorStyleSpec.StarryNight;
    private ImaginationCorridorStyleSpec _targetStyle = ImaginationCorridorStyleSpec.StarryNight;
    private Texture2D? _prevSkinTexture;
    private bool _morphActive;
    private float _elapsed;
    private float _duration = 0.72f;
    private float _morphProgress = 1.0f;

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

        Texture2D? prevTex = LoadTex(prevStyle.SpineSkinTexPath);
        _prevSkinTexture = prevTex;

        if (instant ||
            waveDurationSeconds <= 0.001f ||
            prevTex == null ||
            string.Equals(prevStyle.StyleId, targetStyle.StyleId, StringComparison.Ordinal))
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

        // Ensure Collage, Picasso, InkWash, Aero, Maximalist & Starry Night theatre halo props are mounted during
        // BOTH entering & exiting morphs so they bloom cleanly from the chest core (entering) or recede cleanly (exiting)!
        bool targetCollage = ImaginationCorridorStyleSpec.IsCollageMotionMode(targetStyle.MotionMode);
        bool prevCollage = ImaginationCorridorStyleSpec.IsCollageMotionMode(prevStyle.MotionMode);
        if (targetCollage || prevCollage)
        {
            NCollageBeastTheatreProps? props = NCollageBeastTheatreProps.SyncOnCreature(
                creatureNode,
                active: targetCollage,
                strength01: targetCollage ? 0.0f : 1.0f);
            props?.SetMorphReveal(targetCollage ? 0.0f : 1.0f);
        }

        bool targetPicasso = ImaginationCorridorStyleSpec.IsPicassoMotionMode(targetStyle.MotionMode);
        bool prevPicasso = ImaginationCorridorStyleSpec.IsPicassoMotionMode(prevStyle.MotionMode);
        if (targetPicasso || prevPicasso)
        {
            NPicassoBeastTheatreProps? pProps = NPicassoBeastTheatreProps.SyncOnCreature(
                creatureNode,
                active: targetPicasso,
                strength01: targetPicasso ? 0.0f : 1.0f);
            pProps?.SetMorphReveal(targetPicasso ? 0.0f : 1.0f);
        }

        bool targetInkWash = ImaginationCorridorStyleSpec.IsInkWashMotionMode(targetStyle.MotionMode);
        bool prevInkWash = ImaginationCorridorStyleSpec.IsInkWashMotionMode(prevStyle.MotionMode);
        if (targetInkWash || prevInkWash)
        {
            NInkWashBeastTheatreProps? iProps = NInkWashBeastTheatreProps.SyncOnCreature(
                creatureNode,
                active: targetInkWash,
                strength01: targetInkWash ? 0.0f : 1.0f);
            iProps?.SetMorphReveal(targetInkWash ? 0.0f : 1.0f);
        }

        bool targetAero = ImaginationCorridorStyleSpec.IsAeroMotionMode(targetStyle.MotionMode);
        bool prevAero = ImaginationCorridorStyleSpec.IsAeroMotionMode(prevStyle.MotionMode);
        if (targetAero || prevAero)
        {
            NAeroBeastTheatreProps? aProps = NAeroBeastTheatreProps.SyncOnCreature(
                creatureNode,
                active: targetAero,
                strength01: targetAero ? 0.0f : 1.0f);
            aProps?.SetMorphReveal(targetAero ? 0.0f : 1.0f);
        }

        bool targetMaximalist = ImaginationCorridorStyleSpec.IsMaximalistMotionMode(targetStyle.MotionMode);
        bool prevMaximalist = ImaginationCorridorStyleSpec.IsMaximalistMotionMode(prevStyle.MotionMode);
        if (targetMaximalist || prevMaximalist)
        {
            NMaximalistBeastTheatreProps? mProps = NMaximalistBeastTheatreProps.SyncOnCreature(
                creatureNode,
                active: targetMaximalist,
                strength01: targetMaximalist ? 0.0f : 1.0f);
            mProps?.SetMorphReveal(targetMaximalist ? 0.0f : 1.0f);
        }

        bool targetAscii = ImaginationCorridorStyleSpec.IsAsciiMotionMode(targetStyle.MotionMode);
        bool prevAscii = ImaginationCorridorStyleSpec.IsAsciiMotionMode(prevStyle.MotionMode);
        if (targetAscii || prevAscii)
        {
            NAsciiBeastTheatreProps? ascProps = NAsciiBeastTheatreProps.SyncOnCreatureNode(
                creatureNode,
                active: targetAscii,
                weight: targetAscii ? 0.0f : 1.0f);
            ascProps?.SetMorphReveal(targetAscii ? 0.0f : 1.0f);
        }

        bool targetRealism = ImaginationCorridorStyleSpec.IsRealismMotionMode(targetStyle.MotionMode);
        bool prevRealism = ImaginationCorridorStyleSpec.IsRealismMotionMode(prevStyle.MotionMode);
        if (targetRealism || prevRealism)
        {
            NRealismBeastTheatreProps? rProps = NRealismBeastTheatreProps.SyncOnCreatureNode(
                creatureNode,
                active: targetRealism,
                weight: targetRealism ? 0.0f : 1.0f);
            rProps?.SetMorphReveal(targetRealism ? 0.0f : 1.0f);
        }

        bool targetStarry = !targetCollage && !targetPicasso && !targetInkWash && !targetAero && !targetMaximalist && !targetAscii && !targetRealism;
        bool prevStarry = !prevCollage && !prevPicasso && !prevInkWash && !prevAero && !prevMaximalist && !prevAscii && !prevRealism;
        if (targetStarry || prevStarry)
        {
            NStarryBeastAuraProps? sProps = NStarryBeastAuraProps.SyncOnCreature(
                creatureNode,
                active: targetStarry,
                strength01: targetStarry ? 0.0f : 1.0f);
            sProps?.SetMorphReveal(targetStarry ? 0.0f : 1.0f);
        }

        NStarryBeastVfx.PlayMorphIgniteBurstVfx(creatureNode, targetStyle);
        ApplyMorphParameters();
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

        if (ResolveWhaleMaterial() is { } mat)
        {
            mat.SetShaderParameter(ParamMorphActive, 0.0f);
            mat.SetShaderParameter(ParamMorphProgress, 1.0f);
            mat.SetShaderParameter(ParamPrevSkinHasTex, 0.0f);
        }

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
        ApplyMorphParameters();
    }

    public void SetDeterministicTime(float? timeSeconds)
    {
        if (ResolveWhaleMaterial() is { } mat)
        {
            mat.SetShaderParameter(ParamTimeSec, timeSeconds ?? -1.0f);
        }

        if (_creatureNode != null && GodotObject.IsInstanceValid(_creatureNode))
        {
            NAsciiBeastTheatreProps.FindOnNode(_creatureNode)?.SetDeterministicTime(timeSeconds);
            NMaximalistBeastTheatreProps.Find(_creatureNode)?.SetDeterministicTime(timeSeconds);
            NRealismBeastTheatreProps.FindOnNode(_creatureNode)?.SetDeterministicTime(timeSeconds);
        }
    }

    public override void _Process(double delta)
    {
        if (!_morphActive)
            return;

        Advance((float)delta);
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

        if (ResolveWhaleMaterial() is { } mat)
        {
            mat.SetShaderParameter(ParamMorphActive, 0.0f);
            mat.SetShaderParameter(ParamMorphProgress, 1.0f);
            mat.SetShaderParameter(ParamPrevSkinHasTex, 0.0f);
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

    private void ApplyMorphParameters()
    {
        if (ResolveWhaleMaterial() is { } mat)
        {
            Vector2 originLocal = ResolveChestOriginLocal();
            mat.SetShaderParameter(ParamMorphActive, _morphActive ? 1.0f : 0.0f);
            mat.SetShaderParameter(ParamMorphProgress, _morphProgress);
            mat.SetShaderParameter(ParamMorphOrigin, originLocal);
            mat.SetShaderParameter(ParamMorphMaxRadius, DefaultMorphMaxRadius);
            if (_prevSkinTexture != null)
            {
                mat.SetShaderParameter(ParamPrevSkinTex, _prevSkinTexture);
                mat.SetShaderParameter(ParamPrevSkinHasTex, 1.0f);
            }
            else
            {
                mat.SetShaderParameter(ParamPrevSkinHasTex, 0.0f);
            }

            mat.SetShaderParameter(ParamPrevMotionMode, _prevStyle.MotionMode);
            mat.SetShaderParameter(ParamPrevStyleTint, ImaginationCorridorStyleSpec.ColorToVec3(_prevStyle.MonsterStyleTint));
            mat.SetShaderParameter(ParamPrevFlowSpeed, Math.Clamp(_prevStyle.MonsterFlowSpeed, 0.05f, 4.0f));
            mat.SetShaderParameter(ParamMorphCrestColor, ImaginationCorridorStyleSpec.ColorToVec3(_targetStyle.WaveCrestColor));
            mat.SetShaderParameter(ParamMorphGlowColor, ImaginationCorridorStyleSpec.ColorToVec3(_targetStyle.WaveGlowColor));
        }

        // Sync behind-body Collage & Picasso theatre props inside-out bloom/peel with the body morph progress!
        if (_creatureNode != null && GodotObject.IsInstanceValid(_creatureNode))
        {
            NCollageBeastTheatreProps? props = _creatureNode.GetNodeOrNull<NCollageBeastTheatreProps>(
                NCollageBeastTheatreProps.NodeName);
            if (props != null && GodotObject.IsInstanceValid(props))
            {
                if (ImaginationCorridorStyleSpec.IsCollageMotionMode(_targetStyle.MotionMode))
                {
                    float reveal = Mathf.SmoothStep(0.14f, 0.92f, _morphProgress);
                    props.SetMorphReveal(reveal);
                }
                else if (ImaginationCorridorStyleSpec.IsCollageMotionMode(_prevStyle.MotionMode))
                {
                    float reveal = 1.0f - Mathf.SmoothStep(0.06f, 0.72f, _morphProgress);
                    props.SetMorphReveal(reveal);
                }
            }

            NPicassoBeastTheatreProps? pProps = _creatureNode.GetNodeOrNull<NPicassoBeastTheatreProps>(
                NPicassoBeastTheatreProps.NodeName);
            if (pProps != null && GodotObject.IsInstanceValid(pProps))
            {
                if (ImaginationCorridorStyleSpec.IsPicassoMotionMode(_targetStyle.MotionMode))
                {
                    float reveal = Mathf.SmoothStep(0.14f, 0.92f, _morphProgress);
                    pProps.SetMorphReveal(reveal);
                }
                else if (ImaginationCorridorStyleSpec.IsPicassoMotionMode(_prevStyle.MotionMode))
                {
                    float reveal = 1.0f - Mathf.SmoothStep(0.06f, 0.72f, _morphProgress);
                    pProps.SetMorphReveal(reveal);
                }
            }

            NInkWashBeastTheatreProps? iProps = _creatureNode.GetNodeOrNull<NInkWashBeastTheatreProps>(
                NInkWashBeastTheatreProps.NodeName);
            if (iProps != null && GodotObject.IsInstanceValid(iProps))
            {
                if (ImaginationCorridorStyleSpec.IsInkWashMotionMode(_targetStyle.MotionMode))
                {
                    float reveal = Mathf.SmoothStep(0.14f, 0.92f, _morphProgress);
                    iProps.SetMorphReveal(reveal);
                }
                else if (ImaginationCorridorStyleSpec.IsInkWashMotionMode(_prevStyle.MotionMode))
                {
                    float reveal = 1.0f - Mathf.SmoothStep(0.06f, 0.72f, _morphProgress);
                    iProps.SetMorphReveal(reveal);
                }
            }

            NAeroBeastTheatreProps? aProps = NAeroBeastTheatreProps.Find(_creatureNode);
            if (aProps != null && GodotObject.IsInstanceValid(aProps))
            {
                if (ImaginationCorridorStyleSpec.IsAeroMotionMode(_targetStyle.MotionMode))
                {
                    float reveal = Mathf.SmoothStep(0.14f, 0.92f, _morphProgress);
                    aProps.SetMorphReveal(reveal);
                }
                else if (ImaginationCorridorStyleSpec.IsAeroMotionMode(_prevStyle.MotionMode))
                {
                    float reveal = 1.0f - Mathf.SmoothStep(0.06f, 0.72f, _morphProgress);
                    aProps.SetMorphReveal(reveal);
                }
            }

            NMaximalistBeastTheatreProps? mProps = NMaximalistBeastTheatreProps.Find(_creatureNode);
            if (mProps != null && GodotObject.IsInstanceValid(mProps))
            {
                if (ImaginationCorridorStyleSpec.IsMaximalistMotionMode(_targetStyle.MotionMode))
                {
                    float reveal = Godot.Mathf.SmoothStep(0.14f, 0.92f, _morphProgress);
                    mProps.SetMorphReveal(reveal);
                }
                else if (ImaginationCorridorStyleSpec.IsMaximalistMotionMode(_prevStyle.MotionMode))
                {
                    float reveal = 1.0f - Godot.Mathf.SmoothStep(0.06f, 0.72f, _morphProgress);
                    mProps.SetMorphReveal(reveal);
                }
            }

            NAsciiBeastTheatreProps? ascProps = NAsciiBeastTheatreProps.FindOnNode(_creatureNode);
            if (ascProps != null && GodotObject.IsInstanceValid(ascProps))
            {
                if (ImaginationCorridorStyleSpec.IsAsciiMotionMode(_targetStyle.MotionMode))
                {
                    float reveal = Godot.Mathf.SmoothStep(0.14f, 0.92f, _morphProgress);
                    ascProps.SetMorphReveal(reveal);
                }
                else if (ImaginationCorridorStyleSpec.IsAsciiMotionMode(_prevStyle.MotionMode))
                {
                    float reveal = 1.0f - Godot.Mathf.SmoothStep(0.06f, 0.72f, _morphProgress);
                    ascProps.SetMorphReveal(reveal);
                }
            }

            NRealismBeastTheatreProps? rProps = NRealismBeastTheatreProps.FindOnNode(_creatureNode);
            if (rProps != null && GodotObject.IsInstanceValid(rProps))
            {
                if (ImaginationCorridorStyleSpec.IsRealismMotionMode(_targetStyle.MotionMode))
                {
                    float reveal = Godot.Mathf.SmoothStep(0.14f, 0.92f, _morphProgress);
                    rProps.SetMorphReveal(reveal);
                }
                else if (ImaginationCorridorStyleSpec.IsRealismMotionMode(_prevStyle.MotionMode))
                {
                    float reveal = 1.0f - Godot.Mathf.SmoothStep(0.06f, 0.72f, _morphProgress);
                    rProps.SetMorphReveal(reveal);
                }
            }

            NStarryBeastAuraProps? sProps = _creatureNode.GetNodeOrNull<NStarryBeastAuraProps>(
                NStarryBeastAuraProps.NodeName);
            if (sProps != null && GodotObject.IsInstanceValid(sProps))
            {
                bool targetStarry = !ImaginationCorridorStyleSpec.IsCollageMotionMode(_targetStyle.MotionMode) &&
                                    !ImaginationCorridorStyleSpec.IsPicassoMotionMode(_targetStyle.MotionMode) &&
                                    !ImaginationCorridorStyleSpec.IsInkWashMotionMode(_targetStyle.MotionMode) &&
                                    !ImaginationCorridorStyleSpec.IsAeroMotionMode(_targetStyle.MotionMode) &&
                                    !ImaginationCorridorStyleSpec.IsMaximalistMotionMode(_targetStyle.MotionMode) &&
                                    !ImaginationCorridorStyleSpec.IsAsciiMotionMode(_targetStyle.MotionMode) &&
                                    !ImaginationCorridorStyleSpec.IsRealismMotionMode(_targetStyle.MotionMode);
                bool prevStarry = !ImaginationCorridorStyleSpec.IsCollageMotionMode(_prevStyle.MotionMode) &&
                                  !ImaginationCorridorStyleSpec.IsPicassoMotionMode(_prevStyle.MotionMode) &&
                                  !ImaginationCorridorStyleSpec.IsInkWashMotionMode(_prevStyle.MotionMode) &&
                                  !ImaginationCorridorStyleSpec.IsAeroMotionMode(_prevStyle.MotionMode) &&
                                  !ImaginationCorridorStyleSpec.IsMaximalistMotionMode(_prevStyle.MotionMode) &&
                                  !ImaginationCorridorStyleSpec.IsAsciiMotionMode(_prevStyle.MotionMode) &&
                                  !ImaginationCorridorStyleSpec.IsRealismMotionMode(_prevStyle.MotionMode);
                if (targetStarry)
                {
                    float reveal = Mathf.SmoothStep(0.14f, 0.92f, _morphProgress);
                    sProps.SetMorphReveal(reveal);
                }
                else if (prevStarry)
                {
                    float reveal = 1.0f - Mathf.SmoothStep(0.06f, 0.72f, _morphProgress);
                    sProps.SetMorphReveal(reveal);
                }
            }
        }
    }

    private ShaderMaterial? ResolveWhaleMaterial()
    {
        if (_creatureNode == null || !GodotObject.IsInstanceValid(_creatureNode))
            return null;

        if (_creatureNode.Visuals?.SpineBody is { } spineBody &&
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
