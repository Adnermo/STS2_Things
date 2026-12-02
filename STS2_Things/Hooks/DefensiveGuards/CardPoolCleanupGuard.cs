using Godot;
using HarmonyLib;
using MegaCrit.Sts2.Core.Nodes.Cards;
using STS2_Things.Config;
using STS2_Things.Platform;

namespace STS2_Things.Hooks.DefensiveGuards;

/// <summary>
/// Clears <c>_ancientPortrait</c>, <c>_enchantmentIcon</c>, and lingering transient VFX children in
/// <see cref="NCard.OverlayContainer"/> when an <see cref="NCard"/> returns to the node pool so
/// disposed textures or transient visuals can never leak onto pooled cards.
/// </summary>
internal static class CardPoolCleanupGuard
{
    [HarmonyPatch(typeof(NCard), nameof(NCard.OnFreedToPool))]
    private static class ClearPooledCardExtraTexturesPatch
    {
        private static void Postfix(NCard __instance)
        {
            if (!GodotObject.IsInstanceValid(__instance))
                return;

            CleanupTransientOverlays(__instance);

            if (!ThingsModConfig.IsEnabled(ThingsModConfig.FeatureDefensiveEngineGuardsEnabled))
                return;

            EngineAccess.ClearPooledCardExtraTextures(__instance);
        }

        private static void CleanupTransientOverlays(NCard card)
        {
            // Vanilla OnFreedToPool already called _cardOverlay?.QueueFreeSafely() and cleared _cardOverlay.
            // Any remaining non-queued child in OverlayContainer is a lingering transient VFX node.
            if (card.OverlayContainer is { } overlayContainer && GodotObject.IsInstanceValid(overlayContainer))
            {
                for (int i = overlayContainer.GetChildCount() - 1; i >= 0; i--)
                {
                    Node child = overlayContainer.GetChild(i);
                    if (!GodotObject.IsInstanceValid(child) || child.IsQueuedForDeletion())
                        continue;

                    overlayContainer.RemoveChild(child);
                    child.QueueFree();
                }
            }
        }
    }
}
