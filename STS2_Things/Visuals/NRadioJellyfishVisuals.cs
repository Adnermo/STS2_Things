using System;
using Godot;
using MegaCrit.Sts2.Core.Bindings.MegaSpine;
using MegaCrit.Sts2.Core.Nodes.Combat;
using STS2_Things.Monsters;
using STS2_Things.Powers;
using static STS2_Things.Platform.Sts2VersionSeam;

namespace STS2_Things.Visuals;

internal static class RadioColors
{
    public static Color ForMask(int mask) => mask switch
    {
        1 => new Color("e6a078"),
        2 => new Color("83d1d2"),
        3 => new Color("c8a7e0"),
        _ => new Color("847d69"),
    };
}

/// <summary>Two physical glass chambers reflect live per-turn Attack (left) and Skill (right) counts, plus Power resonance.</summary>
[GlobalClass]
public partial class NRadioJellyfishVisuals : NCreatureVisuals
{
    private NCreature? _host;
    private Sprite2D? _first;
    private Sprite2D? _second;
    private int _revision = -1;
    private float _capturePulse;
    private RadioTurnCounts _cachedCounts;
    private RadioTurnCounts? _lastActiveCounts;
    private bool _countsCached;

    public override void _Ready()
    {
        base._Ready();
        ProcessPriority = 20;
        _first = GetNode<Sprite2D>("Visuals/Channel0/Light");
        _second = GetNode<Sprite2D>("Visuals/Channel1/Light");
    }

    public override void _Process(double delta)
    {
        base._Process(delta);
        if (_host == null)
            for (Node? p = GetParent(); p != null; p = p.GetParent())
                if (p is NCreature creature) { _host = creature; break; }
        if (_host?.Entity.Monster is not ThingsRadioJellyfish jelly || _first == null || _second == null) return;
        var receiver = _host.Entity.GetPower<ThingsRadioReceptionPower>();
        int currentRevision = receiver?.Revision ?? -1;
        bool revisionChanged = receiver != null && currentRevision != _revision;
        if (revisionChanged)
        {
            _capturePulse = _revision < 0 ? 0 : 1;
            _revision = currentRevision;
        }
        _capturePulse = Mathf.MoveToward(_capturePulse, 0, (float)delta * 2.8f);

        RadioTurnCounts? activeCounts = jelly.ActiveCounts;
        if (!_countsCached || revisionChanged || activeCounts != _lastActiveCounts || (receiver == null && _revision >= 0))
        {
            if (receiver == null)
                _revision = -1;
            _lastActiveCounts = activeCounts;
            _cachedCounts = activeCounts ?? receiver?.GetTurnCounts() ?? new RadioTurnCounts(0, 0, 0, 1);
            _countsCached = true;
        }
        RadioTurnCounts counts = _cachedCounts;
        float time = -1;
        float tuningTime = -1;
        using (TrackEntryScope(SpineBody?.TryGetAnimationState()?.GetCurrent(0), out MegaTrackEntry? entry))
        {
            if (entry?.GetAnimationName().StartsWith("playback_", StringComparison.Ordinal) == true)
                time = entry.GetTrackTime();
            else if (entry?.GetAnimationName() == "power_up")
                tuningTime = entry.GetTrackTime();
        }
        if (tuningTime >= 0)
        {
            // Both chambers brighten with the native power-up pose, tinted by captured card categories.
            SetLight(_first, counts.AttackMask != 0 ? counts.AttackMask : 3, counts.Attacks, tuningTime, .50f);
            SetLight(_second, counts.SkillMask != 0 ? counts.SkillMask : 3, counts.Skills, tuningTime, .50f);
            return;
        }
        SetLight(_first, counts.AttackMask, counts.Attacks, time, 1.55f);
        SetLight(_second, counts.SkillMask, counts.Skills, time, .50f);
    }

    private void SetLight(Sprite2D light, int mask, int stackCount, float time, float release)
    {
        float flash = time >= 0 ? Math.Max(0, 1 - Math.Abs(time - release) / .19f) : 0;
        float intensity = Math.Min(0.18f, stackCount * 0.04f);
        Color color = RadioColors.ForMask(mask);
        color.A = mask == 0 ? 0 : Math.Min(1f, .58f + intensity + .18f * _capturePulse + .14f * flash);
        light.Modulate = color;
    }
}
