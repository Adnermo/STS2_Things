using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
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
using STS2_Things.Core.Models;
using STS2_Things.Relics;

namespace STS2_Things.Events;

/// <summary>
/// Act 3 Journey event: 「裂开的浑天仪 / Cracked Armillary」.
/// Two endgame options:
/// - DAYLIGHT: Heal 30% Max HP and randomly Upgrade 1 Attack card (fallback: any upgradable card).
/// - NIGHTFALL: Lose 10 HP to obtain event relic 「偏心星环」 (<see cref="ThingsEccentricRing"/>):
///   Turn 2 +1 Energy &amp; +1 Draw (fallback: 120 Gold if already owned).
/// </summary>
public sealed class ThingsCrackedArmillary : ThingsEventModel
{
    public const int DaylightHealPercent = 30;
    public const int NightfallDamage = 10;
    public const int DuplicateRelicFallbackGold = 120;

    private bool _settling;

    protected override void AfterCloned()
    {
        base.AfterCloned();
        _settling = false;
    }

    protected override IEnumerable<DynamicVar> CanonicalVars =>
    [
        new HealVar("DaylightHeal", 1m),
        new IntVar("HealPercent", DaylightHealPercent),
        new DamageVar("NightfallDamage", NightfallDamage, ValueProp.Unblockable | ValueProp.Unpowered),
    ];

    public static int ComputeDaylightHeal(Player player) =>
        Math.Max(1, (int)Math.Round(player.Creature.MaxHp * (DaylightHealPercent / 100m), MidpointRounding.AwayFromZero));

    public override void CalculateVars()
    {
        if (Owner == null)
            return;

        DynamicVars["DaylightHeal"].BaseValue = ComputeDaylightHeal(EventOwner);
    }

    public override bool IsAllowed(IRunState runState) =>
        runState.Players.Any(static player => !player.Creature.IsDead);

    public override IEnumerable<LocString> GameInfoOptions =>
        DepthsEventDefaults.DescribeOptions(this, "DAYLIGHT", "NIGHTFALL");

    protected override IReadOnlyList<EventOption> GenerateInitialOptions()
    {
        DynamicVars["DaylightHeal"].BaseValue = ComputeDaylightHeal(EventOwner);

        EventOption daylightOption = new(
            this,
            TurnDaylightAsync,
            InitialOptionKey("DAYLIGHT"));

        EventOption nightfallOption = new EventOption(
                this,
                TurnNightfallAsync,
                InitialOptionKey("NIGHTFALL"),
                HoverTipFactory.FromRelic<ThingsEccentricRing>())
            .ThatDoesDamage(NightfallDamage);

        return [daylightOption, nightfallOption];
    }

    private bool BeginSettlement()
    {
        if (IsFinished || _settling || EventOwner.Creature.IsDead)
            return false;
        _settling = true;
        return true;
    }

    private async Task TurnDaylightAsync()
    {
        if (!BeginSettlement())
            return;

        Player player = EventOwner;
        int heal = ComputeDaylightHeal(player);
        await CreatureCmd.Heal(player.Creature, heal);

        List<CardModel> attackUpgradable = player.Deck.Cards
            .Where(static card => card.Type == CardType.Attack && card.IsUpgradable)
            .ToList();
        List<CardModel> pool = attackUpgradable.Count > 0
            ? attackUpgradable
            : player.Deck.Cards.Where(static card => card.IsUpgradable).ToList();

        if (pool.Count > 0 && Rng.NextItem(pool) is { } picked)
        {
            CardCmd.Upgrade(picked, CardPreviewStyle.EventLayout);
        }

        Finish("DAYLIGHT.description");
    }

    private async Task TurnNightfallAsync()
    {
        if (!BeginSettlement())
            return;

        Player player = EventOwner;
        await ThingsEventHelpers.DealUnblockableDamageAsync(player, NightfallDamage);
        if (player.Creature.IsDead)
        {
            Finish("NIGHTFALL.loss");
            return;
        }

        if (player.Relics.All(static r => r is not ThingsEccentricRing))
            await RelicCmd.Obtain<ThingsEccentricRing>(player);
        else
            await PlayerCmd.GainGold(DuplicateRelicFallbackGold, player);

        Finish("NIGHTFALL.description");
    }

    private void Finish(string pageSuffix)
    {
        if (!IsFinished)
            SetEventFinished(L10NLookup($"{Id.Entry}.pages.{pageSuffix}"));
    }
}
