using System;
using Godot;
using MegaCrit.Sts2.Core.Bindings.MegaSpine;
using MegaCrit.Sts2.Core.Combat;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.Entities.Creatures;
using MegaCrit.Sts2.Core.Helpers;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Nodes.Cards;
using MegaCrit.Sts2.Core.Nodes.GodotExtensions;
using MegaCrit.Sts2.Core.Nodes.Rooms;
using MegaCrit.Sts2.Core.Rooms;
using static STS2_Things.Platform.Sts2VersionSeam;

namespace STS2_Things.Visuals;

/// <summary>
/// Decorative devoured-card flight VFX into 贪婪巨著's <c>Visuals/MouthSocket</c>,
/// synchronized to <c>devour_snap</c>'s 0.36s bear-trap jaw slam.
/// Purely visual: holds no card or pile state and cleans up cleanly on combat end or exit.
/// </summary>
public partial class NGreedyTomeDevourVfx : Node2D
{
    private const float FlightDuration = 0.36f;

    private NCard? _card;
    private Node2D? _mouth;
    private Vector2 _start;
    private float _age;
    private MegaSprite? _spine;
    private float _launchTime;
    private bool _followsDevourSnap;

    public static Vector2 GetCardOrigin(CardModel card)
    {
        if (NCard.FindOnTable(card) is { } node && IsInstanceValid(node))
            return node.GlobalPosition;

        if (NCombatRoom.Instance is { } room && IsInstanceValid(room) && room.Ui is { } ui)
        {
            if (ui.DiscardPile != null && IsInstanceValid(ui.DiscardPile))
                return ui.DiscardPile.GetGlobalRect().GetCenter();
        }

        return card.Owner?.Creature.GetCreatureNode()?.VfxSpawnPosition ?? Vector2.Zero;
    }

    public static void Play(CardModel card, Creature tome, Vector2 start)
    {
        NCombatRoom? room = NCombatRoom.Instance;
        var creature = GetCreatureNode(tome) ?? tome.GetCreatureNode();
        Node2D? mouth = creature?.Visuals?.GetNodeOrNull<Node2D>("Visuals/MouthSocket");
        if (room == null || !IsInstanceValid(room) || mouth == null || !IsInstanceValid(mouth))
            return;

        NCard? visual = CardPreviewVisualFactory.TryCreate(card);
        if (visual == null)
            return;

        var effect = new NGreedyTomeDevourVfx
        {
            ProcessPriority = 20,
            _card = visual,
            _mouth = mouth,
            _start = start,
            _spine = creature?.Visuals?.SpineBody,
        };

        MegaAnimationState? animState = effect._spine?.TryGetAnimationState();
        using (TrackEntryScope(animState?.GetCurrent(0), out MegaTrackEntry? entry))
        {
            effect._followsDevourSnap = entry?.GetAnimationName() == "devour_snap";
            effect._launchTime = entry?.GetTrackTime() ?? 0f;
        }

        room.CombatVfxContainer.AddChildSafely(effect);
        effect.AddChildSafely(visual);
        visual.UpdateVisuals(PileType.None, CardPreviewMode.Normal);
        visual.MouseFilter = Control.MouseFilterEnum.Ignore;
        visual.GlobalPosition = start;
        visual.Scale = Vector2.One * 0.34f;
    }

    public override void _EnterTree()
    {
        base._EnterTree();
        CombatManager.Instance.CombatEnded += OnCombatEnded;
    }

    public override void _Process(double delta)
    {
        if (_card == null || !IsInstanceValid(_card) || _mouth == null || !IsInstanceValid(_mouth))
        {
            Finish();
            return;
        }

        _age += (float)delta;

        // Track native Spine time so fast/instant mode and WaitForSpineMomentAsync jumps stay synchronized.
        if (_followsDevourSnap && _spine != null && GodotObject.IsInstanceValid(_spine.BoundObject))
        {
            MegaAnimationState? animState = _spine.TryGetAnimationState();
            using (TrackEntryScope(animState?.GetCurrent(0), out MegaTrackEntry? entry))
            {
                if (entry != null)
                {
                    string currentAnim = entry.GetAnimationName();
                    if (currentAnim == "devour_snap")
                    {
                        _age = Math.Max(_age, entry.GetTrackTime() - _launchTime);
                    }
                    else if (currentAnim is "idle_loop" or "hungry_loop")
                    {
                        _age = Math.Max(_age, FlightDuration);
                    }
                }
            }
        }

        float t = Mathf.Clamp(_age / FlightDuration, 0f, 1f);

        // Snappy ease-in-out curve that delivers the card dead-center into the jaws by 0.34s (t ~ 0.94),
        // then crunches it with a brief crimson-gold flash right as fangs clamp shut at 0.36s.
        float arrive = Mathf.Clamp(t / 0.94f, 0f, 1f);
        float travel = arrive * arrive * (3f - 2f * arrive);
        Vector2 arcOffset = Vector2.Up * (58f * Mathf.Sin(arrive * Mathf.Pi));
        _card.GlobalPosition = _start.Lerp(_mouth.GlobalPosition, travel) + arcOffset;

        float crunch = Mathf.SmoothStep(0.74f, 1.0f, t);
        float baseScale = Mathf.Lerp(0.34f, 0.20f, arrive);
        _card.Scale = Vector2.One * Mathf.Lerp(baseScale, 0.03f, crunch);
        _card.Rotation = -0.22f * Mathf.Sin(arrive * Mathf.Pi) + 0.42f * arrive;

        // Subtle crimson-gold devour flare right at jaw closure
        float r = Mathf.Lerp(1.0f, 1.38f, crunch);
        float g = Mathf.Lerp(1.0f, 0.68f, crunch);
        float b = Mathf.Lerp(1.0f, 0.46f, crunch);
        float a = 1f - Mathf.SmoothStep(0.82f, 1.0f, t);
        _card.Modulate = new Color(r, g, b, a);

        if (t >= 1f)
            Finish();
    }

    private void OnCombatEnded(CombatRoom _)
    {
        if (IsInstanceValid(this) && IsInsideTree())
            Finish();
    }

    private void Finish()
    {
        NCard? card = _card;
        _card = null;
        if (card != null && IsInstanceValid(card))
            CardPreviewVisualFactory.ReturnPreviewSafely(card, parentExitingTree: false);
        if (IsInstanceValid(this) && !IsQueuedForDeletion())
            this.QueueFreeSafely();
    }

    public override void _ExitTree()
    {
        CombatManager.Instance.CombatEnded -= OnCombatEnded;
        NCard? card = _card;
        _card = null;
        if (card != null && IsInstanceValid(card))
            CardPreviewVisualFactory.ReturnPreviewSafely(card, parentExitingTree: card.GetParent() == this);
    }
}
