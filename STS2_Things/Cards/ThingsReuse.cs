using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.HoverTips;
using MegaCrit.Sts2.Core.Localization.DynamicVars;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Models.Cards;
using STS2_Things.Core.Models;
using STS2_Things.Powers;

namespace STS2_Things.Cards;

public sealed class ThingsReuse : ThingsCardModel
{
    private const string ReusePowerCountKey = "ReusePowerCount";

    public ThingsReuse() : base(1, CardType.Power, CardRarity.Uncommon, TargetType.Self)
    {
    }

    protected override IEnumerable<IHoverTip> ExtraHoverTips =>
        HoverTipFactory.FromCardWithCardHoverTips<Fuel>(IsUpgraded)
            .Append(HoverTipFactory.Static(StaticHoverTip.Transform));

    protected override IEnumerable<DynamicVar> CanonicalVars =>
    [
        new IntVar(ReusePowerCountKey, 1m)
    ];

    protected override async Task OnPlay(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        await CreatureCmd.TriggerAnim(Owner.Creature, "PowerUp", Owner.Character.PowerUpAnimDelay);

        decimal count = DynamicVars[ReusePowerCountKey].BaseValue;
        ThingsReusePower? existing = Owner.Creature.Powers
            .OfType<ThingsReusePower>()
            .FirstOrDefault(p => p.UpgradesFuel == IsUpgraded);
        if (existing != null)
        {
            await PowerCmd.ModifyAmount(choiceContext, existing, count, Owner.Creature, this);
            return;
        }

        var power = (ThingsReusePower)ModelDb.Power<ThingsReusePower>().ToMutable();
        power.SetUpgradesFuel(IsUpgraded);
        await PowerCmd.Apply(choiceContext, power, Owner.Creature, count, Owner.Creature, this);
    }
}
