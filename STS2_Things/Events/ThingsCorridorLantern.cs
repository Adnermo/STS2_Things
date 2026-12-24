using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using MegaCrit.Sts2.Core.CardSelection;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Players;
using MegaCrit.Sts2.Core.Events;
using MegaCrit.Sts2.Core.HoverTips;
using MegaCrit.Sts2.Core.Localization;
using MegaCrit.Sts2.Core.Localization.DynamicVars;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Nodes.CommonUi;
using MegaCrit.Sts2.Core.Runs;
using STS2_Things.Afflictions;
using STS2_Things.Core.Models;
using STS2_Things.Relics;

namespace STS2_Things.Events;

/// <summary>
/// Act 3 Journey event: 「廊边提灯 / Corridor Lantern」.
/// - TEMPER_CARDS: Upgrade up to 2 chosen cards in Deck; gain 1-combat event relic
///   「余烬灯油」 (<see cref="ThingsEmberLampOil"/>) that sets 2 opening Hand cards Aflame (着火).
/// - BURN_OLD_PAGE: Remove 1 chosen card in Deck; gain 2-combat event relic
///   「长明灯芯」 (<see cref="ThingsEverlitWick"/>) granting Turn 1 +12 Block &amp; +2 Draw.
/// - WARM_HANDS (conditional fallback only when both primary options are locked): heal 20% Max HP.
/// </summary>
public sealed class ThingsCorridorLantern : ThingsEventModel
{
    public const int TemperMaxUpgrades = 2;
    public const int WarmHealPercent = 20;

    private bool _settling;

    protected override void AfterCloned()
    {
        base.AfterCloned();
        _settling = false;
    }

    protected override IEnumerable<DynamicVar> CanonicalVars =>
    [
        new CardsVar("UpgradeCount", TemperMaxUpgrades),
        new HealVar("WarmHeal", 1m),
        new IntVar("HealPercent", WarmHealPercent),
    ];

    public static int ComputeWarmHeal(Player player) =>
        Math.Max(1, (int)Math.Round(player.Creature.MaxHp * (WarmHealPercent / 100m), MidpointRounding.AwayFromZero));

    public override void CalculateVars()
    {
        if (Owner == null)
            return;

        DynamicVars["WarmHeal"].BaseValue = ComputeWarmHeal(EventOwner);
    }

    public override bool IsAllowed(IRunState runState) =>
        runState.Players.Any(static player => !player.Creature.IsDead);

    public override IEnumerable<LocString> GameInfoOptions =>
        DepthsEventDefaults.DescribeOptions(this, "TEMPER_CARDS", "BURN_OLD_PAGE");

    public override IEnumerable<string> GetAssetPaths(IRunState runState) =>
        base.GetAssetPaths(runState)
            .Append(ModelDb.Affliction<ThingsAflame>().OverlayPath)
            .Distinct();

    protected override IReadOnlyList<EventOption> GenerateInitialOptions()
    {
        DynamicVars["WarmHeal"].BaseValue = ComputeWarmHeal(EventOwner);

        int upgradableCount = EventOwner.Deck.Cards.Count(static c => c.IsUpgradable);
        DynamicVars["UpgradeCount"].BaseValue = Math.Min(TemperMaxUpgrades, Math.Max(1, upgradableCount));
        EventOption temperOption = upgradableCount > 0
            ? new EventOption(
                this,
                TemperCardsAsync,
                InitialOptionKey("TEMPER_CARDS"),
                HoverTipFactory.FromRelic<ThingsEmberLampOil>())
            : new EventOption(
                this,
                null,
                InitialOptionKey("TEMPER_CARDS_LOCKED"),
                HoverTipFactory.FromRelic<ThingsEmberLampOil>());

        bool canRemove = EventOwner.Deck.Cards.Any(static c => c.IsRemovable);
        EventOption burnOption = canRemove
            ? new EventOption(
                this,
                BurnOldPageAsync,
                InitialOptionKey("BURN_OLD_PAGE"),
                HoverTipFactory.FromRelic<ThingsEverlitWick>())
            : new EventOption(
                this,
                null,
                InitialOptionKey("BURN_OLD_PAGE_LOCKED"),
                HoverTipFactory.FromRelic<ThingsEverlitWick>());

        if (upgradableCount == 0 && !canRemove)
        {
            EventOption warmOption = new(
                this,
                WarmHandsAsync,
                InitialOptionKey("WARM_HANDS"));

            return [temperOption, burnOption, warmOption];
        }

        return [temperOption, burnOption];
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

    private async Task TemperCardsAsync()
    {
        if (!BeginSettlement())
            return;

        Player player = EventOwner;
        int available = player.Deck.Cards.Count(static c => c.IsUpgradable);
        if (available <= 0)
        {
            CancelToInitial();
            return;
        }

        int count = Math.Min(TemperMaxUpgrades, available);
        var prefs = new CardSelectorPrefs(CardSelectorPrefs.UpgradeSelectionPrompt, 1, count)
        {
            Cancelable = true,
            RequireManualConfirmation = true,
        };
        // Use FromDeckGeneric (NDeckCardSelectScreen) instead of FromDeckForUpgrade (NDeckUpgradeSelectScreen),
        // because NDeckUpgradeSelectScreen lacks a partial-selection Confirm button and forces MaxSelect picks.
        List<CardModel> selected = (await CardSelectCmd.FromDeckGeneric(
            player,
            prefs,
            static c => c.IsUpgradable)).ToList();
        if (selected.Count == 0 || player.Creature.IsDead)
        {
            CancelToInitial();
            return;
        }

        List<CardModel> validSelected = selected
            .Where(card => player.Deck.Cards.Contains(card) && card.IsUpgradable)
            .ToList();
        if (validSelected.Count == 0)
        {
            CancelToInitial();
            return;
        }

        CardCmd.Upgrade(validSelected, CardPreviewStyle.EventLayout);

        if (player.Relics.OfType<ThingsEmberLampOil>().FirstOrDefault() is { } existingOil)
            existingOil.Extend();
        else
            await RelicCmd.Obtain<ThingsEmberLampOil>(player);

        Finish("TEMPER_CARDS.description");
    }

    private async Task BurnOldPageAsync()
    {
        if (!BeginSettlement())
            return;

        Player player = EventOwner;
        if (!player.Deck.Cards.Any(static c => c.IsRemovable))
        {
            CancelToInitial();
            return;
        }

        var prefs = new CardSelectorPrefs(CardSelectorPrefs.RemoveSelectionPrompt, 1)
        {
            Cancelable = true,
            RequireManualConfirmation = true,
        };
        CardModel? selected = (await CardSelectCmd.FromDeckForRemoval(player, prefs)).FirstOrDefault();
        if (selected == null || player.Creature.IsDead || !player.Deck.Cards.Contains(selected))
        {
            CancelToInitial();
            return;
        }

        await CardPileCmd.RemoveFromDeck([selected]);

        if (player.Relics.OfType<ThingsEverlitWick>().FirstOrDefault() is { } existingWick)
            existingWick.Extend();
        else
            await RelicCmd.Obtain<ThingsEverlitWick>(player);

        Finish("BURN_OLD_PAGE.description");
    }

    private async Task WarmHandsAsync()
    {
        if (!BeginSettlement())
            return;

        await CreatureCmd.Heal(EventOwner.Creature, ComputeWarmHeal(EventOwner));
        Finish("WARM_HANDS.description");
    }

    private void Finish(string pageSuffix)
    {
        if (!IsFinished)
            SetEventFinished(L10NLookup($"{Id.Entry}.pages.{pageSuffix}"));
    }
}
