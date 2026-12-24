using MegaCrit.Sts2.Core.CardSelection;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.Entities.Gold;
using MegaCrit.Sts2.Core.Entities.Players;
using MegaCrit.Sts2.Core.Events;
using MegaCrit.Sts2.Core.Extensions;
using MegaCrit.Sts2.Core.HoverTips;
using MegaCrit.Sts2.Core.Localization;
using MegaCrit.Sts2.Core.Localization.DynamicVars;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Models.CardPools;
using MegaCrit.Sts2.Core.Nodes.CommonUi;
using MegaCrit.Sts2.Core.Runs;
using STS2_Things.Core.Models;
using STS2_Things.Relics;

namespace STS2_Things.Events;

/// <summary>A per-player deposit and upgraded colorless coat transform.</summary>
public sealed class ThingsShadowCloakroom : ThingsEventModel
{
    public const int DepositCost = 25;
    public const int SwapCost = 60;
    private bool _settling;

    protected override void AfterCloned()
    {
        base.AfterCloned();
        _settling = false;
    }

    protected override IEnumerable<DynamicVar> CanonicalVars =>
        [new GoldVar(DepositCost), new GoldVar("SwapGold", SwapCost), new CardsVar(1)];

    public override IEnumerable<LocString> GameInfoOptions =>
        DepthsEventDefaults.DescribeOptions(this, "DEPOSIT", "SWAP_COAT");

    private static bool CanDeposit(CardModel card) => card.IsRemovable && card.IsUpgradable &&
        card.Type is CardType.Attack or CardType.Skill or CardType.Power;

    private static bool HasEligibleCard(Player player) =>
        player.Deck.Cards.Count > 1 && player.Deck.Cards.Any(CanDeposit);

    private static List<CardModel> GetColorlessTransformPool(Player player, CardModel original)
    {
        List<CardModel> pool = ModelDb.CardPool<ColorlessCardPool>()
            .GetUnlockedCards(player.UnlockState, player.RunState.CardMultiplayerConstraint)
            .Where(candidate => candidate.Rarity is CardRarity.Common or CardRarity.Uncommon or CardRarity.Rare
                                && candidate.CanBeGeneratedByModifiers
                                && candidate.Id != original.Id)
            .OrderBy(static c => c.Id.Entry, StringComparer.Ordinal)
            .ToList();
        if (pool.Count == 0)
        {
            pool = ModelDb.CardPool<ColorlessCardPool>()
                .GetUnlockedCards(player.UnlockState, player.RunState.CardMultiplayerConstraint)
                .Where(candidate => candidate.Rarity != CardRarity.Token && candidate.Id != original.Id)
                .OrderBy(static c => c.Id.Entry, StringComparer.Ordinal)
                .ToList();
        }
        return pool;
    }

    private static bool CanSwap(Player player, CardModel card) =>
        card.Type != CardType.Quest && card.IsTransformable && GetColorlessTransformPool(player, card).Count > 0;

    private static bool HasSwappableCard(Player player) =>
        player.Deck.Cards.Any(card => CanSwap(player, card));

    private static bool CanDepositForPlayer(Player player) =>
        player.GetRelic<ThingsShadowClaimTicket>() == null
        && HasEligibleCard(player)
        && player.Gold >= DepositCost;

    private static bool CanSwapForPlayer(Player player) =>
        HasSwappableCard(player)
        && player.Gold >= SwapCost;

    public override bool IsAllowed(IRunState runState) =>
        runState.Players.Any(player =>
            !player.Creature.IsDead
            && player.GetRelic<ThingsShadowClaimTicket>() == null
            && (CanDepositForPlayer(player) || CanSwapForPlayer(player)));

    protected override IReadOnlyList<EventOption> GenerateInitialOptions()
    {
        string depositKey = EventOwner.GetRelic<ThingsShadowClaimTicket>() != null ? "ALREADY_STORED" :
            !HasEligibleCard(EventOwner) ? "NO_CARD" :
            EventOwner.Gold < DepositCost ? "NO_GOLD" : "DEPOSIT";
        string swapKey = !HasSwappableCard(EventOwner) ? "SWAP_NO_CARD" :
            EventOwner.Gold < SwapCost ? "SWAP_NO_GOLD" : "SWAP_COAT";
        List<EventOption> options =
        [
            new EventOption(this, depositKey == "DEPOSIT" ? Deposit : null, InitialOptionKey(depositKey),
                ModelDb.Relic<ThingsShadowClaimTicket>().HoverTips),
            new EventOption(this, swapKey == "SWAP_COAT" ? SwapCoat : null, InitialOptionKey(swapKey),
                HoverTipFactory.Static(StaticHoverTip.Transform)),
        ];
        if (depositKey != "DEPOSIT" && swapKey != "SWAP_COAT")
            options.Add(new EventOption(this, Leave, InitialOptionKey("LEAVE")));
        return options;
    }

    private async Task Deposit()
    {
        if (IsFinished || _settling) return;
        _settling = true;
        Player player = EventOwner;
        var selected = (await CardSelectCmd.FromDeckForRemoval(player,
            new CardSelectorPrefs(L10NLookup("THINGS_SHADOW_CLOAKROOM.selectionPrompt"), 1)
                { Cancelable = true, RequireManualConfirmation = true },
            CanDeposit)).FirstOrDefault();

        // Revalidate after the synchronized selection; nothing is charged on cancel.
        if (selected == null || player.Creature.IsDead || !HasEligibleCard(player) ||
            !player.Deck.Cards.Contains(selected) || !CanDeposit(selected) ||
            player.Gold < DepositCost || player.GetRelic<ThingsShadowClaimTicket>() != null)
        {
            _settling = false;
            if (player.Creature.IsDead) Finish("ABORTED");
            else SetEventState(InitialDescription, GenerateInitialOptions());
            return;
        }

        var ticket = (ThingsShadowClaimTicket)ModelDb.Relic<ThingsShadowClaimTicket>().ToMutable();
        ticket.Store(selected, player.RunState.CurrentActIndex);
        await RelicCmd.Obtain(ticket, player);
        await CardPileCmd.RemoveFromDeck(selected);
        await PlayerCmd.LoseGold(DepositCost, player, GoldLossType.Spent);
        Finish("DEPOSITED");
    }

    private async Task SwapCoat()
    {
        if (IsFinished || _settling) return;
        _settling = true;
        Player player = EventOwner;
        var selected = (await CardSelectCmd.FromDeckForTransformation(player,
            new CardSelectorPrefs(L10NLookup("THINGS_SHADOW_CLOAKROOM.swapPrompt"), 1)
                { Cancelable = true, RequireManualConfirmation = true }))
            .FirstOrDefault();

        if (selected == null || player.Creature.IsDead || !HasSwappableCard(player) ||
            !player.Deck.Cards.Contains(selected) || !CanSwap(player, selected) || player.Gold < SwapCost)
        {
            _settling = false;
            if (player.Creature.IsDead) Finish("ABORTED");
            else SetEventState(InitialDescription, GenerateInitialOptions());
            return;
        }

        List<CardModel> pool = GetColorlessTransformPool(player, selected);
        CardModel? canonical = pool.Count > 0 ? Rng.NextItem(pool) : null;
        if (canonical == null)
        {
            _settling = false;
            SetEventState(InitialDescription, GenerateInitialOptions());
            return;
        }

        CardModel replacement = (selected.CardScope ?? player.RunState).CreateCard(canonical, player);
        if (replacement.IsUpgradable) CardCmd.Upgrade(replacement, CardPreviewStyle.None);
        await CardCmd.Transform(selected, replacement, CardPreviewStyle.EventLayout);
        await PlayerCmd.LoseGold(SwapCost, player, GoldLossType.Spent);
        Finish("SWAP_COAT");
    }

    private Task Leave()
    {
        if (IsFinished || _settling) return Task.CompletedTask;
        _settling = true;
        Finish("LEAVE");
        return Task.CompletedTask;
    }

    private void Finish(string page)
    {
        if (!IsFinished) SetEventFinished(L10NLookup($"THINGS_SHADOW_CLOAKROOM.pages.{page}.description"));
    }
}
