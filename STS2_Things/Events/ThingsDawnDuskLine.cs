using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.Entities.Players;
using MegaCrit.Sts2.Core.Events;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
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
/// Act 3 Journey event: 「晨昏分界线 / Line of Dawn and Dusk」.
/// - STAND_IN_SUN: Lose 12 Max HP -> obtain 「烈日印记」 (<see cref="ThingsSolarMark"/>).
/// - STEP_IN_MOON: Lose 12 Max HP -> obtain 「冷月印记」 (<see cref="ThingsLunarMark"/>).
/// - WALK_THRESHOLD: Randomly upgrade 1 Attack and 1 Skill in Deck (fallback: up to 2 random upgradable cards;
///   locked if none upgradable).
/// </summary>
public sealed class ThingsDawnDuskLine : ThingsEventModel
{
    public const int ThresholdMaxHpLoss = 12;
    public const int DuplicateRelicFallbackGold = 120;

    private bool _settling;

    protected override void AfterCloned()
    {
        base.AfterCloned();
        _settling = false;
    }

    protected override IEnumerable<DynamicVar> CanonicalVars =>
    [
        new MaxHpVar("MaxHpLoss", ThresholdMaxHpLoss),
    ];

    public override bool IsAllowed(IRunState runState) =>
        runState.Players.Any(static player => !player.Creature.IsDead);

    public override IEnumerable<LocString> GameInfoOptions =>
        DepthsEventDefaults.DescribeOptions(this, "STAND_IN_SUN", "STEP_IN_MOON", "WALK_THRESHOLD");

    public override IEnumerable<string> GetAssetPaths(IRunState runState) =>
        base.GetAssetPaths(runState)
            .Concat([
                ModelDb.Relic<ThingsSolarMark>().PackedIconPath,
                ModelDb.Relic<ThingsLunarMark>().PackedIconPath,
                ModelDb.Affliction<ThingsAflame>().OverlayPath,
                ModelDb.Affliction<ThingsFrozen>().OverlayPath,
            ])
            .Distinct();

    protected override IReadOnlyList<EventOption> GenerateInitialOptions()
    {
        EventOption sunOption = new EventOption(
                this,
                StandInSunAsync,
                InitialOptionKey("STAND_IN_SUN"),
                HoverTipFactory.FromRelic<ThingsSolarMark>())
            .ThatDecreasesMaxHp(ThresholdMaxHpLoss);

        EventOption moonOption = new EventOption(
                this,
                StepInMoonAsync,
                InitialOptionKey("STEP_IN_MOON"),
                HoverTipFactory.FromRelic<ThingsLunarMark>())
            .ThatDecreasesMaxHp(ThresholdMaxHpLoss);

        bool hasUpgradable = EventOwner.Deck.Cards.Any(static c => c.IsUpgradable);
        EventOption thresholdOption = hasUpgradable
            ? new EventOption(
                this,
                WalkThresholdAsync,
                InitialOptionKey("WALK_THRESHOLD"))
            : new EventOption(
                this,
                null,
                InitialOptionKey("WALK_THRESHOLD_LOCKED"));

        List<EventOption> options = [sunOption, moonOption, thresholdOption];
        if (!hasUpgradable && EventOwner.Creature.MaxHp <= ThresholdMaxHpLoss)
            options.Add(new EventOption(this, LeaveAsync, InitialOptionKey("LEAVE")));
        return options;
    }

    private bool BeginSettlement()
    {
        if (IsFinished || _settling || EventOwner.Creature.IsDead)
            return false;
        _settling = true;
        return true;
    }

    private async Task StandInSunAsync()
    {
        if (!BeginSettlement())
            return;

        Player player = EventOwner;
        await LoseEventOwnerMaxHpAsync(new ThrowingPlayerChoiceContext(), ThresholdMaxHpLoss);
        if (player.Creature.IsDead)
        {
            Finish("STAND_IN_SUN.loss");
            return;
        }

        if (player.Relics.All(static r => r is not ThingsSolarMark))
            await RelicCmd.Obtain<ThingsSolarMark>(player);
        else
            await PlayerCmd.GainGold(DuplicateRelicFallbackGold, player);

        Finish("STAND_IN_SUN.description");
    }

    private async Task StepInMoonAsync()
    {
        if (!BeginSettlement())
            return;

        Player player = EventOwner;
        await LoseEventOwnerMaxHpAsync(new ThrowingPlayerChoiceContext(), ThresholdMaxHpLoss);
        if (player.Creature.IsDead)
        {
            Finish("STEP_IN_MOON.loss");
            return;
        }

        if (player.Relics.All(static r => r is not ThingsLunarMark))
            await RelicCmd.Obtain<ThingsLunarMark>(player);
        else
            await PlayerCmd.GainGold(DuplicateRelicFallbackGold, player);

        Finish("STEP_IN_MOON.description");
    }

    private Task WalkThresholdAsync()
    {
        if (!BeginSettlement())
            return Task.CompletedTask;

        Player player = EventOwner;
        List<CardModel> upgradableAttacks = player.Deck.Cards
            .Where(static c => c.IsUpgradable && c.Type == CardType.Attack)
            .ToList();
        List<CardModel> upgradableSkills = player.Deck.Cards
            .Where(static c => c.IsUpgradable && c.Type == CardType.Skill)
            .ToList();

        List<CardModel> toUpgrade = [];
        if (upgradableAttacks.Count > 0 && Rng.NextItem(upgradableAttacks) is { } atk)
            toUpgrade.Add(atk);
        if (upgradableSkills.Count > 0 && Rng.NextItem(upgradableSkills) is { } skl)
            toUpgrade.Add(skl);

        if (toUpgrade.Count < 2)
        {
            List<CardModel> remaining = player.Deck.Cards
                .Where(c => c.IsUpgradable && !toUpgrade.Contains(c))
                .ToList();
            while (toUpgrade.Count < 2 && remaining.Count > 0)
            {
                if (Rng.NextItem(remaining) is not { } pick)
                    break;
                toUpgrade.Add(pick);
                remaining.Remove(pick);
            }
        }

        if (toUpgrade.Count == 0)
        {
            _settling = false;
            SetEventState(InitialDescription, GenerateInitialOptions());
            return Task.CompletedTask;
        }

        foreach (CardModel card in toUpgrade)
        {
            CardCmd.Upgrade(card, CardPreviewStyle.EventLayout);
        }

        Finish("WALK_THRESHOLD.description");
        return Task.CompletedTask;
    }

    private Task LeaveAsync()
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
