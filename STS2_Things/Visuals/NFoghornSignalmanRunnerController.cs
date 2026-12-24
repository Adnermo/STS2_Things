using System;
using Godot;
using MegaCrit.Sts2.Core.Bindings.MegaSpine;
using MegaCrit.Sts2.Core.Entities.Creatures;
using MegaCrit.Sts2.Core.Helpers;
using MegaCrit.Sts2.Core.Nodes.Combat;
using MegaCrit.Sts2.Core.TestSupport;
using STS2_Things.Hooks;
using STS2_Things.Platform;

namespace STS2_Things.Visuals;

/// <summary>
/// OpenDeck 2.5D depth, wrought-iron railing occluder &amp; live railway-signal atmosphere controller for
/// <see cref="Monsters.ThingsFoghornSignalman"/> (信号灯守).
/// - Maintains strict relative Z-order inside <c>SceneContainer</c> (<c>-10</c>, <c>ZAsRelative = true</c>):
///   * <c>NJourneyTrainBackground/Layer_00</c> (scrolling sea/snow sky + OpenDeck base plate): <c>ZIndex = -8</c> (effective <c>-18</c>)
///   * <c>signalmanNode</c> (sprinting right outside the balcony railing): <c>ZIndex = -7</c> (effective <c>-17</c>;
///     its <c>%StateDisplay</c>/<c>%HealthBar</c> &amp; <c>%Intents</c> elevated by <c>+7</c> to <c>-10</c>)
///   * Clipped OpenDeck wrought-iron railing &amp; floor curb occluder (<c>x = 42%..100%</c>, <c>y = 0%..62%</c> of OpenDeck plate):
///     <c>ZIndex = -6</c> (effective <c>-16</c>, strictly behind left-side players at <c>-10</c>!)
///   * Dynamic signal atmosphere &amp; sea/snow spray streaks (<see cref="NFoghornSignalmanRunnerController"/>):
///     <c>ZIndex = -5</c> (effective <c>-15</c>, subtle live red/green lantern haze &amp; track spray over curb edge!)
/// - Zero RNG consumption, headless-safe, and cleanly restores <c>SetCorsairWindowDepthActive(false)</c> on exit.
/// </summary>
public partial class NFoghornSignalmanRunnerController : Node2D
{
    public const int BackgroundLayerZIndex = NCorsairZiplineCable.BackgroundLayerZIndex; // -8
    public const int RunnerZIndex = NCorsairZiplineCable.ShipZIndex;                     // -7
    public const int RailingOccluderZIndex = NCorsairZiplineCable.SillOccluderZIndex;   // -6
    public const int SignalVfxZIndex = -5;
    public const int RunnerUiZIndex = NCorsairZiplineCable.ShipUiZIndex;                // +7

    // Covers right half of the OpenDeck plate (starting at x ≈ 776px in 1920-space, clear of left-side players!)
    // and top 62% of the plate height (open wrought-iron balusters + solid iron curb + Signalman boot depth).
    private const float CropMinXFrac = 0.42f;
    private const float CropMaxYFrac = 0.62f;

    private const string InteriorLightingLowPerfShaderPath = "res://shaders/backgrounds/train_interior_lighting_lowperf.gdshader";
    private static Shader? _sharedRailingShader;
    private static readonly StringName ParamTimeSec = new("time_sec");
    private static readonly StringName ParamTravelOffset = new("travel_offset");
    private static readonly StringName[] StaticRailingShaderParams =
    [
        new("window_mask"),
        new("motion_direction"),
        new("pole_spacing"),
        new("horizon_y"),
        new("floor_light_slope_x"),
        new("floor_light_strength"),
        new("ruined_vista"),
        new("sconce_y"),
        new("sconce_glow_strength"),
        new("sconce_xs_a"),
        new("sconce_xs_b"),
        new("forest_theme"),
        new("emerald_forest_theme"),
        new("parallel_train_glow"),
        new("forest_canopy_tex"),
        new("stone_arch_tex"),
        new("plate_uv_y_range"),
    ];

    private static readonly Color GreenHazeCore = new(0.24f, 0.96f, 0.62f, 0.22f);
    private static readonly Color RedHazeCore = new(0.98f, 0.22f, 0.26f, 0.26f);
    private static readonly Color RailSparkColor = new(1.00f, 0.86f, 0.44f, 0.68f);
    private static readonly Color ForestDustColor = new(0.86f, 0.96f, 0.64f, 0.44f);
    private static readonly Color RailShadowColor = new(0.05f, 0.08f, 0.07f, 0.42f);

    private static NFoghornSignalmanRunnerController? _active;

    private Creature? _signalmanCreature;
    private NCreature? _signalmanNode;
    private NCreature? _elevatedRef;
    private CanvasItem? _cachedHpCanvas;
    private CanvasItem? _cachedIntentCanvas;
    private NJourneyTrainBackground? _backgroundOverride;
    private NJourneyTrainBackground? _cachedBg;
    private NJourneyTrainBackground? _depthConfiguredBg;
    private bool _windowDepthSafe;
    private bool _runnerUiElevatedByController;
    private Control? _railingClip;
    private TextureRect? _railingTexRect;
    private ShaderMaterial? _railingLightMat;
    private ShaderMaterial? _syncedPlateMat;
    private Shader? _syncedPlateShader;
    private NJourneyTrainBackground.TrainDamagePreset _lastPreset = (NJourneyTrainBackground.TrainDamagePreset)(-1);
    private NJourneyTrainBackground.TrainBackdropTheme _lastTheme = (NJourneyTrainBackground.TrainBackdropTheme)(-1);
    private float _lastTimeSec = float.NaN;
    private float _lastTravelOffset = float.NaN;
    private bool _layoutInitialized;
    private bool _lastVisible;
    private Texture2D? _lastTexture;
    private Vector2 _lastPlateSize;
    private Transform2D _lastPlateInContainer;
    private Color _lastModulate;
    private Color _lastSelfModulate;
    private bool _isRedSignal;
    private float _time;
    private float _flareStrength;
    private float _clearPulseStrength;
    private bool _exiting;

    public static NFoghornSignalmanRunnerController? Active =>
        _active != null && GodotObject.IsInstanceValid(_active) && _active.IsInsideTree()
            ? _active
            : null;

    public static NFoghornSignalmanRunnerController? EnsureAttached(Creature signalman, NJourneyTrainBackground? bgOverride = null)
    {
        NCreature? node = Sts2VersionSeam.GetCreatureNode(signalman)
            ?? (TestMode.IsOff ? signalman.GetCreatureNode() : null);
        if (node == null || !GodotObject.IsInstanceValid(node) || !node.IsInsideTree())
            return null;

        Node? container = node.GetParent();
        if (container == null || !GodotObject.IsInstanceValid(container))
            return null;

        NFoghornSignalmanRunnerController? existing = container.GetNodeOrNull<NFoghornSignalmanRunnerController>("ThingsFoghornSignalmanRunner");
        if (existing != null && GodotObject.IsInstanceValid(existing) && !existing._exiting)
        {
            existing._signalmanCreature = signalman;
            existing._signalmanNode = node;
            if (bgOverride != null)
                existing._backgroundOverride = bgOverride;
            _active = existing;
            existing.EnsureRailingOccluder(container);
            existing.SyncRailingOccluder();
            existing.EnforceCombatZOrder();
            existing.QueueRedraw();
            return existing;
        }

        var ctrl = new NFoghornSignalmanRunnerController
        {
            Name = "ThingsFoghornSignalmanRunner",
            ZAsRelative = true,
            ZIndex = 0,
            ProcessPriority = 40,
            _signalmanCreature = signalman,
            _signalmanNode = node,
            _backgroundOverride = bgOverride,
        };
        container.AddChild(ctrl);
        _active = ctrl;
        ctrl.EnsureRailingOccluder(container);
        ctrl.SyncRailingOccluder();
        ctrl.EnforceCombatZOrder();
        ctrl.QueueRedraw();
        return ctrl;
    }

    public void SetSignalRed(bool isRed)
    {
        _isRedSignal = isRed;
        _flareStrength = MathF.Max(_flareStrength, 0.55f);
        QueueRedraw();
    }

    public void TriggerRedViolationFlare()
    {
        _isRedSignal = true;
        _flareStrength = 1.0f;
        QueueRedraw();
    }

    public void TriggerGreenClearPulse()
    {
        _isRedSignal = false;
        _clearPulseStrength = 1.0f;
        QueueRedraw();
    }

    public override void _ExitTree()
    {
        _exiting = true;
        if (_active == this)
            _active = null;
        if (_depthConfiguredBg != null && GodotObject.IsInstanceValid(_depthConfiguredBg))
            _depthConfiguredBg.SetCorsairWindowDepthActive(false);
        _depthConfiguredBg = null;
        _cachedBg = null;
        _windowDepthSafe = false;
        _runnerUiElevatedByController = false;
        _elevatedRef = null;
        _cachedHpCanvas = null;
        _cachedIntentCanvas = null;
        _railingLightMat = null;
        _syncedPlateMat = null;
        _syncedPlateShader = null;
        _layoutInitialized = false;
        if (_railingClip != null && GodotObject.IsInstanceValid(_railingClip) && !_railingClip.IsQueuedForDeletion())
            _railingClip.QueueFreeSafely();
        _railingClip = null;
        _railingTexRect = null;
        base._ExitTree();
    }

    public override void _Process(double delta)
    {
        if (_exiting)
            return;

        float dt = (float)Math.Max(0.0, delta);
        _time += dt;
        if (_flareStrength > 0f)
            _flareStrength = MathF.Max(0f, _flareStrength - dt * 2.1f);
        if (_clearPulseStrength > 0f)
            _clearPulseStrength = MathF.Max(0f, _clearPulseStrength - dt * 2.0f);

        if ((_signalmanNode == null || !GodotObject.IsInstanceValid(_signalmanNode)) && _signalmanCreature != null)
            _signalmanNode = Sts2VersionSeam.GetCreatureNode(_signalmanCreature) ?? _signalmanCreature.GetCreatureNode();

        SyncRailingOccluder();
        EnforceCombatZOrder();

        if (IsVisibleInTree())
            QueueRedraw();
    }

    public void EnforceCombatZOrder()
    {
        if (_exiting)
            return;

        bool useDepthSandwich = _windowDepthSafe &&
            _depthConfiguredBg != null &&
            GodotObject.IsInstanceValid(_depthConfiguredBg) &&
            GetParent() is CanvasItem containerCanvas &&
            _depthConfiguredBg.IsCorsairWindowDepthSafeFor(containerCanvas, RunnerZIndex);

        int targetVfxZ = useDepthSandwich ? SignalVfxZIndex : 0;
        int targetRunnerZ = useDepthSandwich ? RunnerZIndex : 0;

        if (!ZAsRelative)
            ZAsRelative = true;
        if (ZIndex != targetVfxZ)
            ZIndex = targetVfxZ;

        if (_railingClip != null && GodotObject.IsInstanceValid(_railingClip))
        {
            if (!useDepthSandwich)
            {
                if (_railingClip.Visible)
                    _railingClip.Visible = false;
                _lastVisible = false;
            }
            else
            {
                if (!_railingClip.ZAsRelative)
                    _railingClip.ZAsRelative = true;
                if (_railingClip.ZIndex != RailingOccluderZIndex)
                    _railingClip.ZIndex = RailingOccluderZIndex;
            }
        }

        if (_signalmanNode != null && GodotObject.IsInstanceValid(_signalmanNode))
        {
            if (!_signalmanNode.ZAsRelative)
                _signalmanNode.ZAsRelative = true;
            if (_signalmanNode.ZIndex != targetRunnerZ)
                _signalmanNode.ZIndex = targetRunnerZ;
            ElevateRunnerUi(_signalmanNode, useDepthSandwich);
        }
    }

    public override void _Draw()
    {
        if (_exiting || _signalmanNode == null || !GodotObject.IsInstanceValid(_signalmanNode))
            return;
        if (_signalmanCreature is { IsDead: true })
            return;

        // 1. Subtle painted railside lantern-light sheen across the open wrought-iron railing below the Signalman
        Vector2 lensLocal = ResolveLanternLensLocal();
        Color hazeBase = _isRedSignal ? RedHazeCore : GreenHazeCore;
        float pulse = 0.85f + 0.15f * MathF.Sin(_time * (_isRedSignal ? 6.8f : 4.2f)) + _flareStrength * 0.45f + _clearPulseStrength * 0.35f;
        Color beamOuter = new(hazeBase.R, hazeBase.G, hazeBase.B, Mathf.Clamp(hazeBase.A * pulse * 0.42f, 0f, 0.35f));
        Color beamInner = new(hazeBase.R, hazeBase.G, hazeBase.B, Mathf.Clamp(hazeBase.A * pulse * 0.78f, 0f, 0.52f));

        Vector2 tipFar = lensLocal + new Vector2(-420f, 22f);
        DrawColoredPolygon(
        [
            lensLocal + new Vector2(-4f, -14f),
            tipFar + new Vector2(0f, -112f),
            tipFar + new Vector2(0f, 128f),
            lensLocal + new Vector2(-4f, 18f),
        ], beamOuter);
        DrawColoredPolygon(
        [
            lensLocal + new Vector2(-4f, -7f),
            lensLocal + new Vector2(-240f, -44f),
            lensLocal + new Vector2(-240f, 56f),
            lensLocal + new Vector2(-4f, 9f),
        ], beamInner);

        // 2. Subtle grounded rail-contact shadow + deterministic wheel-rail spark & forest-wind streaks whipping LEFTWARD (-X) along the steel rail!
        Vector2 railAnchor = ToLocal(_signalmanNode.GlobalPosition) + new Vector2(0f, -2f);
        DrawColoredPolygon(
        [
            railAnchor + new Vector2(-158f, -4f),
            railAnchor + new Vector2(158f, -4f),
            railAnchor + new Vector2(142f, 5f),
            railAnchor + new Vector2(-142f, 5f),
        ], RailShadowColor);

        for (int i = 0; i < 6; i++)
        {
            float cyc = (_time * 3.1f + i * 0.173f) % 1f;
            bool isSpark = (i % 2) == 0;
            Color streakCol = isSpark ? RailSparkColor : ForestDustColor;
            float startX = isSpark ? (i == 0 ? -76f : 72f) : (96f - i * 24f);
            float x = railAnchor.X + startX - cyc * (isSpark ? 195f : 260f);
            float y = railAnchor.Y - MathF.Sin(cyc * MathF.PI) * (isSpark ? (16f + (i % 3) * 8f) : (26f + (i % 3) * 10f));
            float len = Mathf.Lerp(isSpark ? 26f : 20f, 7f, cyc);
            float alpha = MathF.Sin(cyc * MathF.PI) * streakCol.A;
            if (alpha > 0.02f)
            {
                DrawLine(
                    new Vector2(x, y),
                    new Vector2(x - len, y - (isSpark ? 2.4f : 1.6f)),
                    new Color(streakCol.R, streakCol.G, streakCol.B, alpha),
                    isSpark ? 2.5f : 2.0f,
                    antialiased: true);
            }
        }
    }

    private Vector2 ResolveLanternLensLocal()
    {
        if (_signalmanNode != null && GodotObject.IsInstanceValid(_signalmanNode))
        {
            MegaSprite? spineBody = _signalmanNode.Visuals?.SpineBody;
            if (spineBody != null && GodotObject.IsInstanceValid(spineBody.BoundObject))
            {
                Transform2D? xf = spineBody.GetGlobalBoneTransform("lantern_lens");
                if (xf.HasValue && float.IsFinite(xf.Value.Origin.X) && float.IsFinite(xf.Value.Origin.Y))
                    return ToLocal(xf.Value.Origin);
            }
            return ToLocal(_signalmanNode.GlobalPosition) + new Vector2(-19f, -287f);
        }
        return Vector2.Zero;
    }

    private void EnsureRailingOccluder(Node container)
    {
        if (_railingClip != null && GodotObject.IsInstanceValid(_railingClip) && _railingClip.GetParent() == container)
            return;

        Control? existing = container.GetNodeOrNull<Control>("ThingsSignalmanRailingOccluder");
        if (existing != null && GodotObject.IsInstanceValid(existing))
        {
            _railingClip = existing;
            _railingTexRect = existing.GetNodeOrNull<TextureRect>("PlateSlice") ?? CreatePlateSlice();
            if (_railingTexRect.GetParent() != _railingClip)
                _railingClip.AddChild(_railingTexRect);
            _layoutInitialized = false;
            return;
        }

        _railingClip = new Control
        {
            Name = "ThingsSignalmanRailingOccluder",
            ClipContents = true,
            MouseFilter = Control.MouseFilterEnum.Ignore,
            ZAsRelative = true,
            ZIndex = RailingOccluderZIndex,
            Visible = false,
        };
        _railingTexRect = CreatePlateSlice();
        _railingClip.AddChild(_railingTexRect);
        container.AddChild(_railingClip);
        _layoutInitialized = false;
    }

    private static TextureRect CreatePlateSlice() => new()
    {
        Name = "PlateSlice",
        MouseFilter = Control.MouseFilterEnum.Ignore,
    };

    private void SyncRailingOccluder()
    {
        if (_railingClip == null || !GodotObject.IsInstanceValid(_railingClip) ||
            _railingTexRect == null || !GodotObject.IsInstanceValid(_railingTexRect))
        {
            return;
        }

        Node? parentNode = GetParent();
        CanvasItem? containerCanvas = parentNode as CanvasItem;
        NJourneyTrainBackground? bg = _backgroundOverride != null && GodotObject.IsInstanceValid(_backgroundOverride)
            ? _backgroundOverride
            : (_cachedBg != null && GodotObject.IsInstanceValid(_cachedBg) && _cachedBg.IsInsideTree()
                ? _cachedBg
                : (_cachedBg = NJourneyTrainBackground.FindActiveBackground(parentNode)));

        if (!ReferenceEquals(_depthConfiguredBg, bg))
        {
            if (_depthConfiguredBg != null && GodotObject.IsInstanceValid(_depthConfiguredBg))
                _depthConfiguredBg.SetCorsairWindowDepthActive(false);
            _depthConfiguredBg = bg;
        }
        if (bg != null && GodotObject.IsInstanceValid(bg))
            bg.SetCorsairWindowDepthActive(true, containerCanvas);

        _windowDepthSafe = bg != null &&
            GodotObject.IsInstanceValid(bg) &&
            containerCanvas != null &&
            bg.IsCorsairWindowDepthSafeFor(containerCanvas, RunnerZIndex);

        TextureRect? plate = _windowDepthSafe ? bg?.InteriorPlate : null;
        if (!_windowDepthSafe ||
            plate == null || !GodotObject.IsInstanceValid(plate) || !plate.IsInsideTree() ||
            plate.Texture == null || !GodotObject.IsInstanceValid(plate.Texture) ||
            plate.Size.X < 4f || plate.Size.Y < 4f ||
            _railingClip.GetParent() is not CanvasItem container)
        {
            if (_railingClip.Visible)
                _railingClip.Visible = false;
            _lastVisible = false;
            return;
        }

        Transform2D plateInContainer = container.GetGlobalTransform().AffineInverse() * plate.GetGlobalTransform();
        bool dirty = !_layoutInitialized ||
            _lastVisible != plate.Visible ||
            !ReferenceEquals(_lastTexture, plate.Texture) ||
            _lastPlateSize != plate.Size ||
            !_lastPlateInContainer.IsEqualApprox(plateInContainer) ||
            _lastModulate != plate.Modulate ||
            _lastSelfModulate != plate.SelfModulate;

        if (dirty)
        {
            float cropX = plate.Size.X * CropMinXFrac;
            float cropW = MathF.Max(1f, plate.Size.X - cropX);
            float cropH = MathF.Max(1f, plate.Size.Y * CropMaxYFrac);
            Vector2 cropOrigin = new(cropX, 0f);

            _railingClip.Position = plateInContainer * cropOrigin;
            _railingClip.Rotation = plateInContainer.Rotation;
            _railingClip.Scale = plateInContainer.Scale;
            _railingClip.Size = new Vector2(cropW, cropH);
            _railingClip.Visible = plate.Visible;

            if (_railingTexRect.Texture != plate.Texture)
                _railingTexRect.Texture = plate.Texture;
            _railingTexRect.ExpandMode = plate.ExpandMode;
            _railingTexRect.StretchMode = plate.StretchMode;
            _railingTexRect.FlipH = plate.FlipH;
            _railingTexRect.FlipV = plate.FlipV;
            _railingTexRect.Modulate = plate.Modulate;
            _railingTexRect.SelfModulate = plate.SelfModulate;
            _railingTexRect.Position = -cropOrigin;
            _railingTexRect.Size = plate.Size;

            _layoutInitialized = true;
            _lastVisible = plate.Visible;
            _lastTexture = plate.Texture;
            _lastPlateSize = plate.Size;
            _lastPlateInContainer = plateInContainer;
            _lastModulate = plate.Modulate;
            _lastSelfModulate = plate.SelfModulate;
        }

        SyncRailingMaterial(bg!, plate.Material);
    }

    private void SyncRailingMaterial(NJourneyTrainBackground bg, Material? plateMaterial)
    {
        if (_railingTexRect == null || !GodotObject.IsInstanceValid(_railingTexRect))
            return;

        if (plateMaterial is ShaderMaterial plateMat)
        {
            Shader? plateShader = plateMat.Shader;
            bool plateUsesLowPerf = plateShader?.ResourcePath?.EndsWith(
                "train_interior_lighting_lowperf.gdshader",
                StringComparison.OrdinalIgnoreCase) == true;
            if (plateUsesLowPerf)
            {
                if (_railingTexRect.Material != plateMat)
                    _railingTexRect.Material = plateMat;
                _syncedPlateMat = plateMat;
                _syncedPlateShader = plateShader;
                _lastPreset = bg.CurrentPreset;
                _lastTheme = bg.CurrentTheme;
                return;
            }

            if (_sharedRailingShader == null || !GodotObject.IsInstanceValid(_sharedRailingShader))
                _sharedRailingShader = ResourceLoader.Load<Shader>(InteriorLightingLowPerfShaderPath);
            if (_sharedRailingShader != null && GodotObject.IsInstanceValid(_sharedRailingShader))
            {
                if (_railingLightMat == null || !GodotObject.IsInstanceValid(_railingLightMat))
                    _railingLightMat = new ShaderMaterial { Shader = _sharedRailingShader };
                else if (_railingLightMat.Shader != _sharedRailingShader)
                    _railingLightMat.Shader = _sharedRailingShader;

                if (_railingTexRect.Material != _railingLightMat)
                    _railingTexRect.Material = _railingLightMat;

                if (!ReferenceEquals(_syncedPlateMat, plateMat) ||
                    !ReferenceEquals(_syncedPlateShader, plateShader) ||
                    _lastPreset != bg.CurrentPreset ||
                    _lastTheme != bg.CurrentTheme)
                {
                    _syncedPlateMat = plateMat;
                    _syncedPlateShader = plateShader;
                    _lastPreset = bg.CurrentPreset;
                    _lastTheme = bg.CurrentTheme;
                    _lastTimeSec = float.NaN;
                    _lastTravelOffset = float.NaN;

                    for (int i = 0; i < StaticRailingShaderParams.Length; i++)
                    {
                        StringName param = StaticRailingShaderParams[i];
                        _railingLightMat.SetShaderParameter(param, plateMat.GetShaderParameter(param));
                    }
                }

                float timeSec = plateMat.GetShaderParameter(ParamTimeSec).AsSingle();
                if (float.IsNaN(_lastTimeSec) || MathF.Abs(timeSec - _lastTimeSec) > 1e-4f)
                {
                    _lastTimeSec = timeSec;
                    _railingLightMat.SetShaderParameter(ParamTimeSec, timeSec);
                }

                float travelOffset = plateMat.GetShaderParameter(ParamTravelOffset).AsSingle();
                if (float.IsNaN(_lastTravelOffset) || MathF.Abs(travelOffset - _lastTravelOffset) > 1e-4f)
                {
                    _lastTravelOffset = travelOffset;
                    _railingLightMat.SetShaderParameter(ParamTravelOffset, travelOffset);
                }
                return;
            }
        }

        if (_railingTexRect.Material != plateMaterial)
            _railingTexRect.Material = plateMaterial;
    }

    private void ElevateRunnerUi(NCreature runnerNode, bool useDepthSandwich)
    {
        if (!ReferenceEquals(_elevatedRef, runnerNode))
        {
            _elevatedRef = runnerNode;
            Node? healthBar = runnerNode.GetNodeOrNull("%StateDisplay")
                ?? runnerNode.GetNodeOrNull("StateDisplay")
                ?? runnerNode.GetNodeOrNull("%HealthBar")
                ?? runnerNode.GetNodeOrNull("HealthBar");
            _cachedHpCanvas = healthBar as CanvasItem;

            Node? intents = (Node?)runnerNode.IntentContainer
                ?? runnerNode.GetNodeOrNull("%Intents")
                ?? runnerNode.GetNodeOrNull("%IntentContainer")
                ?? runnerNode.GetNodeOrNull("Intents");
            _cachedIntentCanvas = intents as CanvasItem;
        }

        if (!useDepthSandwich)
        {
            if (_runnerUiElevatedByController)
            {
                if (_cachedHpCanvas != null && GodotObject.IsInstanceValid(_cachedHpCanvas) && _cachedHpCanvas.ZAsRelative)
                    _cachedHpCanvas.ZIndex = 0;
                if (_cachedIntentCanvas != null && GodotObject.IsInstanceValid(_cachedIntentCanvas) && _cachedIntentCanvas.ZAsRelative)
                    _cachedIntentCanvas.ZIndex = 0;
                _runnerUiElevatedByController = false;
                BossStateDisplayLayerPatch.Apply(runnerNode);
            }
            return;
        }

        _runnerUiElevatedByController = true;
        if (_cachedHpCanvas != null && GodotObject.IsInstanceValid(_cachedHpCanvas))
        {
            if (!_cachedHpCanvas.ZAsRelative)
                _cachedHpCanvas.ZAsRelative = true;
            if (_cachedHpCanvas.ZIndex != RunnerUiZIndex)
                _cachedHpCanvas.ZIndex = RunnerUiZIndex;
        }

        if (_cachedIntentCanvas != null && GodotObject.IsInstanceValid(_cachedIntentCanvas))
        {
            if (!_cachedIntentCanvas.ZAsRelative)
                _cachedIntentCanvas.ZAsRelative = true;
            if (_cachedIntentCanvas.ZIndex != RunnerUiZIndex)
                _cachedIntentCanvas.ZIndex = RunnerUiZIndex;
        }
    }
}
