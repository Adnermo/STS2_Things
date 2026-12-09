using System;
using Godot;
using MegaCrit.Sts2.Core.Bindings.MegaSpine;
using MegaCrit.Sts2.Core.Nodes.Combat;

namespace STS2_Things.Visuals;

/// <summary>
/// Smoothly drives the physical <c>hour_hand</c>, <c>minute_hand</c>, and 2Hz escapement
/// <c>second_hand</c> Spine bones on <c>timewarp_pocketwatch.tscn</c> to match live
/// card-driven 24-hour progression and antique mechanical clockwork motion.
/// Hooks <c>before_world_transforms_change</c> so clock hands always hold exact angles right
/// before Spine computes world transforms, and supports deterministic frame-by-frame positioning
/// via <see cref="SetHourImmediate(float)"/> and <see cref="SetEscapementTime(float)"/>.
/// </summary>
[GlobalClass]
public partial class NTimewarpPocketwatchClockSync : Node
{
    public const string HourHandBoneName = "hour_hand";
    public const string MinuteHandBoneName = "minute_hand";
    public const string SecondHandBoneName = "second_hand";

    private const float EscapementBeatIntervalSeconds = 0.50f;
    private const float EscapementStepDegrees = 3.0f;
    private const float EscapementOvershootSeconds = 0.065f;
    private const float EscapementOvershootRatio = 0.12f;
    private const float EscapementOvershootPeakNorm = 1.7264f;

    private const float DetentTriggerThresholdHours = 0.02f;
    private const float DetentDurationSeconds = 0.14f;
    private const float DetentMaxDegrees = 1.65f;
    private const float DetentClampDegrees = 1.80f;

    [Export]
    public float SpringSpeed { get; set; } = 8.5f;

    private MegaSprite? _spineBody;
    private MegaSkeleton? _cachedSkeleton;
    private MegaBone? _hourBone;
    private MegaBone? _minuteBone;
    private MegaBone? _secondBone;
    private Callable _beforeTransformCallable;
    private bool _beforeTransformConnected;

    private bool _detentArmed;
    private bool _detentActive;
    private float _detentTimer;
    private float _detentDirection;

    public float TargetTotalHours { get; private set; }
    public float DisplayedHours { get; private set; }
    public float EscapementElapsedSeconds { get; private set; }
    public bool IsStopped { get; private set; }
    public float DetentOffsetDegrees { get; private set; }

    public float HourHandRotationDegrees => (-DisplayedHours * 30.0f) % 360.0f;
    public float MinuteHandRotationDegrees => (-(DisplayedHours * 360.0f)) % 360.0f;
    public float SecondHandRotationDegrees => ComputeSecondHandRotationDegrees(EscapementElapsedSeconds);

    public override void _Ready()
    {
        base._Ready();
        TryBindSpineSprite();
        ApplyBoneRotations();
    }

    public override void _ExitTree()
    {
        DisconnectSpineSignal();
        DisposeCachedBones();
        _spineBody = null;
        base._ExitTree();
    }

    public override void _Process(double delta)
    {
        base._Process(delta);
        TryBindSpineSprite();

        float dt = MathF.Max((float)delta, 0f);
        if (!IsStopped && dt > 0f)
        {
            EscapementElapsedSeconds += dt;
        }

        if (MathF.Abs(TargetTotalHours - DisplayedHours) > 0.0005f)
        {
            float blend = 1f - MathF.Exp(-MathF.Max(SpringSpeed, 0.5f) * dt);
            DisplayedHours = Mathf.Lerp(DisplayedHours, TargetTotalHours, Math.Clamp(blend, 0f, 1f));
            if (MathF.Abs(TargetTotalHours - DisplayedHours) <= 0.0005f)
                DisplayedHours = TargetTotalHours;
        }
        else
        {
            DisplayedHours = TargetTotalHours;
        }

        UpdateRatchetDetent(dt);
        if (!_beforeTransformConnected)
            ApplyBoneRotations();
    }

    /// <summary>
    /// Smoothly advance (or spring) the clock hands toward <paramref name="totalHours"/>.
    /// </summary>
    public void SetTargetHours(float totalHours)
    {
        float clamped = MathF.Max(0f, totalHours);
        float diff = clamped - DisplayedHours;
        TargetTotalHours = clamped;

        if (MathF.Abs(diff) > 0.015f && IsIntegerHour(clamped))
        {
            _detentArmed = true;
            _detentActive = false;
            _detentTimer = 0f;
            _detentDirection = diff > 0f ? -1f : 1f;
            DetentOffsetDegrees = 0f;
        }
        else if (!IsIntegerHour(clamped))
        {
            _detentArmed = false;
        }
    }

    /// <summary>
    /// Immediately snap the clock hands to <paramref name="totalHours"/> (for combat open or
    /// deterministic headless/preview rendering) with zero ratchet-detent offset.
    /// </summary>
    public void SetHourImmediate(float totalHours)
    {
        float clamped = MathF.Max(0f, totalHours);
        TargetTotalHours = clamped;
        DisplayedHours = clamped;
        ClearDetent();
        TryBindSpineSprite();
        ApplyBoneRotations();
    }

    /// <summary>
    /// Deterministically sets the live 2Hz escapement clock time (in seconds) for headless
    /// preview rendering or tests and immediately applies bone rotations.
    /// </summary>
    public void SetEscapementTime(float seconds)
    {
        EscapementElapsedSeconds = MathF.Max(0f, seconds);
        TryBindSpineSprite();
        ApplyBoneRotations();
    }

    /// <summary>
    /// Halts or resumes the live escapement second hand (e.g. stopped on death, resumed on revive).
    /// </summary>
    public void SetStopped(bool stopped)
    {
        IsStopped = stopped;
        if (stopped)
        {
            ClearDetent();
        }
        TryBindSpineSprite();
        ApplyBoneRotations();
    }

    private void TryBindSpineSprite()
    {
        if (_spineBody != null && GodotObject.IsInstanceValid(_spineBody.BoundObject))
        {
            EnsureConnected();
            EnsureCachedBones();
            return;
        }

        DisposeCachedBones();
        _spineBody = null;
        _beforeTransformConnected = false;

        Node? parent = GetParent();
        if (parent is NCreatureVisuals visuals && visuals.SpineBody != null &&
            GodotObject.IsInstanceValid(visuals.SpineBody.BoundObject))
        {
            _spineBody = visuals.SpineBody;
        }
        else if (parent?.GetNodeOrNull<Node2D>("Visuals") is { } rawSprite &&
                 GodotObject.IsInstanceValid(rawSprite) &&
                 rawSprite.GetClass() == MegaSprite.spineClassName)
        {
            _spineBody = new MegaSprite(rawSprite);
        }

        EnsureConnected();
        EnsureCachedBones();
    }

    private void EnsureCachedBones()
    {
        if (_spineBody == null || !GodotObject.IsInstanceValid(_spineBody.BoundObject))
            return;

        if (_cachedSkeleton == null || !GodotObject.IsInstanceValid(_cachedSkeleton.BoundObject))
        {
            DisposeCachedBones();
            _cachedSkeleton = _spineBody.GetSkeleton();
            if (_cachedSkeleton == null || !GodotObject.IsInstanceValid(_cachedSkeleton.BoundObject))
            {
                _cachedSkeleton = null;
                return;
            }
        }

        if (_hourBone == null || !GodotObject.IsInstanceValid(_hourBone.BoundObject))
        {
            SafeDisposeSpineWrapper(ref _hourBone);
            _hourBone = _cachedSkeleton.FindBone(HourHandBoneName);
        }
        if (_minuteBone == null || !GodotObject.IsInstanceValid(_minuteBone.BoundObject))
        {
            SafeDisposeSpineWrapper(ref _minuteBone);
            _minuteBone = _cachedSkeleton.FindBone(MinuteHandBoneName);
        }
        if (_secondBone == null || !GodotObject.IsInstanceValid(_secondBone.BoundObject))
        {
            SafeDisposeSpineWrapper(ref _secondBone);
            _secondBone = _cachedSkeleton.FindBone(SecondHandBoneName);
        }
    }

    private static void SafeDisposeSpineWrapper(ref MegaBone? bone)
    {
        if (bone != null)
        {
            if (GodotObject.IsInstanceValid(bone.BoundObject))
                bone.Dispose();
            bone = null;
        }
    }

    private void DisposeCachedBones()
    {
        SafeDisposeSpineWrapper(ref _hourBone);
        SafeDisposeSpineWrapper(ref _minuteBone);
        SafeDisposeSpineWrapper(ref _secondBone);
        if (_cachedSkeleton != null)
        {
            if (GodotObject.IsInstanceValid(_cachedSkeleton.BoundObject))
                _cachedSkeleton.Dispose();
            _cachedSkeleton = null;
        }
    }

    private void EnsureConnected()
    {
        if (_beforeTransformConnected || _spineBody == null || !GodotObject.IsInstanceValid(_spineBody.BoundObject))
            return;

        _beforeTransformConnected = true;
        _beforeTransformCallable = Callable.From((Variant _) =>
        {
            if (!GodotObject.IsInstanceValid(this) || !IsInsideTree())
                return;
            ApplyBoneRotations();
        });
        _spineBody.ConnectBeforeWorldTransformsChange(_beforeTransformCallable);
    }

    private void DisconnectSpineSignal()
    {
        if (_beforeTransformConnected && _spineBody != null && GodotObject.IsInstanceValid(_spineBody.BoundObject))
        {
            if (_spineBody.BoundObject.IsConnected("before_world_transforms_change", _beforeTransformCallable))
                _spineBody.DisconnectBeforeWorldTransformsChange(_beforeTransformCallable);
        }
        _beforeTransformConnected = false;
    }

    private static bool IsIntegerHour(float hours)
        => MathF.Abs(hours - MathF.Round(hours)) <= 0.001f;

    private void ClearDetent()
    {
        _detentArmed = false;
        _detentActive = false;
        _detentTimer = 0f;
        _detentDirection = 0f;
        DetentOffsetDegrees = 0f;
    }

    private void UpdateRatchetDetent(float dt)
    {
        if (IsStopped)
        {
            ClearDetent();
            return;
        }

        if (_detentArmed && MathF.Abs(TargetTotalHours - DisplayedHours) <= DetentTriggerThresholdHours)
        {
            _detentArmed = false;
            _detentActive = true;
            _detentTimer = 0f;
        }

        if (!_detentActive)
        {
            DetentOffsetDegrees = 0f;
            return;
        }

        _detentTimer += dt;
        if (_detentTimer >= DetentDurationSeconds)
        {
            _detentActive = false;
            _detentTimer = DetentDurationSeconds;
            DetentOffsetDegrees = 0f;
            return;
        }

        float u = _detentTimer / DetentDurationSeconds;
        float wave = MathF.Sin(MathF.PI * 2.0f * u) * MathF.Exp(-4.2f * u) * (1f - u) * 2.72f;
        DetentOffsetDegrees = Math.Clamp(_detentDirection * DetentMaxDegrees * wave, -DetentClampDegrees, DetentClampDegrees);
    }

    private static float ComputeSecondHandRotationDegrees(float elapsedSeconds)
    {
        if (elapsedSeconds <= 0f)
            return 0f;

        int beatIndex = (int)MathF.Floor((elapsedSeconds + 1e-5f) / EscapementBeatIntervalSeconds);
        if (beatIndex <= 0)
            return 0f;

        float localSeconds = MathF.Max(0f, elapsedSeconds - beatIndex * EscapementBeatIntervalSeconds);
        float overshootDegrees = 0f;
        if (localSeconds < EscapementOvershootSeconds)
        {
            float u = localSeconds / EscapementOvershootSeconds;
            float shape = MathF.Sin(MathF.PI * u) * (1f - u) * EscapementOvershootPeakNorm;
            overshootDegrees = EscapementStepDegrees * EscapementOvershootRatio * Math.Clamp(shape, 0f, 1f);
        }

        float rawDegrees = -(beatIndex * EscapementStepDegrees + overshootDegrees);
        float wrapped = rawDegrees % 360.0f;
        if (wrapped > 0f)
            wrapped -= 360.0f;
        if (wrapped <= -360.0f || MathF.Abs(wrapped) < 1e-6f)
            wrapped = 0f;
        return wrapped;
    }

    private void ApplyBoneRotations()
    {
        if (_spineBody == null || !GodotObject.IsInstanceValid(_spineBody.BoundObject))
            return;

        EnsureCachedBones();

        if (_hourBone != null && GodotObject.IsInstanceValid(_hourBone.BoundObject))
            _hourBone.SetRotation(HourHandRotationDegrees + DetentOffsetDegrees / 12.0f);

        if (_minuteBone != null && GodotObject.IsInstanceValid(_minuteBone.BoundObject))
            _minuteBone.SetRotation(MinuteHandRotationDegrees + DetentOffsetDegrees);

        if (_secondBone != null && GodotObject.IsInstanceValid(_secondBone.BoundObject))
            _secondBone.SetRotation(SecondHandRotationDegrees);
    }
}
