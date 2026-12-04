using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using MegaCrit.Sts2.Core.Combat;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.Entities.Players;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.HoverTips;
using MegaCrit.Sts2.Core.Localization.DynamicVars;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Nodes.CommonUi;
using MegaCrit.Sts2.Core.TestSupport;
using STS2_Things.Afflictions;
using STS2_Things.Monsters;
using STS2_Things.Powers;
using STS2_Things.Visuals;

namespace STS2_Things.Enchantments;

/// <summary>
/// Permanent Frozen enchantment ("冻结 / Frozen") applied by the Journey event 漏风的拱窗 (Drafty Window).
/// Persists in Deck via native <see cref="EnchantmentModel"/> serialization. Each time the enchanted card
/// enters Hand during combat, it freezes via <see cref="ThingsFrozen"/> (requiring <see cref="ThawPlays"/>
/// other card plays to shatter while retaining in Hand across turns).
/// </summary>
public sealed class ThingsPermafrost : EnchantmentModel
{
    public const int DefaultThawPlays = ThingsMoonTotem.FrozenThawPlays;

    public override bool HasExtraCardText => true;

    public int ThawPlays => Amount > 0 ? Amount : DefaultThawPlays;

    protected override IEnumerable<DynamicVar> CanonicalVars =>
        [new IntVar("ThawPlays", DefaultThawPlays)];

    protected override IEnumerable<IHoverTip> ExtraHoverTips =>
        HoverTipFactory.FromAffliction<ThingsFrozen>()
            .Append(HoverTipFactory.FromKeyword(CardKeyword.Retain))
            .DistinctBy(static tip => tip.Id);

    public override void RecalculateValues()
    {
        DynamicVars["ThawPlays"].BaseValue = ThawPlays;
    }

    public override bool CanEnchant(CardModel card) => base.CanEnchant(card);

    private async Task ApplyFrozenIfNeededAsync()
    {
        if (!HasCard || CombatManager.Instance.IsOverOrEnding)
            return;

        if (Card.Owner?.Creature.IsDead != false)
            return;

        if (Card.Pile?.Type != PileType.Hand || Card.Affliction != null)
            return;

        AfflictionModel frozenModel = ModelDb.Affliction<ThingsFrozen>();
        if (!frozenModel.CanAfflict(Card))
            return;

        await CardCmd.AfflictAndPreview<ThingsFrozen>([Card], ThawPlays, CardPreviewStyle.None);
        if (Card.Affliction is ThingsFrozen)
        {
            NFrozenCardOverlay.RefreshBadge(Card);
        }
    }

    public override async Task AfterCardDrawn(PlayerChoiceContext choiceContext, CardModel card, bool fromHandDraw)
    {
        if (!HasCard || !ReferenceEquals(card, Card))
            return;

        await ApplyFrozenIfNeededAsync();
    }

    public override async Task AfterCardChangedPiles(CardModel card, PileType oldPileType, AbstractModel? clonedBy)
    {
        if (!HasCard || !ReferenceEquals(card, Card))
            return;

        if (card.Pile?.Type == PileType.Hand && oldPileType is not (PileType.Hand or PileType.Play))
        {
            await ApplyFrozenIfNeededAsync();
            return;
        }

        if (card.Affliction is ThingsFrozen &&
            card.Pile?.Type is not (PileType.Hand or PileType.Play))
        {
            CardCmd.ClearAffliction(card);
        }
    }

    public override Task BeforeFlush(PlayerChoiceContext choiceContext, Player player)
    {
        if (!HasCard || CombatManager.Instance.IsOverOrEnding)
            return Task.CompletedTask;

        if (player == Card.Owner &&
            !player.Creature.IsDead &&
            Card.Pile?.Type == PileType.Hand &&
            Card.Affliction is ThingsFrozen { Amount: > 0 })
        {
            Card.GiveSingleTurnRetain();
        }

        return Task.CompletedTask;
    }

    public override Task AfterCardPlayed(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        if (!HasCard || CombatManager.Instance.IsOverOrEnding)
            return Task.CompletedTask;

        Player? owner = Card.Owner;
        if (owner == null || owner.Creature.IsDead)
            return Task.CompletedTask;

        if (cardPlay.PlayIndex != 0 || cardPlay.Card.Owner != owner || ReferenceEquals(cardPlay.Card, Card))
            return Task.CompletedTask;

        if (Card.Pile?.Type != PileType.Hand || Card.Affliction is not ThingsFrozen frozen)
            return Task.CompletedTask;

        // Moon Totem's ThingsFrostBindPower & Sun-and-Moon's ThingsLunarFrostPower already decrement every ThingsFrozen card in Hand
        // while actively running (Active && !Pending); skip here so we never double-decrement without blocking during Pending setup.
        if (owner.Creature.HasPower<ThingsFrostBindPower>()
            || owner.Creature.GetPower<ThingsLunarFrostPower>() is { Active: true, Pending: false })
            return Task.CompletedTask;

        int remaining = frozen.Amount - 1;
        if (remaining > 0)
        {
            frozen.Amount = remaining;
            NFrozenCardOverlay.PlayCrack(Card);
            NFrozenCardOverlay.RefreshBadge(Card);
        }
        else
        {
            NFrozenCardOverlay.PlayShatter(Card);
            CardCmd.ClearAffliction(Card);
            if (TestMode.IsOff && CombatManager.Instance.IsInProgress)
            {
                SfxCmd.Play(ThingsMoonTotem.ShatterSfx);
            }
        }

        return Task.CompletedTask;
    }
}
