using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Godot;
using MegaCrit.Sts2.Core.Assets;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Context;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.Entities.Players;
using MegaCrit.Sts2.Core.Events;
using MegaCrit.Sts2.Core.HoverTips;
using MegaCrit.Sts2.Core.Localization;
using MegaCrit.Sts2.Core.Localization.DynamicVars;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Models.CardPools;
using MegaCrit.Sts2.Core.Nodes.Rooms;
using MegaCrit.Sts2.Core.Runs;
using STS2_Things.Core.Models;
using STS2_Things.Relics;

namespace STS2_Things.Events;

/// <summary>
/// Act 3 Journey event: 「铅封货柜 / Unclaimed Freight」 (modeled on vanilla Museum of Torture).
/// - INITIAL: PRY_SEAL swaps to the opened crate portrait and reveals 1 pre-rolled contraband event relic
///   (<see cref="ThingsBallastSleeper"/>, <see cref="ThingsWhistleBrass"/>, or <see cref="ThingsOneWayTicket"/>).
/// - OPENED: TAKE_RELIC (obtain revealed relic + add 1 random Curse) or TAKE_MANIFEST (gain 55 Gold).
/// </summary>
public sealed class ThingsUnclaimedFreight : ThingsEventModel
{
    public const int ManifestGold = 55;
    public const int DuplicateRelicFallbackGold = 120;
    public const string OpenedPortraitPath = "res://images/events/things_unclaimed_freight_02.png";

    private RelicModel? _offeredRelic;
    private bool _relicRolled;
    private bool _settling;

    public RelicModel? OfferedRelic => _offeredRelic;

    protected override void AfterCloned()
    {
        base.AfterCloned();
        _offeredRelic = null;
        _relicRolled = false;
        _settling = false;
    }

    protected override IEnumerable<DynamicVar> CanonicalVars =>
    [
        new StringVar("Relic"),
        new GoldVar("ManifestGold", ManifestGold),
    ];

    public override bool IsAllowed(IRunState runState) =>
        runState.Players.Any(static p => !p.Creature.IsDead);

    public override IEnumerable<LocString> GameInfoOptions =>
        DepthsEventDefaults.DescribeOptions(this, "PRY_SEAL");

    public override IEnumerable<string> GetAssetPaths(IRunState runState) =>
        base.GetAssetPaths(runState)
            .Concat([
                OpenedPortraitPath,
                ModelDb.Relic<ThingsBallastSleeper>().PackedIconPath,
                ModelDb.Relic<ThingsWhistleBrass>().PackedIconPath,
                ModelDb.Relic<ThingsOneWayTicket>().PackedIconPath,
            ])
            .Distinct();

    public override void CalculateVars()
    {
        if (Owner == null)
            return;

        EnsureOfferedRelicRolled();
    }

    private RelicModel EnsureOfferedRelicRolled()
    {
        if (!_relicRolled || _offeredRelic == null)
        {
            _relicRolled = true;
            RelicModel[] allPool =
            [
                ModelDb.Relic<ThingsBallastSleeper>(),
                ModelDb.Relic<ThingsWhistleBrass>(),
                ModelDb.Relic<ThingsOneWayTicket>(),
            ];

            List<RelicModel> unowned = Owner != null
                ? allPool.Where(candidate => EventOwner.Relics.All(owned => owned.Id != candidate.Id)).ToList()
                : [.. allPool];

            IReadOnlyList<RelicModel> source = unowned.Count > 0 ? unowned : allPool;
            _offeredRelic = Rng.NextItem(source) ?? allPool[0];
        }

        RelicModel offered = _offeredRelic;
        ((StringVar)DynamicVars["Relic"]).StringValue = offered.Title.GetFormattedText();
        return offered;
    }

    protected override IReadOnlyList<EventOption> GenerateInitialOptions()
    {
        EnsureOfferedRelicRolled();
        return
        [
            new EventOption(this, PrySealAsync, InitialOptionKey("PRY_SEAL"))
                .ThatWontSaveToChoiceHistory(),
        ];
    }

    private bool BeginSettlement()
    {
        if (IsFinished || _settling || EventOwner.Creature.IsDead)
            return false;
        _settling = true;
        return true;
    }

    private Task PrySealAsync()
    {
        if (IsFinished || _settling || EventOwner.Creature.IsDead)
            return Task.CompletedTask;

        if (LocalContext.IsMe(EventOwner) && NEventRoom.Instance != null && ResourceLoader.Exists(OpenedPortraitPath))
        {
            Texture2D? tex = PreloadManager.Cache.GetTexture2D(OpenedPortraitPath);
            if (tex != null)
                NEventRoom.Instance.SetPortrait(tex);
        }

        RelicModel offered = EnsureOfferedRelicRolled();
        LocString openedDesc = L10NLookup($"{Id.Entry}.pages.OPENED.description");
        DynamicVars.AddTo(openedDesc);

        EventOption takeRelic = new EventOption(
                this,
                TakeRelicAsync,
                $"{Id.Entry}.pages.OPENED.options.TAKE_RELIC",
                HoverTipFactory.FromRelic(offered))
            .ThatHasDynamicTitle();

        EventOption takeManifest = new(
            this,
            TakeManifestAsync,
            $"{Id.Entry}.pages.OPENED.options.TAKE_MANIFEST");

        SetEventState(openedDesc, [takeRelic, takeManifest]);
        return Task.CompletedTask;
    }

    private async Task TakeRelicAsync()
    {
        if (!BeginSettlement())
            return;

        Player player = EventOwner;
        RelicModel offered = EnsureOfferedRelicRolled();

        if (player.Relics.All(owned => owned.Id != offered.Id))
            await RelicCmd.Obtain(offered.ToMutable(), player);
        else
            await PlayerCmd.GainGold(DuplicateRelicFallbackGold, player);

        if (!player.Creature.IsDead)
        {
            List<CardModel> curses = ModelDb.CardPool<CurseCardPool>()
                .GetUnlockedCards(player.UnlockState, player.RunState.CardMultiplayerConstraint)
                .Where(static c => c.CanBeGeneratedByModifiers)
                .OrderBy(static c => c.Id.Entry, StringComparer.Ordinal)
                .ToList();

            if (curses.Count > 0)
            {
                CardModel? canonicalCurse = Rng.NextItem(curses);
                if (canonicalCurse != null)
                {
                    CardModel curse = player.RunState.CreateCard(canonicalCurse, player);
                    CardCmd.PreviewCardPileAdd(await CardPileCmd.Add(curse, PileType.Deck));
                }
            }
        }

        Finish("TAKE_RELIC.description");
    }

    private async Task TakeManifestAsync()
    {
        if (!BeginSettlement())
            return;

        await PlayerCmd.GainGold(ManifestGold, EventOwner);
        Finish("TAKE_MANIFEST.description");
    }

    private void Finish(string pageSuffix)
    {
        if (!IsFinished)
        {
            LocString desc = L10NLookup($"{Id.Entry}.pages.{pageSuffix}");
            DynamicVars.AddTo(desc);
            SetEventFinished(desc);
        }
    }
}
