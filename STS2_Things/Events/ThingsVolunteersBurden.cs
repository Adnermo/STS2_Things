using System;
using System.Collections.Generic;
using System.Linq;
using System.Runtime.CompilerServices;
using System.Threading.Tasks;
using HarmonyLib;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Gold;
using MegaCrit.Sts2.Core.Entities.Multiplayer;
using MegaCrit.Sts2.Core.Entities.Players;
using MegaCrit.Sts2.Core.Entities.Relics;
using MegaCrit.Sts2.Core.Events;
using MegaCrit.Sts2.Core.HoverTips;
using MegaCrit.Sts2.Core.Localization;
using MegaCrit.Sts2.Core.Localization.DynamicVars;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Models.Cards;
using MegaCrit.Sts2.Core.Models.RelicPools;
using MegaCrit.Sts2.Core.Models.Relics;
using MegaCrit.Sts2.Core.Multiplayer.Game;
using MegaCrit.Sts2.Core.Multiplayer.Game.Lobby;
using MegaCrit.Sts2.Core.Random;
using MegaCrit.Sts2.Core.Runs;
using STS2_Things.Core.Models;

namespace STS2_Things.Events;

/// <summary>
/// Shared All-Act multiplayer-only secret Volunteer's Dilemma event: 「烫手诅咒盒 / The Volunteer's Burden」.
/// Uses <c>IsShared =&gt; false</c> so teammates never see live selection icons, holding early choosers on a
/// locked waiting page until every alive player commits, then revealing the full ledger simultaneously.
/// Per user customization, EVERY player sees the EXACT concrete Rare Relic awaiting them (<c>{MyRelic}</c> +
/// HoverTips), AND <c>{TeamRelics}</c> lists every alive teammate's concrete previewed Rare Relic upfront.
/// - VOLUNTEER: 1 volunteer (chosen deterministically by room RNG) loses 10 Max HP, adds Regret + Clumsy,
///   gains 150 + 40 * subsidizers Gold, and receives their exact <c>{MyRelic}</c>. Unchosen volunteers are
///   spared the penalties and still receive their <c>{MyRelic}</c>!
/// - SUBSIDIZE (locked if Gold &lt; 40): If &gt;=1 volunteer, pay 40 Gold and obtain <c>{MyRelic}</c>; if 0 volunteers, pay 0 Gold and get nothing.
/// - FREELOAD: If &gt;=1 volunteer, obtain <c>{MyRelic}</c> for free; if 0 volunteers, get nothing.
/// </summary>
public sealed class ThingsVolunteersBurden : ThingsEventModel
{
    public const int HeroMaxHpLoss = 10;
    public const int HeroBaseGold = 150;
    public const int SubsidyAmount = 40;
    public const int FallbackRareGold = 150;

    public enum BurdenChoice
    {
        Volunteer,
        Subsidize,
        Freeload,
    }

    private static readonly ConditionalWeakTable<IRunState, BurdenRoomCoordinator> RoomCoordinators = new();

    private RelicModel? _myRelicPreview;
    private BurdenChoice? _localChoice;
    private string _resolvedOutcomeKey = string.Empty;
    private bool _settling;
    private BurdenRound? _activeRound;

    public override bool IsShared => false;

    public RelicModel? MyRelicPreview => _myRelicPreview;

    public BurdenChoice? ChosenAction => _localChoice;

    public string ResolvedOutcomeKey => _resolvedOutcomeKey;

    protected override void DeepCloneFields()
    {
        base.DeepCloneFields();
        _activeRound = null;
    }

    protected override void AfterCloned()
    {
        base.AfterCloned();
        _myRelicPreview = null;
        _localChoice = null;
        _resolvedOutcomeKey = string.Empty;
        _settling = false;
        _activeRound = null;
    }

    protected override void OnEventFinished()
    {
        base.OnEventFinished();
        if (!IsFinished)
            _activeRound?.AbortAndDetach();
        _activeRound = null;
    }

    internal static void OnRunCleanUp(RunManager runManager)
    {
        if (runManager.DebugOnlyGetState() is { } state &&
            RoomCoordinators.TryGetValue(state, out BurdenRoomCoordinator? coordinator))
        {
            coordinator.AbortActiveRound();
            RoomCoordinators.Remove(state);
        }
    }

    private static bool IsRunTearingDown(IRunState runState) =>
        RunManager.Instance is { } rm &&
        (rm.IsCleaningUp || !rm.IsInProgress || (rm.DebugOnlyGetState() is { } active && !ReferenceEquals(active, runState)));

    protected override IEnumerable<DynamicVar> CanonicalVars =>
    [
        new MaxHpVar(HeroMaxHpLoss),
        new GoldVar("HeroGold", HeroBaseGold),
        new GoldVar("Subsidy", SubsidyAmount),
        new GoldVar("TotalHeroGold", HeroBaseGold),
        new StringVar("MyRelic"),
        new StringVar("TeamRelics"),
        new StringVar("HeroName"),
        new StringVar("Ledger"),
    ];

    public override bool IsAllowed(IRunState runState) =>
        runState.Players.Count > 1
        && runState.Players.Count(static player => !player.Creature.IsDead) >= 2;

    public override IEnumerable<LocString> GameInfoOptions =>
        DepthsEventDefaults.DescribeOptions(this, "VOLUNTEER", "SUBSIDIZE", "FREELOAD");

    protected override Task BeforeEventStarted(bool isPreFinished)
    {
        if (!isPreFinished)
            EnsureRelicPreviews();
        return Task.CompletedTask;
    }

    public override void CalculateVars()
    {
        if (Owner == null)
            return;
        EnsureRelicPreviews();
    }

    private static int GetRoomKey(IRunState runState)
    {
        int row = runState.CurrentMapCoord?.row ?? 0;
        int col = runState.CurrentMapCoord?.col ?? 0;
        return runState.CurrentActIndex * 100000 + runState.TotalFloor * 100 + row * 10 + col;
    }

    private BurdenRound GetActiveRound(IRunState runState)
    {
        List<Player> alivePlayers = runState.Players
            .Where(static p => !p.Creature.IsDead)
            .ToList();
        BurdenRoomCoordinator coordinator = RoomCoordinators.GetOrCreateValue(runState);
        return coordinator.GetOrCreateRound(GetRoomKey(runState), runState, alivePlayers, EventOwner.NetId, this);
    }

    public IReadOnlyDictionary<ulong, RelicModel> GetTeamPreviewRelics()
    {
        EnsureRelicPreviews();
        return GetActiveRound(EventOwner.RunState).AssignedRelics;
    }

    private void EnsureRelicPreviews()
    {
        if (Owner == null)
            return;

        Player player = EventOwner;
        IRunState runState = player.RunState;
        BurdenRound round = GetActiveRound(runState);

        RelicModel canonicalMine = round.AssignedRelics.TryGetValue(player.NetId, out RelicModel? assigned)
            ? assigned
            : ModelDb.Relic<Circlet>();
        if (_myRelicPreview == null || _myRelicPreview.Id != canonicalMine.Id)
        {
            _myRelicPreview = canonicalMine.ToMutable();
            _myRelicPreview.Owner = player;
        }

        ((StringVar)DynamicVars["MyRelic"]).StringValue = _myRelicPreview.Title.GetFormattedText();

        List<Player> alivePlayers = runState.Players.Where(static p => !p.Creature.IsDead).ToList();
        string separator = L10NLookup($"{Id.Entry}.ledger.TEAM_RELIC_SEPARATOR").GetFormattedText();
        List<string> teamLines = [];
        foreach (Player p in alivePlayers)
        {
            RelicModel relic = round.AssignedRelics.TryGetValue(p.NetId, out RelicModel? found)
                ? found
                : ModelDb.Relic<Circlet>();
            LocString item = L10NLookup($"{Id.Entry}.ledger.TEAM_RELIC_ITEM");
            item.Add(new StringVar("Player", FormatPlayerName(p, runState.Players)));
            item.Add(new StringVar("Relic", relic.Title.GetFormattedText()));
            teamLines.Add(item.GetFormattedText());
        }

        ((StringVar)DynamicVars["TeamRelics"]).StringValue = string.Join(separator, teamLines);
    }

    protected override IReadOnlyList<EventOption> GenerateInitialOptions()
    {
        EnsureRelicPreviews();

        List<IHoverTip> relicTips = _myRelicPreview != null ? [.. _myRelicPreview.HoverTips] : [];

        List<IHoverTip> volunteerTips = [.. relicTips];
        volunteerTips.Add(HoverTipFactory.FromCard<Regret>());
        volunteerTips.Add(HoverTipFactory.FromCard<Clumsy>());
        EventOption volunteerOption = new EventOption(
                this,
                () => SubmitChoiceAsync(BurdenChoice.Volunteer),
                InitialOptionKey("VOLUNTEER"),
                volunteerTips)
            .ThatDecreasesMaxHp(HeroMaxHpLoss);

        bool canSubsidize = EventOwner.Gold >= SubsidyAmount;
        EventOption subsidizeOption = new(
            this,
            canSubsidize ? () => SubmitChoiceAsync(BurdenChoice.Subsidize) : null,
            InitialOptionKey(canSubsidize ? "SUBSIDIZE" : "SUBSIDIZE_LOCKED"),
            relicTips);

        EventOption freeloadOption = new(
            this,
            () => SubmitChoiceAsync(BurdenChoice.Freeload),
            InitialOptionKey("FREELOAD"),
            relicTips);

        return [volunteerOption, subsidizeOption, freeloadOption];
    }

    private bool BeginSettlement()
    {
        if (IsFinished || _settling || EventOwner.Creature.IsDead)
            return false;
        _settling = true;
        return true;
    }

    private async Task SubmitChoiceAsync(BurdenChoice choice)
    {
        if (!BeginSettlement())
            return;

        EnsureRelicPreviews();
        Player player = EventOwner;
        IRunState runState = player.RunState;
        if (choice == BurdenChoice.Subsidize && player.Gold < SubsidyAmount)
        {
            _settling = false;
            LocString desc = InitialDescription;
            DynamicVars.AddTo(desc);
            SetEventState(desc, GenerateInitialOptions());
            return;
        }

        _localChoice = choice;
        List<Player> alivePlayers = runState.Players.Where(static p => !p.Creature.IsDead).ToList();
        if (alivePlayers.Count < 2)
        {
            RelicModel soloRelic = _myRelicPreview ?? ModelDb.Relic<Circlet>();
            await GrantAssignedRelicAsync(player, soloRelic);
            string soloName = FormatPlayerName(player, runState.Players);
            ((StringVar)DynamicVars["HeroName"]).StringValue = soloName;
            LocString soloEntry = L10NLookup($"{Id.Entry}.ledger.TEAM_RELIC_ITEM");
            soloEntry.Add(new StringVar("Player", soloName));
            soloEntry.Add(new StringVar("Relic", soloRelic.Title.GetFormattedText()));
            ((StringVar)DynamicVars["Ledger"]).StringValue = soloEntry.GetFormattedText();
            _resolvedOutcomeKey = "REVEAL_SOLO";
            Finish(_resolvedOutcomeKey);
            return;
        }

        BurdenRound round = GetActiveRound(runState);
        _activeRound = round;
        Task<BurdenRoundResult> waitTask = round.SubmitAndAwaitAllAsync(player.NetId, choice);
        if (!waitTask.IsCompleted)
        {
            LocString waitingDesc = L10NLookup($"{Id.Entry}.pages.WAITING.description");
            DynamicVars.AddTo(waitingDesc);
            SetEventState(
                waitingDesc,
                [new EventOption(this, null, $"{Id.Entry}.pages.WAITING.options.WAIT_LOCKED")]);
        }

        BurdenRoundResult roundResult = await waitTask;
        await EnsureMainThreadAsync();
        if (IsRunTearingDown(runState))
            return;
        if (roundResult.IsAborted)
        {
            _settling = false;
            _localChoice = null;
            _activeRound = null;
            if (!IsFinished && IsActiveInEventSynchronizer())
            {
                LocString desc = InitialDescription;
                DynamicVars.AddTo(desc);
                SetEventState(desc, GenerateInitialOptions());
            }
            return;
        }

        IReadOnlyDictionary<ulong, BurdenChoice> allChoices = roundResult.Choices;

        List<Player> volunteers = alivePlayers
            .Where(p => allChoices.TryGetValue(p.NetId, out BurdenChoice c) && c == BurdenChoice.Volunteer)
            .ToList();
        int subsidizerCount = alivePlayers
            .Count(p => allChoices.TryGetValue(p.NetId, out BurdenChoice c) && c == BurdenChoice.Subsidize);

        ulong? heroNetId = null;
        string heroName = "—";
        if (volunteers.Count > 0)
        {
            int row = runState.CurrentMapCoord?.row ?? 0;
            int col = runState.CurrentMapCoord?.col ?? 0;
            Rng heroRng = new(runState.Rng.Seed, $"volunteers_burden_hero_{runState.CurrentActIndex}_{runState.TotalFloor}_{row}_{col}");
            Player hero = volunteers[heroRng.NextInt(volunteers.Count)];
            heroNetId = hero.NetId;
            heroName = FormatPlayerName(hero, runState.Players);
        }

        int totalHeroGold = HeroBaseGold + subsidizerCount * SubsidyAmount;
        DynamicVars["TotalHeroGold"].BaseValue = totalHeroGold;
        ((StringVar)DynamicVars["HeroName"]).StringValue = heroName;
        ((StringVar)DynamicVars["Ledger"]).StringValue = BuildLedger(alivePlayers, runState.Players, allChoices, round.AssignedRelics, heroNetId);

        if (heroNetId == null)
        {
            _resolvedOutcomeKey = "REVEAL_NONE_VOLUNTEERED";
            Finish(_resolvedOutcomeKey);
            return;
        }

        RelicModel assignedCanonical = round.AssignedRelics.TryGetValue(player.NetId, out RelicModel? found)
            ? found
            : ModelDb.Relic<Circlet>();

        if (player.NetId == heroNetId.Value)
        {
            await LoseEventOwnerMaxHpAsync(new MegaCrit.Sts2.Core.GameActions.Multiplayer.ThrowingPlayerChoiceContext(), HeroMaxHpLoss);
            if (!player.Creature.IsDead)
            {
                await CardPileCmd.AddCurseToDeck<Regret>(player);
                await CardPileCmd.AddCurseToDeck<Clumsy>(player);
                await PlayerCmd.GainGold(totalHeroGold, player);
                await GrantAssignedRelicAsync(player, assignedCanonical);
            }

            _resolvedOutcomeKey = "REVEAL_HERO";
        }
        else if (choice == BurdenChoice.Volunteer)
        {
            await GrantAssignedRelicAsync(player, assignedCanonical);
            _resolvedOutcomeKey = "REVEAL_SPARED_VOLUNTEER";
        }
        else if (choice == BurdenChoice.Subsidize)
        {
            int paid = Math.Min(SubsidyAmount, player.Gold);
            if (paid > 0)
                await PlayerCmd.LoseGold(paid, player, GoldLossType.Spent);
            await GrantAssignedRelicAsync(player, assignedCanonical);
            _resolvedOutcomeKey = "REVEAL_SUBSIDIZER_WIN";
        }
        else
        {
            await GrantAssignedRelicAsync(player, assignedCanonical);
            _resolvedOutcomeKey = "REVEAL_FREELOADER_WIN";
        }

        Finish(_resolvedOutcomeKey);
    }

    private static async Task GrantAssignedRelicAsync(Player player, RelicModel? relic)
    {
        if (relic == null || relic is Circlet)
        {
            await PlayerCmd.GainGold(FallbackRareGold, player);
            return;
        }

        RelicModel canonical = relic.IsMutable ? relic.CanonicalInstance : relic;
        await RelicCmd.Obtain(canonical.ToMutable(), player);
    }

    private string BuildLedger(
        IReadOnlyList<Player> alivePlayers,
        IReadOnlyList<Player> allPlayers,
        IReadOnlyDictionary<ulong, BurdenChoice> choices,
        IReadOnlyDictionary<ulong, RelicModel> assignedRelics,
        ulong? heroNetId)
    {
        string separator = L10NLookup($"{Id.Entry}.ledger.SEPARATOR").GetFormattedText();
        List<string> lines = [];
        foreach (Player p in alivePlayers)
        {
            if (!choices.TryGetValue(p.NetId, out BurdenChoice ch))
                continue;
            string key = ch switch
            {
                BurdenChoice.Volunteer => heroNetId == p.NetId ? "VOLUNTEER_HERO" : "VOLUNTEER_SPARED",
                BurdenChoice.Subsidize => heroNetId != null ? "SUBSIDIZE_PAID" : "SUBSIDIZE_REFUNDED",
                _ => heroNetId != null ? "FREELOAD_GAINED" : "FREELOAD_EMPTY",
            };
            RelicModel relic = assignedRelics.TryGetValue(p.NetId, out RelicModel? found)
                ? found
                : ModelDb.Relic<Circlet>();
            LocString entry = L10NLookup($"{Id.Entry}.ledger.{key}");
            entry.Add(new StringVar("Player", FormatPlayerName(p, allPlayers)));
            entry.Add(new StringVar("Relic", relic.Title.GetFormattedText()));
            entry.Add(new GoldVar("Subsidy", SubsidyAmount));
            lines.Add(entry.GetFormattedText());
        }

        return string.Join(separator, lines);
    }

    private static string FormatPlayerName(Player player, IReadOnlyList<Player> allPlayers)
    {
        int slotIndex = 0;
        for (int s = 0; s < allPlayers.Count; s++)
        {
            if (allPlayers[s].NetId == player.NetId)
            {
                slotIndex = s;
                break;
            }
        }

        string charName = player.Character.Title.GetFormattedText();
        bool duplicateClass = allPlayers.Count(p => p.Character.Id == player.Character.Id) > 1;
        return duplicateClass ? $"{charName} #{slotIndex + 1}" : charName;
    }

    private static Dictionary<ulong, RelicModel> RollDeterministicTeamRareRelics(
        IRunState runState,
        IReadOnlyList<Player> alivePlayers)
    {
        int row = runState.CurrentMapCoord?.row ?? 0;
        int col = runState.CurrentMapCoord?.col ?? 0;
        Rng rng = new(runState.Rng.Seed, $"volunteers_burden_relics_{runState.CurrentActIndex}_{runState.TotalFloor}_{row}_{col}");

        Dictionary<ulong, RelicModel> result = new();
        HashSet<ModelId> claimedAcrossTeam = [];

        foreach (Player p in alivePlayers)
        {
            List<RelicModel> allEligibleRare = p.Character.RelicPool
                .GetUnlockedRelics(p.UnlockState)
                .Concat(ModelDb.RelicPool<SharedRelicPool>().GetUnlockedRelics(p.UnlockState))
                .Where(r => r.Rarity == RelicRarity.Rare
                            && r is not Circlet
                            && r.IsAllowed(runState)
                            && p.Relics.All(owned => owned.Id != r.Id))
                .GroupBy(static r => r.Id)
                .Select(static g => g.First())
                .OrderBy(static r => r.Id.Entry)
                .ToList();

            List<RelicModel> distinctRare = allEligibleRare
                .Where(r => !claimedAcrossTeam.Contains(r.Id))
                .ToList();

            List<RelicModel> pool = distinctRare.Count > 0 ? distinctRare : allEligibleRare;
            if (pool.Count == 0)
            {
                pool = p.Character.RelicPool
                    .GetUnlockedRelics(p.UnlockState)
                    .Concat(ModelDb.RelicPool<SharedRelicPool>().GetUnlockedRelics(p.UnlockState))
                    .Where(r => r.Rarity == RelicRarity.Uncommon
                                && r is not Circlet
                                && r.IsAllowed(runState)
                                && p.Relics.All(owned => owned.Id != r.Id))
                    .GroupBy(static r => r.Id)
                    .Select(static g => g.First())
                    .OrderBy(static r => r.Id.Entry)
                    .ToList();
            }

            RelicModel picked = pool.Count > 0
                ? pool[rng.NextInt(pool.Count)]
                : ModelDb.Relic<Circlet>();
            result[p.NetId] = picked;
            claimedAcrossTeam.Add(picked.Id);
        }

        return result;
    }

    private void Finish(string pageKey)
    {
        if (IsFinished)
            return;
        LocString desc = L10NLookup($"{Id.Entry}.pages.{pageKey}.description");
        DynamicVars.AddTo(desc);
        SetEventFinished(desc);
    }

    private readonly record struct BurdenRoundResult(bool IsAborted, IReadOnlyDictionary<ulong, BurdenChoice> Choices);

    private sealed class BurdenRoomCoordinator
    {
        private readonly object _gate = new();
        private int _roomKey = int.MinValue;
        private BurdenRound? _round;

        public BurdenRound GetOrCreateRound(
            int roomKey,
            IRunState runState,
            IReadOnlyList<Player> alivePlayers,
            ulong ownerNetId,
            ThingsVolunteersBurden eventInstance)
        {
            BurdenRound? stale = null;
            BurdenRound current;
            lock (_gate)
            {
                if (_round == null || _roomKey != roomKey || _round.IsCompleted || _round.HasDifferentEventInstance(ownerNetId, eventInstance))
                {
                    if (_round != null && !_round.IsCompleted)
                        stale = _round;
                    _roomKey = roomKey;
                    _round = new BurdenRound(
                        alivePlayers.Select(static p => p.NetId).ToArray(),
                        RollDeterministicTeamRareRelics(runState, alivePlayers));
                }

                _round.BindEventInstance(ownerNetId, eventInstance);
                current = _round;
            }

            stale?.AbortAndDetach();
            return current;
        }

        public void AbortActiveRound()
        {
            BurdenRound? active;
            lock (_gate)
            {
                active = _round;
                _round = null;
            }

            active?.AbortAndDetach();
        }
    }

    private sealed class BurdenRound
    {
        private static readonly IReadOnlyDictionary<ulong, BurdenChoice> EmptyChoices = new Dictionary<ulong, BurdenChoice>();

        private readonly object _gate = new();
        private readonly HashSet<ulong> _waitingParticipants;
        private readonly Dictionary<ulong, WeakReference<ThingsVolunteersBurden>> _boundEvents = new();
        private readonly Dictionary<ulong, BurdenChoice> _choices = new();
        private readonly TaskCompletionSource<BurdenRoundResult> _allSubmitted =
            new(TaskCreationOptions.RunContinuationsAsynchronously);

        private bool _completed;
        private bool _hooksAttached;
        private RunLobby? _runLobby;
        private INetGameService? _netService;
        private INetHostGameService? _hostService;

        public BurdenRound(ulong[] participants, Dictionary<ulong, RelicModel> assignedRelics)
        {
            _waitingParticipants = new HashSet<ulong>(participants);
            AssignedRelics = assignedRelics;
        }

        public bool HasDifferentEventInstance(ulong ownerNetId, ThingsVolunteersBurden instance)
        {
            return _boundEvents.TryGetValue(ownerNetId, out WeakReference<ThingsVolunteersBurden>? existing)
                && existing.TryGetTarget(out ThingsVolunteersBurden? target)
                && !ReferenceEquals(target, instance);
        }

        public void BindEventInstance(ulong ownerNetId, ThingsVolunteersBurden instance)
        {
            _boundEvents[ownerNetId] = new WeakReference<ThingsVolunteersBurden>(instance);
        }

        public IReadOnlyDictionary<ulong, RelicModel> AssignedRelics { get; }

        public bool IsCompleted => _allSubmitted.Task.IsCompleted;

        public Task<BurdenRoundResult> SubmitAndAwaitAllAsync(ulong netId, BurdenChoice choice)
        {
            Dictionary<ulong, BurdenChoice>? snapshot = null;
            RunLobby? lobbyToDetach = null;
            INetGameService? netToDetach = null;
            INetHostGameService? hostToDetach = null;
            bool needHooks = false;

            lock (_gate)
            {
                if (_completed)
                    return _allSubmitted.Task;

                _choices[netId] = choice;
                if (!TryCompleteLocked(out snapshot, out lobbyToDetach, out netToDetach, out hostToDetach))
                    needHooks = !_hooksAttached;
            }

            if (snapshot != null)
            {
                DetachHooks(lobbyToDetach, netToDetach, hostToDetach);
                _allSubmitted.TrySetResult(new BurdenRoundResult(false, snapshot));
            }
            else if (needHooks)
            {
                EnsureHooksAttached();
            }

            return _allSubmitted.Task;
        }

        public void AbortAndDetach()
        {
            RunLobby? lobbyToDetach;
            INetGameService? netToDetach;
            INetHostGameService? hostToDetach;
            bool didAbort;

            lock (_gate)
            {
                didAbort = AbortLocked(out lobbyToDetach, out netToDetach, out hostToDetach);
            }

            if (didAbort)
            {
                DetachHooks(lobbyToDetach, netToDetach, hostToDetach);
                _allSubmitted.TrySetResult(new BurdenRoundResult(true, EmptyChoices));
            }
        }

        private void EnsureHooksAttached()
        {
            RunLobby? lobbyToAttach = null;
            INetGameService? netToAttach = null;
            INetHostGameService? hostToAttach = null;
            bool abortedBeforeAttach = false;

            lock (_gate)
            {
                if (_completed || _hooksAttached)
                    return;

                RunManager? runManager = RunManager.Instance;
                if (runManager != null && (runManager.IsCleaningUp || !runManager.IsInProgress))
                {
                    abortedBeforeAttach = AbortLocked(out _, out _, out _);
                }
                else
                {
                    INetGameService? netService = runManager?.NetService;
                    if (netService == null || !netService.Type.IsMultiplayer())
                        return;

                    if (!netService.IsConnected)
                    {
                        abortedBeforeAttach = AbortLocked(out _, out _, out _);
                    }
                    else
                    {
                        _hooksAttached = true;
                        _netService = netService;
                        netToAttach = netService;
                        if (netService is INetHostGameService hostService)
                        {
                            _hostService = hostService;
                            hostToAttach = hostService;
                        }

                        if (runManager?.RunLobby is { } lobby)
                        {
                            _runLobby = lobby;
                            lobbyToAttach = lobby;
                        }
                    }
                }
            }

            if (abortedBeforeAttach)
            {
                _allSubmitted.TrySetResult(new BurdenRoundResult(true, EmptyChoices));
                return;
            }

            if (netToAttach != null)
                netToAttach.Disconnected += OnLocalDisconnected;
            if (hostToAttach != null)
                hostToAttach.ClientDisconnected += OnHostClientDisconnected;
            if (lobbyToAttach != null)
            {
                lobbyToAttach.RemotePlayerDisconnected += OnRemotePlayerDisconnected;
                lobbyToAttach.LocalPlayerDisconnected += OnLobbyLocalDisconnected;
            }

            // Re-verify live connection and already-disconnected peers after subscribing so no disconnect is missed.
            Dictionary<ulong, BurdenChoice>? snapshot = null;
            RunLobby? lobbyToDetach = null;
            INetGameService? netToDetach = null;
            INetHostGameService? hostToDetach = null;
            bool didAbort = false;
            bool detachJustAttached = false;

            lock (_gate)
            {
                if (_completed)
                {
                    detachJustAttached = true;
                }
                else if (netToAttach != null && !netToAttach.IsConnected)
                {
                    didAbort = AbortLocked(out lobbyToDetach, out netToDetach, out hostToDetach);
                }
                else if (lobbyToAttach != null)
                {
                    if (lobbyToAttach.Players.Count == 0)
                    {
                        didAbort = AbortLocked(out lobbyToDetach, out netToDetach, out hostToDetach);
                    }
                    else
                    {
                        HashSet<ulong> connectedIds = [];
                        foreach (RunLobbyPlayer connected in lobbyToAttach.Players)
                            connectedIds.Add(connected.id);

                        _waitingParticipants.RemoveWhere(id => !connectedIds.Contains(id));
                        TryCompleteLocked(out snapshot, out lobbyToDetach, out netToDetach, out hostToDetach);
                    }
                }
            }

            if (detachJustAttached)
            {
                DetachHooks(lobbyToAttach, netToAttach, hostToAttach);
            }
            else if (didAbort)
            {
                DetachHooks(lobbyToDetach, netToDetach, hostToDetach);
                _allSubmitted.TrySetResult(new BurdenRoundResult(true, EmptyChoices));
            }
            else if (snapshot != null)
            {
                DetachHooks(lobbyToDetach, netToDetach, hostToDetach);
                _allSubmitted.TrySetResult(new BurdenRoundResult(false, snapshot));
            }
        }

        private void OnRemotePlayerDisconnected(ulong peerId) => HandlePeerDisconnected(peerId);

        private void OnHostClientDisconnected(ulong peerId, NetErrorInfo _) => HandlePeerDisconnected(peerId);

        private void OnLocalDisconnected(NetErrorInfo _) => AbortAndDetach();

        private void OnLobbyLocalDisconnected() => AbortAndDetach();

        private void HandlePeerDisconnected(ulong peerId)
        {
            Dictionary<ulong, BurdenChoice>? snapshot = null;
            RunLobby? lobbyToDetach = null;
            INetGameService? netToDetach = null;
            INetHostGameService? hostToDetach = null;

            lock (_gate)
            {
                if (_completed || !_waitingParticipants.Remove(peerId))
                    return;

                TryCompleteLocked(out snapshot, out lobbyToDetach, out netToDetach, out hostToDetach);
            }

            if (snapshot != null)
            {
                DetachHooks(lobbyToDetach, netToDetach, hostToDetach);
                _allSubmitted.TrySetResult(new BurdenRoundResult(false, snapshot));
            }
        }

        private bool TryCompleteLocked(
            out Dictionary<ulong, BurdenChoice>? snapshot,
            out RunLobby? lobbyToDetach,
            out INetGameService? netToDetach,
            out INetHostGameService? hostToDetach)
        {
            if (_completed || _choices.Count == 0 || !_waitingParticipants.All(_choices.ContainsKey))
            {
                snapshot = null;
                lobbyToDetach = null;
                netToDetach = null;
                hostToDetach = null;
                return false;
            }

            _completed = true;
            snapshot = new Dictionary<ulong, BurdenChoice>(_choices);
            TakeHooksLocked(out lobbyToDetach, out netToDetach, out hostToDetach);
            return true;
        }

        private bool AbortLocked(
            out RunLobby? lobbyToDetach,
            out INetGameService? netToDetach,
            out INetHostGameService? hostToDetach)
        {
            if (_completed)
            {
                lobbyToDetach = null;
                netToDetach = null;
                hostToDetach = null;
                return false;
            }

            _completed = true;
            TakeHooksLocked(out lobbyToDetach, out netToDetach, out hostToDetach);
            return true;
        }

        private void TakeHooksLocked(
            out RunLobby? lobbyToDetach,
            out INetGameService? netToDetach,
            out INetHostGameService? hostToDetach)
        {
            lobbyToDetach = _runLobby;
            netToDetach = _netService;
            hostToDetach = _hostService;
            _runLobby = null;
            _netService = null;
            _hostService = null;
        }

        private void DetachHooks(RunLobby? lobby, INetGameService? netService, INetHostGameService? hostService)
        {
            if (lobby != null)
            {
                lobby.RemotePlayerDisconnected -= OnRemotePlayerDisconnected;
                lobby.LocalPlayerDisconnected -= OnLobbyLocalDisconnected;
            }

            if (hostService != null)
                hostService.ClientDisconnected -= OnHostClientDisconnected;

            if (netService != null)
                netService.Disconnected -= OnLocalDisconnected;
        }
    }
}

[HarmonyPatch(typeof(RunManager), nameof(RunManager.CleanUp))]
internal static class ThingsVolunteersBurdenRunCleanUpPatch
{
    private static void Prefix(RunManager __instance)
        => ThingsVolunteersBurden.OnRunCleanUp(__instance);
}
