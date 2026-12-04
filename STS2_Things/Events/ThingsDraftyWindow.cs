using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using MegaCrit.Sts2.Core.CardSelection;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.Entities.Players;
using MegaCrit.Sts2.Core.Entities.Relics;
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
/// - FROST_RUBBING: Lose 15% of current HP to full-fidelity duplicate 1 chosen card (zero Curse).
/// - SEAL_IN_FROST: Permanently enchant 1 chosen card with 「冻结」 (<see cref="ThingsPermafrost"/>)
///   to obtain 1 random Uncommon Relic (fallback: 120 Gold if uncommon grab bag is empty).
/// </summary>
public sealed class ThingsDraftyWindow : ThingsEventModel
{
    public const int FrostDamagePercent = 15;
    public const int UncommonRelicFallbackGold = 120;

    private bool _settling;

    protected override void AfterCloned()
    {
        base.AfterCloned();
        _settling = false;
    }

    protected override IEnumerable<DynamicVar> CanonicalVars =>
    [
        new DamageVar("FrostDamage", 1m, ValueProp.Unblockable | ValueProp.Unpowered),
        new IntVar("DamagePercent", FrostDamagePercent),
        new GoldVar("FallbackGold", UncommonRelicFallbackGold),
    ];

    public static int ComputeFrostDamage(Player player) =>
        Math.Max(1, (int)Math.Floor(player.Creature.CurrentHp * (FrostDamagePercent / 100m)));

    private static bool IsCloneable(CardModel card) => card.Type != CardType.Quest;

    private static bool CanPermaFreeze(CardModel? card) =>
        card != null && ModelDb.Enchantment<ThingsPermafrost>().CanEnchant(card);

    public override void CalculateVars()
    {
        if (Owner == null)
            return;

        DynamicVars["FrostDamage"].BaseValue = ComputeFrostDamage(EventOwner);
    }

    public override bool IsAllowed(IRunState runState) =>
        runState.Players.Any(static player =>
            !player.Creature.IsDead
            && (player.Deck.Cards.Any(IsCloneable)
                || player.Deck.Cards.Any(CanPermaFreeze)));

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
        int frostDamage = ComputeFrostDamage(EventOwner);
        DynamicVars["FrostDamage"].BaseValue = frostDamage;

        bool canClone = EventOwner.Deck.Cards.Any(IsCloneable);
        EventOption rubbingOption = canClone
            ? new EventOption(this, FrostRubbingAsync, InitialOptionKey("FROST_RUBBING"))
                .ThatDoesDamage(frostDamage)
            : new EventOption(this, null, InitialOptionKey("FROST_RUBBING_LOCKED"));

        bool canFreeze = EventOwner.Deck.Cards.Any(CanPermaFreeze);
        bool hasRelic = ThingsEventHelpers.HasGrabBagRelic(EventOwner, RelicRarity.Uncommon);
        EventOption sealOption = canFreeze
            ? new EventOption(
                this,
                SealInFrostAsync,
                InitialOptionKey(hasRelic ? "SEAL_IN_FROST" : "SEAL_IN_FROST_GOLD"),
                HoverTipFactory.FromEnchantment<ThingsPermafrost>(ThingsPermafrost.DefaultThawPlays))
            : new EventOption(
                this,
                null,
                InitialOptionKey("SEAL_IN_FROST_LOCKED"),
                HoverTipFactory.FromEnchantment<ThingsPermafrost>(ThingsPermafrost.DefaultThawPlays));

        // Zero-softlock safety: if an exotic empty-deck test state somehow locks both options, provide a fallback leave.
        if (!canClone && !canFreeze)
            return [new EventOption(this, LeaveEmptyDeckAsync, InitialOptionKey("LEAVE_EMPTY"))];

        return [rubbingOption, sealOption];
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
        if (!player.Deck.Cards.Any(IsCloneable))
        {
            CancelToInitial();
            return;
        }

        var prefs = new CardSelectorPrefs(L10NLookup($"{Id.Entry}.rubbingPrompt"), 1)
        {
            Cancelable = true,
            RequireManualConfirmation = true,
        };
        CardModel? selected = (await CardSelectCmd.FromDeckGeneric(player, prefs, IsCloneable)).FirstOrDefault();
        if (selected == null || player.Creature.IsDead || !player.Deck.Cards.Contains(selected) || !IsCloneable(selected))
        {
            CancelToInitial();
            return;
        }

        int damage = ComputeFrostDamage(player);
        await ThingsEventHelpers.DealUnblockableDamageAsync(player, damage);
        if (player.Creature.IsDead)
        {
            Finish("FROST_RUBBING.loss");
            return;
        }

        CardModel copy = player.RunState.CloneCard(selected);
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

        if (ThingsEventHelpers.HasGrabBagRelic(player, RelicRarity.Uncommon))
        {
            await ThingsEventHelpers.ObtainGrabBagRelicAsync(player, RelicRarity.Uncommon);
            Finish("SEAL_IN_FROST.description");
        }
        else
        {
            await PlayerCmd.GainGold(UncommonRelicFallbackGold, player);
            Finish("SEAL_IN_FROST_GOLD.description");
        }
    }

    private Task LeaveEmptyDeckAsync()
    {
        if (BeginSettlement())
            Finish("ABORTED.description");
        return Task.CompletedTask;
    }

    private void Finish(string pageSuffix)
    {
        if (!IsFinished)
            SetEventFinished(L10NLookup($"{Id.Entry}.pages.{pageSuffix}"));
    }
}
