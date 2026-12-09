using System;
using System.Collections.Generic;
using Godot;
using MegaCrit.Sts2.Core.Combat;
using MegaCrit.Sts2.Core.Nodes.Combat;
using MegaCrit.Sts2.Core.Nodes.Rooms;
using MegaCrit.Sts2.Core.Rooms;
using MegaCrit.Sts2.Core.Runs;
using STS2_Things.Config;

namespace STS2_Things.Visuals;

/// <summary>
/// Combat background controller for Act 3 "Journey" (征程) Infinitely Tall Wooden Cylindrical Library
/// with separated horizontal tiers rotating independently clockwise / counter-clockwise at random.
/// Supports dual depth mode:
///   - EnableInfiniteAscent = true (default): each separated horizontal bookshelf tier rotates smoothly
///     clockwise or counter-clockwise at a serene pace according to its per-floor deterministic hash.
///   - EnableInfiniteAscent = false: freezes the library rings into a serene static towering gaze
///     while keeping zenith light shafts, table lamp flicker, dust motes, and actor lighting alive.
/// </summary>
[GlobalClass]
public partial class NJourneyLibraryBackground : NThingsCombatBackground
{
    public const float NominalWidth = 2764.8f;
    public const float NominalHeight = 1296.0f;

    private const string ShaftShaderPath = "res://shaders/backgrounds/journey_library_shaft.gdshader";
    private const string ShaftLowPerfShaderPath = "res://shaders/backgrounds/journey_library_shaft_lowperf.gdshader";
    private const string ShaftRaysShaderPath = "res://shaders/backgrounds/journey_library_shaft_rays.gdshader";
    private const string ShaftRaysLowPerfShaderPath = "res://shaders/backgrounds/journey_library_shaft_rays_lowperf.gdshader";
    private const string ActorShadowShaderPath = "res://shaders/backgrounds/journey_actor_shadow.gdshader";

    private static readonly StringName ParamTimeSec = "time_sec";
    private static readonly StringName ParamAscentOffset = "ascent_offset";
    private static readonly StringName ParamRotationSeed = "rotation_seed";
    private static readonly StringName ParamMoodDay = "mood_day";
    private static readonly StringName ParamMoodDusk = "mood_dusk";
    private static readonly StringName ParamMoodNight = "mood_night";
    private static readonly StringName ParamBeamExposure = "beam_exposure";
    private static readonly StringName ParamActorAlpha = "actor_alpha";
    private static readonly StringName ParamShadowDirX = "shadow_dir_x";
    private static readonly StringName ParamShadowCycleScale = "shadow_cycle_scale";

    [Export]
    public bool EnableInfiniteAscent { get; set; } = true;

    [Export]
    public float AscentSpeedTiersPerSecond { get; set; } = 0.028f;

    [Export]
    public float RotationSeed { get; set; } = 10.0f;

    [Export]
    public bool RandomizeRotationSeedOnEnter { get; set; } = true;

    [Export]
    public bool EnableActorLightIntegration { get; set; } = true;

    private sealed class ShaftMaterialCache
    {
        public bool Initialized { get; set; }
        public float TimeSec { get; set; }
        public float AscentOffset { get; set; }
        public float RotationSeed { get; set; }
    }

    private sealed class LibraryActorBinding
    {
        public required ulong CreatureInstanceId { get; init; }
        public required NCreature Creature { get; init; }
        public required NCreatureVisuals Visuals { get; init; }
        public Color OriginalModulate { get; init; }
        public ColorRect? FloorShadowRect { get; set; }
        public ShaderMaterial? FloorShadowMaterial { get; set; }
        public bool HasShadowLayout { get; set; }
        public Vector2 LastShadowPos { get; set; }
        public Vector2 LastShadowSize { get; set; }
        public bool HasActorAlpha { get; set; }
        public float LastActorAlpha { get; set; }
    }

    private readonly List<ShaderMaterial> _shaftMaterials = new();
    private readonly List<ShaftMaterialCache> _shaftMaterialCaches = new();
    private readonly List<CanvasItem> _lanternNodes = new();
    private readonly List<(CpuParticles2D Node, Vector2 TargetGravity)> _pageParticles = new();
    private readonly Dictionary<NCreature, LibraryActorBinding> _actorBindings = new();
    private readonly HashSet<ulong> _tintedActorIds = new();
    private readonly List<NCreature> _actorScanBuffer = new();
    private readonly List<NCreature> _staleActors = new();

    private Control? _actorShadowHost;
    private Shader? _actorShadowShader;
    private bool _hasHostInvCache;
    private Transform2D _cachedHostGlobal = Transform2D.Identity;
    private Transform2D _cachedHostInv = Transform2D.Identity;

    private bool _subscribedPerfProfile;
    private bool _subscribedCombatEvents;
    private bool _paramsDirty = true;
    private bool _actorScanDirty = true;
    private float _actorScanCooldown;

    private float _elapsedTime;
    private float _ascentOffset;
    private float? _deterministicTimeOverride;
    private float? _deterministicAscentOverride;
    private float? _rotationSeedOverride;

    public float AscentOffset => _deterministicAscentOverride ?? _ascentOffset;
    public float EffectiveRotationSeed => _rotationSeedOverride ?? RotationSeed;
    public int LitActorCount => _actorBindings.Count;

    public override void _Ready()
    {
        base._Ready();

        if (GetNodeOrNull<Control>("Layer_00") is { } backLayer)
            backLayer.ZIndex = -2;
        if (GetNodeOrNull<Control>("Foreground") is { } foreground)
            foreground.ZIndex = 3;

        if (!_subscribedPerfProfile)
        {
            _subscribedPerfProfile = true;
            ThingsPerfProfile.Changed += OnPerfProfileChanged;
        }
        if (!_subscribedCombatEvents && CombatManager.Instance != null)
        {
            _subscribedCombatEvents = true;
            CombatManager.Instance.CreaturesChanged += OnCombatCreaturesChanged;
        }

        if (RandomizeRotationSeedOnEnter && !_rotationSeedOverride.HasValue)
            RotationSeed = DeriveRoomRotationSeed(RotationSeed);

        _paramsDirty = true;
        DiscoverSceneBindings();
        ApplyAllParameters();
        Callable.From(RefreshBindingsAndApply).CallDeferred();
    }

    public override void _ExitTree()
    {
        if (_subscribedPerfProfile)
        {
            _subscribedPerfProfile = false;
            ThingsPerfProfile.Changed -= OnPerfProfileChanged;
        }
        if (_subscribedCombatEvents && CombatManager.Instance != null)
        {
            _subscribedCombatEvents = false;
            CombatManager.Instance.CreaturesChanged -= OnCombatCreaturesChanged;
        }
        _actorScanCooldown = 0f;
        _actorScanDirty = true;
        _paramsDirty = true;
        _hasHostInvCache = false;
        RestoreAllActorBindings();
        base._ExitTree();
    }

    private void OnPerfProfileChanged()
    {
        if (!GodotObject.IsInstanceValid(this) || IsQueuedForDeletion())
            return;
        ApplyPerfProfile(applyParameters: true);
    }

    private void OnCombatCreaturesChanged(CombatState _)
    {
        _actorScanDirty = true;
    }

    public override void _Process(double delta)
    {
        float dt = (float)delta;
        if (_actorScanCooldown > 0f)
            _actorScanCooldown = MathF.Max(0f, _actorScanCooldown - dt);
        if (!_deterministicTimeOverride.HasValue)
            _elapsedTime += dt;
        if (EnableInfiniteAscent && !_deterministicAscentOverride.HasValue && !_deterministicTimeOverride.HasValue)
        {
            _ascentOffset = (_ascentOffset + dt * AscentSpeedTiersPerSecond) % 1000.0f;
            _paramsDirty = true;
        }

        ApplyAllParameters();
    }

    public void ApplyPerfProfile(bool applyParameters = true)
    {
        _paramsDirty = true;
        for (int i = 0; i < _shaftMaterials.Count; i++)
        {
            ShaderMaterial mat = _shaftMaterials[i];
            if (!GodotObject.IsInstanceValid(mat))
                continue;
            bool swapped =
                ThingsPerfProfile.SyncMaterialShaderVariant(mat, ShaftShaderPath, ShaftLowPerfShaderPath) ||
                ThingsPerfProfile.SyncMaterialShaderVariant(mat, ShaftRaysShaderPath, ShaftRaysLowPerfShaderPath);
            if (swapped && i < _shaftMaterialCaches.Count)
                _shaftMaterialCaches[i].Initialized = false;
        }

        float particleRatio = ThingsPerfProfile.IsMobileHardware() ? 0.45f : 0.60f;
        ThingsPerfProfile.ApplyParticleScaleRecursive(this, particleRatio, minAmount: 4);

        if (applyParameters && IsInsideTree())
        {
            _actorScanDirty = true;
            ApplyAllParameters();
        }
    }

    public void SetInfiniteAscent(bool enabled, float speedTiersPerSecond = 0.028f)
    {
        EnableInfiniteAscent = enabled;
        AscentSpeedTiersPerSecond = speedTiersPerSecond;
        if (!enabled)
            _deterministicAscentOverride = null;
        _paramsDirty = true;
        ApplyAllParameters();
    }

    public void SetDeterministicState(float? timeSeconds, float? ascentOffset = null)
    {
        _deterministicTimeOverride = timeSeconds;
        _deterministicAscentOverride = ascentOffset;
        _paramsDirty = true;
        ApplyAllParameters();
    }

    public void SetRotationSeed(float? seed)
    {
        _rotationSeedOverride = seed;
        _paramsDirty = true;
        ApplyAllParameters();
    }

    private static float DeriveRoomRotationSeed(float fallbackSeed)
    {
        IRunState? runState = RunManager.Instance?.DebugOnlyGetState();
        if (runState == null)
            return fallbackSeed;

        uint hash = 2166136261u;
        hash = (hash ^ (uint)runState.TotalFloor) * 16777619u;
        hash = (hash ^ (uint)runState.CurrentActIndex) * 16777619u;
        if (runState.CurrentRoom is CombatRoom combatRoom)
        {
            string entry = combatRoom.Encounter.Id.Entry;
            for (int i = 0; i < entry.Length; i++)
                hash = (hash ^ entry[i]) * 16777619u;
        }
        return 1.0f + (hash % 97u);
    }

    public void RefreshBindingsAndApply()
    {
        if (!GodotObject.IsInstanceValid(this))
            return;
        _paramsDirty = true;
        _actorScanDirty = true;
        DiscoverSceneBindings();
        ApplyAllParameters();
    }

    private void DiscoverSceneBindings()
    {
        _shaftMaterials.Clear();
        _shaftMaterialCaches.Clear();
        _lanternNodes.Clear();
        _pageParticles.Clear();
        _hasHostInvCache = false;
        CollectRecursive(this);
        EnsureActorShadowHost();

        for (int i = 0; i < _pageParticles.Count; i++)
        {
            (CpuParticles2D pages, Vector2 targetG) = _pageParticles[i];
            if (GodotObject.IsInstanceValid(pages) && pages.Gravity != targetG)
                pages.Gravity = targetG;
        }

        _actorScanDirty = true;
        ApplyPerfProfile(applyParameters: false);
    }

    private void CollectRecursive(Node node)
    {
        if (node == _actorShadowHost)
            return;

        if (node is CanvasItem ci)
        {
            if (ci.Material is ShaderMaterial mat)
            {
                if (!mat.ResourceLocalToScene)
                {
                    ShaderMaterial dup = (ShaderMaterial)mat.Duplicate();
                    dup.ResourceLocalToScene = true;
                    ci.Material = dup;
                    mat = dup;
                }
                if (!_shaftMaterials.Contains(mat))
                {
                    _shaftMaterials.Add(mat);
                    _shaftMaterialCaches.Add(new ShaftMaterialCache());
                }
            }

            string name = ci.Name.ToString();
            if (name.StartsWith("LanternGlow", StringComparison.Ordinal))
                _lanternNodes.Add(ci);
            if (ci is CpuParticles2D p && name.Contains("Page", StringComparison.Ordinal))
            {
                Vector2 targetGravity = name.Contains("Shaft", StringComparison.Ordinal)
                    ? new Vector2(0f, 7f)
                    : new Vector2(0f, 10f);
                _pageParticles.Add((p, targetGravity));
            }
        }

        int count = node.GetChildCount();
        for (int i = 0; i < count; i++)
            CollectRecursive(node.GetChild(i));
    }

    private void EnsureActorShadowHost()
    {
        Control? layer00 = GetNodeOrNull<Control>("Layer_00");
        if (layer00 == null || !GodotObject.IsInstanceValid(layer00))
            return;

        if (_actorShadowHost == null || !GodotObject.IsInstanceValid(_actorShadowHost))
        {
            _actorShadowHost = layer00.GetNodeOrNull<Control>("ActorFloorShadows");
            if (_actorShadowHost == null)
            {
                _actorShadowHost = new Control
                {
                    Name = "ActorFloorShadows",
                    MouseFilter = MouseFilterEnum.Ignore,
                };
                layer00.AddChild(_actorShadowHost);
            }
            _hasHostInvCache = false;
        }
        int lastIdx = layer00.GetChildCount() - 1;
        if (_actorShadowHost.GetIndex() != lastIdx)
        {
            layer00.MoveChild(_actorShadowHost, lastIdx);
            _hasHostInvCache = false;
        }
    }

    private void ApplyAllParameters()
    {
        float t = _deterministicTimeOverride ?? _elapsedTime;

        if (_paramsDirty)
        {
            float shaderTimeSec = _deterministicTimeOverride ?? -1.0f;
            float scroll = _deterministicAscentOverride ?? (EnableInfiniteAscent ? _ascentOffset : 0f);
            float rotSeed = EffectiveRotationSeed;

            for (int i = 0; i < _shaftMaterials.Count; i++)
            {
                ShaderMaterial mat = _shaftMaterials[i];
                if (!GodotObject.IsInstanceValid(mat))
                    continue;
                ShaftMaterialCache cache = _shaftMaterialCaches[i];
                bool init = !cache.Initialized;
                if (init || MathF.Abs(cache.TimeSec - shaderTimeSec) > 1e-5f)
                {
                    cache.TimeSec = shaderTimeSec;
                    mat.SetShaderParameter(ParamTimeSec, shaderTimeSec);
                }
                if (init || MathF.Abs(cache.AscentOffset - scroll) > 1e-5f)
                {
                    cache.AscentOffset = scroll;
                    mat.SetShaderParameter(ParamAscentOffset, scroll);
                }
                if (init || MathF.Abs(cache.RotationSeed - rotSeed) > 1e-5f)
                {
                    cache.RotationSeed = rotSeed;
                    mat.SetShaderParameter(ParamRotationSeed, rotSeed);
                }
                cache.Initialized = true;
            }
            _paramsDirty = false;
        }

        if (_lanternNodes.Count > 0)
        {
            float flicker = 0.90f + 0.10f * MathF.Sin(t * 2.4f);
            float lanAlpha = 0.68f * flicker;
            for (int i = 0; i < _lanternNodes.Count; i++)
            {
                CanvasItem lan = _lanternNodes[i];
                if (!GodotObject.IsInstanceValid(lan))
                    continue;
                Color c = lan.Modulate;
                if (MathF.Abs(c.A - lanAlpha) > 0.002f)
                {
                    c.A = lanAlpha;
                    lan.Modulate = c;
                }
            }
        }

        if (EnableActorLightIntegration && IsInsideTree())
            UpdateActorGrounding();
    }

    private void UpdateActorGrounding()
    {
        Viewport? viewport = GetViewport();
        if (viewport == null)
            return;

        if (_actorShadowHost == null || !GodotObject.IsInstanceValid(_actorShadowHost))
            EnsureActorShadowHost();

        bool shouldRescanActors =
            _deterministicTimeOverride.HasValue ||
            _actorScanDirty ||
            _actorBindings.Count == 0 ||
            _actorScanCooldown <= 0f;
        if (shouldRescanActors)
        {
            _actorScanDirty = false;
            _actorScanCooldown = ThingsPerfProfile.IsLowPerfEnabled ? 0.25f : 0.20f;
            _actorScanBuffer.Clear();
            CollectActiveCreatures(_actorScanBuffer);

            for (int i = 0; i < _actorScanBuffer.Count; i++)
            {
                NCreature creature = _actorScanBuffer[i];
                if (!_actorBindings.ContainsKey(creature))
                    TryBindActor(creature);
            }
        }

        if (_actorBindings.Count == 0)
            return;

        Transform2D shadowHostInv;
        if (_actorShadowHost != null && GodotObject.IsInstanceValid(_actorShadowHost))
        {
            Transform2D hostGlobal = _actorShadowHost.GetGlobalTransform();
            if (!_hasHostInvCache || hostGlobal != _cachedHostGlobal)
            {
                _cachedHostGlobal = hostGlobal;
                _cachedHostInv = hostGlobal.AffineInverse();
                _hasHostInvCache = true;
            }
            shadowHostInv = _cachedHostInv;
        }
        else
        {
            shadowHostInv = Transform2D.Identity;
        }

        bool hasStale = false;
        foreach (LibraryActorBinding binding in _actorBindings.Values)
        {
            NCreature creature = binding.Creature;
            NCreatureVisuals visuals = binding.Visuals;
            if (!GodotObject.IsInstanceValid(creature) || !creature.IsInsideTree() || !GodotObject.IsInstanceValid(visuals))
            {
                hasStale = true;
                continue;
            }

            if (binding.FloorShadowRect != null &&
                GodotObject.IsInstanceValid(binding.FloorShadowRect) &&
                binding.FloorShadowMaterial != null &&
                GodotObject.IsInstanceValid(binding.FloorShadowMaterial))
            {
                Vector2 feetGlobal = creature.GlobalPosition;
                Vector2 boundsSize = new(180f, 240f);
                if (visuals.Bounds != null && GodotObject.IsInstanceValid(visuals.Bounds))
                {
                    Rect2 bRect = visuals.Bounds.GetGlobalRect();
                    if (bRect.Size.X > 10f && bRect.Size.Y > 10f)
                    {
                        boundsSize = bRect.Size;
                        feetGlobal = new Vector2(bRect.Position.X + bRect.Size.X * 0.5f, bRect.Position.Y + bRect.Size.Y);
                    }
                }

                Vector2 feetLocal = shadowHostInv * feetGlobal;
                float shadowW = Math.Clamp(boundsSize.X * 2.15f, 260f, 600f);
                float shadowH = Math.Clamp(boundsSize.X * 0.72f, 92f, 200f);
                var shadowPos = new Vector2(feetLocal.X - shadowW * 0.50f, feetLocal.Y - shadowH * 0.44f);
                var shadowSize = new Vector2(shadowW, shadowH);
                if (!binding.HasShadowLayout ||
                    binding.LastShadowPos.DistanceSquaredTo(shadowPos) > 0.25f ||
                    binding.LastShadowSize.DistanceSquaredTo(shadowSize) > 0.25f)
                {
                    binding.HasShadowLayout = true;
                    binding.LastShadowPos = shadowPos;
                    binding.LastShadowSize = shadowSize;
                    binding.FloorShadowRect.Position = shadowPos;
                    binding.FloorShadowRect.Size = shadowSize;
                }
                bool vis = creature.IsVisibleInTree() && visuals.IsVisibleInTree();
                if (binding.FloorShadowRect.Visible != vis)
                    binding.FloorShadowRect.Visible = vis;

                float aAlpha = visuals.Modulate.A;
                if (!binding.HasActorAlpha || MathF.Abs(binding.LastActorAlpha - aAlpha) > 1e-4f)
                {
                    binding.HasActorAlpha = true;
                    binding.LastActorAlpha = aAlpha;
                    binding.FloorShadowMaterial.SetShaderParameter(ParamActorAlpha, aAlpha);
                }
            }
        }

        if (hasStale)
        {
            _staleActors.Clear();
            foreach (KeyValuePair<NCreature, LibraryActorBinding> kv in _actorBindings)
            {
                if (!GodotObject.IsInstanceValid(kv.Key) || !kv.Key.IsInsideTree() || !GodotObject.IsInstanceValid(kv.Value.Visuals))
                    _staleActors.Add(kv.Key);
            }
            for (int i = 0; i < _staleActors.Count; i++)
                UnbindActor(_staleActors[i]);
        }
    }

    private void TryBindActor(NCreature creature)
    {
        if (!GodotObject.IsInstanceValid(creature) || creature.Visuals == null || !GodotObject.IsInstanceValid(creature.Visuals))
            return;

        ColorRect? shadowRect = null;
        ShaderMaterial? shadowMat = null;
        if (_actorShadowHost != null && GodotObject.IsInstanceValid(_actorShadowHost))
        {
            _actorShadowShader ??= GD.Load<Shader>(ActorShadowShaderPath);
            if (_actorShadowShader != null)
            {
                shadowMat = new ShaderMaterial
                {
                    Shader = _actorShadowShader,
                    ResourceLocalToScene = true,
                };
                // Static library zenith shadow parameters uploaded ONCE at bind time instead of every frame!
                shadowMat.SetShaderParameter(ParamMoodDay, 0.55f);
                shadowMat.SetShaderParameter(ParamMoodDusk, 0.15f);
                shadowMat.SetShaderParameter(ParamMoodNight, 0.30f);
                shadowMat.SetShaderParameter(ParamBeamExposure, 0.52f);
                shadowMat.SetShaderParameter(ParamShadowDirX, 0.0f);
                shadowMat.SetShaderParameter(ParamShadowCycleScale, 0.85f);
                shadowRect = new ColorRect
                {
                    Name = $"Shadow_{creature.GetInstanceId()}",
                    MouseFilter = MouseFilterEnum.Ignore,
                    Material = shadowMat,
                };
                _actorShadowHost.AddChild(shadowRect);
            }
        }

        ulong creatureId = creature.GetInstanceId();
        Color originalModulate = creature.Visuals.Modulate;
        if (_tintedActorIds.Add(creatureId))
        {
            // Cozy warm amber-walnut library ambient tint applied once on bind so combat hit-flashes
            // and tint tweens on Visuals.Modulate are never overwritten every frame.
            creature.Visuals.Modulate = new Color(0.98f, 0.92f, 0.84f, originalModulate.A);
        }

        _actorBindings[creature] = new LibraryActorBinding
        {
            CreatureInstanceId = creatureId,
            Creature = creature,
            Visuals = creature.Visuals,
            OriginalModulate = originalModulate,
            FloorShadowRect = shadowRect,
            FloorShadowMaterial = shadowMat,
        };
    }

    private void UnbindActor(NCreature creature)
    {
        if (!_actorBindings.Remove(creature, out LibraryActorBinding? binding))
            return;

        _tintedActorIds.Remove(binding.CreatureInstanceId);

        if (GodotObject.IsInstanceValid(binding.Visuals))
            binding.Visuals.Modulate = new Color(binding.OriginalModulate.R, binding.OriginalModulate.G, binding.OriginalModulate.B, binding.Visuals.Modulate.A);

        if (binding.FloorShadowRect != null && GodotObject.IsInstanceValid(binding.FloorShadowRect))
            binding.FloorShadowRect.QueueFree();
    }

    private void RestoreAllActorBindings()
    {
        var keys = new List<NCreature>(_actorBindings.Keys);
        for (int i = 0; i < keys.Count; i++)
            UnbindActor(keys[i]);
        _actorBindings.Clear();
        _tintedActorIds.Clear();
    }

    private void CollectActiveCreatures(List<NCreature> results)
    {
        NCombatRoom? combatRoom = NCombatRoom.Instance;
        if (combatRoom != null && GodotObject.IsInstanceValid(combatRoom))
        {
            foreach (NCreature creature in combatRoom.CreatureNodes)
            {
                if (GodotObject.IsInstanceValid(creature) && creature.IsInsideTree())
                    results.Add(creature);
            }
            if (results.Count > 0)
                return;
        }

        Node? scope = GetParent();
        if (scope != null && GodotObject.IsInstanceValid(scope))
            ScanCreaturesRecursive(scope, results);
    }

    private static void ScanCreaturesRecursive(Node node, List<NCreature> results)
    {
        if (node is NCreature creature && GodotObject.IsInstanceValid(creature) && creature.IsInsideTree())
        {
            results.Add(creature);
            return;
        }

        int count = node.GetChildCount();
        for (int i = 0; i < count; i++)
            ScanCreaturesRecursive(node.GetChild(i), results);
    }
}
