using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using MegaCrit.Sts2.Core.CardSelection;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Players;
using MegaCrit.Sts2.Core.Entities.Relics;
using MegaCrit.Sts2.Core.Events;
using MegaCrit.Sts2.Core.Hooks;
using MegaCrit.Sts2.Core.Localization;
using MegaCrit.Sts2.Core.Localization.DynamicVars;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Nodes.CommonUi;
using MegaCrit.Sts2.Core.Rewards;
using MegaCrit.Sts2.Core.Runs;
using MegaCrit.Sts2.Core.ValueProps;
using STS2_Things.Core.Models;

namespace STS2_Things.Events;

/// <summary>
/// Act 3 Journey shared voting event: 「星盘岔路 / Astrolabe Fork」.
/// Works seamlessly in both single-player and multiplayer shared voting:
/// - LANTERN_ROAD: Gain 1 random Potion (procure directly or offer as PotionReward if belt full).
/// - WORKSHOP_PASSAGE: Lose 20 HP + gain 1 random Uncommon Relic (fallback: 120 Gold)
///   + choose 1 card in Deck to Upgrade.
/// - LIBRARY_GALLERY: Gain 75 Gold.
/// </summary>
public sealed class ThingsAstrolabeFork : ThingsEventModel
{
    public const int WorkshopDamage = 20;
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
        new DamageVar("WorkshopDamage", WorkshopDamage, ValueProp.Unblockable | ValueProp.Unpowered),
        new GoldVar("LibraryGold", LibraryGold),
    ];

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
        EventOption lanternOption = new(
            this,
            LanternRoadAsync,
            InitialOptionKey("LANTERN_ROAD"));

        EventOption workshopOption = new EventOption(
                this,
                WorkshopPassageAsync,
                InitialOptionKey("WORKSHOP_PASSAGE"))
            .ThatDoesDamage(WorkshopDamage);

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

        PotionModel? potion = (_lanternPotion ?? ThingsEventHelpers.TryCreateRandomPotionOutOfCombat(player, Rng))?.ToMutable();
        if (potion != null && Hook.ShouldProcurePotion(player.RunState, null, potion, player))
        {
            if (player.HasOpenPotionSlots)
                await PotionCmd.TryToProcure(potion, player);
            else
                await RewardsCmd.OfferCustom(player, [new PotionReward(potion, player)]);
        }

        Finish("LANTERN_ROAD.description");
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

        await ThingsEventHelpers.DealUnblockableDamageAsync(player, WorkshopDamage);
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

        await PlayerCmd.GainGold(LibraryGold, player);
        Finish("LIBRARY_GALLERY.description");
    }

    private void Finish(string pageSuffix)
    {
        if (!IsFinished)
            SetEventFinished(L10NLookup($"{Id.Entry}.pages.{pageSuffix}"));
    }
}
