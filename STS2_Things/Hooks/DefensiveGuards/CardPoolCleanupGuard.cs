using Godot;
using HarmonyLib;
using MegaCrit.Sts2.Core.Nodes.Cards;
using STS2_Things.Config;
using STS2_Things.Platform;
using STS2_Things.Visuals;

namespace STS2_Things.Hooks.DefensiveGuards;

/// <summary>
/// Clears <c>_ancientPortrait</c>, <c>_enchantmentIcon</c>, lingering transient VFX children in
/// <see cref="NCard.OverlayContainer"/>, and <see cref="NScribbleSlashLayer"/> state when an
/// <see cref="NCard"/> returns to the node pool so disposed textures or transient visuals can never
/// leak onto pooled cards.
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

            NMeltingCardOverlay.EnsureUnwrapped(__instance);
            CleanupTransientOverlaysAndSlashes(__instance);
            EngineAccess.ResetPooledCardVisualModulates(__instance);

            if (!ThingsModConfig.IsEnabled(ThingsModConfig.FeatureDefensiveEngineGuardsEnabled))
                return;

            EngineAccess.ClearPooledCardExtraTextures(__instance);
        }

        private static void CleanupTransientOverlaysAndSlashes(NCard card)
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

            Control? body = card.Body != null && GodotObject.IsInstanceValid(card.Body)
                ? card.Body
                : (card.IsNodeReady() ? card.GetNodeOrNull<Control>("%CardContainer") : null);
            if (body != null && GodotObject.IsInstanceValid(body))
            {
                for (int i = body.GetChildCount() - 1; i >= 0; i--)
                {
                    Node child = body.GetChild(i);
                    if (!GodotObject.IsInstanceValid(child) || child.IsQueuedForDeletion())
                        continue;
                    if (!child.HasMeta(NCollagedCardOverlay.ForegroundHostMetaKey))
                        continue;

                    body.RemoveChild(child);
                    child.QueueFree();
                }
            }

            if (card.IsNodeReady() &&
                card.GetNodeOrNull<Node>("%DescriptionLabel")
                    ?.GetNodeOrNull<NScribbleSlashLayer>(NScribbleSlashLayer.NodeName) is { } slashLayer &&
                GodotObject.IsInstanceValid(slashLayer))
            {
                slashLayer.ClearSlashes();
            }
        }
    }
}
