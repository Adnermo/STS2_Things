using System.Collections.Generic;
using System.Threading.Tasks;
using MegaCrit.Sts2.Core.Combat;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Ascension;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.Entities.Creatures;
using MegaCrit.Sts2.Core.Entities.Powers;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.Helpers;
using MegaCrit.Sts2.Core.HoverTips;
using MegaCrit.Sts2.Core.ValueProps;
using STS2_Things.Compatibility;
using STS2_Things.Core.Models;
using STS2_Things.Monsters;
using STS2_Things.Visuals;

namespace STS2_Things.Powers;

/// <summary>
/// 盾字印 (Shield Glyph) — Cobalt movable-type stamp on <see cref="ThingsMisprintTypeImp"/>.
/// Whenever a Skill card is played during the player's turn, this imp gains unpowered Block.
/// Flips to <see cref="ThingsBladeTypeStampPower"/> at the end of the enemy turn.
/// </summary>
public sealed class ThingsShieldTypeStampPower : ThingsPowerModel
{
    public const int BaseBlockGain = 4;
    public const int ToughBlockGain = 5;

    public static int BlockGainPerSkill => AscensionHelper.GetValueIfAscension(
        AscensionLevel.ToughEnemies, ToughBlockGain, BaseBlockGain);

    public override PowerType Type => PowerType.Buff;

    public override PowerStackType StackType => PowerStackType.Counter;

    public override bool AllowNegative => false;

    public override bool ShouldScaleInMultiplayer => false;

    protected override IEnumerable<IHoverTip> ExtraHoverTips =>
    [
        HoverTipFactory.Static(StaticHoverTip.Block),
        HoverTipFactory.FromPower<ThingsBladeTypeStampPower>(),
    ];

    public override async Task AfterCardPlayed(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        if (!IsMutable ||
            Owner == null ||
            !Owner.IsAlive ||
            CombatManager.Instance.IsOverOrEnding ||
            ExternalCombatSimulationGuard.IsActive(Owner))
        {
            return;
        }

        if (CombatState?.CurrentSide != CombatSide.Player ||
            cardPlay.PlayIndex != 0 ||
            cardPlay.Card.Type != CardType.Skill ||
            Amount <= 0)
        {
            return;
        }

        Flash();
        NMisprintStampVfx.PlayGlyphTrigger(Owner, isBlade: false);
        await CreatureCmd.GainBlock(Owner, Amount, ValueProp.Unpowered, null);
    }
}
