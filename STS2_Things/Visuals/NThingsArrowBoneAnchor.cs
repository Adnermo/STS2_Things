using System;
using Godot;
using MegaCrit.Sts2.Core.Bindings.MegaSpine;
using MegaCrit.Sts2.Core.Helpers;

namespace STS2_Things.Visuals;

/// <summary>
/// Read-only <see cref="Node2D"/> follower that keeps impaled Fool arrows anchored to either an animated
/// Spine bone (mounted as a sibling of <c>Visuals</c> so <c>ArrowBg</c> renders strictly behind all
/// <c>SpineMesh2D</c> children and in front of <c>ContactShadow</c>) or a dynamic world-position provider
/// (such as procedural shader bosses like <see cref="NSunAndMoonBossBackground"/>).
/// </summary>
[GlobalClass]
public partial class NThingsArrowBoneAnchor : Node2D
{
    private Node2D? _spineNode;
    private MegaSprite? _megaSprite;
    private string _boneName = string.Empty;
    private Vector2 _localOffset;
    private float _initialBoneAngle;
    private bool _matchBoneRotationDirectly;
    private Func<Vector2?>? _dynamicGlobalPositionProvider;

    /// <summary>
    /// Creates a bone-tracking anchor mounted directly on <paramref name="hostParent"/> (typically
    /// <c>NCreatureVisuals</c>) at <paramref name="insertIndex"/> so tree draw order cleanly sandwiches
    /// the creature's body between the back and front arrow halves.
    /// </summary>
    public static NThingsArrowBoneAnchor? CreateOnParent(
        Node hostParent,
        int insertIndex,
        Node2D spineNode,
        MegaSprite megaSprite,
        string boneName,
        Vector2 initialGlobalPos,
        bool isBackAnchor,
        bool matchBoneRotationDirectly = false)
    {
        if (!GodotObject.IsInstanceValid(hostParent) || !hostParent.IsInsideTree() ||
            !GodotObject.IsInstanceValid(spineNode) || !spineNode.IsInsideTree() ||
            !GodotObject.IsInstanceValid(megaSprite.BoundObject))
        {
            return null;
        }

        Transform2D? initialBoneOpt = megaSprite.GetGlobalBoneTransform(boneName);
        if (!initialBoneOpt.HasValue)
        {
            return null;
        }

        Transform2D initialBone = initialBoneOpt.Value;
        var anchor = new NThingsArrowBoneAnchor
        {
            Name = isBackAnchor ? "ThingsArrowBoneBackAnchor" : "ThingsArrowBoneFrontAnchor",
            ShowBehindParent = false,
            ProcessPriority = 50,
            _spineNode = spineNode,
            _megaSprite = megaSprite,
            _boneName = boneName,
            _localOffset = initialBone.AffineInverse() * initialGlobalPos,
            _initialBoneAngle = initialBone.X.Angle(),
            _matchBoneRotationDirectly = matchBoneRotationDirectly,
        };

        hostParent.AddChildSafely(anchor);
        MoveChildSafely(hostParent, anchor, insertIndex);

        anchor.SyncNow();
        return anchor;
    }

    /// <summary>
    /// Creates a dynamic anchor mounted on <paramref name="hostParent"/> at <paramref name="insertIndex"/>
    /// whose world position is driven by <paramref name="globalPositionProvider"/> each frame.
    /// </summary>
    public static NThingsArrowBoneAnchor? CreateDynamic(
        Node hostParent,
        int insertIndex,
        Func<Vector2?> globalPositionProvider,
        bool isBackAnchor)
    {
        if (!GodotObject.IsInstanceValid(hostParent) || !hostParent.IsInsideTree())
            return null;

        if (!globalPositionProvider().HasValue)
            return null;

        var anchor = new NThingsArrowBoneAnchor
        {
            Name = isBackAnchor ? "ThingsArrowDynamicBackAnchor" : "ThingsArrowDynamicFrontAnchor",
            ShowBehindParent = false,
            ProcessPriority = 50,
            _dynamicGlobalPositionProvider = globalPositionProvider,
        };

        hostParent.AddChildSafely(anchor);
        MoveChildSafely(hostParent, anchor, insertIndex);

        anchor.SyncNow();
        return anchor;
    }

    private static void MoveChildSafely(Node hostParent, Node child, int insertIndex)
    {
        if (insertIndex < 0)
            return;

        if (child.GetParent() == hostParent)
        {
            int clamped = Math.Clamp(insertIndex, 0, Math.Max(0, hostParent.GetChildCount() - 1));
            hostParent.MoveChild(child, clamped);
            return;
        }

        Callable.From(() =>
        {
            if (!GodotObject.IsInstanceValid(hostParent) || !GodotObject.IsInstanceValid(child))
                return;
            if (child.GetParent() != hostParent)
                return;
            int clamped = Math.Clamp(insertIndex, 0, Math.Max(0, hostParent.GetChildCount() - 1));
            hostParent.MoveChild(child, clamped);
        }).CallDeferred();
    }

    /// <summary>
    /// Backwards-compatible factory that mounts the anchor as a sibling of <paramref name="spineNode"/>
    /// rather than inside it (avoiding the <c>SpineMesh2D</c> <c>show_behind_parent</c> draw-order trap).
    /// </summary>
    public static NThingsArrowBoneAnchor? Create(
        Node2D spineNode,
        MegaSprite megaSprite,
        string boneName,
        Vector2 initialGlobalPos,
        bool showBehindParent)
    {
        Node? parent = GodotObject.IsInstanceValid(spineNode) ? spineNode.GetParent() : null;
        if (parent == null || !GodotObject.IsInstanceValid(parent) || !parent.IsInsideTree())
            return null;

        int insertIndex = showBehindParent ? spineNode.GetIndex() : -1;
        return CreateOnParent(
            parent,
            insertIndex,
            spineNode,
            megaSprite,
            boneName,
            initialGlobalPos,
            isBackAnchor: showBehindParent);
    }

    public void SyncNow()
    {
        if (_dynamicGlobalPositionProvider != null)
        {
            Vector2? pos = _dynamicGlobalPositionProvider();
            if (pos.HasValue)
            {
                GlobalPosition = pos.Value;
                GlobalRotation = 0f;
            }
            return;
        }

        if (_spineNode == null || !GodotObject.IsInstanceValid(_spineNode) || !_spineNode.IsInsideTree())
            return;
        if (_megaSprite == null || !GodotObject.IsInstanceValid(_megaSprite.BoundObject))
            return;

        Transform2D? curBone = _megaSprite.GetGlobalBoneTransform(_boneName);
        if (!curBone.HasValue)
            return;

        GlobalPosition = curBone.Value * _localOffset;
        GlobalRotation = _matchBoneRotationDirectly
            ? curBone.Value.X.Angle()
            : Mathf.AngleDifference(_initialBoneAngle, curBone.Value.X.Angle());
    }

    public override void _Process(double delta)
    {
        SyncNow();
    }

    public override void _ExitTree()
    {
        _dynamicGlobalPositionProvider = null;
        _megaSprite = null;
        _spineNode = null;
        base._ExitTree();
    }
}
