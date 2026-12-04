using System;
using System.Collections.Generic;
using System.Linq;
using System.Runtime.CompilerServices;
using System.Threading.Tasks;
using MegaCrit.Sts2.Core.CardSelection;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.Entities.Players;
using MegaCrit.Sts2.Core.Events;
using MegaCrit.Sts2.Core.Factories;
using MegaCrit.Sts2.Core.Hooks;
using MegaCrit.Sts2.Core.HoverTips;
using MegaCrit.Sts2.Core.Localization;
using MegaCrit.Sts2.Core.Localization.DynamicVars;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Nodes.CommonUi;
using MegaCrit.Sts2.Core.Rewards;
using MegaCrit.Sts2.Core.Runs;
using STS2_Things.Core.Models;

namespace STS2_Things.Events;

/// <summary>
/// Underdocks &amp; Act 3 Journey Railway dual-pool shared event: 「漂流邮筒 / The Sunken Postbox」.
/// Pure vanilla 2-option design:
/// - Multiplayer (&gt;= 2 players):
///   - EXCHANGE_BOTTLES: Every alive player with an eligible card picks 1 card; once all participants submit
///     via native PlayerChoiceSynchronizer, cards pass clockwise around the table, auto-upgrading cross-class cards.
///   - TAKE_SATCHEL: Everyone gains 50 Gold + 1 random out-of-combat potion (+35 Gold if potion procurement blocked).
/// - Single-player:
///   - SWAP_BOTTLE: Remove 1 chosen non-basic card to claim a concrete pre-rolled Upgraded cross-class Rare card.
///   - TAKE_SATCHEL: Gain 50 Gold + 1 random out-of-combat potion.
/// </summary>
public sealed class ThingsSunkenPostbox : ThingsEventModel
{
    public const int SatchelGold = 50;
    public const int PotionBlockedGoldFallback = 35;

    private static readonly ConditionalWeakTable<IRunState, PostboxRoomCoordinator> RoomCoordinators = new();

    private CardModel? _soloBottleCard;
    private bool _soloRolled;
    private bool _settling;

    public override bool IsShared => true;

    public CardModel? SoloBottleCard => _soloBottleCard;

    protected override void AfterCloned()
    {
        base.AfterCloned();
        _soloBottleCard = null;
        _soloRolled = false;
        _settling = false;
    }

    protected override IEnumerable<DynamicVar> CanonicalVars =>
    [
        new GoldVar("SatchelGold", SatchelGold),
        new GoldVar("PotionFallbackGold", PotionBlockedGoldFallback),
        new StringVar("BottleCard"),
        new StringVar("ReceivedCard"),
    ];

    public override bool IsAllowed(IRunState runState) =>
        runState.Players.Any(static player => !player.Creature.IsDead);

    public override IEnumerable<LocString> GameInfoOptions =>
        DepthsEventDefaults.DescribeOptions(this, "SWAP_BOTTLE", "TAKE_SATCHEL");

    private static bool CanDonateMultiplayer(CardModel card) =>
        card.IsRemovable
        && card.Type is CardType.Attack or CardType.Skill or CardType.Power;

    private static bool CanSwapSinglePlayer(CardModel card) =>
        card.IsRemovable
        && card.Rarity != CardRarity.Basic
        && card.Type is CardType.Attack or CardType.Skill or CardType.Power;

    private static List<Player> GetMultiplayerEligiblePlayers(IRunState runState) =>
        runState.Players
            .Where(static p => !p.Creature.IsDead && p.Deck.Cards.Any(CanDonateMultiplayer))
            .ToList();

    protected override Task BeforeEventStarted(bool isPreFinished)
    {
        if (!isPreFinished)
            EnsureSoloOfferRolled();
        return Task.CompletedTask;
    }

    public override void CalculateVars()
    {
        if (Owner == null)
            return;
        EnsureSoloOfferRolled();
    }

    private void EnsureSoloOfferRolled()
    {
        if (Owner == null || EventOwner.RunState.Players.Count > 1)
            return;

        if (!_soloRolled)
        {
            _soloRolled = true;
            List<CardModel> candidates = [];
            foreach (CharacterModel character in ModelDb.AllCharacters)
            {
                if (character.Id == EventOwner.Character.Id)
                    continue;
                foreach (CardModel card in character.CardPool.GetUnlockedCards(
                             EventOwner.UnlockState,
                             EventOwner.RunState.CardMultiplayerConstraint))
                {
                    if (card.Rarity == CardRarity.Rare
                        && card.Type is CardType.Attack or CardType.Skill or CardType.Power)
                    {
                        candidates.Add(card);
                    }
                }
            }

            if (candidates.Count > 0 && Rng.NextItem(candidates) is { } picked)
            {
                CardModel created = EventOwner.RunState.CreateCard(picked, EventOwner);
                if (created.IsUpgradable)
                    CardCmd.Upgrade(created);
                _soloBottleCard = created;
            }
        }

        ((StringVar)DynamicVars["BottleCard"]).StringValue = _soloBottleCard?.Title ?? string.Empty;
    }

    protected override IReadOnlyList<EventOption> GenerateInitialOptions()
    {
        bool isMultiplayer = EventOwner.RunState.Players.Count > 1;
        EventOption takeSatchel = new(this, TakeSatchelAsync, InitialOptionKey("TAKE_SATCHEL"));

        if (isMultiplayer)
        {
            // Shared option lock state must be 100% identical across all peers.
            bool canExchange = GetMultiplayerEligiblePlayers(EventOwner.RunState).Count >= 2;
            EventOption exchange = new(
                this,
                canExchange ? ExchangeBottlesMultiplayerAsync : null,
                InitialOptionKey(canExchange ? "EXCHANGE_BOTTLES" : "EXCHANGE_BOTTLES_LOCKED"));
            return [exchange, takeSatchel];
        }

        EnsureSoloOfferRolled();
        bool canSwap = _soloBottleCard != null && EventOwner.Deck.Cards.Any(CanSwapSinglePlayer);
        IHoverTip[] cardTips = _soloBottleCard != null
            ? [HoverTipFactory.FromCard(_soloBottleCard)]
            : Array.Empty<IHoverTip>();
        EventOption swap = new(
            this,
            canSwap ? SwapBottleSoloAsync : null,
            InitialOptionKey(canSwap ? "SWAP_BOTTLE" : "SWAP_BOTTLE_LOCKED"),
            cardTips);
        return [swap, takeSatchel];
    }

    private bool BeginSettlement()
    {
        if (IsFinished || _settling || EventOwner.Creature.IsDead)
            return false;
        _settling = true;
        return true;
    }

    private async Task SwapBottleSoloAsync()
    {
        if (!BeginSettlement())
            return;

        Player player = EventOwner;
        if (_soloBottleCard == null || !player.Deck.Cards.Any(CanSwapSinglePlayer))
        {
            _settling = false;
            SetEventState(InitialDescription, GenerateInitialOptions());
            return;
        }

        CardModel? removed = (await CardSelectCmd.FromDeckForRemoval(
            player,
            new CardSelectorPrefs(L10NLookup($"{Id.Entry}.selectionPrompt"), 1)
            {
                Cancelable = true,
                RequireManualConfirmation = true,
            },
            CanSwapSinglePlayer)).FirstOrDefault();

        if (removed == null || player.Creature.IsDead || !player.Deck.Cards.Contains(removed))
        {
            _settling = false;
            if (player.Creature.IsDead)
                Finish("TAKE_SATCHEL");
            else
                SetEventState(InitialDescription, GenerateInitialOptions());
            return;
        }

        await CardPileCmd.RemoveFromDeck(removed);
        CardPileAddResult added = await CardPileCmd.Add(_soloBottleCard, PileType.Deck);
        CardCmd.PreviewCardPileAdd(added, 1.3f, CardPreviewStyle.EventLayout);
        ((StringVar)DynamicVars["ReceivedCard"]).StringValue = _soloBottleCard.Title;
        Finish("SWAP_BOTTLE");
    }

    private async Task ExchangeBottlesMultiplayerAsync()
    {
        if (!BeginSettlement())
            return;

        Player player = EventOwner;
        IRunState runState = player.RunState;
        List<Player> eligible = GetMultiplayerEligiblePlayers(runState);
        int myIndex = eligible.IndexOf(player);
        if (eligible.Count < 2 || myIndex < 0)
        {
            Finish("EXCHANGE_SKIP");
            return;
        }

        PostboxRoomCoordinator coordinator = RoomCoordinators.GetValue(runState, static _ => new PostboxRoomCoordinator());
        ExchangeRound round = coordinator.GetOrCreateRound(runState.TotalFloor, eligible);

        CardModel? donated = (await CardSelectCmd.FromDeckForRemoval(
            player,
            new CardSelectorPrefs(L10NLookup($"{Id.Entry}.selectionPrompt"), 1)
            {
                Cancelable = false,
                RequireManualConfirmation = true,
            },
            CanDonateMultiplayer)).FirstOrDefault();

        // Fallback to first eligible card if selection was forcefully aborted so teammates never deadlock.
        donated ??= player.Deck.Cards.FirstOrDefault(CanDonateMultiplayer);

        PostboxSubmission? submission = donated != null
            ? new PostboxSubmission(player, donated, donated.CanonicalInstance, donated.CurrentUpgradeLevel)
            : null;
        await round.SubmitAndAwaitAllAsync(player.NetId, submission);

        if (player.Creature.IsDead)
        {
            Finish("EXCHANGE_SKIP");
            return;
        }

        if (donated != null && player.Deck.Cards.Contains(donated))
            await CardPileCmd.RemoveFromDeck(donated);

        PostboxSubmission? incoming = round.ResolveIncomingFor(player.NetId);
        if (incoming != null)
        {
            CardModel received = runState.CreateCard(incoming.CanonicalCard, player);
            int targetUpgrades = incoming.UpgradeLevel;
            if (incoming.Donor.Character.Id != player.Character.Id)
                targetUpgrades = Math.Max(targetUpgrades, 1);

            for (int u = 0; u < targetUpgrades && received.IsUpgradable; u++)
                CardCmd.Upgrade(received);

            CardPileAddResult added = await CardPileCmd.Add(received, PileType.Deck);
            CardCmd.PreviewCardPileAdd(added, 1.3f, CardPreviewStyle.EventLayout);
            ((StringVar)DynamicVars["ReceivedCard"]).StringValue = received.Title;
            Finish("EXCHANGE_BOTTLES");
        }
        else
        {
            Finish("EXCHANGE_SKIP");
        }
    }

    private async Task TakeSatchelAsync()
    {
        if (!BeginSettlement())
            return;

        Player player = EventOwner;
        await PlayerCmd.GainGold(SatchelGold, player);
        PotionModel potion = PotionFactory.CreateRandomPotionOutOfCombat(player, Rng).ToMutable();
        if (!Hook.ShouldProcurePotion(player.RunState, player.Creature.CombatState, potion, player))
        {
            await PlayerCmd.GainGold(PotionBlockedGoldFallback, player);
        }
        else if (player.HasOpenPotionSlots)
        {
            await PotionCmd.TryToProcure(potion, player);
        }
        else
        {
            await RewardsCmd.OfferCustom(player, [new PotionReward(potion, player)]);
        }

        Finish("TAKE_SATCHEL");
    }

    private void Finish(string pageKey)
    {
        LocString desc = L10NLookup($"{Id.Entry}.pages.{pageKey}.description");
        DynamicVars.AddTo(desc);
        SetEventFinished(desc);
    }

    private sealed record PostboxSubmission(Player Donor, CardModel OriginalCard, CardModel CanonicalCard, int UpgradeLevel);

    private sealed class PostboxRoomCoordinator
    {
        private readonly object _gate = new();
        private int _floor = int.MinValue;
        private ExchangeRound? _round;

        public ExchangeRound GetOrCreateRound(int floor, IReadOnlyList<Player> eligible)
        {
            lock (_gate)
            {
                if (_round == null || _floor != floor || _round.IsCompleted)
                {
                    _floor = floor;
                    _round = new ExchangeRound(eligible.Select(static p => p.NetId).ToArray());
                }

                return _round;
            }
        }
    }

    private sealed class ExchangeRound
    {
        private readonly object _gate = new();
        private readonly ulong[] _order;
        private readonly Dictionary<ulong, PostboxSubmission?> _submissions = new();
        private readonly TaskCompletionSource<bool> _allSubmitted =
            new(TaskCreationOptions.RunContinuationsAsynchronously);

        public ExchangeRound(ulong[] participantOrder)
        {
            _order = participantOrder;
        }

        public bool IsCompleted => _allSubmitted.Task.IsCompleted;

        public Task SubmitAndAwaitAllAsync(ulong playerNetId, PostboxSubmission? submission)
        {
            lock (_gate)
            {
                _submissions[playerNetId] = submission;
                if (_submissions.Count >= _order.Length)
                    _allSubmitted.TrySetResult(true);
            }

            return _allSubmitted.Task;
        }

        public PostboxSubmission? ResolveIncomingFor(ulong receiverNetId)
        {
            lock (_gate)
            {
                List<ulong> active = _order
                    .Where(id => _submissions.TryGetValue(id, out PostboxSubmission? sub) && sub != null)
                    .ToList();
                int idx = active.IndexOf(receiverNetId);
                if (idx < 0 || active.Count < 2)
                    return null;
                ulong donorId = active[(idx - 1 + active.Count) % active.Count];
                return _submissions[donorId];
            }
        }
    }
}
