using System;
using Godot;
using MegaCrit.Sts2.Core.Bindings.MegaSpine;
using MegaCrit.Sts2.Core.Helpers;
using MegaCrit.Sts2.Core.Logging;

namespace STS2_Things.Visuals;

public enum ThingsChristmasHatVariant
{
    ClassicLeft = 0,
    ClassicRight = 1,
    PerkyTall = 2,
}

/// <summary>
/// Per-hat attachment specification in intuitive upright creature-visual pixel space (+X right, -Y up).
/// </summary>
public readonly record struct ThingsChristmasHatSpec(
    string BoneName,
    float VisualOffsetX,
    float VisualOffsetY,
    float HatWidthPx,
    float BaseTiltDeg = 0f,
    ThingsChristmasHatVariant Variant = ThingsChristmasHatVariant.ClassicLeft,
    float RotationFollow = 0.85f,
    float MaxBoneRotDeg = 42f,
    bool BehindVisuals = false,
    int ZOffset = 0,
    string? FallbackBoneName = null);

/// <summary>
/// Dynamic world-space pose emitted each frame by procedural/background bosses (such as Sun &amp; Moon).
/// </summary>
public readonly record struct ThingsChristmasHatDynamicPose(
    Vector2 GlobalPosition,
    float GlobalRotationRad,
    float HatWidthPx,
    bool Visible,
    Color? Modulate = null);

/// <summary>
/// Articulated 2-piece Slay the Spire 2 matte dry-gouache Santa hat with zero-frame-lag Spine bone
/// lockstep tracking and real <c>r x F</c> spring-pendulum pom-pom inertia.
/// Strictly client-side seasonal visual ornament (Dec 25 – Dec 26): zero gameplay, RNG, or network impact.
/// </summary>
[GlobalClass]
public partial class NThingsChristmasHat : Node2D
{
    private readonly record struct VariantAssetSpec(
        string BasePath,
        string TailPath,
        float BrimWidth,
        Vector2 BaseOffset,
        Vector2 TailPivotFromBrim,
        Vector2 TailOffset,
        Vector2 TailComDirLocal);

    private static readonly VariantAssetSpec[] VariantAssets =
    [
        // ClassicLeft (meta from tools/ChristmasHatArt/build_christmas_hats.py)
        new VariantAssetSpec(
            BasePath: "res://images/vfx/christmas_hat/santa_hat_left_base.png",
            TailPath: "res://images/vfx/christmas_hat/santa_hat_left_tail.png",
            BrimWidth: 200f,
            BaseOffset: new Vector2(-154f, -146f),
            TailPivotFromBrim: new Vector2(-64f, -100f),
            TailOffset: new Vector2(-97f, -35f),
            TailComDirLocal: new Vector2(-0.76f, 0.65f)),
        // ClassicRight
        new VariantAssetSpec(
            BasePath: "res://images/vfx/christmas_hat/santa_hat_right_base.png",
            TailPath: "res://images/vfx/christmas_hat/santa_hat_right_tail.png",
            BrimWidth: 200f,
            BaseOffset: new Vector2(-107f, -176f),
            TailPivotFromBrim: new Vector2(94f, -120f),
            TailOffset: new Vector2(-34f, -36f),
            TailComDirLocal: new Vector2(0.76f, 0.65f)),
        // PerkyTall
        new VariantAssetSpec(
            BasePath: "res://images/vfx/christmas_hat/santa_hat_perky_base.png",
            TailPath: "res://images/vfx/christmas_hat/santa_hat_perky_tail.png",
            BrimWidth: 192f,
            BaseOffset: new Vector2(-102f, -226f),
            TailPivotFromBrim: new Vector2(-28f, -194f),
            TailOffset: new Vector2(-104f, -31f),
            TailComDirLocal: new Vector2(-0.84f, 0.54f)),
    ];

    private static readonly Texture2D?[] CachedBaseTextures = new Texture2D?[3];
    private static readonly Texture2D?[] CachedTailTextures = new Texture2D?[3];

    internal static void ClearCachedTextures()
    {
        for (int i = 0; i < CachedBaseTextures.Length; i++)
        {
            CachedBaseTextures[i] = null;
            CachedTailTextures[i] = null;
        }
    }

    private const float PendulumStiffness = 78f;
    private const float PendulumDamping = 5.4f;
    private const float LinearTorqueGain = 0.0022f;
    private const float AngularTorqueGain = 0.58f;
    private const float MaxSwingRad = 24.5f * MathF.PI / 180f;
    private const float MaxDeltaStepSec = 0.05f;
    private const float TeleportResetDistSq = 95f * 95f;

    private ThingsChristmasHatSpec _spec;
    private VariantAssetSpec _asset;
    private Node2D? _spineNode;
    private MegaSprite? _megaSprite;
    private Func<ThingsChristmasHatDynamicPose?>? _dynamicProvider;
    private bool _isStaticMode;

    private Node2D? _tailPivot;
    private Sprite2D? _baseSprite;
    private Sprite2D? _tailSprite;

    private Callable _worldTransformsCallable;
    private bool _worldTransformsConnected;

    private string _resolvedBoneName = string.Empty;
    private bool _boneCalibrated;
    private bool _spineReady;
    private Vector2 _anchorInBoneLocal;
    private float _initialBoneAngle;
    private float _initialBoneScale = 1f;
    private float _baseHatScale = 1f;

    // Pendulum kinematics state
    private bool _hasKinematicsHistory;
    private Vector2 _prevGlobalPos;
    private Vector2 _prevVelocity;
    private float _prevGlobalRot;
    private float _tailAngle;
    private float _tailAngularVel;
    private float _breezeTime;
    private float _breezePhase;

    public static NThingsChristmasHat? CreateForSpine(
        Node hostParent,
        Node2D spineNode,
        MegaSprite megaSprite,
        ThingsChristmasHatSpec spec,
        int hatIndex = 0)
    {
        if (!GodotObject.IsInstanceValid(hostParent) ||
            !GodotObject.IsInstanceValid(spineNode) ||
            !GodotObject.IsInstanceValid(megaSprite.BoundObject))
        {
            return null;
        }

        NThingsChristmasHat? hat = BuildVisualNode(spec, $"ThingsChristmasHat_{hatIndex}");
        if (hat == null)
            return null;

        hat._spineNode = spineNode;
        hat._megaSprite = megaSprite;
        hat._breezePhase = (hatIndex * 1.93f) + (spec.VisualOffsetX * 0.017f);
        hat.ZIndex = spec.ZOffset;

        MountRelativeToVisuals(hostParent, spineNode, hat, spec.BehindVisuals);
        return hat;
    }

    public static NThingsChristmasHat? CreateStatic(
        Node hostParent,
        Node2D visualSibling,
        ThingsChristmasHatSpec spec,
        int hatIndex = 0)
    {
        if (!GodotObject.IsInstanceValid(hostParent) || !GodotObject.IsInstanceValid(visualSibling))
            return null;

        NThingsChristmasHat? hat = BuildVisualNode(spec, $"ThingsChristmasHatStatic_{hatIndex}");
        if (hat == null)
            return null;

        hat._spineNode = visualSibling;
        hat._isStaticMode = true;
        hat._breezePhase = (hatIndex * 1.93f) + (spec.VisualOffsetX * 0.017f);
        hat.Position = new Vector2(spec.VisualOffsetX, spec.VisualOffsetY);
        hat.Rotation = Mathf.DegToRad(spec.BaseTiltDeg);
        hat.Scale = new Vector2(hat._baseHatScale, hat._baseHatScale);
        hat.ZIndex = spec.ZOffset;

        MountRelativeToVisuals(hostParent, visualSibling, hat, spec.BehindVisuals);
        return hat;
    }

    public static NThingsChristmasHat? CreateDynamic(
        Node hostParent,
        Func<ThingsChristmasHatDynamicPose?> poseProvider,
        ThingsChristmasHatVariant variant = ThingsChristmasHatVariant.ClassicLeft,
        int zIndex = 0,
        bool zAsRelative = true,
        string nodeName = "ThingsChristmasHatDynamic",
        Node? insertAfterSibling = null)
    {
        if (!GodotObject.IsInstanceValid(hostParent))
            return null;

        var spec = new ThingsChristmasHatSpec(
            BoneName: "@dynamic",
            VisualOffsetX: 0f,
            VisualOffsetY: 0f,
            HatWidthPx: 200f,
            BaseTiltDeg: 0f,
            Variant: variant,
            ZOffset: zIndex);

        NThingsChristmasHat? hat = BuildVisualNode(spec, nodeName);
        if (hat == null)
            return null;

        hat._dynamicProvider = poseProvider;
        hat.ZAsRelative = zAsRelative;
        hat.ZIndex = zIndex;
        hat.Visible = false;

        if (insertAfterSibling != null && GodotObject.IsInstanceValid(insertAfterSibling))
            MountRelativeToVisuals(hostParent, insertAfterSibling, hat, behind: false);
        else
            hostParent.AddChildSafely(hat);
        return hat;
    }

    private static NThingsChristmasHat? BuildVisualNode(ThingsChristmasHatSpec spec, string nodeName)
    {
        int idx = Math.Clamp((int)spec.Variant, 0, VariantAssets.Length - 1);
        VariantAssetSpec asset = VariantAssets[idx];
        Texture2D? baseTex = LoadCachedTexture(idx, isTail: false);
        Texture2D? tailTex = LoadCachedTexture(idx, isTail: true);
        if (baseTex == null || tailTex == null)
            return null;

        float baseScale = MathF.Max(0.05f, spec.HatWidthPx / asset.BrimWidth);
        var hat = new NThingsChristmasHat
        {
            Name = nodeName,
            ProcessPriority = 60,
            _spec = spec,
            _asset = asset,
            _baseHatScale = baseScale,
            Visible = false,
        };

        // Tail renders strictly BEHIND the front crimson dome/brim so swinging +/-25 deg stays 100% seamless!
        var tailPivot = new Node2D
        {
            Name = "TailPivot",
            Position = asset.TailPivotFromBrim,
        };
        var tailSprite = new Sprite2D
        {
            Name = "TailSprite",
            Texture = tailTex,
            Centered = false,
            Offset = asset.TailOffset,
        };
        tailPivot.AddChild(tailSprite);
        hat.AddChild(tailPivot);

        var baseSprite = new Sprite2D
        {
            Name = "BaseSprite",
            Texture = baseTex,
            Centered = false,
            Offset = asset.BaseOffset,
        };
        hat.AddChild(baseSprite);

        hat._tailPivot = tailPivot;
        hat._tailSprite = tailSprite;
        hat._baseSprite = baseSprite;
        return hat;
    }

    private static Texture2D? LoadCachedTexture(int variantIdx, bool isTail)
    {
        Texture2D?[] cache = isTail ? CachedTailTextures : CachedBaseTextures;
        Texture2D? existing = cache[variantIdx];
        if (existing != null && GodotObject.IsInstanceValid(existing))
            return existing;

        string path = isTail ? VariantAssets[variantIdx].TailPath : VariantAssets[variantIdx].BasePath;
        if (!ResourceLoader.Exists(path))
            return null;

        Texture2D? loaded = ResourceLoader.Load<Texture2D>(path, cacheMode: ResourceLoader.CacheMode.Reuse);
        if (loaded != null && GodotObject.IsInstanceValid(loaded))
        {
            cache[variantIdx] = loaded;
            return loaded;
        }

        return null;
    }

    private static void MountRelativeToVisuals(Node hostParent, Node sibling, Node child, bool behind)
    {
        hostParent.AddChildSafely(child);

        void Reposition()
        {
            if (!GodotObject.IsInstanceValid(hostParent) ||
                !GodotObject.IsInstanceValid(sibling) ||
                !GodotObject.IsInstanceValid(child) ||
                child.GetParent() != hostParent ||
                sibling.GetParent() != hostParent)
            {
                return;
            }

            int sibIdx = sibling.GetIndex();
            int targetIdx = behind ? sibIdx : Math.Min(hostParent.GetChildCount() - 1, sibIdx + 1);
            hostParent.MoveChild(child, Math.Clamp(targetIdx, 0, Math.Max(0, hostParent.GetChildCount() - 1)));
        }

        if (child.GetParent() == hostParent)
            Reposition();
        else
            Callable.From(Reposition).CallDeferred();
    }

    public override void _Ready()
    {
        base._Ready();
        if (_isStaticMode)
        {
            Visible = _spineNode == null || (GodotObject.IsInstanceValid(_spineNode) && _spineNode.Visible);
            return;
        }

        if (_dynamicProvider != null)
        {
            SyncDynamicPose();
            return;
        }

        ConnectSpineSignal();
        if (_megaSprite != null && GodotObject.IsInstanceValid(_megaSprite.BoundObject))
        {
            this.RunWhenSpineReady(_megaSprite, _ =>
            {
                _spineReady = true;
                SyncSpinePose();
            });
        }
    }

    public override void _ExitTree()
    {
        DisconnectSpineSignal();
        _dynamicProvider = null;
        _megaSprite = null;
        _spineNode = null;
        base._ExitTree();
    }

    private void ConnectSpineSignal()
    {
        if (_worldTransformsConnected || _spineNode == null || !GodotObject.IsInstanceValid(_spineNode))
            return;

        if (!_spineNode.HasSignal("world_transforms_changed"))
            return;

        _worldTransformsCallable = Callable.From<Variant>(_ => SyncSpinePose());
        try
        {
            if (!_spineNode.IsConnected("world_transforms_changed", _worldTransformsCallable))
            {
                _spineNode.Connect("world_transforms_changed", _worldTransformsCallable);
                _worldTransformsConnected = true;
            }
        }
        catch (Exception ex)
        {
            Log.Warn($"STS2_Things: Santa hat could not connect world_transforms_changed: {ex.Message}");
        }
    }

    private void DisconnectSpineSignal()
    {
        if (!_worldTransformsConnected)
            return;

        try
        {
            if (_spineNode != null &&
                GodotObject.IsInstanceValid(_spineNode) &&
                _spineNode.IsConnected("world_transforms_changed", _worldTransformsCallable))
            {
                _spineNode.Disconnect("world_transforms_changed", _worldTransformsCallable);
            }
        }
        catch (Exception ex)
        {
            Log.Warn($"STS2_Things: Santa hat signal disconnect warning: {ex.Message}");
        }
        finally
        {
            _worldTransformsConnected = false;
        }
    }

    /// <summary>
    /// Forces an immediate transform sync (useful right after setup/pose seek in probes or bestiary).
    /// </summary>
    public void SyncNow()
    {
        if (_dynamicProvider != null)
            SyncDynamicPose();
        else if (_isStaticMode)
            SyncStaticVisibility();
        else
            SyncSpinePose();
    }

    public override void _Process(double delta)
    {
        if (_dynamicProvider != null)
            SyncDynamicPose();
        else if (_isStaticMode)
            SyncStaticVisibility();
        else
            SyncSpinePose();

        if (!Visible || _tailPivot == null || !GodotObject.IsInstanceValid(_tailPivot))
            return;

        float dt = Math.Clamp((float)delta, 0.0005f, MaxDeltaStepSec);
        StepPendulumPhysics(dt);
    }

    private void SyncStaticVisibility()
    {
        if (_spineNode != null && GodotObject.IsInstanceValid(_spineNode))
            Visible = _spineNode.Visible;
    }

    private void SyncDynamicPose()
    {
        if (_dynamicProvider == null)
            return;

        ThingsChristmasHatDynamicPose? poseOpt = _dynamicProvider();
        if (!poseOpt.HasValue || !poseOpt.Value.Visible)
        {
            Visible = false;
            _hasKinematicsHistory = false;
            return;
        }

        ThingsChristmasHatDynamicPose pose = poseOpt.Value;
        Visible = true;
        GlobalPosition = pose.GlobalPosition;
        GlobalRotation = pose.GlobalRotationRad;
        float parentScale = 1f;
        if (GetParent() is CanvasItem parentCanvas && GodotObject.IsInstanceValid(parentCanvas) && parentCanvas.IsInsideTree())
        {
            Transform2D pg = parentCanvas.GetGlobalTransform();
            float ps = 0.5f * (pg.X.Length() + pg.Y.Length());
            if (ps > 0.001f && float.IsFinite(ps))
                parentScale = ps;
        }
        float s = MathF.Max(0.05f, (pose.HatWidthPx / _asset.BrimWidth) / parentScale);
        Scale = new Vector2(s, s);
        if (pose.Modulate.HasValue)
            Modulate = pose.Modulate.Value;
    }

    private void SyncSpinePose()
    {
        if (_spineNode == null || !GodotObject.IsInstanceValid(_spineNode) || !_spineNode.IsInsideTree())
            return;
        if (_megaSprite == null || !GodotObject.IsInstanceValid(_megaSprite.BoundObject))
            return;
        if (GetParent() is not CanvasItem parentCanvas || !GodotObject.IsInstanceValid(parentCanvas) || !parentCanvas.IsInsideTree())
            return;

        if (!_spineNode.Visible)
        {
            Visible = false;
            return;
        }

        if (!_spineReady)
        {
            // Verify skeleton has initialized before calibrating so we never lock onto a pre-pose (0,0) identity transform!
            if (_megaSprite.GetSkeleton() == null)
                return;
            _spineReady = true;
        }

        Transform2D? boneGlobalOpt = TrySampleBoneGlobalTransform();
        if (!boneGlobalOpt.HasValue)
            return;

        Transform2D parentGlobal = parentCanvas.GetGlobalTransform();
        if (MathF.Abs(parentGlobal.Determinant()) < 1e-6f)
            return;

        Transform2D boneLocal = parentGlobal.AffineInverse() * boneGlobalOpt.Value;
        float curScale = 0.5f * (boneLocal.X.Length() + boneLocal.Y.Length());
        if (!float.IsFinite(curScale) || !float.IsFinite(boneLocal.Origin.X) || !float.IsFinite(boneLocal.Origin.Y))
            return;

        if (!_boneCalibrated)
        {
            if (curScale < 1e-4f || MathF.Abs(boneLocal.Determinant()) < 1e-6f)
                return;

            Vector2 desiredLocalPos = boneLocal.Origin + new Vector2(_spec.VisualOffsetX, _spec.VisualOffsetY);
            _anchorInBoneLocal = boneLocal.AffineInverse() * desiredLocalPos;
            _initialBoneAngle = boneLocal.X.Angle();
            _initialBoneScale = curScale;
            _boneCalibrated = true;
        }

        // Hide seamlessly if the tracked Spine bone collapses (e.g. bone.Hide() during shatter/death)
        if (curScale < _initialBoneScale * 0.08f)
        {
            Visible = false;
            return;
        }

        Visible = true;
        Position = boneLocal * _anchorInBoneLocal;

        float deltaBoneRot = Mathf.AngleDifference(_initialBoneAngle, boneLocal.X.Angle());
        float maxRotRad = Mathf.DegToRad(_spec.MaxBoneRotDeg);
        float followedRot = Mathf.Clamp(deltaBoneRot * _spec.RotationFollow, -maxRotRad, maxRotRad);
        Rotation = Mathf.DegToRad(_spec.BaseTiltDeg) + followedRot;

        float scaleRatio = Mathf.Clamp(curScale / _initialBoneScale, 0.45f, 1.85f);
        float hatScale = _baseHatScale * scaleRatio;
        Scale = new Vector2(hatScale, hatScale);
    }

    private Transform2D? TrySampleBoneGlobalTransform()
    {
        if (_megaSprite == null)
            return null;

        if (!string.IsNullOrEmpty(_resolvedBoneName))
            return _megaSprite.GetGlobalBoneTransform(_resolvedBoneName);

        if (!string.IsNullOrEmpty(_spec.BoneName))
        {
            Transform2D? primary = _megaSprite.GetGlobalBoneTransform(_spec.BoneName);
            if (primary.HasValue)
            {
                _resolvedBoneName = _spec.BoneName;
                return primary;
            }
        }

        if (!string.IsNullOrEmpty(_spec.FallbackBoneName))
        {
            Transform2D? fallback = _megaSprite.GetGlobalBoneTransform(_spec.FallbackBoneName);
            if (fallback.HasValue)
            {
                _resolvedBoneName = _spec.FallbackBoneName;
                return fallback;
            }
        }

        // Safe universal fallback: root bone if a variant skeleton renamed a bone
        Transform2D? rootXf = _megaSprite.GetGlobalBoneTransform("root");
        if (rootXf.HasValue)
        {
            _resolvedBoneName = "root";
            return rootXf;
        }

        return null;
    }

    private void StepPendulumPhysics(float dt)
    {
        Vector2 curGlobalPos = GlobalPosition;
        float curGlobalRot = GlobalRotation;

        if (!_hasKinematicsHistory)
        {
            _prevGlobalPos = curGlobalPos;
            _prevVelocity = Vector2.Zero;
            _prevGlobalRot = curGlobalRot;
            _hasKinematicsHistory = true;
            return;
        }

        Vector2 deltaPos = curGlobalPos - _prevGlobalPos;
        if (deltaPos.LengthSquared() > TeleportResetDistSq)
        {
            _prevGlobalPos = curGlobalPos;
            _prevVelocity = Vector2.Zero;
            _prevGlobalRot = curGlobalRot;
            return;
        }

        Vector2 vel = deltaPos / dt;
        Vector2 accelWorld = (vel - _prevVelocity) / dt;
        float angVel = Mathf.AngleDifference(_prevGlobalRot, curGlobalRot) / dt;

        _prevGlobalPos = curGlobalPos;
        _prevVelocity = vel;
        _prevGlobalRot = curGlobalRot;

        // Project world linear acceleration into hat's local frame so torque matches any tilt
        Vector2 accelLocal = accelWorld.Rotated(-curGlobalRot);
        // Scale down acceleration for tiny hats vs giant bosses so bounce stays proportional
        float globalScale = MathF.Max(0.25f, GlobalScale.Length() * 0.70710678f);
        accelLocal /= globalScale;

        // Clamp impulse so 1-frame animation snaps produce lively bounce without exploding
        float accelMag = accelLocal.Length();
        if (accelMag > 4200f)
            accelLocal *= 4200f / accelMag;

        // Inertial force F = -accelLocal; 2D torque tau = r_x * F_y - r_y * F_x (CW positive in Godot Y-down)
        Vector2 r = _asset.TailComDirLocal;
        Vector2 inertialForce = -accelLocal;
        float linearTorque = (r.X * inertialForce.Y - r.Y * inertialForce.X) * LinearTorqueGain;
        float angularTorque = -Mathf.Clamp(angVel, -12f, 12f) * AngularTorqueGain;

        // Subtle organic wool breath so even stationary props feel alive
        _breezeTime += dt;
        float ambientRestAngle = MathF.Sin((_breezeTime * 2.15f) + _breezePhase) * 0.022f;

        float angularAccel =
            (-PendulumStiffness * (_tailAngle - ambientRestAngle))
            - (PendulumDamping * _tailAngularVel)
            + linearTorque
            + angularTorque;

        _tailAngularVel += angularAccel * dt;
        _tailAngle += _tailAngularVel * dt;

        if (_tailAngle > MaxSwingRad)
        {
            _tailAngle = MaxSwingRad;
            if (_tailAngularVel > 0f)
                _tailAngularVel *= -0.25f;
        }
        else if (_tailAngle < -MaxSwingRad)
        {
            _tailAngle = -MaxSwingRad;
            if (_tailAngularVel < 0f)
                _tailAngularVel *= -0.25f;
        }

        _tailPivot!.Rotation = _tailAngle;
    }
}
