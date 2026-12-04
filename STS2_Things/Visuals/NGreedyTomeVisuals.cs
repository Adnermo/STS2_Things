using System;
using System.Linq;
using Godot;
using MegaCrit.Sts2.Core.Bindings.MegaSpine;
using MegaCrit.Sts2.Core.Combat;
using MegaCrit.Sts2.Core.Logging;
using MegaCrit.Sts2.Core.Models.Powers;
using MegaCrit.Sts2.Core.Nodes.Combat;
using STS2_Things.Powers;
using static STS2_Things.Platform.Sts2VersionSeam;

namespace STS2_Things.Visuals;

/// <summary>
/// Native Spine visual controller for 贪婪巨著 (<c>ThingsGreedyTome</c>):
/// 1. Smoothly switches between <c>idle_loop</c> and <c>hungry_loop</c> on track 0 whenever
///    any living player reaches 12/13 cards played (<see cref="ThingsGreedyCountPower.IsHungryWarning"/>),
///    never interrupting one-shot action clips.
/// 2. Gently scales fullness (<c>1.00..1.07</c>) in response to accumulated <see cref="StrengthPower"/>.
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
    private Node2D? _body;
    private Vector2 _baseScale = Vector2.One;

    public override void _Ready()
    {
        base._Ready();
        _body = GetNodeOrNull<Node2D>("Visuals");
        if (_body != null)
            _baseScale = _body.Scale;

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

        Log.Info($"[ThingsSpine] {Name}: GreedyTome visuals ready; animations={_requiredAnimations.Length}");
    }

    public override void _Process(double delta)
    {
        base._Process(delta);
        if (_body == null || !IsInstanceValid(_body))
            return;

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

        if (_host?.Entity == null)
            return;

        // 1. Subtle fullness swell (1.00 .. 1.07) proportional to absorbed Strength
        int strength = Math.Max(0, _host.Entity.GetPower<StrengthPower>()?.Amount ?? 0);
        float fullness = Math.Clamp(strength / 12f, 0f, 1f);
        Vector2 targetScale = _baseScale * new Vector2(1f + fullness * 0.07f, 1f + fullness * 0.06f);
        _body.Scale = _body.Scale.Lerp(targetScale, 1f - Mathf.Exp(-(float)delta * 5f));

        // 2. Smooth idle_loop <-> hungry_loop transition based on local player's 12/13 warning state
        SyncHungryIdleState();
    }

    private void SyncHungryIdleState()
    {
        if (_host?.Entity is not { IsAlive: true } entity)
            return;

        if (SpineBody == null || !GodotObject.IsInstanceValid(SpineBody.BoundObject))
            return;

        MegaAnimationState? animState = SpineBody.TryGetAnimationState();
        if (animState == null)
            return;

        bool isHungry = IsWatchedPlayerHungry(entity.CombatState);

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

    private static bool IsWatchedPlayerHungry(ICombatState? combatState)
    {
        if (combatState == null)
            return false;

        return combatState.Players.Any(static p =>
            p.Creature.IsAlive &&
            p.Creature.GetPower<ThingsGreedyCountPower>() is { IsHungryWarning: true });
    }
}
