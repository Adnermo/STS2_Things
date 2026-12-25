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
/// - BLUR_DIAL: Lose 12 Max HP to obtain 「残影晷盘」 (<see cref="ThingsBlurSundial"/>:
///   every 12 cards played, gain 1 Blur).
/// </summary>
public sealed class ThingsEclipsedSundial : ThingsEventModel
{
    public const int BlurMaxHpLoss = 12;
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
        new MaxHpVar("MaxHpLoss", BlurMaxHpLoss),
        new IntVar("CardThreshold", ThingsBlurSundial.CardThreshold),
    ];

    public override bool IsAllowed(IRunState runState) =>
        runState.Players.Any(static player => !player.Creature.IsDead)
        && (ThingsAbruptDeck.HasReachableUpcomingElite(runState)
            || runState.Players.Any(static player => !player.Creature.IsDead && player.Creature.MaxHp > BlurMaxHpLoss));

    public override IEnumerable<LocString> GameInfoOptions =>
        DepthsEventDefaults.DescribeOptions(this, "FACE_ECLIPSE", "BLUR_DIAL");

    protected override IReadOnlyList<EventOption> GenerateInitialOptions()
    {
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

        // Shared event: keep BLUR_DIAL unlocked across peers; TakeBlurDialAsync handles lethal Max HP loss cleanly.
        EventOption blurOption = new EventOption(
                this,
                TakeBlurDialAsync,
                InitialOptionKey("BLUR_DIAL"),
                HoverTipFactory.FromRelic<ThingsBlurSundial>())
            .ThatDecreasesMaxHp(BlurMaxHpLoss);

        List<EventOption> options = [eclipseOption, blurOption];
        // Shared event: derive the anti-lethal fallback strictly from shared RunState so all peers render identical options.
        bool anyLivingPeerCannotAffordBlur = EventOwner.RunState.Players.Any(
            static p => !p.Creature.IsDead && p.Creature.MaxHp <= BlurMaxHpLoss);
        if (!hasUpcomingElite && anyLivingPeerCannotAffordBlur)
            options.Add(new EventOption(this, LeaveAsync, InitialOptionKey("LEAVE")));

        return options;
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

        await LoseEventOwnerMaxHpAsync(new ThrowingPlayerChoiceContext(), BlurMaxHpLoss);
        if (player.Creature.IsDead)
        {
            Finish("BLUR_DIAL.loss");
            return;
        }

        if (player.Relics.All(static r => r is not ThingsBlurSundial))
            await RelicCmd.Obtain<ThingsBlurSundial>(player);
        else
            await PlayerCmd.GainGold(DuplicateRelicFallbackGold, player);

        Finish("BLUR_DIAL.description");
    }

    private Task LeaveAsync()
    {
        if (!BeginSettlement())
            return Task.CompletedTask;
        Finish("ABORTED.description");
        return Task.CompletedTask;
    }

    private void Finish(string pageSuffix)
    {
        if (!IsFinished)
            SetEventFinished(L10NLookup($"{Id.Entry}.pages.{pageSuffix}"));
    }
}
