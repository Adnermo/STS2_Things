using System.Collections.Generic;
using System.Threading.Tasks;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.HoverTips;
using MegaCrit.Sts2.Core.Localization.DynamicVars;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Models.CardPools;
using MegaCrit.Sts2.Core.Models.Powers;
using STS2_Things.Core.Models;

namespace STS2_Things.Cards;

/// <summary>
/// 【潮汐浸没】 (Tidal Drench) — Status card washed onto the player by “日与月” ("Sun and Moon")'s 【潮汐袭来】.
/// Costs 1 Energy to Exhaust cleanly. If left unplayed in Hand at Turn End, inflicts 1 Frail and Exhausts.
/// </summary>
public sealed class ThingsTidalDrenchCard : ThingsCardModel
{
    public const int EndOfTurnFrailAmount = 1;

    public ThingsTidalDrenchCard()
        : base(1, CardType.Status, CardRarity.Status, TargetType.None)
    {
    }

    public override int MaxUpgradeLevel => 0;
    public override bool CanBeGeneratedInCombat => false;
    public override CardPoolModel Pool => ModelDb.CardPool<TokenCardPool>();
    public override IEnumerable<CardKeyword> CanonicalKeywords => [CardKeyword.Exhaust];
    public override bool HasTurnEndInHandEffect => true;

    protected override IEnumerable<string> ExtraRunAssetPaths => [PortraitPath];

    protected override IEnumerable<DynamicVar> CanonicalVars =>
        [new PowerVar<FrailPower>(EndOfTurnFrailAmount)];

    protected override IEnumerable<IHoverTip> ExtraHoverTips =>
        [HoverTipFactory.FromPower<FrailPower>()];

    protected override Task OnPlay(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        // Paying 1 Energy wrings out the tide and Exhausts cleanly with zero debuff!
        return Task.CompletedTask;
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
