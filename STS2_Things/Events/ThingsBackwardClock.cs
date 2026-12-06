using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Players;
using MegaCrit.Sts2.Core.Events;
using MegaCrit.Sts2.Core.Extensions;
using MegaCrit.Sts2.Core.Localization;
using MegaCrit.Sts2.Core.Localization.DynamicVars;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Nodes.CommonUi;
using MegaCrit.Sts2.Core.Runs;
using STS2_Things.Core.Models;

namespace STS2_Things.Events;

/// <summary>
/// Act 3 Journey event: 「倒走的挂钟 / The Backward Clock」.
/// - REWIND_CLOCK: Downgrade every Upgraded card in Deck; gain 40 Gold and 4 Max HP per downgraded card.
/// - WIND_FORWARD: Randomly Upgrade up to 2 upgradable cards in Deck.
/// </summary>
public sealed class ThingsBackwardClock : ThingsEventModel
{
    public const int GoldPerCard = 40;
    public const int MaxHpPerCard = 4;
    public const int ForwardUpgradeCount = 2;

    private bool _settling;

    protected override void AfterCloned()
    {
        base.AfterCloned();
        _settling = false;
    }

    protected override IEnumerable<DynamicVar> CanonicalVars =>
    [
        new IntVar("UpgradedCount", 0),
        new IntVar("GoldPerCard", GoldPerCard),
        new IntVar("MaxHpPerCard", MaxHpPerCard),
        new GoldVar("TotalGold", 0),
        new MaxHpVar("TotalMaxHp", 0),
        new CardsVar("ForwardUpgrades", ForwardUpgradeCount),
    ];

    public override bool IsAllowed(IRunState runState) =>
        runState.Players.Any(static p =>
            !p.Creature.IsDead
            && (p.Deck.Cards.Any(static c => c.IsUpgraded)
                || p.Deck.Cards.Any(static c => c.IsUpgradable)));

    public override IEnumerable<LocString> GameInfoOptions =>
        DepthsEventDefaults.DescribeOptions(this, "REWIND_CLOCK", "WIND_FORWARD");

    public override void CalculateVars()
    {
        SyncDynamicVars();
    }

    private void SyncDynamicVars()
    {
        if (Owner == null)
            return;

        int upgradedCount = EventOwner.Deck.Cards.Count(static c => c.IsUpgraded);
        int upgradableCount = EventOwner.Deck.Cards.Count(static c => c.IsUpgradable);
        DynamicVars["UpgradedCount"].BaseValue = upgradedCount;
        DynamicVars["TotalGold"].BaseValue = upgradedCount * GoldPerCard;
        DynamicVars["TotalMaxHp"].BaseValue = upgradedCount * MaxHpPerCard;
        DynamicVars["ForwardUpgrades"].BaseValue = Math.Min(ForwardUpgradeCount, Math.Max(1, upgradableCount));
    }

    protected override IReadOnlyList<EventOption> GenerateInitialOptions()
    {
        SyncDynamicVars();

        int upgradedCount = EventOwner.Deck.Cards.Count(static c => c.IsUpgraded);
        int upgradableCount = EventOwner.Deck.Cards.Count(static c => c.IsUpgradable);

        EventOption rewindOption = upgradedCount > 0
            ? new EventOption(this, RewindClockAsync, InitialOptionKey("REWIND_CLOCK"))
            : new EventOption(this, null, InitialOptionKey("REWIND_CLOCK_LOCKED"));

        EventOption forwardOption = upgradableCount > 0
            ? new EventOption(this, WindForwardAsync, InitialOptionKey("WIND_FORWARD"))
            : new EventOption(this, null, InitialOptionKey("WIND_FORWARD_LOCKED"));

        List<EventOption> options = [rewindOption, forwardOption];
        // Zero-softlock fallback when both options are locked (e.g. a co-op peer with no upgraded or upgradable cards).
        if (upgradedCount == 0 && upgradableCount == 0)
        {
            options.Add(new EventOption(this, LeaveAsync, InitialOptionKey("LEAVE")));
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

    private async Task RewindClockAsync()
    {
        if (!BeginSettlement())
            return;

        Player player = EventOwner;
        List<CardModel> upgraded = player.Deck.Cards.Where(static c => c.IsUpgraded).ToList();
        if (upgraded.Count == 0)
        {
            CancelToInitial();
            return;
        }

        int count = upgraded.Count;
        DynamicVars["UpgradedCount"].BaseValue = count;
        DynamicVars["TotalGold"].BaseValue = count * GoldPerCard;
        DynamicVars["TotalMaxHp"].BaseValue = count * MaxHpPerCard;

        foreach (CardModel card in upgraded)
        {
            CardCmd.Downgrade(card);
            CardCmd.Preview(card, 1.1f, CardPreviewStyle.MessyLayout);
        }

        await PlayerCmd.GainGold(count * GoldPerCard, player);
        await CreatureCmd.GainMaxHp(player.Creature, count * MaxHpPerCard);
        Finish("REWIND_CLOCK.description");
    }

    private Task WindForwardAsync()
    {
        if (!BeginSettlement())
            return Task.CompletedTask;

        Player player = EventOwner;
        List<CardModel> upgradable = player.Deck.Cards.Where(static c => c.IsUpgradable).ToList();
        if (upgradable.Count == 0)
        {
            CancelToInitial();
            return Task.CompletedTask;
        }

        List<CardModel> picked = upgradable
            .StableShuffle(Rng)
            .Take(ForwardUpgradeCount)
            .ToList();
        DynamicVars["ForwardUpgrades"].BaseValue = picked.Count;

        foreach (CardModel card in picked)
        {
            CardCmd.Upgrade(card, CardPreviewStyle.MessyLayout);
        }

        Finish("WIND_FORWARD.description");
        return Task.CompletedTask;
    }

    private Task LeaveAsync()
    {
        if (IsFinished || _settling)
            return Task.CompletedTask;
        _settling = true;
        Finish("LEAVE.description");
        return Task.CompletedTask;
    }

    private void Finish(string pageSuffix)
    {
        if (!IsFinished)
        {
            LocString desc = L10NLookup($"{Id.Entry}.pages.{pageSuffix}");
            DynamicVars.AddTo(desc);
            SetEventFinished(desc);
        }
    }
}
