using System.Reflection;
using Godot;
using HarmonyLib;
using MegaCrit.Sts2.Core.Entities.Creatures;
using MegaCrit.Sts2.Core.Nodes.Combat;
using STS2_Things.Monsters;
using STS2_Things.Visuals;

namespace STS2_Things.Hooks;

/// <summary>
/// Keeps <see cref="ThingsEclipseCelestial"/>'s vanilla <see cref="NCreatureStateDisplay"/> nameplate
/// permanently visible above its HP bar (never obscuring <c>%PowerContainer</c> icons) and delegates
/// its live text and split twin labels to <see cref="NEclipseNameplateController"/> so it renders the
/// seamless 6.50s <c>明 -&gt; 乱码 -&gt; 分裂为日与月 -&gt; 融合为明</c> loop.
/// Strictly scoped to <see cref="ThingsEclipseCelestial"/>; all other creatures are untouched.
/// </summary>
internal static class EclipseNameplatePatchHelper
{
    private static readonly FieldInfo? CreatureField = AccessTools.Field(typeof(NCreatureStateDisplay), "_creature");
    private static readonly FieldInfo? HealthBarField = AccessTools.Field(typeof(NCreatureStateDisplay), "_healthBar");

    internal static Creature? GetCreature(NCreatureStateDisplay display) =>
        CreatureField?.GetValue(display) as Creature;

    internal static bool IsEclipseCelestial(NCreatureStateDisplay display) =>
        GetCreature(display)?.Monster is ThingsEclipseCelestial;

    internal static void RefreshHealthBarOnly(NCreatureStateDisplay display)
    {
        if (HealthBarField?.GetValue(display) is NHealthBar hpBar && GodotObject.IsInstanceValid(hpBar))
        {
            hpBar.RefreshValues();
        }
    }
}

[HarmonyPatch(typeof(NCreatureStateDisplay), nameof(NCreatureStateDisplay.SetCreature), typeof(Creature))]
internal static class EclipseNameplateSetCreaturePatch
{
    private static void Postfix(NCreatureStateDisplay __instance, Creature creature)
    {
        if (creature?.Monster is ThingsEclipseCelestial)
        {
            NEclipseNameplateController.EnsureAttached(__instance, creature);
        }
    }
}

[HarmonyPatch(typeof(NCreatureStateDisplay), nameof(NCreatureStateDisplay.SetCreatureBounds), typeof(Control))]
internal static class EclipseNameplateBoundsPatch
{
    private static void Postfix(NCreatureStateDisplay __instance)
    {
        if (!EclipseNameplatePatchHelper.IsEclipseCelestial(__instance))
            return;

        NEclipseNameplateController.Find(__instance)?.ApplyPersistentLayout();
    }
}

[HarmonyPatch(typeof(NCreatureStateDisplay), "RefreshValues")]
internal static class EclipseNameplateRefreshValuesPatch
{
    private static bool Prefix(NCreatureStateDisplay __instance)
    {
        if (!EclipseNameplatePatchHelper.IsEclipseCelestial(__instance))
            return true;

        if (NEclipseNameplateController.Find(__instance) is { } ctrl && GodotObject.IsInstanceValid(ctrl))
        {
            ctrl.ApplyPersistentLayout();
            EclipseNameplatePatchHelper.RefreshHealthBarOnly(__instance);
            return false;
        }

        return true;
    }
}

[HarmonyPatch(typeof(NCreatureStateDisplay), nameof(NCreatureStateDisplay.ShowNameplate))]
internal static class EclipseNameplateShowPatch
{
    private static bool Prefix(NCreatureStateDisplay __instance)
    {
        if (!EclipseNameplatePatchHelper.IsEclipseCelestial(__instance))
            return true;

        if (NEclipseNameplateController.Find(__instance) is { } ctrl && GodotObject.IsInstanceValid(ctrl))
        {
            ctrl.ApplyPersistentLayout();
            return false;
        }

        return true;
    }
}

[HarmonyPatch(typeof(NCreatureStateDisplay), nameof(NCreatureStateDisplay.HideNameplate))]
internal static class EclipseNameplateHidePatch
{
    private static bool Prefix(NCreatureStateDisplay __instance)
    {
        if (!EclipseNameplatePatchHelper.IsEclipseCelestial(__instance))
            return true;

        if (NEclipseNameplateController.Find(__instance) is { } ctrl && GodotObject.IsInstanceValid(ctrl))
        {
            ctrl.ApplyPersistentLayout();
            return false;
        }

        return true;
    }
}
