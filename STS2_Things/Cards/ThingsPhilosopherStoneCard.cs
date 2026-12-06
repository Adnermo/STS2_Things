using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using MegaCrit.Sts2.Core.Combat;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.Entities.Players;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.Localization.DynamicVars;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Models.CardPools;
using STS2_Things.Core.Models;

namespace STS2_Things.Cards;

/// <summary>
/// Event Skill card granted by 「贤者之石 / The Philosopher's Stone」 (<see cref="Events.ThingsPhilosopherStoneEvent"/>).
/// Unplayable and cannot be upgraded. During combat, as long as this card remains in your active
/// combat piles (Draw, Hand, or Discard — NOT Exhausted or Removed), every 2 player turns
/// (Turn 2, 4, 6, ...) it upgrades 1 random other upgradable card in your active combat piles
/// for the rest of combat.
/// </summary>
public sealed class ThingsPhilosopherStoneCard : ThingsCardModel
{
    public const int TurnInterval = 2;
    public const int UpgradeCount = 1;

    private ICombatState? _lastCombat;
    private int _lastTriggeredTurn = -1;

    public ThingsPhilosopherStoneCard()
        : base(-1, CardType.Skill, CardRarity.Event, TargetType.None, shouldShowInCardLibrary: true)
    {
    }

    public override int MaxUpgradeLevel => 0;

    public override CardPoolModel Pool => ModelDb.CardPool<EventCardPool>();

    public override IEnumerable<CardKeyword> CanonicalKeywords => [CardKeyword.Unplayable];

    protected override IEnumerable<DynamicVar> CanonicalVars =>
    [
        new IntVar("Turns", TurnInterval),
        new CardsVar(UpgradeCount),
    ];

    protected override void AfterCloned()
    {
        base.AfterCloned();
        _lastCombat = null;
        _lastTriggeredTurn = -1;
    }

    public bool IsInActiveCombatPile =>
        Pile?.Type is PileType.Draw or PileType.Hand or PileType.Discard;

    public override Task AfterPlayerTurnStart(PlayerChoiceContext choiceContext, Player player)
    {
        if (player != Owner || Owner.Creature.IsDead || !IsInActiveCombatPile)
            return Task.CompletedTask;

        PlayerCombatState? pcs = player.PlayerCombatState;
        ICombatState? combat = player.Creature.CombatState;
        if (pcs == null || combat == null || CombatManager.Instance.IsOverOrEnding)
            return Task.CompletedTask;

        int turn = pcs.TurnNumber;
        if (turn <= 0 || turn % TurnInterval != 0)
            return Task.CompletedTask;

        if (ReferenceEquals(combat, _lastCombat) && _lastTriggeredTurn == turn)
            return Task.CompletedTask;

        _lastCombat = combat;
        _lastTriggeredTurn = turn;

        List<CardModel> candidates = GetActiveCombatCards(player)
            .Where(c => c != this && c.IsUpgradable)
            .ToList();
        if (candidates.Count == 0)
            return Task.CompletedTask;

        CardModel? picked = player.RunState.Rng.CombatCardSelection.NextItem(candidates);
        if (picked != null)
            CardCmd.Upgrade(picked);

        return Task.CompletedTask;
    }

    private static IEnumerable<CardModel> GetActiveCombatCards(Player player)
    {
        foreach (CardModel c in PileType.Draw.GetPile(player).Cards)
            yield return c;
        foreach (CardModel c in PileType.Hand.GetPile(player).Cards)
            yield return c;
        foreach (CardModel c in PileType.Discard.GetPile(player).Cards)
            yield return c;
    }
}
