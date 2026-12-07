using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using MegaCrit.Sts2.Core.Combat;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Ascension;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.Helpers;
using MegaCrit.Sts2.Core.HoverTips;
using MegaCrit.Sts2.Core.Localization;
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
/// - Leaving it unplayed in Hand at turn end deals 5 (A9+: 6) unpowered smoldering damage to its owner.
/// </summary>
public sealed class ThingsSlagCoal : ThingsCardModel
{
    public const int DrawCount = 1;
    public const int PressureGain = 1;
    public const int BaseSmolderDamage = 5;
    public const int AscensionSmolderDamage = 6;

    public static int CurrentSmolderDamage => AscensionHelper.GetValueIfAscension(
        AscensionLevel.DeadlyEnemies, AscensionSmolderDamage, BaseSmolderDamage);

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
        new DamageVar(BaseSmolderDamage, ValueProp.Unpowered | ValueProp.Move),
    ];

    public override bool HasTurnEndInHandEffect => true;

    protected override IEnumerable<IHoverTip> ExtraHoverTips =>
        [HoverTipFactory.FromPower<ThingsBoilerPressurePower>()];

    protected override void AfterCloned()
    {
        base.AfterCloned();
        SyncSmolderDamageVar();
    }

    protected override void AddExtraArgsToDescription(LocString description)
    {
        int smolder = CurrentSmolderDamage;
        if (IsMutable)
        {
            SyncSmolderDamageVar();
        }
        else if (DynamicVars.Damage.BaseValue != smolder)
        {
            description.Add(new DamageVar(smolder, ValueProp.Unpowered | ValueProp.Move));
        }
    }

    private void SyncSmolderDamageVar()
    {
        if (!IsMutable)
            return;

        int smolder = CurrentSmolderDamage;
        if (DynamicVars.Damage.BaseValue != smolder)
        {
            DynamicVars.Damage.BaseValue = smolder;
        }
    }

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

        SyncSmolderDamageVar();
        await CreatureCmd.Damage(
            choiceContext,
            Owner.Creature,
            DynamicVars.Damage.BaseValue,
            ValueProp.Unpowered | ValueProp.Move,
            this,
            null);
    }
}
