using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Players;
using MegaCrit.Sts2.Core.Entities.Relics;
using MegaCrit.Sts2.Core.Events;
using MegaCrit.Sts2.Core.Factories;
using MegaCrit.Sts2.Core.Hooks;
using MegaCrit.Sts2.Core.HoverTips;
using MegaCrit.Sts2.Core.Localization;
using MegaCrit.Sts2.Core.Localization.DynamicVars;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Models.Relics;
using MegaCrit.Sts2.Core.Rewards;
using MegaCrit.Sts2.Core.Runs;
using MegaCrit.Sts2.Core.ValueProps;
using STS2_Things.Core.Models;

namespace STS2_Things.Events;

/// <summary>
/// Act 1 Underdocks-exclusive event: 「潜水钟 / The Diving Bell」.
/// Pure vanilla-style 2-option press-your-luck descent loop with concrete previewed prizes:
/// - Depth 0 (INITIAL): Surface safely with 40 Gold, OR Dive 1 (-6 HP) to add a concrete previewed Potion.
/// - Depth 1 (DEPTH_1): Surface with 40 Gold + concrete Potion, OR Dive 2 (-10 HP) to auto-surface with
///   40 Gold + concrete Potion + concrete previewed Common/Uncommon Relic.
/// </summary>
public sealed class ThingsDivingBell : ThingsEventModel
{
    public const int SurfaceGold = 40;
    public const int Dive1Damage = 6;
    public const int Dive2Damage = 10;
    public const int PotionBlockedGoldFallback = 35;

    private PotionModel? _depth1Potion;
    private RelicModel? _depth2Relic;
    private bool _prizesRolled;
    private bool _settling;

    public override bool IsShared => false;

    public PotionModel? Depth1Potion => _depth1Potion;

    public RelicModel? Depth2Relic => _depth2Relic;

    protected override void AfterCloned()
    {
        base.AfterCloned();
        _depth1Potion = null;
        _depth2Relic = null;
        _prizesRolled = false;
        _settling = false;
    }

    protected override IEnumerable<DynamicVar> CanonicalVars =>
    [
        new GoldVar("Gold", SurfaceGold),
        new DamageVar("Damage1", Dive1Damage, ValueProp.Unblockable | ValueProp.Unpowered),
        new DamageVar("Damage2", Dive2Damage, ValueProp.Unblockable | ValueProp.Unpowered),
        new GoldVar("PotionFallbackGold", PotionBlockedGoldFallback),
        new StringVar("Potion"),
        new StringVar("Relic"),
    ];

    public override bool IsAllowed(IRunState runState) =>
        runState.Players.Any(static player => !player.Creature.IsDead);

    public override IEnumerable<LocString> GameInfoOptions =>
        DepthsEventDefaults.DescribeOptions(this, "SURFACE_0", "DIVE_1");

    protected override Task BeforeEventStarted(bool isPreFinished)
    {
        if (!isPreFinished)
            EnsurePrizesRolled();
        return Task.CompletedTask;
    }

    public override void CalculateVars()
    {
        if (Owner == null)
            return;
        EnsurePrizesRolled();
    }

    private void EnsurePrizesRolled()
    {
        if (Owner == null)
            return;

        if (!_prizesRolled)
        {
            _prizesRolled = true;
            _depth1Potion = ThingsEventHelpers.TryCreateRandomPotionOutOfCombat(EventOwner, Rng)?.ToMutable();

            RelicRarity preferredRarity = Rng.NextBool() ? RelicRarity.Uncommon : RelicRarity.Common;
            RelicModel pulled = RelicFactory.PullNextRelicFromFront(
                EventOwner,
                preferredRarity,
                candidate => EventOwner.Relics.All(owned => owned.Id != candidate.Id));
            if (pulled is Circlet)
            {
                RelicRarity altRarity = preferredRarity == RelicRarity.Uncommon
                    ? RelicRarity.Common
                    : RelicRarity.Uncommon;
                pulled = RelicFactory.PullNextRelicFromFront(
                    EventOwner,
                    altRarity,
                    candidate => EventOwner.Relics.All(owned => owned.Id != candidate.Id));
            }

            _depth2Relic = pulled.ToMutable();
            _depth2Relic.Owner = EventOwner;
        }

        ((StringVar)DynamicVars["Potion"]).StringValue = _depth1Potion?.Title.GetFormattedText() ?? string.Empty;
        ((StringVar)DynamicVars["Relic"]).StringValue = _depth2Relic?.Title.GetFormattedText() ?? string.Empty;
    }

    protected override IReadOnlyList<EventOption> GenerateInitialOptions()
    {
        EnsurePrizesRolled();
        IHoverTip[] potionTips = _depth1Potion != null
            ? _depth1Potion.HoverTips.ToArray()
            : Array.Empty<IHoverTip>();

        return
        [
            new EventOption(this, SurfaceDepth0Async, InitialOptionKey("SURFACE_0")),
            new EventOption(this, DiveToDepth1Async, InitialOptionKey("DIVE_1"), potionTips)
                .ThatDoesDamage(Dive1Damage),
        ];
    }

    private IReadOnlyList<EventOption> BuildDepth1Options()
    {
        EnsurePrizesRolled();
        IHoverTip[] potionTips = _depth1Potion != null
            ? _depth1Potion.HoverTips.ToArray()
            : Array.Empty<IHoverTip>();
        IHoverTip[] relicTips = _depth2Relic != null
            ? _depth2Relic.HoverTips.ToArray()
            : Array.Empty<IHoverTip>();

        return
        [
            new EventOption(this, SurfaceDepth1Async, $"{Id.Entry}.pages.DEPTH_1.options.SURFACE_1", potionTips),
            new EventOption(this, DiveToDepth2Async, $"{Id.Entry}.pages.DEPTH_1.options.DIVE_2", relicTips)
                .ThatDoesDamage(Dive2Damage),
        ];
    }

    private bool BeginSettlement()
    {
        if (IsFinished || _settling || EventOwner.Creature.IsDead)
            return false;
        _settling = true;
        return true;
    }

    private async Task SurfaceDepth0Async()
    {
        if (!BeginSettlement())
            return;

        await PlayerCmd.GainGold(SurfaceGold, EventOwner);
        Finish("SURFACE_0");
    }

    private async Task DiveToDepth1Async()
    {
        if (!BeginSettlement())
            return;

        await ThingsEventHelpers.DealUnblockableDamageAsync(EventOwner, Dive1Damage);
        if (EventOwner.Creature.IsDead)
        {
            Finish("DROWNED");
            return;
        }

        _settling = false;
        LocString desc = L10NLookup($"{Id.Entry}.pages.DEPTH_1.description");
        DynamicVars.AddTo(desc);
        SetEventState(desc, BuildDepth1Options());
    }

    private async Task SurfaceDepth1Async()
    {
        if (!BeginSettlement())
            return;

        await PlayerCmd.GainGold(SurfaceGold, EventOwner);
        await GrantDepth1PotionAsync();
        Finish("SURFACE_1");
    }

    private async Task DiveToDepth2Async()
    {
        if (!BeginSettlement())
            return;

        await ThingsEventHelpers.DealUnblockableDamageAsync(EventOwner, Dive2Damage);
        if (EventOwner.Creature.IsDead)
        {
            Finish("DROWNED");
            return;
        }

        await PlayerCmd.GainGold(SurfaceGold, EventOwner);
        await GrantDepth1PotionAsync();
        if (_depth2Relic != null)
            await RelicCmd.Obtain(_depth2Relic, EventOwner);

        Finish("SURFACE_2");
    }

    private async Task GrantDepth1PotionAsync()
    {
        Player player = EventOwner;
        PotionModel? potion = _depth1Potion ?? ThingsEventHelpers.TryCreateRandomPotionOutOfCombat(player, Rng)?.ToMutable();
        if (potion == null || !Hook.ShouldProcurePotion(player.RunState, player.Creature.CombatState, potion, player))
        {
            await PlayerCmd.GainGold(PotionBlockedGoldFallback, player);
            return;
        }

        if (player.HasOpenPotionSlots)
            await PotionCmd.TryToProcure(potion, player);
        else
            await RewardsCmd.OfferCustom(player, [new PotionReward(potion, player)]);
    }

    private void Finish(string pageKey)
    {
        LocString desc = L10NLookup($"{Id.Entry}.pages.{pageKey}.description");
        DynamicVars.AddTo(desc);
        SetEventFinished(desc);
    }
}
