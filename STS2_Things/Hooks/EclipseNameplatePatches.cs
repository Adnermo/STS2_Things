using System;
using System.Reflection;
using Godot;
using HarmonyLib;
using MegaCrit.Sts2.Core.Entities.Creatures;
using MegaCrit.Sts2.Core.Nodes.Combat;
using MegaCrit.Sts2.Core.Saves;
using MegaCrit.Sts2.Core.Settings;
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
    private static readonly FieldInfo? PowerContainerField = AccessTools.Field(typeof(NCreatureStateDisplay), "_powerContainer");
    private static readonly FieldInfo? ShowHideTweenField = AccessTools.Field(typeof(NCreatureStateDisplay), "_showHideTween");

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

    internal static Tween CreateEclipseDeathAnimateOutTween(NCreatureStateDisplay display, bool hideOnFinish)
    {
        if (NEclipseNameplateController.Find(display) is { } ctrl && GodotObject.IsInstanceValid(ctrl))
        {
            ctrl.BeginDeathDissolve();
        }

        if (ShowHideTweenField?.GetValue(display) is Tween existing && GodotObject.IsInstanceValid(existing))
        {
            existing.Kill();
        }

        const double hpFadeDelay = 0.25;
        const double hpFadeDuration = 0.40;
        const double finalFadeDuration = 0.30;
        double finalFadeDelay = Math.Max(0.50, NEclipseNameplateController.DeathDissolveDuration - finalFadeDuration);

        Tween tween = display.CreateTween().SetParallel();
        if (HealthBarField?.GetValue(display) is Control hpBar && GodotObject.IsInstanceValid(hpBar))
        {
            tween.TweenProperty(hpBar, "modulate:a", 0f, hpFadeDuration)
                .SetDelay(hpFadeDelay)
                .SetEase(Tween.EaseType.Out)
                .SetTrans(Tween.TransitionType.Quad);
        }

        if (PowerContainerField?.GetValue(display) is Control powerContainer && GodotObject.IsInstanceValid(powerContainer))
        {
            tween.TweenProperty(powerContainer, "modulate:a", 0f, hpFadeDuration)
                .SetDelay(hpFadeDelay)
                .SetEase(Tween.EaseType.Out)
                .SetTrans(Tween.TransitionType.Quad);
        }

        tween.TweenProperty(display, "modulate:a", 0f, finalFadeDuration)
            .SetDelay(finalFadeDelay)
            .SetEase(Tween.EaseType.Out)
            .SetTrans(Tween.TransitionType.Sine);

        if (hideOnFinish)
        {
            tween.Chain().TweenCallback(Callable.From(() =>
            {
                if (GodotObject.IsInstanceValid(display))
                    display.Visible = false;
            }));
        }

        ShowHideTweenField?.SetValue(display, tween);
        return tween;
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

#if STS2_V113_1
[HarmonyPatch(typeof(NCreatureStateDisplay), nameof(NCreatureStateDisplay.AnimateOutSimple))]
internal static class EclipseNameplateAnimateOutPatch
{
    private static bool Prefix(NCreatureStateDisplay __instance, ref Tween? __result)
    {
        if (!EclipseNameplatePatchHelper.IsEclipseCelestial(__instance))
            return true;

        if (!__instance.IsNodeReady())
        {
            __result = null;
            return false;
        }

        if (SaveManager.Instance?.PrefsSave?.FastMode == FastModeType.Instant)
            return true;

        __result = EclipseNameplatePatchHelper.CreateEclipseDeathAnimateOutTween(__instance, hideOnFinish: false);
        return false;
    }
}
#else
[HarmonyPatch(typeof(NCreatureStateDisplay), nameof(NCreatureStateDisplay.AnimateOut))]
internal static class EclipseNameplateAnimateOutPatch
{
    private static bool Prefix(NCreatureStateDisplay __instance)
    {
        if (!EclipseNameplatePatchHelper.IsEclipseCelestial(__instance))
            return true;

        if (!__instance.IsNodeReady())
            return false;

        if (SaveManager.Instance?.PrefsSave?.FastMode == FastModeType.Instant)
            return true;

        EclipseNameplatePatchHelper.CreateEclipseDeathAnimateOutTween(__instance, hideOnFinish: true);
        return false;
    }
}
#endif
