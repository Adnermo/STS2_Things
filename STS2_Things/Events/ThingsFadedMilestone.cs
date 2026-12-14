using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using MegaCrit.Sts2.Core.CardSelection;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Players;
using MegaCrit.Sts2.Core.Entities.Potions;
using MegaCrit.Sts2.Core.Events;
using MegaCrit.Sts2.Core.Factories;
using MegaCrit.Sts2.Core.Hooks;
using MegaCrit.Sts2.Core.Localization;
using MegaCrit.Sts2.Core.Localization.DynamicVars;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Nodes.CommonUi;
using MegaCrit.Sts2.Core.Runs;
using STS2_Things.Core.Models;

namespace STS2_Things.Events;

/// <summary>
/// Act 3 Journey event: 「褪色路碑 / Faded Milestone」.
/// - REPACK: Discard all held potions (requires >= 1 potion), then refill every potion slot
///   with random out-of-combat potions guaranteeing at least 1 Rare potion.
/// - CARVE_NAME: Downgrade 1 chosen upgraded card in Deck to gain 140 Gold and heal 15 HP.
/// - TAKE_RATIONS: Pure zero-cost fallback: gain 60 Gold and heal 10 HP.
/// </summary>
public sealed class ThingsFadedMilestone : ThingsEventModel
{
    public const int CarveGold = 140;
    public const int CarveHeal = 15;
    public const int RationsGold = 60;
    public const int RationsHeal = 10;

    private bool _settling;

    protected override void AfterCloned()
    {
        base.AfterCloned();
        _settling = false;
    }

    protected override IEnumerable<DynamicVar> CanonicalVars =>
    [
        new GoldVar("CarveGold", CarveGold),
        new HealVar("CarveHeal", CarveHeal),
        new GoldVar("RationsGold", RationsGold),
        new HealVar("RationsHeal", RationsHeal),
    ];

    public override bool IsAllowed(IRunState runState) =>
        runState.Players.Any(static player => !player.Creature.IsDead);

    public override IEnumerable<LocString> GameInfoOptions =>
        DepthsEventDefaults.DescribeOptions(this, "REPACK", "CARVE_NAME", "TAKE_RATIONS");

    private static bool CanRepackPotions(Player player)
    {
        if (!player.Potions.Any() || player.MaxPotionCount <= 0)
            return false;

        PotionModel? sample = PotionFactory.GetPotionOptions(player).FirstOrDefault();
        return sample != null && Hook.ShouldProcurePotion(player.RunState, null, sample.ToMutable(), player);
    }

    protected override IReadOnlyList<EventOption> GenerateInitialOptions()
    {
        bool canRepack = CanRepackPotions(EventOwner);
        EventOption repackOption = canRepack
            ? new EventOption(this, RepackPotionsAsync, InitialOptionKey("REPACK"))
            : new EventOption(this, null, InitialOptionKey("REPACK_LOCKED"));

        bool hasUpgraded = EventOwner.Deck.Cards.Any(static card => card.IsUpgraded);
        EventOption carveOption = hasUpgraded
            ? new EventOption(this, CarveNameAsync, InitialOptionKey("CARVE_NAME"))
            : new EventOption(this, null, InitialOptionKey("CARVE_NAME_LOCKED"));

        EventOption rationsOption = new(
            this,
            TakeRationsAsync,
            InitialOptionKey("TAKE_RATIONS"));

        return [repackOption, carveOption, rationsOption];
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

    private async Task RepackPotionsAsync()
    {
        if (!BeginSettlement())
            return;

        Player player = EventOwner;
        if (!CanRepackPotions(player))
        {
            CancelToInitial();
            return;
        }

        foreach (PotionModel held in player.Potions.ToArray())
        {
            await PotionCmd.Discard(held);
        }

        int slotsToFill = Math.Max(0, player.MaxPotionCount - player.Potions.Count());
        if (slotsToFill > 0)
        {
            List<PotionModel> rarePool = PotionFactory.GetPotionOptions(player)
                .Where(static p => p.Rarity == PotionRarity.Rare)
                .OrderBy(static p => p.Id.Entry, StringComparer.Ordinal)
                .ToList();

            PotionModel? guaranteedRare = rarePool.Count > 0 ? Rng.NextItem(rarePool) : null;
            List<PotionModel> procured = [];

            if (guaranteedRare != null && player.HasOpenPotionSlots)
            {
                await PotionCmd.TryToProcure(guaranteedRare.ToMutable(), player);
                procured.Add(guaranteedRare);
                slotsToFill--;
            }

            for (int i = 0; i < slotsToFill && player.HasOpenPotionSlots; i++)
            {
                PotionModel? next = ThingsEventHelpers.TryCreateRandomPotionOutOfCombat(player, Rng, procured);
                next ??= ThingsEventHelpers.TryCreateRandomPotionOutOfCombat(player, Rng);
                if (next == null)
                {
                    List<PotionModel> allOptions = PotionFactory.GetPotionOptions(player)
                        .OrderBy(static p => p.Id.Entry, StringComparer.Ordinal)
                        .ToList();
                    next = allOptions.Count > 0 ? Rng.NextItem(allOptions) : null;
                }

                if (next == null)
                    break;

                await PotionCmd.TryToProcure(next.ToMutable(), player);
                procured.Add(next);
            }
        }

        Finish("REPACK.description");
    }

    private async Task CarveNameAsync()
    {
        if (!BeginSettlement())
            return;

        Player player = EventOwner;
        if (!player.Deck.Cards.Any(static card => card.IsUpgraded))
        {
            CancelToInitial();
            return;
        }

        var prefs = new CardSelectorPrefs(L10NLookup($"{Id.Entry}.carvePrompt"), 1)
        {
            Cancelable = true,
            RequireManualConfirmation = true,
        };
        CardModel? selected = (await CardSelectCmd.FromDeckGeneric(
            player,
            prefs,
            static card => card.IsUpgraded)).FirstOrDefault();

        if (selected == null || player.Creature.IsDead || !player.Deck.Cards.Contains(selected) || !selected.IsUpgraded)
        {
            CancelToInitial();
            return;
        }

        CardCmd.Downgrade(selected);
        CardCmd.Preview(selected, 1.4f, CardPreviewStyle.EventLayout);
        await PlayerCmd.GainGold(CarveGold, player);
        await CreatureCmd.Heal(player.Creature, CarveHeal);
        Finish("CARVE_NAME.description");
    }

    private async Task TakeRationsAsync()
    {
        if (!BeginSettlement())
            return;

        await PlayerCmd.GainGold(RationsGold, EventOwner);
        await CreatureCmd.Heal(EventOwner.Creature, RationsHeal);
        Finish("TAKE_RATIONS.description");
    }

    private void Finish(string pageSuffix)
    {
        if (!IsFinished)
            SetEventFinished(L10NLookup($"{Id.Entry}.pages.{pageSuffix}"));
    }
}
