using System;
using System.Collections.Generic;
using Godot;
using MegaCrit.Sts2.Core.Entities.Creatures;
using MegaCrit.Sts2.Core.Nodes.Combat;
using MegaCrit.Sts2.Core.Nodes.Rooms;

namespace STS2_Things.Visuals;

/// <summary>
/// Encounter-level visual rig for Overgrowth hanging-branch encounters.
/// Drives deterministic wind sway and damped-spring recoil on both the rear
/// wood/canopy layer (<c>BranchRig</c>) and foreground leaf overlay
/// (<c>ForegroundLeaves</c>), manages per-slot ground shadows, and exposes
/// live branch perch anchor positions for <see cref="NHangingCreatureVisuals"/>.
/// </summary>
[GlobalClass]
public partial class NHangingBranchEncounterVisuals : Control
{
    private sealed class ShadowAnimState
    {
        public required Sprite2D Sprite { get; init; }
        public required Vector2 BasePosition { get; init; }
        public required Vector2 BaseScale { get; init; }
        public required float BaseAlpha { get; init; }
        public bool IsDying { get; set; }
        public float DeathFadeElapsed { get; set; }
        public float DeathFadeDuration { get; set; } = 0.65f;
        public float LungeElapsed { get; set; }
        public float LungeDuration { get; set; }
        public bool DynamicTrackingActive { get; set; }
        public bool DynamicReturnActive { get; set; }
        public float DynamicOffsetX { get; set; }
        public float DynamicFloorHeightFactor { get; set; }
    }

    private const int SilkTetherSampleCount = 10;

    private static NHangingBranchEncounterVisuals? _active;

    private Node2D? _branchRig;
    private Node2D? _foregroundLeaves;
    private Node2D? _anchorsContainer;
    private Node2D? _floorShadowsContainer;
    private Node2D? _silkTethersContainer;

    private Vector2 _baseRigPosition = new Vector2(2150f, 180f);
    private float _baseRigRotation;

    private float _time;
    private float _recoilAngle;
    private float _recoilVel;
    private float _recoilY;
    private float _recoilYVel;

    private readonly Dictionary<string, ShadowAnimState> _shadows = new(StringComparer.Ordinal);
    private readonly Dictionary<string, Line2D> _silkTethers = new(StringComparer.Ordinal);

    public override void _EnterTree()
    {
        base._EnterTree();
        _active = this;
    }

    public override void _ExitTree()
    {
        CleanupSilkTethers();
        if (ReferenceEquals(_active, this))
            _active = null;
        base._ExitTree();
    }

    public override void _Ready()
    {
        base._Ready();
        _active = this;

        _branchRig = GetNodeOrNull<Node2D>("BranchRig");
        _foregroundLeaves = GetNodeOrNull<Node2D>("ForegroundLeaves");
        _anchorsContainer = GetNodeOrNull<Node2D>("BranchRig/Anchors");
        _floorShadowsContainer = GetNodeOrNull<Node2D>("FloorShadows");

        if (_branchRig != null)
        {
            _baseRigPosition = _branchRig.Position;
            _baseRigRotation = _branchRig.Rotation;
        }

        EnsureSilkTethersContainer();
        SyncForegroundLeavesTransform();
        CacheFloorShadows();
    }

    public static NHangingBranchEncounterVisuals? FindActive()
    {
        if (_active != null && GodotObject.IsInstanceValid(_active) && _active.IsInsideTree())
            return _active;

        NCombatRoom? room = NCombatRoom.Instance;
        if (room == null || !GodotObject.IsInstanceValid(room))
            return null;

        Control? enemyContainer = room.GetNodeOrNull<Control>("%EnemyContainer");
        if (enemyContainer == null || !GodotObject.IsInstanceValid(enemyContainer))
            return null;

        foreach (Node child in enemyContainer.GetChildren())
        {
            if (child is NHangingBranchEncounterVisuals visuals && GodotObject.IsInstanceValid(visuals))
            {
                _active = visuals;
                return visuals;
            }
        }

        return null;
    }

    public static NHangingBranchEncounterVisuals? FindForCreature(Creature? creature)
    {
        return FindActive();
    }

    public bool TryGetBranchAnchorGlobalPosition(string? slotName, out Vector2 globalPos)
    {
        Node2D? anchor = ResolveAnchorNode(slotName);
        if (anchor != null && GodotObject.IsInstanceValid(anchor))
        {
            globalPos = anchor.GlobalPosition;
            return true;
        }

        globalPos = Vector2.Zero;
        return false;
    }

    public void TriggerBranchRecoil(string? slotName, float strength = 1.0f)
    {
        float lever = slotName switch
        {
            "left" => 1.12f,
            "right" => 0.88f,
            _ => 1.0f,
        };

        // Branch extends to the left (-X) of pivot (2150, 180):
        // negative rotation swings the perch downward (+Y); positive swings upward (-Y).
        _recoilVel = Mathf.Clamp(_recoilVel - 0.16f * strength * lever, -0.55f, 0.55f);
        _recoilYVel = Mathf.Clamp(_recoilYVel + 26f * strength, -90f, 90f);
    }

    public void TriggerLungeShadow(string? slotName, float durationSec = 0.55f)
    {
        ShadowAnimState? state = ResolveShadowState(slotName);
        if (state == null || state.IsDying)
            return;

        state.LungeElapsed = 0f;
        state.LungeDuration = MathF.Max(0.1f, durationSec);
    }

    public void UpdateSilkTether(
        string? slotName,
        Vector2 tipGlobalPos,
        float alpha,
        float width,
        Color color,
        float tension)
    {
        if (alpha <= 0.01f)
        {
            ClearSilkTether(slotName);
            return;
        }

        EnsureSilkTethersContainer();
        if (_silkTethersContainer == null || !GodotObject.IsInstanceValid(_silkTethersContainer))
            return;

        if (!TryGetBranchAnchorGlobalPosition(slotName, out Vector2 anchorGlobal))
        {
            ClearSilkTether(slotName);
            return;
        }

        string key = NormalizeSlotKey(slotName);
        if (!_silkTethers.TryGetValue(key, out Line2D? line) || !GodotObject.IsInstanceValid(line))
        {
            line = new Line2D
            {
                Name = $"Silk_{key}",
                Antialiased = true,
                BeginCapMode = Line2D.LineCapMode.Round,
                EndCapMode = Line2D.LineCapMode.Round,
                JointMode = Line2D.LineJointMode.Round,
            };
            _silkTethersContainer.AddChild(line);
            _silkTethers[key] = line;
        }

        Vector2 p0 = _silkTethersContainer.ToLocal(anchorGlobal);
        Vector2 p2 = _silkTethersContainer.ToLocal(tipGlobalPos);
        float dist = p0.DistanceTo(p2);
        float clampedTension = Mathf.Clamp(tension, 0f, 1f);
        float sag = (1f - clampedTension) * Mathf.Min(95f, dist * 0.22f);
        Vector2 control = (p0 + p2) * 0.5f + new Vector2(0f, sag * 1.5f);

        Vector2[] points = new Vector2[SilkTetherSampleCount];
        float denom = SilkTetherSampleCount - 1;
        for (int i = 0; i < SilkTetherSampleCount; i++)
        {
            float t = i / denom;
            float inv = 1f - t;
            points[i] = (inv * inv * p0) + (2f * inv * t * control) + (t * t * p2);
        }

        line.Points = points;
        line.Width = MathF.Max(1f, width);
        line.DefaultColor = new Color(color.R, color.G, color.B, Mathf.Clamp(color.A * alpha, 0f, 1f));
        line.Visible = true;
    }

    public void ClearSilkTether(string? slotName)
    {
        string key = NormalizeSlotKey(slotName);
        if (_silkTethers.TryGetValue(key, out Line2D? line) && GodotObject.IsInstanceValid(line))
        {
            line.Visible = false;
            line.ClearPoints();
        }
    }

    public void SetFloorShadowDynamicTracking(string? slotName, float worldOffsetX, float floorHeightFactor)
    {
        ShadowAnimState? state = ResolveShadowState(slotName);
        if (state == null || state.IsDying || !GodotObject.IsInstanceValid(state.Sprite))
            return;

        float scaleX = _floorShadowsContainer != null && GodotObject.IsInstanceValid(_floorShadowsContainer)
            ? MathF.Max(0.01f, MathF.Abs(_floorShadowsContainer.GlobalScale.X))
            : 1f;

        state.DynamicTrackingActive = true;
        state.DynamicReturnActive = false;
        state.DynamicOffsetX = worldOffsetX / scaleX;
        state.DynamicFloorHeightFactor = Mathf.Clamp(floorHeightFactor, 0f, 1f);
        ApplyDynamicShadow(state);
    }

    public void ClearFloorShadowDynamicTracking(string? slotName)
    {
        ShadowAnimState? state = ResolveShadowState(slotName);
        if (state == null || state.IsDying)
            return;

        if (state.DynamicTrackingActive)
        {
            state.DynamicTrackingActive = false;
            state.DynamicReturnActive = true;
        }
    }

    public void NotifyCreatureDied(string? slotName)
    {
        ClearSilkTether(slotName);

        ShadowAnimState? state = ResolveShadowState(slotName);
        if (state != null && !state.IsDying)
        {
            state.IsDying = true;
            state.DeathFadeElapsed = 0f;
            state.DeathFadeDuration = 0.65f;
            state.LungeDuration = 0f;
            state.DynamicTrackingActive = false;
            state.DynamicReturnActive = false;
        }

        // Subtle upward rebound as weight leaves the branch.
        TriggerBranchRecoil(slotName, -0.7f);
    }

    public override void _Process(double delta)
    {
        base._Process(delta);

        float dt = Mathf.Clamp((float)delta, 0f, 0.05f);
        _time += dt;

        // Deterministic organic wind sway (two incommensurate sine harmonics).
        float windAngle =
            Mathf.Sin(_time * 1.15f) * 0.0085f +
            Mathf.Sin(_time * 2.3f + 0.7f) * 0.003f;

        // Damped harmonic spring for lunge/release recoil.
        const float angularStiffness = 58f;
        const float angularDamping = 6.2f;
        const float verticalStiffness = 64f;
        const float verticalDamping = 6.8f;

        _recoilVel += (-angularStiffness * _recoilAngle - angularDamping * _recoilVel) * dt;
        _recoilAngle = Mathf.Clamp(_recoilAngle + _recoilVel * dt, -0.065f, 0.065f);

        _recoilYVel += (-verticalStiffness * _recoilY - verticalDamping * _recoilYVel) * dt;
        _recoilY = Mathf.Clamp(_recoilY + _recoilYVel * dt, -18f, 18f);

        if (_branchRig != null && GodotObject.IsInstanceValid(_branchRig))
        {
            _branchRig.Position = _baseRigPosition + new Vector2(0f, _recoilY);
            _branchRig.Rotation = _baseRigRotation + windAngle + _recoilAngle;
        }

        SyncForegroundLeavesTransform();
        UpdateFloorShadows(dt);
        EnsureLivingHangingReticlesAboveForeground();
    }

    private void SyncForegroundLeavesTransform()
    {
        if (_branchRig == null || !GodotObject.IsInstanceValid(_branchRig))
            return;
        if (_foregroundLeaves == null || !GodotObject.IsInstanceValid(_foregroundLeaves))
            return;

        _foregroundLeaves.Position = _branchRig.Position;
        _foregroundLeaves.Rotation = _branchRig.Rotation;
    }

    private void EnsureSilkTethersContainer()
    {
        if (_silkTethersContainer != null && GodotObject.IsInstanceValid(_silkTethersContainer))
            return;

        _silkTethersContainer = new Node2D
        {
            Name = "SilkTethers",
            ZIndex = 0,
        };
        AddChild(_silkTethersContainer);

        // Place strictly after BranchRig and before ForegroundLeaves (ZIndex=1) so silk
        // strands emerge cleanly from behind the canopy foliage at each perch anchor.
        if (_branchRig != null && GodotObject.IsInstanceValid(_branchRig))
        {
            MoveChild(_silkTethersContainer, _branchRig.GetIndex() + 1);
        }
    }

    private void CleanupSilkTethers()
    {
        foreach (Line2D line in _silkTethers.Values)
        {
            if (GodotObject.IsInstanceValid(line))
                line.QueueFree();
        }
        _silkTethers.Clear();

        if (_silkTethersContainer != null && GodotObject.IsInstanceValid(_silkTethersContainer))
            _silkTethersContainer.QueueFree();
        _silkTethersContainer = null;
    }

    private static string NormalizeSlotKey(string? slotName)
    {
        return string.IsNullOrWhiteSpace(slotName) ? "center" : slotName;
    }

    private void CacheFloorShadows()
    {
        _shadows.Clear();
        if (_floorShadowsContainer == null || !GodotObject.IsInstanceValid(_floorShadowsContainer))
            return;

        foreach (Node child in _floorShadowsContainer.GetChildren())
        {
            if (child is not Sprite2D sprite)
                continue;

            string nodeName = sprite.Name.ToString();
            const string prefix = "Shadow_";
            string slotKey = nodeName.StartsWith(prefix, StringComparison.Ordinal)
                ? nodeName[prefix.Length..]
                : nodeName;

            _shadows[slotKey] = new ShadowAnimState
            {
                Sprite = sprite,
                BasePosition = sprite.Position,
                BaseScale = sprite.Scale,
                BaseAlpha = sprite.Modulate.A,
            };
        }
    }

    private Node2D? ResolveAnchorNode(string? slotName)
    {
        if (_anchorsContainer == null || !GodotObject.IsInstanceValid(_anchorsContainer))
            return null;

        if (!string.IsNullOrWhiteSpace(slotName))
        {
            Node2D? exact = _anchorsContainer.GetNodeOrNull<Node2D>($"Anchor_{slotName}");
            if (exact != null && GodotObject.IsInstanceValid(exact))
                return exact;
        }

        Node2D? center = _anchorsContainer.GetNodeOrNull<Node2D>("Anchor_center");
        if (center != null && GodotObject.IsInstanceValid(center))
            return center;

        foreach (Node child in _anchorsContainer.GetChildren())
        {
            if (child is Node2D fallback && GodotObject.IsInstanceValid(fallback))
                return fallback;
        }

        return null;
    }

    private ShadowAnimState? ResolveShadowState(string? slotName)
    {
        if (!string.IsNullOrWhiteSpace(slotName) && _shadows.TryGetValue(slotName, out ShadowAnimState? exact))
            return exact;

        if (_shadows.TryGetValue("center", out ShadowAnimState? center))
            return center;

        if (_shadows.Count == 1)
        {
            foreach (ShadowAnimState only in _shadows.Values)
                return only;
        }

        return null;
    }

    private static void ApplyDynamicShadow(ShadowAnimState state)
    {
        float h = state.DynamicFloorHeightFactor;
        state.Sprite.Position = new Vector2(state.BasePosition.X + state.DynamicOffsetX, state.BasePosition.Y);
        state.Sprite.Scale = state.BaseScale * (0.88f + 0.34f * h);
        Color mod = state.Sprite.Modulate;
        mod.A = Mathf.Clamp(state.BaseAlpha * (0.85f + 0.35f * h), 0f, 1f);
        state.Sprite.Modulate = mod;
    }

    private void UpdateFloorShadows(float dt)
    {
        foreach (ShadowAnimState state in _shadows.Values)
        {
            if (!GodotObject.IsInstanceValid(state.Sprite))
                continue;

            Color mod = state.Sprite.Modulate;

            if (state.IsDying)
            {
                state.DeathFadeElapsed += dt;
                float t = Mathf.Clamp(state.DeathFadeElapsed / state.DeathFadeDuration, 0f, 1f);
                mod.A = Mathf.Lerp(state.BaseAlpha, 0f, t);
                state.Sprite.Modulate = mod;
                state.Sprite.Scale = state.BaseScale * Mathf.Lerp(1f, 0.88f, t);
                continue;
            }

            if (state.DynamicTrackingActive)
            {
                ApplyDynamicShadow(state);
                continue;
            }

            if (state.DynamicReturnActive)
            {
                float blend = Mathf.Clamp(dt * 14f, 0f, 1f);
                state.Sprite.Position = state.Sprite.Position.Lerp(state.BasePosition, blend);
                state.Sprite.Scale = state.Sprite.Scale.Lerp(state.BaseScale, blend);
                mod.A = Mathf.Lerp(mod.A, state.BaseAlpha, blend);
                state.Sprite.Modulate = mod;

                if (state.Sprite.Position.DistanceTo(state.BasePosition) < 0.75f &&
                    state.Sprite.Scale.DistanceTo(state.BaseScale) < 0.005f &&
                    MathF.Abs(mod.A - state.BaseAlpha) < 0.005f)
                {
                    state.Sprite.Position = state.BasePosition;
                    state.Sprite.Scale = state.BaseScale;
                    mod.A = state.BaseAlpha;
                    state.Sprite.Modulate = mod;
                    state.DynamicReturnActive = false;
                }
                continue;
            }

            if (state.LungeDuration > 0f)
            {
                state.LungeElapsed += dt;
                float p = Mathf.Clamp(state.LungeElapsed / state.LungeDuration, 0f, 1f);
                float env = Mathf.Sin(p * Mathf.Pi);
                state.Sprite.Scale = new Vector2(
                    state.BaseScale.X * (1f + 0.24f * env),
                    state.BaseScale.Y * (1f + 0.18f * env));
                mod.A = Mathf.Min(1f, state.BaseAlpha * (1f + 0.45f * env));
                state.Sprite.Modulate = mod;

                if (p >= 1f)
                {
                    state.LungeDuration = 0f;
                    state.LungeElapsed = 0f;
                    state.Sprite.Scale = state.BaseScale;
                    mod.A = state.BaseAlpha;
                    state.Sprite.Modulate = mod;
                }
            }
        }
    }

    private static void EnsureLivingHangingReticlesAboveForeground()
    {
        NCombatRoom? room = NCombatRoom.Instance;
        if (room == null || !GodotObject.IsInstanceValid(room))
            return;

        foreach (NCreature creatureNode in room.CreatureNodes)
        {
            if (!GodotObject.IsInstanceValid(creatureNode) ||
                creatureNode.Entity == null ||
                creatureNode.Entity.IsDead ||
                creatureNode.Visuals is not NHangingCreatureVisuals)
            {
                continue;
            }

            CanvasItem? reticle = creatureNode.GetNodeOrNull<CanvasItem>("%SelectionReticle");
            if (reticle != null && GodotObject.IsInstanceValid(reticle) && reticle.ZIndex < 1)
                reticle.ZIndex = 1;

            if (creatureNode.IntentContainer != null &&
                GodotObject.IsInstanceValid(creatureNode.IntentContainer) &&
                creatureNode.IntentContainer.ZIndex < 1)
            {
                creatureNode.IntentContainer.ZIndex = 1;
            }
        }
    }
}
