using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.Factories;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.HoverTips;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Models.CardPools;
using MegaCrit.Sts2.Core.Nodes.CommonUi;
using STS2_Things.Core.Models;

namespace STS2_Things.Cards;

/// <summary>
/// 基因重编程 — Defect Rare Skill.
/// 2费（本体不消耗）。将你手牌、抽牌堆和弃牌堆中的所有状态牌变化为随机（升级后：已升级的）免费普通牌，它们获得消耗。
/// </summary>
public sealed class ThingsGeneReprogramming : ThingsCardModel
{
    private static readonly PileType[] TargetPiles =
    [
        PileType.Hand,
        PileType.Draw,
        PileType.Discard,
    ];

    protected override IEnumerable<IHoverTip> ExtraHoverTips =>
    [
        HoverTipFactory.Static(StaticHoverTip.Transform),
        HoverTipFactory.FromKeyword(CardKeyword.Exhaust),
    ];

    public ThingsGeneReprogramming()
        : base(2, CardType.Skill, CardRarity.Rare, TargetType.Self)
    {
    }

    protected override async Task OnPlay(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        await CreatureCmd.TriggerAnim(Owner.Creature, "Cast", Owner.Character.CastAnimDelay);

        List<CardModel> targets = [];
        foreach (PileType pileType in TargetPiles)
        {
            foreach (CardModel card in pileType.GetPile(Owner).Cards)
            {
                if (card != null && !card.HasBeenRemovedFromState && card.IsTransformable && card.Type == CardType.Status)
                    targets.Add(card);
            }
        }

        if (targets.Count == 0)
            return;

        CardModel[] commonCards = Owner.Character.CardPool
            .GetUnlockedCards(Owner.UnlockState, Owner.RunState.CardMultiplayerConstraint)
            .Where(c => c.Rarity == CardRarity.Common)
            .ToArray();

        if (commonCards.Length == 0)
        {
            commonCards = ModelDb.CardPool<DefectCardPool>()
                .GetUnlockedCards(Owner.UnlockState, Owner.RunState.CardMultiplayerConstraint)
                .Where(c => c.Rarity == CardRarity.Common)
                .ToArray();
        }

        if (commonCards.Length == 0)
            return;

        List<CardModel> replacements = CardFactory.GetForCombat(
            Owner,
            commonCards,
            targets.Count,
            Owner.RunState.Rng.CombatCardGeneration).ToList();

        int count = Math.Min(targets.Count, replacements.Count);
        var transformations = new List<CardTransformation>(count);
        int nonHandCount = 0;

        for (int i = 0; i < count; i++)
        {
            CardModel replacement = replacements[i];
            if (IsUpgraded && replacement.IsUpgradable)
                CardCmd.Upgrade(replacement);

            // Make transformed cards free for the rest of combat (0 Energy & 0 Star)
            // and apply Exhaust AFTER upgrading so cards whose upgrade changes cost or
            // removes Exhaust (e.g. Hologram+) stay free and strictly carry Exhaust.
            replacement.SetToFreeThisCombat();
            CardCmd.ApplyKeyword(replacement, CardKeyword.Exhaust);

            CardModel original = targets[i];
            if (original.Pile?.Type != PileType.Hand)
                nonHandCount++;

            transformations.Add(new CardTransformation(original, replacement));
        }

        CardPreviewStyle previewStyle = nonHandCount > 5
            ? CardPreviewStyle.MessyLayout
            : CardPreviewStyle.HorizontalLayout;

        await CardCmd.Transform(transformations, null, previewStyle);
    }
}
