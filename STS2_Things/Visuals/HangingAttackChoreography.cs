using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Godot;
using MegaCrit.Sts2.Core.Bindings.MegaSpine;
using MegaCrit.Sts2.Core.Combat;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Context;
using MegaCrit.Sts2.Core.Entities.Creatures;
using MegaCrit.Sts2.Core.Helpers;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Nodes.Combat;
using MegaCrit.Sts2.Core.Nodes.Rooms;
using MegaCrit.Sts2.Core.Saves;
using MegaCrit.Sts2.Core.Settings;
using MegaCrit.Sts2.Core.TestSupport;
using STS2_Things.Monsters;
using STS2_Things.Platform;

namespace STS2_Things.Visuals;

/// <summary>
/// Semantic branch-mounted ranged attack choreographies for Overgrowth branch-hanging monsters.
/// Shared 1:1 between live combat execution and deterministic 20 FPS Godot previews.
/// </summary>
public enum HangingAttackKind
{
    WormSilkBite,
    CocoonBungeeSlam,
    MothHoverBite,
    MothRazorSwoop,
}

/// <summary>
/// Single-frame kinematic and tether sample evaluated by <see cref="HangingAttackChoreography"/>.
/// </summary>
public readonly record struct AttackFlightSample(
    Vector2 LocalPositionOffset,
    float ExtraRotationRad,
    int ZIndexOffset,
    float SilkAlpha,
    float SilkTension,
    float FloorHeightFactor);

/// <summary>
/// Pure deterministic zero-detachment branch-anchored ranged attack choreography,
/// Spine muzzle bone resolver, gameplay-honest ranged projectile/razor-wave launcher,
/// synchronized branch spring recoil driver, subtle ground shadow pulse, and live combat
/// execution runner for Act 1 Overgrowth hanging-branch monsters
/// (<c>ThingsHangingWorm</c>, <c>ThingsHangingCocoon</c>, <c>ThingsBloodwingMoth</c>).
/// </summary>
public static class HangingAttackChoreography
{
    public const int BranchAttackZIndexOffset = 0;
    public const int CrossArenaZIndexOffset = BranchAttackZIndexOffset;
    public const float MaxAllowedExtraRotationRad = 0f;
    public const float MaxBranchOffsetWormMothPx = 0f;
    public const float MaxBranchOffsetCocoonPx = 0f;
    public const float FastModeTimeScale = 1.45f;

    public const float WormSilkBiteDuration = 1.35f;
    public const float WormSilkBiteHitTime = 0.50f;
    public const float WormSilkBiteHoldEndTime = 0.90f;

    public const float CocoonBungeeSlamDuration = 1.20f;
    public const float CocoonBungeeSlamHitTime = 0.58f;
    public const float CocoonBungeeSlamHoldEndTime = 0.62f;

    public const float MothHoverBiteDuration = 1.42f;
    public const float MothHoverBiteHitTime = 0.44f;
    public const float MothHoverBiteHoldEndTime = 0.96f;

    public const float MothRazorSwoopDuration = 1.20f;
    public const float MothRazorSwoopHitTime = 0.48f;
    public const float MothRazorSwoopHoldEndTime = 0.62f;

    private static readonly float[] WormLaunchTimes = [0.36f, 0.52f, 0.68f];
    private static readonly float[] WormSpineHitTimes = [0.50f, 0.66f, 0.82f];

    private static readonly float[] CocoonLaunchTimes = [0.38f];
    private static readonly float[] CocoonSpineHitTimes = [0.58f];

    private static readonly float[] MothBiteLaunchTimes = [0.31f, 0.51f, 0.71f];
    private static readonly float[] MothBiteSpineHitTimes = [0.44f, 0.64f, 0.84f];

    private static readonly float[] MothRazorLaunchTimes = [0.33f];
    private static readonly float[] MothRazorSpineHitTimes = [0.48f];

    private static readonly string[] WormMuzzleBones = ["jaw_l", "head"];
    private static readonly string[] CocoonMuzzleBones = ["core_orb", "shell_core"];
    private static readonly string[] MothBiteMuzzleBones = ["chin_jaw", "head_lower", "thorax"];
    private static readonly string[] MothRazorMuzzleBones = ["razor_l_tip", "wing_l_tip", "wing_l_mid", "thorax"];

    // Target aim offsets relative to player feet GlobalPosition (used to aim branch-mounted
    // recoil direction & ranged projectiles cleanly across 1–4 player formations).
    public static readonly Vector2 WormTargetTailOffset = new(155f, -365f);
    public static readonly Vector2 CocoonTargetTailOffset = new(95f, -345f);
    public static readonly Vector2 MothBiteTargetTailOffset = new(255f, -375f);
    public static readonly Vector2 MothRazorTargetTailOffset = new(225f, -360f);

    public static readonly Vector2 WormFallbackOffset = new(-615f, 125f);
    public static readonly Vector2 CocoonFallbackOffset = new(-855f, 159f);
    public static readonly Vector2 MothBiteFallbackOffset = new(-695f, 129f);
    public static readonly Vector2 MothRazorFallbackOffset = new(-725f, 144f);

    public static readonly Color WormSilkColor = new(0.92f, 0.90f, 0.80f, 0.92f);
    public const float WormSilkWidth = 4.2f;

    public static readonly Color CocoonSilkColor = new(0.84f, 0.80f, 0.68f, 0.95f);
    public const float CocoonSilkWidth = 6.8f;

    public static float GetTotalDuration(HangingAttackKind kind) => kind switch
    {
        HangingAttackKind.WormSilkBite => WormSilkBiteDuration,
        HangingAttackKind.CocoonBungeeSlam => CocoonBungeeSlamDuration,
        HangingAttackKind.MothHoverBite => MothHoverBiteDuration,
        HangingAttackKind.MothRazorSwoop => MothRazorSwoopDuration,
        _ => WormSilkBiteDuration,
    };

    public static float GetHitTime(HangingAttackKind kind) => kind switch
    {
        HangingAttackKind.WormSilkBite => WormSilkBiteHitTime,
        HangingAttackKind.CocoonBungeeSlam => CocoonBungeeSlamHitTime,
        HangingAttackKind.MothHoverBite => MothHoverBiteHitTime,
        HangingAttackKind.MothRazorSwoop => MothRazorSwoopHitTime,
        _ => WormSilkBiteHitTime,
    };

    public static float GetHoldEndTime(HangingAttackKind kind) => kind switch
    {
        HangingAttackKind.WormSilkBite => WormSilkBiteHoldEndTime,
        HangingAttackKind.CocoonBungeeSlam => CocoonBungeeSlamHoldEndTime,
        HangingAttackKind.MothHoverBite => MothHoverBiteHoldEndTime,
        HangingAttackKind.MothRazorSwoop => MothRazorSwoopHoldEndTime,
        _ => WormSilkBiteHoldEndTime,
    };

    public static IReadOnlyList<float> GetLaunchTimes(HangingAttackKind kind) => kind switch
    {
        HangingAttackKind.WormSilkBite => WormLaunchTimes,
        HangingAttackKind.CocoonBungeeSlam => CocoonLaunchTimes,
        HangingAttackKind.MothHoverBite => MothBiteLaunchTimes,
        HangingAttackKind.MothRazorSwoop => MothRazorLaunchTimes,
        _ => WormLaunchTimes,
    };

    public static IReadOnlyList<float> GetSpineHitTimes(HangingAttackKind kind) => kind switch
    {
        HangingAttackKind.WormSilkBite => WormSpineHitTimes,
        HangingAttackKind.CocoonBungeeSlam => CocoonSpineHitTimes,
        HangingAttackKind.MothHoverBite => MothBiteSpineHitTimes,
        HangingAttackKind.MothRazorSwoop => MothRazorSpineHitTimes,
        _ => WormSpineHitTimes,
    };

    public static float GetMaxAllowedBranchOffset(HangingAttackKind kind) => kind switch
    {
        HangingAttackKind.CocoonBungeeSlam => MaxBranchOffsetCocoonPx,
        _ => MaxBranchOffsetWormMothPx,
    };

    public static bool UsesSilkTether(HangingAttackKind kind) => false;

    public static int ResolveShotCount(
        HangingAttackKind kind,
        NCreature? attackerNode,
        int? maxShotCount = null)
    {
        int available = GetLaunchTimes(kind).Count;
        if (available <= 0)
            return 0;

        if (maxShotCount.HasValue)
            return Math.Clamp(maxShotCount.Value, 1, available);

        if (kind == HangingAttackKind.WormSilkBite &&
            attackerNode?.Entity?.Monster is ThingsHangingWorm worm)
        {
            return Math.Clamp(worm.BiteHitCount, 1, available);
        }

        return available;
    }

    public static float GetSilkWidth(HangingAttackKind kind) => kind switch
    {
        HangingAttackKind.CocoonBungeeSlam => CocoonSilkWidth,
        _ => WormSilkWidth,
    };

    public static Color GetSilkColor(HangingAttackKind kind) => kind switch
    {
        HangingAttackKind.CocoonBungeeSlam => CocoonSilkColor,
        _ => WormSilkColor,
    };

    public static Vector2 GetTargetTailOffset(HangingAttackKind kind) => kind switch
    {
        HangingAttackKind.WormSilkBite => WormTargetTailOffset,
        HangingAttackKind.CocoonBungeeSlam => CocoonTargetTailOffset,
        HangingAttackKind.MothHoverBite => MothBiteTargetTailOffset,
        HangingAttackKind.MothRazorSwoop => MothRazorTargetTailOffset,
        _ => WormTargetTailOffset,
    };

    public static Vector2 GetFallbackOffset(HangingAttackKind kind) => kind switch
    {
        HangingAttackKind.WormSilkBite => WormFallbackOffset,
        HangingAttackKind.CocoonBungeeSlam => CocoonFallbackOffset,
        HangingAttackKind.MothHoverBite => MothBiteFallbackOffset,
        HangingAttackKind.MothRazorSwoop => MothRazorFallbackOffset,
        _ => WormFallbackOffset,
    };

    /// <summary>
    /// Computes the local-space aim vector from the attacker's branch perch anchor toward
    /// <paramref name="targetPlayerNode"/>. Used purely to orient branch-mounted lunges and
    /// aim ranged projectiles across 1–4 player formations (never drags the creature off-branch).
    /// </summary>
    public static Vector2 ComputeTargetOffset(
        NCreature? attackerNode,
        NCreature? targetPlayerNode,
        Vector2 targetTailOffset,
        Vector2 fallbackOffset)
    {
        if (attackerNode == null || !GodotObject.IsInstanceValid(attackerNode) ||
            targetPlayerNode == null || !GodotObject.IsInstanceValid(targetPlayerNode))
        {
            return fallbackOffset;
        }

        Vector2 targetTailGlobal = targetPlayerNode.GlobalPosition + targetTailOffset;

        Vector2 anchorGlobal;
        NHangingBranchEncounterVisuals? branch = NHangingBranchEncounterVisuals.FindActive();
        string? slotName = attackerNode.Entity?.SlotName;
        if (branch != null && branch.TryGetBranchAnchorGlobalPosition(slotName, out Vector2 branchAnchor))
        {
            anchorGlobal = branchAnchor;
        }
        else if (attackerNode.Visuals is NHangingCreatureVisuals hangingVisuals)
        {
            anchorGlobal = hangingVisuals.GetTailTipGlobalPosition();
        }
        else
        {
            anchorGlobal = attackerNode.GlobalPosition + new Vector2(0f, -460f);
        }

        Vector2 delta;
        if (attackerNode.Visuals != null && GodotObject.IsInstanceValid(attackerNode.Visuals))
        {
            delta = attackerNode.Visuals.ToLocal(targetTailGlobal) - attackerNode.Visuals.ToLocal(anchorGlobal);
        }
        else
        {
            Transform2D inv = attackerNode.GetGlobalTransform().AffineInverse();
            delta = (inv * targetTailGlobal) - (inv * anchorGlobal);
        }

        return new Vector2(
            Mathf.Clamp(delta.X, -1420f, -180f),
            Mathf.Clamp(delta.Y, -140f, 360f));
    }

    public static Vector2 ComputeTargetOffset(
        HangingAttackKind kind,
        NCreature? attackerNode,
        NCreature? targetPlayerNode)
    {
        return ComputeTargetOffset(
            attackerNode,
            targetPlayerNode,
            GetTargetTailOffset(kind),
            GetFallbackOffset(kind));
    }

    /// <summary>
    /// Resolves the live Spine muzzle bone global position (worm mandible <c>jaw_l</c>,
    /// cocoon cavity <c>core_orb</c>, moth mouth <c>chin_jaw</c>, or moth razor scythe tip
    /// <c>razor_l_tip</c> / <c>wing_l_tip</c>) with safe fallback chains when bones or tree state
    /// are absent.
    /// </summary>
    public static Vector2 GetMuzzleGlobalPosition(NHangingCreatureVisuals? visuals, HangingAttackKind kind)
    {
        if (visuals == null || !GodotObject.IsInstanceValid(visuals))
            return Vector2.Zero;

        string[] bones = kind switch
        {
            HangingAttackKind.WormSilkBite => WormMuzzleBones,
            HangingAttackKind.CocoonBungeeSlam => CocoonMuzzleBones,
            HangingAttackKind.MothHoverBite => MothBiteMuzzleBones,
            HangingAttackKind.MothRazorSwoop => MothRazorMuzzleBones,
            _ => WormMuzzleBones,
        };

        if (visuals.IsInsideTree() &&
            visuals.SpineBody != null &&
            GodotObject.IsInstanceValid(visuals.SpineBody.BoundObject))
        {
            Vector2? anchorPos = visuals.Body != null && GodotObject.IsInstanceValid(visuals.Body) && visuals.Body.IsInsideTree()
                ? visuals.Body.GlobalPosition
                : visuals.GlobalPosition;
            const float maxMuzzleOffsetSq = 2000f * 2000f;
            foreach (string bone in bones)
            {
                Transform2D? xf = visuals.SpineBody.GetGlobalBoneTransform(bone);
                if (xf.HasValue &&
                    float.IsFinite(xf.Value.Origin.X) &&
                    float.IsFinite(xf.Value.Origin.Y) &&
                    (!anchorPos.HasValue || xf.Value.Origin.DistanceSquaredTo(anchorPos.Value) <= maxMuzzleOffsetSq))
                {
                    return xf.Value.Origin;
                }
            }
        }

        if (visuals.Body != null && GodotObject.IsInstanceValid(visuals.Body) && visuals.Body.IsInsideTree())
            return visuals.Body.GlobalPosition;

        return visuals.IsInsideTree() ? visuals.GlobalPosition : visuals.Position;
    }

    /// <summary>
    /// Resolves the target player's chest/VFX global impact position for ranged projectiles.
    /// </summary>
    public static Vector2 ResolveTargetImpactGlobalPosition(
        NCreature? targetPlayerNode,
        NCreature? attackerNode,
        HangingAttackKind kind)
    {
        if (targetPlayerNode != null && GodotObject.IsInstanceValid(targetPlayerNode) && targetPlayerNode.IsInsideTree())
        {
            if (targetPlayerNode.Visuals?.VfxSpawnPosition is { } vfxPos &&
                GodotObject.IsInstanceValid(vfxPos) &&
                vfxPos.IsInsideTree())
            {
                return vfxPos.GlobalPosition;
            }

            return targetPlayerNode.GlobalPosition + new Vector2(0f, -115f);
        }

        if (attackerNode?.Visuals is NHangingCreatureVisuals hangingVisuals)
        {
            return GetMuzzleGlobalPosition(hangingVisuals, kind) + GetFallbackOffset(kind);
        }

        if (attackerNode != null && GodotObject.IsInstanceValid(attackerNode) && attackerNode.IsInsideTree())
        {
            return attackerNode.GlobalPosition + new Vector2(-720f, -120f);
        }

        return Vector2.Zero;
    }

    /// <summary>
    /// Resolves the best combat VFX container node available in either live STS2 combat
    /// (<c>NCombatRoom.CombatVfxContainer</c>) or headless Godot preview rooms.
    /// </summary>
    public static Node? ResolveVfxParent(
        NCombatRoom? combatRoom,
        NHangingBranchEncounterVisuals? branch,
        NCreature? attackerNode)
    {
        Control? vfxContainer = combatRoom?.CombatVfxContainer;
        if (vfxContainer != null && GodotObject.IsInstanceValid(vfxContainer) && vfxContainer.IsInsideTree())
            return vfxContainer;

        if (combatRoom != null && GodotObject.IsInstanceValid(combatRoom) && combatRoom.IsInsideTree())
            return combatRoom;

        Node? branchParent = branch?.GetParent();
        if (branchParent != null && GodotObject.IsInstanceValid(branchParent) && branchParent.IsInsideTree())
            return branchParent;

        Node? attackerParent = attackerNode?.GetParent();
        if (attackerParent != null && GodotObject.IsInstanceValid(attackerParent) && attackerParent.IsInsideTree())
            return attackerParent;

        return null;
    }

    /// <summary>
    /// Evaluates the deterministic zero-detachment branch-anchored <see cref="AttackFlightSample"/>
    /// at <paramref name="elapsed"/> seconds for <paramref name="kind"/>. Whole-sprite translation,
    /// extra rotation, Z-index offset, and stray silk tethers remain strictly zero so every monster
    /// rides the branch perch anchor with <c>0.00px</c> detachment while multi-bone Spine motion and
    /// real branch spring recoil supply all attack weight.
    /// </summary>
    public static AttackFlightSample Evaluate(
        HangingAttackKind kind,
        float elapsed,
        Vector2 targetLocalOffset)
    {
        float floorHeight = EvaluateBranchFloorHeightFactor(kind, elapsed);
        return new AttackFlightSample(
            LocalPositionOffset: Vector2.Zero,
            ExtraRotationRad: 0f,
            ZIndexOffset: BranchAttackZIndexOffset,
            SilkAlpha: 0f,
            SilkTension: 0f,
            FloorHeightFactor: floorHeight);
    }

    /// <summary>
    /// Applies an evaluated <see cref="AttackFlightSample"/> onto the attacker's
    /// <see cref="NHangingCreatureVisuals"/> and updates the subtle ground shadow breath
    /// on <paramref name="branch"/> in lockstep while ensuring no stray silk tether is drawn.
    /// </summary>
    public static void ApplyVisualSample(
        NHangingCreatureVisuals visuals,
        NHangingBranchEncounterVisuals? branch,
        string? slotName,
        HangingAttackKind kind,
        AttackFlightSample sample)
    {
        if (!GodotObject.IsInstanceValid(visuals))
            return;

        visuals.SetAttackFlight(
            sample.LocalPositionOffset,
            sample.ExtraRotationRad,
            sample.ZIndexOffset);

        if (branch == null || !GodotObject.IsInstanceValid(branch))
            return;

        Vector2 tipGlobal = visuals.GetTailTipGlobalPosition();
        if (UsesSilkTether(kind))
        {
            branch.UpdateSilkTether(
                slotName,
                tipGlobal,
                sample.SilkAlpha,
                GetSilkWidth(kind),
                GetSilkColor(kind),
                sample.SilkTension);
        }
        else
        {
            branch.ClearSilkTether(slotName);
        }

        float worldOffsetX = branch.TryGetBranchAnchorGlobalPosition(slotName, out Vector2 anchorGlobal)
            ? tipGlobal.X - anchorGlobal.X
            : sample.LocalPositionOffset.X;
        branch.SetFloorShadowDynamicTracking(slotName, worldOffsetX, sample.FloorHeightFactor);
    }

    /// <summary>
    /// Triggers physically synchronized branch spring recoil impulses as the choreography crosses
    /// windup, projectile launch, and recovery timestamps between <paramref name="prevElapsed"/>
    /// and <paramref name="elapsed"/>. Because <see cref="NHangingCreatureVisuals"/> locks the
    /// creature onto the live branch anchor, the monster rides the elastic bough recoil with
    /// <c>0.00px</c> detachment.
    /// </summary>
    public static void TriggerChoreographyRecoil(
        NHangingBranchEncounterVisuals? branch,
        string? slotName,
        HangingAttackKind kind,
        float prevElapsed,
        float elapsed,
        float strength,
        int? maxShotCount = null)
    {
        if (branch == null || !GodotObject.IsInstanceValid(branch))
            return;

        bool Crossed(float timestamp) => prevElapsed < timestamp && elapsed >= timestamp;

        switch (kind)
        {
            case HangingAttackKind.WormSilkBite:
            {
                int wormShots = maxShotCount.HasValue
                    ? Math.Clamp(maxShotCount.Value, 1, WormLaunchTimes.Length)
                    : WormLaunchTimes.Length;
                if (Crossed(0.22f)) branch.TriggerBranchRecoil(slotName, -0.38f * strength);
                if (Crossed(0.36f)) branch.TriggerBranchRecoil(slotName, 0.64f * strength);
                if (wormShots >= 2 && Crossed(0.52f)) branch.TriggerBranchRecoil(slotName, 0.56f * strength);
                if (wormShots >= 3 && Crossed(0.68f)) branch.TriggerBranchRecoil(slotName, 0.64f * strength);
                if (Crossed(1.18f)) branch.TriggerBranchRecoil(slotName, 0.34f * strength);
                break;
            }

            case HangingAttackKind.CocoonBungeeSlam:
                if (Crossed(0.20f)) branch.TriggerBranchRecoil(slotName, -0.46f * strength);
                if (Crossed(0.38f)) branch.TriggerBranchRecoil(slotName, 1.05f * strength);
                if (Crossed(0.58f)) branch.TriggerBranchRecoil(slotName, 0.52f * strength);
                if (Crossed(0.92f)) branch.TriggerBranchRecoil(slotName, 0.38f * strength);
                break;

            case HangingAttackKind.MothHoverBite:
                if (Crossed(0.08f)) branch.TriggerBranchRecoil(slotName, -0.44f * strength);
                if (Crossed(0.31f)) branch.TriggerBranchRecoil(slotName, 0.42f * strength);
                if (Crossed(0.51f)) branch.TriggerBranchRecoil(slotName, 0.42f * strength);
                if (Crossed(0.71f)) branch.TriggerBranchRecoil(slotName, 0.48f * strength);
                if (Crossed(1.30f)) branch.TriggerBranchRecoil(slotName, 0.48f * strength);
                break;

            case HangingAttackKind.MothRazorSwoop:
                if (Crossed(0.08f)) branch.TriggerBranchRecoil(slotName, -0.52f * strength);
                if (Crossed(0.33f)) branch.TriggerBranchRecoil(slotName, 0.98f * strength);
                if (Crossed(1.08f)) branch.TriggerBranchRecoil(slotName, 0.52f * strength);
                break;
        }
    }

    /// <summary>
    /// Launches ranged projectiles / razor waves from the attacker's live Spine muzzle bone onto
    /// <paramref name="targetPlayerNode"/> whenever <paramref name="prevElapsed"/> -&gt;
    /// <paramref name="elapsed"/> crosses a launch timestamp, timed so impacts land at the exact
    /// Spine hit frames. For <see cref="HangingAttackKind.WormSilkBite"/>, caps shots to
    /// <see cref="ThingsHangingWorm.BiteHitCount"/> (2 on A0, 3 on A9) unless overridden via
    /// <paramref name="maxShotCount"/>.
    /// </summary>
    public static IReadOnlyList<NHangingRangedAttackVfx> TriggerChoreographyRangedProjectiles(
        Node? vfxParent,
        NCreature? attackerNode,
        NCreature? targetPlayerNode,
        HangingAttackKind kind,
        float prevElapsed,
        float elapsed,
        float timeScale = 1.0f,
        int? maxShotCount = null)
    {
        if (vfxParent == null || !GodotObject.IsInstanceValid(vfxParent) || !vfxParent.IsInsideTree())
            return Array.Empty<NHangingRangedAttackVfx>();

        if (attackerNode == null || !GodotObject.IsInstanceValid(attackerNode) || !attackerNode.IsInsideTree())
            return Array.Empty<NHangingRangedAttackVfx>();

        NHangingCreatureVisuals? visuals = attackerNode.Visuals as NHangingCreatureVisuals;
        if (visuals == null || !GodotObject.IsInstanceValid(visuals) || !visuals.IsInsideTree())
            return Array.Empty<NHangingRangedAttackVfx>();

        IReadOnlyList<float> launchTimes = GetLaunchTimes(kind);
        int shotCount = ResolveShotCount(kind, attackerNode, maxShotCount);
        List<NHangingRangedAttackVfx>? spawned = null;

        for (int i = 0; i < shotCount; i++)
        {
            float launchTime = launchTimes[i];
            if (!(prevElapsed < launchTime && elapsed >= launchTime))
                continue;

            Vector2 muzzle = GetMuzzleGlobalPosition(visuals, kind);
            Vector2 impact = ResolveTargetImpactGlobalPosition(targetPlayerNode, attackerNode, kind);

            NHangingRangedAttackVfx? vfx = kind switch
            {
                HangingAttackKind.WormSilkBite => NHangingRangedAttackVfx.SpawnWormSilkDart(
                    vfxParent,
                    muzzle,
                    impact,
                    attackerNode.Entity?.Monster is ThingsHangingWorm { UseMossSkin: true }),
                HangingAttackKind.CocoonBungeeSlam => NHangingRangedAttackVfx.SpawnCocoonSilkMortar(
                    vfxParent,
                    muzzle,
                    impact),
                HangingAttackKind.MothHoverBite => NHangingRangedAttackVfx.SpawnBloodwingQuill(
                    vfxParent,
                    muzzle,
                    impact,
                    shotIndex: i),
                HangingAttackKind.MothRazorSwoop => NHangingRangedAttackVfx.SpawnBloodwingRazorWave(
                    vfxParent,
                    muzzle,
                    impact),
                _ => null,
            };

            if (vfx == null)
                continue;

            vfx.SetTimeScale(timeScale);
            float overshoot = Math.Clamp(elapsed - launchTime, 0f, vfx.FlightDuration * 0.45f);
            if (overshoot > 0.0005f)
                vfx.AdvanceInitialElapsed(overshoot);

            spawned ??= new List<NHangingRangedAttackVfx>(1);
            spawned.Add(vfx);
        }

        return (IReadOnlyList<NHangingRangedAttackVfx>?)spawned ?? Array.Empty<NHangingRangedAttackVfx>();
    }

    /// <summary>
    /// Executes a complete live zero-detachment branch-anchored ranged hanging attack in combat:
    /// drives the multi-bone Spine animation, synchronized elastic branch spring recoil, subtle
    /// ground shadow breathing, and gameplay-honest ranged projectile/razor-wave launches arriving
    /// at the exact Spine hit timestamps while invoking <paramref name="onHitAsync"/>.
    /// Immediately invokes <paramref name="onHitAsync"/> in headless, <see cref="TestMode"/>,
    /// <see cref="NonInteractiveMode"/>, or <see cref="FastModeType.Instant"/> runs.
    /// </summary>
    public static async Task ExecuteAttackAsync(
        MonsterModel monster,
        IReadOnlyList<Creature> targets,
        HangingAttackKind kind,
        string animTrigger,
        string? attackSfx,
        Func<Task> onHitAsync,
        float branchRecoilStrength = 1.0f)
    {
        Creature? attacker = monster.Creature;
        if (attacker == null || attacker.IsDead || CombatManager.Instance.IsOverOrEnding)
            return;

        FastModeType fastMode = SaveManager.Instance?.PrefsSave?.FastMode ?? FastModeType.Normal;
        if (TestMode.IsOn ||
            NonInteractiveMode.IsActive ||
            fastMode == FastModeType.Instant ||
            string.Equals(DisplayServer.GetName(), "headless", StringComparison.OrdinalIgnoreCase))
        {
            if (!string.IsNullOrEmpty(attackSfx))
                SfxCmd.Play(attackSfx);
            await onHitAsync();
            return;
        }

        NCombatRoom? combatRoom = NCombatRoom.Instance;
        if (combatRoom == null || !GodotObject.IsInstanceValid(combatRoom))
        {
            if (!string.IsNullOrEmpty(attackSfx))
                SfxCmd.Play(attackSfx);
            await onHitAsync();
            return;
        }

        NCreature? attackerNode = combatRoom.GetCreatureNode(attacker);
        NHangingCreatureVisuals? visuals = attackerNode?.Visuals as NHangingCreatureVisuals;
        SceneTree? tree = attackerNode?.GetTree();
        if (attackerNode == null || !GodotObject.IsInstanceValid(attackerNode) || !attackerNode.IsInsideTree() ||
            visuals == null || !GodotObject.IsInstanceValid(visuals) ||
            tree == null)
        {
            if (!string.IsNullOrEmpty(attackSfx))
                SfxCmd.Play(attackSfx);
            await onHitAsync();
            return;
        }

        Creature? visualTarget = ResolveVisualTarget(attacker, targets);
        NCreature? targetPlayerNode = visualTarget != null
            ? combatRoom.GetCreatureNode(visualTarget)
            : null;
        Vector2 targetLocalOffset = ComputeTargetOffset(kind, attackerNode, targetPlayerNode);

        NHangingBranchEncounterVisuals? branch = NHangingBranchEncounterVisuals.FindActive();
        Node? vfxParent = ResolveVfxParent(combatRoom, branch, attackerNode);
        string? slotName = attacker.SlotName;

        float totalDuration = GetTotalDuration(kind);
        float hitTime = GetHitTime(kind);
        float holdEndTime = GetHoldEndTime(kind);
        float speedScale = fastMode == FastModeType.Fast ? FastModeTimeScale : 1.0f;

        Task? hitTask = null;

        try
        {
            if (!string.IsNullOrEmpty(attackSfx))
                SfxCmd.Play(attackSfx);

            await CreatureCmd.TriggerAnim(attacker, animTrigger, 0f);
            if (!GodotObject.IsInstanceValid(visuals))
            {
                if (attacker.IsAlive && !CombatManager.Instance.IsOverOrEnding)
                    await onHitAsync();
                return;
            }

            if (speedScale > 1.01f && visuals.SpineBody != null && GodotObject.IsInstanceValid(visuals.SpineBody.BoundObject))
            {
                using (Sts2VersionSeam.TrackEntryScope(visuals.SpineBody.TryGetAnimationState()?.GetCurrent(0), out MegaTrackEntry? track))
                {
                    track?.SetTimeScale(speedScale);
                }
            }

            ApplyVisualSample(visuals, branch, slotName, kind, Evaluate(kind, 0f, targetLocalOffset));

            float elapsed = 0f;
            int postHitFrames = 0;
            const int maxUnblockedFrames = 360;

            while (elapsed < totalDuration)
            {
                if (attacker.IsDead || CombatManager.Instance.IsOverOrEnding ||
                    !GodotObject.IsInstanceValid(attackerNode) || !attackerNode.IsInsideTree() ||
                    !GodotObject.IsInstanceValid(visuals))
                {
                    break;
                }

                await tree.ToSignal(tree, SceneTree.SignalName.ProcessFrame);

                if (attacker.IsDead || CombatManager.Instance.IsOverOrEnding ||
                    !GodotObject.IsInstanceValid(attackerNode) || !attackerNode.IsInsideTree() ||
                    !GodotObject.IsInstanceValid(visuals))
                {
                    break;
                }

                double rawDt = attackerNode.GetProcessDeltaTime();
                float dt = rawDt > 0.0001 ? MathF.Min((float)rawDt, 0.05f) : (1f / 60f);
                float prevElapsed = elapsed;
                float nextElapsed = MathF.Min(totalDuration, elapsed + dt * speedScale);

                if (hitTask != null && !hitTask.IsCompleted && nextElapsed > holdEndTime)
                {
                    nextElapsed = holdEndTime;
                }
                else if (postHitFrames++ >= maxUnblockedFrames)
                {
                    break;
                }

                elapsed = nextElapsed;
                int shotCount = ResolveShotCount(kind, attackerNode);
                TriggerChoreographyRecoil(branch, slotName, kind, prevElapsed, elapsed, branchRecoilStrength, shotCount);
                ApplyVisualSample(visuals, branch, slotName, kind, Evaluate(kind, elapsed, targetLocalOffset));
                TriggerChoreographyRangedProjectiles(
                    vfxParent,
                    attackerNode,
                    targetPlayerNode,
                    kind,
                    prevElapsed,
                    elapsed,
                    speedScale,
                    shotCount);

                if (hitTask == null && elapsed >= hitTime)
                {
                    hitTask = onHitAsync();
                }
            }

            if (hitTask != null)
            {
                await hitTask;
            }
            else if (attacker.IsAlive && !CombatManager.Instance.IsOverOrEnding)
            {
                await onHitAsync();
            }
        }
        finally
        {
            if (GodotObject.IsInstanceValid(visuals))
            {
                visuals.ClearAttackFlight();
            }
            else if (branch != null && GodotObject.IsInstanceValid(branch))
            {
                branch.ClearSilkTether(slotName);
                branch.ClearFloorShadowDynamicTracking(slotName);
            }
        }
    }

    private static Creature? ResolveVisualTarget(Creature attacker, IReadOnlyList<Creature> targets)
    {
        if (targets.Count > 0)
        {
            Creature? localTarget = LocalContext.GetMe(targets);
            if (localTarget != null && localTarget.IsAlive)
                return localTarget;

            Creature? firstAlive = targets.FirstOrDefault(t => t.IsAlive);
            if (firstAlive != null)
                return firstAlive;
        }

        return attacker.CombatState?.Players.FirstOrDefault(p => p.Creature.IsAlive)?.Creature;
    }

    private static float EvaluateBranchFloorHeightFactor(HangingAttackKind kind, float elapsed)
    {
        float duration = GetTotalDuration(kind);
        float t = Math.Clamp(elapsed, 0f, duration);
        if (t <= 0f || t >= duration)
            return 0.38f;

        // Subtle shadow breathing centered at 0.38 so rest scale (0.88 + 0.34*0.38 ~= 1.01)
        // blends seamlessly with NHangingBranchEncounterVisuals while dipping gently on recoil.
        float pulse = kind switch
        {
            HangingAttackKind.WormSilkBite =>
                -0.045f * SpitPulse(t, 0.22f, 0.14f, 0.10f)
                + 0.065f * MathF.Max(
                    SpitPulse(t, 0.38f, 0.06f, 0.12f),
                    MathF.Max(
                        SpitPulse(t, 0.54f, 0.06f, 0.12f),
                        SpitPulse(t, 0.70f, 0.06f, 0.16f))),

            HangingAttackKind.CocoonBungeeSlam =>
                -0.055f * SpitPulse(t, 0.22f, 0.16f, 0.10f)
                + 0.090f * SpitPulse(t, 0.42f, 0.08f, 0.26f)
                - 0.025f * SpitPulse(t, 0.76f, 0.12f, 0.20f),

            HangingAttackKind.MothHoverBite =>
                -0.040f * SpitPulse(t, 0.14f, 0.10f, 0.10f)
                + 0.055f * MathF.Max(
                    SpitPulse(t, 0.33f, 0.06f, 0.12f),
                    MathF.Max(
                        SpitPulse(t, 0.53f, 0.06f, 0.12f),
                        SpitPulse(t, 0.73f, 0.06f, 0.16f))),

            HangingAttackKind.MothRazorSwoop =>
                -0.055f * SpitPulse(t, 0.18f, 0.14f, 0.10f)
                + 0.085f * SpitPulse(t, 0.38f, 0.08f, 0.28f),

            _ => 0f,
        };

        return Math.Clamp(0.38f + pulse, 0.28f, 0.50f);
    }

    private static float SpitPulse(float t, float peakTime, float riseWidth, float fallWidth)
    {
        if (t <= peakTime - riseWidth || t >= peakTime + fallWidth)
            return 0f;

        if (t < peakTime)
        {
            float u = (t - (peakTime - riseWidth)) / riseWidth;
            return SmoothStep(u);
        }

        float d = (t - peakTime) / fallWidth;
        return 1f - SmoothStep(d);
    }

    private static float SmoothStep(float u)
    {
        float clamped = Math.Clamp(u, 0f, 1f);
        return clamped * clamped * (3f - 2f * clamped);
    }
}
