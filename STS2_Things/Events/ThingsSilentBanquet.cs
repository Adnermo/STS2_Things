using System;
using System.Collections.Generic;
using System.Linq;
using System.Runtime.CompilerServices;
using System.Threading.Tasks;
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
using MegaCrit.Sts2.Core.Models.Relics;
using MegaCrit.Sts2.Core.Runs;
using STS2_Things.Core.Models;

namespace STS2_Things.Events;

/// <summary>
/// All-Act multiplayer-exclusive secret Prisoner's Dilemma event: 「沉默分饼桌 / The Silent Banquet」.
/// Uses <c>IsShared =&gt; false</c> so teammates NEVER see each other's live selection icons.
/// Every alive player's choice arrives on all peers via native <c>OptionIndexChosenMessage</c>;
/// a room-scoped barrier holds early choosers on a suspenseful waiting page (with 1 locked option
/// so <see cref="EventModel.IsFinished"/> remains false) until every alive player has chosen,
/// then simultaneously settles and reveals the full table ledger deterministically on every peer:
/// - 0 betrayers (Harmony): every player gains 1 Uncommon Relic (fallback +100g) + 60 Gold.
/// - 1 betrayer (Solo Betrayal): the lone betrayer steals 1 Rare Relic (fallback +150g) + 150 Gold;
///   honest players receive 15 Gold consolation.
/// - >= 2 betrayers (Table Flipped): every betrayer receives 0 Gold + vanilla <see cref="Shame"/> curse;
///   honest players steadily claim 90 Gold.
/// </summary>
public sealed class ThingsSilentBanquet : ThingsEventModel
{
    public const int HarmonyGold = 60;
    public const int SoloBetrayerGold = 150;
    public const int VictimGold = 15;
    public const int ClashHonestGold = 90;
    public const int UncommonFallbackGold = 100;
    public const int RareFallbackGold = 150;

    public enum BanquetChoice
    {
        Cooperate,
        Betray,
    }

    private static readonly ConditionalWeakTable<IRunState, BanquetRoomCoordinator> RoomCoordinators = new();

    private bool _settling;
    private BanquetChoice? _localChoice;
    private string _resolvedOutcomeKey = string.Empty;

    public override bool IsShared => false;

    public BanquetChoice? ChosenAction => _localChoice;

    public string ResolvedOutcomeKey => _resolvedOutcomeKey;

    protected override void AfterCloned()
    {
        base.AfterCloned();
        _settling = false;
        _localChoice = null;
        _resolvedOutcomeKey = string.Empty;
    }

    protected override IEnumerable<DynamicVar> CanonicalVars =>
    [
        new GoldVar("HarmonyGold", HarmonyGold),
        new GoldVar("BetrayGold", SoloBetrayerGold),
        new GoldVar("VictimGold", VictimGold),
        new GoldVar("HonestGold", ClashHonestGold),
        new StringVar("Ledger"),
    ];

    public override bool IsAllowed(IRunState runState) =>
        runState.Players.Count > 1
        && runState.Players.Count(static player => !player.Creature.IsDead) >= 2;

    public override IEnumerable<LocString> GameInfoOptions =>
        DepthsEventDefaults.DescribeOptions(this, "COOPERATE", "BETRAY");

    protected override IReadOnlyList<EventOption> GenerateInitialOptions() =>
    [
        new EventOption(this, () => SubmitChoiceAsync(BanquetChoice.Cooperate), InitialOptionKey("COOPERATE")),
        new EventOption(
            this,
            () => SubmitChoiceAsync(BanquetChoice.Betray),
            InitialOptionKey("BETRAY"),
            HoverTipFactory.FromCardWithCardHoverTips<Shame>()),
    ];

    private bool BeginSettlement()
    {
        if (IsFinished || _settling || EventOwner.Creature.IsDead)
            return false;
        _settling = true;
        return true;
    }

    private async Task SubmitChoiceAsync(BanquetChoice choice)
    {
        if (!BeginSettlement())
            return;

        _localChoice = choice;
        Player player = EventOwner;
        IRunState runState = player.RunState;
        List<Player> alivePlayers = runState.Players
            .Where(static p => !p.Creature.IsDead)
            .ToList();

        if (alivePlayers.Count < 2)
        {
            await PlayerCmd.GainGold(HarmonyGold, player);
            _resolvedOutcomeKey = "REVEAL_HARMONY";
            ((StringVar)DynamicVars["Ledger"]).StringValue = FormatSingleEntry(player, 0, runState.Players, choice);
            Finish(_resolvedOutcomeKey);
            return;
        }

        BanquetRoomCoordinator coordinator = RoomCoordinators.GetOrCreateValue(runState);
        int roomKey = runState.CurrentActIndex * 10000 + runState.TotalFloor;
        BanquetRound round = coordinator.GetOrCreateRound(roomKey, alivePlayers);

        Task<IReadOnlyDictionary<ulong, BanquetChoice>> waitTask = round.SubmitAndAwaitAllAsync(player.NetId, choice);
        if (!waitTask.IsCompleted)
        {
            // Keep IsFinished == false by presenting 1 locked suspense option while teammates pick secretly.
            LocString waitingDesc = L10NLookup($"{Id.Entry}.pages.WAITING.description");
            DynamicVars.AddTo(waitingDesc);
            SetEventState(
                waitingDesc,
                [new EventOption(this, null, $"{Id.Entry}.pages.WAITING.options.WAIT_LOCKED")]);
        }

        IReadOnlyDictionary<ulong, BanquetChoice> allChoices = await waitTask;
        int betrayerCount = allChoices.Values.Count(static c => c == BanquetChoice.Betray);
        ((StringVar)DynamicVars["Ledger"]).StringValue = BuildLedger(alivePlayers, runState.Players, allChoices);

        if (betrayerCount == 0)
        {
            await GrantRelicOrGoldAsync(player, RelicRarity.Uncommon, UncommonFallbackGold);
            await PlayerCmd.GainGold(HarmonyGold, player);
            _resolvedOutcomeKey = "REVEAL_HARMONY";
        }
        else if (betrayerCount == 1)
        {
            if (choice == BanquetChoice.Betray)
            {
                await GrantRelicOrGoldAsync(player, RelicRarity.Rare, RareFallbackGold);
                await PlayerCmd.GainGold(SoloBetrayerGold, player);
                _resolvedOutcomeKey = "REVEAL_BETRAYER_WIN";
            }
            else
            {
                await PlayerCmd.GainGold(VictimGold, player);
                _resolvedOutcomeKey = "REVEAL_VICTIM";
            }
        }
        else
        {
            if (choice == BanquetChoice.Betray)
            {
                await CardPileCmd.AddCurseToDeck<Shame>(player);
                _resolvedOutcomeKey = "REVEAL_CLASH_BETRAYER";
            }
            else
            {
                await PlayerCmd.GainGold(ClashHonestGold, player);
                _resolvedOutcomeKey = "REVEAL_CLASH_HONEST";
            }
        }

        Finish(_resolvedOutcomeKey);
    }

    private static async Task GrantRelicOrGoldAsync(Player player, RelicRarity rarity, int fallbackGold)
    {
        RelicModel pulled = RelicFactory.PullNextRelicFromFront(
            player,
            rarity,
            candidate => player.Relics.All(owned => owned.Id != candidate.Id));
        if (pulled is Circlet)
            await PlayerCmd.GainGold(fallbackGold, player);
        else
            await RelicCmd.Obtain(pulled.ToMutable(), player);
    }

    private string BuildLedger(
        IReadOnlyList<Player> alivePlayers,
        IReadOnlyList<Player> allPlayers,
        IReadOnlyDictionary<ulong, BanquetChoice> choices)
    {
        string separator = L10NLookup($"{Id.Entry}.ledger.SEPARATOR").GetFormattedText();
        List<string> lines = [];
        for (int i = 0; i < alivePlayers.Count; i++)
        {
            Player p = alivePlayers[i];
            int slotIndex = 0;
            for (int s = 0; s < allPlayers.Count; s++)
            {
                if (allPlayers[s].NetId == p.NetId)
                {
                    slotIndex = s;
                    break;
                }
            }

            BanquetChoice ch = choices.TryGetValue(p.NetId, out BanquetChoice recorded)
                ? recorded
                : BanquetChoice.Cooperate;
            lines.Add(FormatSingleEntry(p, slotIndex, allPlayers, ch));
        }

        return string.Join(separator, lines);
    }

    private string FormatSingleEntry(Player player, int slotIndex, IReadOnlyList<Player> allPlayers, BanquetChoice choice)
    {
        string charName = player.Character.Title.GetFormattedText();
        bool duplicateClass = allPlayers.Count(p => p.Character.Id == player.Character.Id) > 1;
        string displayName = duplicateClass ? $"{charName} #{slotIndex + 1}" : charName;

        string choiceKey = choice == BanquetChoice.Cooperate ? "COOPERATE" : "BETRAY";
        LocString entry = L10NLookup($"{Id.Entry}.ledger.{choiceKey}");
        entry.Add(new StringVar("Player", displayName));
        return entry.GetFormattedText();
    }

    private void Finish(string pageKey)
    {
        LocString desc = L10NLookup($"{Id.Entry}.pages.{pageKey}.description");
        DynamicVars.AddTo(desc);
        SetEventFinished(desc);
    }

    private sealed class BanquetRoomCoordinator
    {
        private readonly object _gate = new();
        private int _roomKey = int.MinValue;
        private BanquetRound? _round;

        public BanquetRound GetOrCreateRound(int roomKey, IReadOnlyList<Player> alivePlayers)
        {
            lock (_gate)
            {
                if (_round == null || _roomKey != roomKey || _round.IsCompleted)
                {
                    _roomKey = roomKey;
                    _round = new BanquetRound(alivePlayers.Select(static p => p.NetId).ToArray());
                }

                return _round;
            }
        }
    }

    private sealed class BanquetRound
    {
        private readonly object _gate = new();
        private readonly ulong[] _participants;
        private readonly Dictionary<ulong, BanquetChoice> _choices = new();
        private readonly TaskCompletionSource<IReadOnlyDictionary<ulong, BanquetChoice>> _allSubmitted =
            new(TaskCreationOptions.RunContinuationsAsynchronously);

        public BanquetRound(ulong[] participants)
        {
            _participants = participants;
        }

        public bool IsCompleted => _allSubmitted.Task.IsCompleted;

        public Task<IReadOnlyDictionary<ulong, BanquetChoice>> SubmitAndAwaitAllAsync(ulong netId, BanquetChoice choice)
        {
            lock (_gate)
            {
                _choices[netId] = choice;
                if (_participants.All(_choices.ContainsKey))
                {
                    Dictionary<ulong, BanquetChoice> snapshot = new(_choices);
                    _allSubmitted.TrySetResult(snapshot);
                }
            }

            return _allSubmitted.Task;
        }
    }
}
