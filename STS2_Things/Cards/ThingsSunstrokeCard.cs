using System.Collections.Generic;
using System.Threading.Tasks;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.Localization.DynamicVars;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Models.CardPools;
using MegaCrit.Sts2.Core.ValueProps;
using STS2_Things.Core.Models;

namespace STS2_Things.Cards;

/// <summary>
/// 【日晒灼雾】 (Sunstroke) — Status card seared into the player's deck by “日与月” ("Sun and Moon")'s 【耀斑日珥】.
/// Costs 1 Energy to Exhaust cleanly. If left unplayed in Hand at Turn End, deals 5 damage to the player and Exhausts.
/// </summary>
public sealed class ThingsSunstrokeCard : ThingsCardModel
{
    public const int EndOfTurnDamageAmount = 5;

    public ThingsSunstrokeCard()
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
        [new DamageVar(EndOfTurnDamageAmount, ValueProp.Unpowered | ValueProp.Move)];

    protected override Task OnPlay(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        // Paying 1 Energy disperses the scorching haze and Exhausts cleanly with zero damage!
        return Task.CompletedTask;
    }

    protected override async Task OnTurnEndInHand(PlayerChoiceContext choiceContext)
    {
        if (CombatState == null || Owner.Creature.IsDead)
            return;

        await CreatureCmd.Damage(
            choiceContext,
            Owner.Creature,
            DynamicVars.Damage.BaseValue,
            ValueProp.Unpowered | ValueProp.Move,
            this,
            null);
        await CardCmd.Exhaust(choiceContext, this);
    }
}
