using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using MegaCrit.Sts2.Core.Combat;
using MegaCrit.Sts2.Core.Context;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.Entities.Players;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.TestSupport;
using STS2_Things.Afflictions;
using STS2_Things.Visuals;

namespace STS2_Things.Powers;

/// <summary>
/// Shared targeting, local-player display lookup, and deterministic hand-affliction helpers
/// for the “日与月” ("Sun and Moon") Boss permanent card-play cadence powers.
/// </summary>
internal static class ThingsCelestialCadenceHelper
{
    /// <summary>
    /// Resolves the player whose cadence counter should be displayed on the Boss's power badge and tooltip.
    /// Uses <see cref="LocalContext.GetMe(IEnumerable{Player})"/> instead of
    /// <see cref="LocalContext.GetMe(ICombatState)"/> because the latter throws
    /// <see cref="System.InvalidOperationException"/> in both v111.1 and v114.0 when
    /// <see cref="LocalContext.NetId"/> is populated but absent from <paramref name="combatState"/>
    /// (e.g. <see cref="NullCombatState"/>, bestiary previews, or isolated probes).
    /// </summary>
    internal static Player? ResolveDisplayPlayer(ICombatState? combatState)
    {
        if (combatState == null)
            return null;

        IReadOnlyList<Player> players = combatState.Players;
        if (players.Count == 0)
            return null;

        return LocalContext.GetMe(players)
            ?? players.FirstOrDefault(static p => p.Creature.IsAlive)
            ?? players[0];
    }

    internal static bool IsLikelyPlayable(CardModel card) =>
        card.Type is not (CardType.Curse or CardType.Status) &&
        !card.Keywords.Contains(CardKeyword.Unplayable);

    internal static async Task<bool> TryFreezeRandomHandCardAsync(
        PlayerChoiceContext choiceContext,
        Player actor,
        CardPlay cardPlay,
        int thawPlays)
    {
        if (!actor.Creature.IsAlive ||
            CombatManager.Instance.IsOverOrEnding ||
            actor.PlayerCombatState is not { } pcs)
        {
            return false;
        }

        IReadOnlyList<CardModel> handCards = pcs.Hand.Cards;
        AfflictionModel frozenModel = ModelDb.Affliction<ThingsFrozen>();
        List<CardModel> candidates = [];
        int unfrozenPlayableCount = 0;

        foreach (CardModel card in handCards)
        {
            if (ReferenceEquals(card, cardPlay.Card))
                continue;

            if (card.Affliction is not ThingsFrozen && IsLikelyPlayable(card))
                unfrozenPlayableCount++;

            if (card.Affliction == null && frozenModel.CanAfflict(card))
                candidates.Add(card);
        }

        // Anti-softlock safeguard: never freeze the player's last unfrozen likely-playable card in Hand.
        if (unfrozenPlayableCount == 1)
            candidates.RemoveAll(IsLikelyPlayable);

        if (candidates.Count == 0)
            return false;

        int idx = actor.RunState.Rng.CombatCardSelection.NextInt(candidates.Count);
        CardModel chosen = candidates[idx];
        bool applied = await ThingsLunarFrostPower.FreezeCardNowAsync(
            choiceContext,
            actor.Creature,
            chosen,
            cardPlay.Card,
            thawPlays,
            cardPlay);

        if (applied && TestMode.IsOff && actor.Creature.CombatState?.IsLiveCombat() == true)
            NSunAndMoonCelestialVfx.SpawnFrostWindToCards([chosen]);

        return applied;
    }

    internal static async Task<bool> TryIgniteRandomHandCardAsync(
        PlayerChoiceContext choiceContext,
        Player actor,
        CardPlay cardPlay,
        int emberPlays)
    {
        if (!actor.Creature.IsAlive ||
            CombatManager.Instance.IsOverOrEnding ||
            actor.PlayerCombatState is not { } pcs)
        {
            return false;
        }

        AfflictionModel aflameModel = ModelDb.Affliction<ThingsAflame>();
        List<CardModel> candidates = [];

        foreach (CardModel card in pcs.Hand.Cards)
        {
            if (!ReferenceEquals(card, cardPlay.Card) &&
                card.Affliction == null &&
                aflameModel.CanAfflict(card))
            {
                candidates.Add(card);
            }
        }

        if (candidates.Count == 0)
            return false;

        int idx = actor.RunState.Rng.CombatCardSelection.NextInt(candidates.Count);
        CardModel chosen = candidates[idx];
        return await ThingsSolarScorchPower.IgniteCardNowAsync(
            choiceContext,
            actor.Creature,
            chosen,
            cardPlay.Card,
            emberPlays,
            cardPlay);
    }
}
