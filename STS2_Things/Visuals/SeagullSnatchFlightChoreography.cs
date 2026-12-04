using System;
using Godot;
using MegaCrit.Sts2.Core.Nodes.Combat;

namespace STS2_Things.Visuals;

/// <summary>
/// Pure deterministic cross-carriage flight trajectory and 180-degree bank-turn evaluator for
/// <c>ThingsSootSeagull</c>'s live card-snatch swoop. Shared 1:1 between live combat execution
/// (<c>ThingsSootSeagull.ExecuteSnatchFlightAsync</c>) and deterministic 20fps Godot previews.
/// </summary>
public static class SeagullSnatchFlightChoreography
{
    public const float SwoopDuration = 0.46f;
    public const float ChompClipDuration = 0.42f;
    public const float ChompGlobalTime = 0.62f;
    public const float SnatchEndTime = SwoopDuration + ChompClipDuration; // 0.88s
    public const float FlyBackDuration = 0.64f;
    public const float TotalDuration = SnatchEndTime + FlyBackDuration;   // 1.52s

    public const float BankOutStartTime = 0.80f;
    public const float BankOutFlipTime = 0.88f;
    public const float BankOutEndTime = 0.94f;
    public const float ReturnArcEndTime = 1.40f;
    public const float BankHomeFlipTime = 1.46f;
    public const float ZIndexBoostEndTime = 1.48f;

    public const int FlightZIndexBoost = 40;
    public const float MinScaleXMagnitude = 0.20f;

    public static readonly Vector2 FallbackTargetLocalOffset = new(-960f, -15f);
    public static readonly Vector2 PlayerFaceGlobalOffset = new(148f, -15f);

    public readonly record struct FlightSample(
        Vector2 LocalPositionOffset,
        float ScaleXFactor,
        int ZIndexOffset,
        string ActiveClip)
    {
        public bool IsFlippedRight => ScaleXFactor < 0f;
    }

    /// <summary>
    /// Evaluates the Seagull's deterministic local position offset, signed horizontal bank-turn
    /// scale multiplier, Z-index lift, and active Spine animation clip at <paramref name="elapsed"/>.
    /// </summary>
    public static FlightSample Evaluate(float elapsed, Vector2 targetLocalOffset)
    {
        float t = Math.Clamp(elapsed, 0f, TotalDuration);

        Vector2 offset = EvaluatePositionOffset(t, targetLocalOffset);
        float scaleX = EvaluateScaleXFactor(t);
        int zOffset = t < ZIndexBoostEndTime ? FlightZIndexBoost : 0;
        string clip = t < SwoopDuration
            ? "swoop_dive"
            : t < SnatchEndTime
                ? "snatch"
                : "fly_back";

        return new FlightSample(offset, scaleX, zOffset, clip);
    }

    /// <summary>
    /// Computes the target offset right in front of <paramref name="targetPlayerNode"/>'s face
    /// expressed in <paramref name="seagullNode"/>'s sprite-parent local space, clamped safely
    /// to keep the flight cleanly on-screen across aspect ratios.
    /// </summary>
    public static Vector2 ComputeTargetLocalOffset(NCreature seagullNode, NCreature? targetPlayerNode)
    {
        if (targetPlayerNode == null ||
            !GodotObject.IsInstanceValid(targetPlayerNode) ||
            !GodotObject.IsInstanceValid(seagullNode))
        {
            return FallbackTargetLocalOffset;
        }

        Vector2 targetGlobal = targetPlayerNode.GlobalPosition + PlayerFaceGlobalOffset;
        Vector2 local = seagullNode.Visuals != null && GodotObject.IsInstanceValid(seagullNode.Visuals)
            ? seagullNode.Visuals.ToLocal(targetGlobal)
            : seagullNode.GetGlobalTransform().AffineInverse() * targetGlobal;

        return new Vector2(
            Mathf.Clamp(local.X, -1350f, -260f),
            Mathf.Clamp(local.Y, -220f, 120f));
    }

    /// <summary>
    /// Applies a <see cref="FlightSample"/> to the Seagull's <c>SpineSprite</c> and counter-flips
    /// <paramref name="stolenCardMarker"/> whenever <see cref="FlightSample.IsFlippedRight"/> is true
    /// so the clamped live <c>NCard</c> text and portrait stay 100% un-mirrored and upright.
    /// </summary>
    public static void ApplyFlightSample(
        Node2D spriteNode,
        Marker2D? stolenCardMarker,
        Vector2 baseSpritePos,
        Vector2 baseSpriteScale,
        int baseZIndex,
        Vector2 baseCardScale,
        float baseCardRot,
        FlightSample sample)
    {
        if (GodotObject.IsInstanceValid(spriteNode))
        {
            spriteNode.Position = baseSpritePos + sample.LocalPositionOffset;
            spriteNode.Scale = new Vector2(MathF.Abs(baseSpriteScale.X) * sample.ScaleXFactor, baseSpriteScale.Y);
            spriteNode.ZIndex = baseZIndex + sample.ZIndexOffset;
        }

        if (stolenCardMarker != null && GodotObject.IsInstanceValid(stolenCardMarker))
        {
            if (sample.IsFlippedRight)
            {
                stolenCardMarker.Scale = new Vector2(-MathF.Abs(baseCardScale.X), baseCardScale.Y);
                stolenCardMarker.Rotation = -baseCardRot;
            }
            else
            {
                stolenCardMarker.Scale = new Vector2(MathF.Abs(baseCardScale.X), baseCardScale.Y);
                stolenCardMarker.Rotation = baseCardRot;
            }
        }
    }

    private static Vector2 EvaluatePositionOffset(float t, Vector2 targetLocalOffset)
    {
        if (t <= SwoopDuration)
        {
            float u = t / SwoopDuration;
            float s = SmoothStep(u);
            Vector2 control = new(targetLocalOffset.X * 0.46f, MathF.Min(0f, targetLocalOffset.Y) - 145f);
            return QuadBezier(Vector2.Zero, control, targetLocalOffset, s);
        }

        if (t <= ChompGlobalTime)
        {
            float u = (t - SwoopDuration) / (ChompGlobalTime - SwoopDuration);
            float s = EaseOutCubic(u);
            Vector2 chompLunge = new(-18f, 14f);
            return targetLocalOffset + Vector2.Zero.Lerp(chompLunge, s);
        }

        if (t <= SnatchEndTime)
        {
            float u = (t - ChompGlobalTime) / (SnatchEndTime - ChompGlobalTime);
            float s = SmoothStep(u);
            Vector2 chompLunge = new(-18f, 14f);
            Vector2 yankApex = new(24f, -46f);
            return targetLocalOffset + chompLunge.Lerp(yankApex, s);
        }

        if (t <= ReturnArcEndTime)
        {
            float u = (t - SnatchEndTime) / (ReturnArcEndTime - SnatchEndTime);
            float s = SmoothStep(u);
            Vector2 p0 = targetLocalOffset + new Vector2(24f, -46f);
            Vector2 control = new(targetLocalOffset.X * 0.50f, MathF.Min(0f, targetLocalOffset.Y) - 195f);
            Vector2 p2 = new(0f, -10f);
            return QuadBezier(p0, control, p2, s);
        }

        {
            float u = (t - ReturnArcEndTime) / (TotalDuration - ReturnArcEndTime);
            float s = SmoothStep(u);
            return new Vector2(0f, Mathf.Lerp(-10f, 0f, s));
        }
    }

    private static float EvaluateScaleXFactor(float t)
    {
        if (t <= BankOutStartTime)
            return 1.0f;

        if (t < BankOutFlipTime)
        {
            float u = (t - BankOutStartTime) / (BankOutFlipTime - BankOutStartTime);
            return Mathf.Lerp(1.0f, MinScaleXMagnitude, SmoothStep(u));
        }

        if (t < BankOutEndTime)
        {
            float u = (t - BankOutFlipTime) / (BankOutEndTime - BankOutFlipTime);
            return Mathf.Lerp(-MinScaleXMagnitude, -1.0f, SmoothStep(u));
        }

        if (t <= ReturnArcEndTime)
            return -1.0f;

        if (t < BankHomeFlipTime)
        {
            float u = (t - ReturnArcEndTime) / (BankHomeFlipTime - ReturnArcEndTime);
            return Mathf.Lerp(-1.0f, -MinScaleXMagnitude, SmoothStep(u));
        }

        {
            float u = (t - BankHomeFlipTime) / (TotalDuration - BankHomeFlipTime);
            return Mathf.Lerp(MinScaleXMagnitude, 1.0f, SmoothStep(u));
        }
    }

    private static Vector2 QuadBezier(Vector2 p0, Vector2 p1, Vector2 p2, float t)
    {
        float inv = 1f - t;
        return (inv * inv * p0) + (2f * inv * t * p1) + (t * t * p2);
    }

    private static float SmoothStep(float u)
    {
        float clamped = Math.Clamp(u, 0f, 1f);
        return clamped * clamped * (3f - 2f * clamped);
    }

    private static float EaseOutCubic(float u)
    {
        float inv = 1f - Math.Clamp(u, 0f, 1f);
        return 1f - inv * inv * inv;
    }
}
