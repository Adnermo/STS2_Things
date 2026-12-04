using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.Entities.Players;
using MegaCrit.Sts2.Core.Entities.Powers;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.Models;
using STS2_Things.Core.Models;

namespace STS2_Things.Powers;

/// <summary>
/// 活字勘误 (Living Errata) — Power stamp buff for 「手订残卷」 (<see cref="Cards.ThingsBoundFolio"/>).
/// At the start of each player turn (after drawing), upgrades <see cref="PowerModel.Amount"/>
/// random upgradable card(s) in Hand for the rest of combat.
/// </summary>
public sealed class ThingsLivingErrataPower : ThingsPowerModel
{
    public override PowerType Type => PowerType.Buff;
    public override PowerStackType StackType => PowerStackType.Counter;
    public override bool ShouldScaleInMultiplayer => false;

    public override Task AfterPlayerTurnStart(PlayerChoiceContext choiceContext, Player player)
    {
        if (player != Owner.Player || !Owner.IsAlive || Amount <= 0)
            return Task.CompletedTask;

        List<CardModel> candidates = PileType.Hand
            .GetPile(player)
            .Cards
            .Where(static card => card.IsUpgradable)
            .ToList();
        if (candidates.Count == 0)
            return Task.CompletedTask;

        bool upgradedAny = false;
        for (int i = 0; i < Amount && candidates.Count > 0; i++)
        {
            CardModel picked = player.RunState.Rng.CombatCardSelection.NextItem(candidates)!;
            candidates.Remove(picked);
            CardCmd.Upgrade(picked);
            upgradedAny = true;
        }

        if (upgradedAny)
            Flash();

        return Task.CompletedTask;
    }
}
