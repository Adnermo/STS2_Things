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
using MegaCrit.Sts2.Core.ValueProps;
using STS2_Things.Afflictions;
using STS2_Things.Core.Models;
using STS2_Things.Powers;
using STS2_Things.Visuals;

namespace STS2_Things.Cards;

/// <summary>
/// 【日晒灼雾】 (Sunstroke) — Status card seared into the player's deck by “日与月” ("Sun and Moon")'s 【耀斑日珥】 &amp; 【日冕蚀潮】.
/// Costs 1 Energy, Exhaust. When played, randomly ignites 1 card in Hand (<see cref="ThingsAflame"/>, 3-play countdown excluding itself).
/// If left unplayed in Hand at Turn End, deals 5 damage to the player and Exhausts.
/// </summary>
public sealed class ThingsSunstrokeCard : ThingsCardModel
{
    public const int EndOfTurnDamageAmount = 5;
    public const int PlayIgniteEmberPlays = ThingsSolarScorchPower.DefaultEmberPlays;

    public ThingsSunstrokeCard()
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
        ModelDb.Affliction<ThingsAflame>().OverlayPath,
        NAflameCardOverlay.EffectScenePath,
    ];

    protected override IEnumerable<DynamicVar> CanonicalVars =>
        [new DamageVar(EndOfTurnDamageAmount, ValueProp.Unpowered | ValueProp.Move)];

    protected override IEnumerable<IHoverTip> ExtraHoverTips =>
        HoverTipFactory.FromAffliction<ThingsAflame>(PlayIgniteEmberPlays)
            .DistinctBy(static tip => tip.Id);

    protected override async Task OnPlay(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        if (CombatState == null || Owner.Creature.IsDead || Owner.PlayerCombatState is not { } pcs)
            return;

        AfflictionModel aflameModel = ModelDb.Affliction<ThingsAflame>();
        List<CardModel> candidates = pcs.Hand.Cards
            .Where(card => !ReferenceEquals(card, this) && card.Affliction is not ThingsAflame && aflameModel.CanAfflict(card))
            .ToList();

        if (candidates.Count == 0)
            return;

        int chosenIndex = Owner.RunState.Rng.CombatCardSelection.NextInt(candidates.Count);
        await ThingsSolarScorchPower.IgniteCardNowAsync(
            choiceContext,
            Owner.Creature,
            candidates[chosenIndex],
            this,
            PlayIgniteEmberPlays);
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
