using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Godot;
using MegaCrit.Sts2.Core.Combat;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.Entities.Creatures;
using MegaCrit.Sts2.Core.Entities.Potions;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.Localization.DynamicVars;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Nodes.Rooms;
using STS2_Things.Core.Models;

namespace STS2_Things.Potions;

/// <summary>
/// Common Defect class potion: Trigger the passive ability of all your Orbs twice.
/// </summary>
public sealed class ThingsSupercoolant : ThingsPotionModel
{
    private static readonly Color SplashTint = new("56e4ff");

    public override PotionRarity Rarity => PotionRarity.Common;

    public override PotionUsage Usage => PotionUsage.CombatOnly;

    public override TargetType TargetType => TargetType.AnyPlayer;

    protected override IEnumerable<DynamicVar> CanonicalVars =>
    [
        new RepeatVar(2),
    ];

    protected override async Task OnUse(PlayerChoiceContext choiceContext, Creature? target)
    {
        AssertValidForTargetedPotion(target);
        if (target.Player is not { } targetPlayer || targetPlayer.PlayerCombatState is not { } combatState)
            return;

        NCombatRoom.Instance?.PlaySplashVfx(target, SplashTint);
        List<OrbModel> orbs = combatState.OrbQueue.Orbs.ToList();
        if (orbs.Count == 0)
            return;

        int repeats = DynamicVars.Repeat.IntValue;
        for (int pass = 0; pass < repeats; pass++)
        {
            foreach (OrbModel orb in orbs)
            {
                if (CombatManager.Instance.IsOverOrEnding || !target.IsAlive)
                    return;
                if (!combatState.OrbQueue.Orbs.Contains(orb))
                    continue;

                await OrbCmd.Passive(choiceContext, orb, null, countAffectedByHooks: true);
                await Cmd.CustomScaledWait(0.08f, 0.16f);
            }
        }
    }
}
