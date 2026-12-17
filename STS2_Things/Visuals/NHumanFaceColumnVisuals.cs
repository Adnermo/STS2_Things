using Godot;
using MegaCrit.Sts2.Core.Bindings.MegaSpine;
using MegaCrit.Sts2.Core.Entities.Creatures;
using MegaCrit.Sts2.Core.Helpers;
using MegaCrit.Sts2.Core.Nodes.Combat;
using STS2_Things.Monsters;
using static STS2_Things.Platform.Sts2VersionSeam;

namespace STS2_Things.Visuals;

/// <summary>Native Spine cylinder turns, column fall motion and unobstructed side UI.</summary>
[GlobalClass]
public partial class NHumanFaceColumnVisuals : NCreatureVisuals
{
    private NCreature? _host;
    private Node2D? _sprite;
    private Node2D? _shadow;
    private Control? _uiBounds;
    private Control? _intents;
    private NCreatureStateDisplay? _stateDisplay;
    private Control? _nameplate;
    private readonly List<Node2D> _reserveSprites = [];
    private readonly List<int> _reserveSettleFrames = [];
    private Tween? _dropTween;
    private Vector2? _motionTarget;
    private string _rotation = "";
    private (string Clip, float Time)? _incomingPose;
    private IReadOnlyList<(string Clip, float Time)?>? _reserveStartPoses;
    private bool _entryStarted;
    private bool _initialAppearanceNormalized;
    private bool _compendiumDead;
    private float _rotationSpeed = 1;
    private float _appliedRotationSpeed = float.NaN;
    private int _lastReserveLevel = -1;
    private const float RotationDuration = 12f;

    public void SetCompendiumAnimState(string id)
    {
        if (id == "die")
        {
            _compendiumDead = true;
            _rotation = "";
            _appliedRotationSpeed = 0f;
            var state = SpineBody?.TryGetAnimationState();
            if (state != null)
            {
                using (TrackEntryScope(state.GetCurrent(1), out var t1))
                    t1?.SetTimeScale(0f);
            }
        }
        else
        {
            _compendiumDead = false;
            _appliedRotationSpeed = float.NaN;
            if (_sprite != null)
                _sprite.Modulate = Colors.White;
        }
    }

    public override void _Ready()
    {
        base._Ready();
        ProcessPriority = 30;
        _sprite = GetNode<Node2D>("Visuals");
        _shadow = GetNode<Node2D>("ContactShadow");
        Callable.From(NormalizeColumnAppearance).CallDeferred();
    }

    public override void _Process(double delta)
    {
        base._Process(delta);
        FindHost();
        if (_host?.Entity.Monster is not ThingsHumanFaceColumn column || _sprite == null) return;
        if (!_initialAppearanceNormalized || !Mathf.IsEqualApprox(DefaultScale, 1f) || !Scale.IsEqualApprox(Vector2.One))
            NormalizeColumnAppearance();
        // The upper disc covers the lower disc's top plane at the contact seam.
        _host.ZIndex = Math.Clamp(column.Level, 0, 2);
        bool deadOrCompendiumDie = !_host.Entity.IsAlive || _compendiumDead;
        if (_shadow != null) _shadow.Visible = column.Level == 0 && !deadOrCompendiumDie;
        if (deadOrCompendiumDie)
        {
            ClearReserves();
            // Track 1 controls rotation; parent modulation fades every track,
            // including stone fragments, after the authored shatter motion.
            MegaAnimationState? deathState = SpineBody?.TryGetAnimationState();
            using (TrackEntryScope(deathState?.GetCurrent(0), out MegaTrackEntry? death))
                if (death?.GetAnimationName() == "die")
                    _sprite.Modulate = new Color(1, 1, 1, 1 - Mathf.SmoothStep(.55f, 1.05f, death.GetTrackTime()));
            return;
        }

        string rotation = column.Level == 1 ? "rotate_ccw" : "rotate_cw";
        var state = SpineBody?.TryGetAnimationState();
        if (state != null && rotation != _rotation)
        {
            float phase = column.Level > 0 ? 4f : 0f;
            using (TrackEntryScope(state.GetCurrent(1), out MegaTrackEntry? previous))
                if (previous != null) phase = ReversePhase(previous.GetTrackTime());
            if (_incomingPose is { } incoming)
                phase = incoming.Clip == rotation ? incoming.Time % RotationDuration : ReversePhase(incoming.Time);
            state.SetAnimation(rotation, true, 1);
            using (TrackEntryScope(state.GetCurrent(1), out MegaTrackEntry? next))
            {
                next?.SetTrackTime(phase);
                next?.SetMixDuration(.22f);
            }
            _rotation = rotation;
            _incomingPose = null;
            _appliedRotationSpeed = float.NaN;
        }
        _rotationSpeed = Mathf.MoveToward(_rotationSpeed, column.IsDizzy ? .12f : 1,
            (float)delta * 2.4f);
        if (state != null && !Mathf.IsEqualApprox(_rotationSpeed, _appliedRotationSpeed))
        {
            using (TrackEntryScope(state.GetCurrent(1), out MegaTrackEntry? track))
            {
                if (track != null)
                {
                    track.SetTimeScale(_rotationSpeed);
                    _appliedRotationSpeed = _rotationSpeed;
                }
            }
        }
        UpdateReserves(column);

        UpdateSideUi();
    }

    private void UpdateSideUi()
    {
        if (_host == null) return;
        if (_uiBounds == null)
        {
            _stateDisplay = _host.GetNode<NCreatureStateDisplay>("%HealthBar");
            _nameplate = _stateDisplay.GetNode<Control>("%NameplateContainer");
            // Native encounters can scale each copy of a monster differently.
            // Share the creature's coordinate space with Intents so these UI
            // rows stay aligned, independent of the stone's visual scale.
            _uiBounds = new Control
            {
                Name = "ColumnUiBounds",
                Position = new Vector2(-426, -ThingsHumanFaceColumn.LayerSpacing * .5f - 22),
                Size = new Vector2(184, 74),
                MouseFilter = Control.MouseFilterEnum.Ignore,
            };
            _host.AddChild(_uiBounds);
            // Preserve the state display's native show/hide tween on its root.
            foreach (var child in _stateDisplay.GetChildren().OfType<Control>())
                child.Position += Vector2.Up * (ThingsHumanFaceColumn.LayerSpacing * .5f + 9);
            _stateDisplay.SetCreatureBounds(_uiBounds);
            _stateDisplay.ZAsRelative = true;
            _stateDisplay.ZIndex = 2;
            _intents = _host.IntentContainer;
            _intents.ZAsRelative = true;
            _intents.ZIndex = 2;
            _intents.Resized += AlignIntents;
        }

        // UpdateBounds can restore the native layout after initialization.
        // Only reapply when displaced; repeatedly refreshing the health bar
        // would interfere with its damage/block animations.
        if (_stateDisplay != null && _nameplate != null &&
            (!Mathf.IsEqualApprox(_nameplate.GlobalPosition.X, _uiBounds.GlobalPosition.X) ||
             !Mathf.IsEqualApprox(_nameplate.Size.X, _uiBounds.Size.X)))
            _stateDisplay.SetCreatureBounds(_uiBounds);
        AlignIntents();
    }

    private void AlignIntents()
    {
        if (!GodotObject.IsInstanceValid(this) || !IsInsideTree()) return;
        if (_intents == null || !GodotObject.IsInstanceValid(_intents) || _uiBounds == null || !GodotObject.IsInstanceValid(_uiBounds)) return;
        var center = new Vector2(_uiBounds.Position.X + _uiBounds.Size.X * .5f,
            -ThingsHumanFaceColumn.LayerSpacing * .5f - 55);
        // Native UpdateBounds runs before the first 64px intent expands the
        // initially 40px HBox. Recenter using its settled size, including after
        // replacement/stun, without changing NIntent's own bob or fade.
        Vector2 desiredPos = center - _intents.Size * .5f;
        if (!_intents.Position.IsEqualApprox(desiredPos))
            _intents.Position = desiredPos;
    }

    private void FindHost()
    {
        if (_host != null) return;
        for (Node? node = GetParent(); node != null; node = node.GetParent())
            if (node is NCreature creature) { _host = creature; break; }
    }

    private void NormalizeColumnAppearance()
    {
        if (!GodotObject.IsInstanceValid(this) || !IsInsideTree()) return;
        FindHost();
        if (_host == null || !GodotObject.IsInstanceValid(_host) || _host.Entity?.Monster is not ThingsHumanFaceColumn) return;
        bool firstPass = !_initialAppearanceNormalized;
        _initialAppearanceNormalized = true;
        if (SpineBody?.BoundObject is GodotObject spineBound &&
            GodotObject.IsInstanceValid(spineBound) &&
            SpineBody.GetNormalMaterial() is ShaderMaterial normalMat &&
            GodotObject.IsInstanceValid(normalMat) &&
            (firstPass || normalMat.Shader?.ResourcePath?.Contains("hsv", StringComparison.OrdinalIgnoreCase) == true) &&
            normalMat.Shader?.ResourcePath?.Contains("liquid_overlay", StringComparison.OrdinalIgnoreCase) != true)
        {
            // HumanFaceColumnScaleAndHueGuardPatch prevents hsv.tres from ever being attached
            // during duplicate-monster randomization. If an external mod still attaches an HSV
            // material, neutralize its hue parameter in place rather than passing null to
            // spine-godot's C++ set_normal_material binding.
            normalMat.SetShaderParameter("h", 0f);
        }
        if (firstPass || !Mathf.IsEqualApprox(DefaultScale, 1f) || !Scale.IsEqualApprox(Vector2.One))
        {
            _host.SetScaleAndHue(1f, 0f);
            if (_uiBounds != null)
                _stateDisplay?.SetCreatureBounds(_uiBounds);
            AlignIntents();
        }
    }

    private void UpdateReserves(ThingsHumanFaceColumn column)
    {
        int count = column.IsTopVisible ? column.ReserveLayers : 0;
        bool countChanged = _reserveSprites.Count != count;
        while (_reserveSprites.Count > count)
        {
            int lastIdx = _reserveSprites.Count - 1;
            var last = _reserveSprites[lastIdx];
            if (GodotObject.IsInstanceValid(last))
            {
                last.Visible = false;
                last.ProcessMode = ProcessModeEnum.Disabled;
                last.QueueFree();
            }
            _reserveSprites.RemoveAt(lastIdx);
            _reserveSettleFrames.RemoveAt(lastIdx);
        }
        while (_reserveSprites.Count < count && _sprite != null)
        {
            int i = _reserveSprites.Count;
            Node2D? copy = CreateFreshReserveSprite();
            if (copy == null)
                break;
            copy.Name = "ReserveDisc" + i;
            copy.Position = Vector2.Up * ThingsHumanFaceColumn.LayerSpacing * (i + 1);
            copy.Modulate = ReserveTint(i);
            copy.ZAsRelative = true;
            copy.ZIndex = 1;
            copy.ProcessMode = ProcessModeEnum.Inherit;
            AddChild(copy);
            // Register immediately after attaching to the scene tree so a throwing Spine call
            // below can never leave an untracked orphan ReserveDisc child on subsequent frames.
            _reserveSprites.Add(copy);
            _reserveSettleFrames.Add(2);
            using Variant stateValue = copy.Call("get_animation_state");
            GodotObject? rawState = stateValue.VariantType == Variant.Type.Object ? stateValue.AsGodotObject() : null;
            if (rawState != null)
            {
                string name = (i + column.Level + 1) % 2 == 1 ? "rotate_ccw" : "rotate_cw";
                using Variant ignored = rawState.Call("set_animation", name, true, 1);
                if (_reserveStartPoses != null && i < _reserveStartPoses.Count && _reserveStartPoses[i] is { } pose)
                {
                    using Variant trackValue = rawState.Call("get_current", 1);
                    if (trackValue.VariantType == Variant.Type.Object && trackValue.AsGodotObject() != null)
                    {
                        using (TrackEntryScope(new MegaTrackEntry(trackValue), out MegaTrackEntry? entry))
                        {
                            entry?.SetTrackTime(pose.Clip == name ? pose.Time % RotationDuration : ReversePhase(pose.Time));
                            entry?.SetMixDuration(0);
                        }
                    }
                }
            }
            using Variant updateIgnored = copy.Call("update_skeleton", 0f);
        }

        if (_reserveSprites.Count == 0)
        {
            _lastReserveLevel = column.Level;
            return;
        }

        if (countChanged || _lastReserveLevel != column.Level)
        {
            _lastReserveLevel = column.Level;
            if (countChanged)
            {
                // Keep all reserve discs at relative ZIndex = 1 in ascending child order
                // so upper discs cover lower discs without inflating effective Z past -7.
                int lastChildIdx = GetChildCount() - 1;
                if (lastChildIdx >= 0)
                {
                    for (int i = 0; i < _reserveSprites.Count; i++)
                    {
                        Node2D reserve = _reserveSprites[i];
                        if (GodotObject.IsInstanceValid(reserve) && reserve.GetParent() == this)
                            MoveChild(reserve, lastChildIdx);
                    }
                }
            }
            for (int i = 0; i < _reserveSprites.Count; i++)
            {
                if (_reserveSettleFrames[i] == 0 && GodotObject.IsInstanceValid(_reserveSprites[i]))
                {
                    _reserveSprites[i].ProcessMode = ProcessModeEnum.Inherit;
                    _reserveSettleFrames[i] = 2;
                }
            }
        }

        // Disable per-frame Spine ticking on static reserve discs once their initial pose has settled.
        for (int i = 0; i < _reserveSprites.Count; i++)
        {
            if (_reserveSettleFrames[i] > 0)
            {
                _reserveSettleFrames[i]--;
                if (_reserveSettleFrames[i] == 0 && GodotObject.IsInstanceValid(_reserveSprites[i]))
                    _reserveSprites[i].ProcessMode = ProcessModeEnum.Disabled;
            }
        }
    }

    private Node2D? CreateFreshReserveSprite()
    {
        if (_sprite == null || !GodotObject.IsInstanceValid(_sprite))
            return null;

        // Instantiate a fresh native SpineSprite sharing the read-only SpineSkeletonDataResource
        // rather than calling _sprite.Duplicate(), which clones internal SpineMesh2D children and
        // breaks spine-godot native ownership on Android / STS2Mobile when freed or re-spawned.
        if (!ClassDB.ClassExists("SpineSprite"))
            return null;

        using Variant skelData = _sprite.Get("skeleton_data_res");
        if (skelData.VariantType != Variant.Type.Object || skelData.AsGodotObject() == null)
            return null;

        using Variant created = ClassDB.Instantiate("SpineSprite");
        if (created.VariantType != Variant.Type.Object || created.AsGodotObject() is not Node2D fresh)
            return null;

        using Variant ignored = fresh.Call("set_skeleton_data_res", skelData);
        fresh.Scale = _sprite.Scale;
        fresh.Visible = _sprite.Visible;
        return fresh;
    }

    private static Color ReserveTint(int index)
    {
        // These are solid stone reserves. Darken RGB, never their opacity.
        float shade = Math.Max(.35f, .76f - .13f * index);
        return new Color(shade * .94f, shade, shade * .96f, 1);
    }

    private void ClearReserves()
    {
        foreach (var node in _reserveSprites)
        {
            if (!GodotObject.IsInstanceValid(node))
                continue;
            node.Visible = false;
            node.ProcessMode = ProcessModeEnum.Disabled;
            node.QueueFree();
        }
        _reserveSprites.Clear();
        _reserveSettleFrames.Clear();
    }

    private static float ReversePhase(float time)
    {
        time = (time % RotationDuration + RotationDuration) % RotationDuration;
        float local = time % 4f;
        float turn = MathF.Floor(time / 4f) + Mathf.SmoothStep(1.1f, 2.75f, local);
        float reversed = (3 - turn) % 3;
        float whole = MathF.Floor(reversed), fraction = reversed - whole;
        if (fraction < .0001f) return whole * 4 + .55f;
        float low = 0, high = 1;
        for (int i = 0; i < 18; i++)
        {
            float middle = (low + high) * .5f;
            if (middle * middle * (3 - 2 * middle) < fraction) low = middle;
            else high = middle;
        }
        return whole * 4 + 1.1f + (low + high) * .825f;
    }

    public static (string Clip, float Time)? IncomingPose(Creature? top, int reserveIndex = 0)
    {
        if (top?.GetCreatureNode()?.Visuals is not NHumanFaceColumnVisuals visuals || visuals._reserveSprites.Count <= reserveIndex)
            return null;
        var reserve = visuals._reserveSprites[reserveIndex];
        if (!GodotObject.IsInstanceValid(reserve))
            return null;
        using Variant stateValue = reserve.Call("get_animation_state");
        GodotObject? rawState = stateValue.VariantType == Variant.Type.Object ? stateValue.AsGodotObject() : null;
        if (rawState == null)
            return null;
        using Variant trackValue = rawState.Call("get_current", 1);
        if (trackValue.VariantType != Variant.Type.Object || trackValue.AsGodotObject() == null)
            return null;
        // Read through the shared wrapper to keep both supported APIs aligned.
        using (TrackEntryScope(new MegaTrackEntry(trackValue), out MegaTrackEntry? entry))
            return entry == null ? null : (entry.GetAnimationName(), entry.GetTrackTime());
    }

    public static void Drop(Creature creature, int levels)
    {
        if (creature.GetCreatureNode()?.Visuals is NHumanFaceColumnVisuals visuals)
            visuals.AnimateDrop(levels, entering: false);
    }

    public static void RestoreReservePoses(Creature? top, IReadOnlyList<(string Clip, float Time)?> poses)
    {
        if (top?.GetCreatureNode()?.Visuals is NHumanFaceColumnVisuals visuals)
        {
            visuals.ClearReserves();
            visuals._reserveStartPoses = poses;
        }
    }

    public static void DropIn(Creature creature, (string Clip, float Time)? incomingPose = null, int levels = 1, int reserveIndex = 0)
    {
        if (creature.GetCreatureNode()?.Visuals is NHumanFaceColumnVisuals visuals)
        {
            visuals._incomingPose = incomingPose;
            visuals._rotation = "";
            visuals.AnimateDrop(levels, entering: true, reserveIndex);
        }
    }

    private void AnimateDrop(int levels, bool entering, int reserveIndex = 0)
    {
        FindHost();
        if (_host == null) return;
        if (entering && _entryStarted) return;
        if (entering) _entryStarted = true;
        _dropTween?.Kill();
        float distance = levels * ThingsHumanFaceColumn.LayerSpacing;
        Vector2 target;
        if (entering)
        {
            target = _host.Position;
            _host.Position -= Vector2.Down * distance;
        }
        else target = (_motionTarget ?? _host.Position) + Vector2.Down * distance;
        _motionTarget = target;
        _dropTween = CreateTween();
        _dropTween.TweenProperty(_host, "position", target, .32 * Math.Sqrt(levels)).SetTrans(Tween.TransitionType.Quad).SetEase(Tween.EaseType.In);
        if (entering && _sprite != null)
        {
            _sprite.Modulate = ReserveTint(reserveIndex);
            _dropTween.Parallel().TweenProperty(_sprite, "modulate", Colors.White, .32 * Math.Sqrt(levels));
        }
        _dropTween.TweenProperty(_host, "position", target + Vector2.Right * 3, .10).SetTrans(Tween.TransitionType.Quad).SetEase(Tween.EaseType.Out);
        _dropTween.TweenProperty(_host, "position", target, .13).SetTrans(Tween.TransitionType.Sine).SetEase(Tween.EaseType.Out);
    }

    public override void _ExitTree()
    {
        if (GodotObject.IsInstanceValid(_intents)) _intents!.Resized -= AlignIntents;
        _dropTween?.Kill();
        _reserveSprites.Clear();
        _reserveSettleFrames.Clear();
        base._ExitTree();
    }
}
