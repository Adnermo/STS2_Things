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
using MegaCrit.Sts2.Core.Localization;
using MegaCrit.Sts2.Core.Localization.DynamicVars;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Nodes.CommonUi;
using MegaCrit.Sts2.Core.Runs;
using MegaCrit.Sts2.Core.ValueProps;
using STS2_Things.Core.Models;

namespace STS2_Things.Events;

/// <summary>
/// Act 3 Journey shared voting event: 「星盘岔路 / Astrolabe Fork」.
/// Works seamlessly in both single-player and multiplayer shared voting:
/// - LANTERN_ROAD: Heal 35% Max HP + gain 1 random Potion (fallback: 45 Gold if belt full).
/// - WORKSHOP_PASSAGE: Lose 12% current HP + gain 1 random Uncommon Relic (fallback: 120 Gold)
///   + choose 1 card in Deck to Upgrade.
/// - LIBRARY_GALLERY: Choose 1 card in Deck to Remove + gain 75 Gold.
/// </summary>
public sealed class ThingsAstrolabeFork : ThingsEventModel
{
    public const int LanternHealPercent = 35;
    public const int LanternFallbackGold = 45;
    public const int WorkshopDamagePercent = 12;
    public const int WorkshopFallbackGold = 120;
    public const int LibraryGold = 75;

    private PotionModel? _lanternPotion;
    private bool _settling;

    public override bool IsShared => true;

    protected override void AfterCloned()
    {
        base.AfterCloned();
        _lanternPotion = null;
        _settling = false;
    }

    protected override IEnumerable<DynamicVar> CanonicalVars =>
    [
        new HealVar("LanternHeal", 1m),
        new IntVar("HealPercent", LanternHealPercent),
        new GoldVar("LanternFallbackGold", LanternFallbackGold),
        new DamageVar("WorkshopDamage", 1m, ValueProp.Unblockable | ValueProp.Unpowered),
        new IntVar("DamagePercent", WorkshopDamagePercent),
        new GoldVar("LibraryGold", LibraryGold),
    ];

    public static int ComputeLanternHeal(Player player) =>
        Math.Max(1, (int)Math.Round(player.Creature.MaxHp * (LanternHealPercent / 100m), MidpointRounding.AwayFromZero));

    public static int ComputeWorkshopDamage(Player player) =>
        Math.Max(1, (int)Math.Floor(player.Creature.CurrentHp * (WorkshopDamagePercent / 100m)));

    public override void CalculateVars()
    {
        if (Owner == null)
            return;

        DynamicVars["LanternHeal"].BaseValue = ComputeLanternHeal(EventOwner);
        DynamicVars["WorkshopDamage"].BaseValue = ComputeWorkshopDamage(EventOwner);
    }

    public override bool IsAllowed(IRunState runState) =>
        runState.Players.Any(static player => !player.Creature.IsDead);

    public override IEnumerable<LocString> GameInfoOptions =>
        DepthsEventDefaults.DescribeOptions(this, "LANTERN_ROAD", "WORKSHOP_PASSAGE", "LIBRARY_GALLERY");

    protected override Task BeforeEventStarted(bool isPreFinished)
    {
        if (!isPreFinished && Owner != null)
            _lanternPotion ??= ThingsEventHelpers.TryCreateRandomPotionOutOfCombat(EventOwner, Rng);
        return Task.CompletedTask;
    }

    protected override IReadOnlyList<EventOption> GenerateInitialOptions()
    {
        DynamicVars["LanternHeal"].BaseValue = ComputeLanternHeal(EventOwner);
        int workshopDamage = ComputeWorkshopDamage(EventOwner);
        DynamicVars["WorkshopDamage"].BaseValue = workshopDamage;

        bool canTakePotion = ThingsEventHelpers.CanReceivePotion(EventOwner, _lanternPotion);
        EventOption lanternOption = new(
            this,
            LanternRoadAsync,
            InitialOptionKey(canTakePotion ? "LANTERN_ROAD" : "LANTERN_ROAD_GOLD"));

        EventOption workshopOption = new EventOption(
                this,
                WorkshopPassageAsync,
                InitialOptionKey("WORKSHOP_PASSAGE"))
            .ThatDoesDamage(workshopDamage);

        EventOption libraryOption = new(
            this,
            LibraryGalleryAsync,
            InitialOptionKey("LIBRARY_GALLERY"));

        return [lanternOption, workshopOption, libraryOption];
    }

    private bool BeginSettlement()
    {
        if (IsFinished || _settling)
            return false;
        _settling = true;
        return true;
    }

    private async Task LanternRoadAsync()
    {
        if (!BeginSettlement())
            return;

        Player player = EventOwner;
        if (player.Creature.IsDead)
        {
            Finish("ABORTED.description");
            return;
        }

        await CreatureCmd.Heal(player.Creature, ComputeLanternHeal(player));
        if (ThingsEventHelpers.CanReceivePotion(player, _lanternPotion))
        {
            await PotionCmd.TryToProcure(_lanternPotion!.ToMutable(), player);
            Finish("LANTERN_ROAD.description");
        }
        else
        {
            await PlayerCmd.GainGold(LanternFallbackGold, player);
            Finish("LANTERN_ROAD_GOLD.description");
        }
    }

    private async Task WorkshopPassageAsync()
    {
        if (!BeginSettlement())
            return;

        Player player = EventOwner;
        if (player.Creature.IsDead)
        {
            Finish("ABORTED.description");
            return;
        }

        int damage = ComputeWorkshopDamage(player);
        await ThingsEventHelpers.DealUnblockableDamageAsync(player, damage);
        if (player.Creature.IsDead)
        {
            Finish("WORKSHOP_PASSAGE.loss");
            return;
        }

        if (ThingsEventHelpers.HasGrabBagRelic(player, RelicRarity.Uncommon))
            await ThingsEventHelpers.ObtainGrabBagRelicAsync(player, RelicRarity.Uncommon);
        else
            await PlayerCmd.GainGold(WorkshopFallbackGold, player);

        if (player.Deck.Cards.Any(static card => card.IsUpgradable))
        {
            var prefs = new CardSelectorPrefs(CardSelectorPrefs.UpgradeSelectionPrompt, 1);
            CardModel? selected = (await CardSelectCmd.FromDeckForUpgrade(player, prefs)).FirstOrDefault();
            if (selected != null && player.Deck.Cards.Contains(selected) && selected.IsUpgradable)
                CardCmd.Upgrade(selected, CardPreviewStyle.EventLayout);
        }

        Finish("WORKSHOP_PASSAGE.description");
    }

    private async Task LibraryGalleryAsync()
    {
        if (!BeginSettlement())
            return;

        Player player = EventOwner;
        if (player.Creature.IsDead)
        {
            Finish("ABORTED.description");
            return;
        }

        if (player.Deck.Cards.Any(static card => card.IsRemovable))
        {
            var prefs = new CardSelectorPrefs(CardSelectorPrefs.RemoveSelectionPrompt, 1);
            CardModel? selected = (await CardSelectCmd.FromDeckForRemoval(player, prefs)).FirstOrDefault();
            if (selected != null && player.Deck.Cards.Contains(selected))
                await CardPileCmd.RemoveFromDeck([selected]);
        }

        await PlayerCmd.GainGold(LibraryGold, player);
        Finish("LIBRARY_GALLERY.description");
    }

    private void Finish(string pageSuffix)
    {
        if (!IsFinished)
            SetEventFinished(L10NLookup($"{Id.Entry}.pages.{pageSuffix}"));
    }
}
