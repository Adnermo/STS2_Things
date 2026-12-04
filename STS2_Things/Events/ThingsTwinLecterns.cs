using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.Entities.Players;
using MegaCrit.Sts2.Core.Events;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.HoverTips;
using MegaCrit.Sts2.Core.Localization;
using MegaCrit.Sts2.Core.Localization.DynamicVars;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Nodes.CommonUi;
using MegaCrit.Sts2.Core.Runs;
using STS2_Things.Cards;
using STS2_Things.Core.Models;

namespace STS2_Things.Events;

/// <summary>
/// Act 3 Journey event: 「日月双讲台 / Twin Celestial Lecterns」.
/// - TAKE_DAYLIGHT: Free upgraded 「白昼+」 (<see cref="ThingsDaylight"/>).
/// - TAKE_NIGHTFALL: Free upgraded 「长夜+」 (<see cref="ThingsNightfall"/>).
/// - TAKE_BOTH: Lose 10% Max HP -> obtain BOTH upgraded 「白昼+」 and 「长夜+」.
/// </summary>
public sealed class ThingsTwinLecterns : ThingsEventModel
{
    public const int BothMaxHpLossPercent = 10;

    private bool _settling;

    protected override void AfterCloned()
    {
        base.AfterCloned();
        _settling = false;
    }

    protected override IEnumerable<DynamicVar> CanonicalVars =>
    [
        new MaxHpVar("MaxHpLoss", 1m),
        new IntVar("MaxHpPercent", BothMaxHpLossPercent),
    ];

    public static int ComputeMaxHpLoss(Player player) =>
        Math.Max(1, (int)Math.Round(player.Creature.MaxHp * (BothMaxHpLossPercent / 100m), MidpointRounding.AwayFromZero));

    public override void CalculateVars()
    {
        if (Owner == null)
            return;

        DynamicVars["MaxHpLoss"].BaseValue = ComputeMaxHpLoss(EventOwner);
    }

    public override bool IsAllowed(IRunState runState) =>
        runState.Players.Any(static player => !player.Creature.IsDead);

    public override IEnumerable<LocString> GameInfoOptions =>
        DepthsEventDefaults.DescribeOptions(this, "TAKE_DAYLIGHT", "TAKE_NIGHTFALL", "TAKE_BOTH");

    public override IEnumerable<string> GetAssetPaths(IRunState runState) =>
        base.GetAssetPaths(runState)
            .Concat([
                ModelDb.Card<ThingsDaylight>().PortraitPath,
                ModelDb.Card<ThingsNightfall>().PortraitPath,
            ])
            .Distinct();

    protected override IReadOnlyList<EventOption> GenerateInitialOptions()
    {
        int maxHpLoss = ComputeMaxHpLoss(EventOwner);
        DynamicVars["MaxHpLoss"].BaseValue = maxHpLoss;

        IHoverTip daylightTip = HoverTipFactory.FromCard<ThingsDaylight>(upgrade: true);
        IHoverTip nightfallTip = HoverTipFactory.FromCard<ThingsNightfall>(upgrade: true);

        EventOption daylightOption = new(
            this,
            TakeDaylightAsync,
            InitialOptionKey("TAKE_DAYLIGHT"),
            daylightTip);

        EventOption nightfallOption = new(
            this,
            TakeNightfallAsync,
            InitialOptionKey("TAKE_NIGHTFALL"),
            nightfallTip);

        bool canPayMaxHp = EventOwner.Creature.MaxHp > maxHpLoss;
        EventOption bothOption = canPayMaxHp
            ? new EventOption(
                    this,
                    TakeBothAsync,
                    InitialOptionKey("TAKE_BOTH"),
                    [daylightTip, nightfallTip])
                .ThatDecreasesMaxHp(maxHpLoss)
            : new EventOption(
                this,
                null,
                InitialOptionKey("TAKE_BOTH_LOW_HP"),
                [daylightTip, nightfallTip]);

        return [daylightOption, nightfallOption, bothOption];
    }

    private bool BeginSettlement()
    {
        if (IsFinished || _settling || EventOwner.Creature.IsDead)
            return false;
        _settling = true;
        return true;
    }

    private static async Task AddUpgradedCardAsync<TCard>(Player player) where TCard : CardModel
    {
        CardModel card = player.RunState.CreateCard<TCard>(player);
        if (card.IsUpgradable)
            CardCmd.Upgrade(card, CardPreviewStyle.None);

        CardPileAddResult added = await CardPileCmd.Add(card, PileType.Deck);
        CardCmd.PreviewCardPileAdd(added, 1.4f, CardPreviewStyle.EventLayout);
    }

    private async Task TakeDaylightAsync()
    {
        if (!BeginSettlement())
            return;

        await AddUpgradedCardAsync<ThingsDaylight>(EventOwner);
        Finish("TAKE_DAYLIGHT.description");
    }

    private async Task TakeNightfallAsync()
    {
        if (!BeginSettlement())
            return;

        await AddUpgradedCardAsync<ThingsNightfall>(EventOwner);
        Finish("TAKE_NIGHTFALL.description");
    }

    private async Task TakeBothAsync()
    {
        if (!BeginSettlement())
            return;

        Player player = EventOwner;
        int maxHpLoss = Math.Min(ComputeMaxHpLoss(player), Math.Max(0, player.Creature.MaxHp - 1));
        if (maxHpLoss > 0)
        {
            await LoseEventOwnerMaxHpAsync(new ThrowingPlayerChoiceContext(), maxHpLoss);
            if (player.Creature.IsDead)
            {
                Finish("TAKE_BOTH.loss");
                return;
            }
        }

        await AddUpgradedCardAsync<ThingsDaylight>(player);
        await AddUpgradedCardAsync<ThingsNightfall>(player);
        Finish("TAKE_BOTH.description");
    }

    private void Finish(string pageSuffix)
    {
        if (!IsFinished)
            SetEventFinished(L10NLookup($"{Id.Entry}.pages.{pageSuffix}"));
    }
}
