using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.Entities.Players;
using MegaCrit.Sts2.Core.Events;
using MegaCrit.Sts2.Core.HoverTips;
using MegaCrit.Sts2.Core.Localization;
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
/// </summary>
public sealed class ThingsTwinLecterns : ThingsEventModel
{
    private bool _settling;

    protected override void AfterCloned()
    {
        base.AfterCloned();
        _settling = false;
    }

    public override bool IsAllowed(IRunState runState) =>
        runState.Players.Any(static player => !player.Creature.IsDead);

    public override IEnumerable<LocString> GameInfoOptions =>
        DepthsEventDefaults.DescribeOptions(this, "TAKE_DAYLIGHT", "TAKE_NIGHTFALL");

    public override IEnumerable<string> GetAssetPaths(IRunState runState) =>
        base.GetAssetPaths(runState)
            .Concat([
                ModelDb.Card<ThingsDaylight>().PortraitPath,
                ModelDb.Card<ThingsNightfall>().PortraitPath,
            ])
            .Distinct();

    protected override IReadOnlyList<EventOption> GenerateInitialOptions()
    {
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

        return [daylightOption, nightfallOption];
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

    private void Finish(string pageSuffix)
    {
        if (!IsFinished)
            SetEventFinished(L10NLookup($"{Id.Entry}.pages.{pageSuffix}"));
    }
}
