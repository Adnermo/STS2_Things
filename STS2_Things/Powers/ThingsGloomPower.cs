using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using MegaCrit.Sts2.Core.Combat;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.Entities.Creatures;
using MegaCrit.Sts2.Core.Entities.Players;
using MegaCrit.Sts2.Core.Entities.Powers;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Nodes.Rooms;
using MegaCrit.Sts2.Core.Random;
using MegaCrit.Sts2.Core.TestSupport;
using STS2_Things.Core.Models;
using STS2_Things.Monsters;
using STS2_Things.Platform;

namespace STS2_Things.Powers;

/// <summary>
/// 晦暗 (Gloom) — Escalating darkness debuff inflicted by 巡夜熄灯吏 (Lantern Snuffer).
/// At the start of the affected player's next turn after drawing (<see cref="AfterPlayerTurnStartLate"/>),
/// deterministically selects up to <see cref="PowerModel.Amount"/> distinct playable-cost cards in Hand
/// (skipping X-cost and unplayable negative-cost cards), raises their Energy cost by +1 this turn via
/// <see cref="CardEnergyCost.AddThisTurn"/>, and then removes itself cleanly.
/// Purged immediately before draw on Sunrise or when all Lantern Snuffers are defeated.
/// </summary>
public sealed class ThingsGloomPower : ThingsPowerModel
{
    public override PowerType Type => PowerType.Debuff;

    public override PowerStackType StackType => PowerStackType.Counter;

    public override bool ShouldScaleInMultiplayer => false;

    public override async Task AfterPlayerTurnStartLate(PlayerChoiceContext choiceContext, Player player)
    {
        if (player.Creature != Owner || Amount <= 0 || CombatManager.Instance.IsOverOrEnding || Owner.IsDead)
            return;

        int taxCount = Amount;
        List<CardModel> candidates = PileType.Hand.GetPile(player).Cards
            .Where(static card => !card.EnergyCost.CostsX && card.EnergyCost.Canonical >= 0 && !card.Keywords.Contains(CardKeyword.Unplayable))
            .ToList();

        List<CardModel> chosen = PickRandomCards(
            candidates,
            taxCount,
            player.RunState.Rng.CombatCardSelection);

        if (chosen.Count > 0)
        {
            Flash();
            bool playCardUiFeedback = TestMode.IsOff && CombatState.IsLiveCombat() && NCombatRoom.Instance != null;
            foreach (CardModel card in chosen)
            {
                card.EnergyCost.AddThisTurn(1);
                card.InvokeEnergyCostChanged();
                if (playCardUiFeedback)
                {
                    Sts2VersionSeam.PlayCardCostFeedback(card);
                }
            }
        }

        if (Owner.Powers.Contains(this))
        {
            await PowerCmd.Remove(this);
        }
    }

    protected override async Task OnCreatureDeathAsync(
        PlayerChoiceContext choiceContext,
        Creature creature,
        CardModel? source,
        bool wasRemovalPrevented,
        float deathAnimLength)
    {
        if (wasRemovalPrevented || creature == Owner || CombatState is not { } combatState)
            return;

        bool combatHeldOpen = combatState.Enemies.Any(e => e.Powers.Any(p => p.ShouldStopCombatFromEnding()));
        bool combatEnding = CombatManager.Instance.IsOverOrEnding ||
            (!combatHeldOpen && !combatState.Enemies.Any(e => e.IsAlive && e != creature));

        bool lastSnufferDied = creature.Monster is ThingsLanternSnuffer &&
            !combatState.Enemies.Any(e => e.IsAlive && e != creature && e.Monster is ThingsLanternSnuffer);

        if ((combatEnding || lastSnufferDied) && Owner.Powers.Contains(this))
        {
            await PowerCmd.Remove(this);
        }
    }

    private static List<CardModel> PickRandomCards(List<CardModel> pool, int count, Rng rng)
    {
        if (count <= 0 || pool.Count <= count)
            return pool;

        List<CardModel> working = [.. pool];
        List<CardModel> chosen = new(count);
        for (int i = 0; i < count && working.Count > 0; i++)
        {
            int idx = rng.NextInt(working.Count);
            chosen.Add(working[idx]);
            working.RemoveAt(idx);
        }

        return chosen;
    }
}
