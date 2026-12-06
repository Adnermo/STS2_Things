using System;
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
using STS2_Things.Core.Models;
using STS2_Things.Relics;

namespace STS2_Things.Events;

/// <summary>
/// Act 3 Journey event: 「未打烊的餐车后厨 / After-Hours Galley」.
/// - PACK_CLOCHE: Discard a pre-rolled held Potion to obtain 「银盖餐盒」 (<see cref="ThingsSilverCloche"/>).
/// - STEAL_STEW: Gain 5 Max HP and heal 35% Max HP; obtain 「吃撑了」 (<see cref="ThingsStuffedStomach"/>).
/// - SIP_ESPRESSO: Upgrade 1 chosen Skill in Deck (or heal 15 HP if no upgradable Skill exists).
/// </summary>
public sealed class ThingsAfterHoursGalley : ThingsEventModel
{
    public const int StewHealPercent = 35;
    public const int StewMaxHp = 5;
    public const int EspressoHeal = 15;
    public const int DuplicateRelicFallbackGold = 120;

    private PotionModel? _targetPotion;
    private bool _targetRolled;
    private bool _settling;

    public PotionModel? TargetPotion => _targetPotion;

    protected override void AfterCloned()
    {
        base.AfterCloned();
        _targetPotion = null;
        _targetRolled = false;
        _settling = false;
    }

    protected override IEnumerable<DynamicVar> CanonicalVars =>
    [
        new StringVar("TargetPotion"),
        new HealVar("StewHeal", 1m),
        new MaxHpVar("StewMaxHp", StewMaxHp),
        new HealVar("EspressoHeal", EspressoHeal),
    ];

    public static int ComputeStewHeal(int maxHp) =>
        Math.Max(1, (int)Math.Round(maxHp * (StewHealPercent / 100m), MidpointRounding.AwayFromZero));

    public static int ComputeStewHeal(Player player) =>
        ComputeStewHeal(player.Creature.MaxHp);

    public override bool IsAllowed(IRunState runState) =>
        runState.Players.Any(static p => !p.Creature.IsDead);

    public override IEnumerable<LocString> GameInfoOptions =>
        DepthsEventDefaults.DescribeOptions(this, "PACK_CLOCHE", "STEAL_STEW", "SIP_ESPRESSO");

    public override IEnumerable<string> GetAssetPaths(IRunState runState) =>
        base.GetAssetPaths(runState)
            .Concat([
                ModelDb.Relic<ThingsSilverCloche>().PackedIconPath,
                ModelDb.Relic<ThingsStuffedStomach>().PackedIconPath,
            ])
            .Distinct();

    protected override Task BeforeEventStarted(bool isPreFinished)
    {
        if (!isPreFinished)
        {
            PlayerCanModifyPotions = false;
            EnsureTargetPotionRolled();
        }
        return Task.CompletedTask;
    }

    protected override void OnEventFinished()
    {
        if (Owner != null)
            PlayerCanModifyPotions = true;
    }

    public override void CalculateVars()
    {
        if (Owner == null)
            return;

        EnsureTargetPotionRolled();
    }

    private PotionModel? EnsureTargetPotionRolled()
    {
        if (Owner == null)
            return null;

        if (!_targetRolled || (_targetPotion != null && !EventOwner.Potions.Contains(_targetPotion)))
        {
            _targetRolled = true;
            List<PotionModel> held = EventOwner.Potions.ToList();
            _targetPotion = held.Count > 0 ? Rng.NextItem(held) : null;
        }

        SyncDynamicVars();
        return _targetPotion;
    }

    private void SyncDynamicVars()
    {
        if (Owner == null)
            return;

        ((StringVar)DynamicVars["TargetPotion"]).StringValue = _targetPotion?.Title.GetFormattedText() ?? string.Empty;
        DynamicVars["StewHeal"].BaseValue = ComputeStewHeal(EventOwner.Creature.MaxHp + StewMaxHp);
    }

    protected override IReadOnlyList<EventOption> GenerateInitialOptions()
    {
        PotionModel? targetPotion = EnsureTargetPotionRolled();

        EventOption clocheOption = targetPotion != null
            ? new EventOption(
                this,
                PackClocheAsync,
                InitialOptionKey("PACK_CLOCHE"),
                HoverTipFactory.FromRelic<ThingsSilverCloche>()
                    .Concat(targetPotion.HoverTips)
                    .DistinctBy(static tip => tip.Id))
            : new EventOption(
                this,
                null,
                InitialOptionKey("PACK_CLOCHE_LOCKED"),
                HoverTipFactory.FromRelic<ThingsSilverCloche>());

        EventOption stewOption = new(
            this,
            StealStewAsync,
            InitialOptionKey("STEAL_STEW"),
            HoverTipFactory.FromRelic<ThingsStuffedStomach>());

        bool hasUpgradableSkill = EventOwner.Deck.Cards.Any(static c => c.Type == CardType.Skill && c.IsUpgradable);
        EventOption espressoOption = hasUpgradableSkill
            ? new EventOption(this, SipEspressoUpgradeAsync, InitialOptionKey("SIP_ESPRESSO"))
            : new EventOption(this, SipEspressoHealAsync, InitialOptionKey("SIP_ESPRESSO_HEAL"));

        return [clocheOption, stewOption, espressoOption];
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

    private async Task PackClocheAsync()
    {
        if (!BeginSettlement())
            return;

        Player player = EventOwner;
        PotionModel? targetPotion = _targetPotion;
        if (targetPotion == null || !player.Potions.Contains(targetPotion))
        {
            _targetRolled = false;
            CancelToInitial();
            return;
        }

        await PotionCmd.Discard(targetPotion);

        if (player.Relics.All(static r => r is not ThingsSilverCloche))
            await RelicCmd.Obtain<ThingsSilverCloche>(player);
        else
            await PlayerCmd.GainGold(DuplicateRelicFallbackGold, player);

        Finish("PACK_CLOCHE.description");
    }

    private async Task StealStewAsync()
    {
        if (!BeginSettlement())
            return;

        Player player = EventOwner;
        await CreatureCmd.GainMaxHp(player.Creature, StewMaxHp);
        int stewHeal = ComputeStewHeal(player);
        DynamicVars["StewHeal"].BaseValue = stewHeal;
        await CreatureCmd.Heal(player.Creature, stewHeal);

        if (player.Relics.OfType<ThingsStuffedStomach>().FirstOrDefault() is { } existing)
            existing.Extend();
        else
            await RelicCmd.Obtain<ThingsStuffedStomach>(player);

        Finish("STEAL_STEW.description");
    }

    private async Task SipEspressoUpgradeAsync()
    {
        if (!BeginSettlement())
            return;

        Player player = EventOwner;
        if (!player.Deck.Cards.Any(static c => c.Type == CardType.Skill && c.IsUpgradable))
        {
            CancelToInitial();
            return;
        }

        var prefs = new CardSelectorPrefs(L10NLookup($"{Id.Entry}.espressoPrompt"), 1)
        {
            Cancelable = true,
            RequireManualConfirmation = true,
        };
        CardModel? selected = (await CardSelectCmd.FromDeckGeneric(
            player,
            prefs,
            static c => c.Type == CardType.Skill && c.IsUpgradable)).FirstOrDefault();

        if (selected == null
            || player.Creature.IsDead
            || !player.Deck.Cards.Contains(selected)
            || !selected.IsUpgradable)
        {
            CancelToInitial();
            return;
        }

        CardCmd.Upgrade(selected, CardPreviewStyle.EventLayout);
        Finish("SIP_ESPRESSO.description");
    }

    private async Task SipEspressoHealAsync()
    {
        if (!BeginSettlement())
            return;

        await CreatureCmd.Heal(EventOwner.Creature, EspressoHeal);
        Finish("SIP_ESPRESSO_HEAL.description");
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
