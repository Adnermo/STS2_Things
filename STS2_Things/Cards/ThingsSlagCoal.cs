using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using MegaCrit.Sts2.Core.Combat;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.HoverTips;
using MegaCrit.Sts2.Core.Localization.DynamicVars;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Models.CardPools;
using MegaCrit.Sts2.Core.ValueProps;
using STS2_Things.Core.Models;
using STS2_Things.Monsters;
using STS2_Things.Powers;

namespace STS2_Things.Cards;

/// <summary>
/// 炉渣炭块 (Slag Coal) — 1-cost Exhaustible Status card shuffled into players' Draw Piles by
/// <see cref="ThingsCoalbellyFurnace"/> (燃煤胃炉).
/// - Playing it draws 1 card, feeds every living Coalbelly Furnace (+1 Boiler Pressure, triggering
///   Overpressure Blowout if hitting MaxPressure), and Exhausts.
/// - Leaving it unplayed in Hand at turn end deals 3 unpowered smoldering damage to its owner.
/// </summary>
public sealed class ThingsSlagCoal : ThingsCardModel
{
    public const int DrawCount = 1;
    public const int PressureGain = 1;
    public const int SmolderDamage = 3;

    public ThingsSlagCoal()
        : base(1, CardType.Status, CardRarity.Status, TargetType.None)
    {
    }

    public override int MaxUpgradeLevel => 0;

    public override bool CanBeGeneratedInCombat => false;

    public override CardPoolModel Pool => ModelDb.CardPool<TokenCardPool>();

    protected override IEnumerable<string> ExtraRunAssetPaths => [PortraitPath];

    public override IEnumerable<CardKeyword> CanonicalKeywords => [CardKeyword.Exhaust];

    protected override IEnumerable<DynamicVar> CanonicalVars =>
    [
        new CardsVar(DrawCount),
        new IntVar("Pressure", PressureGain),
        new DamageVar(SmolderDamage, ValueProp.Unpowered | ValueProp.Move),
    ];

    public override bool HasTurnEndInHandEffect => true;

    protected override IEnumerable<IHoverTip> ExtraHoverTips =>
        [HoverTipFactory.FromPower<ThingsBoilerPressurePower>()];

    protected override async Task OnPlay(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        if (Owner == null || Owner.Creature.IsDead)
            return;

        await CardPileCmd.Draw(choiceContext, DynamicVars.Cards.BaseValue, Owner);

        if (CombatState == null || CombatManager.Instance.IsOverOrEnding)
            return;

        List<ThingsCoalbellyFurnace> furnaces = CombatState.Enemies
            .Where(e => e.IsAlive && e.Monster is ThingsCoalbellyFurnace)
            .Select(e => (ThingsCoalbellyFurnace)e.Monster!)
            .ToList();

        int pressureDelta = DynamicVars["Pressure"].IntValue;
        foreach (ThingsCoalbellyFurnace furnace in furnaces)
        {
            if (CombatManager.Instance.IsOverOrEnding)
                break;

            if (furnace.Creature != null && furnace.Creature.IsAlive)
            {
                await furnace.FeedSlagCoalAsync(choiceContext, Owner.Creature, pressureDelta);
            }
        }
    }

    protected override async Task OnTurnEndInHand(PlayerChoiceContext choiceContext)
    {
        if (CombatState == null || Owner == null || Owner.Creature.IsDead)
            return;

        await CreatureCmd.Damage(
            choiceContext,
            Owner.Creature,
            DynamicVars.Damage.BaseValue,
            ValueProp.Unpowered | ValueProp.Move,
            this,
            null);
    }
}
