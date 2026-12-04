using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using MegaCrit.Sts2.Core.CardSelection;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.Entities.Players;
using MegaCrit.Sts2.Core.Events;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.Localization;
using MegaCrit.Sts2.Core.Map;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Models.Acts;
using MegaCrit.Sts2.Core.Nodes.CommonUi;
using MegaCrit.Sts2.Core.Rewards;
using MegaCrit.Sts2.Core.Runs;
using STS2_Things.Acts;
using STS2_Things.Core.Models;
using STS2_Things.Encounters;
using STS2_Things.Platform;

namespace STS2_Things.Events;

/// <summary>
/// Act 3 Glory shared event: 「突兀的牌堆 / Abrupt Deck」.
/// - Option 1 (PICK_UNCOMMON): Choose 1 Upgraded Uncommon card from the full unlocked class pool;
///   forces the next Elite combat in this Act to be 「瓦库之余孽」 (<see cref="ThingsVakuuRemnantElite"/>).
/// - Option 2 (TWO_REWARDS): Gain 2 standard Card Rewards.
/// </summary>
public sealed class ThingsAbruptDeck : ThingsEventModel
{
    public const int CardRewardCount = 2;
    public const int CardsPerReward = 3;

    private bool _settling;

    public override bool IsShared => true;

    protected override void AfterCloned()
    {
        base.AfterCloned();
        _settling = false;
    }

    public static bool HasReachableUpcomingElite(IRunState runState)
    {
        ActMap? map = runState.Map;
        if (map == null)
            return false;

        MapPoint? start = runState.CurrentMapCoord is { } coord
            ? map.GetPoint(coord)
            : map.StartingMapPoint;
        if (start == null)
            return false;

        HashSet<MapPoint> visited = [];
        Queue<MapPoint> queue = new();
        foreach (MapPoint child in start.Children)
        {
            if (visited.Add(child))
                queue.Enqueue(child);
        }

        while (queue.Count > 0)
        {
            MapPoint current = queue.Dequeue();
            if (current.PointType == MapPointType.Elite)
                return true;

            foreach (MapPoint child in current.Children)
            {
                if (visited.Add(child))
                    queue.Enqueue(child);
            }
        }

        return false;
    }

    private static List<CardModel> GetUnlockedClassUncommonTemplates(Player player) =>
        player.Character.CardPool
            .GetUnlockedCards(player.UnlockState, player.RunState.CardMultiplayerConstraint)
            .Where(static card => card.Rarity == CardRarity.Uncommon)
            .OrderBy(static card => card.Type)
            .ThenBy(static card => card.Id.Entry, StringComparer.Ordinal)
            .ToList();

    public override bool IsAllowed(IRunState runState) =>
        runState.Act is Glory or ThingsJourney
        && HasReachableUpcomingElite(runState)
        && runState.Players.Any(static player =>
            !player.Creature.IsDead
            && GetUnlockedClassUncommonTemplates(player).Count > 0);

    public override IEnumerable<LocString> GameInfoOptions =>
        DepthsEventDefaults.DescribeOptions(this, "PICK_UNCOMMON", "TWO_REWARDS");

    protected override IReadOnlyList<EventOption> GenerateInitialOptions() =>
    [
        new EventOption(this, PickUncommonAsync, InitialOptionKey("PICK_UNCOMMON")),
        new EventOption(this, TwoRewardsAsync, InitialOptionKey("TWO_REWARDS")),
    ];

    private async Task PickUncommonAsync()
    {
        if (IsFinished || _settling)
            return;
        _settling = true;

        // Idempotently replace the very next Elite slot in this Act's native RoomSet so it
        // persists across Save/Load (SerializableRoomSet) and stays identical across all MP peers.
        Sts2VersionSeam.ForceNextEliteEncounter<ThingsVakuuRemnantElite>(EventOwner.RunState.Act);

        Player player = EventOwner;
        if (player.Creature.IsDead)
        {
            Finish("ABORTED.description");
            return;
        }

        List<CardModel> templates = GetUnlockedClassUncommonTemplates(player);
        if (templates.Count > 0)
        {
            List<CardCreationResult> offers = new(templates.Count);
            foreach (CardModel template in templates)
            {
                CardModel card = player.RunState.CreateCard(template, player);
                if (card.IsUpgradable)
                {
                    CardCmd.Upgrade(card, CardPreviewStyle.None);
                }

                offers.Add(new CardCreationResult(card));
            }

            var prefs = new CardSelectorPrefs(
                L10NLookup($"{Id.Entry}.pages.PICK_UNCOMMON.selectionScreenPrompt"),
                1);
            List<CardModel> chosen = (await CardSelectCmd.FromSimpleGridForRewards(
                new BlockingPlayerChoiceContext(),
                offers,
                player,
                prefs)).ToList();

            foreach (CardModel selected in chosen)
            {
                CardPileAddResult added = await CardPileCmd.Add(selected, PileType.Deck);
                CardCmd.PreviewCardPileAdd(added, 1.2f, CardPreviewStyle.EventLayout);
            }
        }

        Finish("PICK_UNCOMMON.description");
    }

    private async Task TwoRewardsAsync()
    {
        if (IsFinished || _settling)
            return;
        _settling = true;

        Player player = EventOwner;
        if (player.Creature.IsDead)
        {
            Finish("ABORTED.description");
            return;
        }

        List<Reward> rewards = new(CardRewardCount);
        for (int i = 0; i < CardRewardCount; i++)
        {
            CardCreationOptions options = CardCreationOptions.ForNonCombatWithDefaultOdds([player.Character.CardPool]);
            rewards.Add(new CardReward(options, CardsPerReward, player));
        }

        await RewardsCmd.OfferCustom(player, rewards);
        Finish("TWO_REWARDS.description");
    }

    private void Finish(string pageKey)
    {
        SetEventFinished(L10NLookup($"{Id.Entry}.pages.{pageKey}"));
    }
}
