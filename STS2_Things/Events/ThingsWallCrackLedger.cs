using System;
using System.Collections.Generic;
using System.Linq;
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
using MegaCrit.Sts2.Core.Runs;
using STS2_Things.Core.Models;

namespace STS2_Things.Events;

/// <summary>
/// Depths (Act 2) loan-shark ledger event ("墙缝账房 / The Wall-Crack Ledger").
/// - Sign the Ledger: gain 220 Gold + 1 random Relic, add 1 Debt curse.
/// - Pawn Relic: lose 1 randomly named tradable Rare or Uncommon Relic -> heal 25% Max HP + gain 1 random Common Relic.
/// - Shove It Back: shove the ledger back and leave cleanly with no damage.
/// </summary>
public sealed class ThingsWallCrackLedger : ThingsEventModel
{
    public const int LoanGold = 220;
    public const int CurseCount = 1;
    public const int PawnHealPercent = 25;
    public const int CommonRelicFallbackGold = 60;

    private RelicModel? _pawnRelic;
    private bool _pawnRelicRolled;
    private bool _settling;

    public RelicModel? PawnRelic => _pawnRelic;

    protected override void AfterCloned()
    {
        base.AfterCloned();
        _pawnRelic = null;
        _pawnRelicRolled = false;
        _settling = false;
    }

    protected override IEnumerable<DynamicVar> CanonicalVars =>
    [
        new GoldVar("LoanGold", LoanGold),
        new StringVar("PawnRelic"),
        new CardsVar("CurseCount", CurseCount),
        new HealVar("PawnHeal", 1m),
    ];

    public static int ComputePawnHeal(Player player) =>
        Math.Max(1, (int)Math.Floor(player.Creature.MaxHp * (PawnHealPercent / 100m)));

    public override bool IsAllowed(IRunState runState) =>
        runState.Players.Any(player => !player.Creature.IsDead);

    public override IEnumerable<LocString> GameInfoOptions =>
        DepthsEventDefaults.DescribeOptions(this, "SIGN_LOAN", "PAWN_RELIC", "SHOVE_BACK");

    private static bool IsPawnableRelic(RelicModel relic) =>
        relic.IsTradable && (relic.Rarity == RelicRarity.Rare || relic.Rarity == RelicRarity.Uncommon);

    private RelicModel? EnsurePawnRelicRolled()
    {
        if (!_pawnRelicRolled && Owner != null)
        {
            _pawnRelicRolled = true;
            List<RelicModel> candidates = EventOwner.Relics.Where(IsPawnableRelic).ToList();
            _pawnRelic = candidates.Count > 0 ? Rng.NextItem(candidates) : null;
        }

        ((StringVar)DynamicVars["PawnRelic"]).StringValue = _pawnRelic?.Title.GetFormattedText() ?? string.Empty;
        return _pawnRelic;
    }

    public override void CalculateVars()
    {
        if (Owner == null)
            return;

        EnsurePawnRelicRolled();
        DynamicVars["PawnHeal"].BaseValue = ComputePawnHeal(EventOwner);
    }

    protected override IReadOnlyList<EventOption> GenerateInitialOptions()
    {
        RelicModel? pawnRelic = EnsurePawnRelicRolled();
        DynamicVars["PawnHeal"].BaseValue = ComputePawnHeal(EventOwner);

        EventOption loanOption = new(
            this,
            SignLoanAsync,
            InitialOptionKey("SIGN_LOAN"),
            HoverTipFactory.FromCard<Debt>());

        EventOption pawnOption = pawnRelic != null
            ? new EventOption(
                    this,
                    PawnRelicAsync,
                    InitialOptionKey("PAWN_RELIC"),
                    pawnRelic.HoverTips)
                .ThatHasDynamicTitle()
            : new EventOption(this, null, InitialOptionKey("PAWN_LOCKED"));

        EventOption shoveOption = new(
            this,
            ShoveBackAsync,
            InitialOptionKey("SHOVE_BACK"));

        return [loanOption, pawnOption, shoveOption];
    }

    private bool BeginSettlement()
    {
        if (IsFinished || _settling || EventOwner.Creature.IsDead)
            return false;
        _settling = true;
        return true;
    }

    private async Task SignLoanAsync()
    {
        if (!BeginSettlement())
            return;

        Player player = EventOwner;
        await PlayerCmd.GainGold(LoanGold, player);
        RelicModel randomRelic = RelicFactory.PullNextRelicFromFront(player, Rng).ToMutable();
        await RelicCmd.Obtain(randomRelic, player);
        await CardPileCmd.AddCurseToDeck<Debt>(player);

        Finish("SIGN_LOAN.description");
    }

    private async Task PawnRelicAsync()
    {
        if (!BeginSettlement())
            return;

        Player player = EventOwner;
        RelicModel? pawnRelic = _pawnRelic;
        if (pawnRelic == null || !player.Relics.Contains(pawnRelic))
        {
            _settling = false;
            _pawnRelicRolled = false;
            SetEventState(InitialDescription, GenerateInitialOptions());
            return;
        }

        int healAmount = ComputePawnHeal(player);
        await RelicCmd.Remove(pawnRelic);

        if (healAmount > 0)
            await CreatureCmd.Heal(player.Creature, healAmount);

        if (ThingsEventHelpers.HasGrabBagRelic(player, RelicRarity.Common))
            await ThingsEventHelpers.ObtainGrabBagRelicAsync(player, RelicRarity.Common);
        else
            await PlayerCmd.GainGold(CommonRelicFallbackGold, player);

        Finish("PAWN_RELIC.description");
    }

    private Task ShoveBackAsync()
    {
        if (!BeginSettlement())
            return Task.CompletedTask;

        Finish("SHOVE_BACK.description");
        return Task.CompletedTask;
    }

    private void Finish(string pageSuffix)
    {
        if (!IsFinished)
            SetEventFinished(L10NLookup($"{Id.Entry}.pages.{pageSuffix}"));
    }
}
