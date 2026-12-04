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
using MegaCrit.Sts2.Core.Extensions;
using MegaCrit.Sts2.Core.Localization;
using MegaCrit.Sts2.Core.Localization.DynamicVars;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Models.CardPools;
using MegaCrit.Sts2.Core.Nodes.CommonUi;
using MegaCrit.Sts2.Core.Runs;
using MegaCrit.Sts2.Core.ValueProps;
using STS2_Things.Core.Models;

namespace STS2_Things.Events;

/// <summary>
/// Act 3 Journey event: 「煤斗炉膛 / The Coal Tender」.
/// Multi-stage press-your-luck furnace digging event:
/// - INITIAL: SHOVEL_1 (6 dmg, remove 1 card, +45 Gold -> STAGE_2) or TAKE_CHARRED (1 random Upgraded Colorless card).
/// - STAGE_2: SHOVEL_2 (12 dmg, remove 1 card, randomly upgrade up to 2 cards -> STAGE_3) or STOP.
/// - STAGE_3: SHOVEL_3 (18 dmg, remove 1 card, obtain 1 random Rare relic) or STOP.
/// </summary>
public sealed class ThingsCoalTender : ThingsEventModel
{
    public const int Damage1 = 6;
    public const int Damage2 = 12;
    public const int Damage3 = 18;
    public const int Stage1Gold = 45;
    public const int Stage2Upgrades = 2;

    private bool _settling;

    protected override void AfterCloned()
    {
        base.AfterCloned();
        _settling = false;
    }

    protected override IEnumerable<DynamicVar> CanonicalVars =>
    [
        new DamageVar("Damage1", Damage1, ValueProp.Unblockable | ValueProp.Unpowered),
        new DamageVar("Damage2", Damage2, ValueProp.Unblockable | ValueProp.Unpowered),
        new DamageVar("Damage3", Damage3, ValueProp.Unblockable | ValueProp.Unpowered),
        new GoldVar("Stage1Gold", Stage1Gold),
        new CardsVar("Stage2Upgrades", Stage2Upgrades),
    ];

    public override bool IsAllowed(IRunState runState) =>
        runState.Players.Any(static p => !p.Creature.IsDead);

    public override IEnumerable<LocString> GameInfoOptions =>
        DepthsEventDefaults.DescribeOptions(this, "SHOVEL_1", "TAKE_CHARRED");

    protected override IReadOnlyList<EventOption> GenerateInitialOptions()
    {
        bool hasRemovable = EventOwner.Deck.Cards.Any(static c => c.IsRemovable);
        EventOption shovel1 = hasRemovable
            ? new EventOption(this, ShovelStage1Async, InitialOptionKey("SHOVEL_1"))
                .ThatDoesDamage(Damage1)
            : new EventOption(this, null, InitialOptionKey("SHOVEL_1_LOCKED"));

        EventOption takeCharred = new(
            this,
            TakeCharredAsync,
            InitialOptionKey("TAKE_CHARRED"));

        return [shovel1, takeCharred];
    }

    private IReadOnlyList<EventOption> BuildStage2Options()
    {
        bool hasRemovable = EventOwner.Deck.Cards.Any(static c => c.IsRemovable);
        EventOption shovel2 = hasRemovable
            ? new EventOption(this, ShovelStage2Async, $"{Id.Entry}.pages.STAGE_2.options.SHOVEL_2")
                .ThatDoesDamage(Damage2)
            : new EventOption(this, null, $"{Id.Entry}.pages.STAGE_2.options.SHOVEL_2_LOCKED");

        EventOption stop = new(
            this,
            StopAsync,
            $"{Id.Entry}.pages.STAGE_2.options.STOP");

        return [shovel2, stop];
    }

    private IReadOnlyList<EventOption> BuildStage3Options()
    {
        bool hasRemovable = EventOwner.Deck.Cards.Any(static c => c.IsRemovable);
        EventOption shovel3 = hasRemovable
            ? new EventOption(this, ShovelStage3Async, $"{Id.Entry}.pages.STAGE_3.options.SHOVEL_3")
                .ThatDoesDamage(Damage3)
            : new EventOption(this, null, $"{Id.Entry}.pages.STAGE_3.options.SHOVEL_3_LOCKED");

        EventOption stop = new(
            this,
            StopAsync,
            $"{Id.Entry}.pages.STAGE_3.options.STOP");

        return [shovel3, stop];
    }

    private bool BeginSettlement()
    {
        if (IsFinished || _settling || EventOwner.Creature.IsDead)
            return false;
        _settling = true;
        return true;
    }

    private void ShowStage(int stage)
    {
        _settling = false;
        if (EventOwner.Creature.IsDead)
        {
            Finish("BURNED.loss");
            return;
        }

        switch (stage)
        {
            case 2:
            {
                LocString desc = L10NLookup($"{Id.Entry}.pages.STAGE_2.description");
                DynamicVars.AddTo(desc);
                SetEventState(desc, BuildStage2Options());
                break;
            }
            case 3:
            {
                LocString desc = L10NLookup($"{Id.Entry}.pages.STAGE_3.description");
                DynamicVars.AddTo(desc);
                SetEventState(desc, BuildStage3Options());
                break;
            }
            default:
                SetEventState(InitialDescription, GenerateInitialOptions());
                break;
        }
    }

    private static async Task<CardModel?> SelectRemovableCardAsync(Player player)
    {
        var prefs = new CardSelectorPrefs(CardSelectorPrefs.RemoveSelectionPrompt, 1)
        {
            Cancelable = true,
            RequireManualConfirmation = true,
        };
        return (await CardSelectCmd.FromDeckForRemoval(player, prefs)).FirstOrDefault();
    }

    private async Task ShovelStage1Async()
    {
        if (!BeginSettlement())
            return;

        Player player = EventOwner;
        if (!player.Deck.Cards.Any(static c => c.IsRemovable))
        {
            ShowStage(1);
            return;
        }

        CardModel? selected = await SelectRemovableCardAsync(player);
        if (selected == null || player.Creature.IsDead || !player.Deck.Cards.Contains(selected))
        {
            ShowStage(1);
            return;
        }

        await ThingsEventHelpers.DealUnblockableDamageAsync(player, Damage1);
        if (player.Creature.IsDead)
        {
            Finish("BURNED.loss");
            return;
        }

        await CardPileCmd.RemoveFromDeck([selected]);
        await PlayerCmd.GainGold(Stage1Gold, player);
        ShowStage(2);
    }

    private async Task ShovelStage2Async()
    {
        if (!BeginSettlement())
            return;

        Player player = EventOwner;
        if (!player.Deck.Cards.Any(static c => c.IsRemovable))
        {
            ShowStage(2);
            return;
        }

        CardModel? selected = await SelectRemovableCardAsync(player);
        if (selected == null || player.Creature.IsDead || !player.Deck.Cards.Contains(selected))
        {
            ShowStage(2);
            return;
        }

        await ThingsEventHelpers.DealUnblockableDamageAsync(player, Damage2);
        if (player.Creature.IsDead)
        {
            Finish("BURNED.loss");
            return;
        }

        await CardPileCmd.RemoveFromDeck([selected]);

        List<CardModel> upgradable = player.Deck.Cards
            .Where(static c => c.IsUpgradable)
            .ToList();
        if (upgradable.Count > 0)
        {
            List<CardModel> toUpgrade = upgradable
                .StableShuffle(Rng)
                .Take(Stage2Upgrades)
                .ToList();
            CardCmd.Upgrade(toUpgrade, CardPreviewStyle.MessyLayout);
        }

        ShowStage(3);
    }

    private async Task ShovelStage3Async()
    {
        if (!BeginSettlement())
            return;

        Player player = EventOwner;
        if (!player.Deck.Cards.Any(static c => c.IsRemovable))
        {
            ShowStage(3);
            return;
        }

        CardModel? selected = await SelectRemovableCardAsync(player);
        if (selected == null || player.Creature.IsDead || !player.Deck.Cards.Contains(selected))
        {
            ShowStage(3);
            return;
        }

        await ThingsEventHelpers.DealUnblockableDamageAsync(player, Damage3);
        if (player.Creature.IsDead)
        {
            Finish("BURNED.loss");
            return;
        }

        await CardPileCmd.RemoveFromDeck([selected]);
        await ThingsEventHelpers.ObtainGrabBagRelicAsync(player, RelicRarity.Rare);
        Finish("SHOVEL_3.description");
    }

    private async Task TakeCharredAsync()
    {
        if (!BeginSettlement())
            return;

        Player player = EventOwner;
        List<CardModel> pool = ModelDb.CardPool<ColorlessCardPool>()
            .GetUnlockedCards(player.UnlockState, player.RunState.CardMultiplayerConstraint)
            .Where(static c => c.CanBeGeneratedByModifiers && c.Rarity != CardRarity.Token)
            .OrderBy(static c => c.Id.Entry, StringComparer.Ordinal)
            .ToList();

        if (pool.Count == 0)
        {
            pool = ModelDb.CardPool<ColorlessCardPool>()
                .GetUnlockedCards(player.UnlockState, player.RunState.CardMultiplayerConstraint)
                .Where(static c => c.Rarity != CardRarity.Token)
                .OrderBy(static c => c.Id.Entry, StringComparer.Ordinal)
                .ToList();
        }

        if (pool.Count > 0)
        {
            CardModel? canonical = Rng.NextItem(pool);
            if (canonical != null)
            {
                CardModel card = player.RunState.CreateCard(canonical, player);
                if (card.IsUpgradable)
                    CardCmd.Upgrade(card, CardPreviewStyle.None);

                CardPileAddResult added = await CardPileCmd.Add(card, PileType.Deck);
                CardCmd.PreviewCardPileAdd(added, 1.3f, CardPreviewStyle.EventLayout);
            }
        }

        Finish("TAKE_CHARRED.description");
    }

    private Task StopAsync()
    {
        if (!BeginSettlement())
            return Task.CompletedTask;

        Finish("STOP.description");
        return Task.CompletedTask;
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
