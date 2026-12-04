using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Gold;
using MegaCrit.Sts2.Core.Entities.Relics;
using MegaCrit.Sts2.Core.Events;
using MegaCrit.Sts2.Core.Factories;
using MegaCrit.Sts2.Core.HoverTips;
using MegaCrit.Sts2.Core.Localization;
using MegaCrit.Sts2.Core.Localization.DynamicVars;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Models.Relics;
using MegaCrit.Sts2.Core.Runs;
using STS2_Things.Acts;
using STS2_Things.Core.Models;

namespace STS2_Things.Events;

/// <summary>
/// Shared auction state-machine base for the dual Journey Shop-Relic auction events:
/// - <see cref="ThingsTrainAuction"/> (Journey Coastal Railway exclusive: 「头等车厢暗拍」)
/// - <see cref="ThingsCorridorAuction"/> (Journey Corridor exclusive: 「拱廊午夜竞拍」)
/// Exhibits 1 concrete <see cref="RelicRarity.Shop"/> relic (vanilla MerchantCost = 200g).
/// Opens at a low 15g starting bid and escalates cleanly across up to 6 rival counter-bids
/// (15 -> 45 -> 85 -> 135 -> 185 -> 235 -> 285g; rival raises 88% -> 85% -> 80% -> 72% -> 56% -> 30% -> 0%),
/// yielding an expected winning price of ~138.5g (generous bargain vs vanilla 200g shop pricing) with a 12% 15g steal chance,
/// ~75.9% chance to win at <= 185g, and zero gold spent if the player walks away before the hammer falls.
/// </summary>
public abstract class ThingsAuctionEventBase : ThingsEventModel
{
    public const int StartingBid = 15;
    public const int MaxBid = 285;
    public const int MaxRivalRaises = 6;

    private static readonly int[] RivalRaiseIncrements = [15, 20, 25, 25, 25, 25];
    private static readonly int[] RivalRaiseChancesPercent = [88, 85, 80, 72, 56, 30];

    private RelicModel? _auctionRelic;
    private bool _relicRolled;
    private int _round;
    private int _currentBid = StartingBid;
    private int _rivalBid;
    private bool _settling;

    public override bool IsShared => false;

    public RelicModel? AuctionRelic => _auctionRelic;

    public int CurrentBid => _currentBid;

    public int RivalBid => _rivalBid;

    public int CurrentRound => _round;

    protected override void AfterCloned()
    {
        base.AfterCloned();
        _auctionRelic = null;
        _relicRolled = false;
        _round = 0;
        _currentBid = StartingBid;
        _rivalBid = 0;
        _settling = false;
    }

    protected override IEnumerable<DynamicVar> CanonicalVars =>
    [
        new GoldVar("CurrentBid", StartingBid),
        new GoldVar("RivalBid", 0),
        new GoldVar("FinalBid", StartingBid),
        new StringVar("AuctionRelic"),
    ];

    public override bool IsAllowed(IRunState runState) =>
        runState.Act is ThingsJourney
        && runState.Players.Any(static player => !player.Creature.IsDead && player.Gold >= StartingBid);

    public override IEnumerable<LocString> GameInfoOptions =>
        DepthsEventDefaults.DescribeOptions(this, "BID_START", "LEAVE");

    protected override Task BeforeEventStarted(bool isPreFinished)
    {
        if (!isPreFinished)
            EnsureRelicRolled();
        return Task.CompletedTask;
    }

    public override void CalculateVars()
    {
        if (Owner == null)
            return;
        EnsureRelicRolled();
    }

    private void EnsureRelicRolled()
    {
        if (Owner == null)
            return;

        if (!_relicRolled)
        {
            _relicRolled = true;
            RelicModel pulled = RelicFactory.PullNextRelicFromFront(
                EventOwner,
                RelicRarity.Shop,
                candidate => EventOwner.Relics.All(owned => owned.Id != candidate.Id));
            if (pulled is Circlet)
            {
                pulled = RelicFactory.PullNextRelicFromFront(
                    EventOwner,
                    RelicRarity.Uncommon,
                    candidate => candidate.IsAllowedInShops && EventOwner.Relics.All(owned => owned.Id != candidate.Id));
            }

            _auctionRelic = pulled.ToMutable();
            _auctionRelic.Owner = EventOwner;
        }

        SyncVars();
    }

    private void SyncVars()
    {
        ((GoldVar)DynamicVars["CurrentBid"]).BaseValue = _currentBid;
        ((GoldVar)DynamicVars["RivalBid"]).BaseValue = _rivalBid;
        ((GoldVar)DynamicVars["FinalBid"]).BaseValue = _currentBid;
        ((StringVar)DynamicVars["AuctionRelic"]).StringValue = _auctionRelic?.Title.GetFormattedText() ?? string.Empty;
    }

    public static int GetRivalRaiseIncrement(int roundIndex)
    {
        int clamped = Math.Clamp(roundIndex, 0, RivalRaiseIncrements.Length - 1);
        return RivalRaiseIncrements[clamped];
    }

    public static int GetRivalRaiseChancePercent(int roundIndex)
    {
        if (roundIndex >= MaxRivalRaises)
            return 0;
        int clamped = Math.Clamp(roundIndex, 0, RivalRaiseChancesPercent.Length - 1);
        return RivalRaiseChancesPercent[clamped];
    }

    protected override IReadOnlyList<EventOption> GenerateInitialOptions()
    {
        EnsureRelicRolled();
        IHoverTip[] relicTips = _auctionRelic != null ? _auctionRelic.HoverTips.ToArray() : Array.Empty<IHoverTip>();
        bool canBid = _auctionRelic != null && EventOwner.Gold >= _currentBid;

        return
        [
            new EventOption(
                this,
                canBid ? PlaceBidAsync : null,
                InitialOptionKey(canBid ? "BID_START" : "BID_START_LOCKED"),
                relicTips),
            new EventOption(this, LeaveInitialAsync, InitialOptionKey("LEAVE")),
        ];
    }

    private IReadOnlyList<EventOption> BuildRaiseOptions()
    {
        SyncVars();
        IHoverTip[] relicTips = _auctionRelic != null ? _auctionRelic.HoverTips.ToArray() : Array.Empty<IHoverTip>();
        bool canBid = _auctionRelic != null && EventOwner.Gold >= _currentBid;

        return
        [
            new EventOption(
                this,
                canBid ? PlaceBidAsync : null,
                $"{Id.Entry}.pages.BIDDING.options.{(canBid ? "BID_RAISE" : "BID_RAISE_LOCKED")}",
                relicTips),
            new EventOption(this, FoldAsync, $"{Id.Entry}.pages.BIDDING.options.FOLD"),
        ];
    }

    private bool BeginSettlement()
    {
        if (IsFinished || _settling || EventOwner.Creature.IsDead)
            return false;
        _settling = true;
        return true;
    }

    private async Task PlaceBidAsync()
    {
        if (!BeginSettlement())
            return;

        if (_auctionRelic == null || EventOwner.Gold < _currentBid)
        {
            _settling = false;
            if (_round == 0)
                SetEventState(InitialDescription, GenerateInitialOptions());
            else
                ShowRivalRaisePage();
            return;
        }

        int chance = GetRivalRaiseChancePercent(_round);
        bool rivalRaises = chance > 0 && Rng.NextInt(100) < chance;

        if (!rivalRaises)
        {
            int finalPrice = _currentBid;
            ((GoldVar)DynamicVars["FinalBid"]).BaseValue = finalPrice;
            await PlayerCmd.LoseGold(finalPrice, EventOwner, GoldLossType.Spent);
            await RelicCmd.Obtain(_auctionRelic, EventOwner);
            Finish(_round == 0 ? "SOLD_BARGAIN" : "SOLD");
            return;
        }

        int increment = GetRivalRaiseIncrement(_round);
        _rivalBid = _currentBid + increment;
        _currentBid = _rivalBid + increment;
        _round++;
        _settling = false;
        ShowRivalRaisePage();
    }

    private void ShowRivalRaisePage()
    {
        SyncVars();
        string stageKey = _round switch
        {
            1 => "RIVAL_RAISE_1",
            2 => "RIVAL_RAISE_2",
            3 => "RIVAL_RAISE_3",
            _ => "RIVAL_RAISE_HIGH",
        };
        LocString desc = L10NLookup($"{Id.Entry}.pages.{stageKey}.description");
        DynamicVars.AddTo(desc);
        SetEventState(desc, BuildRaiseOptions());
    }

    private Task LeaveInitialAsync()
    {
        if (!BeginSettlement())
            return Task.CompletedTask;
        Finish("LEAVE");
        return Task.CompletedTask;
    }

    private Task FoldAsync()
    {
        if (!BeginSettlement())
            return Task.CompletedTask;
        Finish("FOLD");
        return Task.CompletedTask;
    }

    private void Finish(string pageKey)
    {
        SyncVars();
        LocString desc = L10NLookup($"{Id.Entry}.pages.{pageKey}.description");
        DynamicVars.AddTo(desc);
        SetEventFinished(desc);
    }
}
