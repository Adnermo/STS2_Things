using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using MegaCrit.Sts2.Core.CardSelection;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Players;
using MegaCrit.Sts2.Core.Entities.Relics;
using MegaCrit.Sts2.Core.Events;
using MegaCrit.Sts2.Core.Factories;
using MegaCrit.Sts2.Core.HoverTips;
using MegaCrit.Sts2.Core.Localization;
using MegaCrit.Sts2.Core.Localization.DynamicVars;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Models.Cards;
using MegaCrit.Sts2.Core.Nodes.CommonUi;
using MegaCrit.Sts2.Core.Rewards;
using MegaCrit.Sts2.Core.Rooms;
using MegaCrit.Sts2.Core.Runs;
using STS2_Things.Core.Models;
using STS2_Things.Encounters;

namespace STS2_Things.Events;

/// <summary>
/// Act 3 Journey shared event: 「错页编目台 / Misfiled Catalog」.
/// - RAID_SHELF: Immediately fight 「贪婪巨著」 (<see cref="ThingsGreedyTomeElite"/>);
///   grants an extra Rare Relic reward (fallback: 150 Gold) in the combat loot and resumes
///   after victory to let each player Remove 1 chosen card from their Deck.
/// - SIGN_DEBT: Gain 160 Gold, choose 1 card in Deck to Upgrade, and add 《债务》 (<see cref="Debt"/>) to Deck.
/// - LEAVE: Clean exit.
/// </summary>
public sealed class ThingsMisfiledCatalog : ThingsEventModel
{
    public const int DebtGoldGain = 160;
    public const int RareRelicFallbackGold = 150;

    private bool _settling;

    public override bool IsShared => true;

    protected override void AfterCloned()
    {
        base.AfterCloned();
        _settling = false;
    }

    protected override IEnumerable<DynamicVar> CanonicalVars =>
    [
        new GoldVar("DebtGold", DebtGoldGain),
        new GoldVar("FallbackGold", RareRelicFallbackGold),
    ];

    public override bool IsAllowed(IRunState runState) =>
        runState.Players.Any(static player => !player.Creature.IsDead);

    public override IEnumerable<LocString> GameInfoOptions =>
        DepthsEventDefaults.DescribeOptions(this, "RAID_SHELF", "SIGN_DEBT", "LEAVE");

    protected override IReadOnlyList<EventOption> GenerateInitialOptions()
    {
        EventOption raidOption = new(
            this,
            RaidShelfAsync,
            InitialOptionKey("RAID_SHELF"));

        EventOption debtOption = new(
            this,
            SignDebtAsync,
            InitialOptionKey("SIGN_DEBT"),
            HoverTipFactory.FromCardWithCardHoverTips<Debt>());

        EventOption leaveOption = new(
            this,
            LeaveAsync,
            InitialOptionKey("LEAVE"));

        return [raidOption, debtOption, leaveOption];
    }

    private bool BeginSettlement()
    {
        if (IsFinished || _settling)
            return false;
        _settling = true;
        return true;
    }

    private Task RaidShelfAsync()
    {
        if (!BeginSettlement())
            return Task.CompletedTask;

        Player player = EventOwner;
        List<Reward> extraRewards = [];
        if (!player.Creature.IsDead)
        {
            if (ThingsEventHelpers.HasGrabBagRelic(player, RelicRarity.Rare))
            {
                RelicModel rareRelic = RelicFactory.PullNextRelicFromFront(
                    player,
                    RelicRarity.Rare,
                    candidate => player.Relics.All(owned => owned.Id != candidate.Id));
                extraRewards.Add(new RelicReward(rareRelic.ToMutable(), player));
            }
            else
            {
                extraRewards.Add(new GoldReward(RareRelicFallbackGold, RareRelicFallbackGold, player));
            }
        }

        EnterCombatWithoutExitingEvent<ThingsGreedyTomeElite>(extraRewards, shouldResumeAfterCombat: true);
        return Task.CompletedTask;
    }

    public override Task Resume(AbstractRoom room)
    {
        _settling = false;

        // Shared event: every player (including dead players or players without removable cards)
        // must receive the exact same option count and indices so EventSynchronizer never throws
        // on vote resolution or misaligns option execution across peers.
        IReadOnlyList<EventOption> options =
        [
            new EventOption(
                this,
                RemoveAfterVictoryAsync,
                $"{Id.Entry}.pages.VICTORY.options.TEAR_OUT_PAGE"),
            new EventOption(
                this,
                LeaveAfterVictoryAsync,
                $"{Id.Entry}.pages.VICTORY.options.LEAVE_AFTER"),
        ];

        SetEventState(L10NLookup($"{Id.Entry}.pages.VICTORY.description"), options);
        return Task.CompletedTask;
    }

    private async Task RemoveAfterVictoryAsync()
    {
        if (!BeginSettlement())
            return;

        Player player = EventOwner;
        if (player.Creature.IsDead)
        {
            Finish("ABORTED.description");
            return;
        }

        bool removed = false;
        if (player.Deck.Cards.Any(static c => c.IsRemovable))
        {
            var prefs = new CardSelectorPrefs(CardSelectorPrefs.RemoveSelectionPrompt, 1);
            CardModel? selected = (await CardSelectCmd.FromDeckForRemoval(player, prefs)).FirstOrDefault();
            if (selected != null && !player.Creature.IsDead && player.Deck.Cards.Contains(selected) && selected.IsRemovable)
            {
                await CardPileCmd.RemoveFromDeck([selected]);
                removed = true;
            }
        }

        Finish(removed ? "VICTORY_REMOVED.description" : "VICTORY_SKIPPED.description");
    }

    private Task LeaveAfterVictoryAsync()
    {
        if (!BeginSettlement())
            return Task.CompletedTask;

        Finish(EventOwner.Creature.IsDead ? "ABORTED.description" : "VICTORY_SKIPPED.description");
        return Task.CompletedTask;
    }

    private async Task SignDebtAsync()
    {
        if (!BeginSettlement())
            return;

        Player player = EventOwner;
        if (player.Creature.IsDead)
        {
            Finish("ABORTED.description");
            return;
        }

        await PlayerCmd.GainGold(DebtGoldGain, player);

        if (player.Deck.Cards.Any(static c => c.IsUpgradable))
        {
            var prefs = new CardSelectorPrefs(CardSelectorPrefs.UpgradeSelectionPrompt, 1);
            CardModel? selected = (await CardSelectCmd.FromDeckForUpgrade(player, prefs)).FirstOrDefault();
            if (selected != null && player.Deck.Cards.Contains(selected) && selected.IsUpgradable)
                CardCmd.Upgrade(selected, CardPreviewStyle.EventLayout);
        }

        await CardPileCmd.AddCurseToDeck<Debt>(player);
        Finish("SIGN_DEBT.description");
    }

    private Task LeaveAsync()
    {
        if (BeginSettlement())
            Finish("LEAVE.description");
        return Task.CompletedTask;
    }

    private void Finish(string pageSuffix)
    {
        if (!IsFinished)
            SetEventFinished(L10NLookup($"{Id.Entry}.pages.{pageSuffix}"));
    }
}
