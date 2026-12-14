using MegaCrit.Sts2.Core.Entities.Creatures;
using MegaCrit.Sts2.Core.Entities.Powers;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.HoverTips;
using MegaCrit.Sts2.Core.Localization;
using MegaCrit.Sts2.Core.Localization.DynamicVars;
using MegaCrit.Sts2.Core.Models;
using STS2_Things.Monsters;
using STS2_Things.Core.Models;

namespace STS2_Things.Powers;

public sealed class ThingsSpongeReservoirPower : ThingsPowerModel
{
    public const int DefaultSprayHeal = 5;

    public override PowerType Type => PowerType.Buff;
    public override PowerStackType StackType => PowerStackType.Counter;
    protected override IEnumerable<DynamicVar> CanonicalVars => [new IntVar("SprayHeal", DefaultSprayHeal)];
    protected override IEnumerable<IHoverTip> ExtraHoverTips
    {
        get
        {
            RefreshDynamicVars();
            LocString sprayDesc = new("powers", "THINGS_SPONGE_RESERVOIR_POWER.sprayDescription");
            DynamicVars.AddTo(sprayDesc);
            return
            [
                new HoverTip(new LocString("powers", "THINGS_SPONGE_RESERVOIR_POWER.sprayTitle"), sprayDesc),
                HoverTipFactory.FromPower<ThingsSpongeRinsePower>(),
            ];
        }
    }

    public override Task AfterApplied(Creature? applier, CardModel? cardSource)
    {
        Refresh();
        return Task.CompletedTask;
    }

    public override Task AfterPowerAmountChanged(PlayerChoiceContext choiceContext, PowerModel power,
        decimal amount, Creature? applier, CardModel? cardSource)
    {
        if (ReferenceEquals(power, this)) Refresh();
        return Task.CompletedTask;
    }

    private void RefreshDynamicVars()
    {
        if (!IsMutable)
            return;

        int sprayHeal = Owner?.Monster is ThingsWaterSponge sponge
            ? sponge.SprayHealing
            : DefaultSprayHeal;
        if (DynamicVars["SprayHeal"].BaseValue != sprayHeal)
            DynamicVars["SprayHeal"].BaseValue = sprayHeal;
    }

    private void Refresh()
    {
        RefreshDynamicVars();
        if (Amount > ThingsWaterSponge.WaterCapacity) SetAmount(ThingsWaterSponge.WaterCapacity);
        if (Amount >= ThingsWaterSponge.WaterCapacity)
            Owner.GetPower<ThingsSpongeDamageProgressPower>()?.Reset();
        if (Owner.Monster is ThingsWaterSponge sponge) sponge.PrepareSpray();
    }

    public override Task AfterRemoved(Creature oldOwner)
    {
        oldOwner.GetPower<ThingsSpongeDamageProgressPower>()?.Reset();
        return Task.CompletedTask;
    }
}
