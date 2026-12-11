using System.Threading.Tasks;
using HarmonyLib;
using MegaCrit.Sts2.Core.Combat;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.Models;
using STS2_Things.Cards;

namespace STS2_Things.Hooks;

/// <summary>
/// Preserves self-exhausting turn-end status cards (<see cref="ThingsSunstrokeCard"/> and
/// <see cref="ThingsTidalDrenchCard"/>) without adding <see cref="CardKeyword.Ethereal"/> to their
/// canonical keywords or card text. Vanilla <see cref="CombatManager"/> moves every non-Ethereal
/// turn-end card into Discard after <see cref="CardModel.OnTurnEndInHandWrapper"/> completes, which
/// would pull cards that called <see cref="CardCmd.Exhaust"/> back out of <see cref="PileType.Exhaust"/>.
/// </summary>
[HarmonyPatch(
    typeof(CombatManager),
    "ResolveTurnEndCardEffects",
    typeof(CardModel),
    typeof(PlayerChoiceContext),
    typeof(Task))]
internal static class TurnEndExhaustCardPatch
{
    [HarmonyPrefix]
    private static bool Prefix(
        CardModel card,
        PlayerChoiceContext choiceContext,
        Task waitTask,
        ref Task<CardPileAddResult?> __result)
    {
        if (card is not (ThingsSunstrokeCard or ThingsTidalDrenchCard))
            return true;

        __result = ResolveSelfExhaustingTurnEndCardAsync(card, choiceContext, waitTask);
        return false;
    }

    private static async Task<CardPileAddResult?> ResolveSelfExhaustingTurnEndCardAsync(
        CardModel card,
        PlayerChoiceContext choiceContext,
        Task waitTask)
    {
        await waitTask;
#if STS2_V115_0
        if (card.HasBeenRemovedFromState)
            return null;

        await CardPileCmd.Add(card, PileType.Play);
#endif
        await card.OnTurnEndInHandWrapper(choiceContext);

        // CardCmd.Exhaust (invoked inside OnTurnEndInHand with skipVisuals: false) has already moved
        // the card into PileType.Exhaust and awaited its transition tween. Returning null causes
        // TweenTurnEndCardToResultPile to skip the follow-up tween cleanly in both v0.115.0 and v0.111.1.
        if (card.HasBeenRemovedFromState || card.Pile?.Type == PileType.Exhaust)
            return null;

        if (card.Keywords.Contains(CardKeyword.Ethereal))
            return await CardCmd.Exhaust(choiceContext, card, causedByEthereal: true, skipVisuals: true);

        return await CardPileCmd.Add(
            card,
            PileType.Discard.GetPile(card.Owner),
            CardPilePosition.Bottom,
            null,
            skipVisuals: true);
    }
}
