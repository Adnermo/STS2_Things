using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using MegaCrit.Sts2.Core.CardSelection;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.Entities.Players;
using MegaCrit.Sts2.Core.Events;
using MegaCrit.Sts2.Core.Factories;
using MegaCrit.Sts2.Core.HoverTips;
using MegaCrit.Sts2.Core.Localization;
using MegaCrit.Sts2.Core.Localization.DynamicVars;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Nodes.CommonUi;
using MegaCrit.Sts2.Core.Runs;
using STS2_Things.Core.Models;
using STS2_Things.Relics;

namespace STS2_Things.Events;

/// <summary>
/// Act 3 Journey event: 「裂开的浑天仪 / Cracked Armillary」.
/// Three zero-penalty endgame shaping options:
/// - DAYLIGHT: Heal 30% Max HP and randomly Upgrade 1 Attack card (fallback: any upgradable card).
/// - NIGHTFALL: Remove 1 chosen card and obtain 1 random Potion (fallback: 40 Gold if belt full).
/// - TAKE_RING: Obtain event relic 「偏心星环」 (<see cref="ThingsEccentricRing"/>): Turn 2 +1 Energy &amp; +1 Draw.
/// </summary>
public sealed class ThingsCrackedArmillary : ThingsEventModel
{
    public const int DaylightHealPercent = 30;
    public const int NightfallFallbackGold = 40;

    private PotionModel? _nightfallPotion;
    private bool _settling;

    protected override void AfterCloned()
    {
        base.AfterCloned();
        _nightfallPotion = null;
        _settling = false;
    }

    protected override IEnumerable<DynamicVar> CanonicalVars =>
    [
        new HealVar("DaylightHeal", 1m),
        new IntVar("HealPercent", DaylightHealPercent),
        new GoldVar("FallbackGold", NightfallFallbackGold),
    ];

    public static int ComputeDaylightHeal(Player player) =>
        Math.Max(1, (int)Math.Round(player.Creature.MaxHp * (DaylightHealPercent / 100m), MidpointRounding.AwayFromZero));

    public override void CalculateVars()
    {
        if (Owner == null)
            return;

        DynamicVars["DaylightHeal"].BaseValue = ComputeDaylightHeal(EventOwner);
    }

    public override bool IsAllowed(IRunState runState) =>
        runState.Players.Any(static player => !player.Creature.IsDead);

    public override IEnumerable<LocString> GameInfoOptions =>
        DepthsEventDefaults.DescribeOptions(this, "DAYLIGHT", "NIGHTFALL", "TAKE_RING");

    protected override Task BeforeEventStarted(bool isPreFinished)
    {
        if (!isPreFinished && Owner != null)
            _nightfallPotion ??= ThingsEventHelpers.TryCreateRandomPotionOutOfCombat(EventOwner, Rng);
        return Task.CompletedTask;
    }

    protected override IReadOnlyList<EventOption> GenerateInitialOptions()
    {
        DynamicVars["DaylightHeal"].BaseValue = ComputeDaylightHeal(EventOwner);

        EventOption daylightOption = new(
            this,
            TurnDaylightAsync,
            InitialOptionKey("DAYLIGHT"));

        bool canTakePotion = ThingsEventHelpers.CanReceivePotion(EventOwner, _nightfallPotion);
        EventOption nightfallOption = new(
            this,
            TurnNightfallAsync,
            InitialOptionKey(canTakePotion ? "NIGHTFALL" : "NIGHTFALL_GOLD"));

        EventOption ringOption = new(
            this,
            TakeRingAsync,
            InitialOptionKey("TAKE_RING"),
            HoverTipFactory.FromRelic<ThingsEccentricRing>());

        return [daylightOption, nightfallOption, ringOption];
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

    private async Task TurnDaylightAsync()
    {
        if (!BeginSettlement())
            return;

        Player player = EventOwner;
        int heal = ComputeDaylightHeal(player);
        await CreatureCmd.Heal(player.Creature, heal);

        List<CardModel> attackUpgradable = player.Deck.Cards
            .Where(static card => card.Type == CardType.Attack && card.IsUpgradable)
            .ToList();
        List<CardModel> pool = attackUpgradable.Count > 0
            ? attackUpgradable
            : player.Deck.Cards.Where(static card => card.IsUpgradable).ToList();

        if (pool.Count > 0 && Rng.NextItem(pool) is { } picked)
        {
            CardCmd.Upgrade(picked, CardPreviewStyle.EventLayout);
        }

        Finish("DAYLIGHT.description");
    }

    private async Task TurnNightfallAsync()
    {
        if (!BeginSettlement())
            return;

        Player player = EventOwner;
        if (player.Deck.Cards.Any(static card => card.IsRemovable))
        {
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
        }

        if (ThingsEventHelpers.CanReceivePotion(player, _nightfallPotion))
        {
            await PotionCmd.TryToProcure(_nightfallPotion!.ToMutable(), player);
            Finish("NIGHTFALL.description");
        }
        else
        {
            await PlayerCmd.GainGold(NightfallFallbackGold, player);
            Finish("NIGHTFALL_GOLD.description");
        }
    }

    private async Task TakeRingAsync()
    {
        if (!BeginSettlement())
            return;

        Player player = EventOwner;
        if (player.Relics.All(static r => r is not ThingsEccentricRing))
        {
            await RelicCmd.Obtain<ThingsEccentricRing>(player);
        }
        else
        {
            await PlayerCmd.GainGold(NightfallFallbackGold, player);
        }

        Finish("TAKE_RING.description");
    }

    private void Finish(string pageSuffix)
    {
        if (!IsFinished)
            SetEventFinished(L10NLookup($"{Id.Entry}.pages.{pageSuffix}"));
    }
}
