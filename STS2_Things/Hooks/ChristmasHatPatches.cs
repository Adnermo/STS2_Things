using System;
using HarmonyLib;
using MegaCrit.Sts2.Core.Logging;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Nodes.Combat;
using STS2_Things.Core.Models;
using STS2_Things.Visuals;

namespace STS2_Things.Hooks;

/// <summary>
/// Automatically mounts seasonal STS2 matte-gouache Santa hats (Dec 25 – Dec 26) onto every pooled
/// <c>STS2_Things</c> creature visual as soon as it is instantiated (covering Combat and Bestiary alike).
/// Strictly client-side visual ornament: zero gameplay, save, RNG, or multiplayer state changes.
/// </summary>
[HarmonyPatch(typeof(MonsterModel), nameof(MonsterModel.CreateVisuals))]
internal static class ChristmasHatCreateVisualsPatch
{
    private static void Postfix(MonsterModel __instance, NCreatureVisuals? __result)
    {
        if (__result == null || __instance is not ThingsMonsterModel)
            return;

        if (!ThingsChristmasHatCatalog.IsSeasonActive())
            return;

        try
        {
            ThingsChristmasHatCatalog.AttachToCreatureVisuals(__instance, __result);
        }
        catch (Exception ex)
        {
            Log.Warn($"STS2_Things: Failed to attach seasonal Santa hat to {__instance.Id.Entry}: {ex.Message}");
        }
    }
}
