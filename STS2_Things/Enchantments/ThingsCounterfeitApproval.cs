using System.Collections.Generic;
using System.Threading.Tasks;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.Entities.Enchantments;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.HoverTips;
using MegaCrit.Sts2.Core.Models;
using STS2_Things.Platform;

namespace STS2_Things.Enchantments;

/// <summary>
/// 伪劣认证 — 在每场战斗中第一次被打出前，这张牌拥有固有和保留。
/// Uses combat-only keyword injection (<see cref="AbstractModel.TryModifyKeywordsInCombat"/>)
/// so native or upgraded Innate/Retain keywords on the card are never stripped after first play.
/// </summary>
public sealed class ThingsCounterfeitApproval : EnchantmentModel
{
    public override bool HasExtraCardText => false;

    protected override IEnumerable<IHoverTip> ExtraHoverTips =>
    [
        HoverTipFactory.FromKeyword(CardKeyword.Innate),
        HoverTipFactory.FromKeyword(CardKeyword.Retain),
    ];

    public override bool CanEnchantCardType(CardType cardType) =>
        cardType is CardType.Attack or CardType.Skill;

    public override bool TryModifyKeywordsInCombat(CardModel card, ISet<CardKeyword> keywords)
    {
        if (Status == EnchantmentStatus.Disabled || !HasCard || card != Card)
            return false;

        bool addedInnate = keywords.Add(CardKeyword.Innate);
        bool addedRetain = keywords.Add(CardKeyword.Retain);
        return addedInnate || addedRetain;
    }

    public override Task AfterCardPlayed(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        if (!HasCard || cardPlay.Card != Card || Status == EnchantmentStatus.Disabled)
            return Task.CompletedTask;

        Status = EnchantmentStatus.Disabled;
        Sts2VersionSeam.InvokeCardKeywordsChanged(Card);
        return Task.CompletedTask;
    }
}
