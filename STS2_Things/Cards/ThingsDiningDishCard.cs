using System.Collections.Generic;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Models.CardPools;
using STS2_Things.Core.Models;

namespace STS2_Things.Cards;

/// <summary>
/// Abstract base for the 9 one-cost Coastal-Express Dish token cards served by
/// <see cref="Monsters.ThingsDiningCarWaiter"/> (餐车侍者).
/// All dishes cost 1 Energy with <see cref="CardKeyword.Exhaust"/> and <see cref="CardKeyword.Ethereal"/>,
/// granting a tempting immediate benefit alongside a crisp tactical downside while advancing the dining tab.
/// </summary>
public abstract class ThingsDiningDishCard : ThingsCardModel
{
    protected ThingsDiningDishCard()
        : this(CardType.Skill, TargetType.Self)
    {
    }

    protected ThingsDiningDishCard(CardType type, TargetType target)
        : base(1, type, CardRarity.Token, target)
    {
    }

    public override int MaxUpgradeLevel => 0;

    public override bool CanBeGeneratedInCombat => false;

    public override CardPoolModel Pool => ModelDb.CardPool<TokenCardPool>();

    protected override IEnumerable<string> ExtraRunAssetPaths => [PortraitPath];

    public override IEnumerable<CardKeyword> CanonicalKeywords =>
    [
        CardKeyword.Exhaust,
        CardKeyword.Ethereal,
    ];
}
