using Godot;
using HarmonyLib;
using MegaCrit.Sts2.addons.mega_text;
using MegaCrit.Sts2.Core.Helpers;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Nodes.Combat;
using STS2_Things.Powers;

namespace STS2_Things.Hooks;

/// <summary>
/// Renders <see cref="IThingsCustomBadgeTextPower.CustomBadgeText"/> inside <see cref="NPower"/>'s
/// native amount label without altering any other power's display.
/// </summary>
[HarmonyPatch(typeof(NPower), "RefreshAmount")]
internal static class ThingsCustomPowerBadgePatch
{
    [HarmonyPostfix]
    private static void Postfix(PowerModel? ____model, MegaLabel? ____amountLabel)
    {
        if (____model is not IThingsCustomBadgeTextPower custom ||
            ____amountLabel == null ||
            !GodotObject.IsInstanceValid(____amountLabel))
        {
            return;
        }

        ____amountLabel.AddThemeColorOverride(ThemeConstants.Label.FontColor, ____model.AmountLabelColor);
        ____amountLabel.SetTextAutoSize(custom.CustomBadgeText);
    }
}
