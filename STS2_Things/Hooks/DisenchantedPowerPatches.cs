using System.Threading.Tasks;
using HarmonyLib;
using MegaCrit.Sts2.Core.Models.Powers;
using STS2_Things.Powers;

namespace STS2_Things.Hooks;

/// <summary>
/// Non-destructive Harmony suppression hooks for <see cref="ThingsDisenchantedPower"/> (【祛魅】).
/// Neutralizes all 7 core vanilla stat modifiers (<see cref="StrengthPower"/>, <see cref="VigorPower"/>,
/// <see cref="DexterityPower"/>, <see cref="VulnerablePower"/>, <see cref="WeakPower"/>,
/// <see cref="FrailPower"/>, and <see cref="FocusPower"/>) across all creatures while Disenchanted
/// is active without mutating or deleting stacks (and prevents <see cref="VigorPower"/> from being
/// consumed while suppressed to 0). Strictly compatible with both STS2 v114.0 and v111.1.
/// </summary>
[HarmonyPatch(typeof(StrengthPower), nameof(StrengthPower.ModifyDamageAdditive))]
internal static class DisenchantedStrengthDamagePatch
{
    [HarmonyPriority(Priority.First)]
    private static bool Prefix(StrengthPower __instance, ref decimal __result)
    {
        if (!ThingsDisenchantedPower.IsActiveForPower(__instance))
            return true;

        __result = 0m;
        return false;
    }
}

[HarmonyPatch(typeof(VigorPower), nameof(VigorPower.ModifyDamageAdditive))]
internal static class DisenchantedVigorDamagePatch
{
    [HarmonyPriority(Priority.First)]
    private static bool Prefix(VigorPower __instance, ref decimal __result)
    {
        if (!ThingsDisenchantedPower.IsActiveForPower(__instance))
            return true;

        __result = 0m;
        return false;
    }
}

[HarmonyPatch(typeof(VigorPower), nameof(VigorPower.BeforeAttack))]
internal static class DisenchantedVigorBeforeAttackPatch
{
    [HarmonyPriority(Priority.First)]
    private static bool Prefix(VigorPower __instance, ref Task __result)
    {
        if (!ThingsDisenchantedPower.IsActiveForPower(__instance))
            return true;

        __result = Task.CompletedTask;
        return false;
    }
}

[HarmonyPatch(typeof(DexterityPower), nameof(DexterityPower.ModifyBlockAdditive))]
internal static class DisenchantedDexterityBlockPatch
{
    [HarmonyPriority(Priority.First)]
    private static bool Prefix(DexterityPower __instance, ref decimal __result)
    {
        if (!ThingsDisenchantedPower.IsActiveForPower(__instance))
            return true;

        __result = 0m;
        return false;
    }
}

[HarmonyPatch(typeof(VulnerablePower), nameof(VulnerablePower.ModifyDamageMultiplicative))]
internal static class DisenchantedVulnerableDamagePatch
{
    [HarmonyPriority(Priority.First)]
    private static bool Prefix(VulnerablePower __instance, ref decimal __result)
    {
        if (!ThingsDisenchantedPower.IsActiveForPower(__instance))
            return true;

        __result = 1m;
        return false;
    }
}

[HarmonyPatch(typeof(WeakPower), nameof(WeakPower.ModifyDamageMultiplicative))]
internal static class DisenchantedWeakDamagePatch
{
    [HarmonyPriority(Priority.First)]
    private static bool Prefix(WeakPower __instance, ref decimal __result)
    {
        if (!ThingsDisenchantedPower.IsActiveForPower(__instance))
            return true;

        __result = 1m;
        return false;
    }
}

[HarmonyPatch(typeof(FrailPower), nameof(FrailPower.ModifyBlockMultiplicative))]
internal static class DisenchantedFrailBlockPatch
{
    [HarmonyPriority(Priority.First)]
    private static bool Prefix(FrailPower __instance, ref decimal __result)
    {
        if (!ThingsDisenchantedPower.IsActiveForPower(__instance))
            return true;

        __result = 1m;
        return false;
    }
}

[HarmonyPatch(typeof(FocusPower), nameof(FocusPower.ModifyOrbValue))]
internal static class DisenchantedFocusOrbPatch
{
    [HarmonyPriority(Priority.First)]
    private static bool Prefix(FocusPower __instance, decimal value, ref decimal __result)
    {
        if (!ThingsDisenchantedPower.IsActiveForPower(__instance))
            return true;

        __result = value;
        return false;
    }
}
