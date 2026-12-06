using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using MegaCrit.Sts2.Core.CardSelection;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.Entities.Players;
using MegaCrit.Sts2.Core.Events;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.HoverTips;
using MegaCrit.Sts2.Core.Localization;
using MegaCrit.Sts2.Core.Localization.DynamicVars;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Models.Acts;
using MegaCrit.Sts2.Core.Runs;
using STS2_Things.Cards;
using STS2_Things.Core.Models;

namespace STS2_Things.Events;

/// <summary>
/// Act 2 Hive-exclusive event: 「贤者之石 / The Philosopher's Stone」.
/// Strictly 2 options (no Option 3 per user specification):
/// - TAKE_STONE: Add unplayable Event card <see cref="ThingsPhilosopherStoneCard"/> to Deck
///   (while in Draw/Hand/Discard during combat, every 2 player turns upgrades 1 random other upgradable card
///   in your active combat piles for the rest of combat).
/// - DEVOUR_CURSE: Choose 1 removable Curse in Deck to Remove, and lose 7 Max HP (locked if no removable Curse).
/// </summary>
public sealed class ThingsPhilosopherStoneEvent : ThingsEventModel
{
    public const int CurseDevourMaxHpLoss = 7;

    private bool _settling;

    public override bool IsShared => false;

    protected override void AfterCloned()
    {
        base.AfterCloned();
        _settling = false;
    }

    protected override IEnumerable<DynamicVar> CanonicalVars =>
    [
        new IntVar("Turns", ThingsPhilosopherStoneCard.TurnInterval),
        new MaxHpVar(CurseDevourMaxHpLoss),
        new StringVar("RemovedCurse"),
    ];

    public override bool IsAllowed(IRunState runState) =>
        runState.Act is Hive
        && runState.Players.Any(static player => !player.Creature.IsDead);

    public override IEnumerable<LocString> GameInfoOptions =>
        DepthsEventDefaults.DescribeOptions(this, "TAKE_STONE", "DEVOUR_CURSE");

    public override IEnumerable<string> GetAssetPaths(IRunState runState) =>
        base.GetAssetPaths(runState)
            .Concat(ModelDb.Card<ThingsPhilosopherStoneCard>().AllPortraitPaths)
            .Distinct();

    private static bool IsRemovableCurse(CardModel card) =>
        card.Type == CardType.Curse && card.IsRemovable;

    protected override IReadOnlyList<EventOption> GenerateInitialOptions()
    {
        EventOption takeStone = new(
            this,
            TakeStoneAsync,
            InitialOptionKey("TAKE_STONE"),
            HoverTipFactory.FromCardWithCardHoverTips<ThingsPhilosopherStoneCard>());

        bool hasCurse = EventOwner.Deck.Cards.Any(IsRemovableCurse);
        bool hasEnoughMaxHp = EventOwner.Creature.MaxHp > CurseDevourMaxHpLoss;
        bool canDevour = hasCurse && hasEnoughMaxHp;
        string devourKey = canDevour
            ? "DEVOUR_CURSE"
            : (hasCurse ? "DEVOUR_CURSE_LOW_HP_LOCKED" : "DEVOUR_CURSE_LOCKED");
        EventOption devourCurse = new(
            this,
            canDevour ? DevourCurseAsync : null,
            InitialOptionKey(devourKey));
        if (canDevour)
            devourCurse = devourCurse.ThatDecreasesMaxHp(CurseDevourMaxHpLoss);

        return [takeStone, devourCurse];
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
        LocString desc = InitialDescription;
        DynamicVars.AddTo(desc);
        SetEventState(desc, GenerateInitialOptions());
    }

    private async Task TakeStoneAsync()
    {
        if (!BeginSettlement())
            return;

        CardModel stone = EventOwner.RunState.CreateCard<ThingsPhilosopherStoneCard>(EventOwner);
        CardPileAddResult result = await CardPileCmd.Add(stone, PileType.Deck);
        CardCmd.PreviewCardPileAdd(result);
        Finish("TAKE_STONE");
    }

    private async Task DevourCurseAsync()
    {
        if (!BeginSettlement())
            return;

        Player player = EventOwner;
        List<CardModel> curses = player.Deck.Cards.Where(IsRemovableCurse).ToList();
        if (curses.Count == 0 || player.Creature.MaxHp <= CurseDevourMaxHpLoss)
        {
            CancelToInitial();
            return;
        }

        CardSelectorPrefs prefs = new(CardSelectorPrefs.RemoveSelectionPrompt, 1)
        {
            Cancelable = true,
            RequireManualConfirmation = true,
        };
        CardModel? selected = (await CardSelectCmd.FromDeckForRemoval(player, prefs, IsRemovableCurse)).FirstOrDefault();
        if (selected == null || player.Creature.IsDead || !player.Deck.Cards.Contains(selected) || !IsRemovableCurse(selected))
        {
            CancelToInitial();
            return;
        }

        await ApplyDevourCurseAsync(selected);
    }

    public async Task ApplyDevourCurseAsync(CardModel selectedCurse)
    {
        Player player = EventOwner;
        if (player.Creature.IsDead
            || player.Creature.MaxHp <= CurseDevourMaxHpLoss
            || !player.Deck.Cards.Contains(selectedCurse)
            || !IsRemovableCurse(selectedCurse))
        {
            CancelToInitial();
            return;
        }

        ((StringVar)DynamicVars["RemovedCurse"]).StringValue = selectedCurse.Title;
        await LoseEventOwnerMaxHpAsync(new ThrowingPlayerChoiceContext(), CurseDevourMaxHpLoss);
        if (player.Creature.IsDead)
        {
            Finish("DEVOUR_CURSE");
            return;
        }

        if (player.Deck.Cards.Contains(selectedCurse) && IsRemovableCurse(selectedCurse))
            await CardPileCmd.RemoveFromDeck(selectedCurse);

        Finish("DEVOUR_CURSE");
    }

    private void Finish(string pageKey)
    {
        if (IsFinished)
            return;

        LocString desc = L10NLookup($"{Id.Entry}.pages.{pageKey}.description");
        DynamicVars.AddTo(desc);
        SetEventFinished(desc);
    }
}
