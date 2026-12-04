using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using MegaCrit.Sts2.Core.CardSelection;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.Entities.Players;
using MegaCrit.Sts2.Core.Events;
using MegaCrit.Sts2.Core.Extensions;
using MegaCrit.Sts2.Core.HoverTips;
using MegaCrit.Sts2.Core.Localization;
using MegaCrit.Sts2.Core.Localization.DynamicVars;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Nodes.CommonUi;
using MegaCrit.Sts2.Core.Runs;
using STS2_Things.Acts;
using STS2_Things.Cards;
using STS2_Things.Core.Models;
using STS2_Things.Powers;

namespace STS2_Things.Events;

/// <summary>
/// Act 3 Journey event: 「旋转书库的活字装订台 / The Rotating Bindery」.
/// - TYPESET: 3-stage modular custom card crafter (Attack / Skill / Power base -> 3 of 4 movable-type stamps -> Bound Folio).
/// - GUILLOTINE: Cancelable 1-card Deck removal; if the removed card is a Curse, grants +40 Gold and 1 random Upgrade.
/// </summary>
public sealed class ThingsRotatingBindery : ThingsEventModel
{
    public const int CurseRemovalBonusGold = 40;
    public const int OfferedStampCount = 3;

    private bool _settling;
    private CardType _chosenCardType;

    protected override void AfterCloned()
    {
        base.AfterCloned();
        _settling = false;
        _chosenCardType = CardType.Attack;
    }

    protected override IEnumerable<DynamicVar> CanonicalVars =>
    [
        new GoldVar("CurseBonusGold", CurseRemovalBonusGold),
        new IntVar("BaseDamage", ThingsBoundFolio.BaseAttackDamage),
        new IntVar("BaseBlock", ThingsBoundFolio.BaseSkillBlock),
        new IntVar("SplitDamage", ThingsBoundFolio.TwinPressHitDamage),
        new IntVar("MultiHit", ThingsBoundFolio.TwinPressHits),
        new IntVar("BlotterStacks", ThingsBoundFolio.BlotterWeakStacks),
        new IntVar("BookmarkDraw", ThingsBoundFolio.BookmarkDrawCount),
        new IntVar("GiltVigor", ThingsBoundFolio.GiltVigorStacks),
        new IntVar("MarginDraw", ThingsBoundFolio.MarginNotesDrawCount),
        new EnergyVar("NextTurnEnergy", ThingsBoundFolio.VellumFoldEnergy),
        new IntVar("BrassClaspBlur", ThingsBoundFolio.BrassClaspBlurStacks),
        new IntVar("MarginWardBlock", ThingsMarginWardPower.DefaultBlockAmount),
        new IntVar("InkVolleyDamage", ThingsInkVolleyPower.DefaultDamageAmount),
        new IntVar("VolleyTrigger", ThingsInkVolleyPower.TriggerThreshold),
        new IntVar("ErrataUpgrades", ThingsBoundFolio.LivingErrataUpgradeStacks),
        new IntVar("PlatingStacks", ThingsBoundFolio.PlatingSealStacks),
    ];

    public override bool IsAllowed(IRunState runState) =>
        runState.Act is ThingsJourney
        && runState.Players.Any(static player => !player.Creature.IsDead && player.Deck.Cards.Count > 0);

    public override IEnumerable<LocString> GameInfoOptions =>
        DepthsEventDefaults.DescribeOptions(this, "TYPESET", "GUILLOTINE");

    public override IEnumerable<string> GetAssetPaths(IRunState runState) =>
        base.GetAssetPaths(runState)
            .Concat(ModelDb.Card<ThingsBoundFolio>().AllPortraitPaths)
            .Distinct();

    protected override IReadOnlyList<EventOption> GenerateInitialOptions()
    {
        bool hasRemovable = EventOwner.Deck.Cards.Any(static card => card.IsRemovable);
        EventOption typesetOption = new(
            this,
            ChooseCardTypeAsync,
            InitialOptionKey("TYPESET"),
            GetBaseHoverTip(CardType.Attack));

        EventOption guillotineOption = hasRemovable
            ? new EventOption(this, UseGuillotineAsync, InitialOptionKey("GUILLOTINE"))
            : new EventOption(this, null, InitialOptionKey("GUILLOTINE_LOCKED"));

        return [typesetOption, guillotineOption];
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

    private CardHoverTip GetBaseHoverTip(CardType cardType)
    {
        ThingsBoundFolio folio = EventOwner.RunState.CreateCard<ThingsBoundFolio>(EventOwner);
        folio.BoundType = cardType;
        folio.BoundStamp = ThingsBoundFolio.FolioStamp.None;
        return new CardHoverTip(folio);
    }

    private IEnumerable<IHoverTip> GetStampOptionHoverTips(ThingsBoundFolio.FolioStamp stamp)
    {
        ThingsBoundFolio folio = EventOwner.RunState.CreateCard<ThingsBoundFolio>(EventOwner);
        folio.BoundType = _chosenCardType;
        folio.BoundStamp = stamp;
        return new IHoverTip[] { new CardHoverTip(folio) }
            .Concat(ThingsBoundFolio.GetStampHoverTips(stamp));
    }

    private Task ChooseCardTypeAsync()
    {
        if (IsFinished || _settling || EventOwner.Creature.IsDead)
            return Task.CompletedTask;

        IReadOnlyList<EventOption> typeOptions =
        [
            new EventOption(
                this,
                () => SelectStampForTypeAsync(CardType.Attack),
                $"{Id.Entry}.pages.CHOOSE_TYPE.options.ATTACK",
                GetBaseHoverTip(CardType.Attack)),
            new EventOption(
                this,
                () => SelectStampForTypeAsync(CardType.Skill),
                $"{Id.Entry}.pages.CHOOSE_TYPE.options.SKILL",
                GetBaseHoverTip(CardType.Skill)),
            new EventOption(
                this,
                () => SelectStampForTypeAsync(CardType.Power),
                $"{Id.Entry}.pages.CHOOSE_TYPE.options.POWER",
                GetBaseHoverTip(CardType.Power)),
        ];

        SetEventState(L10NLookup($"{Id.Entry}.pages.CHOOSE_TYPE.description"), typeOptions);
        return Task.CompletedTask;
    }

    private Task SelectStampForTypeAsync(CardType cardType)
    {
        if (IsFinished || _settling || EventOwner.Creature.IsDead)
            return Task.CompletedTask;

        _chosenCardType = cardType;
        List<ThingsBoundFolio.FolioStamp> rolled = ThingsBoundFolio
            .GetStampsForType(cardType)
            .TakeRandom(OfferedStampCount, Rng)
            .ToList();

        List<EventOption> stampOptions = new(rolled.Count);
        foreach (ThingsBoundFolio.FolioStamp stamp in rolled)
        {
            ThingsBoundFolio.FolioStamp captured = stamp;
            stampOptions.Add(new EventOption(
                this,
                () => BindFolioWithStampAsync(captured),
                GetStampLocKey(captured),
                GetStampOptionHoverTips(captured)));
        }

        SetEventState(L10NLookup($"{Id.Entry}.pages.CHOOSE_STAMP.description"), stampOptions);
        return Task.CompletedTask;
    }

    private async Task BindFolioWithStampAsync(ThingsBoundFolio.FolioStamp stamp)
    {
        if (!BeginSettlement())
            return;

        Player player = EventOwner;
        ThingsBoundFolio folio = player.RunState.CreateCard<ThingsBoundFolio>(player);
        folio.BoundType = _chosenCardType;
        folio.BoundStamp = stamp;

        CardPileAddResult added = await CardPileCmd.Add(folio, PileType.Deck);
        CardCmd.PreviewCardPileAdd(added, 1.8f, CardPreviewStyle.EventLayout);
        await Cmd.CustomScaledWait(0.4f, 1.0f);
        Finish("DONE.description");
    }

    private async Task UseGuillotineAsync()
    {
        if (!BeginSettlement())
            return;

        Player player = EventOwner;
        if (!player.Deck.Cards.Any(static card => card.IsRemovable))
        {
            CancelToInitial();
            return;
        }

        CardModel? selected = (await CardSelectCmd.FromDeckForRemoval(
            player,
            new CardSelectorPrefs(L10NLookup($"{Id.Entry}.removePrompt"), 1)
            {
                Cancelable = true,
                RequireManualConfirmation = true,
            },
            static card => card.IsRemovable)).FirstOrDefault();

        if (selected == null || player.Creature.IsDead || !player.Deck.Cards.Contains(selected) || !selected.IsRemovable)
        {
            CancelToInitial();
            return;
        }

        bool wasCurse = selected.Type == CardType.Curse;
        await CardPileCmd.RemoveFromDeck(selected);

        if (wasCurse && !player.Creature.IsDead)
        {
            await PlayerCmd.GainGold(CurseRemovalBonusGold, player);
            List<CardModel> upgradable = player.Deck.Cards.Where(static card => card.IsUpgradable).ToList();
            if (upgradable.Count > 0)
            {
                CardModel bonusCard = Rng.NextItem(upgradable)!;
                CardCmd.Upgrade(bonusCard, CardPreviewStyle.EventLayout);
            }
            await Cmd.CustomScaledWait(0.4f, 1.0f);
            Finish("GUILLOTINE_CURSE.description");
            return;
        }

        Finish("GUILLOTINE_DONE.description");
    }

    private string GetStampLocKey(ThingsBoundFolio.FolioStamp stamp) => stamp switch
    {
        ThingsBoundFolio.FolioStamp.TwinPress => $"{Id.Entry}.pages.CHOOSE_STAMP.options.TWIN_PRESS",
        ThingsBoundFolio.FolioStamp.Blotter => $"{Id.Entry}.pages.CHOOSE_STAMP.options.BLOTTER",
        ThingsBoundFolio.FolioStamp.Bookmark => $"{Id.Entry}.pages.CHOOSE_STAMP.options.BOOKMARK",
        ThingsBoundFolio.FolioStamp.GiltEdge => $"{Id.Entry}.pages.CHOOSE_STAMP.options.GILT_EDGE",
        ThingsBoundFolio.FolioStamp.MarginNotes => $"{Id.Entry}.pages.CHOOSE_STAMP.options.MARGIN_NOTES",
        ThingsBoundFolio.FolioStamp.VellumFold => $"{Id.Entry}.pages.CHOOSE_STAMP.options.VELLUM_FOLD",
        ThingsBoundFolio.FolioStamp.QuickIndex => $"{Id.Entry}.pages.CHOOSE_STAMP.options.QUICK_INDEX",
        ThingsBoundFolio.FolioStamp.BrassClasp => $"{Id.Entry}.pages.CHOOSE_STAMP.options.BRASS_CLASP",
        ThingsBoundFolio.FolioStamp.MarginWard => $"{Id.Entry}.pages.CHOOSE_STAMP.options.MARGIN_WARD",
        ThingsBoundFolio.FolioStamp.InkVolley => $"{Id.Entry}.pages.CHOOSE_STAMP.options.INK_VOLLEY",
        ThingsBoundFolio.FolioStamp.LivingErrata => $"{Id.Entry}.pages.CHOOSE_STAMP.options.LIVING_ERRATA",
        ThingsBoundFolio.FolioStamp.PlatingSeal => $"{Id.Entry}.pages.CHOOSE_STAMP.options.PLATING_SEAL",
        _ => throw new ArgumentOutOfRangeException(nameof(stamp), stamp, null),
    };

    private void Finish(string pageSuffix)
    {
        if (!IsFinished)
            SetEventFinished(L10NLookup($"{Id.Entry}.pages.{pageSuffix}"));
    }
}
