using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using MegaCrit.Sts2.Core.Entities.Players;
using MegaCrit.Sts2.Core.Random;

namespace STS2_Things.Events.Minigames;

public enum ClamPrizeKind
{
    GoldSmall = 0,
    GoldBig = 1,
    Potion = 2,
    Card = 3,
    CommonRelic = 4,
    BarnacleScrap = 5,
    RareRelic = 6,
}

public enum ClamPrizeState
{
    InTank = 0,
    InShell = 1,
    FallingSlip = 2,
    Collected = 3,
}

public enum ClamCranePhase
{
    Aiming = 0,
    Descending = 1,
    Clamping = 2,
    Ascending = 3,
    Depositing = 4,
    Done = 5,
}

public sealed class ClamPrize
{
    public int Id { get; init; }
    public ClamPrizeKind Kind { get; init; }
    public int GoldValue { get; init; }
    public int VisualVariant { get; init; }
    public float BodyRadius { get; init; }
    public float X { get; set; }
    public float Y { get; set; }
    public float Vx { get; set; }
    public float Vy { get; set; }
    public float TiltAngle { get; set; }
    public float CoreRadius { get; init; }
    public float GrazeRadius { get; init; }
    public float SlipChance { get; init; }
    public ClamPrizeState State { get; set; } = ClamPrizeState.InTank;
}

public sealed record ThingsClamClawOutcome(
    int GoldAmount,
    int PotionCount,
    int CardCount,
    int CommonRelicCount,
    int RareRelicCount,
    int GrabsUsed,
    int SlippedCount)
{
    public bool HasAnyLoot => GoldAmount > 0 || PotionCount > 0 || CardCount > 0 || CommonRelicCount > 0 || RareRelicCount > 0;
}

/// <summary>
/// Pure-logic deterministic physics and state controller for the Underdocks (Act 1B)
/// Sewer Clam Claw Machine ("蚌口夹珍 / Clam Claw Crane").
/// 15 hand-painted prizes settle under real 2D gravity &amp; circle-stacking into a shallow
/// 2-layer arcade claw-machine mound at the bottom of the flooded pit with guaranteed
/// Relic reachability and direct player horizontal steering.
/// </summary>
public sealed class ClamClawMinigame
{
    public const int Tier1GoldCost = 15;
    public const int Tier1Grabs = 2;
    public const int Tier2GoldCost = 30;
    public const int Tier2Grabs = 4;
    public const int Tier3GoldCost = 45;
    public const int Tier3Grabs = 6;
    public const int RelicFallbackGold = 45;
    public const int RareRelicFallbackGold = 80;

    public const int TotalPrizeCount = 15;

    public const float TankWidth = 630f;
    public const float TankHeight = 630f;
    public const float PileLeftX = 32f;
    public const float PileRightX = 598f;
    public const float PileFloorY = 608f;
    public const float MinCraneX = 64f;
    public const float MaxCraneX = 566f;
    public const float RestCraneY = 76f;
    public const float FloorCraneY = 568f;

    private const float SteerSpeed = 240f;
    private const float MaxSwayOffsetX = 11f;
    private const float SwaySpringOmega = 17.0f;
    private const float SwayDampingRatio = 0.80f;
    private const float DescendSpeed = 395f;
    private const float AscendSpeed = 255f;
    private const float ClampDuration = 0.34f;
    private const float DepositDuration = 0.42f;
    private const float FixedStepDt = 1f / 60f;
    private const float PileGravity = 820f;

    private readonly Rng _rng;
    private readonly List<ClamPrize> _prizes = [];
    private readonly TaskCompletionSource<ThingsClamClawOutcome> _completion = new(TaskCreationOptions.RunContinuationsAsynchronously);

    private float _elapsed;
    private float _horizontalInput;
    private float? _pointerTargetX;
    private float _swayVelocity;
    private float _phaseTimer;
    private float _targetDescendY = FloorCraneY;
    private bool _willSlip;
    private float _slipTriggerY;
    private float _accumulator;
    private bool _isFastForwarding;

    public Player Owner { get; }
    public int MaxGrabs { get; }
    public int GrabsRemaining { get; private set; }
    public int GrabsUsed { get; private set; }
    public int SlippedCount { get; private set; }
    public bool IsComplete { get; private set; }

    public ClamCranePhase Phase { get; private set; } = ClamCranePhase.Aiming;
    public float CraneX { get; private set; } = TankWidth * 0.5f;
    public float CraneY { get; private set; } = RestCraneY;

    /// <summary>
    /// Subtle spring-damped pendulum lag of the hanging Sewer Clam relative to CraneX (clamped to ±11px).
    /// Moving induces a small opposite lag; pausing damps it back to 0 within ~0.25s.
    /// </summary>
    public float SwayOffsetX { get; private set; }

    /// <summary>
    /// Exact horizontal X coordinate of the hanging Sewer Clam jaws and vertical drop column.
    /// </summary>
    public float EffectiveDropX => Math.Clamp(CraneX + SwayOffsetX, MinCraneX, MaxCraneX);

    /// <summary>
    /// Normalized opening factor of the Sewer Clam's upper and lower hinged shells:
    /// 0.0 = snapped shut, 1.0 = wide open jaws.
    /// </summary>
    public float ShellOpenAmount { get; private set; } = 0.14f;

    /// <summary>
    /// Subtle horizontal sway tilt (radians) of the hanging Sewer Clam visual.
    /// </summary>
    public float SwayAngle { get; private set; }

    /// <summary>
    /// Alias for <see cref="SwayAngle"/> preserved for rendering compatibility.
    /// </summary>
    public float ClamSwayAngle => SwayAngle;

    public ClamPrize? HeldPrize { get; private set; }
    public int CollectedGold { get; private set; }
    public int CollectedPotions { get; private set; }
    public int CollectedCards { get; private set; }
    public int CollectedCommonRelics { get; private set; }
    public int CollectedRareRelics { get; private set; }
    public bool SpawnedRareRelic { get; private set; }
    public string LastFeedbackKey { get; private set; } = "THINGS_CLAM_CLAW.ui.statusReady";
    public int LastFeedbackValue { get; private set; }

    public IReadOnlyList<ClamPrize> Prizes => _prizes;
    public Task<ThingsClamClawOutcome> CompletionTask => _completion.Task;

    public event Action? StateChanged;
    public event Action? ClawDropped;
    public event Action<bool>? ClawClamped;
    public event Action? ClawAscendStarted;
    public event Action? PrizeSlipped;
    public event Action<ClamPrizeKind>? PrizeCollected;

    public ClamClawMinigame(Player owner, Rng rng, int maxGrabs)
    {
        Owner = owner;
        _rng = rng;
        MaxGrabs = Math.Clamp(maxGrabs, 1, 6);
        GrabsRemaining = MaxGrabs;
        GenerateTankLayout();
    }

    private void GenerateTankLayout()
    {
        _prizes.Clear();

        // Build a shallow 15-prize (max 2-layer) Act 1 claw-machine pit across the 566px floor:
        // - Bottom bed (9 slots): 1 Relic (70% Common / 30% Rare), 2 GoldBig, 2 Card, 2 Potion, 2 GoldSmall.
        // - Upper sparse crest (6 slots): 1 GoldBig, 1 Potion, 2 GoldSmall, 2 BarnacleScrap.
        SpawnedRareRelic = _rng.NextFloat() < 0.30f;
        ClamPrizeKind relicKind = SpawnedRareRelic ? ClamPrizeKind.RareRelic : ClamPrizeKind.CommonRelic;

        var bottomBedKinds = new List<ClamPrizeKind>
        {
            relicKind,
            ClamPrizeKind.GoldBig,
            ClamPrizeKind.GoldBig,
            ClamPrizeKind.Card,
            ClamPrizeKind.Card,
            ClamPrizeKind.Potion,
            ClamPrizeKind.Potion,
            ClamPrizeKind.GoldSmall,
            ClamPrizeKind.GoldSmall,
        };
        Shuffle(bottomBedKinds);

        var upperCrestKinds = new List<ClamPrizeKind>
        {
            ClamPrizeKind.GoldBig,
            ClamPrizeKind.Potion,
            ClamPrizeKind.GoldSmall,
            ClamPrizeKind.GoldSmall,
            ClamPrizeKind.BarnacleScrap,
            ClamPrizeKind.BarnacleScrap,
        };
        Shuffle(upperCrestKinds);

        int nextId = 1;
        // 1. Bottom bed: 9 slots spread cleanly across x = 64..566
        const float bedStartX = MinCraneX;
        const float bedStepX = (MaxCraneX - MinCraneX) / 8f;
        for (int i = 0; i < bottomBedKinds.Count; i++)
        {
            float sx = bedStartX + i * bedStepX + _rng.NextFloat(-7f, 7f);
            float sy = 576f + _rng.NextFloat(-4f, 4f);
            _prizes.Add(CreatePrize(nextId++, bottomBedKinds[i], sx, sy, i));
        }

        // 2. Upper sparse crest: 6 slots placed cleanly above the bottom bed
        const float crestStartX = 100f;
        const float crestStepX = (530f - crestStartX) / 5f;
        for (int i = 0; i < upperCrestKinds.Count; i++)
        {
            float sx = crestStartX + i * crestStepX + _rng.NextFloat(-14f, 14f);
            float sy = 512f + _rng.NextFloat(-8f, 6f);
            _prizes.Add(CreatePrize(nextId++, upperCrestKinds[i], sx, sy, i));
        }

        // Deterministically settle the 15-prize shallow pile under gravity onto the pit floor
        for (int tick = 0; tick < 180; tick++)
            StepPilePhysics(FixedStepDt, isInitialSettle: true);

        // Hard reachability guarantee: ensure the mystery Relic has at most 1 direct upper blocker
        // (and zero borderline 2nd upper neighbor that could slide into the column when blocker #1 is lifted).
        ClamPrize relic = _prizes.First(p => p.Kind == ClamPrizeKind.CommonRelic || p.Kind == ClamPrizeKind.RareRelic);
        for (int pass = 0; pass < 24; pass++)
        {
            List<ClamPrize> directBlockers = GetColumnBlockers(relic, extraMargin: 0f);
            List<ClamPrize> nearBlockers = GetColumnBlockers(relic, extraMargin: 8f);
            if (directBlockers.Count <= 1 && nearBlockers.Count <= 1)
                break;

            List<ClamPrize> excess = directBlockers.Count > 1
                ? directBlockers.Skip(1).ToList()
                : nearBlockers.Where(b => directBlockers.Count == 0 || b != directBlockers[0]).ToList();

            foreach (ClamPrize b in excess)
            {
                float targetX = FindWidestOpenCrestX(b, avoidX: relic.X, minAvoidDist: 105f);
                b.X = targetX;
                b.Y = 474f;
                b.Vx = 0f;
                b.Vy = 0f;
            }

            for (int tick = 0; tick < 25; tick++)
                StepPilePhysics(FixedStepDt, isInitialSettle: true);
        }

        // Final mathematical safety guarantee: if still > 1 direct blocker, swap the Relic upward onto layer 1
        List<ClamPrize> remainingBlockers = GetColumnBlockers(relic, extraMargin: 0f);
        if (remainingBlockers.Count > 1)
        {
            ClamPrize topBlocker = remainingBlockers.OrderBy(b => b.Y).First();
            (relic.X, topBlocker.X) = (topBlocker.X, relic.X);
            (relic.Y, topBlocker.Y) = (topBlocker.Y, relic.Y);
            relic.Vx = 0f;
            relic.Vy = 0f;
            topBlocker.Vx = 0f;
            topBlocker.Vy = 0f;
            for (int tick = 0; tick < 25; tick++)
                StepPilePhysics(FixedStepDt, isInitialSettle: true);

            if (GetColumnBlockers(relic, extraMargin: 0f).Count > 1)
            {
                relic.X = FindWidestOpenCrestX(relic, avoidX: null, minAvoidDist: 0f);
                relic.Y = 468f;
                relic.Vx = 0f;
                relic.Vy = 0f;
                for (int tick = 0; tick < 15; tick++)
                    StepPilePhysics(FixedStepDt, isInitialSettle: true);
            }
        }

        // Zero residual micro-velocities so the initial mound starts calm and grounded
        foreach (ClamPrize p in _prizes)
        {
            p.Vx = 0f;
            p.Vy = 0f;
        }
    }

    /// <summary>
    /// Counts direct upper blockers currently above the Relic box using the exact reachability criterion
    /// (other InTank prize b with b.Y &lt; relic.Y - 4 and |b.X - relic.X| &lt;= b.GrazeRadius).
    /// </summary>
    public int CountRelicDirectBlockers()
    {
        ClamPrize? relic = _prizes.FirstOrDefault(p =>
            (p.Kind == ClamPrizeKind.CommonRelic || p.Kind == ClamPrizeKind.RareRelic) &&
            p.State == ClamPrizeState.InTank);
        if (relic == null)
            return 0;

        int count = 0;
        foreach (ClamPrize b in _prizes)
        {
            if (b == relic || b.State != ClamPrizeState.InTank)
                continue;
            if (b.Y < relic.Y - 4f && MathF.Abs(b.X - relic.X) <= b.GrazeRadius)
                count++;
        }
        return count;
    }

    private List<ClamPrize> GetColumnBlockers(ClamPrize target, float extraMargin)
    {
        return _prizes
            .Where(b => b != target
                && b.State == ClamPrizeState.InTank
                && b.Y < target.Y
                && MathF.Abs(b.X - target.X) <= b.GrazeRadius + extraMargin)
            .OrderBy(b => MathF.Abs(b.X - target.X))
            .ThenBy(b => b.Y)
            .ToList();
    }

    private float FindWidestOpenCrestX(ClamPrize moving, float? avoidX, float minAvoidDist)
    {
        float bestX = avoidX.HasValue && avoidX.Value < TankWidth * 0.5f ? MaxCraneX - 30f : MinCraneX + 30f;
        float bestScore = -1f;

        for (float candX = MinCraneX + 12f; candX <= MaxCraneX - 12f; candX += 8f)
        {
            if (avoidX.HasValue && MathF.Abs(candX - avoidX.Value) < minAvoidDist)
                continue;

            float minDistToUpper = float.PositiveInfinity;
            foreach (ClamPrize other in _prizes)
            {
                if (other == moving || other.State != ClamPrizeState.InTank || other.Y >= 548f)
                    continue;
                float d = MathF.Abs(candX - other.X);
                if (d < minDistToUpper)
                    minDistToUpper = d;
            }

            float wallMargin = MathF.Min(candX - MinCraneX, MaxCraneX - candX);
            float score = float.IsPositiveInfinity(minDistToUpper)
                ? 200f + wallMargin * 0.25f
                : minDistToUpper + wallMargin * 0.05f;

            if (score > bestScore)
            {
                bestScore = score;
                bestX = candX;
            }
        }

        return Math.Clamp(bestX, MinCraneX + 10f, MaxCraneX - 10f);
    }

    private ClamPrize CreatePrize(int id, ClamPrizeKind kind, float x, float y, int variantSeed)
    {
        (int gold, float bodyR, float slipChance) = kind switch
        {
            ClamPrizeKind.RareRelic => (0, 32f, 0.22f),
            ClamPrizeKind.CommonRelic => (0, 32f, 0.22f),
            ClamPrizeKind.GoldBig => (_rng.NextInt(32, 41), 30f, 0.18f),
            ClamPrizeKind.Card => (0, 29f, 0.18f),
            ClamPrizeKind.Potion => (0, 29f, 0.15f),
            ClamPrizeKind.GoldSmall => (_rng.NextInt(18, 25), 26f, 0.12f),
            ClamPrizeKind.BarnacleScrap => (_rng.NextInt(8, 13), 27f, 0.12f),
            _ => (0, 28f, 0.15f),
        };

        float coreR = MathF.Round(bodyR * 0.85f);
        float grazeR = bodyR + 3f;
        float clampedX = Math.Clamp(x, PileLeftX + bodyR, PileRightX - bodyR);
        return new ClamPrize
        {
            Id = id,
            Kind = kind,
            GoldValue = gold,
            VisualVariant = variantSeed & 1,
            BodyRadius = bodyR,
            X = clampedX,
            Y = Math.Min(y, PileFloorY - bodyR),
            TiltAngle = _rng.NextFloat(-0.24f, 0.24f),
            CoreRadius = coreR,
            GrazeRadius = grazeR,
            SlipChance = slipChance,
        };
    }

    private void StepPilePhysics(float dt, bool isInitialSettle = false)
    {
        // 1. Gravity integration for all prizes resting/tumbling in the pit
        for (int i = 0; i < _prizes.Count; i++)
        {
            ClamPrize p = _prizes[i];
            if (p.State != ClamPrizeState.InTank && p.State != ClamPrizeState.FallingSlip)
                continue;

            p.Vy += PileGravity * dt;
            if (p.State == ClamPrizeState.FallingSlip)
            {
                // Preserve gentle sideways drift while a slipped prize arcs onto an open pocket
                p.Vx *= 0.975f;
                p.Vy *= 0.99f;
            }
            else
            {
                // Stronger horizontal underwater drag during live play to prevent lateral avalanches
                p.Vx *= isInitialSettle ? 0.86f : 0.76f;
                p.Vy *= isInitialSettle ? 0.95f : 0.97f;
            }
            p.X += p.Vx * dt;
            p.Y += p.Vy * dt;

            // Gentle natural rolling tilt when sliding laterally
            if (MathF.Abs(p.Vx) > 10f)
                p.TiltAngle = Math.Clamp(p.TiltAngle + p.Vx * dt * 0.006f, -0.36f, 0.36f);
        }

        // 2. Iterative circle-to-circle stacking + pit wall & floor containment
        int iterations = isInitialSettle ? 5 : 4;
        for (int iter = 0; iter < iterations; iter++)
        {
            for (int i = 0; i < _prizes.Count; i++)
            {
                ClamPrize a = _prizes[i];
                if (a.State != ClamPrizeState.InTank && a.State != ClamPrizeState.FallingSlip)
                    continue;

                for (int j = i + 1; j < _prizes.Count; j++)
                {
                    ClamPrize b = _prizes[j];
                    if (b.State != ClamPrizeState.InTank && b.State != ClamPrizeState.FallingSlip)
                        continue;

                    float dx = b.X - a.X;
                    float dy = b.Y - a.Y;
                    // Allow snug 0.92 overlap factor so sprites visually nestle tightly in a real claw pile
                    float minDist = (a.BodyRadius + b.BodyRadius) * 0.92f;
                    float distSq = dx * dx + dy * dy;
                    if (distSq >= minDist * minDist)
                        continue;

                    float dist = MathF.Sqrt(distSq);
                    float nx;
                    float ny;
                    if (dist < 0.001f)
                    {
                        nx = ((a.Id + b.Id) % 2 == 0) ? 0.6f : -0.6f;
                        ny = -0.8f;
                        dist = 0.001f;
                    }
                    else
                    {
                        nx = dx / dist;
                        ny = dy / dist;
                    }

                    float overlap = (minDist - dist) * 0.52f;
                    // Grounded floor prizes carry high inertia during live play so lifting an upper blocker
                    // leaves a true open pocket instead of collapsing neighbors into the hole.
                    bool aFloor = a.Y >= PileFloorY - a.BodyRadius - 2f;
                    bool bFloor = b.Y >= PileFloorY - b.BodyRadius - 2f;
                    float aWeight;
                    if (!isInitialSettle && aFloor != bFloor)
                        aWeight = aFloor ? 0.10f : 0.90f;
                    else
                        aWeight = a.Y > b.Y ? 0.30f : 0.70f;
                    float bWeight = 1f - aWeight;

                    float horizPosScale = (!isInitialSettle
                        && a.State == ClamPrizeState.InTank
                        && b.State == ClamPrizeState.InTank
                        && MathF.Abs(a.Vy) < 28f
                        && MathF.Abs(b.Vy) < 28f)
                        ? 0.55f
                        : 1.0f;

                    a.X -= nx * overlap * aWeight * 2f * horizPosScale;
                    a.Y -= ny * overlap * aWeight * 2f;
                    b.X += nx * overlap * bWeight * 2f * horizPosScale;
                    b.Y += ny * overlap * bWeight * 2f;

                    // Dampen relative velocity along collision normal (gentler lateral impulse during live play)
                    float rvx = b.Vx - a.Vx;
                    float rvy = b.Vy - a.Vy;
                    float vn = rvx * nx + rvy * ny;
                    if (vn < 0f)
                    {
                        float impulse = -vn * 0.52f;
                        float horizImpScale = isInitialSettle ? 0.55f : 0.25f;
                        a.Vx -= nx * impulse * aWeight * horizImpScale;
                        a.Vy -= ny * impulse * aWeight;
                        b.Vx += nx * impulse * bWeight * horizImpScale;
                        b.Vy += ny * impulse * bWeight;
                    }
                }
            }

            // Constrain against tank floor & side walls
            for (int i = 0; i < _prizes.Count; i++)
            {
                ClamPrize p = _prizes[i];
                if (p.State != ClamPrizeState.InTank && p.State != ClamPrizeState.FallingSlip)
                    continue;

                float minX = PileLeftX + p.BodyRadius;
                float maxX = PileRightX - p.BodyRadius;
                float maxY = PileFloorY - p.BodyRadius;

                if (p.X < minX)
                {
                    p.X = minX;
                    if (p.Vx < 0f) p.Vx = -p.Vx * 0.15f;
                }
                else if (p.X > maxX)
                {
                    p.X = maxX;
                    if (p.Vx > 0f) p.Vx = -p.Vx * 0.15f;
                }

                if (p.Y > maxY)
                {
                    p.Y = maxY;
                    if (p.Vy > 0f) p.Vy = 0f;
                    p.Vx *= isInitialSettle ? 0.72f : (p.State == ClamPrizeState.FallingSlip ? 0.65f : 0.45f);
                }
            }
        }

        // 3. Settle FallingSlip prizes back into InTank once they land on the floor or pile
        for (int i = 0; i < _prizes.Count; i++)
        {
            ClamPrize p = _prizes[i];
            if (p.State == ClamPrizeState.FallingSlip && p.Y >= 395f && MathF.Abs(p.Vy) < 38f)
            {
                p.State = ClamPrizeState.InTank;
            }
            else if (p.State == ClamPrizeState.InTank && MathF.Abs(p.Vx) < 10f && MathF.Abs(p.Vy) < 18f)
            {
                p.Vx = 0f;
            }
        }
    }

    /// <summary>
    /// Sets horizontal keyboard steering axis (-1..+1). Non-zero keyboard input overrides mouse target.
    /// </summary>
    public void SetHorizontalInput(float axis)
    {
        _horizontalInput = Math.Clamp(axis, -1f, 1f);
        if (MathF.Abs(_horizontalInput) > 0.01f)
            _pointerTargetX = null;
    }

    /// <summary>
    /// Sets mouse-hover horizontal target inside tank coordinates (or null to release pointer steering).
    /// </summary>
    public void SetPointerTargetX(float? targetX)
    {
        _pointerTargetX = targetX.HasValue ? Math.Clamp(targetX.Value, MinCraneX, MaxCraneX) : null;
    }

    /// <summary>
    /// Deterministic probe/test helper: snaps CraneX directly to x and zeroes pendulum sway.
    /// </summary>
    public void SetCraneXForTest(float x)
    {
        CraneX = Math.Clamp(x, MinCraneX, MaxCraneX);
        _horizontalInput = 0f;
        _pointerTargetX = null;
        SwayOffsetX = 0f;
        _swayVelocity = 0f;
        SwayAngle = 0f;
    }

    /// <summary>
    /// Previews the exact prize that will be intercepted if the clam drops right now from <see cref="EffectiveDropX"/>,
    /// using the identical topmost |p.X - dropX| &lt;= p.GrazeRadius rule as <see cref="ClamCranePhase.Descending"/>.
    /// </summary>
    public (ClamPrize? Prize, bool IsCoreLock, float Offset) PreviewDropTarget()
    {
        float dropX = EffectiveDropX;
        ClamPrize? best = null;
        foreach (ClamPrize p in _prizes)
        {
            if (p.State != ClamPrizeState.InTank)
                continue;
            if (MathF.Abs(p.X - dropX) <= p.GrazeRadius)
            {
                if (best == null || p.Y < best.Y)
                    best = p;
            }
        }

        if (best == null)
            return (null, false, float.PositiveInfinity);

        float offset = MathF.Abs(best.X - dropX);
        return (best, offset <= best.CoreRadius, offset);
    }

    /// <summary>
    /// Returns the topmost prize currently intersecting the claw's vertical drop column (used for aim highlight).
    /// </summary>
    public ClamPrize? PeekAlignedPrize() => PreviewDropTarget().Prize;

    public bool CanDrop() => !IsComplete && Phase == ClamCranePhase.Aiming && GrabsRemaining > 0;

    /// <summary>
    /// Drops the Sewer Clam straight down from the exact telegraphed <see cref="EffectiveDropX"/> line.
    /// </summary>
    public bool TryDrop()
    {
        if (!CanDrop())
            return false;

        // Lock CraneX to the exact telegraphed drop line and clear horizontal pendulum offset
        CraneX = EffectiveDropX;
        SwayOffsetX = 0f;
        _swayVelocity = 0f;

        GrabsRemaining--;
        GrabsUsed++;
        Phase = ClamCranePhase.Descending;
        _phaseTimer = 0f;
        HeldPrize = null;
        _willSlip = false;
        _targetDescendY = FloorCraneY;
        LastFeedbackKey = "THINGS_CLAM_CLAW.ui.statusDropping";
        LastFeedbackValue = 0;
        ClawDropped?.Invoke();
        StateChanged?.Invoke();
        return true;
    }

    public bool TryDropClaw() => TryDrop();

    /// <summary>
    /// Deterministic test/accessibility helper: snaps the hoist to x (zero sway) and drops the Sewer Clam immediately.
    /// </summary>
    public bool DropAtX(float x)
    {
        if (!CanDrop())
            return false;
        SetCraneXForTest(x);
        return TryDrop();
    }

    public void Advance(float deltaSeconds)
    {
        if (deltaSeconds <= 0f)
            return;
        _accumulator += Math.Min(deltaSeconds, 0.1f);
        while (_accumulator >= FixedStepDt)
        {
            _accumulator -= FixedStepDt;
            StepFixed(FixedStepDt);
        }
    }

    /// <summary>
    /// Steps the crane and any falling/tumbling prizes until the crane returns to Aiming or Done.
    /// </summary>
    public void StepUntilIdle(int maxTicks = 1200)
    {
        _isFastForwarding = true;
        try
        {
            for (int i = 0; i < maxTicks; i++)
            {
                StepFixed(FixedStepDt);
                bool anyFalling = _prizes.Any(p => p.State == ClamPrizeState.FallingSlip);
                if ((Phase == ClamCranePhase.Aiming || Phase == ClamCranePhase.Done) && !anyFalling)
                    break;
            }
        }
        finally
        {
            _isFastForwarding = false;
        }
    }

    private float ChooseSlipDirection(ClamPrize slipped)
    {
        float minWallX = PileLeftX + slipped.BodyRadius;
        float maxWallX = PileRightX - slipped.BodyRadius;
        if (slipped.X < minWallX + 85f)
            return 1f;
        if (slipped.X > maxWallX - 85f)
            return -1f;

        // Measure genuine horizontal runway to the nearest upper-layer obstacle or wall on each side
        float leftRunway = slipped.X - minWallX;
        float rightRunway = maxWallX - slipped.X;

        foreach (ClamPrize p in _prizes)
        {
            if (p == slipped || p.State != ClamPrizeState.InTank || p.Y >= 548f)
                continue;
            float dx = p.X - slipped.X;
            if (dx < 0f)
                leftRunway = MathF.Min(leftRunway, -dx - (slipped.BodyRadius + p.BodyRadius) * 0.5f);
            else if (dx > 0f)
                rightRunway = MathF.Min(rightRunway, dx - (slipped.BodyRadius + p.BodyRadius) * 0.5f);
        }

        if (MathF.Abs(leftRunway - rightRunway) > 4f)
            return leftRunway > rightRunway ? -1f : 1f;

        return slipped.X <= TankWidth * 0.5f ? 1f : -1f;
    }

    private void StepFixed(float dt)
    {
        _elapsed += dt;

        // 1. Live 2D gravity pile physics so remaining prizes naturally settle when one is lifted
        StepPilePhysics(dt, isInitialSettle: false);

        // 2. Step the Sewer Clam crane state machine
        switch (Phase)
        {
            case ClamCranePhase.Aiming:
            {
                float prevCraneX = CraneX;
                if (MathF.Abs(_horizontalInput) > 0.01f)
                {
                    CraneX = Math.Clamp(CraneX + _horizontalInput * SteerSpeed * dt, MinCraneX, MaxCraneX);
                }
                else if (_pointerTargetX.HasValue)
                {
                    CraneX = MoveTowards(CraneX, _pointerTargetX.Value, SteerSpeed * dt);
                }

                float actualVx = (CraneX - prevCraneX) / dt;
                float targetSway = Math.Clamp((-actualVx / SteerSpeed) * 9.5f, -MaxSwayOffsetX, MaxSwayOffsetX);
                float springAccel = (targetSway - SwayOffsetX) * (SwaySpringOmega * SwaySpringOmega)
                    - _swayVelocity * (2f * SwayDampingRatio * SwaySpringOmega);
                _swayVelocity += springAccel * dt;
                SwayOffsetX = Math.Clamp(SwayOffsetX + _swayVelocity * dt, -MaxSwayOffsetX, MaxSwayOffsetX);
                if (MathF.Abs(targetSway) < 0.01f && MathF.Abs(SwayOffsetX) < 0.08f && MathF.Abs(_swayVelocity) < 0.5f)
                {
                    SwayOffsetX = 0f;
                    _swayVelocity = 0f;
                }

                CraneY = RestCraneY;
                ShellOpenAmount = MoveTowards(ShellOpenAmount, 0.16f + 0.04f * MathF.Sin(_elapsed * 3.0f), dt * 2.4f);
                SwayAngle = -SwayOffsetX / 72f;
                break;
            }

            case ClamCranePhase.Descending:
            {
                CraneY += DescendSpeed * dt;
                ShellOpenAmount = MoveTowards(ShellOpenAmount, 1.0f, dt * 3.6f);
                SwayOffsetX = MoveTowards(SwayOffsetX, 0f, dt * 60f);
                SwayAngle = MoveTowards(SwayAngle, 0f, dt * 2.5f);

                // Check contact against topmost intersecting prize at jaw depth (CraneY + 24)
                ClamPrize? contact = null;
                float jawY = CraneY + 24f;
                foreach (ClamPrize p in _prizes)
                {
                    if (p.State != ClamPrizeState.InTank)
                        continue;
                    if (MathF.Abs(p.X - CraneX) <= p.GrazeRadius && jawY >= p.Y - 10f)
                    {
                        if (contact == null || p.Y < contact.Y)
                            contact = p;
                    }
                }

                if (contact != null || CraneY >= _targetDescendY)
                {
                    Phase = ClamCranePhase.Clamping;
                    _phaseTimer = 0f;
                    if (contact != null)
                    {
                        float offset = MathF.Abs(contact.X - CraneX);
                        HeldPrize = contact;
                        contact.State = ClamPrizeState.InShell;
                        contact.Vx = 0f;
                        contact.Vy = 0f;
                        if (offset <= contact.CoreRadius)
                        {
                            _willSlip = false;
                            LastFeedbackKey = "THINGS_CLAM_CLAW.ui.statusClampedTight";
                        }
                        else
                        {
                            _willSlip = _rng.NextFloat() < contact.SlipChance;
                            _slipTriggerY = Math.Clamp(CraneY - _rng.NextFloat(165f, 225f), RestCraneY + 85f, 340f);
                            LastFeedbackKey = "THINGS_CLAM_CLAW.ui.statusClampedEdge";
                        }
                    }
                    else
                    {
                        CraneY = _targetDescendY;
                        HeldPrize = null;
                        _willSlip = false;
                        LastFeedbackKey = "THINGS_CLAM_CLAW.ui.statusMiss";
                    }
                    if (!_isFastForwarding)
                        ClawClamped?.Invoke(contact != null);
                    StateChanged?.Invoke();
                }
                break;
            }

            case ClamCranePhase.Clamping:
            {
                _phaseTimer += dt;
                float t = Math.Clamp(_phaseTimer / ClampDuration, 0f, 1f);
                // Upper and lower shells snap shut around the caught item, pulling it right inside the shell!
                ShellOpenAmount = MathF.Max(HeldPrize != null ? 0.08f : 0.0f, 1.0f - t * 1.15f);
                SwayAngle = MoveTowards(SwayAngle, 0f, dt * 3.0f);
                if (HeldPrize != null)
                {
                    HeldPrize.X = Lerp(HeldPrize.X, CraneX, Math.Min(1f, dt * 14f));
                    HeldPrize.Y = Lerp(HeldPrize.Y, CraneY + 14f, Math.Min(1f, dt * 14f));
                    HeldPrize.TiltAngle = Lerp(HeldPrize.TiltAngle, 0f, Math.Min(1f, dt * 12f));
                }
                if (_phaseTimer >= ClampDuration)
                {
                    Phase = ClamCranePhase.Ascending;
                    _phaseTimer = 0f;
                    if (!_isFastForwarding)
                        ClawAscendStarted?.Invoke();
                    StateChanged?.Invoke();
                }
                break;
            }

            case ClamCranePhase.Ascending:
            {
                CraneY -= AscendSpeed * dt;
                if (HeldPrize != null)
                {
                    HeldPrize.X = CraneX;
                    HeldPrize.Y = CraneY + 14f;
                    HeldPrize.TiltAngle = SwayAngle * 0.5f;
                    SwayAngle = _willSlip ? MathF.Sin(_elapsed * 28f) * 0.14f : MathF.Sin(_elapsed * 5f) * 0.03f;

                    if (_willSlip && CraneY <= _slipTriggerY)
                    {
                        // Edge graze pops gently upward & sideways toward open space so it loosens buried loot
                        // instead of dropping straight back into the same hole!
                        ClamPrize slipped = HeldPrize;
                        HeldPrize = null;
                        _willSlip = false;
                        SlippedCount++;
                        slipped.State = ClamPrizeState.FallingSlip;
                        float slipDir = ChooseSlipDirection(slipped);
                        slipped.Vx = slipDir * _rng.NextFloat(125f, 155f);
                        slipped.Vy = -115f;
                        ShellOpenAmount = 0.42f;
                        LastFeedbackKey = "THINGS_CLAM_CLAW.ui.statusSlipped";
                        LastFeedbackValue = 0;
                        if (!_isFastForwarding)
                            PrizeSlipped?.Invoke();
                        StateChanged?.Invoke();
                    }
                }
                else
                {
                    ShellOpenAmount = MoveTowards(ShellOpenAmount, 0.06f, dt * 2.5f);
                    SwayAngle = MoveTowards(SwayAngle, 0f, dt * 2.5f);
                }

                if (CraneY <= RestCraneY)
                {
                    CraneY = RestCraneY;
                    Phase = ClamCranePhase.Depositing;
                    _phaseTimer = 0f;
                    if (HeldPrize != null)
                    {
                        CollectPrize(HeldPrize);
                        HeldPrize = null;
                    }
                    StateChanged?.Invoke();
                }
                break;
            }

            case ClamCranePhase.Depositing:
            {
                _phaseTimer += dt;
                ShellOpenAmount = _phaseTimer < DepositDuration * 0.55f
                    ? MoveTowards(ShellOpenAmount, 0.85f, dt * 4.5f)
                    : MoveTowards(ShellOpenAmount, 0.14f, dt * 3.5f);
                SwayAngle = MoveTowards(SwayAngle, 0f, dt * 4.0f);

                if (_phaseTimer >= DepositDuration)
                {
                    bool anyLeft = _prizes.Any(p => p.State == ClamPrizeState.InTank || p.State == ClamPrizeState.FallingSlip);
                    if (GrabsRemaining <= 0 || !anyLeft)
                    {
                        Phase = ClamCranePhase.Done;
                        IsComplete = true;
                    }
                    else
                    {
                        Phase = ClamCranePhase.Aiming;
                        SwayOffsetX = 0f;
                        _swayVelocity = 0f;
                    }
                    StateChanged?.Invoke();
                }
                break;
            }

            case ClamCranePhase.Done:
            {
                ShellOpenAmount = MoveTowards(ShellOpenAmount, 0.12f, dt * 2.0f);
                SwayOffsetX = MoveTowards(SwayOffsetX, 0f, dt * 40f);
                SwayAngle = MoveTowards(SwayAngle, 0f, dt * 3.0f);
                break;
            }
        }
    }

    private void CollectPrize(ClamPrize prize)
    {
        prize.State = ClamPrizeState.Collected;
        switch (prize.Kind)
        {
            case ClamPrizeKind.GoldSmall:
            case ClamPrizeKind.GoldBig:
                CollectedGold += prize.GoldValue;
                LastFeedbackKey = "THINGS_CLAM_CLAW.ui.statusWonGold";
                LastFeedbackValue = prize.GoldValue;
                break;
            case ClamPrizeKind.BarnacleScrap:
                CollectedGold += prize.GoldValue;
                LastFeedbackKey = "THINGS_CLAM_CLAW.ui.statusWonScrap";
                LastFeedbackValue = prize.GoldValue;
                break;
            case ClamPrizeKind.Potion:
                CollectedPotions++;
                LastFeedbackKey = "THINGS_CLAM_CLAW.ui.statusWonPotion";
                LastFeedbackValue = 0;
                break;
            case ClamPrizeKind.Card:
                CollectedCards++;
                LastFeedbackKey = "THINGS_CLAM_CLAW.ui.statusWonCard";
                LastFeedbackValue = 0;
                break;
            case ClamPrizeKind.CommonRelic:
                CollectedCommonRelics++;
                LastFeedbackKey = "THINGS_CLAM_CLAW.ui.statusWonRelic";
                LastFeedbackValue = 0;
                break;
            case ClamPrizeKind.RareRelic:
                CollectedRareRelics++;
                LastFeedbackKey = "THINGS_CLAM_CLAW.ui.statusWonRareRelic";
                LastFeedbackValue = 0;
                break;
        }
        if (!_isFastForwarding)
            PrizeCollected?.Invoke(prize.Kind);
    }

    public void FinishEarly()
    {
        if (IsComplete)
            return;
        if (Phase == ClamCranePhase.Descending || Phase == ClamCranePhase.Clamping || Phase == ClamCranePhase.Ascending || Phase == ClamCranePhase.Depositing)
            StepUntilIdle();
        IsComplete = true;
        Phase = ClamCranePhase.Done;
        LastFeedbackKey = "THINGS_CLAM_CLAW.ui.statusFinished";
        StateChanged?.Invoke();
    }

    public void ConfirmExit()
    {
        if (!IsComplete)
            FinishEarly();
        _completion.TrySetResult(BuildOutcome());
    }

    public void ForceEnd()
    {
        if (_completion.Task.IsCompleted)
            return;

        if (ThingsEventMinigameSync.IsRunActive)
        {
            if (!IsComplete)
                FinishEarly();
            _completion.TrySetResult(BuildOutcome());
        }
        else
        {
            _completion.TrySetCanceled();
        }
    }

    public ThingsClamClawOutcome BuildOutcome() => new(
        CollectedGold,
        CollectedPotions,
        CollectedCards,
        CollectedCommonRelics,
        CollectedRareRelics,
        GrabsUsed,
        SlippedCount);

    private void Shuffle<T>(IList<T> items)
    {
        for (int i = items.Count - 1; i > 0; i--)
        {
            int j = _rng.NextInt(i + 1);
            (items[i], items[j]) = (items[j], items[i]);
        }
    }

    private static float MoveTowards(float current, float target, float maxDelta)
    {
        if (MathF.Abs(target - current) <= maxDelta)
            return target;
        return current + MathF.Sign(target - current) * maxDelta;
    }

    private static float Lerp(float a, float b, float t) => a + (b - a) * t;
}
