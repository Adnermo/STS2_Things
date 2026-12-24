using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.Entities.Players;
using MegaCrit.Sts2.Core.Entities.RestSite;
using MegaCrit.Sts2.Core.HoverTips;
using MegaCrit.Sts2.Core.Localization.DynamicVars;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Models.CardPools;
using MegaCrit.Sts2.Core.Saves.Runs;
using STS2_Things.Core.Models;
using STS2_Things.Relics;
using STS2_Things.RestSite;

namespace STS2_Things.Cards;

public sealed class ThingsStampBookQuest : ThingsCardModel
{
    public const int TargetStamps = 2;

    private bool _hasRestStamp;
    private bool _hasShopStamp;
    private bool _completed;

    public ThingsStampBookQuest()
        : base(-1, CardType.Quest, CardRarity.Quest, TargetType.None)
    {
    }

    public override int MaxUpgradeLevel => 0;

    public override bool CanBeGeneratedInCombat => false;

    public override CardPoolModel Pool => ModelDb.CardPool<QuestCardPool>();

    public override IEnumerable<CardKeyword> CanonicalKeywords => [CardKeyword.Unplayable];

    protected override IEnumerable<DynamicVar> CanonicalVars =>
    [
        new DynamicVar("Stamps", 0m),
        new DynamicVar("Target", TargetStamps),
        new GoldVar("ShopStampCost", ThingsShopStamp.ShopStampCost),
    ];

    protected override IEnumerable<IHoverTip> ExtraHoverTips =>
        HoverTipFactory.FromRelic<ThingsGildedPass>();

    [SavedProperty]
    public bool HasRestStamp
    {
        get => _hasRestStamp;
        set
        {
            AssertMutable();
            _hasRestStamp = value;
            RefreshStampProgress();
        }
    }

    [SavedProperty]
    public bool HasShopStamp
    {
        get => _hasShopStamp;
        set
        {
            AssertMutable();
            _hasShopStamp = value;
            RefreshStampProgress();
        }
    }

    private int StampCount =>
        (_hasRestStamp ? 1 : 0) + (_hasShopStamp ? 1 : 0);

    protected override void AfterCloned()
    {
        base.AfterCloned();
        _completed = false;
        RefreshStampProgress();
    }

    private void RefreshStampProgress()
    {
        DynamicVars["Stamps"].BaseValue = StampCount;
    }

    public override bool TryModifyRestSiteOptions(Player player, ICollection<RestSiteOption> options)
    {
        if (Pile?.Type != PileType.Deck || player != Owner || _completed || HasRestStamp)
            return false;

        if (options.Any(static o => o is ThingsStampBookRestSiteOption))
            return false;

        options.Add(new ThingsStampBookRestSiteOption(player));
        return true;
    }

    public static bool NeedsRestStamp(Player? player) =>
        player != null
        && !player.Creature.IsDead
        && player.Deck.Cards.OfType<ThingsStampBookQuest>().Any(static q => !q._completed && !q.HasRestStamp);

    public static bool NeedsShopStamp(Player? player) =>
        player != null
        && !player.Creature.IsDead
        && player.Deck.Cards.OfType<ThingsStampBookQuest>().Any(static q => !q._completed && !q.HasShopStamp);

    public static async Task<(bool Stamped, bool CompletedGildedPass)> MarkRestStampAsync(Player player)
    {
        List<ThingsStampBookQuest> quests = player.Deck.Cards
            .OfType<ThingsStampBookQuest>()
            .Where(static q => !q._completed && !q.HasRestStamp)
            .ToList();
        if (quests.Count == 0)
            return (false, false);

        foreach (ThingsStampBookQuest quest in quests)
            quest.HasRestStamp = true;

        bool completedGildedPass = await TryCompleteStampedQuestsAsync(player);
        return (true, completedGildedPass);
    }

    public static async Task<bool> MarkShopStampAsync(Player player)
    {
        List<ThingsStampBookQuest> quests = player.Deck.Cards
            .OfType<ThingsStampBookQuest>()
            .Where(static q => !q._completed && !q.HasShopStamp)
            .ToList();
        if (quests.Count == 0)
            return false;

        foreach (ThingsStampBookQuest quest in quests)
            quest.HasShopStamp = true;

        return await TryCompleteStampedQuestsAsync(player);
    }

    private static async Task<bool> TryCompleteStampedQuestsAsync(Player player)
    {
        List<ThingsStampBookQuest> ready = player.Deck.Cards
            .OfType<ThingsStampBookQuest>()
            .Where(static q => !q._completed && q.HasRestStamp && q.HasShopStamp)
            .ToList();
        if (ready.Count == 0)
            return false;

        foreach (ThingsStampBookQuest quest in ready)
            quest._completed = true;

        bool obtainedPass = false;
        // Obtain the reward relic before RemoveFromDeck so a third-party card-art error during removal
        // preview cannot consume the quest without granting the reward.
        if (!player.Creature.IsDead && player.GetRelic<ThingsGildedPass>() == null)
        {
            await RelicCmd.Obtain<ThingsGildedPass>(player);
            obtainedPass = true;
        }

        foreach (ThingsStampBookQuest quest in ready)
        {
            if (player.Deck.Cards.Contains(quest))
            {
                PlayerCmd.CompleteQuest(quest);
                await CardPileCmd.RemoveFromDeck(quest);
            }

            if (player.PlayerCombatState != null)
            {
                List<CardModel> combatCopies = player.PlayerCombatState.AllCards
                    .Where(card => ReferenceEquals(card.DeckVersion, quest))
                    .ToList();
                foreach (CardModel copy in combatCopies)
                {
                    await CardPileCmd.RemoveFromCombat(copy);
                }
            }
        }

        return obtainedPass;
    }
}
