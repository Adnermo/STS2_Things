using Godot;
using MegaCrit.Sts2.Core.Bindings.MegaSpine;
using MegaCrit.Sts2.Core.Nodes.Rooms;

namespace STS2_Things.Visuals;

/// <summary>
/// Spine visuals controller for <see cref="Monsters.ThingsSnappingJaxtree"/>.
/// In Bestiary / standalone previews (<see cref="NCombatRoom.Instance"/> == null), the self-contained
/// Spine T4 subterranean ambush slots play directly at 1P foreground coordinates.
/// In live <see cref="NCombatRoom"/> combat, baked burrow/emerge slots are muted on the boss rig so
/// <see cref="NThingsJaxtreeSubterraneanAmbushVfx"/> can align the underground earth fissure and
/// depth-sandwiched multi-vine eruption accurately beneath every living target (1P, Necrobinder+Osty shift, and 2P-4P).
/// </summary>
[GlobalClass]
public partial class NThingsJaxtreeVisuals : NThingsSpineCreatureVisuals
{
    private static readonly string[] BakedAmbushSlots =
    [
        "burrow_trail",
        "emerge_slit_back_b",
        "emerge_vine_1",
        "emerge_sap_1",
        "emerge_vine_3",
        "emerge_sap_3",
        "emerge_slit_back_f",
        "emerge_slit_front_b",
        "emerge_vine_2",
        "emerge_sap_2",
        "emerge_vine_4",
        "emerge_sap_4",
        "emerge_slit_front_f",
        "emerge_debris",
    ];

    private static readonly StringName MethodSetColor = "set_color";
    private static readonly Color TransparentWhite = new(1f, 1f, 1f, 0f);
    private static readonly Vector2 EntryLocalSpinePos = new(-524f, -32f);

    private readonly GodotObject?[] _bakedAmbushSlots = new GodotObject?[BakedAmbushSlots.Length];
    private Callable _beforeTransformCallable;
    private bool _slotsBound;
    private bool _beforeTransformConnected;

    public override void _Ready()
    {
        base._Ready();
        if (SpineBody != null && !_beforeTransformConnected)
        {
            _beforeTransformConnected = true;
            _beforeTransformCallable = Callable.From((Variant _) =>
            {
                if (!GodotObject.IsInstanceValid(this) || !IsInsideTree())
                    return;
                MuteBakedAmbushSlotsInCombat();
            });
            SpineBody.ConnectBeforeWorldTransformsChange(_beforeTransformCallable);
        }
    }

    public override void _ExitTree()
    {
        if (_beforeTransformConnected && SpineBody != null && GodotObject.IsInstanceValid(SpineBody.BoundObject))
        {
            if (SpineBody.BoundObject.IsConnected("before_world_transforms_change", _beforeTransformCallable))
                SpineBody.DisconnectBeforeWorldTransformsChange(_beforeTransformCallable);
        }
        _beforeTransformConnected = false;

        for (int i = 0; i < _bakedAmbushSlots.Length; i++)
            _bakedAmbushSlots[i] = null;
        _slotsBound = false;
        base._ExitTree();
    }

    /// <summary>
    /// World/global coordinates of the right-side ground pit where <c>giant_vine</c> plunges straight downward.
    /// </summary>
    public Vector2 TryGetEntryFloorGlobalPosition()
    {
        Node2D? spineNode = SpineBody?.BoundObject as Node2D ?? GetNodeOrNull<Node2D>("%Visuals");
        if (spineNode != null && GodotObject.IsInstanceValid(spineNode))
            return spineNode.ToGlobal(EntryLocalSpinePos);

        return GlobalPosition + new Vector2(-524f * 1.5f, -32f * 1.5f);
    }

    private void MuteBakedAmbushSlotsInCombat()
    {
        if (NCombatRoom.Instance == null || SpineBody == null || !GodotObject.IsInstanceValid(SpineBody.BoundObject))
            return;

        if (!_slotsBound)
        {
            MegaSkeleton? skeleton = SpineBody.GetSkeleton();
            if (skeleton == null)
                return;

            _slotsBound = true;
            for (int i = 0; i < BakedAmbushSlots.Length; i++)
            {
                using Variant slotVar = skeleton.BoundObject.Call("find_slot", BakedAmbushSlots[i]);
                _bakedAmbushSlots[i] = slotVar.VariantType == Variant.Type.Object ? slotVar.AsGodotObject() : null;
            }
        }

        for (int i = 0; i < _bakedAmbushSlots.Length; i++)
        {
            GodotObject? slot = _bakedAmbushSlots[i];
            if (slot != null && GodotObject.IsInstanceValid(slot))
            {
                using Variant _ = slot.Call(MethodSetColor, TransparentWhite);
            }
        }
    }
}
