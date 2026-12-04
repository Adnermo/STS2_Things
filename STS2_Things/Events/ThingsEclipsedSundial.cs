using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Players;
using MegaCrit.Sts2.Core.Events;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.HoverTips;
using MegaCrit.Sts2.Core.Localization;
using MegaCrit.Sts2.Core.Localization.DynamicVars;
using MegaCrit.Sts2.Core.Models.Powers;
using MegaCrit.Sts2.Core.Runs;
using STS2_Things.Core.Models;
using STS2_Things.Encounters;
using STS2_Things.Platform;
using STS2_Things.Relics;

namespace STS2_Things.Events;

/// <summary>
/// Act 3 Journey shared event: 「日食下的日晷 / Eclipsed Sundial」.
/// - FACE_ECLIPSE: Obtain 「食影晷针」 (<see cref="ThingsEclipseGnomon"/>: +1 Energy on Turns 1–2);
///   forces the next Elite combat in this Act to be 「衔日食影兽」 (<see cref="ThingsEclipseDevourerEncounter"/>).
/// - BLUR_DIAL: Lose 15% Max HP to obtain 「残影晷盘」 (<see cref="ThingsBlurSundial"/>:
///   every 12 cards played, gain 1 Blur).
/// - LEAVE: Clean exit.
/// </summary>
public sealed class ThingsEclipsedSundial : ThingsEventModel
{
    public const int BlurMaxHpLossPercent = 15;
    public const int DuplicateRelicFallbackGold = 120;

    private bool _settling;

    public override bool IsShared => true;

    protected override void AfterCloned()
    {
        base.AfterCloned();
        _settling = false;
    }

    protected override IEnumerable<DynamicVar> CanonicalVars =>
    [
        new MaxHpVar("MaxHpLoss", 1m),
        new IntVar("MaxHpPercent", BlurMaxHpLossPercent),
        new IntVar("CardThreshold", ThingsBlurSundial.CardThreshold),
    ];

    public static int ComputeMaxHpLoss(Player player)
    {
        int maxRemovable = Math.Max(0, player.Creature.MaxHp - 1);
        if (maxRemovable == 0)
            return 0;

        int raw = Math.Max(1, (int)Math.Round(player.Creature.MaxHp * (BlurMaxHpLossPercent / 100m), MidpointRounding.AwayFromZero));
        return Math.Min(raw, maxRemovable);
    }

    public override void CalculateVars()
    {
        if (Owner == null)
            return;

        DynamicVars["MaxHpLoss"].BaseValue = ComputeMaxHpLoss(EventOwner);
    }

    public override bool IsAllowed(IRunState runState) =>
        runState.Players.Any(static player => !player.Creature.IsDead);

    public override IEnumerable<LocString> GameInfoOptions =>
        DepthsEventDefaults.DescribeOptions(this, "FACE_ECLIPSE", "BLUR_DIAL", "LEAVE");

    protected override IReadOnlyList<EventOption> GenerateInitialOptions()
    {
        int maxHpLoss = ComputeMaxHpLoss(EventOwner);
        DynamicVars["MaxHpLoss"].BaseValue = maxHpLoss;

        bool hasUpcomingElite = ThingsAbruptDeck.HasReachableUpcomingElite(EventOwner.RunState);
        EventOption eclipseOption = hasUpcomingElite
            ? new EventOption(
                this,
                FaceEclipseAsync,
                InitialOptionKey("FACE_ECLIPSE"),
                HoverTipFactory.FromRelic<ThingsEclipseGnomon>())
            : new EventOption(
                this,
                null,
                InitialOptionKey("FACE_ECLIPSE_NO_ELITE"),
                HoverTipFactory.FromRelic<ThingsEclipseGnomon>());

        // Shared event: never lock BLUR_DIAL based on one player's Max HP (TakeBlurDialAsync safely
        // clamps Max HP loss to MaxHp - 1 so a 1-MaxHp player loses 0 Max HP and still finishes).
        EventOption blurOption = new EventOption(
                this,
                TakeBlurDialAsync,
                InitialOptionKey("BLUR_DIAL"),
                HoverTipFactory.FromRelic<ThingsBlurSundial>())
            .ThatDecreasesMaxHp(maxHpLoss);

        EventOption leaveOption = new(this, LeaveAsync, InitialOptionKey("LEAVE"));

        return [eclipseOption, blurOption, leaveOption];
    }

    private bool BeginSettlement()
    {
        if (IsFinished || _settling)
            return false;
        _settling = true;
        return true;
    }

    private async Task FaceEclipseAsync()
    {
        if (!BeginSettlement())
            return;

        // Idempotently replace the next Elite slot in this Act's native RoomSet (persisted via SerializableRoomSet).
        Sts2VersionSeam.ForceNextEliteEncounter<ThingsEclipseDevourerEncounter>(EventOwner.RunState.Act);

        Player player = EventOwner;
        if (player.Creature.IsDead)
        {
            Finish("ABORTED.description");
            return;
        }

        if (player.Relics.All(static r => r is not ThingsEclipseGnomon))
            await RelicCmd.Obtain<ThingsEclipseGnomon>(player);
        else
            await PlayerCmd.GainGold(DuplicateRelicFallbackGold, player);

        Finish("FACE_ECLIPSE.description");
    }

    private async Task TakeBlurDialAsync()
    {
        if (!BeginSettlement())
            return;

        Player player = EventOwner;
        if (player.Creature.IsDead)
        {
            Finish("ABORTED.description");
            return;
        }

        int maxHpLoss = Math.Min(ComputeMaxHpLoss(player), Math.Max(0, player.Creature.MaxHp - 1));
        if (maxHpLoss > 0)
        {
            await LoseEventOwnerMaxHpAsync(new ThrowingPlayerChoiceContext(), maxHpLoss);
            if (player.Creature.IsDead)
            {
                Finish("BLUR_DIAL.loss");
                return;
            }
        }

        if (player.Relics.All(static r => r is not ThingsBlurSundial))
            await RelicCmd.Obtain<ThingsBlurSundial>(player);
        else
            await PlayerCmd.GainGold(DuplicateRelicFallbackGold, player);

        Finish("BLUR_DIAL.description");
    }

    private Task LeaveAsync()
    {
        if (BeginSettlement())
            Finish("LEAVE.description");
        return Task.CompletedTask;
    }

    private void Finish(string pageSuffix)
    {
        if (!IsFinished)
            SetEventFinished(L10NLookup($"{Id.Entry}.pages.{pageSuffix}"));
    }
}
