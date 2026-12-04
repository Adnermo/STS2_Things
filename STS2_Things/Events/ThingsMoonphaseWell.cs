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
using STS2_Things.Core.Models;
using STS2_Things.Relics;

namespace STS2_Things.Events;

/// <summary>
/// Act 3 Journey event: 「月相石井 / Moonphase Well」.
/// - AWAIT_FULL_MOON -> opens OFFER_PAGE:
///   Initially locks onto a deterministic relic from the player's HIGHEST tradable rarity tier.
///   Inside OFFER_PAGE:
///     * CONFIRM_TRADE: Remove {TargetRelic} -> obtain 「满月石盘」 (<see cref="ThingsFullMoonDial"/>).
///     * SWITCH_RELIC: Lose 5 HP (+3 HP per additional switch: 5 -> 8 -> 11 -> ...) to switch {TargetRelic}
///       to a different random tradable owned relic.
///     * BACK: Return to INITIAL while preserving current {TargetRelic} and escalating HP cost.
/// - SCOOP_NEW_MOON: Remove 1 chosen card from Deck + heal 15% Max HP.
/// - SHATTER_REFLECTION: Transform up to 2 chosen Basic cards (fallback: 1 transformable card) into random Upgraded cards.
/// </summary>
public sealed class ThingsMoonphaseWell : ThingsEventModel
{
    public const int BaseRerollDamage = 5;
    public const int RerollDamageStep = 3;
    public const int NewMoonHealPercent = 15;
    public const int MaxBasicTransforms = 2;
    public const int DuplicateRelicFallbackGold = 120;

    private RelicModel? _targetRelic;
    private bool _targetRolled;
    private int _rerollCount;
    private bool _settling;

    public RelicModel? TargetRelic => _targetRelic;
    public int RerollCount => _rerollCount;
    public int CurrentRerollDamage => BaseRerollDamage + _rerollCount * RerollDamageStep;

    protected override void AfterCloned()
    {
        base.AfterCloned();
        _targetRelic = null;
        _targetRolled = false;
        _rerollCount = 0;
        _settling = false;
    }

    protected override IEnumerable<DynamicVar> CanonicalVars =>
    [
        new StringVar("TargetRelic"),
        new DamageVar("RerollDamage", BaseRerollDamage, ValueProp.Unblockable | ValueProp.Unpowered),
        new IntVar("RerollStep", RerollDamageStep),
        new HealVar("NewMoonHeal", 1m),
        new IntVar("HealPercent", NewMoonHealPercent),
        new CardsVar("TransformCount", MaxBasicTransforms),
    ];

    public static int ComputeNewMoonHeal(Player player) =>
        Math.Max(1, (int)Math.Round(player.Creature.MaxHp * (NewMoonHealPercent / 100m), MidpointRounding.AwayFromZero));

    public static int GetRarityRank(RelicRarity rarity) => rarity switch
    {
        RelicRarity.Ancient => 7,
        RelicRarity.Rare => 6,
        RelicRarity.Shop => 5,
        RelicRarity.Uncommon => 4,
        RelicRarity.Event => 3,
        RelicRarity.Common => 2,
        RelicRarity.Starter => 1,
        _ => 0,
    };

    private static List<RelicModel> GetTradableRelics(Player player) =>
        player.Relics.Where(static r => r.IsTradable).ToList();

    private RelicModel? EnsureTargetRelicRolled()
    {
        if (Owner == null)
            return null;

        if (!_targetRolled || (_targetRelic != null && !EventOwner.Relics.Contains(_targetRelic)))
        {
            _targetRolled = true;
            List<RelicModel> tradable = GetTradableRelics(EventOwner);
            if (tradable.Count == 0)
            {
                _targetRelic = null;
            }
            else
            {
                int highestRank = tradable.Max(static r => GetRarityRank(r.Rarity));
                List<RelicModel> highestTier = tradable
                    .Where(r => GetRarityRank(r.Rarity) == highestRank)
                    .ToList();
                _targetRelic = Rng.NextItem(highestTier);
            }
        }

        SyncDynamicVars();
        return _targetRelic;
    }

    private void SyncDynamicVars()
    {
        if (Owner == null)
            return;

        ((StringVar)DynamicVars["TargetRelic"]).StringValue = _targetRelic?.Title.GetFormattedText() ?? string.Empty;
        DynamicVars["RerollDamage"].BaseValue = CurrentRerollDamage;
        DynamicVars["NewMoonHeal"].BaseValue = ComputeNewMoonHeal(EventOwner);

        int basicCount = EventOwner.Deck.Cards.Count(static c => c.Rarity == CardRarity.Basic && c.IsTransformable);
        int anyCount = EventOwner.Deck.Cards.Count(static c => c.IsTransformable);
        DynamicVars["TransformCount"].BaseValue = basicCount > 0
            ? Math.Min(MaxBasicTransforms, basicCount)
            : (anyCount > 0 ? 1 : 0);
    }

    public override void CalculateVars()
    {
        if (Owner == null)
            return;

        EnsureTargetRelicRolled();
    }

    public override bool IsAllowed(IRunState runState) =>
        runState.Players.Any(static player => !player.Creature.IsDead);

    public override IEnumerable<LocString> GameInfoOptions =>
        DepthsEventDefaults.DescribeOptions(this, "AWAIT_FULL_MOON", "SCOOP_NEW_MOON", "SHATTER_REFLECTION");

    public override IEnumerable<string> GetAssetPaths(IRunState runState) =>
        base.GetAssetPaths(runState)
            .Concat([ModelDb.Relic<ThingsFullMoonDial>().PackedIconPath])
            .Distinct();

    protected override IReadOnlyList<EventOption> GenerateInitialOptions()
    {
        RelicModel? targetRelic = EnsureTargetRelicRolled();

        EventOption fullMoonOption = targetRelic != null
            ? new EventOption(
                this,
                OpenOfferPageAsync,
                InitialOptionKey("AWAIT_FULL_MOON"),
                HoverTipFactory.FromRelic<ThingsFullMoonDial>()
                    .Concat(targetRelic.HoverTips)
                    .DistinctBy(static tip => tip.Id))
            : new EventOption(
                this,
                null,
                InitialOptionKey("AWAIT_FULL_MOON_LOCKED"),
                HoverTipFactory.FromRelic<ThingsFullMoonDial>());

        bool hasRemovable = EventOwner.Deck.Cards.Any(static c => c.IsRemovable);
        EventOption newMoonOption = new(
            this,
            ScoopNewMoonAsync,
            InitialOptionKey(hasRemovable ? "SCOOP_NEW_MOON" : "SCOOP_NEW_MOON_HEAL_ONLY"));

        int basicCount = EventOwner.Deck.Cards.Count(static c => c.Rarity == CardRarity.Basic && c.IsTransformable);
        int anyCount = EventOwner.Deck.Cards.Count(static c => c.IsTransformable);
        EventOption shatterOption = basicCount > 0
            ? new EventOption(
                this,
                ShatterReflectionAsync,
                InitialOptionKey("SHATTER_REFLECTION"),
                HoverTipFactory.Static(StaticHoverTip.Transform))
            : anyCount > 0
                ? new EventOption(
                    this,
                    ShatterReflectionAsync,
                    InitialOptionKey("SHATTER_REFLECTION_ANY"),
                    HoverTipFactory.Static(StaticHoverTip.Transform))
                : new EventOption(
                    this,
                    null,
                    InitialOptionKey("SHATTER_REFLECTION_LOCKED"),
                    HoverTipFactory.Static(StaticHoverTip.Transform));

        return [fullMoonOption, newMoonOption, shatterOption];
    }

    private IReadOnlyList<EventOption> BuildOfferPageOptions()
    {
        RelicModel? targetRelic = EnsureTargetRelicRolled();
        int tradableCount = GetTradableRelics(EventOwner).Count;
        int rerollDamage = CurrentRerollDamage;

        EventOption confirmOption = targetRelic != null
            ? new EventOption(
                    this,
                    ConfirmTradeAsync,
                    $"{Id.Entry}.pages.OFFER_PAGE.options.CONFIRM_TRADE",
                    HoverTipFactory.FromRelic<ThingsFullMoonDial>()
                        .Concat(targetRelic.HoverTips)
                        .DistinctBy(static tip => tip.Id))
                .ThatHasDynamicTitle()
            : new EventOption(
                this,
                null,
                InitialOptionKey("AWAIT_FULL_MOON_LOCKED"),
                HoverTipFactory.FromRelic<ThingsFullMoonDial>());

        EventOption switchOption = targetRelic != null && tradableCount > 1
            ? new EventOption(
                    this,
                    SwitchRelicAsync,
                    $"{Id.Entry}.pages.OFFER_PAGE.options.SWITCH_RELIC")
                .ThatDoesDamage(rerollDamage)
            : new EventOption(
                this,
                null,
                $"{Id.Entry}.pages.OFFER_PAGE.options.SWITCH_RELIC_LOCKED");

        EventOption backOption = new(
            this,
            BackToInitialAsync,
            $"{Id.Entry}.pages.OFFER_PAGE.options.BACK");

        return [confirmOption, switchOption, backOption];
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

    private Task OpenOfferPageAsync()
    {
        if (IsFinished || _settling || EventOwner.Creature.IsDead)
            return Task.CompletedTask;

        if (EnsureTargetRelicRolled() == null)
        {
            SetEventState(InitialDescription, GenerateInitialOptions());
            return Task.CompletedTask;
        }

        SetEventState(L10NLookup($"{Id.Entry}.pages.OFFER_PAGE.description"), BuildOfferPageOptions());
        return Task.CompletedTask;
    }

    private async Task ConfirmTradeAsync()
    {
        if (!BeginSettlement())
            return;

        Player player = EventOwner;
        RelicModel? targetRelic = _targetRelic;
        if (targetRelic == null || !player.Relics.Contains(targetRelic))
        {
            _settling = false;
            _targetRolled = false;
            SetEventState(InitialDescription, GenerateInitialOptions());
            return;
        }

        await RelicCmd.Remove(targetRelic);

        if (player.Relics.All(static r => r is not ThingsFullMoonDial))
            await RelicCmd.Obtain<ThingsFullMoonDial>(player);
        else
            await PlayerCmd.GainGold(DuplicateRelicFallbackGold, player);

        Finish("CONFIRM_TRADE.description");
    }

    private async Task SwitchRelicAsync()
    {
        if (IsFinished || _settling || EventOwner.Creature.IsDead)
            return;

        Player player = EventOwner;
        List<RelicModel> others = player.Relics
            .Where(r => r.IsTradable && !ReferenceEquals(r, _targetRelic))
            .ToList();
        if (others.Count == 0)
        {
            SetEventState(L10NLookup($"{Id.Entry}.pages.OFFER_PAGE.description"), BuildOfferPageOptions());
            return;
        }

        _settling = true;
        int damage = CurrentRerollDamage;
        await ThingsEventHelpers.DealUnblockableDamageAsync(player, damage);
        if (player.Creature.IsDead)
        {
            Finish("SWITCH_RELIC.loss");
            return;
        }

        _rerollCount++;
        others = player.Relics
            .Where(r => r.IsTradable && !ReferenceEquals(r, _targetRelic))
            .ToList();
        if (others.Count > 0)
            _targetRelic = Rng.NextItem(others);

        SyncDynamicVars();
        _settling = false;
        SetEventState(L10NLookup($"{Id.Entry}.pages.OFFER_PAGE.description"), BuildOfferPageOptions());
    }

    private Task BackToInitialAsync()
    {
        if (IsFinished || _settling || EventOwner.Creature.IsDead)
            return Task.CompletedTask;

        SetEventState(InitialDescription, GenerateInitialOptions());
        return Task.CompletedTask;
    }

    private async Task ScoopNewMoonAsync()
    {
        if (!BeginSettlement())
            return;

        Player player = EventOwner;
        if (player.Deck.Cards.Any(static c => c.IsRemovable))
        {
            var prefs = new CardSelectorPrefs(CardSelectorPrefs.RemoveSelectionPrompt, 1)
            {
                Cancelable = true,
                RequireManualConfirmation = true,
            };
            CardModel? selected = (await CardSelectCmd.FromDeckForRemoval(player, prefs)).FirstOrDefault();
            if (selected == null || player.Creature.IsDead || !player.Deck.Cards.Contains(selected))
            {
                CancelToInitial();
                return;
            }

            await CardPileCmd.RemoveFromDeck([selected]);
        }

        await CreatureCmd.Heal(player.Creature, ComputeNewMoonHeal(player));
        Finish("SCOOP_NEW_MOON.description");
    }

    private async Task ShatterReflectionAsync()
    {
        if (!BeginSettlement())
            return;

        Player player = EventOwner;
        List<CardModel> basicTransformables = player.Deck.Cards
            .Where(static c => c.Rarity == CardRarity.Basic && c.IsTransformable)
            .ToList();
        bool useBasicOnly = basicTransformables.Count > 0;
        int available = useBasicOnly
            ? basicTransformables.Count
            : player.Deck.Cards.Count(static c => c.IsTransformable);

        if (available <= 0)
        {
            CancelToInitial();
            return;
        }

        int maxSelect = useBasicOnly ? Math.Min(MaxBasicTransforms, available) : 1;
        var prefs = new CardSelectorPrefs(CardSelectorPrefs.TransformSelectionPrompt, 1, maxSelect)
        {
            Cancelable = true,
            RequireManualConfirmation = true,
        };

        List<CardModel> selected = useBasicOnly
            ? (await CardSelectCmd.FromDeckGeneric(
                player,
                prefs,
                static c => c != null && c.Rarity == CardRarity.Basic && c.IsTransformable)).ToList()
            : (await CardSelectCmd.FromDeckForTransformation(player, prefs)).ToList();

        if (selected.Count == 0 || player.Creature.IsDead)
        {
            CancelToInitial();
            return;
        }

        foreach (CardModel card in selected)
        {
            if (!player.Deck.Cards.Contains(card) || !card.IsTransformable)
                continue;

            CardPileAddResult result = await CardCmd.TransformToRandom(card, Rng, CardPreviewStyle.None);
            if (result.cardAdded is { } transformed)
            {
                if (transformed.IsUpgradable)
                    CardCmd.Upgrade(transformed, CardPreviewStyle.None);
                CardCmd.Preview(transformed, 1.3f, CardPreviewStyle.EventLayout);
            }
        }

        Finish("SHATTER_REFLECTION.description");
    }

    private void Finish(string pageSuffix)
    {
        if (!IsFinished)
            SetEventFinished(L10NLookup($"{Id.Entry}.pages.{pageSuffix}"));
    }
}
