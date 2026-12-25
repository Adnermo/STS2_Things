using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using MegaCrit.Sts2.Core.CardSelection;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.Entities.Players;
using MegaCrit.Sts2.Core.Events;
using MegaCrit.Sts2.Core.HoverTips;
using MegaCrit.Sts2.Core.Localization;
using MegaCrit.Sts2.Core.Localization.DynamicVars;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Nodes.CommonUi;
using MegaCrit.Sts2.Core.Runs;
using MegaCrit.Sts2.Core.ValueProps;
using STS2_Things.Afflictions;
using STS2_Things.Core.Models;
using STS2_Things.Enchantments;

namespace STS2_Things.Events;

/// <summary>
/// Act 3 Journey event: 「漏风的拱窗 / Drafty Window」.
/// Sharp two-choice trade-off event (no free leave option):
/// - FROST_RUBBING: Lose 12 HP to duplicate 1 chosen card and enchant the copy with 「永冻」 (<see cref="ThingsPermafrost"/>).
/// - SEAL_IN_FROST: Permanently enchant 1 chosen card with 「永冻」 (<see cref="ThingsPermafrost"/>)
///   and gain 120 Gold.
/// </summary>
public sealed class ThingsDraftyWindow : ThingsEventModel
{
    public const int FrostDamage = 12;
    public const int FallbackGold = 120;

    private bool _settling;

    protected override void AfterCloned()
    {
        base.AfterCloned();
        _settling = false;
    }

    protected override IEnumerable<DynamicVar> CanonicalVars =>
    [
        new DamageVar("FrostDamage", FrostDamage, ValueProp.Unblockable | ValueProp.Unpowered),
        new GoldVar("FallbackGold", FallbackGold),
    ];

    private static bool IsCloneable(CardModel card) => card.Type != CardType.Quest;

    private static bool CanPermaFreeze(CardModel? card) =>
        card != null && ModelDb.Enchantment<ThingsPermafrost>().CanEnchant(card);

    private static bool IsCloneableForPermafrost(CardModel card) =>
        IsCloneable(card) && (CanPermaFreeze(card) || card.Enchantment is ThingsPermafrost);

    public override bool IsAllowed(IRunState runState) =>
        runState.Players.Any(static p => !p.Creature.IsDead)
        && runState.Players.All(static p =>
            p.Creature.IsDead
            || p.Deck.Cards.Any(IsCloneableForPermafrost)
            || p.Deck.Cards.Any(CanPermaFreeze));

    public override IEnumerable<LocString> GameInfoOptions =>
        DepthsEventDefaults.DescribeOptions(this, "FROST_RUBBING", "SEAL_IN_FROST");

    public override IEnumerable<string> GetAssetPaths(IRunState runState) =>
        base.GetAssetPaths(runState)
            .Concat([
                ModelDb.Enchantment<ThingsPermafrost>().IconPath,
                ModelDb.Affliction<ThingsFrozen>().OverlayPath,
            ])
            .Distinct();

    protected override IReadOnlyList<EventOption> GenerateInitialOptions()
    {
        bool canClone = EventOwner.Deck.Cards.Any(IsCloneableForPermafrost);
        EventOption rubbingOption = canClone
            ? new EventOption(
                    this,
                    FrostRubbingAsync,
                    InitialOptionKey("FROST_RUBBING"),
                    HoverTipFactory.FromEnchantment<ThingsPermafrost>(ThingsPermafrost.DefaultThawPlays))
                .ThatDoesDamage(FrostDamage)
            : new EventOption(
                this,
                null,
                InitialOptionKey("FROST_RUBBING_LOCKED"),
                HoverTipFactory.FromEnchantment<ThingsPermafrost>(ThingsPermafrost.DefaultThawPlays));

        bool canFreeze = EventOwner.Deck.Cards.Any(CanPermaFreeze);
        EventOption sealOption = canFreeze
            ? new EventOption(
                this,
                SealInFrostAsync,
                InitialOptionKey("SEAL_IN_FROST"),
                HoverTipFactory.FromEnchantment<ThingsPermafrost>(ThingsPermafrost.DefaultThawPlays))
            : new EventOption(
                this,
                null,
                InitialOptionKey("SEAL_IN_FROST_LOCKED"),
                HoverTipFactory.FromEnchantment<ThingsPermafrost>(ThingsPermafrost.DefaultThawPlays));

        List<EventOption> options = [rubbingOption, sealOption];
        if ((!canClone && !canFreeze) || (!canFreeze && EventOwner.Creature.CurrentHp <= FrostDamage))
            options.Add(new EventOption(this, LeaveAsync, InitialOptionKey("LEAVE")));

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

    private async Task FrostRubbingAsync()
    {
        if (!BeginSettlement())
            return;

        Player player = EventOwner;
        if (!player.Deck.Cards.Any(IsCloneableForPermafrost))
        {
            CancelToInitial();
            return;
        }

        var prefs = new CardSelectorPrefs(L10NLookup($"{Id.Entry}.rubbingPrompt"), 1)
        {
            Cancelable = true,
            RequireManualConfirmation = true,
        };
        CardModel? selected = (await CardSelectCmd.FromDeckGeneric(player, prefs, IsCloneableForPermafrost)).FirstOrDefault();
        if (selected == null || player.Creature.IsDead || !player.Deck.Cards.Contains(selected) || !IsCloneableForPermafrost(selected))
        {
            CancelToInitial();
            return;
        }

        await ThingsEventHelpers.DealUnblockableDamageAsync(player, FrostDamage);
        if (player.Creature.IsDead)
        {
            Finish("FROST_RUBBING.loss");
            return;
        }

        CardModel copy = player.RunState.CloneCard(selected);
        if (copy.Enchantment is not ThingsPermafrost && CanPermaFreeze(copy))
            CardCmd.Enchant<ThingsPermafrost>(copy, ThingsPermafrost.DefaultThawPlays);

        CardPileAddResult added = await CardPileCmd.Add(copy, PileType.Deck);
        CardCmd.PreviewCardPileAdd(added, 1.4f, CardPreviewStyle.EventLayout);
        Finish("FROST_RUBBING.description");
    }

    private async Task SealInFrostAsync()
    {
        if (!BeginSettlement())
            return;

        Player player = EventOwner;
        if (!player.Deck.Cards.Any(CanPermaFreeze))
        {
            CancelToInitial();
            return;
        }

        CardModel? selected = await ThingsEventHelpers.SelectCardForEnchantmentAsync<ThingsPermafrost>(
            player,
            new CardSelectorPrefs(L10NLookup($"{Id.Entry}.freezePrompt"), 1)
            {
                Cancelable = true,
                RequireManualConfirmation = true,
            },
            CanPermaFreeze,
            ThingsPermafrost.DefaultThawPlays);

        if (selected == null || player.Creature.IsDead || !player.Deck.Cards.Contains(selected) || !CanPermaFreeze(selected))
        {
            CancelToInitial();
            return;
        }

        CardCmd.Enchant<ThingsPermafrost>(selected, ThingsPermafrost.DefaultThawPlays);
        CardCmd.Preview(selected, 1.4f, CardPreviewStyle.EventLayout);
        await PlayerCmd.GainGold(FallbackGold, player);
        Finish("SEAL_IN_FROST.description");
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
