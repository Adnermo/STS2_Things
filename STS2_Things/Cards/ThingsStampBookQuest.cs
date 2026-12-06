using System.Collections.Generic;
using System.Threading.Tasks;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.HoverTips;
using MegaCrit.Sts2.Core.Localization.DynamicVars;
using MegaCrit.Sts2.Core.Map;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Models.CardPools;
using MegaCrit.Sts2.Core.Rooms;
using MegaCrit.Sts2.Core.Saves.Runs;
using STS2_Things.Acts;
using STS2_Things.Core.Models;
using STS2_Things.Map.Journey;
using STS2_Things.Relics;

namespace STS2_Things.Cards;

public sealed class ThingsStampBookQuest : ThingsCardModel
{
    public const int TargetStamps = 3;

    private bool _hasRailStamp;
    private bool _hasCorridorStamp;
    private bool _hasServiceStamp;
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
    ];

    protected override IEnumerable<IHoverTip> ExtraHoverTips =>
        HoverTipFactory.FromRelic<ThingsGildedPass>();

    [SavedProperty]
    public bool HasRailStamp
    {
        get => _hasRailStamp;
        set
        {
            AssertMutable();
            _hasRailStamp = value;
            RefreshStampProgress();
        }
    }

    [SavedProperty]
    public bool HasCorridorStamp
    {
        get => _hasCorridorStamp;
        set
        {
            AssertMutable();
            _hasCorridorStamp = value;
            RefreshStampProgress();
        }
    }

    [SavedProperty]
    public bool HasServiceStamp
    {
        get => _hasServiceStamp;
        set
        {
            AssertMutable();
            _hasServiceStamp = value;
            RefreshStampProgress();
        }
    }

    private int StampCount =>
        (_hasRailStamp ? 1 : 0) + (_hasCorridorStamp ? 1 : 0) + (_hasServiceStamp ? 1 : 0);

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

    public override async Task AfterRoomEntered(AbstractRoom room)
    {
        if (Pile?.Type != PileType.Deck || Owner == null || _completed || Owner.RunState.CurrentRoomCount > 1)
            return;

        MapPoint? point = Owner.RunState.CurrentMapPoint;
        if (point == null)
            return;

        if (point.PointType is MapPointType.RestSite or MapPointType.Shop)
        {
            HasServiceStamp = true;
        }

        JourneyRailwayPlan? plan = JourneyRailwayPlan.Resolve(Owner.RunState, Owner.RunState.Map);
        if (plan != null &&
            ((plan.IsRailStation(point.coord) && point.coord.row >= plan.StartRow) ||
             point.coord == plan.RailBossCoord))
        {
            HasRailStamp = true;
        }
        else if (Owner.RunState.Act is ThingsJourney)
        {
            HasCorridorStamp = true;
        }

        if (HasRailStamp && HasCorridorStamp && HasServiceStamp)
        {
            _completed = true;
            PlayerCmd.CompleteQuest(this);
            await CardPileCmd.RemoveFromDeck(this);
            if (!Owner.Creature.IsDead)
                await RelicCmd.Obtain<ThingsGildedPass>(Owner);
        }
    }
}
