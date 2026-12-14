using MegaCrit.Sts2.Core.CardSelection;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.Entities.Players;
using MegaCrit.Sts2.Core.Events;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.HoverTips;
using MegaCrit.Sts2.Core.Localization;
using MegaCrit.Sts2.Core.Localization.DynamicVars;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Models.Cards;
using MegaCrit.Sts2.Core.Models.Enchantments;
using MegaCrit.Sts2.Core.Nodes.CommonUi;
using MegaCrit.Sts2.Core.Runs;
using STS2_Things.Core.Localization;
using STS2_Things.Core.Models;
using STS2_Things.Enchantments;

namespace STS2_Things.Events;

/// <summary>
/// Depths event balancing deck weight vs speed: apply Weighted (+1 cost, 2x damage/block)
/// by downgrading 1 chosen Upgraded card (or taking Clumsy if none), Slumbering Essence for 5 Max HP,
/// or upgrade a random basic/common card.
/// </summary>
public sealed class ThingsCrookedCounterweight : ThingsEventModel
{
    public const int WatchMaxHpLoss = 5;

    private bool _settling;

    protected override void AfterCloned()
    {
        base.AfterCloned();
        _settling = false;
    }

    protected override IEnumerable<DynamicVar> CanonicalVars =>
    [
        new MaxHpVar(WatchMaxHpLoss),
        new LocalizedStringVar("Curse", static _ => new LocString("cards", "CLUMSY.title").GetFormattedText()),
    ];

    public override bool IsAllowed(IRunState runState) =>
        runState.Players.Any(player =>
            !player.Creature.IsDead
            && (player.Deck.Cards.Any(CanEnchant<ThingsWeighted>)
                || (player.Creature.MaxHp > WatchMaxHpLoss && player.Deck.Cards.Any(CanEnchant<SlumberingEssence>))));

    public override IEnumerable<LocString> GameInfoOptions =>
        DepthsEventDefaults.DescribeOptions(this, "WEIGHT", "WATCH", "SHIM_UPGRADE");

    public override IEnumerable<string> GetAssetPaths(IRunState runState) =>
        base.GetAssetPaths(runState)
            .Concat([ModelDb.Enchantment<ThingsWeighted>().IconPath, ModelDb.Enchantment<SlumberingEssence>().IconPath])
            .Distinct();

    private static bool CanEnchant<TEnchantment>(CardModel? card) where TEnchantment : EnchantmentModel =>
        card != null && ModelDb.Enchantment<TEnchantment>().CanEnchant(card);

    private static List<CardModel> GetShimCandidates(Player player) =>
        player.Deck.Cards
            .Where(card => card.IsUpgradable && card.Rarity is CardRarity.Basic or CardRarity.Common)
            .ToList();

    protected override IReadOnlyList<EventOption> GenerateInitialOptions()
    {
        bool canWeight = EventOwner.Deck.Cards.Any(CanEnchant<ThingsWeighted>);
        bool hasUpgraded = EventOwner.Deck.Cards.Any(static card => card.IsUpgraded);
        EventOption weightOption = (!canWeight, hasUpgraded) switch
        {
            (true, _) => new EventOption(
                this,
                null,
                InitialOptionKey("WEIGHT_NO_CARD"),
                HoverTipFactory.FromEnchantment<ThingsWeighted>()),
            (false, true) => new EventOption(
                this,
                ApplyWeightDowngrade,
                InitialOptionKey("WEIGHT"),
                HoverTipFactory.FromEnchantment<ThingsWeighted>()),
            (false, false) => new EventOption(
                this,
                ApplyWeightCurse,
                InitialOptionKey("WEIGHT_CURSE"),
                IHoverTip.RemoveDupes(
                    HoverTipFactory.FromEnchantment<ThingsWeighted>()
                        .Concat(HoverTipFactory.FromCardWithCardHoverTips<Clumsy>()))),
        };

        bool lowMaxHp = EventOwner.Creature.MaxHp <= WatchMaxHpLoss;
        bool canWatch = EventOwner.Deck.Cards.Any(CanEnchant<SlumberingEssence>);
        EventOption watchOption = (lowMaxHp, canWatch) switch
        {
            (true, _) => new EventOption(
                this,
                null,
                InitialOptionKey("WATCH_LOW_HP"),
                HoverTipFactory.FromEnchantment<SlumberingEssence>()),
            (false, false) => new EventOption(
                this,
                null,
                InitialOptionKey("WATCH_NO_CARD"),
                HoverTipFactory.FromEnchantment<SlumberingEssence>()),
            _ => new EventOption(
                this,
                ApplyWatch,
                InitialOptionKey("WATCH"),
                HoverTipFactory.FromEnchantment<SlumberingEssence>())
                .ThatDecreasesMaxHp(WatchMaxHpLoss),
        };

        bool canWatchOption = !lowMaxHp && canWatch;
        bool hasShimCard = GetShimCandidates(EventOwner).Count > 0;
        EventOption shimOption = hasShimCard
            ? new EventOption(this, ShimUpgrade, InitialOptionKey("SHIM_UPGRADE"))
            : new EventOption(this, null, InitialOptionKey("SHIM_NO_CARD"));

        List<EventOption> options = [weightOption, watchOption, shimOption];
        // Zero-softlock fallback only when all three options are locked.
        if (!canWeight && !canWatchOption && !hasShimCard)
        {
            options.Add(new EventOption(this, Leave, InitialOptionKey("LEAVE")));
        }

        return options;
    }

    private bool BeginSettlement()
    {
        if (IsFinished || _settling || EventOwner.Creature.IsDead)
            return false;
        _settling = true;
        return true;
    }

    private void CancelToInitial()
    {
        _settling = false;
        if (EventOwner.Creature.IsDead)
            Finish("ABORTED.description");
        else
            SetEventState(InitialDescription, GenerateInitialOptions());
    }

    private async Task ApplyWeightDowngrade()
    {
        if (!BeginSettlement())
            return;
        Player player = EventOwner;
        if (!player.Deck.Cards.Any(static card => card.IsUpgraded) || !player.Deck.Cards.Any(CanEnchant<ThingsWeighted>))
        {
            CancelToInitial();
            return;
        }

        CardModel? toDowngrade = (await CardSelectCmd.FromDeckGeneric(
            player,
            new CardSelectorPrefs(L10NLookup($"{Id.Entry}.downgradePrompt"), 1)
            {
                Cancelable = true,
                RequireManualConfirmation = true,
            },
            static card => card.IsUpgraded))
            .FirstOrDefault();

        if (toDowngrade == null || player.Creature.IsDead ||
            !player.Deck.Cards.Contains(toDowngrade) || !toDowngrade.IsUpgraded)
        {
            CancelToInitial();
            return;
        }

        CardModel? toEnchant = await ThingsEventHelpers.SelectCardForEnchantmentAsync<ThingsWeighted>(
            player,
            new CardSelectorPrefs(L10NLookup($"{Id.Entry}.weightPrompt"), 1)
            {
                Cancelable = true,
                RequireManualConfirmation = true,
            },
            CanEnchant<ThingsWeighted>);

        if (toEnchant == null || player.Creature.IsDead ||
            !player.Deck.Cards.Contains(toDowngrade) || !toDowngrade.IsUpgraded ||
            !player.Deck.Cards.Contains(toEnchant) || !CanEnchant<ThingsWeighted>(toEnchant))
        {
            CancelToInitial();
            return;
        }

        CardCmd.Downgrade(toDowngrade);
        if (!ReferenceEquals(toDowngrade, toEnchant))
            CardCmd.Preview(toDowngrade, 1.2f, CardPreviewStyle.EventLayout);
        CardCmd.Enchant<ThingsWeighted>(toEnchant, 1m);
        CardCmd.Preview(toEnchant, 1.4f, CardPreviewStyle.EventLayout);
        Finish("WEIGHT.description");
    }

    private async Task ApplyWeightCurse()
    {
        if (!BeginSettlement())
            return;
        Player player = EventOwner;
        if (!player.Deck.Cards.Any(CanEnchant<ThingsWeighted>))
        {
            CancelToInitial();
            return;
        }

        CardModel? selected = await ThingsEventHelpers.SelectCardForEnchantmentAsync<ThingsWeighted>(
            player,
            new CardSelectorPrefs(L10NLookup($"{Id.Entry}.weightPrompt"), 1)
            {
                Cancelable = true,
                RequireManualConfirmation = true,
            },
            CanEnchant<ThingsWeighted>);

        if (selected == null || player.Creature.IsDead ||
            !player.Deck.Cards.Contains(selected) || !CanEnchant<ThingsWeighted>(selected))
        {
            CancelToInitial();
            return;
        }

        await CardPileCmd.AddCurseToDeck<Clumsy>(player);
        CardCmd.Enchant<ThingsWeighted>(selected, 1m);
        CardCmd.Preview(selected, 1.4f, CardPreviewStyle.EventLayout);
        Finish("WEIGHT_CURSE.description");
    }

    private async Task ApplyWatch()
    {
        if (!BeginSettlement())
            return;
        Player player = EventOwner;
        if (player.Creature.MaxHp <= WatchMaxHpLoss || !player.Deck.Cards.Any(CanEnchant<SlumberingEssence>))
        {
            CancelToInitial();
            return;
        }

        CardModel? selected = await ThingsEventHelpers.SelectCardForEnchantmentAsync<SlumberingEssence>(
            player,
            new CardSelectorPrefs(L10NLookup($"{Id.Entry}.watchPrompt"), 1)
            {
                Cancelable = true,
                RequireManualConfirmation = true,
            },
            CanEnchant<SlumberingEssence>);

        if (selected == null || player.Creature.IsDead || player.Creature.MaxHp <= WatchMaxHpLoss ||
            !player.Deck.Cards.Contains(selected) || !CanEnchant<SlumberingEssence>(selected))
        {
            CancelToInitial();
            return;
        }

        await LoseEventOwnerMaxHpAsync(new ThrowingPlayerChoiceContext(), WatchMaxHpLoss);
        if (player.Creature.IsDead)
        {
            Finish("WATCH.loss");
            return;
        }

        CardCmd.Enchant<SlumberingEssence>(selected, 1m);
        CardCmd.Preview(selected, 1.4f, CardPreviewStyle.EventLayout);
        Finish("WATCH.description");
    }

    private Task ShimUpgrade()
    {
        if (!BeginSettlement())
            return Task.CompletedTask;
        List<CardModel> candidates = GetShimCandidates(EventOwner);
        if (candidates.Count == 0 || Rng.NextItem(candidates) is not { } picked)
        {
            CancelToInitial();
            return Task.CompletedTask;
        }

        CardCmd.Upgrade(picked, CardPreviewStyle.EventLayout);
        Finish("SHIM_UPGRADE.description");
        return Task.CompletedTask;
    }

    private Task Leave()
    {
        if (!BeginSettlement())
            return Task.CompletedTask;
        Finish("LEAVE.description");
        return Task.CompletedTask;
    }

    private void Finish(string pageSuffix)
    {
        if (!IsFinished)
            SetEventFinished(L10NLookup($"{Id.Entry}.pages.{pageSuffix}"));
    }
}
