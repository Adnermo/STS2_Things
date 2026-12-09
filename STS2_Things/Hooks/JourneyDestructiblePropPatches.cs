using System;
using System.Collections.Generic;
using System.Linq;
using System.Linq.Expressions;
using System.Reflection;
using LinqExpression = System.Linq.Expressions.Expression;
using System.Threading.Tasks;
using Godot;
using HarmonyLib;
using MegaCrit.Sts2.Core.Combat;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.Entities.Creatures;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.Helpers;
using MegaCrit.Sts2.Core.Hooks;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Nodes.Cards;
using MegaCrit.Sts2.Core.Nodes.Combat;
using MegaCrit.Sts2.Core.Nodes.Rooms;
using MegaCrit.Sts2.Core.Rooms;
using MegaCrit.Sts2.Core.Runs;
using MegaCrit.Sts2.Core.ValueProps;
using MegaCrit.Sts2.addons.mega_text;
using STS2_Things.Compatibility;
using STS2_Things.Features.JourneyProps;
using STS2_Things.Monsters;
using STS2_Things.Visuals;

namespace STS2_Things.Hooks;

internal static class JourneyPropTargetingState
{
    public static bool IsTargetingSingleAttack { get; private set; }
    private static IJourneyPropVisualTarget? _activeHoveredProp;

    private static bool IsTargetAlive(IJourneyPropVisualTarget? target) =>
        target != null && (target is not GodotObject obj || GodotObject.IsInstanceValid(obj));

    public static void BeginTargeting(bool allowProps)
    {
        IsTargetingSingleAttack = allowProps;
        if (!allowProps)
            ClearHoveredProp();
    }

    public static void EndTargeting()
    {
        IsTargetingSingleAttack = false;
        ClearHoveredProp();
    }

    public static void SetHoveredProp(NCreature? creatureNode)
    {
        IJourneyPropVisualTarget? targetProp = null;
        if (creatureNode != null &&
            GodotObject.IsInstanceValid(creatureNode) &&
            ThingsJourneyPropRegistry.TryGetProp(creatureNode.Entity, out _, out ThingsPropInstance? prop) &&
            prop != null)
        {
            if (prop.BoundVisualTarget != null &&
                prop.BoundVisualTarget.TryGetTarget(out IJourneyPropVisualTarget? boundVisual) &&
                IsTargetAlive(boundVisual))
            {
                targetProp = boundVisual;
            }
            else if (prop.BoundPropNode != null &&
                     prop.BoundPropNode.TryGetTarget(out NJourneyPropNode? propNode) &&
                     GodotObject.IsInstanceValid(propNode))
            {
                targetProp = propNode;
            }
        }

        if (_activeHoveredProp != null && !ReferenceEquals(_activeHoveredProp, targetProp) && IsTargetAlive(_activeHoveredProp))
            _activeHoveredProp.SetTargetedByIndicator(false);

        _activeHoveredProp = targetProp;
        if (IsTargetAlive(_activeHoveredProp))
            _activeHoveredProp!.SetTargetedByIndicator(true);
    }

    public static void ClearHoveredProp(NCreature? matchingCreature = null)
    {
        if (_activeHoveredProp == null)
            return;

        if (matchingCreature != null && IsTargetAlive(_activeHoveredProp))
        {
            if (_activeHoveredProp.CreatureProxy != matchingCreature)
                return;
        }

        if (IsTargetAlive(_activeHoveredProp))
            _activeHoveredProp.SetTargetedByIndicator(false);

        _activeHoveredProp = null;
    }
}

/// <summary>
/// Loads <see cref="ThingsCombatPropMonster"/> visuals via <see cref="ResourceLoader"/> instead of
/// <see cref="MegaCrit.Sts2.Core.Assets.PreloadManager"/> so background props never miss the encounter preload cache.
/// </summary>
[HarmonyPatch(typeof(MonsterModel), nameof(MonsterModel.CreateVisuals))]
internal static class JourneyPropCreateVisualsPatch
{
    [HarmonyPrefix]
    private static bool Prefix(MonsterModel __instance, ref NCreatureVisuals __result)
    {
        if (__instance is not ThingsCombatPropMonster)
            return true;

        PackedScene? packed = ResourceLoader.Load<PackedScene>(
            ThingsCombatPropMonster.PropVisualsScenePath,
            null,
            ResourceLoader.CacheMode.Reuse);
        if (packed != null)
        {
            __result = packed.Instantiate<NCreatureVisuals>(PackedScene.GenEditState.Disabled);
            return false;
        }

        // Pure-C# safety fallback for headless probes without packed scenes
        var visuals = new NThingsStaticCreatureVisuals { Name = "ThingsCombatProp" };
        var body = new Sprite2D { Name = "Visuals", Visible = false, UniqueNameInOwner = true };
        var bounds = new Control
        {
            Name = "Bounds",
            UniqueNameInOwner = true,
            OffsetLeft = -80f,
            OffsetTop = -180f,
            OffsetRight = 80f,
            OffsetBottom = 0f,
            MouseFilter = Control.MouseFilterEnum.Ignore,
        };
        var centerPos = new Marker2D { Name = "CenterPos", UniqueNameInOwner = true, Position = new Vector2(0f, -90f) };
        var orbPos = new Marker2D { Name = "OrbPos", UniqueNameInOwner = true, Position = new Vector2(0f, -180f) };
        var intentPos = new Marker2D { Name = "IntentPos", UniqueNameInOwner = true, Position = new Vector2(0f, -190f) };
        visuals.AddChild(body);
        visuals.AddChild(bounds);
        visuals.AddChild(centerPos);
        visuals.AddChild(orbPos);
        visuals.AddChild(intentPos);
        __result = visuals;
        return false;
    }
}

/// <summary>
/// Deterministically initializes Journey prop sessions during non-visual combat setup
/// (<see cref="CombatManager.SetUpCombat"/>), before any combat turn or remote action runs,
/// so all multiplayer peers agree 1:1 on reserved CombatIds (56..63), specs, HP, and drops.
/// </summary>
[HarmonyPatch(typeof(CombatManager), nameof(CombatManager.SetUpCombat), [typeof(CombatState)])]
internal static class JourneyPropCombatSetupPatch
{
    [HarmonyPostfix]
    private static void Postfix(CombatState? state)
    {
        JourneyPropTargetingState.EndTargeting();
        if (state != null)
            ThingsJourneyPropRegistry.EnsureSessionForCombatSetup(state);
    }
}

/// <summary>
/// Clears stale prop-targeting state whenever combat is torn down or reset.
/// </summary>
[HarmonyPatch(typeof(CombatManager), nameof(CombatManager.Reset))]
internal static class JourneyPropCombatResetPatch
{
    [HarmonyPostfix]
    private static void Postfix()
    {
        JourneyPropTargetingState.EndTargeting();
    }
}

/// <summary>
/// Resolves detached prop shadow creatures by reserved CombatId (56..63), including broken props
/// so concurrent co-op targeting cleanly cancels instead of timing out in <c>GetCreatureAsync</c>.
/// </summary>
[HarmonyPatch(typeof(CombatState), nameof(CombatState.GetCreature), [typeof(uint?)])]
internal static class JourneyPropCombatStateGetCreaturePatch
{
    [HarmonyPostfix]
    private static void Postfix(CombatState __instance, uint? combatId, ref Creature? __result)
    {
        if (__result != null || !combatId.HasValue)
            return;

        __result = ThingsJourneyPropRegistry.TryGetPropCreatureByCombatId(__instance, combatId);
    }
}

/// <summary>
/// Resolves detached prop <see cref="NCreature"/> nodes so native damage numbers, hit sparks,
/// card VFX, and card damage previews find props transparently without adding props to <c>CreatureNodes</c>.
/// </summary>
[HarmonyPatch(typeof(NCombatRoom), nameof(NCombatRoom.GetCreatureNode), [typeof(Creature)])]
internal static class JourneyPropRoomGetCreatureNodePatch
{
    [HarmonyPostfix]
    private static void Postfix(Creature? creature, ref NCreature? __result)
    {
        if (__result != null || creature == null)
            return;

        __result = ThingsJourneyPropRegistry.TryGetPropCreatureNode(creature);
    }
}

/// <summary>
/// Grants destructible background props 100% immunity to all buffs, debuffs, Poison, Doom, Vulnerable,
/// Weak, Impaled, and every other PowerModel.
/// </summary>
[HarmonyPatch(typeof(Creature), nameof(Creature.CanReceivePowers), MethodType.Getter)]
internal static class JourneyPropBlockAllPowersPatch
{
    [HarmonyPostfix]
    private static void Postfix(Creature __instance, ref bool __result)
    {
        if (__result && ThingsJourneyPropRegistry.IsPropCreature(__instance))
            __result = false;
    }
}

/// <summary>
/// Enforces that ONLY single-target Attack cards (<c>CardType.Attack &amp;&amp; TargetType.AnyEnemy</c>)
/// may target a living background prop.
/// </summary>
[HarmonyPatch(typeof(CardModel), nameof(CardModel.IsValidTarget), [typeof(Creature)])]
internal static class JourneyPropCardValidTargetPatch
{
    [HarmonyPostfix]
    private static void Postfix(CardModel __instance, Creature? target, ref bool __result)
    {
        if (!__result || target == null || !ThingsJourneyPropRegistry.IsPropCreature(target))
            return;

        if (__instance.Type != CardType.Attack || __instance.TargetType != TargetType.AnyEnemy || !target.IsAlive)
        {
            __result = false;
            return;
        }

        if (target.Monster is ThingsCombatPropMonster { IsActiveTarget: false })
            __result = false;
    }
}

/// <summary>
/// Tracks whether the active <see cref="NTargetManager"/> targeting drag belongs to a single-target Attack card
/// and forwards targeting-start notifications to live detached prop nodes.
/// </summary>
[HarmonyPatch(typeof(NTargetManager))]
internal static class JourneyPropTargetManagerPatches
{
    private static void NotifyLivePropsTargetingStarted()
    {
        NCombatRoom? room = NCombatRoom.Instance;
        if (room == null || !GodotObject.IsInstanceValid(room))
            return;

        CombatState? combatState = null;
        foreach (NCreature c in room.CreatureNodes)
        {
            if (GodotObject.IsInstanceValid(c) && c.Entity?.CombatState is CombatState cs)
            {
                combatState = cs;
                break;
            }
        }

        if (combatState == null)
            return;

        foreach (NCreature propCreature in ThingsJourneyPropRegistry.EnumerateLivePropNodes(combatState))
        {
            propCreature.OnTargetingStarted();
        }
    }

    [HarmonyPatch(
        nameof(NTargetManager.StartTargeting),
        [typeof(TargetType), typeof(Vector2), typeof(TargetMode), typeof(Func<bool>), typeof(Func<Node, bool>)])]
    [HarmonyPostfix]
    private static void AfterStartTargetingFromPosition()
    {
        // Potions and non-card callers use the Vector2 overload — props are NEVER valid for them.
        JourneyPropTargetingState.BeginTargeting(allowProps: false);
        HideAllLivePropHoverTips();
    }

    [HarmonyPatch(
        nameof(NTargetManager.StartTargeting),
        [typeof(TargetType), typeof(Control), typeof(TargetMode), typeof(Func<bool>), typeof(Func<Node, bool>)])]
    [HarmonyPostfix]
    private static void AfterStartTargetingFromControl(TargetType validTargetsType, Control control)
    {
        bool allowProps = validTargetsType == TargetType.AnyEnemy &&
            control is NCard { Model: { Type: CardType.Attack, TargetType: TargetType.AnyEnemy } };
        JourneyPropTargetingState.BeginTargeting(allowProps);
        if (allowProps)
            NotifyLivePropsTargetingStarted();
        else
            HideAllLivePropHoverTips();
    }

    private static void HideAllLivePropHoverTips()
    {
        NCombatRoom? room = NCombatRoom.Instance;
        if (room == null || !GodotObject.IsInstanceValid(room))
            return;

        CombatState? combatState = null;
        foreach (NCreature c in room.CreatureNodes)
        {
            if (GodotObject.IsInstanceValid(c) && c.Entity?.CombatState is CombatState cs)
            {
                combatState = cs;
                break;
            }
        }

        if (combatState == null)
            return;

        foreach (NCreature propCreature in ThingsJourneyPropRegistry.EnumerateLivePropNodes(combatState))
        {
            propCreature.HideHoverTips();
        }
    }

    [HarmonyPatch("FinishTargeting", [typeof(bool)])]
    [HarmonyPostfix]
    private static void AfterFinishTargeting()
    {
        JourneyPropTargetingState.EndTargeting();
        JourneyPropControllerNavPatch.ResetPropControllerNavigation(NCombatRoom.Instance);
    }

    [HarmonyPatch("AllowedToTargetCreature", [typeof(Creature)])]
    [HarmonyPostfix]
    private static void AfterAllowedToTargetCreature(Creature creature, ref bool __result)
    {
        if (!ThingsJourneyPropRegistry.IsPropCreature(creature))
            return;

        if (!JourneyPropTargetingState.IsTargetingSingleAttack ||
            !creature.IsAlive ||
            creature.Monster is ThingsCombatPropMonster { IsActiveTarget: false })
        {
            __result = false;
        }
    }

    [HarmonyPatch("OnCreatureHovered", [typeof(NCreature)])]
    [HarmonyPostfix]
    private static void AfterOnCreatureHovered(NCreature creature)
    {
        if (creature != null &&
            GodotObject.IsInstanceValid(creature) &&
            ThingsJourneyPropRegistry.IsPropCreature(creature.Entity) &&
            JourneyPropTargetingState.IsTargetingSingleAttack)
        {
            JourneyPropTargetingState.SetHoveredProp(creature);
        }
    }

    [HarmonyPatch("OnCreatureUnhovered", [typeof(NCreature)])]
    [HarmonyPostfix]
    private static void AfterOnCreatureUnhovered(NCreature creature)
    {
        if (creature != null && ThingsJourneyPropRegistry.IsPropCreature(creature.Entity))
        {
            JourneyPropTargetingState.ClearHoveredProp(creature);
        }
    }
}

/// <summary>
/// Enables gamepad/controller directional navigation to reach live props strictly while aiming
/// a single-target Attack card, and clears prop focus &amp; neighbor chains whenever targeting ends.
/// </summary>
[HarmonyPatch(typeof(NCombatRoom), nameof(NCombatRoom.RestrictControllerNavigation), [typeof(IEnumerable<Control>)])]
internal static class JourneyPropControllerNavPatch
{
    internal static void ResetPropControllerNavigation(NCombatRoom? room)
    {
        if (room == null || !GodotObject.IsInstanceValid(room))
            return;

        CombatState? combatState = ResolveCombatState(room);
        if (combatState == null)
            return;

        foreach (NCreature propNode in ThingsJourneyPropRegistry.EnumerateAllPropNodes(combatState))
        {
            Control? hitbox = propNode.Hitbox;
            if (hitbox == null || !GodotObject.IsInstanceValid(hitbox))
                continue;

            hitbox.FocusMode = Control.FocusModeEnum.None;
            hitbox.FocusNeighborLeft = new NodePath();
            hitbox.FocusNeighborRight = new NodePath();
            hitbox.FocusNeighborTop = new NodePath();
            hitbox.FocusNeighborBottom = new NodePath();
        }
    }

    private static CombatState? ResolveCombatState(NCombatRoom room)
    {
        foreach (NCreature c in room.CreatureNodes)
        {
            if (GodotObject.IsInstanceValid(c) && c.Entity?.CombatState is CombatState cs)
                return cs;
        }
        return null;
    }

    [HarmonyPostfix]
    private static void Postfix(NCombatRoom __instance, IEnumerable<Control>? whitelist)
    {
        if (__instance == null || !GodotObject.IsInstanceValid(__instance))
            return;

        List<Control> validWhitelist = whitelist != null
            ? whitelist.Where(static c => GodotObject.IsInstanceValid(c)).ToList()
            : [];

        if (!JourneyPropTargetingState.IsTargetingSingleAttack || validWhitelist.Count == 0)
        {
            ResetPropControllerNavigation(__instance);
            return;
        }

        CombatState? combatState = ResolveCombatState(__instance);
        if (combatState == null)
            return;

        List<NCreature> liveProps = ThingsJourneyPropRegistry.EnumerateLivePropNodes(combatState)
            .Where(p => p.Visible && p.Hitbox != null && GodotObject.IsInstanceValid(p.Hitbox))
            .ToList();

        ResetPropControllerNavigation(__instance);
        if (liveProps.Count == 0)
            return;

        List<Control> allTargets = validWhitelist
            .Concat(liveProps.Select(static p => p.Hitbox))
            .Distinct()
            .OrderBy(static c => c.GlobalPosition.X)
            .ToList();

        for (int i = 0; i < allTargets.Count; i++)
        {
            Control current = allTargets[i];
            current.FocusMode = Control.FocusModeEnum.All;
            current.FocusNeighborLeft = allTargets[(i - 1 + allTargets.Count) % allTargets.Count].GetPath();
            current.FocusNeighborRight = allTargets[(i + 1) % allTargets.Count].GetPath();
            current.FocusNeighborTop = current.GetPath();
            current.FocusNeighborBottom = current.GetPath();
        }
    }
}

/// <summary>
/// Clears residual prop controller focus whenever normal combat controller navigation resumes.
/// </summary>
[HarmonyPatch(typeof(NCombatRoom), nameof(NCombatRoom.EnableControllerNavigation))]
internal static class JourneyPropEnableControllerNavPatch
{
    [HarmonyPostfix]
    private static void Postfix(NCombatRoom __instance)
    {
        JourneyPropControllerNavPatch.ResetPropControllerNavigation(__instance);
    }
}

/// <summary>
/// Suppresses normal mouse-hover tooltips, nameplates, and selection reticles on passive decorative
/// background props outside active single-target Attack aiming, while allowing active Armed Parallel
/// Train carriages to expose normal mouse-hover nameplate, carriage highlight, and localized tooltips.
/// </summary>
[HarmonyPatch(typeof(NCreature))]
internal static class JourneyPropCreatureFocusPatches
{
    private static readonly PropertyInfo? IsFocusedProp =
        AccessTools.Property(typeof(NCreature), nameof(NCreature.IsFocused));

    private static readonly MethodInfo? SetIsFocusedMethod =
        IsFocusedProp?.GetSetMethod(nonPublic: true);

    private static NParallelTrainCarTarget? TryGetBoundParallelTrainCarTarget(NCreature creatureNode)
    {
        if (creatureNode.Entity == null ||
            creatureNode.Entity.Monster is not ThingsCombatPropMonster { IsParallelTrainCar: true })
        {
            return null;
        }

        if (ThingsJourneyPropRegistry.TryGetProp(creatureNode.Entity, out _, out ThingsPropInstance? prop) &&
            prop?.BoundVisualTarget != null &&
            prop.BoundVisualTarget.TryGetTarget(out IJourneyPropVisualTarget? boundVisual) &&
            boundVisual is NParallelTrainCarTarget carTarget &&
            GodotObject.IsInstanceValid(carTarget))
        {
            return carTarget;
        }

        return null;
    }

    [HarmonyPatch("OnFocus")]
    [HarmonyPrefix]
    private static bool PrefixOnFocus(NCreature __instance)
    {
        if (__instance?.Entity == null || !ThingsJourneyPropRegistry.IsPropCreature(__instance.Entity))
            return true;

        if (__instance.Entity.IsDead || __instance.Entity.Monster is ThingsCombatPropMonster { IsActiveTarget: false })
            return false;

        SetIsFocusedMethod?.Invoke(__instance, [true]);

        if (NTargetManager.Instance != null && NTargetManager.Instance.IsInSelection)
        {
            if (JourneyPropTargetingState.IsTargetingSingleAttack)
                NTargetManager.Instance.OnNodeHovered(__instance);
            return false;
        }

        if (__instance.Entity.Monster is ThingsCombatPropMonster { IsParallelTrainCar: true, IsActiveTarget: true } propMonster)
        {
            NParallelTrainCarTarget? carTarget = TryGetBoundParallelTrainCarTarget(__instance);
            if (carTarget != null && carTarget.IsActiveTarget)
                carTarget.SetMouseHovered(true);

            if (NCombatRoom.Instance?.Ui?.Hand != null)
                __instance.ShowHoverTips(propMonster.GetInspectHoverTips());
        }

        return false;
    }

    [HarmonyPatch("OnUnfocus")]
    [HarmonyPrefix]
    private static bool PrefixOnUnfocus(NCreature __instance)
    {
        if (__instance?.Entity == null || !ThingsJourneyPropRegistry.IsPropCreature(__instance.Entity))
            return true;

        SetIsFocusedMethod?.Invoke(__instance, [false]);
        __instance.HideSingleSelectReticle();
        __instance.HideHoverTips();
        TryGetBoundParallelTrainCarTarget(__instance)?.SetMouseHovered(false);
        JourneyPropTargetingState.ClearHoveredProp(__instance);

        if (NTargetManager.Instance != null)
            NTargetManager.Instance.OnNodeUnhovered(__instance);

        return false;
    }
}

/// <summary>
/// Applies the deep-blue foreground HP bar color &amp; deep navy text outline to <see cref="ThingsCombatPropMonster"/>
/// while keeping the native vanilla <see cref="NHealthBar"/> frame intact.
/// </summary>
[HarmonyPatch(typeof(NHealthBar), nameof(NHealthBar.RefreshValues))]
internal static class JourneyPropDeepBlueHealthBarPatch
{
    private static readonly Color DeepBlueForeground = new("1D57A8");
    private static readonly Color DeepBlueMiddleground = new("649FE3");
    private static readonly Color DeepNavyOutline = new("091D3D");

    private static readonly Func<NHealthBar, Creature?>? GetCreature = CreateFieldGetter<Creature>("_creature");
    private static readonly Func<NHealthBar, Control?>? GetHpForeground = CreateFieldGetter<Control>("_hpForeground");
    private static readonly Func<NHealthBar, Control?>? GetHpMiddleground = CreateFieldGetter<Control>("_hpMiddleground");
    private static readonly Func<NHealthBar, Control?>? GetPoisonForeground = CreateFieldGetter<Control>("_poisonForeground");
    private static readonly Func<NHealthBar, Control?>? GetDoomForeground = CreateFieldGetter<Control>("_doomForeground");
    private static readonly Func<NHealthBar, Control?>? GetBlockContainer = CreateFieldGetter<Control>("_blockContainer");
    private static readonly Func<NHealthBar, Control?>? GetBlockOutline = CreateFieldGetter<Control>("_blockOutline");
    private static readonly Func<NHealthBar, MegaLabel?>? GetHpLabel = CreateFieldGetter<MegaLabel>("_hpLabel");

    private static Func<NHealthBar, T?>? CreateFieldGetter<T>(string fieldName) where T : class
    {
        FieldInfo? field = AccessTools.Field(typeof(NHealthBar), fieldName);
        if (field == null)
            return null;

        ParameterExpression instance = LinqExpression.Parameter(typeof(NHealthBar), "bar");
        MemberExpression access = LinqExpression.Field(instance, field);
        LinqExpression body = typeof(T).IsAssignableFrom(field.FieldType)
            ? access
            : LinqExpression.TypeAs(access, typeof(T));
        return LinqExpression.Lambda<Func<NHealthBar, T?>>(body, instance).Compile();
    }

    [HarmonyPostfix]
    private static void Postfix(NHealthBar __instance)
    {
        if (__instance == null || !GodotObject.IsInstanceValid(__instance))
            return;

        Creature? creature = GetCreature?.Invoke(__instance);
        if (creature == null || !ThingsJourneyPropRegistry.IsPropCreature(creature))
            return;

        Control? fg = GetHpForeground?.Invoke(__instance);
        if (fg != null && GodotObject.IsInstanceValid(fg))
            fg.SelfModulate = DeepBlueForeground;

        Control? mg = GetHpMiddleground?.Invoke(__instance);
        if (mg != null && GodotObject.IsInstanceValid(mg))
            mg.SelfModulate = DeepBlueMiddleground;

        Control? poison = GetPoisonForeground?.Invoke(__instance);
        if (poison != null && GodotObject.IsInstanceValid(poison))
            poison.Visible = false;

        Control? doom = GetDoomForeground?.Invoke(__instance);
        if (doom != null && GodotObject.IsInstanceValid(doom))
            doom.Visible = false;

        Control? block = GetBlockContainer?.Invoke(__instance);
        if (block != null && GodotObject.IsInstanceValid(block))
            block.Visible = false;

        Control? blockOutline = GetBlockOutline?.Invoke(__instance);
        if (blockOutline != null && GodotObject.IsInstanceValid(blockOutline))
            blockOutline.Visible = false;

        MegaLabel? label = GetHpLabel?.Invoke(__instance);
        if (label != null && GodotObject.IsInstanceValid(label))
        {
            label.AddThemeColorOverride(ThemeConstants.Label.FontColor, StsColors.cream);
            label.AddThemeColorOverride(ThemeConstants.Label.FontOutlineColor, DeepNavyOutline);
        }
    }
}

/// <summary>
/// Intercepts <see cref="CreatureCmd.Damage"/> across both v114.0 and v111.1 to:
/// 1. Drive prop hit recoil, shatter destruction, and deterministic floor pickup spawning;
/// 2. Clear <c>DamageResult.WasTargetKilled</c> so breaking a prop NEVER triggers Fatal or on-kill cards
///    (<c>Sunder</c>, <c>KnockoutBlow</c>, <c>Timber</c>, <c>Feed</c>, <c>HandOfGreed</c>, <c>TheHunt</c>).
/// </summary>
[HarmonyPatch]
internal static class JourneyPropDamageResultPatch
{
    private static readonly FieldInfo? WasTargetKilledBackingField =
        AccessTools.Field(typeof(DamageResult), "<WasTargetKilled>k__BackingField");

    private static MethodBase TargetMethod()
    {
        MethodInfo? v113Core = typeof(CreatureCmd)
            .GetMethods(BindingFlags.Public | BindingFlags.Static)
            .FirstOrDefault(static m =>
            {
                if (m.Name != nameof(CreatureCmd.Damage))
                    return false;
                ParameterInfo[] parameters = m.GetParameters();
                return parameters.Length == 8 &&
                    parameters[0].ParameterType == typeof(PlayerChoiceContext) &&
                    parameters[1].ParameterType.IsGenericType &&
                    parameters[1].ParameterType.GetGenericTypeDefinition() == typeof(IEnumerable<>) &&
                    parameters[1].ParameterType.GetGenericArguments()[0].Name == "DamageTargetData";
            });
        if (v113Core != null)
            return v113Core;

        MethodInfo? v111Core = AccessTools.Method(
            typeof(CreatureCmd),
            nameof(CreatureCmd.Damage),
            [
                typeof(PlayerChoiceContext),
                typeof(IEnumerable<Creature>),
                typeof(decimal),
                typeof(ValueProp),
                typeof(Creature),
                typeof(CardModel),
                typeof(CardPlay),
            ]);
        return v111Core ?? throw new MissingMethodException(typeof(CreatureCmd).FullName, nameof(CreatureCmd.Damage));
    }

    [HarmonyPostfix]
    private static void Postfix(Creature? dealer, ref Task<IEnumerable<DamageResult>> __result)
    {
        if (ExternalCombatSimulationGuard.IsActive(dealer))
            return;

        __result = ProcessPropDamageResultsAsync(__result, dealer);
    }

    private static async Task<IEnumerable<DamageResult>> ProcessPropDamageResultsAsync(
        Task<IEnumerable<DamageResult>> originalTask,
        Creature? dealer)
    {
        IEnumerable<DamageResult> results = await originalTask;
        if (ExternalCombatSimulationGuard.IsActive(dealer))
            return results;

        List<DamageResult>? materialized = null;

        foreach (DamageResult dr in results)
        {
            if (dr == null)
                continue;

            if (ThingsJourneyPropRegistry.IsPropCreature(dr.Receiver))
            {
                materialized ??= results as List<DamageResult> ?? results.ToList();
                break;
            }
        }

        if (materialized == null)
            return results;

        foreach (DamageResult dr in materialized)
        {
            if (dr == null || !ThingsJourneyPropRegistry.IsPropCreature(dr.Receiver))
                continue;

            if (ExternalCombatSimulationGuard.IsActive(dr.Receiver))
                continue;

            if (dr.WasTargetKilled && WasTargetKilledBackingField != null)
            {
                WasTargetKilledBackingField.SetValue(dr, false);
            }

            if (dr.Receiver.CurrentHp <= 0)
            {
                ThingsJourneyPropRegistry.HandlePropBroken(dr.Receiver, dealer);
            }
            else if (dr.UnblockedDamage > 0)
            {
                ThingsJourneyPropRegistry.HandlePropDamaged(dr.Receiver, dr.UnblockedDamage);
            }
        }

        return materialized;
    }
}

/// <summary>
/// Filters <see cref="ThingsCombatPropMonster"/> out of <see cref="CreatureCmd.Kill"/> so breaking a prop
/// never fires <c>Hook.AfterDeath</c> or triggers kill relics/powers (<c>GremlinHorn</c>, <c>Melancholy</c>,
/// <c>Compost</c>, <c>Ravenous</c>, <c>BookRepairKnife</c>).
/// </summary>
[HarmonyPatch]
internal static class JourneyPropSuppressKillPatch
{
    private static MethodBase TargetMethod()
    {
        MethodInfo? v113 = AccessTools.Method(
            typeof(CreatureCmd),
            nameof(CreatureCmd.Kill),
            [typeof(IReadOnlyCollection<Creature>), typeof(CardModel), typeof(bool)]);
        if (v113 != null)
            return v113;

        MethodInfo? v111 = AccessTools.Method(
            typeof(CreatureCmd),
            nameof(CreatureCmd.Kill),
            [typeof(IReadOnlyCollection<Creature>), typeof(bool)]);
        return v111 ?? throw new MissingMethodException(typeof(CreatureCmd).FullName, nameof(CreatureCmd.Kill));
    }

    [HarmonyPrefix]
    private static bool Prefix(ref IReadOnlyCollection<Creature> creatures, ref Task __result)
    {
        if (creatures == null || creatures.Count == 0)
            return true;

        bool hasProp = false;
        foreach (Creature c in creatures)
        {
            if (ThingsJourneyPropRegistry.IsPropCreature(c))
            {
                hasProp = true;
                break;
            }
        }

        if (!hasProp)
            return true;

        List<Creature> filtered = creatures
            .Where(static c => !ThingsJourneyPropRegistry.IsPropCreature(c))
            .ToList();

        if (filtered.Count == 0)
        {
            __result = Task.CompletedTask;
            return false;
        }

        creatures = filtered;
        return true;
    }
}

/// <summary>
/// Deterministically auto-collects any remaining floor Gold Pouches right before post-victory save.
/// </summary>
[HarmonyPatch(typeof(Hook), nameof(Hook.AfterCombatVictory))]
internal static class JourneyPropVictoryAutoCollectGoldPatch
{
    [HarmonyPostfix]
    private static void Postfix(ICombatState? combatState, ref Task __result)
    {
        if (combatState == null || !ThingsJourneyPropRegistry.TryGetSession(combatState, out _))
            return;

        __result = WrapAfterCombatVictoryAsync(__result, combatState);
    }

    private static async Task WrapAfterCombatVictoryAsync(Task originalTask, ICombatState combatState)
    {
        await originalTask;
        await ThingsJourneyPropRegistry.CollectRemainingGoldOnVictoryAsync(combatState);
    }
}

/// <summary>
/// Fires the active Parallel Forest Train carriage's automatic machine-gun volley during the enemy turn,
/// or ticks the 1–2 turn wreck cooldown and shifts the consist to the next undamaged armed carriage.
/// Runs inside <see cref="Hook.BeforeSideTurnEnd"/> for <see cref="CombatSide.Enemy"/> so all normal enemies
/// have acted, player Block/Buffer/FlameBarrier remain active, and <c>CombatManager.EndEnemyTurn</c> runs
/// native <c>CheckWinCondition</c> immediately afterward across both v111.1 and v114.0.
/// </summary>
[HarmonyPatch(typeof(Hook), nameof(Hook.BeforeSideTurnEnd))]
internal static class JourneyPropParallelTrainEnemyTurnPatch
{
    [HarmonyPostfix]
    private static void Postfix(ICombatState combatState, CombatSide side, ref Task __result)
    {
        if (side != CombatSide.Enemy ||
            combatState == null ||
            ExternalCombatSimulationGuard.IsActive(combatState.PlayerCreatures.Count > 0 ? combatState.PlayerCreatures[0] : null) ||
            !ThingsJourneyPropRegistry.TryGetSession(combatState, out ThingsJourneyPropCombatSession? session) ||
            session == null ||
            !session.IsParallelTrainSession)
        {
            return;
        }

        __result = WrapBeforeSideTurnEndAsync(__result, combatState);
    }

    private static async Task WrapBeforeSideTurnEndAsync(Task originalTask, ICombatState combatState)
    {
        await originalTask;
        if (ExternalCombatSimulationGuard.IsActive(combatState.PlayerCreatures.Count > 0 ? combatState.PlayerCreatures[0] : null))
            return;

        await ThingsJourneyPropRegistry.ExecuteParallelTrainEnemyTurnAsync(combatState);
    }
}

/// <summary>
/// Refreshes the active Parallel Forest Train turret's native vanilla attack intent at the start of each player turn.
/// </summary>
[HarmonyPatch(typeof(Hook), nameof(Hook.AfterSideTurnStart))]
internal static class JourneyPropParallelTrainPlayerTurnStartPatch
{
    [HarmonyPostfix]
    private static void Postfix(ICombatState combatState, CombatSide side, ref Task __result)
    {
        if (side != CombatSide.Player ||
            combatState == null ||
            ExternalCombatSimulationGuard.IsActive(combatState.PlayerCreatures.Count > 0 ? combatState.PlayerCreatures[0] : null) ||
            !ThingsJourneyPropRegistry.TryGetSession(combatState, out ThingsJourneyPropCombatSession? session) ||
            session == null ||
            !session.IsParallelTrainSession)
        {
            return;
        }

        __result = WrapAfterPlayerTurnStartAsync(__result, combatState);
    }

    private static async Task WrapAfterPlayerTurnStartAsync(Task originalTask, ICombatState combatState)
    {
        await originalTask;
        if (ExternalCombatSimulationGuard.IsActive(combatState.PlayerCreatures.Count > 0 ? combatState.PlayerCreatures[0] : null))
            return;

        ThingsJourneyPropRegistry.NotifyPlayerTurnStarted(combatState);
    }
}
