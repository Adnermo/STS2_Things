#if STS2_V113_1
using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using System.Threading.Tasks;
using Godot;
using HarmonyLib;
using MegaCrit.Sts2.Core.Bindings.MegaSpine;
using MegaCrit.Sts2.Core.Combat;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Commands.Builders;
using MegaCrit.Sts2.Core.Entities.Creatures;
using MegaCrit.Sts2.Core.Entities.FoolArrows;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.Helpers;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Models.Powers;
using MegaCrit.Sts2.Core.Nodes.Combat;
using MegaCrit.Sts2.Core.Nodes.Rooms;
using MegaCrit.Sts2.Core.Nodes.Vfx;
using MegaCrit.Sts2.Core.Random;
using STS2_Things.Core.Models;
using STS2_Things.Monsters;
using STS2_Things.Visuals;

namespace STS2_Things.Hooks;

/// <summary>
/// Fool arrow combat &amp; visual piercing integration for <c>STS2_Things</c>:
/// 1. Returns stranded arrows cleanly when a target transitions into a non-interactable / unhittable
///    state during the shot itself (such as breaking <c>ThingsCaveGodHand</c> or rotating a tower face).
/// 2. Normalizes native <c>ARROW_HIT_FRONT</c>/<c>ARROW_HIT_BACK</c> slot arrows for non-uniformly scaled,
///    flipped, extra-wide, or external-shell-overlay mod monsters (e.g. <c>HumanFaceColumn</c>,
///    <c>CrystalSnail</c>, <c>RockSnail</c>, and Act 1–3 bosses).
/// 3. Mounts native <c>SpineSlotNode</c> or depth-sandwiched sibling anchors on all 4 background-mounted
///    bosses (<c>CaveGod</c>, <c>AbyssalInkmaw</c>, <c>HumanFaceTower</c>, <c>SunAndMoon</c>) and
///    binary-skeleton Spine monsters (<c>QuirkyHopper</c>, <c>GravetideSlug</c>).
/// </summary>
[HarmonyPatch]
internal static class FoolArrowTargetabilityPatch
{
    private static readonly FieldInfo? VfxCreatureField =
        AccessTools.Field(typeof(NImpaledArrowVfx), "_creature");

    private static readonly float[] ArrowRotationOffsets = [0f, -20f, 20f];

    private static readonly Vector2[] ArrowPositionOffsets =
    [
        new(0f, 0f),
        new(15f, 5f),
        new(-15f, 5f),
    ];

    private static readonly string[] CustomMonsterBoneCandidates =
    [
        "ARROW_HIT",
        "thorax2",
        "thorax",
        "body_upper2",
        "body_upper1",
        "cog",
        "chest",
        "torso",
        "body",
        "body_main",
        "body_root",
        "shell_core",
        "cart_base",
        "spine",
        "pelvis",
        "center",
        "head",
        "root",
    ];

    [HarmonyPatch(typeof(ImpaledPower), nameof(ImpaledPower.RemoveIfNoArrows))]
    [HarmonyPrefix]
    private static bool SkipRemoveIfUnattached(ImpaledPower __instance, ref Task __result)
    {
        if (!__instance.IsMutable || __instance.Owner == null)
        {
            __result = Task.CompletedTask;
            return false;
        }
        return true;
    }

    [HarmonyPatch(
        typeof(ArrowCmd),
        "ImpaleTarget",
        new[] { typeof(Creature), typeof(ArrowSlot), typeof(AttackCommand), typeof(PlayerChoiceContext) })]
    [HarmonyPostfix]
    private static void AfterImpaleWithAttackCommand(
        Creature target,
        ArrowSlot arrowSlot,
        AttackCommand attackCommand,
        PlayerChoiceContext context,
        ref Task __result)
    {
        __result = DislodgeIfStrandedOrUnhittableAsync(
            __result,
            target,
            arrowSlot,
            context,
            attackCommand.CardPlay?.Card);
    }

    [HarmonyPatch(
        typeof(ArrowCmd),
        "ImpaleTarget",
        new[] { typeof(Creature), typeof(ArrowSlot), typeof(Func<Task>), typeof(PlayerChoiceContext), typeof(CardModel) })]
    [HarmonyPostfix]
    private static void AfterImpaleWithAction(
        Creature target,
        ArrowSlot arrowSlot,
        PlayerChoiceContext context,
        CardModel? card,
        ref Task __result)
    {
        __result = DislodgeIfStrandedOrUnhittableAsync(
            __result,
            target,
            arrowSlot,
            context,
            card);
    }

    [HarmonyPatch(typeof(NImpaledArrowVfx), nameof(NImpaledArrowVfx._Ready))]
    [HarmonyPostfix]
    private static void AfterImpaledArrowReady(NImpaledArrowVfx __instance)
    {
        if (!GodotObject.IsInstanceValid(__instance) || !__instance.IsInsideTree())
            return;

        if (VfxCreatureField?.GetValue(__instance) is not Creature creature)
            return;

        NCombatRoom? room = NCombatRoom.Instance;
        NCreature? nCreature = room?.GetCreatureNode(creature);
        if (nCreature == null || !GodotObject.IsInstanceValid(nCreature) ||
            nCreature.Entity?.Monster is not ThingsMonsterModel monster)
        {
            return;
        }

        Node2D? backArrowNode = __instance.Get(NImpaledArrowVfx.PropertyName._backArrowNode).As<Node2D>();
        Node2D? frontArrowVisual = __instance.Get(NImpaledArrowVfx.PropertyName._frontArrowVisual).As<Node2D>();
        Node2D? backArrowVisual = __instance.Get(NImpaledArrowVfx.PropertyName._backArrowVisual).As<Node2D>();
        if (backArrowNode == null || frontArrowVisual == null || backArrowVisual == null)
            return;

        // Path 1: Vanilla already attached native ARROW_HIT_FRONT / ARROW_HIT_BACK SpineSlotNodes!
        Node2D? existingFrontSlot = __instance.Get(NImpaledArrowVfx.PropertyName._frontSlotNode).As<Node2D>();
        if (existingFrontSlot != null && GodotObject.IsInstanceValid(existingFrontSlot))
        {
            HandleNativeSpineSlotsPostFix(
                __instance,
                nCreature,
                monster,
                existingFrontSlot,
                frontArrowVisual,
                backArrowVisual);
            return;
        }

        // Path 2: Background-mounted Spine bosses (Cave God, Abyssal Inkmaw, Human Face Tower) -> native MegaSlotNodes!
        if (TryMountBossBackgroundSpineSlots(
                __instance,
                room,
                creature,
                monster,
                backArrowNode,
                frontArrowVisual,
                backArrowVisual))
        {
            return;
        }

        // Path 3: Background-mounted shader boss (Sun & Moon Celestials) -> depth-sandwiched dynamic anchors!
        if (TryMountSunAndMoonCelestialArrows(
                __instance,
                room,
                creature,
                monster,
                backArrowNode,
                frontArrowVisual,
                backArrowVisual))
        {
            return;
        }

        // Path 4: Binary-skeleton / fallback Spine monsters without ARROW_HIT_* slots (e.g. QuirkyHopper, GravetideSlug)
        // -> sibling anchors on NCreatureVisuals strictly BEFORE & AFTER Visuals!
        TryMountSiblingSpineFallbackArrows(
            __instance,
            nCreature,
            creature,
            monster,
            backArrowNode,
            frontArrowVisual,
            backArrowVisual);
    }

    private static void HandleNativeSpineSlotsPostFix(
        NImpaledArrowVfx vfx,
        NCreature nCreature,
        ThingsMonsterModel monster,
        Node2D existingFrontSlot,
        Node2D frontArrowVisual,
        Node2D backArrowVisual)
    {
        Node2D? body = nCreature.Visuals?.Body;
        if (body == null || !GodotObject.IsInstanceValid(body))
            return;

        float extraScale = GetWideMonsterScaleMultiplier(monster);
        Vector2 bodyScale = body.Scale;
        bool nonUniform = MathF.Abs(MathF.Abs(bodyScale.X) - MathF.Abs(bodyScale.Y)) > 0.005f;
        bool flippedX = bodyScale.X < 0f;

        if (nonUniform || flippedX || MathF.Abs(extraScale - 1f) > 0.001f)
        {
            Node2D? existingBackSlot = vfx.Get(NImpaledArrowVfx.PropertyName._backSlotNode).As<Node2D>();
            FixPostVanillaSlotVisual(existingFrontSlot, frontArrowVisual, bodyScale, extraScale, nonUniform, flippedX);
            if (existingBackSlot != null && GodotObject.IsInstanceValid(existingBackSlot))
                FixPostVanillaSlotVisual(existingBackSlot, backArrowVisual, bodyScale, extraScale, nonUniform, flippedX);
        }

        // CrystalSnail & RockSnail draw their painted shell via Visuals/ShellSocket/Shell (Sprite2D) which renders
        // AFTER SpineSprite's show_behind_parent=true SpineSlotNodes. Keep _backSlotNode strictly behind the body+shell,
        // and elevate _frontArrowVisual onto a sibling anchor on NCreatureVisuals (after Visuals) tracking ARROW_HIT.
        if (monster is ThingsCrystalSnail or ThingsRockSnail &&
            nCreature.Visuals is { SpineBody: { } spineBody } visuals &&
            GodotObject.IsInstanceValid(spineBody.BoundObject))
        {
            string? trackBone = spineBody.GetSkeleton()?.FindBone("ARROW_HIT") != null
                ? "ARROW_HIT"
                : TryResolveBoneName(spineBody, ["mantle", "shell", "body"]);
            Transform2D? boneTransform = trackBone != null ? spineBody.GetGlobalBoneTransform(trackBone) : null;
            if (trackBone != null && boneTransform.HasValue)
            {
                NThingsArrowBoneAnchor? frontAnchor = NThingsArrowBoneAnchor.CreateOnParent(
                    visuals,
                    insertIndex: -1,
                    body,
                    spineBody,
                    trackBone,
                    boneTransform.Value.Origin,
                    isBackAnchor: false,
                    matchBoneRotationDirectly: true);
                if (frontAnchor != null)
                {
                    // Convert local position & scale from body-space (e.g. scale 0.215) into visuals-space (scale 1.0)
                    // so ArrowFg stays pixel-locked with ArrowBg on _backSlotNode even before SpineSprite's first frame!
                    frontArrowVisual.Reparent(frontAnchor, keepGlobalTransform: false);
                    frontArrowVisual.Position = new Vector2(
                        frontArrowVisual.Position.X * bodyScale.X,
                        frontArrowVisual.Position.Y * bodyScale.Y);
                    frontArrowVisual.Scale = new Vector2(
                        frontArrowVisual.Scale.X * bodyScale.X,
                        frontArrowVisual.Scale.Y * bodyScale.Y);
                    vfx.Set(NImpaledArrowVfx.PropertyName._frontSlotNode, frontAnchor);
                    existingFrontSlot.QueueFreeSafely();
                }
            }
        }
    }

    private static bool TryMountBossBackgroundSpineSlots(
        NImpaledArrowVfx vfx,
        NCombatRoom? room,
        Creature creature,
        ThingsMonsterModel monster,
        Node2D backArrowNode,
        Node2D frontArrowVisual,
        Node2D backArrowVisual)
    {
        if (!TryResolveBossSpineSlotTarget(
                room,
                monster,
                out Node2D? spineNode,
                out string? frontSlotName,
                out string? backSlotName,
                out float desiredWorldScale) ||
            spineNode == null ||
            frontSlotName == null ||
            backSlotName == null)
        {
            return false;
        }

        var megaSprite = new MegaSprite(spineNode);
        MegaSkeleton? skeleton = megaSprite.GetSkeleton();
        if (skeleton == null ||
            skeleton.FindSlot(frontSlotName) == null ||
            skeleton.FindSlot(backSlotName) == null)
        {
            return false;
        }

        Node2D frontSlotNode = MegaSlotNode.Create(spineNode, frontSlotName);
        Node2D backSlotNode = MegaSlotNode.Create(spineNode, backSlotName);
        backSlotNode.ShowBehindParent = true;
        frontSlotNode.SetMeta("things_arrow_slot", true);
        backSlotNode.SetMeta("things_arrow_slot", true);

        ResetVfxContainer(vfx, backArrowNode);

        frontArrowVisual.Reparent(frontSlotNode, keepGlobalTransform: false);
        backArrowVisual.Reparent(backSlotNode, keepGlobalTransform: false);

        float rngScale = Rng.Chaotic.NextFloat(0.9f, 1.1f);
        Vector2 hostScale = spineNode.Scale;
        ApplyDirectSlotVisualTransform(frontArrowVisual, hostScale, desiredWorldScale * rngScale);
        ApplyDirectSlotVisualTransform(backArrowVisual, hostScale, desiredWorldScale * rngScale);
        ApplyMultiArrowScatter(creature, frontArrowVisual, backArrowVisual, hostScale.X < 0f);

        vfx.Set(NImpaledArrowVfx.PropertyName._frontSlotNode, frontSlotNode);
        vfx.Set(NImpaledArrowVfx.PropertyName._backSlotNode, backSlotNode);
        return true;
    }

    private static bool TryMountSunAndMoonCelestialArrows(
        NImpaledArrowVfx vfx,
        NCombatRoom? room,
        Creature creature,
        ThingsMonsterModel monster,
        Node2D backArrowNode,
        Node2D frontArrowVisual,
        Node2D backArrowVisual)
    {
        if (monster is not (ThingsMoonCelestial or ThingsSunCelestial or ThingsEclipseCelestial))
            return false;

        NSunAndMoonBossBackground? bg = NSunAndMoonBossBackground.Current ?? FindBackground<NSunAndMoonBossBackground>(room, "%SunAndMoonRig");
        if (bg == null || !GodotObject.IsInstanceValid(bg) || !bg.IsInsideTree())
            return false;

        Control? orbLayer = bg.OrbLayerNode;
        if (orbLayer == null || !GodotObject.IsInstanceValid(orbLayer) || orbLayer.GetParent() != bg)
            return false;

        bool isEclipse = monster is ThingsEclipseCelestial;
        bool isSun = monster is ThingsSunCelestial;
        float orbArrowScale = isEclipse ? 1.88f : (isSun ? 1.95f : 1.55f);
        Vector2 orbCenterOffset = isEclipse ? new Vector2(-24f, 0f) : (isSun ? new Vector2(-28f, 0f) : new Vector2(-20f, 0f));

        Vector2? ProvideOrbPos()
        {
            if (!GodotObject.IsInstanceValid(bg) || !bg.IsInsideTree())
                return null;
            return bg.GetCelestialOrbGlobalPosition(isSun, isEclipse) + orbCenterOffset * bg.GlobalScale;
        }

        // Insert backAnchor directly BEFORE MoonOrbLayer (above OceanBackdrop, behind Moon/Sun sphere)
        // and frontAnchor directly AFTER MoonOrbLayer (in front of Moon/Sun sphere, behind ruined train frame!).
        int orbIndex = orbLayer.GetIndex();
        NThingsArrowBoneAnchor? backAnchor = NThingsArrowBoneAnchor.CreateDynamic(
            bg,
            insertIndex: orbIndex,
            ProvideOrbPos,
            isBackAnchor: true);
        if (backAnchor == null)
            return false;

        int frontIndex = orbLayer.GetIndex() + 1;
        NThingsArrowBoneAnchor? frontAnchor = NThingsArrowBoneAnchor.CreateDynamic(
            bg,
            insertIndex: frontIndex,
            ProvideOrbPos,
            isBackAnchor: false);
        if (frontAnchor == null)
        {
            backAnchor.QueueFreeSafely();
            return false;
        }

        ResetVfxContainer(vfx, backArrowNode);

        frontArrowVisual.Reparent(frontAnchor, keepGlobalTransform: false);
        backArrowVisual.Reparent(backAnchor, keepGlobalTransform: false);

        float rngScale = Rng.Chaotic.NextFloat(0.92f, 1.08f);
        frontArrowVisual.Scale *= orbArrowScale * rngScale;
        backArrowVisual.Scale *= orbArrowScale * rngScale;
        ApplyMultiArrowScatter(creature, frontArrowVisual, backArrowVisual, mirrorX: false);

        vfx.Set(NImpaledArrowVfx.PropertyName._frontSlotNode, frontAnchor);
        vfx.Set(NImpaledArrowVfx.PropertyName._backSlotNode, backAnchor);
        return true;
    }

    private static void TryMountSiblingSpineFallbackArrows(
        NImpaledArrowVfx vfx,
        NCreature nCreature,
        Creature creature,
        ThingsMonsterModel monster,
        Node2D backArrowNode,
        Node2D frontArrowVisual,
        Node2D backArrowVisual)
    {
        if (nCreature.Visuals is not { HasSpineAnimation: true, Body: { } body, SpineBody: { } spineBody } ||
            !GodotObject.IsInstanceValid(body) ||
            !body.IsInsideTree() ||
            !GodotObject.IsInstanceValid(spineBody.BoundObject))
        {
            return;
        }

        Node? bodyParent = body.GetParent();
        if (bodyParent == null || !GodotObject.IsInstanceValid(bodyParent) || !bodyParent.IsInsideTree())
            return;

        string? boneName = TryResolveBoneName(spineBody, CustomMonsterBoneCandidates);
        if (boneName == null)
            return;

        // Center the entry cut-off cleanly over the torso bone (on scale-1 sibling anchors, ArrowFg's +44.5px local
        // position puts the entry cut-off at +17px, so offsetting anchor -17px aligns entry dead-center on the torso).
        Transform2D? boneTransform = spineBody.GetGlobalBoneTransform(boneName);
        Vector2 localNudge = monster is ThingsGravetideSlug ? new Vector2(22f, -18f) : new Vector2(-17f, 0f);
        Vector2 initialGlobalPos = (boneTransform?.Origin ?? vfx.GlobalPosition) + localNudge;

        // Insert backAnchor at body.GetIndex() (strictly AFTER ContactShadow and STRICTLY BEFORE Visuals/SpineSprite!)
        // and frontAnchor at the end of bodyParent (strictly AFTER Visuals/SpineSprite!).
        int bodyIndex = body.GetIndex();
        NThingsArrowBoneAnchor? backAnchor = NThingsArrowBoneAnchor.CreateOnParent(
            bodyParent,
            insertIndex: bodyIndex,
            body,
            spineBody,
            boneName,
            initialGlobalPos,
            isBackAnchor: true);
        if (backAnchor == null)
            return;

        NThingsArrowBoneAnchor? frontAnchor = NThingsArrowBoneAnchor.CreateOnParent(
            bodyParent,
            insertIndex: -1,
            body,
            spineBody,
            boneName,
            initialGlobalPos,
            isBackAnchor: false);
        if (frontAnchor == null)
        {
            backAnchor.QueueFreeSafely();
            return;
        }

        ResetVfxContainer(vfx, backArrowNode);

        frontArrowVisual.Reparent(frontAnchor, keepGlobalTransform: false);
        backArrowVisual.Reparent(backAnchor, keepGlobalTransform: false);

        float scaleMult = GetWideMonsterScaleMultiplier(monster) * Rng.Chaotic.NextFloat(0.9f, 1.1f);
        frontArrowVisual.Scale *= scaleMult;
        backArrowVisual.Scale *= scaleMult;
        ApplyMultiArrowScatter(creature, frontArrowVisual, backArrowVisual, mirrorX: false);

        vfx.Set(NImpaledArrowVfx.PropertyName._frontSlotNode, frontAnchor);
        vfx.Set(NImpaledArrowVfx.PropertyName._backSlotNode, backAnchor);
    }

    private static bool TryResolveBossSpineSlotTarget(
        NCombatRoom? room,
        ThingsMonsterModel monster,
        out Node2D? spineNode,
        out string? frontSlotName,
        out string? backSlotName,
        out float desiredWorldScale)
    {
        spineNode = null;
        frontSlotName = null;
        backSlotName = null;
        desiredWorldScale = 1f;

        if (monster is ThingsCaveGodLeftHand or ThingsCaveGodRightHand or ThingsCaveGodCaptiveClaw or ThingsCaveGodBody)
        {
            NCaveGodBossBackground? bg = FindBackground<NCaveGodBossBackground>(room, "%CaveGod");
            if (bg == null || !GodotObject.IsInstanceValid(bg) || !bg.IsInsideTree())
                return false;

            if (monster is ThingsCaveGodBody)
            {
                spineNode = bg.BodySpineNode;
                frontSlotName = NImpaledArrowVfx.frontArrowSlot;
                backSlotName = NImpaledArrowVfx.backArrowSlot;
                desiredWorldScale = 1.45f;
            }
            else
            {
                bool isLeft = monster is ThingsCaveGodLeftHand or ThingsCaveGodCaptiveClaw { IsLeftSide: true };
                spineNode = bg.ArmsSpineNode;
                frontSlotName = isLeft ? "ARROW_HIT_LEFT_FRONT" : "ARROW_HIT_RIGHT_FRONT";
                backSlotName = isLeft ? "ARROW_HIT_LEFT_BACK" : "ARROW_HIT_RIGHT_BACK";
                desiredWorldScale = 1.20f;
            }

            return spineNode != null && GodotObject.IsInstanceValid(spineNode) && spineNode.IsInsideTree();
        }

        if (monster is ThingsAbyssalInkmaw or ThingsAbyssalCrushingTentacle or ThingsAbyssalInkTentacle or ThingsAbyssalSmallTentacleBase)
        {
            NAbyssalInkmawBossBackground? bg = NAbyssalInkmawBossBackground.Current ??
                FindBackground<NAbyssalInkmawBossBackground>(room, "%AbyssalInkmawRig");
            if (bg == null || !GodotObject.IsInstanceValid(bg) || !bg.IsInsideTree())
                return false;

            frontSlotName = NImpaledArrowVfx.frontArrowSlot;
            backSlotName = NImpaledArrowVfx.backArrowSlot;

            if (monster is ThingsAbyssalInkmaw)
            {
                spineNode = bg.BodySpineNode;
                desiredWorldScale = 1.50f;
            }
            else if (monster is ThingsAbyssalCrushingTentacle)
            {
                spineNode = bg.GetActiveMajorTentacleNode(isLeft: true);
                desiredWorldScale = 1.15f;
            }
            else if (monster is ThingsAbyssalInkTentacle)
            {
                spineNode = bg.GetActiveMajorTentacleNode(isLeft: false);
                desiredWorldScale = 1.15f;
            }
            else if (monster is ThingsAbyssalSmallTentacleBase small)
            {
                spineNode = small.IsOuterLeft ? bg.OuterLeftSmallTentacleNode : bg.OuterRightSmallTentacleNode;
                desiredWorldScale = 1.0f;
            }

            return spineNode != null && GodotObject.IsInstanceValid(spineNode) && spineNode.IsInsideTree();
        }

        if (monster is ThingsHumanFaceTowerFace face)
        {
            NHumanFaceTowerBossBackground? bg = NHumanFaceTowerBossBackground.Current ??
                FindBackground<NHumanFaceTowerBossBackground>(room, "%HumanFaceTowerRig");
            if (bg == null || !GodotObject.IsInstanceValid(bg) || !bg.IsInsideTree())
                return false;

            int slotIndex = Math.Clamp(face.FaceSlotIndex, 0, 3);
            spineNode = bg.TowerWallSpineNode;
            frontSlotName = $"ARROW_HIT_F{slotIndex}_FRONT";
            backSlotName = $"ARROW_HIT_F{slotIndex}_BACK";
            desiredWorldScale = 1.35f;
            return spineNode != null && GodotObject.IsInstanceValid(spineNode) && spineNode.IsInsideTree();
        }

        return false;
    }

    private static float GetWideMonsterScaleMultiplier(ThingsMonsterModel monster)
    {
        return monster switch
        {
            ThingsBowlbugProgenitor => 1.55f,
            ThingsTheLegacy => 1.55f,
            ThingsImaginationBeast => 1.55f,
            ThingsScaleBeetle => 1.45f,
            ThingsHumanFaceColumn => 1.42f,
            ThingsLeechMother => 1.32f,
            ThingsGravetideSlug => 1.22f,
            ThingsCaveMaw => 1.20f,
            ThingsReverseSalamander => 1.18f,
            ThingsTicketInspector => 1.18f,
            ThingsEclipseDevourer => 1.15f,
            ThingsTimewarpPocketwatch => 1.15f,
            ThingsTicketSeller => 1.12f,
            ThingsGreatSilkMoth => 1.10f,
            _ => 1.0f,
        };
    }

    private static void FixPostVanillaSlotVisual(
        Node2D slotNode,
        Node2D visual,
        Vector2 hostScale,
        float extraScale,
        bool nonUniform,
        bool flippedX)
    {
        float absX = MathF.Max(0.05f, MathF.Abs(hostScale.X));
        float absY = MathF.Max(0.05f, MathF.Abs(hostScale.Y));
        float signY = hostScale.Y < 0f ? -1f : 1f;

        if (nonUniform || flippedX)
        {
            // Insert an unrotated aspect-correction wrapper inside the SpineSlotNode BEFORE applying visual's
            // ±20° multi-arrow rotation so non-uniform parent scale (e.g. HumanFaceColumn 0.41x1.04) never shears
            // rotated arrows: diag(sx, sy) * diag(1, |sx|/|sy|) * R(theta) = |sx| * R(theta) (100% isotropic!).
            var wrapper = new Node2D
            {
                Name = "ThingsArrowAspectCorrection",
                Scale = new Vector2(flippedX ? -1f : 1f, (absX / absY) * signY),
            };
            slotNode.AddChildSafely(wrapper);
            visual.Reparent(wrapper, keepGlobalTransform: false);
            // Undo vanilla's negative scale sign on X/Y now that wrapper cancels hostScale's flip & aspect ratio.
            float mag = MathF.Abs(visual.Scale.X) * extraScale;
            visual.Scale = new Vector2(mag, mag);
            return;
        }

        visual.Scale *= extraScale;
    }

    private static void ApplyDirectSlotVisualTransform(Node2D visual, Vector2 hostScale, float desiredWorldScale)
    {
        float sx = MathF.Abs(hostScale.X) < 0.05f ? (hostScale.X < 0f ? -0.05f : 0.05f) : hostScale.X;
        float sy = MathF.Abs(hostScale.Y) < 0.05f ? (hostScale.Y < 0f ? -0.05f : 0.05f) : hostScale.Y;
        visual.Scale = new Vector2(
            visual.Scale.X * desiredWorldScale / sx,
            visual.Scale.Y * desiredWorldScale / sy);

        if (sx < 0f)
        {
            visual.Position = new Vector2(-visual.Position.X, visual.Position.Y);
            visual.RotationDegrees = -visual.RotationDegrees;
        }
    }

    private static void ApplyMultiArrowScatter(
        Creature creature,
        Node2D frontArrowVisual,
        Node2D backArrowVisual,
        bool mirrorX)
    {
        ImpaledPower? power = creature.GetPower<ImpaledPower>();
        if (power == null)
            return;

        int index = power.Arrows.Count % ArrowRotationOffsets.Length;
        float rotationOffset = mirrorX ? -ArrowRotationOffsets[index] : ArrowRotationOffsets[index];
        Vector2 positionOffset = ArrowPositionOffsets[index];
        if (mirrorX)
            positionOffset.X = -positionOffset.X;

        frontArrowVisual.RotationDegrees += rotationOffset;
        backArrowVisual.RotationDegrees += rotationOffset;
        frontArrowVisual.Position += positionOffset;
        backArrowVisual.Position += positionOffset;
    }

    private static void ResetVfxContainer(NImpaledArrowVfx vfx, Node2D backArrowNode)
    {
        vfx.Position = Vector2.Zero;
        vfx.RotationDegrees = 0f;
        backArrowNode.Reparent(vfx, keepGlobalTransform: false);
        backArrowNode.Position = Vector2.Zero;
        backArrowNode.RotationDegrees = 0f;
        backArrowNode.Scale = Vector2.One;
    }

    private static string? TryResolveBoneName(MegaSprite megaSprite, ReadOnlySpan<string> candidates)
    {
        if (!GodotObject.IsInstanceValid(megaSprite.BoundObject))
            return null;

        MegaSkeleton? skeleton = megaSprite.GetSkeleton();
        if (skeleton == null)
            return null;

        foreach (string candidate in candidates)
        {
            MegaBone? bone = skeleton.FindBone(candidate);
            if (bone != null && megaSprite.GetGlobalBoneTransform(candidate).HasValue)
                return candidate;
        }

        return null;
    }

    private static T? FindBackground<T>(NCombatRoom? room, string uniqueName) where T : Node
    {
        if (room == null || !GodotObject.IsInstanceValid(room))
            return null;

        if (room.Background != null && GodotObject.IsInstanceValid(room.Background))
        {
            if (room.Background.GetNodeOrNull<T>(uniqueName) is { } unique)
                return unique;
            if (FindDescendant<T>(room.Background) is { } inBg)
                return inBg;
        }

        return FindDescendant<T>(room);
    }

    private static T? FindDescendant<T>(Node root) where T : Node
    {
        foreach (Node child in root.GetChildren())
        {
            if (!GodotObject.IsInstanceValid(child))
                continue;
            if (child is T match)
                return match;
            if (FindDescendant<T>(child) is { } nested)
                return nested;
        }

        return null;
    }

    private static async Task DislodgeIfStrandedOrUnhittableAsync(
        Task innerTask,
        Creature target,
        ArrowSlot arrowSlot,
        PlayerChoiceContext context,
        CardModel? card)
    {
        await innerTask;
        if (arrowSlot.Status != ArrowStatus.Away)
            return;

        bool impaledOnTarget = ArrowCmd.CreatureIsImpaledByPlayersArrow(target, arrowSlot.owner);
        if (impaledOnTarget && target.IsHittable && target.Monster is not ThingsCombatPropMonster)
            return;

        ICombatState? combatState = arrowSlot.owner.Creature.CombatState ?? target.CombatState;
        if (combatState == null || CombatManager.Instance.IsEnding)
            return;

        if (impaledOnTarget)
        {
            List<ImpaledPower> impaledPowers = target.GetPowerInstances<ImpaledPower>()
                .Where(p => p.Applier == arrowSlot.owner.Creature)
                .ToList();
            foreach (ImpaledPower power in impaledPowers)
            {
                while (power.Arrows.Count > 0)
                {
                    await ArrowCmd.DislodgeArrow(combatState, power, context, card);
                }
                await power.RemoveIfNoArrows();
            }

            if (arrowSlot.Status != ArrowStatus.Away)
                return;
        }

        var transientImpaled = (ImpaledPower)ModelDb.Power<ImpaledPower>().ToMutable();
        transientImpaled.Applier = arrowSlot.owner.Creature;
        transientImpaled.AddArrow(arrowSlot);
        await ArrowCmd.DislodgeArrow(combatState, transientImpaled, context, card);
    }
}
#endif
