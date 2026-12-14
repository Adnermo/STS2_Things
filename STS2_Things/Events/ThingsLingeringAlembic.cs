using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.Entities.Players;
using MegaCrit.Sts2.Core.Entities.Potions;
using MegaCrit.Sts2.Core.Events;
using MegaCrit.Sts2.Core.Factories;
using MegaCrit.Sts2.Core.Hooks;
using MegaCrit.Sts2.Core.HoverTips;
using MegaCrit.Sts2.Core.Localization;
using MegaCrit.Sts2.Core.Localization.DynamicVars;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Models.Acts;
using MegaCrit.Sts2.Core.Rewards;
using MegaCrit.Sts2.Core.Runs;
using STS2_Things.Core.Models;
using STS2_Things.Relics;

namespace STS2_Things.Events;

/// <summary>
/// Act 2 Hive + Act 3 Glory dual-pool event: 「余香蒸馏器 / The Lingering Alembic」.
/// - DISTILL_POTION: Discard 1 concrete pre-rolled held combat-usable Potion -> obtain counting (3)
///   event relic <see cref="ThingsLingeringStopper"/> (auto-triggers that potion's effect at Turn 1 start
///   for your next 3 combats without consuming a belt slot). Locked if holding no distillable potion
///   or if already carrying an active <see cref="ThingsLingeringStopper"/>.
/// - COLLECT_POTION (user customization): Randomly obtain 1 out-of-combat Potion
///   (<see cref="RewardsCmd.OfferCustom"/> if belt is full, +40g fallback if blocked).
/// - SIP_CONDENSATE: Heal 16 HP.
/// </summary>
public sealed class ThingsLingeringAlembic : ThingsEventModel
{
    public const int DistillCharges = ThingsLingeringStopper.DefaultCharges;
    public const int PotionBlockedFallbackGold = 40;
    public const int CondensateHeal = 16;

    private PotionModel? _distillTarget;
    private bool _rolled;
    private bool _settling;

    public override bool IsShared => false;

    public PotionModel? DistillTarget => _distillTarget;

    protected override void AfterCloned()
    {
        base.AfterCloned();
        _distillTarget = null;
        _rolled = false;
        _settling = false;
    }

    protected override IEnumerable<DynamicVar> CanonicalVars =>
    [
        new IntVar("Combats", DistillCharges),
        new HealVar(CondensateHeal),
        new GoldVar("FallbackGold", PotionBlockedFallbackGold),
        new StringVar("DistillPotion"),
        new StringVar("CollectedPotion"),
    ];

    public override bool IsAllowed(IRunState runState) =>
        (runState.Act is Hive || runState.Act is Glory)
        && runState.Players.Any(static player => !player.Creature.IsDead);

    public override IEnumerable<LocString> GameInfoOptions =>
        DepthsEventDefaults.DescribeOptions(this, "DISTILL_POTION", "COLLECT_POTION", "SIP_CONDENSATE");

    public override IEnumerable<string> GetAssetPaths(IRunState runState) =>
        base.GetAssetPaths(runState)
            .Append(ModelDb.Relic<ThingsLingeringStopper>().PackedIconPath)
            .Distinct();

    protected override Task BeforeEventStarted(bool isPreFinished)
    {
        if (!isPreFinished)
            EnsureTargetRolled();
        return Task.CompletedTask;
    }

    public override void CalculateVars()
    {
        if (Owner == null)
            return;
        EnsureTargetRolled();
    }

    public static bool IsDistillable(PotionModel? potion) =>
        potion != null
        && potion.Usage != PotionUsage.Automatic
        && potion.TargetType != TargetType.TargetedNoCreature;

    private bool HasActiveStopper(Player player) =>
        player.Relics.OfType<ThingsLingeringStopper>().Any(static r => !r.IsUsedUp);

    private void EnsureTargetRolled()
    {
        if (Owner == null)
            return;

        if (!_rolled
            || _distillTarget == null
            || !EventOwner.Potions.Contains(_distillTarget)
            || !IsDistillable(_distillTarget))
        {
            _rolled = true;
            List<PotionModel> distillables = EventOwner.Potions
                .Where(IsDistillable)
                .ToList();
            _distillTarget = distillables.Count > 0 ? Rng.NextItem(distillables) : null;
        }

        ((StringVar)DynamicVars["DistillPotion"]).StringValue =
            _distillTarget?.Title.GetFormattedText() ?? string.Empty;
    }

    protected override IReadOnlyList<EventOption> GenerateInitialOptions()
    {
        EnsureTargetRolled();
        Player player = EventOwner;

        bool alreadyActive = HasActiveStopper(player);
        bool hasHeldTarget = _distillTarget != null
                             && player.Potions.Contains(_distillTarget)
                             && IsDistillable(_distillTarget);
        bool canDistill = !alreadyActive && hasHeldTarget;

        List<IHoverTip> distillTips = [.. HoverTipFactory.FromRelic<ThingsLingeringStopper>()];
        if (hasHeldTarget && _distillTarget != null)
            distillTips.Add(HoverTipFactory.FromPotion(_distillTarget));

        string distillKey = alreadyActive
            ? "DISTILL_POTION_LOCKED_ACTIVE"
            : hasHeldTarget ? "DISTILL_POTION" : "DISTILL_POTION_LOCKED";

        EventOption distillOption = new(
            this,
            canDistill ? DistillPotionAsync : null,
            InitialOptionKey(distillKey),
            distillTips);

        EventOption collectOption = new(
            this,
            CollectPotionAsync,
            InitialOptionKey("COLLECT_POTION"));

        EventOption sipOption = new(
            this,
            SipCondensateAsync,
            InitialOptionKey("SIP_CONDENSATE"));

        return [distillOption, collectOption, sipOption];
    }

    private bool BeginSettlement()
    {
        if (IsFinished || _settling || EventOwner.Creature.IsDead)
            return false;
        _settling = true;
        return true;
    }

    private async Task DistillPotionAsync()
    {
        if (!BeginSettlement())
            return;

        Player player = EventOwner;
        PotionModel? target = _distillTarget;
        if (HasActiveStopper(player)
            || target == null
            || !player.Potions.Contains(target)
            || !IsDistillable(target))
        {
            _rolled = false;
            _distillTarget = null;
            _settling = false;
            IReadOnlyList<EventOption> refreshedOptions = GenerateInitialOptions();
            LocString desc = InitialDescription;
            DynamicVars.AddTo(desc);
            SetEventState(desc, refreshedOptions);
            return;
        }

        PotionModel consumed = target;
        await PotionCmd.Discard(consumed);

        ThingsLingeringStopper? spent = player.Relics
            .OfType<ThingsLingeringStopper>()
            .FirstOrDefault(static r => r.IsUsedUp);
        if (spent != null)
        {
            spent.RecordPotion(consumed, DistillCharges);
            spent.Flash();
        }
        else
        {
            ThingsLingeringStopper stopper = (ThingsLingeringStopper)ModelDb.Relic<ThingsLingeringStopper>().ToMutable();
            stopper.RecordPotion(consumed, DistillCharges);
            await RelicCmd.Obtain(stopper, player);
        }

        Finish("DISTILL_POTION");
    }

    private async Task CollectPotionAsync()
    {
        if (!BeginSettlement())
            return;

        Player player = EventOwner;
        PotionModel? potion = ThingsEventHelpers.TryCreateRandomPotionOutOfCombat(player, Rng)?.ToMutable();
        if (potion == null || !Hook.ShouldProcurePotion(player.RunState, null, potion, player))
        {
            await PlayerCmd.GainGold(PotionBlockedFallbackGold, player);
            Finish("COLLECT_POTION_FALLBACK");
            return;
        }

        ((StringVar)DynamicVars["CollectedPotion"]).StringValue = potion.Title.GetFormattedText();
        if (player.HasOpenPotionSlots)
        {
            await PotionCmd.TryToProcure(potion, player);
            Finish("COLLECT_POTION");
        }
        else
        {
            await RewardsCmd.OfferCustom(player, [new PotionReward(potion, player)]);
            Finish("COLLECT_POTION");
        }
    }

    private async Task SipCondensateAsync()
    {
        if (!BeginSettlement())
            return;

        await CreatureCmd.Heal(EventOwner.Creature, CondensateHeal);
        Finish("SIP_CONDENSATE");
    }

    private void Finish(string pageKey)
    {
        LocString desc = L10NLookup($"{Id.Entry}.pages.{pageKey}.description");
        DynamicVars.AddTo(desc);
        SetEventFinished(desc);
    }
}
