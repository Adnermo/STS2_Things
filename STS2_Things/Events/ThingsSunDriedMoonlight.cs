using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using MegaCrit.Sts2.Core.CardSelection;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.Entities.Gold;
using MegaCrit.Sts2.Core.Entities.Players;
using MegaCrit.Sts2.Core.Events;
using MegaCrit.Sts2.Core.HoverTips;
using MegaCrit.Sts2.Core.Localization;
using MegaCrit.Sts2.Core.Localization.DynamicVars;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Models.Enchantments;
using MegaCrit.Sts2.Core.Nodes.CommonUi;
using MegaCrit.Sts2.Core.Runs;
using STS2_Things.Afflictions;
using STS2_Things.Core.Models;
using STS2_Things.Enchantments;

namespace STS2_Things.Events;

/// <summary>
/// Act 3 Journey event: 「晒干的月光 / Sun-Dried Moonlight」.
/// - SCORCH_CARD: Choose 1 card with cost >= 1 -> permanently enchant with 「日炙」 (<see cref="ThingsSunscorched"/>):
///   cost -1, catches fire (<see cref="ThingsAflame"/>) whenever entering Hand (1-play countdown -> Exhaust).
/// - STEEP_MOONLIGHT: Pay 60 Gold -> choose 1 eligible card -> permanently enchant with 「稳定」 (<see cref="Steady"/>, Retain).
/// </summary>
public sealed class ThingsSunDriedMoonlight : ThingsEventModel
{
    public const int MoonlightGoldCost = 60;

    private bool _settling;

    protected override void AfterCloned()
    {
        base.AfterCloned();
        _settling = false;
    }

    protected override IEnumerable<DynamicVar> CanonicalVars =>
    [
        new GoldVar("MoonlightGold", MoonlightGoldCost),
    ];

    private static bool CanSunscorch(CardModel? card) =>
        card != null && ModelDb.Enchantment<ThingsSunscorched>().CanEnchant(card);

    private static bool CanSteady(CardModel? card) =>
        card != null && ModelDb.Enchantment<Steady>().CanEnchant(card);

    public override bool IsAllowed(IRunState runState) =>
        runState.Players.Any(static p =>
            !p.Creature.IsDead
            && (p.Deck.Cards.Any(CanSunscorch)
                || (p.Gold >= MoonlightGoldCost && p.Deck.Cards.Any(CanSteady))));

    public override IEnumerable<LocString> GameInfoOptions =>
        DepthsEventDefaults.DescribeOptions(this, "SCORCH_CARD", "STEEP_MOONLIGHT");

    public override IEnumerable<string> GetAssetPaths(IRunState runState) =>
        base.GetAssetPaths(runState)
            .Concat([
                ModelDb.Enchantment<ThingsSunscorched>().IconPath,
                ModelDb.Enchantment<Steady>().IconPath,
                ModelDb.Affliction<ThingsAflame>().OverlayPath,
            ])
            .Distinct();

    protected override IReadOnlyList<EventOption> GenerateInitialOptions()
    {
        bool canScorch = EventOwner.Deck.Cards.Any(CanSunscorch);
        EventOption scorchOption = canScorch
            ? new EventOption(
                this,
                ScorchCardAsync,
                InitialOptionKey("SCORCH_CARD"),
                HoverTipFactory.FromEnchantment<ThingsSunscorched>(ThingsSunscorched.DefaultTicks))
            : new EventOption(
                this,
                null,
                InitialOptionKey("SCORCH_CARD_LOCKED"),
                HoverTipFactory.FromEnchantment<ThingsSunscorched>(ThingsSunscorched.DefaultTicks));

        bool hasGold = EventOwner.Gold >= MoonlightGoldCost;
        bool canSteady = EventOwner.Deck.Cards.Any(CanSteady);
        EventOption steepOption = hasGold && canSteady
            ? new EventOption(
                this,
                SteepMoonlightAsync,
                InitialOptionKey("STEEP_MOONLIGHT"),
                HoverTipFactory.FromEnchantment<Steady>())
            : new EventOption(
                this,
                null,
                InitialOptionKey(!hasGold ? "STEEP_MOONLIGHT_NO_GOLD" : "STEEP_MOONLIGHT_NO_CARD"),
                HoverTipFactory.FromEnchantment<Steady>());

        List<EventOption> options = [scorchOption, steepOption];
        // Zero-softlock fallback when both options are locked (e.g. a co-op peer lacking eligible cards or Gold).
        if (!canScorch && !(hasGold && canSteady))
        {
            options.Add(new EventOption(this, LeaveAsync, InitialOptionKey("LEAVE")));
        }

        return options;
    }

    private bool BeginSettlement()
    {
        if (IsFinished || _settling || EventOwner.Creature.IsDead)
            return false;
        _settling = true;
        return true;
    }

    private void CancelToInitial()
    {
        _settling = false;
        if (EventOwner.Creature.IsDead)
            Finish("ABORTED.description");
        else
            SetEventState(InitialDescription, GenerateInitialOptions());
    }

    private async Task ScorchCardAsync()
    {
        if (!BeginSettlement())
            return;

        Player player = EventOwner;
        if (!player.Deck.Cards.Any(CanSunscorch))
        {
            CancelToInitial();
            return;
        }

        CardModel? selected = await ThingsEventHelpers.SelectCardForEnchantmentAsync<ThingsSunscorched>(
            player,
            new CardSelectorPrefs(L10NLookup($"{Id.Entry}.scorchPrompt"), 1)
            {
                Cancelable = true,
                RequireManualConfirmation = true,
            },
            CanSunscorch,
            ThingsSunscorched.DefaultTicks);

        if (selected == null || player.Creature.IsDead || !player.Deck.Cards.Contains(selected) || !CanSunscorch(selected))
        {
            CancelToInitial();
            return;
        }

        CardCmd.Enchant<ThingsSunscorched>(selected, ThingsSunscorched.DefaultTicks);
        CardCmd.Preview(selected, 1.4f, CardPreviewStyle.EventLayout);
        Finish("SCORCH_CARD.description");
    }

    private async Task SteepMoonlightAsync()
    {
        if (!BeginSettlement())
            return;

        Player player = EventOwner;
        if (player.Gold < MoonlightGoldCost || !player.Deck.Cards.Any(CanSteady))
        {
            CancelToInitial();
            return;
        }

        CardModel? selected = await ThingsEventHelpers.SelectCardForEnchantmentAsync<Steady>(
            player,
            new CardSelectorPrefs(L10NLookup($"{Id.Entry}.moonlightPrompt"), 1)
            {
                Cancelable = true,
                RequireManualConfirmation = true,
            },
            CanSteady);

        if (selected == null || player.Creature.IsDead || player.Gold < MoonlightGoldCost || !player.Deck.Cards.Contains(selected) || !CanSteady(selected))
        {
            CancelToInitial();
            return;
        }

        await PlayerCmd.LoseGold(MoonlightGoldCost, player, GoldLossType.Spent);
        CardCmd.Enchant<Steady>(selected, 1m);
        CardCmd.Preview(selected, 1.4f, CardPreviewStyle.EventLayout);
        Finish("STEEP_MOONLIGHT.description");
    }

    private Task LeaveAsync()
    {
        if (IsFinished || _settling)
            return Task.CompletedTask;
        _settling = true;
        Finish("ABORTED.description");
        return Task.CompletedTask;
    }

    private void Finish(string pageSuffix)
    {
        if (!IsFinished)
            SetEventFinished(L10NLookup($"{Id.Entry}.pages.{pageSuffix}"));
    }
}
