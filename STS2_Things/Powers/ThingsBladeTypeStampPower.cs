using System.Collections.Generic;
using System.Threading.Tasks;
using MegaCrit.Sts2.Core.Combat;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Ascension;
using MegaCrit.Sts2.Core.Entities.Creatures;
using MegaCrit.Sts2.Core.Entities.Powers;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.Helpers;
using MegaCrit.Sts2.Core.HoverTips;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Models.Powers;
using MegaCrit.Sts2.Core.ValueProps;
using STS2_Things.Compatibility;
using STS2_Things.Core.Models;
using STS2_Things.Monsters;
using STS2_Things.Visuals;

namespace STS2_Things.Powers;

/// <summary>
/// 刃字印 (Blade Glyph) — Vermilion movable-type stamp on <see cref="ThingsMisprintTypeImp"/>.
/// Whenever this imp receives powered Attack damage during the player's turn, it gains +2 (A0 &amp; A9+)
/// temporary <see cref="StrengthPower"/> (<see cref="ThingsMisprintTempStrengthPower"/>) until the end of
/// its next turn (capped at 3 triggers per turn in both 1P and multiplayer). Flips to
/// <see cref="ThingsShieldTypeStampPower"/> at the end of the enemy turn.
/// </summary>
public sealed class ThingsBladeTypeStampPower : ThingsPowerModel
{
    private sealed class Data
    {
        public int RoundNumber = -1;
        public int TriggersThisRound;
    }

    public const int BaseStrengthGain = 2;
    public const int DeadlyStrengthGain = 2;
    public const int MaxTriggersPerTurn = 3;
    public const int MaxTriggersPerTurnMultiplayer = MaxTriggersPerTurn;

    public static int StrengthGainPerHit => AscensionHelper.GetValueIfAscension(
        AscensionLevel.DeadlyEnemies, DeadlyStrengthGain, BaseStrengthGain);

    public override PowerType Type => PowerType.Buff;

    public override PowerStackType StackType => PowerStackType.Counter;

    public override bool AllowNegative => false;

    public override bool ShouldScaleInMultiplayer => false;

    protected override object InitInternalData() => new Data();

    protected override IEnumerable<IHoverTip> ExtraHoverTips =>
    [
        HoverTipFactory.FromPower<StrengthPower>(),
        HoverTipFactory.FromPower<ThingsShieldTypeStampPower>(),
    ];

    public override async Task AfterDamageReceived(
        PlayerChoiceContext choiceContext,
        Creature target,
        DamageResult result,
        ValueProp props,
        Creature? dealer,
        CardModel? cardSource)
    {
        if (target != Owner ||
            !IsMutable ||
            Owner == null ||
            !Owner.IsAlive ||
            CombatManager.Instance.IsOverOrEnding ||
            ExternalCombatSimulationGuard.IsActive(Owner))
        {
            return;
        }

        if (CombatState?.CurrentSide != CombatSide.Player ||
            !props.IsPoweredAttack() ||
            result.TotalDamage <= 0 ||
            Amount <= 0)
        {
            return;
        }

        Data data = GetInternalData<Data>();
        if (data.RoundNumber != CombatState.RoundNumber)
        {
            data.RoundNumber = CombatState.RoundNumber;
            data.TriggersThisRound = 0;
        }
        if (data.TriggersThisRound >= MaxTriggersPerTurn)
        {
            return;
        }
        data.TriggersThisRound++;

        Flash();
        NMisprintStampVfx.PlayGlyphTrigger(Owner, isBlade: true);
        SfxCmd.Play(ThingsMisprintTypeImp.GlyphTriggerSfx);
        await PowerCmd.Apply<ThingsMisprintTempStrengthPower>(choiceContext, Owner, Amount, Owner, null);
    }
}
