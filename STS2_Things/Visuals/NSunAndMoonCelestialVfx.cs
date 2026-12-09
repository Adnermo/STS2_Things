using System;
using System.Collections.Generic;
using Godot;
using MegaCrit.Sts2.Core.Entities.Creatures;
using MegaCrit.Sts2.Core.Helpers;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Nodes.Cards;
using MegaCrit.Sts2.Core.Nodes.Combat;
using MegaCrit.Sts2.Core.Nodes.Rooms;
using MegaCrit.Sts2.Core.TestSupport;

namespace STS2_Things.Visuals;

/// <summary>
/// Palette and optical strike style for celestial beams cast from the Sun, Moon, and Eclipse orbs.
/// </summary>
public enum CelestialBeamStyle
{
    LunarSilver = 0,
    LunarFrost = 1,
    LunarBlood = 2,
    SolarGold = 3,
    SolarZenith = 4,
    EclipseUmbral = 5,
    DiamondRingSlash = 6,
}

/// <summary>
/// Lightweight procedural 2D spatial causal VFX linking the colossal sky orbs of the
/// Sun &amp; Moon boss stage directly to player targets and hand cards.
/// Rendered strictly via additive <c>_Draw()</c> polygons with pre-allocated scratch buffers
/// (zero custom shaders, zero per-frame heap allocations, auto <c>QueueFree()</c>) and full
/// deterministic progress stepping for offscreen preview capture.
/// </summary>
public partial class NSunAndMoonCelestialVfx : Node2D
{
    private enum EffectKind
    {
        Beam = 0,
        MeltSpark = 1,
        AshFeedback = 2,
        FrostWind = 3,
        EclipseUnbinding = 4,
    }

    private readonly record struct UnbindingMoteSeed(
        bool IsSun,
        float Delay,
        float Lifetime,
        float SpawnPathFrac,
        float SpawnOffsetY,
        float DriftX,
        float RiseY,
        float SwayAmp,
        float SwayFreq,
        float Phase,
        float Size,
        float TwinkleFreq,
        float TintMix);

    private readonly record struct BeamPalette(
        Color Outer,
        Color Mid,
        Color Core,
        Color Spark,
        float WidthScale);

    private const float BeamDuration = 0.48f;
    private const float DiamondSlashDuration = 0.56f;
    private const float MeltSparkDuration = 0.38f;
    private const float MeltImpactProgress = 0.62f; // ~0.24s impact inside 0.38s lifetime
    private const float AshFeedbackDuration = 0.72f;
    private const float AshAbsorbProgress = 0.78f;
    private const float FrostWindDuration = 0.42f;
    private const float EclipseUnbindingDuration = 3.0f;

    private const int MeltTailSamples = 12;
    private const int AshTrailSamples = 14;
    private const int FrostRibbonSamples = 14;
    private const int UnbindingRibbonSamples = 16;
    private const int UnbindingMoteCount = 28;
    private const int WorldVfxZIndex = -2;
    private const int CardVfxFallbackZIndex = -1;
    private const int UnbindingOverlayZIndex = -4;
    private const float TargetChestOffsetY = -88f;

    private static readonly UnbindingMoteSeed[] s_unbindingMotes = BuildUnbindingMoteSeeds();

    private static readonly BeamPalette[] s_beamPalettes =
    [
        // LunarSilver: cool moonlight silver-blue
        new(
            Outer: new Color(0.34f, 0.54f, 0.86f, 0.30f),
            Mid: new Color(0.68f, 0.82f, 0.98f, 0.70f),
            Core: new Color(0.95f, 0.98f, 1.00f, 0.96f),
            Spark: new Color(0.82f, 0.91f, 1.00f, 0.92f),
            WidthScale: 1.00f),
        // LunarFrost: glacial cyan
        new(
            Outer: new Color(0.20f, 0.60f, 0.84f, 0.32f),
            Mid: new Color(0.50f, 0.88f, 0.98f, 0.72f),
            Core: new Color(0.91f, 0.99f, 1.00f, 0.97f),
            Spark: new Color(0.72f, 0.95f, 1.00f, 0.94f),
            WidthScale: 0.98f),
        // LunarBlood: crimson-scarlet
        new(
            Outer: new Color(0.68f, 0.10f, 0.11f, 0.36f),
            Mid: new Color(0.94f, 0.24f, 0.17f, 0.74f),
            Core: new Color(1.00f, 0.85f, 0.76f, 0.96f),
            Spark: new Color(1.00f, 0.42f, 0.26f, 0.92f),
            WidthScale: 1.06f),
        // SolarGold: warm solar gold
        new(
            Outer: new Color(0.88f, 0.46f, 0.10f, 0.35f),
            Mid: new Color(1.00f, 0.74f, 0.24f, 0.76f),
            Core: new Color(1.00f, 0.96f, 0.82f, 0.98f),
            Spark: new Color(1.00f, 0.84f, 0.42f, 0.94f),
            WidthScale: 1.08f),
        // SolarZenith: blazing ivory-gold
        new(
            Outer: new Color(0.96f, 0.66f, 0.18f, 0.38f),
            Mid: new Color(1.00f, 0.88f, 0.48f, 0.82f),
            Core: new Color(1.00f, 0.99f, 0.92f, 1.00f),
            Spark: new Color(1.00f, 0.94f, 0.68f, 0.96f),
            WidthScale: 1.18f),
        // EclipseUmbral: dark-champagne pearl-ivory (no neon magenta)
        new(
            Outer: new Color(0.56f, 0.44f, 0.26f, 0.32f),
            Mid: new Color(0.86f, 0.76f, 0.56f, 0.70f),
            Core: new Color(0.99f, 0.95f, 0.86f, 0.96f),
            Spark: new Color(0.94f, 0.84f, 0.62f, 0.92f),
            WidthScale: 1.06f),
        // DiamondRingSlash: blinding diamond-platinum (razor-sharp optical lances)
        new(
            Outer: new Color(0.76f, 0.78f, 0.84f, 0.30f),
            Mid: new Color(0.95f, 0.93f, 0.87f, 0.78f),
            Core: new Color(1.00f, 1.00f, 0.98f, 1.00f),
            Spark: new Color(1.00f, 0.96f, 0.86f, 0.96f),
            WidthScale: 0.94f),
    ];

    private static CanvasItemMaterial? s_sharedAdditiveMaterial;

    // Pre-allocated scratch buffers so _Draw() causes zero heap allocations and flushes in 1 batched draw call.
    private Vector2[] _batchPts = new Vector2[2048];
    private Color[] _batchCols = new Color[2048];
    private int[] _batchIndices = CreateSequentialIndices(2048);
    private int _batchCount;
    private readonly Vector2[] _curvePts = new Vector2[16];
    private readonly Vector2[] _curveNormals = new Vector2[16];

    private EffectKind _kind;
    private CelestialBeamStyle _beamStyle;
    private Vector2 _originLocal;
    private Vector2 _targetLocal;
    private float _duration = BeamDuration;
    private float _elapsed;
    private float _progress;
    private bool _deterministic;
    private bool _impactFired;
    private int _variantIndex;

    private Action? _onImpact;
    private CardModel? _trackedCard;
    private bool _trackBurnHole;
    private NSunAndMoonBossBackground? _trackedBackground;
    private Vector2 _splitOriginLocal;

    /// <summary>
    /// Spawns a multi-layer tapered celestial beam from <paramref name="originGlobal"/> to
    /// <paramref name="targetGlobal"/>. Pass <paramref name="parentOverride"/> and
    /// <paramref name="deterministicProgress"/> (<c>0..1</c>) for offscreen static/GIF previews.
    /// </summary>
    public static NSunAndMoonCelestialVfx? SpawnCelestialBeam(
        Vector2 originGlobal,
        Vector2 targetGlobal,
        CelestialBeamStyle style,
        Control? parentOverride = null,
        float? deterministicProgress = null)
    {
        if (!IsFinite(originGlobal) || !IsFinite(targetGlobal))
            return null;

        Control? host;
        bool isLive = parentOverride == null;
        if (parentOverride != null)
        {
            if (!GodotObject.IsInstanceValid(parentOverride))
                return null;
            host = parentOverride;
        }
        else
        {
            if (TestMode.IsOn)
                return null;
            host = ResolveLiveContainer();
            if (host == null)
                return null;
        }

        Vector2 originLocal = ToLocalInContainer(host, originGlobal);
        Vector2 targetLocal = ToLocalInContainer(host, targetGlobal);
        if (!IsFinite(originLocal) || !IsFinite(targetLocal))
            return null;

        float duration = style == CelestialBeamStyle.DiamondRingSlash
            ? DiamondSlashDuration
            : BeamDuration;

        var vfx = CreateNode(
            EffectKind.Beam,
            originLocal,
            targetLocal,
            duration,
            deterministicProgress.HasValue,
            deterministicProgress ?? 0f);
        vfx._beamStyle = style;

        if (isLive)
            host.AddChildSafely(vfx);
        else
            host.AddChild(vfx);

        vfx.QueueRedraw();
        return vfx;
    }

    /// <summary>
    /// Spawns celestial beams from the active Sun, Moon, Eclipse center, or 2-o'clock diamond ring jewel
    /// to every alive creature in <paramref name="targets"/>.
    /// </summary>
    public static void SpawnBeamToTargets(
        bool isSun,
        bool isEclipse,
        IReadOnlyList<Creature> targets,
        CelestialBeamStyle style,
        bool useDiamondJewelOrigin = false)
    {
        if (TestMode.IsOn || targets == null || targets.Count == 0)
            return;

        NCombatRoom? room = NCombatRoom.Instance;
        Control? container = room?.CombatVfxContainer;
        if (room == null || container == null || !GodotObject.IsInstanceValid(container) || !container.IsInsideTree())
            return;

        NSunAndMoonBossBackground? bg = NSunAndMoonBossBackground.Current;
        if (bg == null)
            return;

        Vector2 originGlobal = useDiamondJewelOrigin
            ? bg.GetDiamondRingGlobalPosition()
            : bg.GetCelestialOrbGlobalPosition(isSun, isEclipse);
        if (!IsFinite(originGlobal))
            return;

        for (int i = 0; i < targets.Count; i++)
        {
            Creature? target = targets[i];
            if (target == null || !target.IsAlive)
                continue;

            NCreature? node = room.GetCreatureNode(target);
            if (node == null || !GodotObject.IsInstanceValid(node))
                continue;

            Vector2 targetGlobal = node.GlobalPosition + new Vector2(0f, TargetChestOffsetY);
            SpawnCelestialBeam(originGlobal, targetGlobal, style);
        }
    }

    /// <summary>
    /// Launches a quadratic Bezier ember arc from the Eclipse limb directly into <paramref name="card"/>'s
    /// exact burn-hole position (falling back to the card center), invoking <paramref name="onImpact"/> once
    /// right as the puncture flash erupts (<c>t ≈ 0.24s</c>).
    /// </summary>
    public static NSunAndMoonCelestialVfx? SpawnMeltSparkToCard(CardModel card, Action? onImpact = null)
    {
        if (TestMode.IsOn || card == null)
            return null;

        Control? container = ResolveLiveCardOverlayContainer(out bool mountedOnUi);
        if (container == null)
            return null;

        NCard? cardNode = NCard.FindOnTable(card);
        if (cardNode == null || !GodotObject.IsInstanceValid(cardNode))
            return null;

        NSunAndMoonBossBackground? bg = NSunAndMoonBossBackground.Current;
        if (bg == null)
        {
            onImpact?.Invoke();
            return null;
        }

        Vector2 targetGlobal = NMeltingCardOverlay.GetBurnHoleGlobalPosition(card) ?? cardNode.GlobalPosition;
        Vector2 eclipseCenter = bg.GetCelestialOrbGlobalPosition(isSun: false, isEclipse: true);
        float angleTowardCard = MathF.Atan2(targetGlobal.Y - eclipseCenter.Y, targetGlobal.X - eclipseCenter.X);
        Vector2 originGlobal = bg.GetEclipseLimbGlobalPosition(angleTowardCard);

        Vector2 originLocal = ToLocalInContainer(container, originGlobal);
        Vector2 targetLocal = ToLocalInContainer(container, targetGlobal);
        if (!IsFinite(originLocal) || !IsFinite(targetLocal))
        {
            onImpact?.Invoke();
            return null;
        }

        var vfx = CreateNode(
            EffectKind.MeltSpark,
            originLocal,
            targetLocal,
            MeltSparkDuration,
            deterministic: false,
            initialProgress: 0f,
            zAsRelative: mountedOnUi,
            zIndex: mountedOnUi ? 0 : CardVfxFallbackZIndex);
        vfx._onImpact = onImpact;
        vfx._trackedCard = card;
        vfx._trackBurnHole = true;
        container.AddChildSafely(vfx);
        vfx.QueueRedraw();
        return vfx;
    }

    /// <summary>
    /// Mounts a deterministic preview of the molten card-puncture spark inside <paramref name="parent"/>.
    /// </summary>
    public static NSunAndMoonCelestialVfx SpawnMeltSparkDeterministic(
        Control parent,
        Vector2 originLocal,
        Vector2 targetLocal,
        float progress)
    {
        ArgumentNullException.ThrowIfNull(parent);

        var vfx = CreateNode(
            EffectKind.MeltSpark,
            originLocal,
            targetLocal,
            MeltSparkDuration,
            deterministic: true,
            initialProgress: progress,
            zAsRelative: false,
            zIndex: CardVfxFallbackZIndex);
        parent.AddChild(vfx);
        vfx.QueueRedraw();
        return vfx;
    }

    /// <summary>
    /// Spawns 3 staggered champagne-amber cinder wisps spiraling upward from a burnt-out card
    /// straight into the Eclipse orb, triggering <see cref="NSunAndMoonBossBackground.PulseCoronaAbsorb"/>
    /// once on arrival.
    /// </summary>
    public static NSunAndMoonCelestialVfx? SpawnAshFeedbackToEclipse(Vector2 cardGlobalPos)
    {
        if (TestMode.IsOn || !IsFinite(cardGlobalPos))
            return null;

        Control? container = ResolveLiveCardOverlayContainer(out bool mountedOnUi);
        if (container == null)
            return null;

        NSunAndMoonBossBackground? bg = NSunAndMoonBossBackground.Current;
        if (bg == null)
            return null;

        Vector2 targetGlobal = bg.GetCelestialOrbGlobalPosition(isSun: false, isEclipse: true);
        Vector2 originLocal = ToLocalInContainer(container, cardGlobalPos);
        Vector2 targetLocal = ToLocalInContainer(container, targetGlobal);
        if (!IsFinite(originLocal) || !IsFinite(targetLocal))
            return null;

        var vfx = CreateNode(
            EffectKind.AshFeedback,
            originLocal,
            targetLocal,
            AshFeedbackDuration,
            deterministic: false,
            initialProgress: 0f,
            zAsRelative: mountedOnUi,
            zIndex: mountedOnUi ? 0 : CardVfxFallbackZIndex);
        container.AddChildSafely(vfx);
        vfx.QueueRedraw();
        return vfx;
    }

    /// <summary>
    /// Mounts a deterministic preview of the rising Eclipse ash feedback wisps inside <paramref name="parent"/>.
    /// </summary>
    public static NSunAndMoonCelestialVfx SpawnAshFeedbackDeterministic(
        Control parent,
        Vector2 originLocal,
        Vector2 targetLocal,
        float progress)
    {
        ArgumentNullException.ThrowIfNull(parent);

        var vfx = CreateNode(
            EffectKind.AshFeedback,
            originLocal,
            targetLocal,
            AshFeedbackDuration,
            deterministic: true,
            initialProgress: progress,
            zAsRelative: false,
            zIndex: CardVfxFallbackZIndex);
        parent.AddChild(vfx);
        vfx.QueueRedraw();
        return vfx;
    }

    /// <summary>
    /// Spawns cool glacial-cyan curved wind ribbons gliding from the Moon's bottom limb onto each
    /// newly frozen card in <paramref name="cards"/>.
    /// </summary>
    public static void SpawnFrostWindToCards(IReadOnlyList<CardModel> cards)
    {
        if (TestMode.IsOn || cards == null || cards.Count == 0)
            return;

        Control? container = ResolveLiveContainer();
        if (container == null)
            return;

        NSunAndMoonBossBackground? bg = NSunAndMoonBossBackground.Current;
        if (bg == null)
            return;

        Vector2 originGlobal = bg.GetOrbLimbGlobalPosition(false, MathF.PI * 0.5f);
        Vector2 originLocal = ToLocalInContainer(container, originGlobal);
        if (!IsFinite(originLocal))
            return;

        for (int i = 0; i < cards.Count; i++)
        {
            CardModel? card = cards[i];
            if (card == null)
                continue;

            NCard? cardNode = NCard.FindOnTable(card);
            if (cardNode == null || !GodotObject.IsInstanceValid(cardNode))
                continue;

            Vector2 targetLocal = ToLocalInContainer(container, cardNode.GlobalPosition);
            if (!IsFinite(targetLocal))
                continue;

            var vfx = CreateNode(
                EffectKind.FrostWind,
                originLocal,
                targetLocal,
                FrostWindDuration,
                deterministic: false,
                initialProgress: 0f);
            vfx._variantIndex = i;
            vfx._trackedCard = card;
            vfx._trackBurnHole = false;
            container.AddChildSafely(vfx);
            vfx.QueueRedraw();
        }
    }

    /// <summary>
    /// Mounts a deterministic preview of a glacial-cyan frost wind ribbon inside <paramref name="parent"/>.
    /// </summary>
    public static NSunAndMoonCelestialVfx SpawnFrostWindDeterministic(
        Control parent,
        Vector2 originLocal,
        Vector2 targetLocal,
        float progress,
        int variantIndex = 0)
    {
        ArgumentNullException.ThrowIfNull(parent);

        var vfx = CreateNode(
            EffectKind.FrostWind,
            originLocal,
            targetLocal,
            FrostWindDuration,
            deterministic: true,
            initialProgress: progress);
        vfx._variantIndex = variantIndex;
        parent.AddChild(vfx);
        vfx.QueueRedraw();
        return vfx;
    }

    /// <summary>
    /// Spawns the additive Eclipse unbinding finale overlay VFX ("日月解离 · 归序黎明"), tracking
    /// <see cref="NSunAndMoonBossBackground.GetMoonCenterGlobalPosition"/> and
    /// <see cref="NSunAndMoonBossBackground.GetSunCenterGlobalPosition"/> each frame while alive.
    /// </summary>
    public static void SpawnEclipseUnbindingFinale(NSunAndMoonBossBackground bg, float durationSec = 3.0f)
    {
        if (TestMode.IsOn || bg == null || !GodotObject.IsInstanceValid(bg) || !bg.IsInsideTree())
            return;

        Control? container = ResolveLiveContainer();
        if (container == null)
            return;

        Vector2 moonGlobal = bg.GetMoonCenterGlobalPosition();
        Vector2 sunGlobal = bg.GetSunCenterGlobalPosition();
        if (!IsFinite(moonGlobal) || !IsFinite(sunGlobal))
            return;

        Vector2 splitOriginGlobal = (moonGlobal + sunGlobal) * 0.5f;
        Vector2 moonLocal = ToLocalInContainer(container, moonGlobal);
        Vector2 sunLocal = ToLocalInContainer(container, sunGlobal);
        Vector2 splitOriginLocal = ToLocalInContainer(container, splitOriginGlobal);
        if (!IsFinite(moonLocal) || !IsFinite(sunLocal) || !IsFinite(splitOriginLocal))
            return;

        var vfx = CreateNode(
            EffectKind.EclipseUnbinding,
            moonLocal,
            sunLocal,
            MathF.Max(0.4f, durationSec),
            deterministic: false,
            initialProgress: 0f,
            zAsRelative: false,
            zIndex: UnbindingOverlayZIndex);
        vfx._trackedBackground = bg;
        vfx._splitOriginLocal = splitOriginLocal;
        container.AddChildSafely(vfx);
        vfx.QueueRedraw();
    }

    /// <summary>
    /// Mounts a non-expiring deterministic preview of the Eclipse unbinding finale overlay inside
    /// <paramref name="parent"/> for static and GIF frame loops.
    /// </summary>
    public static NSunAndMoonCelestialVfx CreateDeterministicUnbindingPreview(
        Control parent,
        Vector2 splitOriginGlobal,
        Vector2 moonGlobal,
        Vector2 sunGlobal,
        float progress01)
    {
        ArgumentNullException.ThrowIfNull(parent);

        Vector2 safeSplit = IsFinite(splitOriginGlobal) ? splitOriginGlobal : Vector2.Zero;
        Vector2 safeMoon = IsFinite(moonGlobal) ? moonGlobal : safeSplit;
        Vector2 safeSun = IsFinite(sunGlobal) ? sunGlobal : safeSplit;

        Vector2 splitLocal = ToLocalInContainer(parent, safeSplit);
        Vector2 moonLocal = ToLocalInContainer(parent, safeMoon);
        Vector2 sunLocal = ToLocalInContainer(parent, safeSun);

        var vfx = CreateNode(
            EffectKind.EclipseUnbinding,
            moonLocal,
            sunLocal,
            EclipseUnbindingDuration,
            deterministic: true,
            initialProgress: progress01,
            zAsRelative: false,
            zIndex: UnbindingOverlayZIndex);
        vfx._splitOriginLocal = splitLocal;
        parent.AddChild(vfx);
        vfx.QueueRedraw();
        return vfx;
    }

    /// <summary>
    /// Updates separating Moon/Sun global coordinates and normalized progress (<c>0..1</c>)
    /// on a deterministic Eclipse unbinding preview node without auto-freeing.
    /// </summary>
    public void UpdateDeterministicUnbinding(Vector2 moonGlobal, Vector2 sunGlobal, float progress01)
    {
        _deterministic = true;
        _progress = Mathf.Clamp(progress01, 0f, 1f);
        _elapsed = _progress * _duration;

        if (IsFinite(moonGlobal) && IsFinite(sunGlobal))
        {
            if (GetParent() is Control parent && GodotObject.IsInstanceValid(parent))
            {
                Vector2 moonLocal = ToLocalInContainer(parent, moonGlobal);
                Vector2 sunLocal = ToLocalInContainer(parent, sunGlobal);
                if (IsFinite(moonLocal) && IsFinite(sunLocal))
                {
                    _originLocal = moonLocal;
                    _targetLocal = sunLocal;
                }
            }
            else
            {
                _originLocal = moonGlobal;
                _targetLocal = sunGlobal;
            }
        }

        QueueRedraw();
    }

    /// <summary>
    /// Jumps the effect directly to <paramref name="normalizedProgress"/> (<c>0..1</c>) and redraws.
    /// Switches the node into deterministic mode so it never auto-frees.
    /// </summary>
    public void SetDeterministicProgress(float normalizedProgress)
    {
        _deterministic = true;
        _progress = Mathf.Clamp(normalizedProgress, 0f, 1f);
        _elapsed = _progress * _duration;
        QueueRedraw();
    }

    public override void _Process(double delta)
    {
        if (_deterministic)
            return;

        float dt = (float)delta;
        if (!float.IsFinite(dt) || dt < 0f)
            return;

        _elapsed += dt;
        _progress = Mathf.Clamp(_elapsed / _duration, 0f, 1f);

        UpdateLiveTrackedTarget();

        if (!_impactFired)
        {
            if (_kind == EffectKind.MeltSpark && _progress >= MeltImpactProgress)
            {
                _impactFired = true;
                Action? callback = _onImpact;
                _onImpact = null;
                callback?.Invoke();
            }
            else if (_kind == EffectKind.AshFeedback && _progress >= AshAbsorbProgress)
            {
                _impactFired = true;
                NSunAndMoonBossBackground.Current?.PulseCoronaAbsorb();
            }
        }

        if (_elapsed >= _duration)
        {
            QueueFree();
            return;
        }

        QueueRedraw();
    }

    public override void _Draw()
    {
        _batchCount = 0;
        switch (_kind)
        {
            case EffectKind.Beam:
                DrawCelestialBeam(_progress);
                break;
            case EffectKind.MeltSpark:
                DrawMeltSpark(_progress);
                break;
            case EffectKind.AshFeedback:
                DrawAshFeedback(_progress);
                break;
            case EffectKind.FrostWind:
                DrawFrostWind(_progress);
                break;
            case EffectKind.EclipseUnbinding:
                DrawEclipseUnbinding(_progress);
                break;
        }

        FlushTriBatch();
    }

    private static NSunAndMoonCelestialVfx CreateNode(
        EffectKind kind,
        Vector2 originLocal,
        Vector2 targetLocal,
        float duration,
        bool deterministic,
        float initialProgress,
        bool zAsRelative = false,
        int zIndex = WorldVfxZIndex)
    {
        float p = Mathf.Clamp(initialProgress, 0f, 1f);
        return new NSunAndMoonCelestialVfx
        {
            Name = $"SunAndMoonVfx_{kind}",
            Position = Vector2.Zero,
            ZAsRelative = zAsRelative,
            ZIndex = zIndex,
            ProcessMode = ProcessModeEnum.Inherit,
            Material = GetSharedAdditiveMaterial(),
            _kind = kind,
            _originLocal = originLocal,
            _targetLocal = targetLocal,
            _duration = MathF.Max(duration, 0.05f),
            _deterministic = deterministic,
            _progress = p,
            _elapsed = p * MathF.Max(duration, 0.05f),
        };
    }

    private static CanvasItemMaterial GetSharedAdditiveMaterial()
    {
        if (s_sharedAdditiveMaterial == null || !GodotObject.IsInstanceValid(s_sharedAdditiveMaterial))
        {
            s_sharedAdditiveMaterial = new CanvasItemMaterial
            {
                BlendMode = CanvasItemMaterial.BlendModeEnum.Add,
            };
        }

        return s_sharedAdditiveMaterial;
    }

    private static Control? ResolveLiveContainer()
    {
        Control? container = NCombatRoom.Instance?.CombatVfxContainer;
        return container != null && GodotObject.IsInstanceValid(container) && container.IsInsideTree()
            ? container
            : null;
    }

    private static Control? ResolveLiveCardOverlayContainer(out bool mountedOnUi)
    {
        NCombatRoom? room = NCombatRoom.Instance;
        if (room != null && GodotObject.IsInstanceValid(room))
        {
            Control? ui = room.Ui;
            if (ui != null && GodotObject.IsInstanceValid(ui) && ui.IsInsideTree())
            {
                mountedOnUi = true;
                return ui;
            }
        }

        mountedOnUi = false;
        return ResolveLiveContainer();
    }

    private static Vector2 ToLocalInContainer(Control container, Vector2 globalPos) =>
        container.IsInsideTree()
            ? container.GetGlobalTransform().AffineInverse() * globalPos
            : globalPos;

    private static bool IsFinite(Vector2 v) => float.IsFinite(v.X) && float.IsFinite(v.Y);

    private void UpdateLiveTrackedTarget()
    {
        if (_kind == EffectKind.EclipseUnbinding)
        {
            if (_trackedBackground != null &&
                GodotObject.IsInstanceValid(_trackedBackground) &&
                _trackedBackground.IsInsideTree() &&
                GetParent() is Control host &&
                GodotObject.IsInstanceValid(host))
            {
                Vector2 moonGlobal = _trackedBackground.GetMoonCenterGlobalPosition();
                Vector2 sunGlobal = _trackedBackground.GetSunCenterGlobalPosition();
                if (IsFinite(moonGlobal) && IsFinite(sunGlobal))
                {
                    Vector2 moonLocal = ToLocalInContainer(host, moonGlobal);
                    Vector2 sunLocal = ToLocalInContainer(host, sunGlobal);
                    if (IsFinite(moonLocal) && IsFinite(sunLocal))
                    {
                        _originLocal = moonLocal;
                        _targetLocal = sunLocal;
                    }
                }
            }
            return;
        }

        if (_trackedCard == null || _impactFired || GetParent() is not Control parent || !GodotObject.IsInstanceValid(parent))
            return;

        Vector2? updatedGlobal = null;
        if (_trackBurnHole)
        {
            updatedGlobal = NMeltingCardOverlay.GetBurnHoleGlobalPosition(_trackedCard);
        }

        if (!updatedGlobal.HasValue &&
            NCard.FindOnTable(_trackedCard) is { } cardNode &&
            GodotObject.IsInstanceValid(cardNode) &&
            cardNode.IsInsideTree())
        {
            updatedGlobal = cardNode.GlobalPosition;
        }

        if (updatedGlobal.HasValue && IsFinite(updatedGlobal.Value))
        {
            Vector2 local = ToLocalInContainer(parent, updatedGlobal.Value);
            if (IsFinite(local))
            {
                _targetLocal = local;
            }
        }
    }

    // =========================================================================
    // 1. Celestial Beam & Diamond Ring Slash
    // =========================================================================

    private void DrawCelestialBeam(float p)
    {
        int paletteIdx = Math.Clamp((int)_beamStyle, 0, s_beamPalettes.Length - 1);
        BeamPalette pal = s_beamPalettes[paletteIdx];
        bool isDiamond = _beamStyle == CelestialBeamStyle.DiamondRingSlash;

        Vector2 delta = _targetLocal - _originLocal;
        float distSq = delta.LengthSquared();
        if (distSq < 1f)
            return;

        float dist = MathF.Sqrt(distSq);
        Vector2 dir = delta / dist;
        Vector2 normal = new(-dir.Y, dir.X);

        float headT;
        float tailT;
        float widthEnv;
        float alphaEnv;

        if (p < 0.22f)
        {
            float t = p / 0.22f;
            headT = EaseOutCubic(t);
            tailT = 0f;
            widthEnv = Mathf.Lerp(0.52f, 1.18f, EaseOutCubic(t));
            alphaEnv = Mathf.Lerp(0.40f, 1.00f, SmoothStep(0f, 0.72f, t));
        }
        else if (p < 0.48f)
        {
            float t = (p - 0.22f) / 0.26f;
            headT = 1f;
            tailT = 0f;
            float snapPulse = MathF.Exp(-t * 6.5f) * 0.24f;
            widthEnv = Mathf.Lerp(1.12f, 0.92f, t) + snapPulse;
            alphaEnv = 1.0f;
        }
        else
        {
            float t = (p - 0.48f) / 0.52f;
            headT = 1f;
            tailT = EaseInCubic(t) * 0.22f;
            widthEnv = MathF.Pow(1f - t, 1.65f) * 0.92f;
            alphaEnv = MathF.Pow(1f - t, 1.40f);
        }

        if (alphaEnv > 0.004f && headT > tailT + 0.005f)
        {
            Vector2 beamStart = _originLocal + delta * tailT;
            Vector2 beamEnd = _originLocal + delta * headT;

            // Layer 1: Outer soft atmospheric glow ribbon
            DrawTaperedBeamLayer(beamStart, beamEnd, normal, 30f * pal.WidthScale * widthEnv, pal.Outer, alphaEnv);
            // Layer 2: Mid tinted plasma lance
            DrawTaperedBeamLayer(beamStart, beamEnd, normal, 11.5f * pal.WidthScale * widthEnv, pal.Mid, alphaEnv);
            // Layer 3: Razor white-hot inner core
            DrawTaperedBeamLayer(beamStart, beamEnd, normal, 3.3f * pal.WidthScale * widthEnv, pal.Core, alphaEnv);

            // Origin aperture bloom anchoring beam to the sky orb
            float originBloom = alphaEnv * (1f - tailT * 2.5f);
            if (originBloom > 0.01f)
            {
                float rOrig = (22f + 10f * widthEnv) * pal.WidthScale;
                DrawFeatheredEllipse(_originLocal, rOrig * 1.15f, rOrig * 0.72f, MathF.Atan2(dir.Y, dir.X) + MathF.PI * 0.5f,
                    WithAlpha(pal.Mid, 0.45f * originBloom), 14);
                DrawFeatheredEllipse(_originLocal, rOrig * 0.46f, rOrig * 0.46f, 0f,
                    WithAlpha(pal.Core, 0.85f * originBloom), 12);
            }
        }

        // Intense 4-point diffraction star glint right at the 2-o'clock diamond jewel origin
        if (isDiamond && alphaEnv > 0.01f)
        {
            float jewelPulse = p < 0.28f ? SmoothStep(0f, 0.16f, p) : MathF.Pow(1f - (p - 0.28f) / 0.72f, 1.15f);
            DrawDiffractionStar(_originLocal, 66f * (0.65f + 0.45f * jewelPulse), 0.16f, pal.Mid, pal.Core, jewelPulse);
        }

        // Target impact flare & optical sparks once the lance reaches the creature
        if (p >= 0.16f)
        {
            float hitT = Mathf.Clamp((p - 0.16f) / 0.84f, 0f, 1f);
            float hitRise = SmoothStep(0f, 0.10f, hitT);
            float hitDecay = MathF.Pow(1f - hitT, 1.45f);
            float hitEnv = hitRise * hitDecay;

            if (hitEnv > 0.004f)
            {
                float expand = 0.65f + 0.55f * EaseOutCubic(hitT);
                float rx = 62f * pal.WidthScale * expand;
                float ry = 17f * pal.WidthScale * (0.80f + 0.28f * (1f - hitT));

                // Perspective-flattened elliptical impact flash (sleek specular flare, no blocky circle)
                DrawFeatheredEllipse(_targetLocal, rx * 1.32f, ry * 1.42f, 0f, WithAlpha(pal.Outer, 0.52f * hitEnv), 16);
                DrawFeatheredEllipse(_targetLocal, rx, ry, 0f, WithAlpha(pal.Mid, 0.78f * hitEnv), 16);
                DrawFeatheredEllipse(_targetLocal, rx * 0.46f, ry * 0.42f, 0f, WithAlpha(pal.Core, 0.98f * hitEnv), 12);

                // Subtle horizontal specular horizon needle right through impact
                float streakLen = rx * (1.28f + 0.45f * (1f - hitT));
                DrawDiamondNeedle(_targetLocal, new Vector2(1f, 0f), streakLen, 2.8f * hitEnv, WithAlpha(pal.Core, 0.86f * hitEnv));

                // 6 delicate radiating optical needle sparks
                DrawImpactNeedleSparks(_targetLocal, hitT, hitEnv, pal.Spark, pal.Core, pal.WidthScale);
            }

            if (isDiamond && p >= 0.19f)
            {
                float slashT = Mathf.Clamp((p - 0.19f) / 0.74f, 0f, 1f);
                DrawDiamondRingCrossSlash(_targetLocal, slashT, pal.Mid, pal.Core);
            }
        }
    }

    private void DrawTaperedBeamLayer(
        Vector2 start,
        Vector2 end,
        Vector2 normal,
        float baseHalfWidth,
        Color color,
        float alphaScale)
    {
        if (baseHalfWidth < 0.15f || color.A * alphaScale <= 0.002f)
            return;

        // 4 longitudinal stations so the lance widens gracefully past the orb and narrows sleekly to impact.
        ReadOnlySpan<float> ts = [0.00f, 0.14f, 0.78f, 1.00f];
        ReadOnlySpan<float> widths = [0.42f, 1.06f, 0.78f, 0.24f];
        ReadOnlySpan<float> alphas = [0.18f, 0.96f, 1.00f, 0.65f];

        float baseA = color.A * alphaScale;
        Color edgeZero = new(color.R, color.G, color.B, 0f);

        for (int i = 0; i < 3; i++)
        {
            Vector2 p0 = start.Lerp(end, ts[i]);
            Vector2 p1 = start.Lerp(end, ts[i + 1]);
            float w0 = baseHalfWidth * widths[i];
            float w1 = baseHalfWidth * widths[i + 1];
            Color c0 = new(color.R, color.G, color.B, baseA * alphas[i]);
            Color c1 = new(color.R, color.G, color.B, baseA * alphas[i + 1]);

            DrawFeatheredRibbonSegment(p0, p1, normal, normal, w0, w1, c0, c1, edgeZero, edgeZero);
        }
    }

    private void DrawImpactNeedleSparks(
        Vector2 center,
        float hitT,
        float hitEnv,
        Color tintColor,
        Color coreColor,
        float widthScale)
    {
        ReadOnlySpan<float> angles = [-2.72f, -2.08f, -1.22f, -0.46f, 0.32f, 2.86f];
        ReadOnlySpan<float> speedScale = [1.05f, 0.84f, 1.18f, 0.92f, 0.74f, 0.78f];

        float travel = EaseOutCubic(hitT);
        for (int i = 0; i < 6; i++)
        {
            float ang = angles[i];
            Vector2 dir = new(MathF.Cos(ang), MathF.Sin(ang));
            float dist = Mathf.Lerp(10f, 76f * speedScale[i] * widthScale, travel);
            float halfLen = Mathf.Lerp(17f, 6f, hitT) * speedScale[i] * widthScale;
            float halfW = 2.1f * (1f - hitT * 0.72f);
            Vector2 pos = center + dir * dist;

            DrawDiamondNeedle(pos, dir, halfLen * 1.25f, halfW * 1.85f, WithAlpha(tintColor, 0.56f * hitEnv));
            DrawDiamondNeedle(pos, dir, halfLen * 0.85f, halfW * 0.75f, WithAlpha(coreColor, 0.95f * hitEnv));
        }
    }

    private void DrawDiamondRingCrossSlash(Vector2 center, float slashT, Color midColor, Color coreColor)
    {
        if (slashT >= 1f)
            return;

        float cutSweep = EaseOutCubic(Mathf.Clamp(slashT / 0.24f, 0f, 1f));
        float fade = slashT < 0.26f ? 1.0f : MathF.Pow(1f - (slashT - 0.26f) / 0.74f, 1.45f);
        if (fade <= 0.004f)
            return;

        // Primary diagonal razor slash (-24 deg)
        Vector2 dirA = new(MathF.Cos(-0.42f), MathF.Sin(-0.42f));
        float lenA = 162f * cutSweep * (0.94f + 0.14f * slashT);
        DrawDiamondNeedle(center, dirA, lenA, 11.5f * fade, WithAlpha(midColor, 0.50f * fade));
        DrawDiamondNeedle(center, dirA, lenA * 1.04f, 2.9f * fade, WithAlpha(coreColor, 0.98f * fade));

        // Secondary crossing razor slash (+21 deg), slightly staggered by 0.06
        float tB = Mathf.Clamp((slashT - 0.06f) / 0.94f, 0f, 1f);
        if (tB > 0.002f)
        {
            float sweepB = EaseOutCubic(Mathf.Clamp(tB / 0.24f, 0f, 1f));
            float fadeB = tB < 0.24f ? 1.0f : MathF.Pow(1f - (tB - 0.24f) / 0.76f, 1.45f);
            Vector2 dirB = new(MathF.Cos(0.37f), MathF.Sin(0.37f));
            float lenB = 124f * sweepB * (0.94f + 0.14f * tB);
            DrawDiamondNeedle(center, dirB, lenB, 9.5f * fadeB, WithAlpha(midColor, 0.46f * fadeB));
            DrawDiamondNeedle(center, dirB, lenB * 1.04f, 2.5f * fadeB, WithAlpha(coreColor, 0.96f * fadeB));
        }

        // Intense 4-point diffraction star right at the crossing hit point
        DrawDiffractionStar(center, 78f * (0.55f + 0.50f * cutSweep) * (0.70f + 0.30f * fade), -0.04f, midColor, coreColor, fade);
    }

    private void DrawDiffractionStar(
        Vector2 center,
        float radius,
        float rotationRad,
        Color tintColor,
        Color coreColor,
        float intensity)
    {
        if (radius < 1f || intensity <= 0.004f)
            return;

        Vector2 xAxis = new(MathF.Cos(rotationRad), MathF.Sin(rotationRad));
        Vector2 yAxis = new(-xAxis.Y, xAxis.X);
        Vector2 d1 = (xAxis + yAxis).Normalized();
        Vector2 d2 = (xAxis - yAxis).Normalized();

        DrawFeatheredEllipse(center, radius * 0.42f, radius * 0.42f, 0f, WithAlpha(tintColor, 0.44f * intensity), 14);

        // Long primary horizontal/vertical diffraction spikes
        DrawDiamondNeedle(center, xAxis, radius * 1.18f, radius * 0.095f, WithAlpha(tintColor, 0.62f * intensity));
        DrawDiamondNeedle(center, yAxis, radius * 0.92f, radius * 0.085f, WithAlpha(tintColor, 0.58f * intensity));
        DrawDiamondNeedle(center, xAxis, radius * 1.10f, radius * 0.036f, WithAlpha(coreColor, 0.98f * intensity));
        DrawDiamondNeedle(center, yAxis, radius * 0.86f, radius * 0.032f, WithAlpha(coreColor, 0.96f * intensity));

        // Delicate shorter diagonal secondary diffraction spikes
        DrawDiamondNeedle(center, d1, radius * 0.44f, radius * 0.034f, WithAlpha(coreColor, 0.65f * intensity));
        DrawDiamondNeedle(center, d2, radius * 0.44f, radius * 0.034f, WithAlpha(coreColor, 0.65f * intensity));

        // Pinprick white-hot diamond core
        DrawFeatheredEllipse(center, radius * 0.14f, radius * 0.14f, 0f, WithAlpha(coreColor, 1.0f * intensity), 10);
    }

    // =========================================================================
    // 2. Molten Card-Puncture Ember Arc
    // =========================================================================

    private void DrawMeltSpark(float p)
    {
        Vector2 delta = _targetLocal - _originLocal;
        float dist = delta.Length();
        if (dist < 1f)
            return;

        Vector2 perp = new Vector2(-delta.Y, delta.X) / dist;
        float bowSign = delta.X >= 0f ? -1f : 1f;
        float bowMag = Mathf.Clamp(dist * 0.19f, 44f, 152f);
        Vector2 control = (_originLocal + _targetLocal) * 0.5f + perp * (bowSign * bowMag) + new Vector2(0f, -dist * 0.07f);

        float flightU = Mathf.Clamp(p / MeltImpactProgress, 0f, 1f);
        // Accelerating ember dive into the paper
        float headT = flightU * 0.52f + flightU * flightU * 0.48f;
        float tailT = p <= MeltImpactProgress
            ? Mathf.Max(0f, headT - Mathf.Lerp(0.18f, 0.54f, flightU))
            : Mathf.Lerp(0.46f, 1.00f, EaseOutCubic(Mathf.Clamp((p - MeltImpactProgress) / 0.28f, 0f, 1f)));

        float ribbonFade = p <= MeltImpactProgress
            ? SmoothStep(0f, 0.10f, flightU)
            : 1f - SmoothStep(MeltImpactProgress, 0.92f, p);

        if (ribbonFade > 0.004f && headT > tailT + 0.008f)
        {
            for (int i = 0; i < MeltTailSamples; i++)
            {
                float s = (float)i / (MeltTailSamples - 1);
                float t = Mathf.Lerp(tailT, headT, s);
                _curvePts[i] = EvalQuadBezier(_originLocal, control, _targetLocal, t);
            }

            ComputeCurveNormals(MeltTailSamples);

            Color crimson = new(0.76f, 0.09f, 0.05f, 1f);
            Color moltenOrange = new(1.00f, 0.44f, 0.08f, 1f);
            Color whiteGold = new(1.00f, 0.95f, 0.72f, 1f);

            for (int i = 0; i < MeltTailSamples - 1; i++)
            {
                float s0 = (float)i / (MeltTailSamples - 1);
                float s1 = (float)(i + 1) / (MeltTailSamples - 1);

                Color grad0 = SampleThreeStop(crimson, moltenOrange, whiteGold, s0);
                Color grad1 = SampleThreeStop(crimson, moltenOrange, whiteGold, s1);

                float a0 = MathF.Pow(s0, 1.45f) * ribbonFade;
                float a1 = MathF.Pow(s1, 1.45f) * ribbonFade;
                float wOuter0 = 9.5f * MathF.Pow(s0, 0.95f);
                float wOuter1 = 9.5f * MathF.Pow(s1, 0.95f);
                float wCore0 = 3.2f * MathF.Pow(s0, 1.35f);
                float wCore1 = 3.2f * MathF.Pow(s1, 1.35f);

                DrawFeatheredRibbonSegment(
                    _curvePts[i], _curvePts[i + 1],
                    _curveNormals[i], _curveNormals[i + 1],
                    wOuter0, wOuter1,
                    WithAlpha(grad0, 0.56f * a0), WithAlpha(grad1, 0.56f * a1),
                    WithAlpha(grad0, 0f), WithAlpha(grad1, 0f));

                Color core0 = grad0.Lerp(whiteGold, 0.55f);
                Color core1 = grad1.Lerp(whiteGold, 0.55f);
                DrawFeatheredRibbonSegment(
                    _curvePts[i], _curvePts[i + 1],
                    _curveNormals[i], _curveNormals[i + 1],
                    wCore0, wCore1,
                    WithAlpha(core0, 0.96f * a0), WithAlpha(core1, 0.96f * a1),
                    WithAlpha(core0, 0f), WithAlpha(core1, 0f));
            }

            // Blazing pinpoint spark head
            Vector2 headPos = _curvePts[MeltTailSamples - 1];
            Vector2 headTan = (_curvePts[MeltTailSamples - 1] - _curvePts[MeltTailSamples - 2]);
            Vector2 headDir = headTan.LengthSquared() > 0.001f ? headTan.Normalized() : Vector2.Down;
            float headAlpha = p <= MeltImpactProgress ? ribbonFade : ribbonFade * 0.85f;
            DrawFeatheredEllipse(headPos, 15f, 15f, 0f, new Color(1.00f, 0.42f, 0.08f, 0.48f * headAlpha), 12);
            DrawDiamondNeedle(headPos, headDir, 14f, 3.8f, new Color(1.00f, 0.82f, 0.36f, 0.88f * headAlpha));
            DrawFeatheredEllipse(headPos, 4.4f, 4.4f, 0f, new Color(1.00f, 0.98f, 0.86f, 1.00f * headAlpha), 10);
        }

        // 3 tiny drifting trailing embers peeling off the molten arc
        for (int e = 0; e < 3; e++)
        {
            float lag = 0.11f + e * 0.12f;
            float et = headT - lag;
            if (et <= 0.02f || et >= 0.99f)
                continue;

            float emberFade = ribbonFade * (1f - e * 0.18f) * SmoothStep(0.02f, 0.14f, et);
            if (emberFade <= 0.01f)
                continue;

            Vector2 basePt = EvalQuadBezier(_originLocal, control, _targetLocal, et);
            float lateral = MathF.Sin(p * 18f + e * 2.4f) * (6.5f + e * 3.5f);
            float sideSign = (e & 1) == 0 ? 1f : -1f;
            Vector2 ePos = basePt + perp * (sideSign * (5f + e * 3f) + lateral * 0.35f) + new Vector2(0f, -(4f + e * 5f) * p);
            float r = 2.0f - e * 0.32f;
            DrawFeatheredEllipse(ePos, r * 3.2f, r * 3.2f, 0f, new Color(1.00f, 0.46f, 0.10f, 0.42f * emberFade), 8);
            DrawSolidDisc(ePos, r, new Color(1.00f, 0.92f, 0.62f, 0.92f * emberFade));
        }

        // 5-needle incandescent puncture flash right on the exact paper hole pixel
        if (p >= MeltImpactProgress)
        {
            float impactU = Mathf.Clamp((p - MeltImpactProgress) / (1f - MeltImpactProgress), 0f, 1f);
            float burst = MathF.Sin(MathF.Pow(impactU, 0.42f) * MathF.PI);
            float decay = MathF.Pow(1f - impactU, 1.15f);
            float flashEnv = burst * (0.45f + 0.55f * decay);

            if (flashEnv > 0.004f)
            {
                float haloR = Mathf.Lerp(12f, 34f, EaseOutCubic(impactU));
                DrawFeatheredEllipse(_targetLocal, haloR, haloR, 0f, new Color(0.98f, 0.32f, 0.06f, 0.55f * flashEnv), 14);
                DrawFeatheredEllipse(_targetLocal, haloR * 0.48f, haloR * 0.48f, 0f, new Color(1.00f, 0.88f, 0.52f, 0.90f * flashEnv), 12);

                ReadOnlySpan<float> needleLengths = [38f, 28f, 34f, 25f, 32f];
                ReadOnlySpan<float> angleJitter = [-0.08f, 0.14f, -0.11f, 0.09f, -0.05f];
                float reach = 0.42f + 0.72f * EaseOutCubic(impactU);

                for (int k = 0; k < 5; k++)
                {
                    float ang = -MathF.PI * 0.5f + k * (MathF.Tau / 5f) + angleJitter[k];
                    Vector2 nDir = new(MathF.Cos(ang), MathF.Sin(ang));
                    float len = needleLengths[k] * reach;
                    Vector2 nCenter = _targetLocal + nDir * (len * 0.46f);
                    DrawDiamondNeedle(nCenter, nDir, len * 0.60f, 4.0f * flashEnv, new Color(1.00f, 0.52f, 0.12f, 0.72f * flashEnv));
                    DrawDiamondNeedle(nCenter, nDir, len * 0.48f, 1.7f * flashEnv, new Color(1.00f, 0.97f, 0.84f, 1.00f * flashEnv));
                }

                DrawFeatheredEllipse(_targetLocal, 6.2f * (0.6f + 0.4f * flashEnv), 6.2f * (0.6f + 0.4f * flashEnv), 0f,
                    new Color(1.00f, 0.99f, 0.92f, flashEnv), 10);
            }
        }
    }

    // =========================================================================
    // 3. Rising Champagne-Amber Ash Feedback to Eclipse
    // =========================================================================

    private void DrawAshFeedback(float p)
    {
        Vector2 delta = _targetLocal - _originLocal;
        float dist = delta.Length();
        if (dist < 1f)
            return;

        Vector2 perp = new Vector2(-delta.Y, delta.X) / dist;
        float scale = Mathf.Clamp(dist / 620f, 0.55f, 1.35f);

        // 3 staggered glowing champagne-amber cinder wisps along opposing smooth S-curves
        ReadOnlySpan<float> starts = [0.00f, 0.08f, 0.16f];
        ReadOnlySpan<float> bowC1 = [-74f, 94f, -44f];
        ReadOnlySpan<float> bowC2 = [56f, -68f, 36f];
        ReadOnlySpan<float> sizeMul = [1.05f, 0.94f, 0.84f];

        Color ashOuter = new(0.76f, 0.56f, 0.28f, 1f);
        Color champagneMid = new(0.98f, 0.82f, 0.48f, 1f);
        Color pearlCore = new(1.00f, 0.96f, 0.84f, 1f);

        for (int w = 0; w < 3; w++)
        {
            float localP = (p - starts[w]) / AshAbsorbProgress;
            if (localP <= 0f || localP >= 1.18f)
                continue;

            float headT = EaseInOutSine(Mathf.Clamp(localP, 0f, 1f));
            float tailSpan = Mathf.Lerp(0.14f, 0.44f, MathF.Sin(Mathf.Clamp(localP, 0f, 1f) * MathF.PI));
            float tailT = localP <= 1f
                ? Mathf.Max(0f, headT - tailSpan)
                : Mathf.Lerp(1f - 0.16f, 1f, Mathf.Clamp((localP - 1f) / 0.18f, 0f, 1f));

            float alphaEnv = SmoothStep(0f, 0.10f, localP) * (1f - SmoothStep(0.94f, 1.18f, localP));
            if (alphaEnv <= 0.004f || headT <= tailT + 0.005f)
                continue;

            Vector2 c1 = _originLocal.Lerp(_targetLocal, 0.30f) + perp * (bowC1[w] * scale);
            Vector2 c2 = _originLocal.Lerp(_targetLocal, 0.72f) + perp * (bowC2[w] * scale);

            for (int i = 0; i < AshTrailSamples; i++)
            {
                float s = (float)i / (AshTrailSamples - 1);
                float t = Mathf.Lerp(tailT, headT, s);
                _curvePts[i] = EvalCubicBezier(_originLocal, c1, c2, _targetLocal, t);
            }

            ComputeCurveNormals(AshTrailSamples);

            float mul = sizeMul[w];
            for (int i = 0; i < AshTrailSamples - 1; i++)
            {
                float s0 = (float)i / (AshTrailSamples - 1);
                float s1 = (float)(i + 1) / (AshTrailSamples - 1);
                float a0 = MathF.Pow(s0, 1.35f) * alphaEnv;
                float a1 = MathF.Pow(s1, 1.35f) * alphaEnv;

                // Translucent golden-ash smoke filament
                DrawFeatheredRibbonSegment(
                    _curvePts[i], _curvePts[i + 1],
                    _curveNormals[i], _curveNormals[i + 1],
                    7.8f * mul * (0.25f + 0.75f * s0),
                    7.8f * mul * (0.25f + 0.75f * s1),
                    WithAlpha(ashOuter, 0.30f * a0), WithAlpha(ashOuter, 0.30f * a1),
                    WithAlpha(ashOuter, 0f), WithAlpha(ashOuter, 0f));

                // Fine champagne-amber filament core
                DrawFeatheredRibbonSegment(
                    _curvePts[i], _curvePts[i + 1],
                    _curveNormals[i], _curveNormals[i + 1],
                    2.5f * mul * MathF.Pow(s0, 1.1f),
                    2.5f * mul * MathF.Pow(s1, 1.1f),
                    WithAlpha(champagneMid, 0.78f * a0), WithAlpha(champagneMid, 0.78f * a1),
                    WithAlpha(champagneMid, 0f), WithAlpha(champagneMid, 0f));
            }

            // Two delicate drifting ash flecks trailing the filament
            for (int f = 0; f < 2; f++)
            {
                float ft = headT - (0.10f + f * 0.14f);
                if (ft <= 0.04f || ft >= 0.96f)
                    continue;
                Vector2 fp = EvalCubicBezier(_originLocal, c1, c2, _targetLocal, ft);
                float sway = MathF.Sin(p * 12f + w * 2.1f + f * 3.7f) * 7f;
                fp += perp * sway;
                DrawSolidDisc(fp, (1.4f - f * 0.35f) * mul, WithAlpha(champagneMid, 0.58f * alphaEnv));
            }

            // Glowing champagne-amber ember head
            if (localP <= 1.04f)
            {
                Vector2 head = _curvePts[AshTrailSamples - 1];
                Vector2 tan = _curvePts[AshTrailSamples - 1] - _curvePts[AshTrailSamples - 2];
                Vector2 hDir = tan.LengthSquared() > 0.001f ? tan.Normalized() : Vector2.Up;
                float headFade = alphaEnv * (1f - SmoothStep(0.92f, 1.04f, localP));
                DrawFeatheredEllipse(head, 12.5f * mul, 12.5f * mul, 0f, WithAlpha(champagneMid, 0.44f * headFade), 12);
                DrawDiamondNeedle(head, hDir, 10.5f * mul, 2.8f * mul, WithAlpha(champagneMid, 0.85f * headFade));
                DrawFeatheredEllipse(head, 3.6f * mul, 3.6f * mul, 0f, WithAlpha(pearlCore, 0.98f * headFade), 10);
            }
        }

        // Subtle soft pearl-gold absorption bloom right on the Eclipse orb upon arrival
        if (p >= 0.72f)
        {
            float absT = Mathf.Clamp((p - 0.72f) / 0.28f, 0f, 1f);
            float env = MathF.Sin(MathF.Pow(absT, 0.55f) * MathF.PI);
            if (env > 0.004f)
            {
                float rOuter = Mathf.Lerp(28f, 84f, EaseOutCubic(absT));
                DrawFeatheredEllipse(_targetLocal, rOuter, rOuter, 0f, new Color(0.96f, 0.84f, 0.56f, 0.32f * env), 18);
                DrawFeatheredEllipse(_targetLocal, rOuter * 0.46f, rOuter * 0.46f, 0f, new Color(1.00f, 0.95f, 0.82f, 0.56f * env), 14);
                DrawSoftRing(_targetLocal, Mathf.Lerp(18f, 68f, EaseOutCubic(absT)), 3.8f * env,
                    new Color(1.00f, 0.91f, 0.68f, 0.42f * env), 22);
                DrawDiffractionStar(_targetLocal, 34f * env, 0.24f, champagneMid, pearlCore, env * 0.65f);
            }
        }
    }

    // =========================================================================
    // 4. Glacial-Cyan Lunar Frost Wind Ribbons to Frozen Cards
    // =========================================================================

    private void DrawFrostWind(float p)
    {
        Vector2 delta = _targetLocal - _originLocal;
        float dist = delta.Length();
        if (dist < 1f)
            return;

        Vector2 perp = new Vector2(-delta.Y, delta.X) / dist;
        float sign = (_variantIndex & 1) == 0 ? 1f : -1f;
        float scale = Mathf.Clamp(dist / 640f, 0.55f, 1.35f);
        float spread = (1.0f + (_variantIndex % 3) * 0.18f) * scale;

        Vector2 c1 = _originLocal.Lerp(_targetLocal, 0.32f) + perp * (sign * 64f * spread);
        Vector2 c2 = _originLocal.Lerp(_targetLocal, 0.70f) - perp * (sign * 48f * spread);

        const float arriveP = 0.66f;
        float flightU = Mathf.Clamp(p / arriveP, 0f, 1f);
        float headT = EaseOutCubic(flightU);
        float tailT = p <= arriveP
            ? Mathf.Max(0f, headT - Mathf.Lerp(0.18f, 0.56f, flightU))
            : Mathf.Lerp(0.44f, 1.00f, EaseOutCubic(Mathf.Clamp((p - arriveP) / (1f - arriveP), 0f, 1f)));

        float env = SmoothStep(0f, 0.14f, p) * (1f - SmoothStep(0.68f, 1.0f, p));

        Color frostOuter = new(0.24f, 0.66f, 0.90f, 1f);
        Color frostMid = new(0.62f, 0.92f, 1.00f, 1f);
        Color frostCore = new(0.92f, 0.99f, 1.00f, 1f);

        if (env > 0.004f && headT > tailT + 0.008f)
        {
            // Two softly braided glacial wind streams (primary + delicate companion draft)
            for (int strand = 0; strand < 2; strand++)
            {
                float strandMul = strand == 0 ? 1.0f : 0.58f;
                float strandPhase = strand == 0 ? 0f : MathF.PI;
                float weaveAmp = strand == 0 ? 5.5f : 11.0f;

                for (int i = 0; i < FrostRibbonSamples; i++)
                {
                    float s = (float)i / (FrostRibbonSamples - 1);
                    float t = Mathf.Lerp(tailT, headT, s);
                    float wave = MathF.Sin(t * MathF.Tau * 1.4f + strandPhase + _variantIndex * 0.9f) * weaveAmp * MathF.Sin(t * MathF.PI);
                    _curvePts[i] = EvalCubicBezier(_originLocal, c1, c2, _targetLocal, t) + perp * wave;
                }

                ComputeCurveNormals(FrostRibbonSamples);

                for (int i = 0; i < FrostRibbonSamples - 1; i++)
                {
                    float s0 = (float)i / (FrostRibbonSamples - 1);
                    float s1 = (float)(i + 1) / (FrostRibbonSamples - 1);
                    float bell0 = MathF.Sin(s0 * MathF.PI);
                    float bell1 = MathF.Sin(s1 * MathF.PI);
                    float a0 = bell0 * (0.35f + 0.65f * s0) * env * strandMul;
                    float a1 = bell1 * (0.35f + 0.65f * s1) * env * strandMul;

                    DrawFeatheredRibbonSegment(
                        _curvePts[i], _curvePts[i + 1],
                        _curveNormals[i], _curveNormals[i + 1],
                        10.5f * strandMul * bell0, 10.5f * strandMul * bell1,
                        WithAlpha(frostOuter, 0.30f * a0), WithAlpha(frostOuter, 0.30f * a1),
                        WithAlpha(frostOuter, 0f), WithAlpha(frostOuter, 0f));

                    DrawFeatheredRibbonSegment(
                        _curvePts[i], _curvePts[i + 1],
                        _curveNormals[i], _curveNormals[i + 1],
                        3.4f * strandMul * bell0, 3.4f * strandMul * bell1,
                        WithAlpha(frostMid, 0.72f * a0), WithAlpha(frostMid, 0.72f * a1),
                        WithAlpha(frostMid, 0f), WithAlpha(frostMid, 0f));
                }
            }

            // 3 tiny drifting ice-dust motes inside the slipstream
            for (int m = 0; m < 3; m++)
            {
                float mt = headT - (0.08f + m * 0.13f);
                if (mt <= 0.03f || mt >= 0.98f)
                    continue;
                Vector2 mp = EvalCubicBezier(_originLocal, c1, c2, _targetLocal, mt);
                mp += perp * (MathF.Sin(mt * 14f + m * 2.3f + _variantIndex) * 11f);
                DrawSolidDisc(mp, 1.5f - m * 0.25f, WithAlpha(frostCore, 0.74f * env));
            }
        }

        // Pale 6-point ice-crystal star glint landing on the frozen card
        if (p >= 0.58f)
        {
            float glintT = Mathf.Clamp((p - 0.58f) / 0.42f, 0f, 1f);
            float glintEnv = MathF.Sin(MathF.Pow(glintT, 0.48f) * MathF.PI);
            if (glintEnv > 0.004f)
            {
                float r = Mathf.Lerp(10f, 26f, EaseOutCubic(glintT));
                float spin = glintT * 0.35f + _variantIndex * 0.42f;
                DrawFeatheredEllipse(_targetLocal, r * 0.92f, r * 0.92f, 0f, WithAlpha(frostMid, 0.36f * glintEnv), 12);

                for (int axis = 0; axis < 3; axis++)
                {
                    float ang = spin + axis * (MathF.PI / 3f);
                    Vector2 d = new(MathF.Cos(ang), MathF.Sin(ang));
                    DrawDiamondNeedle(_targetLocal, d, r, 2.8f * glintEnv, WithAlpha(frostMid, 0.68f * glintEnv));
                    DrawDiamondNeedle(_targetLocal, d, r * 0.88f, 1.2f * glintEnv, WithAlpha(frostCore, 0.96f * glintEnv));
                }

                DrawFeatheredEllipse(_targetLocal, 4.2f * glintEnv, 4.2f * glintEnv, 0f, WithAlpha(frostCore, glintEnv), 8);
            }
        }
    }

    // =========================================================================
    // 5. Eclipse Unbinding Finale Overlay ("日月解离 · 归序黎明")
    // =========================================================================

    private void DrawEclipseUnbinding(float p)
    {
        Vector2 moonPos = _originLocal;
        Vector2 sunPos = _targetLocal;
        Vector2 midPos = (moonPos + sunPos) * 0.5f;
        Vector2 spanVec = sunPos - moonPos;
        float distSq = spanVec.LengthSquared();
        float dist = distSq > 0.0001f ? MathF.Sqrt(distSq) : 0f;

        Color pearlCore = new(1.00f, 0.99f, 0.95f, 1f);
        Color pearlMid = new(0.99f, 0.95f, 0.86f, 1f);
        Color solarOuter = new(0.96f, 0.70f, 0.24f, 1f);
        Color solarMid = new(1.00f, 0.87f, 0.52f, 1f);
        Color lunarOuter = new(0.42f, 0.68f, 0.96f, 1f);
        Color lunarMid = new(0.78f, 0.90f, 1.00f, 1f);

        // 1) Intertwined Dual Optical Tear Ribbons (p ∈ [0.00, 0.42], snapping gently around p ≈ 0.34)
        if (p <= 0.42f && dist >= 8f)
        {
            float u = Mathf.Clamp(p / 0.42f, 0f, 1f);
            Vector2 perp = new(-spanVec.Y / dist, spanVec.X / dist);
            float scale = Mathf.Clamp(dist / 640f, 0.25f, 1.35f);
            float riseEnv = SmoothStep(0.00f, 0.06f, p);
            float fadeEnv = 1f - SmoothStep(0.28f, 0.42f, p);
            float ribbonEnv = riseEnv * fadeEnv;
            float stretchThin = Mathf.Lerp(1.22f, 0.28f, EaseOutCubic(u));
            float neckStrength = SmoothStep(0.18f, 0.34f, p) * 0.62f;
            float gapHalf = p >= 0.30f ? SmoothStep(0.30f, 0.42f, p) * 0.44f : 0f;

            if (ribbonEnv > 0.004f)
            {
                // Strand 0: pearl-ivory core filament; Strand 1: warm solar gold; Strand 2: cool lunar silver
                for (int strand = 0; strand < 3; strand++)
                {
                    float waveAmp;
                    float waveFreq;
                    float wavePhase;
                    float outerW;
                    float coreW;
                    float strandAlpha;
                    Color leftOuter;
                    Color rightOuter;
                    Color leftCore;
                    Color rightCore;

                    if (strand == 0)
                    {
                        waveAmp = 9.5f * scale * (1f - 0.45f * u);
                        waveFreq = 1.10f;
                        wavePhase = p * 5.2f;
                        outerW = 10.5f * stretchThin;
                        coreW = 2.8f * stretchThin;
                        strandAlpha = ribbonEnv * 0.96f;
                        leftOuter = lunarMid.Lerp(pearlMid, 0.55f);
                        rightOuter = solarMid.Lerp(pearlMid, 0.55f);
                        leftCore = pearlCore;
                        rightCore = pearlCore;
                    }
                    else if (strand == 1)
                    {
                        waveAmp = 23.0f * scale * (1f - 0.35f * u);
                        waveFreq = 1.65f;
                        wavePhase = -p * 7.0f + 0.35f;
                        outerW = 12.0f * stretchThin;
                        coreW = 2.4f * stretchThin;
                        strandAlpha = ribbonEnv * 0.84f;
                        leftOuter = solarOuter.Lerp(pearlMid, 0.25f);
                        rightOuter = solarOuter;
                        leftCore = solarMid;
                        rightCore = pearlCore;
                    }
                    else
                    {
                        waveAmp = 23.0f * scale * (1f - 0.35f * u);
                        waveFreq = 1.65f;
                        wavePhase = -p * 7.0f + 0.35f + MathF.PI;
                        outerW = 12.0f * stretchThin;
                        coreW = 2.4f * stretchThin;
                        strandAlpha = ribbonEnv * 0.84f;
                        leftOuter = lunarOuter;
                        rightOuter = lunarOuter.Lerp(pearlMid, 0.25f);
                        leftCore = pearlCore;
                        rightCore = lunarMid;
                    }

                    if (gapHalf <= 0.002f)
                    {
                        DrawUnbindingRibbonSpan(
                            moonPos, sunPos, perp,
                            0.0f, 1.0f,
                            waveAmp, waveFreq, wavePhase,
                            outerW, coreW, strandAlpha, neckStrength,
                            leftOuter, rightOuter, leftCore, rightCore,
                            0f);
                    }
                    else
                    {
                        float leftEnd = 0.5f - gapHalf;
                        float rightStart = 0.5f + gapHalf;
                        if (leftEnd > 0.08f)
                        {
                            DrawUnbindingRibbonSpan(
                                moonPos, sunPos, perp,
                                0.0f, leftEnd,
                                waveAmp, waveFreq, wavePhase,
                                outerW, coreW, strandAlpha, neckStrength,
                                leftOuter, rightOuter, leftCore, rightCore,
                                gapHalf);
                        }
                        if (rightStart < 0.92f)
                        {
                            DrawUnbindingRibbonSpan(
                                moonPos, sunPos, perp,
                                rightStart, 1.0f,
                                waveAmp, waveFreq, wavePhase,
                                outerW, coreW, strandAlpha, neckStrength,
                                leftOuter, rightOuter, leftCore, rightCore,
                                gapHalf);
                        }
                    }

                    // Delicate diamond glints peeling off the snapping filament tips around p ≈ 0.34
                    if (p >= 0.29f)
                    {
                        float snapU = Mathf.Clamp((p - 0.29f) / 0.13f, 0f, 1f);
                        float snapEnv = SmoothStep(0f, 0.24f, snapU) * (1f - SmoothStep(0.45f, 1f, snapU));
                        if (snapEnv > 0.01f)
                        {
                            float leftTipS = MathF.Max(0.14f, 0.5f - gapHalf);
                            float rightTipS = MathF.Min(0.86f, 0.5f + gapHalf);
                            float tipRise = -snapU * (16f + strand * 7f);
                            float tipR = (5.4f - strand * 0.7f) * (0.75f + 0.40f * snapEnv);

                            Vector2 lTip = moonPos.Lerp(sunPos, leftTipS)
                                + perp * (MathF.Sin(leftTipS * MathF.Tau * waveFreq + wavePhase) * waveAmp * MathF.Sin(leftTipS * MathF.PI))
                                + new Vector2(-snapU * (10f + strand * 5f), tipRise);
                            Vector2 rTip = moonPos.Lerp(sunPos, rightTipS)
                                + perp * (MathF.Sin(rightTipS * MathF.Tau * waveFreq + wavePhase) * waveAmp * MathF.Sin(rightTipS * MathF.PI))
                                + new Vector2(snapU * (10f + strand * 5f), tipRise);

                            DrawDiamondNeedle(lTip, Vector2.Right, tipR * 2.2f, tipR * 0.26f, WithAlpha(lunarMid, 0.78f * snapEnv));
                            DrawDiamondNeedle(lTip, Vector2.Down, tipR * 1.9f, tipR * 0.24f, WithAlpha(lunarMid, 0.72f * snapEnv));
                            DrawDiamondNeedle(lTip, Vector2.Right, tipR * 0.75f, tipR * 0.62f, WithAlpha(pearlCore, 0.96f * snapEnv));

                            DrawDiamondNeedle(rTip, Vector2.Right, tipR * 2.2f, tipR * 0.26f, WithAlpha(solarMid, 0.78f * snapEnv));
                            DrawDiamondNeedle(rTip, Vector2.Down, tipR * 1.9f, tipR * 0.24f, WithAlpha(solarMid, 0.72f * snapEnv));
                            DrawDiamondNeedle(rTip, Vector2.Right, tipR * 0.75f, tipR * 0.62f, WithAlpha(pearlCore, 0.96f * snapEnv));
                        }
                    }
                }
            }
        }

        // 2) Center Astronomical 4-Point Diffraction Star (p ∈ [0.00, 0.28], ZERO circle hoop!)
        if (p <= 0.28f)
        {
            float starU = Mathf.Clamp(p / 0.28f, 0f, 1f);
            float rise = Mathf.Lerp(0.42f, 1.0f, SmoothStep(0.0f, 0.10f, starU));
            float decay = MathF.Pow(1f - starU, 1.65f);
            float starEnv = rise * decay;
            if (starEnv > 0.004f)
            {
                float starScale = 0.60f + 0.56f * EaseOutCubic(starU);
                DrawUnbindingDiffractionStar(midPos, starScale, starEnv, lunarMid, solarMid, pearlMid, pearlCore);
            }
        }

        // 3) 28 Soaring Twin Stardust Motes & Diamond Glints (p ∈ [0.04, 1.00]: 14 lunar silver + 14 solar gold)
        if (p >= 0.04f)
        {
            float halfSpan = MathF.Abs(sunPos.X - moonPos.X) * 0.5f;
            float refSpan = MathF.Max(halfSpan, 180f);
            float yScale = Mathf.Clamp(refSpan / 340f, 0.55f, 1.35f);
            Color lunarIce = new(0.88f, 0.95f, 1.00f, 1f);
            Color solarHoney = new(0.99f, 0.80f, 0.40f, 1f);
            Color solarChampagne = new(1.00f, 0.92f, 0.68f, 1f);
            Vector2 diagA = new(0.70710677f, 0.70710677f);
            Vector2 diagB = new(0.70710677f, -0.70710677f);

            for (int i = 0; i < s_unbindingMotes.Length; i++)
            {
                UnbindingMoteSeed seed = s_unbindingMotes[i];
                float localT = (p - seed.Delay) / seed.Lifetime;
                if (localT <= 0f || localT >= 1f)
                    continue;

                float env = SmoothStep(0.0f, 0.14f, localT) * (1f - SmoothStep(0.56f, 1.0f, localT));
                if (env <= 0.005f)
                    continue;

                float sideSign = seed.IsSun ? 1f : -1f;
                float birthEase = EaseOutCubic(Mathf.Clamp(seed.Delay / 0.36f, 0f, 1f));
                float spawnX = _splitOriginLocal.X + sideSign * (refSpan * seed.SpawnPathFrac * (0.28f + 0.72f * birthEase));
                float spawnY = _splitOriginLocal.Y + seed.SpawnOffsetY * yScale;

                float travelEase = 1f - MathF.Pow(1f - localT, 1.85f);
                float riseEase = localT * (0.45f + 0.55f * travelEase);
                float sway = MathF.Sin(localT * seed.SwayFreq * MathF.PI + seed.Phase) * seed.SwayAmp * MathF.Sin(localT * MathF.PI);

                Vector2 pos = new(
                    spawnX + sideSign * seed.DriftX * yScale * travelEase + sway,
                    spawnY + seed.RiseY * yScale * riseEase);

                float twinkle = 0.56f + 0.44f * MathF.Sin(p * seed.TwinkleFreq * MathF.Tau + seed.Phase);
                float alpha = env * (0.58f + 0.42f * twinkle);
                float r = seed.Size * (0.72f + 0.36f * twinkle) * (0.78f + 0.22f * (1f - localT));

                Color outerTint = seed.IsSun
                    ? solarOuter.Lerp(solarHoney, seed.TintMix)
                    : lunarOuter.Lerp(lunarMid, seed.TintMix);
                Color midTint = seed.IsSun
                    ? solarMid.Lerp(solarChampagne, seed.TintMix)
                    : lunarMid.Lerp(lunarIce, seed.TintMix);

                // Soft diamond halo (ZERO circles)
                DrawDiamondNeedle(pos, Vector2.Right, r * 2.15f, r * 1.55f, WithAlpha(outerTint, 0.26f * alpha));

                // Delicate 4-point cross twinkle
                float crossLen = r * (2.25f + 0.95f * twinkle);
                DrawDiamondNeedle(pos, Vector2.Right, crossLen, MathF.Max(0.75f, r * 0.24f), WithAlpha(midTint, 0.74f * alpha));
                DrawDiamondNeedle(pos, Vector2.Down, crossLen * 0.90f, MathF.Max(0.70f, r * 0.22f), WithAlpha(midTint, 0.70f * alpha));

                if (seed.Size >= 6.2f)
                {
                    float diagLen = r * (1.25f + 0.45f * twinkle);
                    DrawDiamondNeedle(pos, diagA, diagLen, MathF.Max(0.55f, r * 0.14f), WithAlpha(pearlCore, 0.44f * alpha));
                    DrawDiamondNeedle(pos, diagB, diagLen, MathF.Max(0.55f, r * 0.14f), WithAlpha(pearlCore, 0.44f * alpha));
                }

                // Crisp pinpoint diamond core
                DrawDiamondNeedle(pos, Vector2.Right, r * 0.80f, r * 0.62f, WithAlpha(pearlCore, 0.98f * alpha));
            }
        }
    }

    private void DrawUnbindingRibbonSpan(
        Vector2 moonPos,
        Vector2 sunPos,
        Vector2 perp,
        float sStart,
        float sEnd,
        float waveAmp,
        float waveFreq,
        float wavePhase,
        float outerHalfWidth,
        float coreHalfWidth,
        float env,
        float neckStrength,
        Color leftOuter,
        Color rightOuter,
        Color leftCore,
        Color rightCore,
        float gapHalf)
    {
        for (int i = 0; i < UnbindingRibbonSamples; i++)
        {
            float frac = (float)i / (UnbindingRibbonSamples - 1);
            float s = Mathf.Lerp(sStart, sEnd, frac);
            float archEnv = MathF.Sin(s * MathF.PI);
            float wave = MathF.Sin(s * MathF.Tau * waveFreq + wavePhase) * waveAmp * archEnv;
            _curvePts[i] = moonPos.Lerp(sunPos, s) + perp * wave;
        }

        ComputeCurveNormals(UnbindingRibbonSamples);

        bool hasGap = gapHalf > 0.002f;
        float tipPinchW = hasGap ? SmoothStep(0.002f, 0.045f, gapHalf) : 0f;
        for (int i = 0; i < UnbindingRibbonSamples - 1; i++)
        {
            float s0 = Mathf.Lerp(sStart, sEnd, (float)i / (UnbindingRibbonSamples - 1));
            float s1 = Mathf.Lerp(sStart, sEnd, (float)(i + 1) / (UnbindingRibbonSamples - 1));

            float end0 = SmoothStep(0.05f, 0.22f, s0) * SmoothStep(0.05f, 0.22f, 1.0f - s0);
            float end1 = SmoothStep(0.05f, 0.22f, s1) * SmoothStep(0.05f, 0.22f, 1.0f - s1);
            if (hasGap)
            {
                float tip0 = s0 < 0.5f ? SmoothStep(0f, 0.09f, sEnd - s0) : SmoothStep(0f, 0.09f, s0 - sStart);
                float tip1 = s1 < 0.5f ? SmoothStep(0f, 0.09f, sEnd - s1) : SmoothStep(0f, 0.09f, s1 - sStart);
                end0 *= Mathf.Lerp(1.0f, tip0, tipPinchW);
                end1 *= Mathf.Lerp(1.0f, tip1, tipPinchW);
            }

            float neck0 = 1.0f - neckStrength * MathF.Sin(s0 * MathF.PI);
            float neck1 = 1.0f - neckStrength * MathF.Sin(s1 * MathF.PI);
            float a0 = end0 * env * (0.45f + 0.55f * neck0);
            float a1 = end1 * env * (0.45f + 0.55f * neck1);
            if (a0 <= 0.003f && a1 <= 0.003f)
                continue;

            Color o0 = leftOuter.Lerp(rightOuter, s0);
            Color o1 = leftOuter.Lerp(rightOuter, s1);
            Color c0 = leftCore.Lerp(rightCore, s0);
            Color c1 = leftCore.Lerp(rightCore, s1);

            DrawFeatheredRibbonSegment(
                _curvePts[i], _curvePts[i + 1],
                _curveNormals[i], _curveNormals[i + 1],
                outerHalfWidth * end0 * neck0,
                outerHalfWidth * end1 * neck1,
                WithAlpha(o0, 0.34f * a0), WithAlpha(o1, 0.34f * a1),
                WithAlpha(o0, 0f), WithAlpha(o1, 0f));

            DrawFeatheredRibbonSegment(
                _curvePts[i], _curvePts[i + 1],
                _curveNormals[i], _curveNormals[i + 1],
                coreHalfWidth * end0 * neck0,
                coreHalfWidth * end1 * neck1,
                WithAlpha(c0, 0.90f * a0), WithAlpha(c1, 0.90f * a1),
                WithAlpha(c0, 0f), WithAlpha(c1, 0f));
        }
    }

    private void DrawUnbindingDiffractionStar(
        Vector2 center,
        float scale,
        float env,
        Color lunarTint,
        Color solarTint,
        Color pearlMid,
        Color pearlCore)
    {
        float hLen = 215f * scale;
        float vLen = 138f * scale;
        float dLen = 84f * scale;
        Vector2 diagA = new(0.70710677f, 0.70710677f);
        Vector2 diagB = new(0.70710677f, -0.70710677f);

        // Elongated wide atmospheric streak blades (cool silver bias leftward, warm gold bias rightward)
        DrawDiamondNeedle(center, Vector2.Right, hLen * 1.18f, 15.0f * env, WithAlpha(pearlMid, 0.28f * env));
        DrawDiamondNeedle(center + new Vector2(-hLen * 0.30f, 0f), Vector2.Right, hLen * 0.72f, 9.5f * env, WithAlpha(lunarTint, 0.32f * env));
        DrawDiamondNeedle(center + new Vector2(hLen * 0.30f, 0f), Vector2.Right, hLen * 0.72f, 9.5f * env, WithAlpha(solarTint, 0.34f * env));
        DrawDiamondNeedle(center, Vector2.Down, vLen * 1.12f, 11.5f * env, WithAlpha(pearlMid, 0.30f * env));

        // Razor-sharp horizontal & vertical primary diffraction needles
        DrawDiamondNeedle(center, Vector2.Right, hLen * 1.04f, 5.2f * env, WithAlpha(pearlMid, 0.62f * env));
        DrawDiamondNeedle(center, Vector2.Down, vLen * 1.02f, 4.4f * env, WithAlpha(pearlMid, 0.58f * env));
        DrawDiamondNeedle(center, Vector2.Right, hLen, 2.3f * env, WithAlpha(pearlCore, 0.98f * env));
        DrawDiamondNeedle(center, Vector2.Down, vLen, 2.0f * env, WithAlpha(pearlCore, 0.96f * env));

        // Shorter 45-degree diagonal secondary diffraction needles
        DrawDiamondNeedle(center, diagA, dLen, 4.2f * env, WithAlpha(solarTint, 0.44f * env));
        DrawDiamondNeedle(center, diagB, dLen, 4.2f * env, WithAlpha(lunarTint, 0.44f * env));
        DrawDiamondNeedle(center, diagA, dLen * 0.92f, 1.45f * env, WithAlpha(pearlCore, 0.84f * env));
        DrawDiamondNeedle(center, diagB, dLen * 0.92f, 1.45f * env, WithAlpha(pearlCore, 0.84f * env));

        // Soft multi-stop pearl-gold core diamond (strictly diamond facets, ZERO circle hoop!)
        float coreS = 0.80f + 0.32f * env;
        DrawDiamondNeedle(center, Vector2.Right, 42f * coreS, 28f * coreS, WithAlpha(solarTint, 0.24f * env));
        DrawDiamondNeedle(center, Vector2.Right, 24f * coreS, 16f * coreS, WithAlpha(pearlMid, 0.56f * env));
        DrawDiamondNeedle(center, Vector2.Right, 10.5f * coreS, 7.5f * coreS, WithAlpha(pearlCore, 1.00f * env));
    }

    private static UnbindingMoteSeed[] BuildUnbindingMoteSeeds()
    {
        var seeds = new UnbindingMoteSeed[UnbindingMoteCount];
        int perSide = UnbindingMoteCount / 2;
        for (int i = 0; i < UnbindingMoteCount; i++)
        {
            bool isSun = i >= perSide;
            int localIdx = isSun ? i - perSide : i;
            float h0 = DetHash01(localIdx * 7 + (isSun ? 101 : 17));
            float h1 = DetHash01(localIdx * 13 + (isSun ? 211 : 43));
            float h2 = DetHash01(localIdx * 19 + (isSun ? 307 : 79));
            float h3 = DetHash01(localIdx * 23 + (isSun ? 409 : 113));
            float h4 = DetHash01(localIdx * 29 + (isSun ? 503 : 151));

            float baseDelay = 0.04f + (localIdx / (float)(perSide - 1)) * 0.28f;
            float delay = Mathf.Clamp(baseDelay + (h0 - 0.5f) * 0.04f, 0.04f, 0.36f);
            float maxLife = 0.99f - delay;
            float life = MathF.Min(maxLife, Mathf.Lerp(0.46f, 0.72f, h1));

            seeds[i] = new UnbindingMoteSeed(
                IsSun: isSun,
                Delay: delay,
                Lifetime: life,
                SpawnPathFrac: Mathf.Lerp(0.08f, 0.98f, (localIdx + 0.5f * h2) / perSide),
                SpawnOffsetY: Mathf.Lerp(-74f, 58f, h3),
                DriftX: Mathf.Lerp(34f, 205f, h2),
                RiseY: -Mathf.Lerp(48f, 192f, h4),
                SwayAmp: Mathf.Lerp(7f, 22f, h0),
                SwayFreq: Mathf.Lerp(2.1f, 4.9f, h3),
                Phase: h4 * MathF.Tau + (isSun ? 1.35f : 0.0f),
                Size: localIdx % 4 == 0 ? Mathf.Lerp(6.2f, 8.6f, h1) : Mathf.Lerp(3.1f, 5.8f, h1),
                TwinkleFreq: Mathf.Lerp(4.2f, 9.4f, h2),
                TintMix: h0);
        }

        return seeds;
    }

    private static float DetHash01(int seed)
    {
        uint x = unchecked((uint)seed) * 0x9E3779B9u + 0x85EBCA6Bu;
        x = (x ^ (x >> 16)) * 0x85EBCA6Bu;
        x = (x ^ (x >> 13)) * 0xC2B2AE35u;
        x ^= x >> 16;
        return (x & 0x00FFFFFFu) / 16777216.0f;
    }

    // =========================================================================
    // Low-Level Zero-GC Convex Drawing Primitives
    // =========================================================================

    private void ComputeCurveNormals(int count)
    {
        for (int i = 0; i < count; i++)
        {
            Vector2 tan = i == 0
                ? _curvePts[1] - _curvePts[0]
                : (i == count - 1
                    ? _curvePts[count - 1] - _curvePts[count - 2]
                    : _curvePts[i + 1] - _curvePts[i - 1]);
            float lenSq = tan.LengthSquared();
            if (lenSq > 0.0001f)
            {
                float inv = 1f / MathF.Sqrt(lenSq);
                _curveNormals[i] = new Vector2(-tan.Y * inv, tan.X * inv);
            }
            else
            {
                _curveNormals[i] = i > 0 ? _curveNormals[i - 1] : Vector2.Right;
            }
        }
    }

    private void DrawFeatheredRibbonSegment(
        Vector2 p0,
        Vector2 p1,
        Vector2 n0,
        Vector2 n1,
        float w0,
        float w1,
        Color c0,
        Color c1,
        Color edge0,
        Color edge1)
    {
        if ((w0 < 0.06f && w1 < 0.06f) || (c0.A <= 0.002f && c1.A <= 0.002f))
            return;

        if ((p1 - p0).LengthSquared() < 0.01f)
            return;

        if (w0 < 0.06f)
        {
            DrawTri(p0, p1, p1 - n1 * w1, c0, c1, edge1);
            DrawTri(p0, p1 + n1 * w1, p1, c0, edge1, c1);
            return;
        }

        if (w1 < 0.06f)
        {
            DrawTri(p0 - n0 * w0, p0, p1, edge0, c0, c1);
            DrawTri(p0, p0 + n0 * w0, p1, c0, edge0, c1);
            return;
        }

        // Left feathered half-quad (explicit triangles prevent earcut failure on tight curves)
        Vector2 l0 = p0 - n0 * w0;
        Vector2 l1 = p1 - n1 * w1;
        DrawTri(l0, p0, p1, edge0, c0, c1);
        DrawTri(l0, p1, l1, edge0, c1, edge1);
        // Right feathered half-quad
        Vector2 r0 = p0 + n0 * w0;
        Vector2 r1 = p1 + n1 * w1;
        DrawTri(p0, r0, r1, c0, edge0, edge1);
        DrawTri(p0, r1, p1, c0, edge1, c1);
    }

    private void DrawDiamondNeedle(Vector2 center, Vector2 unitDir, float halfLength, float halfWidth, Color color)
    {
        if (halfLength < 0.4f || halfWidth < 0.15f || color.A <= 0.002f)
            return;

        Vector2 perp = new(-unitDir.Y, unitDir.X);
        Vector2 tipA = center + unitDir * halfLength;
        Vector2 tipB = center - unitDir * halfLength;
        Vector2 sideR = center + perp * halfWidth;
        Vector2 sideL = center - perp * halfWidth;

        Color tipColor = new(color.R, color.G, color.B, 0f);
        // Keep razor-thin inner cores legible while smoothly feathering wider halo blades.
        Color sideColor = new(color.R, color.G, color.B, halfWidth <= 3.2f ? color.A * 0.42f : 0f);

        // 4 explicit triangles meeting at the bright center eliminate earcut diagonal ambiguity.
        DrawTri(center, tipA, sideR, color, tipColor, sideColor);
        DrawTri(center, sideR, tipB, color, sideColor, tipColor);
        DrawTri(center, tipB, sideL, color, tipColor, sideColor);
        DrawTri(center, sideL, tipA, color, sideColor, tipColor);
    }

    private void DrawFeatheredEllipse(
        Vector2 center,
        float rx,
        float ry,
        float rotationRad,
        Color centerColor,
        int segments)
    {
        if (rx < 0.3f || ry < 0.3f || centerColor.A <= 0.002f)
            return;

        float cosR = MathF.Cos(rotationRad);
        float sinR = MathF.Sin(rotationRad);
        Color edgeZero = new(centerColor.R, centerColor.G, centerColor.B, 0f);
        float step = MathF.Tau / segments;

        for (int i = 0; i < segments; i++)
        {
            float a0 = i * step;
            float a1 = (i + 1) * step;
            float lx0 = MathF.Cos(a0) * rx;
            float ly0 = MathF.Sin(a0) * ry;
            float lx1 = MathF.Cos(a1) * rx;
            float ly1 = MathF.Sin(a1) * ry;

            Vector2 p0 = new(center.X + lx0 * cosR - ly0 * sinR, center.Y + lx0 * sinR + ly0 * cosR);
            Vector2 p1 = new(center.X + lx1 * cosR - ly1 * sinR, center.Y + lx1 * sinR + ly1 * cosR);
            DrawTri(center, p0, p1, centerColor, edgeZero, edgeZero);
        }
    }

    private void DrawSoftRing(Vector2 center, float radius, float halfThickness, Color midColor, int segments)
    {
        if (radius < 1f || halfThickness < 0.2f || midColor.A <= 0.002f)
            return;

        float rIn = MathF.Max(0.5f, radius - halfThickness);
        float rOut = radius + halfThickness;
        Color zero = new(midColor.R, midColor.G, midColor.B, 0f);
        float step = MathF.Tau / segments;

        for (int i = 0; i < segments; i++)
        {
            float a0 = i * step;
            float a1 = (i + 1) * step;
            Vector2 d0 = new(MathF.Cos(a0), MathF.Sin(a0));
            Vector2 d1 = new(MathF.Cos(a1), MathF.Sin(a1));

            DrawQuad(center + d0 * rIn, center + d0 * radius, center + d1 * radius, center + d1 * rIn, zero, midColor, midColor, zero);
            DrawQuad(center + d0 * radius, center + d0 * rOut, center + d1 * rOut, center + d1 * radius, midColor, zero, zero, midColor);
        }
    }

    private static int[] CreateSequentialIndices(int capacity)
    {
        int[] indices = new int[capacity];
        for (int i = 0; i < capacity; i++)
            indices[i] = i;
        return indices;
    }

    private void EnsureBatchCapacity(int additional)
    {
        int needed = _batchCount + additional;
        if (needed <= _batchPts.Length)
            return;

        int nextCap = _batchPts.Length;
        while (nextCap < needed)
            nextCap *= 2;

        Array.Resize(ref _batchPts, nextCap);
        Array.Resize(ref _batchCols, nextCap);
        int oldLen = _batchIndices.Length;
        Array.Resize(ref _batchIndices, nextCap);
        for (int i = oldLen; i < nextCap; i++)
            _batchIndices[i] = i;
    }

    private void FlushTriBatch()
    {
        if (_batchCount < 3)
        {
            _batchCount = 0;
            return;
        }

        // Bypass Geometry2D::triangulate_polygon AND batch every _Draw() triangle into 1 native RenderingServer call.
        RenderingServer.CanvasItemAddTriangleArray(
            GetCanvasItem(),
            _batchIndices.AsSpan(0, _batchCount),
            _batchPts.AsSpan(0, _batchCount),
            _batchCols.AsSpan(0, _batchCount),
            ReadOnlySpan<Vector2>.Empty,
            ReadOnlySpan<int>.Empty,
            ReadOnlySpan<float>.Empty,
            default,
            -1);
        _batchCount = 0;
    }

    private void DrawSolidDisc(Vector2 center, float radius, Color color, int segments = 8)
    {
        if (radius <= 0.1f || color.A <= 0.002f)
            return;

        float step = MathF.Tau / segments;
        for (int i = 0; i < segments; i++)
        {
            float a0 = i * step;
            float a1 = (i + 1) * step;
            DrawTri(
                center,
                center + new Vector2(MathF.Cos(a0), MathF.Sin(a0)) * radius,
                center + new Vector2(MathF.Cos(a1), MathF.Sin(a1)) * radius,
                color, color, color);
        }
    }

    private static bool IsFiniteVec(Vector2 v) => float.IsFinite(v.X) && float.IsFinite(v.Y);

    private void DrawQuad(Vector2 p0, Vector2 p1, Vector2 p2, Vector2 p3, Color c0, Color c1, Color c2, Color c3)
    {
        DrawTri(p0, p1, p2, c0, c1, c2);
        DrawTri(p0, p2, p3, c0, c2, c3);
    }

    private void DrawTri(Vector2 p0, Vector2 p1, Vector2 p2, Color c0, Color c1, Color c2)
    {
        if (!IsFiniteVec(p0) || !IsFiniteVec(p1) || !IsFiniteVec(p2))
            return;
        float area2 = MathF.Abs((p1 - p0).Cross(p2 - p0));
        if (!float.IsFinite(area2) || area2 < 0.05f)
            return;

        EnsureBatchCapacity(3);
        int idx = _batchCount;
        _batchPts[idx] = p0;
        _batchPts[idx + 1] = p1;
        _batchPts[idx + 2] = p2;
        _batchCols[idx] = c0;
        _batchCols[idx + 1] = c1;
        _batchCols[idx + 2] = c2;
        _batchCount = idx + 3;
    }

    private static Vector2 EvalQuadBezier(Vector2 p0, Vector2 p1, Vector2 p2, float t)
    {
        float u = 1f - t;
        return u * u * p0 + 2f * u * t * p1 + t * t * p2;
    }

    private static Vector2 EvalCubicBezier(Vector2 p0, Vector2 p1, Vector2 p2, Vector2 p3, float t)
    {
        float u = 1f - t;
        float uu = u * u;
        float tt = t * t;
        return uu * u * p0 + 3f * uu * t * p1 + 3f * u * tt * p2 + tt * t * p3;
    }

    private static Color SampleThreeStop(Color a, Color b, Color c, float t)
    {
        float clamped = Mathf.Clamp(t, 0f, 1f);
        return clamped < 0.5f
            ? a.Lerp(b, clamped * 2f)
            : b.Lerp(c, (clamped - 0.5f) * 2f);
    }

    private static Color WithAlpha(Color c, float a) => new(c.R, c.G, c.B, Mathf.Clamp(a, 0f, 1f));

    private static float SmoothStep(float edge0, float edge1, float x)
    {
        float t = Mathf.Clamp((x - edge0) / (edge1 - edge0), 0f, 1f);
        return t * t * (3f - 2f * t);
    }

    private static float EaseOutCubic(float t)
    {
        float inv = 1f - Mathf.Clamp(t, 0f, 1f);
        return 1f - inv * inv * inv;
    }

    private static float EaseInCubic(float t)
    {
        float c = Mathf.Clamp(t, 0f, 1f);
        return c * c * c;
    }

    private static float EaseInOutSine(float t)
    {
        float c = Mathf.Clamp(t, 0f, 1f);
        return -(MathF.Cos(MathF.PI * c) - 1f) * 0.5f;
    }
}
