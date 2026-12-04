using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using MegaCrit.Sts2.Core.Entities.Creatures;
using MegaCrit.Sts2.Core.Entities.Powers;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.HoverTips;
using MegaCrit.Sts2.Core.Localization.DynamicVars;
using MegaCrit.Sts2.Core.Models;
using STS2_Things.Core.Models;
using STS2_Things.Monsters;

namespace STS2_Things.Powers;

/// <summary>
/// 餐车供膳 (Service Cart) — Signature innate power on <see cref="ThingsDiningCart"/>.
/// While standing in front of <see cref="ThingsDiningCarWaiter"/>, the Dining Cart warms platters
/// to shield Waiter and supplies the 2 distinct Coastal-Express Dishes each turn.
/// The instant the Cart is destroyed, every living <see cref="ThingsDiningCarWaiter"/> permanently
/// loses its serving ability and <see cref="ThingsTableMannersPower"/>, snaps once into outraged
/// retaliation (<c>CART_SHATTERED_MOVE</c>), and shifts into its cartless brawl cycle.
/// </summary>
public sealed class ThingsServiceCartPower : ThingsPowerModel
{
    public override PowerType Type => PowerType.Buff;

    public override PowerStackType StackType => PowerStackType.Single;

    public override bool ShouldScaleInMultiplayer => false;

    protected override IEnumerable<DynamicVar> CanonicalVars =>
    [
        new IntVar("WaiterBlock", ThingsDiningCart.BaseWaiterBlock),
        new IntVar("SelfBlock", ThingsDiningCart.BaseSelfBlock),
    ];

    protected override IEnumerable<IHoverTip> ExtraHoverTips =>
    [
        HoverTipFactory.Static(StaticHoverTip.Block),
        HoverTipFactory.FromPower<ThingsTableMannersPower>(),
    ];

    protected override string SmartDescriptionLocKey
    {
        get
        {
            if (IsMutable)
            {
                UpdateDynamicVars();
            }

            return base.SmartDescriptionLocKey;
        }
    }

    public override Task AfterApplied(Creature? applier, CardModel? cardSource)
    {
        UpdateDynamicVars();
        return Task.CompletedTask;
    }

    protected override async Task OnCreatureDeathAsync(
        PlayerChoiceContext choiceContext,
        Creature creature,
        CardModel? source,
        bool wasRemovalPrevented,
        float deathAnimLength)
    {
        if (wasRemovalPrevented || creature != Owner || CombatState == null)
            return;

        List<ThingsDiningCarWaiter> livingWaiters = CombatState.Enemies
            .Where(e => e.IsAlive && e.Monster is ThingsDiningCarWaiter)
            .Select(e => (ThingsDiningCarWaiter)e.Monster!)
            .ToList();

        if (livingWaiters.Count == 0)
            return;

        Flash();
        foreach (ThingsDiningCarWaiter waiter in livingWaiters)
        {
            await waiter.OnDiningCartDestroyedAsync(choiceContext);
        }
    }

    private void UpdateDynamicVars()
    {
        if (!IsMutable)
            return;

        ThingsDiningCart? cart = Owner?.Monster as ThingsDiningCart;
        DynamicVars["WaiterBlock"].BaseValue = cart?.WaiterBlock ?? ThingsDiningCart.BaseWaiterBlock;
        DynamicVars["SelfBlock"].BaseValue = cart?.SelfBlock ?? ThingsDiningCart.BaseSelfBlock;
    }
}
