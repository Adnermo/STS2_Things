using System.Collections.Generic;
using System.Threading.Tasks;
using Godot;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.Localization.DynamicVars;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Models.CardPools;
using STS2_Things.Core.Models;

namespace STS2_Things.Cards;

/// <summary>
/// 杂票 (Scrap Ticket) — 1-cost Exhaustible Status card stuffed into the player's hand
/// by <see cref="Monsters.ThingsTicketInspector"/> when fare-evasion combat breaks out.
/// If left unplayed in hand at the end of the turn, deducts 30 Gold (clamped to current Gold).
/// </summary>
public sealed class ThingsScrapTicket : ThingsCardModel
{
    public const int GoldPenalty = 30;

    public ThingsScrapTicket()
        : base(1, CardType.Status, CardRarity.Status, TargetType.None)
    {
    }

    public override int MaxUpgradeLevel => 0;

    public override bool CanBeGeneratedInCombat => false;

    public override CardPoolModel Pool => ModelDb.CardPool<TokenCardPool>();

    protected override IEnumerable<string> ExtraRunAssetPaths => [PortraitPath];

    public override IEnumerable<CardKeyword> CanonicalKeywords => [CardKeyword.Exhaust];

    protected override IEnumerable<DynamicVar> CanonicalVars => [new GoldVar(GoldPenalty)];

    public override bool HasTurnEndInHandEffect => true;

    protected override Task OnPlay(PlayerChoiceContext choiceContext, CardPlay cardPlay)
        => Task.CompletedTask;

    protected override async Task OnTurnEndInHand(PlayerChoiceContext choiceContext)
    {
        if (Owner == null || Owner.Creature.IsDead)
            return;

        int penalty = Mathf.Min(DynamicVars.Gold.IntValue, Owner.Gold);
        if (penalty > 0)
        {
            await PlayerCmd.LoseGold(penalty, Owner);
        }
    }
}
