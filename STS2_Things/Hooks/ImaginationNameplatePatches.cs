using System.Reflection;
using Godot;
using HarmonyLib;
using MegaCrit.Sts2.Core.Entities.Creatures;
using MegaCrit.Sts2.Core.Nodes.Combat;
using STS2_Things.Monsters;
using STS2_Things.Visuals;

namespace STS2_Things.Hooks;

/// <summary>
/// Keeps <see cref="ThingsImaginationBeast"/>'s vanilla <see cref="NCreatureStateDisplay"/> nameplate
/// permanently visible above its HP bar (never obscuring <c>%PowerContainer</c> icons) and delegates
/// its live text to <see cref="NImaginationNameplateController"/> so form switches and idle cycles
/// render the glitch -&gt; backspace delete -&gt; typewriter gibberish -&gt; style-name resolve animation.
/// Strictly scoped to <see cref="ThingsImaginationBeast"/>; all other creatures are untouched.
/// </summary>
internal static class ImaginationNameplatePatchHelper
{
    private static readonly FieldInfo? CreatureField = AccessTools.Field(typeof(NCreatureStateDisplay), "_creature");
    private static readonly FieldInfo? HealthBarField = AccessTools.Field(typeof(NCreatureStateDisplay), "_healthBar");

    internal static Creature? GetCreature(NCreatureStateDisplay display) =>
        CreatureField?.GetValue(display) as Creature;

    internal static bool IsImaginationBeast(NCreatureStateDisplay display) =>
        GetCreature(display)?.Monster is ThingsImaginationBeast;

    internal static void RefreshHealthBarOnly(NCreatureStateDisplay display)
    {
        if (HealthBarField?.GetValue(display) is NHealthBar hpBar && GodotObject.IsInstanceValid(hpBar))
        {
            hpBar.RefreshValues();
        }
    }
}

[HarmonyPatch(typeof(NCreatureStateDisplay), nameof(NCreatureStateDisplay.SetCreature), typeof(Creature))]
internal static class ImaginationNameplateSetCreaturePatch
{
    private static void Postfix(NCreatureStateDisplay __instance, Creature creature)
    {
        if (creature?.Monster is ThingsImaginationBeast)
        {
            NImaginationNameplateController.EnsureAttached(__instance, creature);
        }
    }
}

[HarmonyPatch(typeof(NCreatureStateDisplay), nameof(NCreatureStateDisplay.SetCreatureBounds), typeof(Control))]
internal static class ImaginationNameplateBoundsPatch
{
    private static void Postfix(NCreatureStateDisplay __instance)
    {
        if (!ImaginationNameplatePatchHelper.IsImaginationBeast(__instance))
            return;

        NImaginationNameplateController.Find(__instance)?.ApplyPersistentLayout();
    }
}

[HarmonyPatch(typeof(NCreatureStateDisplay), "RefreshValues")]
internal static class ImaginationNameplateRefreshValuesPatch
{
    private static bool Prefix(NCreatureStateDisplay __instance)
    {
        if (!ImaginationNameplatePatchHelper.IsImaginationBeast(__instance))
            return true;

        if (NImaginationNameplateController.Find(__instance) is { } ctrl && GodotObject.IsInstanceValid(ctrl))
        {
            ctrl.ApplyPersistentLayout();
            ImaginationNameplatePatchHelper.RefreshHealthBarOnly(__instance);
            return false;
        }

        return true;
    }
}

[HarmonyPatch(typeof(NCreatureStateDisplay), nameof(NCreatureStateDisplay.ShowNameplate))]
internal static class ImaginationNameplateShowPatch
{
    private static bool Prefix(NCreatureStateDisplay __instance)
    {
        if (!ImaginationNameplatePatchHelper.IsImaginationBeast(__instance))
            return true;

        NImaginationNameplateController.Find(__instance)?.ApplyPersistentLayout();
        return false;
    }
}

[HarmonyPatch(typeof(NCreatureStateDisplay), nameof(NCreatureStateDisplay.HideNameplate))]
internal static class ImaginationNameplateHidePatch
{
    private static bool Prefix(NCreatureStateDisplay __instance)
    {
        if (!ImaginationNameplatePatchHelper.IsImaginationBeast(__instance))
            return true;

        NImaginationNameplateController.Find(__instance)?.ApplyPersistentLayout();
        return false;
    }
}
