using System;
using System.Collections.Generic;
using Godot;
using MegaCrit.Sts2.Core.Bindings.MegaSpine;
using MegaCrit.Sts2.Core.Combat;
using MegaCrit.Sts2.Core.Entities.Creatures;
using MegaCrit.Sts2.Core.Entities.Players;
using MegaCrit.Sts2.Core.Logging;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Models.Powers;
using MegaCrit.Sts2.Core.Nodes.Combat;
using STS2_Things.Powers;
using static STS2_Things.Platform.Sts2VersionSeam;

namespace STS2_Things.Visuals;

/// <summary>
/// Native Spine visual controller for 贪婪巨著 (<c>ThingsGreedyTome</c>):
/// 1. Event-driven transition between <c>idle_loop</c> and <c>hungry_loop</c> on track 0 whenever
///    any living player reaches 12/13 cards played (<see cref="ThingsGreedyCountPower.IsHungryWarning"/>),
///    never interrupting one-shot action clips and eliminating per-frame GetPower/LINQ/TrackEntry polling.
/// 2. Smoothly scales fullness (<c>1.00..1.07</c>) in response to accumulated <see cref="StrengthPower"/>.
/// </summary>
[GlobalClass]
public partial class NGreedyTomeVisuals : NCreatureVisuals
{
    private static readonly string[] _requiredAnimations =
    [
        "idle_loop",
        "hungry_loop",
        "devour_snap",
        "attack",
        "slam",
        "flurry",
        "cast",
        "hurt",
        "die",
        "power_up",
        "summon",
        "revive",
    ];

    private NCreature? _host;
    private Creature? _hostEntity;
    private Node2D? _body;
    private Vector2 _baseScale = Vector2.One;
    private Vector2 _targetScale = Vector2.One;
    private bool _hasPendingScaleLerp;

    private bool _playersDirty = true;
    private bool _hungrySyncDirty = true;
    private bool _isHungryCached;
    private bool _subscribedCombatEvents;
    private bool _animSignalConnected;
    private Callable _animStartedCallable;
    private readonly List<Creature> _watchedPlayerCreatures = [];
    private readonly List<ThingsGreedyCountPower> _watchedGreedyPowers = [];

    public override void _Ready()
    {
        base._Ready();
        _body = GetNodeOrNull<Node2D>("Visuals");
        if (_body != null)
        {
            _baseScale = _body.Scale;
            _targetScale = _baseScale;
        }

        if (SpineBody == null)
        {
            GD.PushWarning($"{Name}: native GreedyTome SpineSprite did not load its skeleton data.");
            return;
        }

        foreach (string animation in _requiredAnimations)
        {
            if (!SpineBody.HasAnimation(animation))
                GD.PushWarning($"{Name}: GreedyTome Spine skeleton is missing '{animation}'.");
        }

        ConnectSpineSignals();
        TryBindHostCreature();
        Log.Info($"[ThingsSpine] {Name}: GreedyTome visuals ready; animations={_requiredAnimations.Length}");
    }

    public override void _ExitTree()
    {
        DisconnectAllEvents();
        base._ExitTree();
    }

    public override void _Process(double delta)
    {
        base._Process(delta);
        if (_body == null || !IsInstanceValid(_body))
            return;

        if (_host == null || !IsInstanceValid(_host) || _host.Entity != _hostEntity)
            TryBindHostCreature();

        if (_hostEntity == null)
            return;

        if (_hasPendingScaleLerp)
        {
            float blend = 1f - Mathf.Exp(-(float)delta * 5f);
            _body.Scale = _body.Scale.Lerp(_targetScale, blend);
            if (_body.Scale.DistanceSquaredTo(_targetScale) <= 1e-6f)
            {
                _body.Scale = _targetScale;
                _hasPendingScaleLerp = false;
            }
        }

        if (_playersDirty)
            RebindWatchedPlayers();

        if (_hungrySyncDirty)
        {
            _hungrySyncDirty = false;
            SyncHungryIdleState();
        }
    }

    private void ConnectSpineSignals()
    {
        if (_animSignalConnected || SpineBody == null || !GodotObject.IsInstanceValid(SpineBody.BoundObject))
            return;

        _animStartedCallable = Callable.From<GodotObject, GodotObject, GodotObject>(OnSpineAnimationStarted);
        SpineBody.ConnectAnimationStarted(_animStartedCallable);
        _animSignalConnected = true;
    }

    private void OnSpineAnimationStarted(GodotObject _, GodotObject __, GodotObject ___)
    {
        if (!GodotObject.IsInstanceValid(this) || !IsInsideTree())
            return;
        _hungrySyncDirty = true;
    }

    private void TryBindHostCreature()
    {
        if (_host == null || !IsInstanceValid(_host))
        {
            _host = null;
            for (Node? p = GetParent(); p != null; p = p.GetParent())
            {
                if (p is NCreature creature)
                {
                    _host = creature;
                    break;
                }
            }
        }

        Creature? nextEntity = _host?.Entity;
        if (ReferenceEquals(nextEntity, _hostEntity))
            return;

        DisconnectHostEvents();
        _hostEntity = nextEntity;
        if (_hostEntity == null)
            return;

        _hostEntity.PowerApplied += OnHostPowerChanged;
        _hostEntity.PowerIncreased += OnHostPowerIncreased;
        _hostEntity.PowerDecreased += OnHostPowerDecreased;
        _hostEntity.PowerRemoved += OnHostPowerChanged;

        if (!_subscribedCombatEvents && CombatManager.Instance != null)
        {
            CombatManager.Instance.CreaturesChanged += OnCombatCreaturesChanged;
            _subscribedCombatEvents = true;
        }

        RefreshStrengthScale();
        _playersDirty = true;
        _hungrySyncDirty = true;
    }

    private void OnCombatCreaturesChanged(CombatState _)
    {
        _playersDirty = true;
        _hungrySyncDirty = true;
    }

    private void OnHostPowerChanged(PowerModel power)
    {
        if (power is StrengthPower)
            RefreshStrengthScale();
    }

    private void OnHostPowerIncreased(PowerModel power, int _, bool __)
    {
        if (power is StrengthPower)
            RefreshStrengthScale();
    }

    private void OnHostPowerDecreased(PowerModel power, bool _)
    {
        if (power is StrengthPower)
            RefreshStrengthScale();
    }

    private void RefreshStrengthScale()
    {
        if (_hostEntity == null)
            return;
        int strength = Math.Max(0, _hostEntity.GetPower<StrengthPower>()?.Amount ?? 0);
        float fullness = Math.Clamp(strength / 12f, 0f, 1f);
        Vector2 target = _baseScale * new Vector2(1f + fullness * 0.07f, 1f + fullness * 0.06f);
        if (_targetScale.DistanceSquaredTo(target) > 1e-6f || (_body != null && IsInstanceValid(_body) && _body.Scale.DistanceSquaredTo(target) > 1e-6f))
        {
            _targetScale = target;
            _hasPendingScaleLerp = true;
        }
    }

    private void RebindWatchedPlayers()
    {
        _playersDirty = false;
        DisconnectWatchedPlayerEvents();

        ICombatState? combatState = _hostEntity?.CombatState;
        if (combatState != null)
        {
            IReadOnlyList<Player> players = combatState.Players;
            for (int i = 0; i < players.Count; i++)
            {
                Creature playerCreature = players[i].Creature;
                _watchedPlayerCreatures.Add(playerCreature);
                playerCreature.Died += OnWatchedPlayerStateChanged;
                playerCreature.Revived += OnWatchedPlayerStateChanged;
                playerCreature.PowerApplied += OnWatchedPlayerPowerApplied;
                playerCreature.PowerRemoved += OnWatchedPlayerPowerRemoved;

                if (playerCreature.GetPower<ThingsGreedyCountPower>() is { } greedyPower)
                {
                    _watchedGreedyPowers.Add(greedyPower);
                    greedyPower.DisplayAmountChanged += OnWatchedGreedyDisplayAmountChanged;
                }
            }
        }

        RecomputeIsHungry();
    }

    private void OnWatchedPlayerStateChanged(Creature _)
    {
        RecomputeIsHungry();
        _hungrySyncDirty = true;
    }

    private void OnWatchedPlayerPowerApplied(PowerModel power)
    {
        if (power is ThingsGreedyCountPower greedyPower && !_watchedGreedyPowers.Contains(greedyPower))
        {
            _watchedGreedyPowers.Add(greedyPower);
            greedyPower.DisplayAmountChanged += OnWatchedGreedyDisplayAmountChanged;
        }
        RecomputeIsHungry();
        _hungrySyncDirty = true;
    }

    private void OnWatchedPlayerPowerRemoved(PowerModel power)
    {
        if (power is ThingsGreedyCountPower greedyPower && _watchedGreedyPowers.Remove(greedyPower))
            greedyPower.DisplayAmountChanged -= OnWatchedGreedyDisplayAmountChanged;
        RecomputeIsHungry();
        _hungrySyncDirty = true;
    }

    private void OnWatchedGreedyDisplayAmountChanged()
    {
        RecomputeIsHungry();
        _hungrySyncDirty = true;
    }

    private void RecomputeIsHungry()
    {
        bool hungry = false;
        for (int i = 0; i < _watchedPlayerCreatures.Count; i++)
        {
            Creature c = _watchedPlayerCreatures[i];
            if (c.IsAlive && c.GetPower<ThingsGreedyCountPower>() is { IsHungryWarning: true })
            {
                hungry = true;
                break;
            }
        }
        _isHungryCached = hungry;
    }

    private void SyncHungryIdleState()
    {
        if (_hostEntity is not { IsAlive: true })
            return;

        if (SpineBody == null || !GodotObject.IsInstanceValid(SpineBody.BoundObject))
            return;

        MegaAnimationState? animState = SpineBody.TryGetAnimationState();
        if (animState == null)
            return;

        bool isHungry = _isHungryCached;

        string? currentAnim;
        using (TrackEntryScope(animState.GetCurrent(0), out MegaTrackEntry? current))
        {
            currentAnim = current?.GetAnimationName();
        }

        // Only transition between idle_loop and hungry_loop; never interrupt one-shot clips!
        if (isHungry && currentAnim == "idle_loop" && SpineBody.HasAnimation("hungry_loop"))
        {
            animState.SetAnimation("hungry_loop", loop: true);
            using (TrackEntryScope(animState.GetCurrent(0), out MegaTrackEntry? next))
            {
                next?.SetMixDuration(0.20f);
            }
        }
        else if (!isHungry && currentAnim == "hungry_loop" && SpineBody.HasAnimation("idle_loop"))
        {
            animState.SetAnimation("idle_loop", loop: true);
            using (TrackEntryScope(animState.GetCurrent(0), out MegaTrackEntry? next))
            {
                next?.SetMixDuration(0.22f);
            }
        }
    }

    private void DisconnectHostEvents()
    {
        if (_hostEntity != null)
        {
            _hostEntity.PowerApplied -= OnHostPowerChanged;
            _hostEntity.PowerIncreased -= OnHostPowerIncreased;
            _hostEntity.PowerDecreased -= OnHostPowerDecreased;
            _hostEntity.PowerRemoved -= OnHostPowerChanged;
            _hostEntity = null;
        }
    }

    private void DisconnectWatchedPlayerEvents()
    {
        for (int i = 0; i < _watchedGreedyPowers.Count; i++)
            _watchedGreedyPowers[i].DisplayAmountChanged -= OnWatchedGreedyDisplayAmountChanged;
        _watchedGreedyPowers.Clear();

        for (int i = 0; i < _watchedPlayerCreatures.Count; i++)
        {
            Creature c = _watchedPlayerCreatures[i];
            c.Died -= OnWatchedPlayerStateChanged;
            c.Revived -= OnWatchedPlayerStateChanged;
            c.PowerApplied -= OnWatchedPlayerPowerApplied;
            c.PowerRemoved -= OnWatchedPlayerPowerRemoved;
        }
        _watchedPlayerCreatures.Clear();
    }

    private void DisconnectAllEvents()
    {
        DisconnectHostEvents();
        DisconnectWatchedPlayerEvents();
        if (_subscribedCombatEvents && CombatManager.Instance != null)
        {
            CombatManager.Instance.CreaturesChanged -= OnCombatCreaturesChanged;
            _subscribedCombatEvents = false;
        }
        if (_animSignalConnected && SpineBody != null && GodotObject.IsInstanceValid(SpineBody.BoundObject))
        {
            if (SpineBody.BoundObject.IsConnected("animation_started", _animStartedCallable))
                SpineBody.DisconnectAnimationStarted(_animStartedCallable);
        }
        _animSignalConnected = false;
    }
}
