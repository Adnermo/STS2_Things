using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.Entities.Players;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.HoverTips;
using MegaCrit.Sts2.Core.Localization.DynamicVars;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Models.CardPools;
using MegaCrit.Sts2.Core.Models.Powers;
using STS2_Things.Afflictions;
using STS2_Things.Core.Models;
using STS2_Things.Powers;
using STS2_Things.Visuals;

namespace STS2_Things.Cards;

/// <summary>
/// 【潮汐浸没】 (Tidal Drench) — Status card washed onto the player by “日与月” ("Sun and Moon")'s 【潮汐涌动】 &amp; 【日冕蚀潮】.
/// Costs 1 Energy, Exhaust. When played, randomly freezes 1 card in Hand (<see cref="ThingsFrozen"/> (2), excluding itself).
/// If left unplayed in Hand at Turn End, inflicts 1 Frail and Exhausts.
/// </summary>
public sealed class ThingsTidalDrenchCard : ThingsCardModel
{
    public const int EndOfTurnFrailAmount = 1;
    public const int PlayFreezeThawPlays = ThingsLunarFrostPower.DefaultThawPlays;

    public ThingsTidalDrenchCard()
        : base(1, CardType.Status, CardRarity.Status, TargetType.None)
    {
    }

    public override int MaxUpgradeLevel => 0;
    public override bool CanBeGeneratedInCombat => false;
    public override CardPoolModel Pool => ModelDb.CardPool<TokenCardPool>();
    public override IEnumerable<CardKeyword> CanonicalKeywords => [CardKeyword.Exhaust];
    public override bool HasTurnEndInHandEffect => true;

    protected override IEnumerable<string> ExtraRunAssetPaths =>
    [
        PortraitPath,
        ModelDb.Affliction<ThingsFrozen>().OverlayPath,
        NFrozenCardOverlay.EffectScenePath,
    ];

    protected override IEnumerable<DynamicVar> CanonicalVars =>
        [new PowerVar<FrailPower>(EndOfTurnFrailAmount)];

    protected override IEnumerable<IHoverTip> ExtraHoverTips =>
        HoverTipFactory.FromAffliction<ThingsFrozen>(PlayFreezeThawPlays)
            .Append(HoverTipFactory.FromPower<FrailPower>())
            .DistinctBy(static tip => tip.Id);

    protected override async Task OnPlay(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        if (CombatState == null || Owner.Creature.IsDead || Owner.PlayerCombatState is not { } pcs)
            return;

        AfflictionModel frozenModel = ModelDb.Affliction<ThingsFrozen>();
        List<CardModel> candidates = pcs.Hand.Cards
            .Where(card => !ReferenceEquals(card, this) && card.Affliction is not ThingsFrozen && frozenModel.CanAfflict(card))
            .ToList();

        if (candidates.Count == 0)
            return;

        int chosenIndex = Owner.RunState.Rng.CombatCardSelection.NextInt(candidates.Count);
        await ThingsLunarFrostPower.FreezeCardNowAsync(
            choiceContext,
            Owner.Creature,
            candidates[chosenIndex],
            this,
            PlayFreezeThawPlays);
    }

    protected override async Task OnTurnEndInHand(PlayerChoiceContext choiceContext)
    {
        if (CombatState == null || Owner.Creature.IsDead)
            return;

        await PowerCmd.Apply<FrailPower>(
            choiceContext,
            Owner.Creature,
            DynamicVars["FrailPower"].BaseValue,
            null,
            this);
        await CardCmd.Exhaust(choiceContext, this);
    }
}
